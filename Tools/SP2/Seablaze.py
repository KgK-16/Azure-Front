"""Bake the 146-part AF-20 Seablaze from a geometry export and passive recorder folder."""
import argparse
from collections import deque
import hashlib
import json
from pathlib import Path
import xml.etree.ElementTree as ET

import numpy as np
from scipy.spatial.transform import Rotation
from GeometryStream import read

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("geometry", type=Path)
parser.add_argument("record", type=Path)
parser.add_argument("support", type=Path, nargs=2)
args = parser.parse_args()
folder, log = args.geometry, args.record
resources = Path(__file__).resolve().parents[2]/"Assets/AzureFront/Lab/Resources"
xml = folder/"source.xml"
craft = ET.parse(xml).getroot()
parts = {int(p.get("id")):p for p in craft.findall("Assembly/Parts/Part")}
info = (log/"craft.txt").read_text(encoding="utf-8-sig").splitlines()
meta = dict(pair.split("=") for row in info[2:] for pair in row.split())
if (info[:2] != ["AF-20 Seablaze","passive"] or craft.get("name") != info[0]
        or sum("Decal" not in p.get("partType") for p in parts.values()) != int(meta["parts"]) or len(parts) != 146 or (log/"excluded.txt").exists()):
    raise ValueError("Expected the AF-20 Seablaze passive recording and matching export")


def csv(name):
    return np.genfromtxt(log/(name+".csv"), delimiter=",", names=True).view(np.recarray)


def vec(s):
    return np.fromstring(s, sep=",")


def xyz(v):
    return dict(zip("xyz", map(float, np.round(v, 7))))


def point(i):
    return vec(parts[i].get("position"))-origin


def rotation(i):
    return Rotation.from_euler("zxy",vec(parts[i].get("rotation"))[[2,0,1]],degrees=True)


def robust(cols, y, mask):
    x = np.column_stack(cols)
    for _ in range(4):
        b = np.linalg.lstsq(x[mask], y[mask], rcond=None)[0]
        error = abs(y-x@b)
        mask = mask & (error < 4*np.median(error[mask]))
    return b


# Combine all attached rigid bodies about their common center.
b, a, w = map(csv, ("bodies","flight","wings"))
scale = float(meta["massScale"])
kg = float(meta["massNative"])/scale
mass = b.massNative/scale
pos = np.column_stack((b.x,b.y,b.z))
center = np.average(pos,weights=mass,axis=0)
origin = vec(parts[3].get("position"))+center
tensor = np.zeros((3,3))
for body, r, m in zip(b,pos-center,mass):
    rot = Rotation.from_quat([body.qx,body.qy,body.qz,body.qw]).as_matrix()
    tensor += rot@np.diag([body.Ix,body.Iy,body.Iz])@rot.T/scale + m*(r@r*np.eye(3)-np.outer(r,r))
inertia = tensor.diagonal()
if abs(mass.sum()-kg)>.1 or not np.all(np.diff(a.t)>0):
    raise ValueError("Incomplete mass or time history")

# The recorder reports local normal specific force and drag magnitude.
v = a.air.clip(1)
m = kg-(a.fuel[0]-a.fuel)*.803
rho = (1-2.25577e-5*a.h)**4.25588
q = .6125*rho*v*v
alpha = np.radians(a.alpha)
drag = a.dragNative/scale
lift = (m*a.g*9.81-drag*np.sin(alpha))/np.cos(alpha)
thrust = (m*(np.gradient(a.speed,a.t)+9.81*a.vy/v)+drag)/np.cos(alpha)
clean = (a.gear==0)&(a.flaps==0)&(a.h>25)&(v>90)&(abs(a.alpha)<24)
straight = clean&(abs(a.r)<50)&(abs(a.y)<10)
fit = straight&(v>160)&(v<310)
cols = [np.ones(len(a)),a.alpha,a.pitch,a.p/v]
moment = np.radians(np.gradient(a.p,a.t))*inertia[0]/q
roll = np.radians(np.gradient(a.r,a.t))*inertia[2]/q
# The last sortie has little independent rate excitation. Estimate damping
# from the preceding pull-ups, then solve the loaded aircraft at fixed damping.
support = []
for path in args.support:
    lines = (path/"craft.txt").read_text().splitlines()
    if lines[:2]!=info[:2] or (path/"excluded.txt").exists():raise ValueError(path)
    aux = np.genfromtxt(path/"flight.csv",delimiter=",",names=True).view(np.recarray)
    other = np.genfromtxt(path/"wings.csv",delimiter=",",names=True).view(np.recarray)
    for i in np.unique(w.part):
        if not np.isclose(other.area[other.part==i][0],w.area[w.part==i][0],rtol=.002):raise ValueError("Different wings")
    speed = aux.air.clip(1)
    density = (1-2.25577e-5*aux.h)**4.25588
    valid = (aux.gear==0)&(aux.flaps==0)&(aux.h>25)&(speed>140)&(abs(aux.alpha)<24)&(abs(aux.r)<50)&(abs(aux.y)<10)
    moment_aux = np.radians(np.gradient(aux.p,aux.t))*inertia[0]/(.6125*density*speed**2)
    damping = robust([np.ones(len(aux)),aux.alpha,aux.pitch,aux.p/speed],moment_aux,valid&(speed<310))[-1]
    weight = float(lines[2].split("massNative=")[1].split()[0])/scale-(aux.fuel[0]-aux.fuel)*.803
    force = (weight*(np.gradient(aux.speed,aux.t)+9.81*aux.vy/speed)+aux.dragNative/scale)/np.cos(np.radians(aux.alpha))
    support.append((damping,speed,valid&(aux.power>.99)&(abs(aux.alpha)<6),force/density/2,
                    aux.dragNative/scale/(.6125*density*speed**2)-.028*aux.alpha**2))
