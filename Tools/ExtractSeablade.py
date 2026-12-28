"""Convert an SP2 XML 27 snapshot to original Unity mesh batches and a part ledger."""
from pathlib import Path
import argparse
import hashlib
import json
import xml.etree.ElementTree as ET
import numpy as np
from scipy.spatial.transform import Rotation

ROOT = Path(__file__).resolve().parents[1]
ORIGIN = np.array([0., 3.8539, -1.5])
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("craft", type=Path)
source = parser.parse_args().craft.read_bytes()
craft = ET.fromstring(source)
model = {"XFA Seablade 6.1":"Seablade", "XFA Recon":"Recon", "S-70 Spear":"S70"}[craft.get("name")]
recon, spear = model == "Recon", model == "S70"
if craft.get("xmlVersion") != "27":
    raise ValueError("Expected XML 27")
parts = {int(p.get("id")): p for p in craft.findall("Assembly/Parts/Part")}
spec = craft.find("Specifications").attrib
if len(parts) != int(spec["PartCount"]):
    raise ValueError("Missing or repeated part ID")
palette = [m.get("color")[:6] for m in craft.find("Theme") if m.get("hidden") != "true"]
links = {i: [] for i in parts}
for edge in craft.find("Assembly/Connections"):
    a, b = int(edge.get("partA")), int(edge.get("partB"))
    links[a].append(b)
    links[b].append(a)


def vec(value):
    return np.fromstring(value, sep=",")


def rotation(node):
    x, y, z = vec(node.get("rotation"))
    return Rotation.from_euler("zxy", [z, x, y], degrees=True)


# Parts are already mirrored. Connections specify joints, not another pose.
poses = {}
for body in craft.find("Assembly/Bodies"):
    for i in map(int, body.get("partIds").split(",")):
        p = parts[i]
        parent = rotation(body)
        poses[i] = (vec(body.get("position")) + parent.apply(vec(p.get("position"))) - ORIGIN,
                    parent * rotation(p))


markers = {p.get("name"):poses[i][0]+ORIGIN for i,p in parts.items() if p.get("name")}
if recon or spear:
    origin = markers["Center of Mass"]
    poses = {i:(pos+ORIGIN-origin, rot) for i,(pos,rot) in poses.items()}
    ORIGIN = origin


def point(i, v=(0, 0, 0)):
    pos, rot = poses[i]
    return pos + rot.apply(np.asarray(v) * vec(parts[i].get("scale", "1,1,1")))


def paint(i, slot=0):
    return palette[int(parts[i].get("materials").split(",")[slot])]


batches = {}
# Static members share a draw batch only inside the same detachable group.
owners = {26:0,19:1,37:2,35:3,34:4,23:5} if recon else {
    15:0,12:1,35:2,33:3,44:4,54:4,43:5,48:5,16:6,23:7}
if not spear and not recon:
    for n,key in enumerate((11,85,91,97,103,109)):
        for member in [key]+[m for m in links[key] if parts[m].get("partType").startswith("Missile")]:
            owners[member]=20+n
    for side,wing in enumerate((15,12)):
        for m in links[wing]:
            if parts[m].get("partType").startswith("Pylon"): owners[m]=side
roles = {}
areas = {}
hinges = {}


def shell(rings, color, joint=-1, reverse=False, caps=True):
    """Stitch consistently ordered rings, splitting cap normals from the skin."""
    xyz, faces = batches.setdefault((color, joint, -1 if spear else owners.get(i,-1)), ([], []))
    n = len(rings[0])
    start = len(xyz)
    def tri(a, b, c):
        faces.extend([a, c, b] if reverse else [a, b, c])
    for ring in rings:
        xyz.extend(ring)
    for k in range(start, len(xyz)-n, n):
        for j in range(n):
            a, b = k+j, k+(j+1) % n
            tri(a, b, a+n)
            tri(b, b+n, a+n)
    if caps:
        for ring in [rings[0][::-1], rings[-1]]:
            k = len(xyz)
            xyz.extend(ring)
            for j in range(1, n-1):
                tri(k, k+j, k+j+1)


