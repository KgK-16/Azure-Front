"""Bake original fittings and surface-conforming markings from the AF-20 design."""
import numpy as np
from scipy.spatial.transform import Rotation


def vector(s):
    return np.fromstring(s, sep=",")


def rectangle(x,y,w,h):
    return np.array([[x,y],[x+w,y],[x+w,y+h],[x,y+h]])


def shapes(state):
    width,height,_ = vector(state.get("size"))
    if state.get("decalId")=="Default":
        yield rectangle(-width/2,-height/2,width,height)
    elif state.get("decalId"):
        yield np.array([[-width/2,-height/2],[width/2,-height/2],[0,height/2]])
    else:
        # Compact block lettering. Each row becomes a set of clipped strips.
        alphabet = dict(A="0E11111F111111",N="11191915131311",F="1F10101E101010",
            S="0F10100E01011E",T="1F040404040404",E="1F10101E10101F",
            P="1E11111E101010",I="0E04040404040E",K="11121418141211",O="0E11111111110E")
        alphabet.update({"0":alphabet["O"],"5":"1F101E0101011E","1":"040C040404040E"," ":"00"*7})
        text = state.get("text")
        unit = min(float(state.get("fontSize"))*.009,height/7,width/(len(text)*6))
        for index,ch in enumerate(text):
            for row,mask in enumerate(bytes.fromhex(alphabet[ch])):
                left = None
                for col in range(6):
                    if mask & (32>>col>>1):
                        if left is None:left = col
                    elif left is not None:
                        yield rectangle((index*6+left-len(text)*3+.5)*unit,(2.5-row)*unit,(col-left)*unit,unit)
                        left = None


def clip(poly,axis,offset):
    out = []
    prev = poly[-1]
    a = prev@axis-offset
    for p in poly:
        b = p@axis-offset
        if (a<0)!=(b<0):out.append(prev+(p-prev)*(a/(a-b)))
        if b>=0:out.append(p)
        prev,a = p,b
    return out


def markings(parts,origin,skin,owners,add):
    for i,part in parts.items():
        if "Decal" not in part.get("partType"):continue
        state = part[1]
        targets = {int(x) for x in part[0].get("partIds","").split(",") if x}
        basis = Rotation.from_quat(vector(state.get("rotation"))).as_matrix()
        center = vector(state.get("position"))-origin
        depth = vector(state.get("size"))[2]+float(state.get("penetration"))
        polygons = list(shapes(state))
        low = np.array([p.min(0) for p in polygons])
        high = np.array([p.max(0) for p in polygons])
        count = 0
        for pid,triangles,joint,pivot,axis in skin:
            if targets and pid not in targets:continue
            local = (triangles-center)@basis
            normals = np.cross(local[:,1]-local[:,0],local[:,2]-local[:,0])
            normals /= np.linalg.norm(normals,axis=1)[:,None]
            lo,hi = local.min(1),local.max(1)
            use = (hi[:,2]>=0)&(lo[:,2]<=depth)&(normals[:,2]<-.02)
            if i==87:use = (hi[:,2]>=0)&(lo[:,2]<=depth)
            use &= ((hi[:,:2]>=low.min(0))&(lo[:,:2]<=high.max(0))).all(1)
            for n in np.flatnonzero(use):
                for idx in np.flatnonzero(((high>=lo[n,:2])&(low<=hi[n,:2])).all(1)):
                    poly = local[n]
                    box = polygons[idx]
                    for a,b in zip(box,np.roll(box,-1,axis=0)):
                        edge = np.array([a[1]-b[1],b[0]-a[0],0])
                        poly = clip(poly,edge,a@edge[:2])
                        if len(poly)<3:break
                    for sign,z in [(1,0),(-1,-depth)]:
                        if len(poly)>=3:poly = clip(poly,np.array([0,0,sign]),z)
                    if len(poly)<3:continue
                    normal = normals[n]@basis.T
                    lift = .003 if i in (123,125) else .005 if state.get("text") else .0015
                    world = np.array(poly)@basis.T+center+normal*lift
                    points = np.array([[world[0],a,b] for a,b in zip(world[1:],world[2:])])
                    area = np.cross(points[:,1]-points[:,0],points[:,2]-points[:,0])
                    points = points[np.linalg.norm(area,axis=1)>1e-10].reshape(-1,3)
                    if len(points):
                        add(state.get("color"),owners.get(pid,-1),joint,pivot,axis,points,np.broadcast_to(normal,points.shape))
                        count += len(points)//3
        if not count:raise ValueError(f"No receiving surface for marking {i}")


def details(parts,profile,origin,skin,bounds,owners,stores,palette,add,shell,batches):
    markings(parts,origin,skin,owners,add)
    def box(mat,color,owner=-1,scale=(1,1,1)):
        axes = mat[:3,:3]*scale
        for d in range(3):
            u,v = axes[:,(d+1)%3]/2,axes[:,(d+2)%3]/2
            for sign in (-1,1):
                center = mat[:3,3]-origin+sign*axes[:,d]/2
                n = sign*axes[:,d]/np.linalg.norm(axes[:,d])
                if np.cross(u,v)@n<0:u = -u
                points = center+np.array([-u-v,u-v,u+v,-u-v,u+v,-u+v])
                add(color,owner,-1,np.zeros(3),np.zeros(3),points,np.broadcast_to(n,points.shape))

    for i,part in parts.items():
        kind = part.get("partType")
        if kind.startswith(("Pylon","Countermeasure","Gun-","Seat-","FormationLight","BeaconLight")):
            color = palette[int(part.get("materials").split(",")[0])]
            for mat in bounds.get(i,[])[:2]:
                box(mat,color if "Light" in kind else "373737" if i in (61,73,121,122) else "9397A0",
                    (0 if mat[0,3]<0 else 1) if abs(mat[0,3])>1.7 else 4 if i in (44,78) else -1)
    for j,i in enumerate((16,23)):
        shell(i,7+j,"515660",[(-2.87,.42),(-2.55,.54),(-2.25,.53)])
        shell(i,7+j,"15191D",[(-2.24,.001),(-2.24,.37),(-2.87,.38),(-2.87,.42)])
    for j,i in enumerate(stores):
        ir = j<2
        r = .065 if ir else .14
        z = 1.405 if ir else 1.02
        shell(i,20+j,"F0F1F6",[(-z,.001),(-z,r),(z,r),(z+(.21 if ir else .59),.014)])
        shell(i,20+j,"3F3F3F",[(z-.07,r+.002),(z,r+.002)])
        shell(i,20+j,"DFBA00",[(.24,r+.002),(.29,r+.002)])
        for k in (i+1,i+2) if i>=131 or i==91 else {43:(45,47),11:(25,27),41:(42,109)}[i]:
            for mat in bounds[k]:box(mat,"9397A0",20+j,(1,1,1))