pd = np.mean([r[0] for r in support])
p0,pa,pe = robust(cols[:3],moment-pd*a.p/v,fit)
l0,la,le,ld = robust(cols,lift/q,fit)
ra,rd = robust([a.roll,a.r/v],roll,clean&(abs(a.alpha)<10)&(v>160))
if not (pa<0<pe and pd<0 and le<0 and la>0 and ra>0>rd):
    raise ValueError("Insufficient independent control response")

# Resolve measured whole-aircraft derivatives into wing and stabilator loads.
tail_arm = 4.45
tail_slope = pe/(10*tail_arm)
wing_slope = la-tail_slope
wing_arm = (pa+tail_slope*tail_arm)/wing_slope
tail_bias = (l0*wing_arm-p0)/(wing_arm+tail_arm)
wing_bias = l0-tail_bias
span_arm = 2.64
area = {i:float(np.median(w.area[w.part==i])) for i in np.unique(w.part)}
ids = [15,12,35,33,86,54,48]
if set(ids)!=set(area) or not all(parts[i].get("partType")=="JWing-1" for i in ids):
    raise ValueError("Wing IDs changed")
jets, cd = [], []
for speed in range(150,376,25):
    k = straight&(abs(v-speed)<12.5)&(a.power>.99)&(abs(a.alpha)<6)
    forces = [np.median(thrust[k]/rho[k])/2] if k.sum()>=8 else []
    drags = [np.median((drag/q-.028*a.alpha**2)[k])] if k.sum()>=8 else []
    for _,u,mask,f,d in support:
        sel = mask&(abs(u-speed)<12.5)
        if sel.sum()>=8:
            forces.append(np.median(f[sel]))
            if not drags:drags.append(np.median(d[sel]))
    if forces:
        jets.append(dict(speed_mps=speed,newton=round(float(np.median(forces)),2),tau_s=.45))
        cd.append(dict(speed_mps=speed,cd=round(float(drags[0]),5)))
if len(jets)<6:raise ValueError("Insufficient full-power samples")
jets.insert(0,dict(speed_mps=0,newton=jets[0]["newton"],tau_s=.45))
burn = float(np.median(-np.gradient(a.fuel,a.t)[straight&(a.power>.99)]))
profile = dict(highLift=True,span=float(craft.find("Specifications").get("WingSpan")),wingSamples=2,sampleSpacing=1.05,
               burn=round(burn,3),tanks=[],stores=[],legs=[],doors=[])
for i,part in parts.items():
    tank = part.find("FuelTank.State")
    if tank is not None and float(tank.get("fuel"))>0:
        profile["tanks"].append(dict(id=i,litres=float(tank.get("fuel")),position=xyz(point(i)),
                                     owner=ids.index(i) if i in ids else -1))
if abs(sum(t["litres"] for t in profile["tanks"])-a.fuel[0])>.1:
    raise ValueError("Fuel does not match recording")