def oval(x, y, rx, ry, z, count=24):
    return [[x+rx*np.cos(t), y+ry*np.sin(t), z] for t in np.arange(count)*2*np.pi/count]


def tube(i, rings, color, count=24, caps=True):
    shell([point(i, oval(0, 0, radius, radius, z, count)) for z, radius in rings], color, caps=caps)


def rectangle(w, h, z):
    return [[-w, -h, z], [w, -h, z], [w, h, z], [-w, h, z]]


def fuselage(i, state):
    if state.get("version") != "4":
        raise ValueError(f"{i}: expected slice fuselage v4")
    rings = []
    for t, section in zip(np.linspace(-.5, .5, len(state)), state):
        w, h = vec(section.get("size"))/2
        corner = vec(section.get("cornerRadii"))
        points = []
        for j, (sx, sy) in enumerate([(1,1), (-1,1), (-1,-1), (1,-1)]):
            radius = np.clip(corner[[1,0,3,2][j]], .04, .998)
            for a in np.linspace(j*np.pi/2, (j+1)*np.pi/2, 8):
                x = sx*(1-radius)+radius*np.cos(a)
                y = sy*(1-radius)+radius*np.sin(a)
                x *= 1 + .5*y*float(section.get("trapezium"))
                points.append([x*w, y*h, 0])
        rings.append(point(i, np.asarray(points)+t*vec(state.get("offset"))))
    if recon or spear:
        glass = recon and i in (63,72,73,74)
        roles[i] = "canopy" if glass else "loft"
        shell(rings, "20394D" if glass else paint(i))
        return
    glass = i in (53,55,56)
    roles[i] = "canopy" if glass else "duct" if i in (13,14,18,19,20,21,22,24) else "loft"
    shell(rings, "20394D" if glass else paint(i), caps=i not in (18,19))
    if i in (18,19):
        lip = rings[-1]
        mid = np.mean(lip, axis=0)
        throat = mid + .86*(lip-mid)
        shell([lip, throat], palette[2], caps=False)
        shell([throat, throat-[0,0,.29]], "111923")
    if i in (53,55):
        rim = rings[0]
        ring = rim + .022*(rim-rim.mean(axis=0))
        shell([ring, ring+[0,0,.045]], palette[4], caps=False)