stores = [91,43,41,11,135,131,143,139]
for i in stores:
    idx = np.argmin(abs(pos[:,0]-point(i)[0])+abs(pos[:,1]-(point(i)+center)[1])+abs(pos[:,2]-(point(i)+center)[2]))
    if abs(pos[idx,0]-point(i)[0])>.01:raise ValueError("Store anchor")
    profile["stores"].append(dict(id=i,position=xyz(point(i)),kg=round(float(mass[idx]),3),dragArea=.004 if i in (43,91) else .012))
for leg,wheel in [(37,38),(49,50),(40,51)]:
    anim = parts[leg].find("Animator.State")
    frames = [(float(f.get("percent")),vec(x.get("position"))) for f in anim for x in f if x.get("element")=="Wheel"]
    length = np.linalg.norm(point(wheel)-point(leg))/np.linalg.norm(frames[-1][1])
    keys = [dict(t=t,p=xyz(point(leg)+rotation(leg).apply(x*length))) for t,x in frames]
    poses = [x for f in anim for x in f if x.get("element")=="Wheel"]
    for key,pose in zip(keys,poses):
        q0 = rotation(leg)*Rotation.from_quat(vec(pose.get("rotation")))
        end = rotation(leg)*Rotation.from_quat(vec(poses[-1].get("rotation")))
        key["orientation"] = dict(zip("xyzw",(q0*end.inv()).as_quat().tolist()))
    keys[-1]["p"] = xyz(point(wheel))
    settings = parts[wheel].find("JWheelAssembly.State")
    profile["legs"].append(dict(pivot=xyz(point(leg)),keys=keys,steer=float(settings.get("turningAngle")),
                                radius=.25*float(settings.get("size")),duration=float(anim.get("animationDuration"))))
# The main wing carries induced drag. A speed table supplies the remaining drag area.
stations = []
polars = []
wing_peak = float(np.median(w.liftMaxRaw[(w.part==12)&(w.flow>150)]))
# Resolve the whole-airframe lift remaining after the measured wing saturates.
# Use the same longitudinal flow arms as the baked panels. No feedback at runtime.
tail_flow = (-pd-wing_slope*wing_arm**2)/(tail_slope*tail_arm)
wing_l = np.clip(wing_bias+wing_slope*(a.alpha-wing_arm*a.p/v),-2*area[12]*wing_peak,2*area[12]*wing_peak)
tail_l = tail_bias+tail_slope*(a.alpha+tail_flow*a.p/v-10*a.pitch)
base_drag = np.interp(v,[p["speed_mps"] for p in cd],[p["cd"] for p in cd])
induced = float(np.median(((drag/q-base_drag)/np.maximum(1,a.alpha**2))[straight&(a.alpha>9)&(a.alpha<16)]))
extra = []
for angle in (12,14,16,17,18,19,20,21,22):
    k = straight&(abs(a.alpha-angle)<.5)
    if k.sum()<10:continue
    residual = float(np.median((lift/q-wing_l-tail_l)[k]))
    # Include separated-flow drag above the wing limit.
    extra.append(dict(deg=angle,cl=round(max(0,residual),4),
                      cd=round(max(0,float(np.median((drag/q-base_drag-induced*(wing_l/wing_slope)**2)[k]))),4)))
hull = [dict(deg=0,cl=0,cd=0),dict(deg=9,cl=0,cd=0),*extra,dict(deg=35,cl=0,cd=4),dict(deg=90,cl=0,cd=8),dict(deg=180,cl=0,cd=1)]
profile["induced"] = induced*2*area[12]/wing_slope**2
for slope,bias,total,peak in [(wing_slope,wing_bias,2*area[12],wing_peak),
                              (tail_slope,tail_bias,2*area[33],1.02),(.34,0,area[86],.86)]:
    angle = np.arange(-180,180,1.)
    linear = (bias+slope*angle)/total
    flat = .75*np.sin(2*np.radians(angle))
    blend = np.clip((abs(angle)-23)/20,0,1)
    cl = np.clip(linear,-peak,peak)*(1-blend)+blend*flat
    cd_curve = 1.15*np.sin(np.radians(angle))**2*blend
    polars.append(dict(cl=cl.round(7).tolist(),cd=cd_curve.round(7).tolist()))

def station(name,kind,index,position,rotation=(0,0,0),mass=0,**params):
    stations.append(dict(id=name,type=kind,index=index,position=xyz(position),rotation=xyz(rotation),
                         massKg=mass,**params))


# Keep the first six surface slots aligned with the animation and damage contract.
for j,i in enumerate(ids):
    side = -1 if j%2==0 else 1
    suffix = "L" if side<0 else "R"
    if j<2:
        # The effective roll damping includes both tails and spanwise samples.
        flow_arm = ((-rd-tail_slope*2.1**2)/wing_slope-(profile["sampleSpacing"]/2)**2)/span_arm
        station("Wing"+suffix,0,0,[side*span_arm,0,wing_arm],mass=1650,area_m2=area[i],
                sampleOffset=xyz([side*(flow_arm-span_arm),0,0]),mix=xyz([0,-side*30,0]),
                limit_deg=30,rate_dps=150,effect=ra/(30*span_arm*wing_slope))
    elif j<4:
        flow_arm = tail_flow
        station("Tail"+suffix,0,1,[side*2.1,0,-tail_arm],mass=180,area_m2=area[i],
                sampleOffset=xyz([0,0,tail_arm-flow_arm]),mix=xyz([-10,0,0]),
                limit_deg=10,rate_dps=50,effect=1)
    elif j==4:
        station("Fin",0,2,[0,1.42,-4.35],[0,0,-90],180,
                area_m2=area[i],mix=xyz([0,0,-30]),limit_deg=30,rate_dps=150,effect=.24)
    else:
        side = -1 if j==5 else 1
        station("Strake"+("L" if side<0 else "R"),0,2,[side*.87,-.65,-4.25],[0,0,-90+side*10],25,area_m2=area[i])
for i,name in [(16,"EngineL"),(23,"EngineR")]:
    station(name,1,0,point(i),mass=900)
station("Body",2,0,[0,0,0],area_m2=1)
air = [dict(alt_m=h,rho_kg_m3=1.225*(1-2.25577e-5*h)**4.25588,
            thrust=(1-2.25577e-5*h)**4.25588) for h in range(0,20001,500)]
flight = dict(kg=kg,com=xyz([0]*3),inertia=xyz(inertia),axes=xyz([0]*3),alt_m=1000,
              speed_mps=225,throttle=.16,throttle_per_s=1,air=air,stations=stations,
              profile=profile,polars=polars,jets=[dict(points=jets)],dragArea=cd,
              hull=hull)

# Keep the captured normals in the SP2 coordinate system, including hard edges.
joints = {63:0,64:1,35:2,33:3,88:4,65:7,66:8,67:9,68:10}
owners = {i:j for j,i in enumerate(ids)}
owners.update({63:0,64:1,65:0,66:1,67:0,68:1,88:4})
palette = [p.get("color")[:6] for p in craft.find("Theme") if p.get("hidden")!="true"]
batches = {}
triangles = 0


def add(color,owner,joint,pivot,axis,vertices,normals):
    batch = batches.setdefault((color,owner,joint),dict(color=color,owner=owner,joint=joint,
                                pivot=np.round(pivot,7).tolist(),axis=np.round(axis,7).tolist(),rows=[]))
    batch["rows"].append(np.column_stack((vertices-pivot,normals)))


# SP2 text projectors are invisible volumes in the designer. Their meshes
# must never be treated as white aircraft panels or as decal receivers.
# Keep only the per-renderer projector flags for archived geometry streams.
renderers = {}
if (folder/"audit.txt").exists():
    for line in (folder/"audit.txt").read_text(encoding="utf-8-sig").splitlines():
        if line and line[0].isdigit():
            pid = int(line.split()[0])
        if line.startswith(" render ") and "on=True" in line and " v=0 " not in line:
            renderers.setdefault(pid, deque()).append(line.split()[1].startswith("PartMeshDecal"))
else:
    mask = json.loads((folder/"projectors.json").read_text())
    if mask["sha256"] != hashlib.sha256((folder/"geometry.bin").read_bytes()).hexdigest():
        raise ValueError("Projector flags belong to another export")
    renderers = {int(i): deque(flags) for i, flags in mask["parts"].items()}