def panel(i, state):
    if state.get("version") != "3":
        raise ValueError(f"{i}: expected wing v3")
    x, z, c = np.array([[float(s.get(key)) for key in ("position","offset","scale")] for s in state]).T
    # Integrate each trapezoid's quarter-chord line with chord weighting.
    terms = []
    for a, b in zip(x, x[1:]):
        for u, weight in [(a,1), ((a+b)/2,4), (b,1)]:
            chord = np.interp(u, x, c)
            terms.append((weight*(b-a)*chord/6, point(i, [u,0,np.interp(u,x,z)+chord/4])))
    weights, centers = zip(*terms)
    areas[i] = sum(weights), np.average(centers, axis=0, weights=weights)
    roles[i] = "main" if i in (12,15) else "stabilator" if i in (33,35) else "dorsal" if i in (43,44) else "ventral"
    if spear or recon:
        roles[i] = "fixed panel" if spear else {19:"main",26:"main",34:"fin",35:"tail",37:"tail"}[i]
    cuts = []
    breaks = set(x)
    for child in links[i]:
        part = parts[child]
        if not part.get("partType").startswith("ControlSurface"):
            continue
        control = part[0]
        lo, hi = vec(control.get("range"))
        za, zb = vec(control.get("startPos"))
        channel = part.find("InputController.State").get("input")
        roles[child] = channel
        joint = {"Roll": 0 if i==15 else 1, "Yaw":4 if i==44 else 5}.get(channel,-1)
        if spear:
            joint = -1
        if recon:
            joint = {26:0,19:1,37:2,35:3,34:4}[i]
        if channel=="Flaps" and not spear:
            joint={65:7,66:8,67:9,68:10}[child]
        if joint >= 0:
            anchor = point(i,[lo,0,za])
            axis = point(i,[hi,0,zb])-anchor
            if channel in ("Roll","Pitch","Flaps") and axis[0]>0:
                axis = -axis
            if recon and channel=="Yaw" and axis[1]<0:
                axis = -axis
            hinges[joint] = anchor, axis
        cuts.append((lo,hi,za,zb,control.tag=="Slat.State",joint))
        breaks.update([lo,hi])
    joint = {33:3,35:2}.get(i,-1) if model=="Seablade" else -1
    if joint >= 0:
        hub = next(k for k in links[i] if parts[k].find("JointRotator.State") is not None)
        hinges[joint] = point(hub), [-1,0,0]
    # Thickness follows the recorded NACA family. Hinge cuts retain the local section depth.
    thickness = []
    for section in state:
        thickness.append(.09 if section.get("airfoil")=="Symmetric" else int(section.get("airfoil")[-2:])*.01 if section.get("airfoil") else thickness[-1])
    def section_at(u, lo, hi):
        chord = np.interp(u,x,c)
        lead = np.interp(u,x,z)+chord/2
        f = np.linspace(lo,hi,16)
        depth = chord*np.maximum(.001,5*np.interp(u,x,thickness)*(
            .2969*np.sqrt(f)-.126*f-.3516*f*f+.2843*f**3-.1015*f**4))
        curve = .08*chord*f*(1-f)*(1 if i in (12,19) else -1 if i in (15,26) else 0)
        return point(i,[[u,yy,lead-chord*ff] for yy,ff in
            zip(np.r_[curve+depth,(curve-depth)[::-1]], np.r_[f,f[::-1]])])
    for a,b in zip(sorted(breaks), sorted(breaks)[1:]):
        limits = np.array([[0.,0.],[1.,1.]])
        def segment(lower,upper,color,index):
            shell([section_at(a+.001,lower[0],upper[0]),section_at(b-.001,lower[1],upper[1])],
                  color,index,reverse=True)
        for lo,hi,za,zb,slat,index in cuts:
            if not lo < (a+b)/2 < hi:
                continue
            u = [a,b]
            cut = .5+(np.interp(u,x,z)-np.interp(u,[lo,hi],[za,zb]))/np.interp(u,x,c)
            cut = np.clip(cut,.04,.96)
            if slat:
                segment(limits[0],cut-.002,paint(i,1),index)
                limits[0] = cut+.002
            else:
                segment(cut+.002,limits[1],paint(i,1),index)
                limits[1] = cut-.002
        segment(*limits,paint(i),joint)

for i,p in parts.items():
    kind = p.get("partType")
    if (recon or spear) and p.get("name","").startswith(("Center of","ANT")):
        roles[i] = p.get("name")
    elif spear and i in (15,16,17,18,21,28,29,55,57,58,64,65,74,86,87,90,91,102,105):
        roles[i] = "live turret"
    elif spear and i in (30,32,73,78,31,46,47,66,71,72,76,77):
        roles[i] = "live turbine"
    elif kind.startswith("JFuselage"):
        fuselage(i,p.find("JFuselage.State"))
    elif kind == "JWing-1":
        panel(i,p.find("JWing.State"))
    elif recon or spear:
        roles.setdefault(i,"internal or omitted")
        if kind=="PropellerAssembly-1":
            roles[i]="contra-rotating propeller"
            prop=p.find("PropellerAssembly.State")
            radius=float(prop.get("defaultDiameter"))*float(prop.get("size"))/2
            for joint,z in [(5,-.13),(6,-.52)]:
                pivot=point(i)+[0,0,z]
                hinges[joint]=pivot,[0,0,1]
                for angle in np.linspace(0,360,int(prop.get("bladeCount")),endpoint=False):
                    rot=Rotation.from_euler("z",angle,degrees=True)
                    def blade(y,w,lead):
                        section=np.array(oval(0,0,w,.028,y,10))
                        section=Rotation.from_euler("z",(.46 if joint==5 else -.46)).apply(section)
                        return pivot+rot.apply(np.c_[section[:,0]+lead,section[:,2],-section[:,1]])
                    shell([blade(.54,.075,0),blade(.96,.15,.03),blade(radius*.94,.11,.14),
                           blade(radius,.045,.18)],"26343D",joint)
        if kind=="Targeting-Pod-Lite":
            tube(i,[(-.24,.17),(.07,.24),(.22,.15)],"20394D")
    elif kind.startswith("Engine-"):
        roles[i] = "jet"
        engine = p.find("JetEngine.State")
        radius = float(engine.get("size"))*.49
        tube(i,[(-2.87,radius),(-1.3,radius),(.8,.49)],paint(i))
        tube(i,[(-3.62,.437),(-3.14,.522),(-2.85,radius)],paint(i,1),20,False)
        tube(i,[(-3.62,.437),(-3.62,.387),(-3.23,.345)],"191F25",20,False)
        tube(i,[(-3.25,.35),(-3.2,.35)],"090D14")
        tube(i,[(-3.49,.065),(-3.26,.162)],paint(i,2))
    elif kind.startswith("Pylon"):
        roles[i] = "rail"
        shell([point(i,rectangle(.054,h,z)) for z,h in [(-.68,.072),(.36,.14),(.67,.04)]],paint(i))
    elif kind == "Missile-Procedural":
        roles[i] = "cosmetic store"
        tube(i,[(-1.39,.06),(1.2,.061),(1.41,.039)],paint(i))
        tube(i,[(1.41,.039),(1.51,.01)],paint(i,3))
    elif kind.endswith("-Fins"):
        roles[i] = "store fins"
        detail = p[0]
        n = int(detail.get("symmetry"))
        for j in range(n):
            angle = float(detail.get("angle"))+360*j/n
            rot = Rotation.from_euler("z",angle,degrees=True)
            h = .07*float(detail.get("height"))+.055
            outline = [[-.006,.048,-.13],[.006,.048,-.13],[.006,h,-.13],[-.006,h,-.13]]
            shell([point(i,rot.apply(outline)),point(i,rot.apply(rectangle(.006,.006,.134)+np.array([0,.058,0])))],paint(i))
    elif kind.endswith("Greeble-Missile"):
        roles[i] = "store band"
        tube(i,[(-.021,.063),(.021,.063)],paint(i),16)
    elif kind.startswith("GearBay"):
        roles[i]="animated door"
        continue

    elif kind.startswith("Countermeasure"):
        roles[i] = "blank cover"
        shell([point(i,rectangle(.11,.04,z)) for z in (-.17,.17)],paint(i,2))
    elif kind.startswith(("GearLeg","JWheel")):
        roles[i] = "retracted"
    elif kind.startswith("ModifierWindow"):
        roles[i] = "opening represented by glass or nozzle"
    elif kind.startswith("SmallRotator"):
        roles[i] = "pitch hinge"
    elif kind.startswith(("Seat","FlightComputer")):
        roles[i] = "internal"

expected = set() if spear else set(range(7)) if recon else set(range(11))-{6}
if roles.keys()!=parts.keys() or set(hinges)!=expected:
    raise ValueError(f"Unmapped parts {parts.keys()-roles.keys()} or incomplete hinges")
if abs(sum(row[0] for row in areas.values())-float(spec["WingArea"]))>.01:
    raise ValueError("Area convention changed")