projectors = 0
bounds = {}
skin = []
for i,k,mat,verts,faces,runs in read(folder/"geometry.bin"):
    if k in ("bounds","render") and renderers[i].popleft():
        projectors += len(faces) if faces is not None else 0
        continue
    if k=="bounds":bounds.setdefault(i,[]).append(mat.astype(float))
    if k!="render":continue
    matrix = mat[:3,:3].astype(float)
    points = verts[:,:3]@matrix.T+mat[:3,3]-origin
    normals = verts[:,3:]@np.linalg.inv(matrix)
    if np.linalg.det(matrix)<0:faces = faces[:,[0,2,1]]
    x,y,z = points[faces].transpose(1,0,2)
    cross = np.cross(y-x,z-x)
    keep = np.linalg.norm(cross,axis=1)>1e-12
    triangles += int(keep.sum())
    joint = joints.get(i,-1)
    pivot = point(i) if joint>=0 else np.zeros(3)
    axis = rotation(i).apply([1,0,0])
    if axis[0]<0:axis *= -1
    if i in (35,33):axis = np.array([1.,0,0])
    if i==88 and axis[1]>0:axis *= -1
    if i in (63,64) and len(faces)==304:joint = 18+joints[i]
    if parts[i].get("partType")=="GearBay-1":
        joint = 11+len(profile["doors"])
        pivot = mat[:3,3]-origin
        anim = parts[i].find("Animator.State")
        end = list(anim)[-1]
        angle = np.degrees(2*np.arctan2(*vec(end[0].get("rotation"))[[2,3]]))
        axis = mat[:3,2].astype(float)
        axis /= np.linalg.norm(axis)
        undo = Rotation.from_rotvec(-axis*np.radians(angle))
        points = pivot+undo.apply(points-pivot)
        normals = undo.apply(normals)
        cross = undo.apply(cross)
        profile["doors"].append(dict(pos=xyz(pivot),duration=float(anim.get("animationDuration")),
            angle=angle,openAt=float(end.get("percent"))))
    skin.append((i,points[faces[keep]],joint,pivot,axis))
    slots = [int(x) for x in parts[i].get("materials").split(",")]
    colors = np.zeros(len(faces),int)
    for start,slot in runs:
        colors[start:] = slots[slot] if slot<len(slots) else slots[0]
    for slot in np.unique(colors[keep]):
        subset = keep&(colors==slot)
        f = faces[subset]
        n = normals[f].copy()
        bad = ~(np.linalg.norm(n,axis=2)>1e-7)
        n[bad] = np.broadcast_to(cross[subset,None,:],n.shape)[bad]
        n /= np.linalg.norm(n,axis=2)[:,:,None]
        color = palette[slot] if slot>=0 else "242528"
        add(color,owners.get(i,-1),joint,pivot,axis,points[f].reshape(-1,3),n.reshape(-1,3))

# Original revolved hardware for the stock engine and store anchors.
def shell(i,owner,color,profile):
    for (z,r),(end,r2) in zip(profile,profile[1:]):
        t = np.linspace(0,np.pi*2,33)
        radial = np.column_stack((np.cos(t),np.sin(t),np.zeros_like(t)))
        first = radial*r+[0,0,z]
        second = radial*r2+[0,0,end]
        n = radial*(end-z)+[0,0,r-r2]
        n /= np.linalg.norm(n,axis=1)[:,None]
        vtx = np.stack((first[:-1],first[1:],second[:-1],first[1:],second[1:],second[:-1]),1)
        ns = np.stack((n[:-1],n[1:],n[:-1],n[1:],n[1:],n[:-1]),1)
        add(color,owner,-1,np.zeros(3),np.zeros(3),vtx.reshape(-1,3)+point(i),ns.reshape(-1,3))


# Wheel center offsets belong to the assembly, including the nose fork.
for leg,i in zip(profile["legs"],(38,50,51)):
    wheels = [mat for mat in bounds[i] if abs(np.linalg.norm(mat[:3,1])-.647)<.01]
    if not wheels:raise ValueError("Missing tire")
    center_wheel = np.mean([mat[:3,3] for mat in wheels],axis=0)
    offset = center_wheel-vec(parts[i].get("position"))
    axle = (wheels[0][:3,3]-center_wheel)[0] if len(wheels)>1 else offset[0]
    offset[0] = 0
    leg.update(twin=len(wheels)>1,width=float(np.linalg.norm(wheels[0][:3,0])),axle=float(axle))
    for key in leg["keys"]:
        orient = Rotation.from_quat(list(key["orientation"].values()))
        key["p"] = xyz(np.array(list(key["p"].values()))+orient.apply(offset))
from SeablazeDetails import details
details(parts,profile,origin,skin,bounds,owners,stores,palette,add,shell,batches)
for batch in batches.values():
    rows,idx = np.unique(np.concatenate(batch.pop("rows")).round(7),axis=0,return_inverse=True)
    if not np.isfinite(rows).all():raise ValueError("Non-finite mesh")
    if batch["color"] in ("76FFF0","F53131"):batch["finish"]="Lamp"
    if batch["color"]=="242528":batch["finish"]="Glass"
    batch.update(xyz=rows[:,:3].ravel().tolist(),normals=rows[:,3:].ravel().tolist(),indices=idx.ravel().tolist())