# Fit source wheel keyframes to the authored deployed wheel centers.
if not spear:
    def xyz(v):
        return dict(zip("xyz",np.asarray(v).round(6).tolist()))
    path = ROOT/"Docs/Fighter"/("Recon" if recon else "")/"Systems.json"
    systems = json.loads(path.read_text())
    legs = []
    for leg,wheel in ([(50,51),(52,53),(31,32)] if recon else [(37,38),(49,50),(40,51)]):
        frames = [(float(f.get("percent")),vec(w.get("position"))) for f in
                  parts[leg].find("Animator.State") for w in f if w.get("element")=="Wheel"]
        pivot = point(leg)
        length = np.linalg.norm(point(wheel)-pivot)/np.linalg.norm(frames[-1][1])
        keys = [dict(t=t,p=xyz(pivot+poses[leg][1].apply(pos*length))) for t,pos in frames]
        # Extend the Recon nose oleo to level the loaded stance on the AF ground plane.
        extension = .335 if recon and leg==31 else 0
        keys[-1]["p"] = xyz(point(wheel)-np.array([0,extension,0]))
        settings = parts[wheel].find("JWheelAssembly.State")
        legs.append(dict(pivot=xyz(pivot),keys=keys,steer=float(settings.get("turningAngle")),
                         radius=.25*float(settings.get("size")),duration=float(parts[leg].find("Animator.State").get("animationDuration"))))
    systems["legs"]=legs
    systems["doors"]=[dict(pos=xyz(point(i)),duration=float(p.find("Animator.State").get("animationDuration")))
                      for i,p in parts.items() if p.get("partType")=="GearBay-1"]
    path.write_text(json.dumps(systems,indent=2)+"\n")

out = []
for (color, joint, owner),(vertices,faces) in batches.items():
    pivot, axis = hinges.get(joint, (np.zeros(3), np.zeros(3)))
    xyz = (np.array(vertices)-pivot).round(5)
    if spear or recon:
        # A slice tapering to a line collapses its cap and part of the skin.
        triangles = np.array(faces).reshape(-1,3)
        a,b,c = xyz[triangles].transpose(1,0,2)
        keep = np.linalg.norm(np.cross(b-a,c-a),axis=1)>1e-10
        faces = triangles[keep].flatten().tolist()
    out.append(dict(owner=owner,color=color, joint=joint, xyz=xyz.flatten().tolist(),
                    indices=faces, pivot=np.round(pivot,6).tolist(), axis=np.round(axis,6).tolist()))
bounds = np.concatenate([np.array(b[0]) for b in batches.values()])
print("Mesh XYZ extents",np.ptp(bounds,axis=0), "triangles",sum(len(b["indices"])//3 for b in out))
for group in ([(i,) for i in areas] if recon or spear else [(12,), (33,), (43,48)]):
    weights, points = zip(*(areas[i] for i in group))
    print(group,sum(weights),np.average(points,axis=0,weights=weights))
target = ROOT/f"Assets/AzureFront/Lab/Resources/{model}.bytes"
target.write_bytes(json.dumps(dict(batches=out),separators=(",",":"),allow_nan=False).encode())
ledger = dict(sha256=hashlib.sha256(source).hexdigest(),origin=ORIGIN.tolist(),specifications=spec,
              palette=palette,extents=np.ptp(bounds,axis=0).round(5).tolist(),parts=[])
for i,p in sorted(parts.items()):
    row = dict(id=i,kind=p.get("partType"),role=roles[i],pair=p.get("symmetryId"),links=links[i],
               root=point(i).round(6).tolist(),rotation=p.get("rotation"),slots=p.get("materials"))
    if i in areas:
        row.update(area=round(areas[i][0],7),quarterChord=areas[i][1].round(6).tolist())
    for child in p:
        if child.tag in ("JetEngine.State","JointRotator.State","InputController.State","BrakeFlap.State",
                         "FowlerFlap.State","Slat.State","StandardFlap.State"):
            row.setdefault("controls",[]).append(dict(kind=child.tag,**child.attrib))
    ledger["parts"].append(row)
(ROOT/f"Docs/Fighter/{model}.json").write_text(json.dumps(ledger,indent=2)+"\n",encoding="utf-8")