assert triangles+projectors == json.loads((folder/"geometry.json").read_text())["triangles"]
assert {b["joint"] for b in batches.values()} == set(range(-1,20))-{5,6}
report = dict(support=[p.name for p in args.support],record=log.name,source=hashlib.sha256(xml.read_bytes()).hexdigest(),samples=len(a),
              clean=int(clean.sum()),straight=int(straight.sum()),fit=int(fit.sum()),mass=kg,
              inertia=inertia.tolist(),origin=origin.tolist(),surfaceAreas={str(i):area[i] for i in ids},
              lift=[l0,la,le,ld],pitch=[p0,pa,pe,pd],roll=[ra,rd],drag=cd,jets=jets,burn=burn,
              wingPeak=wing_peak,body=extra,induced=induced,
              yawCommands=int(np.count_nonzero(a.yaw[clean])),flapCommands=int(np.count_nonzero(a.flaps)),
              triangles=triangles,projectorTriangles=projectors,batches=len(batches),speed=[v[clean].min(),v[clean].max()],
              alpha=[a.alpha[clean].min(),a.alpha[clean].max()])
# Longitudinal reconstruction on the same samples, excluding unobserved sideslip.
area_l = wing_l+tail_l+np.interp(a.alpha,[r["deg"] for r in hull],[r["cl"] for r in hull])
area_d = base_drag+induced*(wing_l/wing_slope)**2+np.interp(abs(a.alpha),[r["deg"] for r in hull],[r["cd"] for r in hull])
pred = q*(area_l*np.cos(alpha)+area_d*np.sin(alpha))/(9.81*m)
report["normalGAbsoluteError"] = np.percentile(abs(pred-a.g)[straight],[50,90]).tolist()
def save(path,obj):
    path.write_text(json.dumps(obj,indent=2,allow_nan=False)+"\n")

vehicle_path = resources/"Vehicles/af20.json"
vehicle = json.loads(vehicle_path.read_text())
mechanism = vehicle["mechanism"]
mechanism.update(gearSeconds=5,surfaces=["WingL","WingR","TailL","TailR","Fin"])
mechanism["actuators"] = mechanism["actuators"][:5]
mechanism["actuators"][4]["station"] = "Fin"
vehicle["hardpoints"] = []
for j,(source,name) in enumerate([("Heat","BlazeIR"),("Active","BlazeAR")]):
    spec = json.loads((resources/f"Weapons/{source}.json").read_text())
    rack = profile["stores"][2*j]
    spec.update(id=name,label="IR Blaze" if not j else "AR Blaze",model=name,
                order=13+j,length=3.08 if not j else 2.76,span=.48 if not j else .72,tags=["blaze"])
    spec["store"].update(mass=rack["kg"],area=rack["dragArea"])
    save(resources/f"Weapons/{name}.json",spec)
    mesh = []
    for batch in batches.values():
        if batch["owner"]!=20+2*j:continue
        pos = np.reshape(batch["xyz"],(-1,3))-point(stores[2*j])
        mesh.append(dict(batch,owner=-1,xyz=pos.round(7).ravel().tolist()))
    (resources/f"{name}.bytes").write_text(json.dumps(dict(batches=mesh),separators=(",",":"),allow_nan=False))
    for _ in range(2 if not j else 6):
        vehicle["hardpoints"].append(dict(mount="External",load=name,allowed=[name,"Glide","Bomb"],tags=["standard-missile"]))
gun = parts[73].find("Gun.State")
vehicle["cannon"] = dict(ammo="APDS20",muzzle=xyz(point(73)+[0,0,.595]),
                         capacity=int(gun.get("ammoCount")),interval=round(50/float(gun.get("roundsPerSecond"))),
                         burst=int(gun.get("burstCount")),pause=round(50*float(gun.get("timeBetweenBursts"))),
                         spread=float(gun.get("spread")))
save(vehicle_path,vehicle)
save(resources.parents[3]/"Docs/FighterChecks/SeablazeFit.json",report)
print(json.dumps(report,indent=2))
for name,obj in [("Seablaze",dict(batches=list(batches.values()))),("SeablazeFlight",flight)]:
    (resources/(name+".bytes")).write_text(json.dumps(obj,separators=(",",":"),allow_nan=False))
