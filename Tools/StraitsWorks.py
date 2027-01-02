"""Civil authoring in km east/south from the NW corner. See Docs/Decisions/Straits.md."""
import sys, json, gzip, struct
from pathlib import Path
import cv2 as cv
import numpy as np
from scipy import ndimage as ndi
from scipy.spatial import cKDTree
sys.path.append(str(Path(__file__).resolve().parents[1]/'Authoring/civil-deps'))
import shapely as geo
import shapely.affinity
from shapely import box, Polygon

unit = 1000/39.0625
plan = json.loads(Path(__file__).with_name('StraitsPlan.json').read_text())
sites = plan['sites']
sizes = plan['halfSizesAndFadeMetres']
routes = plan['routes']

def polygons(pieces):
    return [box(*p) if isinstance(p[0],(int,float)) else Polygon(p) for p in pieces]

def harbour(spec):
    shape = geo.union_all(polygons(spec['pieces']))
    if 'cuts' in spec:
        shape = shape.difference(geo.union_all(polygons(spec['cuts'])))
    if 'outer' in spec:
        shape = geo.union_all([shape,*polygons(spec['outer'])])
    assert shape.is_valid
    return spec['name'], Polygon(spec['land']), Polygon(spec['sea']), shape, spec.get('level',6)

ports = [harbour(spec) for spec in plan['ports']]

def reclaim(h):
    for spec,(name,land,sea,shape,level) in zip(plan['ports'],ports):
        x0,y0,x1,y1 = geo.union_all([land,sea,shape]).bounds
        a,b = np.floor((np.array([x0,y0])-3)*unit).astype(int)
        u,v = np.ceil((np.array([x1,y1])+3)*unit).astype(int)
        tile = h[b:v,a:u]
        y,x = np.mgrid[b:v,a:u]/unit
        def weight(poly,fade):
            mask = geo.contains_xy(poly,x,y).astype('u1')
            t = np.clip(1-cv.distanceTransform(1-mask,cv.DIST_L2,5)/(fade*unit),0,1)
            return t*t*(3-2*t)
        # Keep the natural offshore shelf and avoid rectangular rings of landfill.
        coast = np.clip((tile+2)/4,0,1)
        tile += weight(land,2.7)*coast*(level-tile)
        tile += weight(sea,.6)*np.minimum(-15-tile,0)
        tile[geo.contains_xy(shape,x,y)] = level
        # The road serving the mainland must not become an offshore causeway.
        for pad in polygons(spec.get('backfill',[])):
            tile[geo.contains_xy(pad,x,y)] = level
        print(name,'quay km',round(shape.length,2),'apron km2',round(shape.area,2))


def curve(line):
    # Round corners without shifting the junctions.
    p = np.array(line,dtype=float)*1000
    q = [p[0]]
    for a,b,c in zip(p,p[1:],p[2:]):
        if tuple(b) in joints:
            q.append(b)
            continue
        r = min(1750,.39*np.linalg.norm(a-b),.39*np.linalg.norm(c-b))
        t = np.linspace(0,1,31)[:,None]
        q.extend(b+r*((a-b)/np.linalg.norm(a-b)*(1-t)**2+(c-b)/np.linalg.norm(c-b)*t**2))
    q.append(p[-1])
    d = np.r_[0,np.cumsum(np.linalg.norm(np.diff(q,axis=0),axis=1))]
    s = np.linspace(0,d[-1],1+int(np.ceil(d[-1]/36)))
    return s,np.stack([np.interp(s,d,v) for v in np.array(q).T],axis=1)

joints = {tuple(np.array(p)*1000) for k,line in routes for p in (line[0],line[-1])}

def sample(h,p):
    return ndi.map_coordinates(h,(p[:,::-1]/39.0625).T,order=1)

def spans(flags):
    return np.flatnonzero(np.diff(np.r_[False,flags,False])).reshape(-1,2)

def layout(h):
    paths = []
    for kind,line in routes:
        # Split the profiles at common nodes so all incident grades agree.
        start = 0
        for i in range(1,len(line)):
            if tuple(np.array(line[i])*1000) not in joints: continue
            s,p = curve(line[start:i+1])
            start = i
            z = sample(h,p)
            ds = s[1]
            end = np.maximum(3,z[[0,-1]])
            limit = .058 if kind!='R' else .078
            if abs(end[1]-end[0]) > limit*s[-1]: raise ValueError((line,end))
            if kind=='T':
                floor = -140 if z.min()<0 else 3
                y = np.interp(s,[0,500,4500,s[-1]-4500,s[-1]-500,s[-1]],
                              [end[0],end[0],floor,floor,end[1],end[1]])
                tunnel = (s>=500)&(s<=s[-1]-500)
                bridge = np.zeros(len(s),bool)
            else:
                y = np.maximum(3,ndi.gaussian_filter1d(np.maximum(3,z),420/ds))
                for a,b in spans(z<0):
                    if b-a>4:
                        depth = np.minimum(s[a:b]-s[a],s[b-1]-s[a:b])
                        y[a:b] = 4+np.minimum(depth*.032,32)
                # A continuous grade envelope trades deep cuts for covered segments.
                rise = limit*s
                y[0],y[-1] = end
                y = np.minimum.accumulate(y-rise)+rise
                y = np.minimum.accumulate((y+rise)[::-1])[::-1]-rise
                y = ndi.gaussian_filter1d(y,130/ds)
                y = np.clip(y,np.maximum(end[0]-rise,end[1]+rise-rise[-1]),
                            np.minimum(end[0]+rise,end[1]-rise+rise[-1]))
                tunnel = ndi.binary_closing(z-y>40,iterations=5)
                for a,b in spans(tunnel):
                    if b-a<6: tunnel[a:b]=False
                bridge = ndi.binary_closing((z<0)|(y-z>24),iterations=4)&~tunnel
                # Stay on the apron at landings and avoid minor grade changes on level pads.
                for name,tag,cx,cy,angle,alt in sites:
                    w,l,_ = sizes[tag]
                    c,r = np.cos(np.deg2rad(angle)), np.sin(np.deg2rad(angle))
                    x,v = (p-np.rint(np.array([cx,cy])*unit)*39.0625).T
                    inside = np.maximum(abs(x*c-v*r)-w,abs(v*c+x*r)-l)<130
                    y[inside] = alt
                y[abs(z-6)<.01] = 6
                y[0],y[-1] = end
                y = np.minimum.accumulate(y-rise)+rise
                y = np.minimum.accumulate((y+rise)[::-1])[::-1]-rise
                y = np.maximum(y,np.maximum(end[0]-rise,end[1]+rise-rise[-1]))
                # A bridge must have a clear underside, including both banks.
                bridge &= (z<y-1.5)
                bridge = ndi.binary_opening(bridge,iterations=2)
                for a,b in spans(bridge):
                    if b-a<4: bridge[a:b]=False
            # Keep a level junction throat before grade changes begin.
            if kind!='T' and s[-1]>600:
                y = np.interp(s,np.linspace(95,s[-1]-95,len(y)),y)
                bridge &= z < y-1
            vec = np.gradient(p,axis=0)
            side = vec[:,::-1]*[1,-1]/np.linalg.norm(vec,axis=1)[:,None]
            paths.append((kind,s,p,side,y,tunnel,bridge))
    return paths


def pixels(path):
    return np.rint(path/39.0625).astype('i')

def grade_roads(h,paths,logs):
    # Project onto the nearest tangent, including the end of each bridge approach.
    marks = np.zeros_like(h,'u1')
    lines = []
    for kind,s,p,side,y,tunnel,bridge in paths:
        for i,j in spans(~(tunnel|bridge)):
            cv.polylines(marks,[pixels(p[i:j])],False,1,13)
        lines.append(np.column_stack((p,side,y,np.gradient(y,s),bridge,tunnel)))
    data = np.vstack(lines)
    data = data[(data[:,6]+data[:,7])==0]
    tree = cKDTree(data[:,:2])
    rows,cols = np.nonzero(marks)
    for start in range(0,len(rows),150000):
        i,j = rows[start:start+150000],cols[start:start+150000]
        xy = np.column_stack((j,i))*39.0625
        d,k = tree.query(xy,workers=4)
        q = data[k]
        ahead = np.einsum('ij,ij->i',xy-q[:,:2],q[:,[3,2]]*[-1,1])
        road = q[:,4]+q[:,5]*ahead.clip(-26,26)
        w = np.clip((255-d)/170,0,1)
        # Continue a short landing under the first deck or portal.
        w *= np.clip((106-abs(ahead))/45,0,1)
        road = np.where(abs(ahead)>42,np.minimum(road,h[i,j]),road)
        h[i,j] += (road-h[i,j])*w*w*(3-2*w)
    # Pin only the roadbed and immediate shoulders in the split hierarchy.
    cv.erode(marks,np.ones((7,7),'u1'),dst=marks)
    np.packbits(marks).tofile(logs/'roads.mask')

def protect(free,logs):
    mask = np.fromfile(logs/'roads.mask','u1')
    free[np.unpackbits(mask,count=free.size).reshape(free.shape)[::-1]!=0] = 0

def chart(filename,paths):
    image = cv.imread(str(filename))
    scale = (image.shape[0]-1)/500000
    for _,_,_,shape,_ in ports:
        for poly in geo.get_parts(shape):
            cv.fillPoly(image,[np.rint(np.array(r.coords)*1000*scale).astype('i')
                               for r in [poly.exterior,*poly.interiors]],(122,133,135))
    for k,s,p,u,y,t,b in paths:
        for i,j in spans(t):
            for start in range(i,j,25):
                cv.polylines(image,[np.rint(p[start:min(start+12,j)]*scale).astype('i')],
                             False,(162,175,179),1,cv.LINE_AA)
        for i,j in spans(~t):
            cv.polylines(image,[np.rint(p[i:j]*scale).astype('i')],False,
                         (79,88,89) if k=='R' else (172,210,229),1,cv.LINE_AA)
    cv.imwrite(str(filename),image)

# Mesh attributes are east, height, north, lateral, chainage, surface code.
class Districts:
    def __init__(self):
        self.parts = []
    def faces(self,q,code,collision=False,uv=None):
        q = np.asarray(q).reshape(-1,3,3)
        if not len(q): return
        xyz = q[:,:,[0,2,1]]*[1,1,-1]+[-250000,0,250000]
        if uv is None: uv = q[:,:,:2]
        data = np.empty((len(q),3,6),'f')
        data[:,:,:3],data[:,:,3:5],data[:,:,5] = xyz,uv,code
        self.parts.append((collision,data))
    def ribbon(self,a,b,code,collision=False,uv=None):
        q = np.stack((a[:-1],b[:-1],b[1:],a[1:]),axis=1)
        self.quads(q,code,collision,uv)
    def quads(self,q,code,collision=False,uv=None):
        idx = [0,1,2,0,2,3]
        if uv is not None: uv = uv[:,idx].reshape(-1,3,2)
        self.faces(q[:,idx],code,collision,uv)
    def block(self,origin,side,half,depth,low,high,code,collision=False):
        if high-low<.1: return
        fwd = side[::-1]*[-1,1]
        rect = origin+np.array([[-1,-1],[1,-1],[1,1],[-1,1],[-1,-1]])@np.array([side*half,fwd*depth])
        top,bot = [np.column_stack((rect,np.full(5,v))) for v in [high,low]]
        self.quads(top[None,:4],code,collision)
        self.ribbon(bot,top,code,collision)
    def save(self,out):
        records = []
        for solid in (True,False):
            a = np.concatenate([q for flag,q in self.parts if flag==solid])
            # Drop degenerate faces and keep horizontal collision faces upward.
            n = np.cross(a[:,1,:3]-a[:,0,:3],a[:,2,:3]-a[:,0,:3])
            flip = n[:,1]<0
            a[flip] = a[flip,::-1]
            a = a[np.sum(n*n,axis=1)>.0001]
            if solid:
                longest = max(np.linalg.norm(a[:,j,:3]-a[:,j-1,:3],axis=1).max() for j in range(3))
                print('Longest contact edge',longest)
                if longest >= 500: raise ValueError('Oversized contact face')
            keys = np.floor(a[:,:,[0,2]].mean(axis=1)/10000).astype('i')
            key = keys[:,0]*100+keys[:,1]
            order = np.argsort(key)
            for ids in np.split(order,np.flatnonzero(np.diff(key[order]))+1):
                verts,idx = np.unique(a[ids].reshape(-1,6),axis=0,return_inverse=True)
                records.append((solid,verts,idx.ravel().astype('<i4')))
            print('Solid' if solid else 'Visual only',len(a),'triangles')
        with gzip.GzipFile(str(out/'Civil.gz'),'wb',compresslevel=4,mtime=0) as f:
            f.write(struct.pack('<4si',b'AFC1',len(records)))
            for solid,v,i in records:
                f.write(struct.pack('<Bii',solid,len(v),len(i)))
                f.write(v.tobytes())
                f.write(i.tobytes())
        print('Mesh batches',len(records))

def slab(mesh,poly,height,code,solid):
    # Keep every contact triangle under PhysX's 500 m edge warning threshold.
    x0,y0,x1,y1 = poly.bounds
    y,x = np.mgrid[y0:y1:345,x0:x1:345]
    cells = geo.box(x,y,x+345,y+345).ravel()
    pieces = geo.intersection(cells,poly)
    tris = geo.get_parts(geo.constrained_delaunay_triangles(pieces[geo.area(pieces)>0]))
    q = geo.get_coordinates(tris).reshape(-1,4,2)[:,:3]
    mesh.faces(np.dstack((q,np.full(q.shape[:2],height))),code,solid)

def quays(mesh):
    for name,land,sea,shape,level in ports:
        poly = geo.affinity.scale(shape,1000,1000,origin=(0,0))
        for piece in geo.get_parts(poly):
            slab(mesh,piece,level+.12,3,True)
            for loop in [piece.exterior,*piece.interiors]:
                rim = np.array(geo.segmentize(loop,450).coords)
                top,base = [np.column_stack((rim,np.full(len(rim),v))) for v in (level+.12,-18)]
                mesh.ribbon(base,top,4,True)
                # Raised coping is visual only, the quay face supplies contact.
                for a,b in zip(rim,rim[1:]):
                    v = b-a
                    if np.linalg.norm(v)>4:
                        mesh.block((a+b)/2,v/np.linalg.norm(v),np.linalg.norm(v)/2,.85,
                                   level+.12,level+.31,5)


def roads(mesh,h,paths):
    junctions = {}
    for kind,s,p,side,y,tunnel,bridge in paths:
        for i in [0,-1]:
            junctions.setdefault(tuple(p[i]),[]).append((side[i],i))
    counts = dict(tunnels=0,spans=0,piers=0,cableCrossings=0)
    lengths = dict(motorway=0,road=0,bridge=0,tunnel=0)
    caps = {}
    for kind,s,p,side,y,tunnel,bridge in paths:
        half,code = (5,1) if kind=='R' else (12.5,2)
        lengths['road' if kind=='R' else 'motorway'] += s[-1]
        lengths['bridge'] += bridge.sum()*s[1]
        lengths['tunnel'] += tunnel.sum()*s[1]
        # The crown clears R16 rounding and a thin concrete apron.
        deck = y+.32
        # The terrain grid is wider than a road. Carry the deck over local ridges.
        extra = np.maximum.reduce([sample(h,p+side*d)-y for d in (-half,0,half)])
        extra[tunnel] = 0
        deck += ndi.maximum_filter1d(np.maximum(0,extra-.08),3)
        left,right = [np.column_stack((p+side*d,deck)) for d in (-half,half)]
        active = ~(tunnel[1:]|tunnel[:-1])
        for i,j in [(0,1),(-1,-2)]:
            if len(junctions[tuple(p[i])])<2: continue
            # A junction throat should depend on its approach angle, not sample spacing.
            arms = junctions[tuple(p[i])]
            directions = np.array([axis if index==0 else -axis for axis,index in arms])
            acute = np.max((directions @ directions.T)-2*np.eye(len(arms)))
            setback = np.clip(13*np.sqrt(max(0,1+acute)/max(.001,1-acute))+3,13,abs(s[j]-s[i])-.1)
            t = setback/abs(s[j]-s[i])
            for edge in (left,right):
                edge[i] += t*(edge[j]-edge[i])
            caps.setdefault(tuple(p[i]),[]).extend([left[i],right[i]])
        s = s.copy()
        for i,j in [(0,1),(-1,-2)]:
            run = np.linalg.norm((left[i,:2]+right[i,:2])*.5-p[i])
            s[i] += run if i==0 else -run
        uv = np.stack((np.broadcast_to([-half,half,half,-half],(len(s)-1,4)),
                      np.stack((s[:-1],s[:-1],s[1:],s[1:]),axis=1)),axis=2)
        edges = np.stack((left[:-1],right[:-1],right[1:],left[1:]),axis=1)
        elevated = bridge[1:]|bridge[:-1]
        for solid in (True,False):
            pick = active & (elevated==solid)
            mesh.quads(edges[pick],code,solid,uv[pick])
        for edge in (left,right):
            for a,b in spans(active & ~elevated):
                rim = edge[a:b+1]
                mesh.ribbon(rim,rim-[0,0,1.8],4)
        for a,b in spans(tunnel):
            counts['tunnels'] += 1
            for i,sign in [(a-1,1),(b,-1)]:
                # The covered route ends at a recessed portal. No traversable interior.
                front = side[i,::-1]*[-sign,sign]
                base = p[i]
                for d in (-half-1,half+1):
                    mesh.block(base+side[i]*d+front*7,side[i],1,13,deck[i]-3,deck[i]+8,5,True)
                mesh.block(base+front*7,side[i],half+2,13,deck[i]+8,deck[i]+10,4,True)
                mesh.block(base+front*2,side[i],half,1,deck[i]-1,deck[i]+8,6,True)
        ground = sample(h,p)
        for a,b in spans(bridge):
            counts['spans'] += 1
            sl = slice(a-1,b+1)
            lower = [0,0,2.1]
            for edge in [left[sl],right[sl]]:
                mesh.ribbon(edge,edge-lower,4,True)
                mesh.ribbon(edge,edge+[0,0,.92],5)
            mesh.ribbon(right[sl]-lower,left[sl]-lower,4,True)
            mast = set()
            if b-a>60 and ground[(a+b)//2]<0 and kind=='M':
                # Clear the central navigation span. Shorter bays use ordinary bents.
                first = a+1+4*((b-a)//8-2)
                mast = {first,first+12}
                counts['cableCrossings'] += 1
                for station in mast:
                    for sign in (-1,1):
                        foot = p[station]+side[station]*(half+1.4)*sign
                        mesh.block(foot,side[station],2.1,3.8,-19,deck[station]+82,5,True)
                        for offset in (-6,-5,-4,-3,-2,2,3,4,5,6):
                            j = station+offset
                            anchor = p[j]+side[j]*half*sign
                            top = np.r_[foot,deck[station]+40+abs(offset)*6.5]
                            toe = np.r_[anchor,deck[j]+1]
                            cable = np.array([top,toe])
                            mesh.ribbon(cable,cable+[0,0,.58],5)
                    mesh.block(p[station],side[station],half+3.5,2.5,
                               deck[station]+61,deck[station]+64,5,True)
            for i in range(a+1,b-1,4):
                if mast and first<i<first+12: continue
                if ground[i]>deck[i]-3: continue
                mesh.block(p[i],side[i],half*.56,2.25,max(-16,ground[i]-4),deck[i]-2,4,True)
                mesh.block(p[i],side[i],half*.87,3.8,deck[i]-4,deck[i]-2,5)
                counts['piers'] += 1
    for origin,points in caps.items():
        ring = np.array(points)
        hull = geo.MultiPoint(ring[:,:2]).convex_hull
        rim = np.array(hull.exterior.coords)
        pts = ring[cKDTree(ring[:,:2]).query(rim)[1]]
        center = [*ring[:,:2].mean(axis=0),ring[:,2].mean()]
        mesh.faces(np.stack((pts[:-1],pts[1:],np.tile(center,(len(pts)-1,1))),axis=1),7)
    print('Junctions',len(caps),counts,'km',{k:round(v/1000,2) for k,v in lengths.items()})

def construct(h,out,logs):
    reclaim(h)
    paths = layout(h)
    grade_roads(h,paths,logs)
    for record in json.loads((out/'Reserves.json').read_text()):
        a,b = round(record['x']/39.0625)+6400,6400-round(record['z']/39.0625)
        y,x = np.mgrid[-220:221,-220:221]*39.0625
        angle = np.deg2rad(record['yaw'])
        c,r = np.cos(angle),np.sin(angle)
        d = np.maximum(abs(x*c-y*r)-record['width']/2,abs(x*r+y*c)-record['length']/2)
        patch = h[b-220:b+221,a-220:a+221]
        patch += (record['y']-patch)*np.clip(1-d/95,0,1)
    # Inspect the shoulders for intrusion where an approach meets a tunnel or pier.
    clashes = []
    for kind,s,p,side,y,tunnel,bridge in paths:
        limit = 5 if kind=='R' else 12.5
        delta = np.maximum.reduce([sample(h,p+side*d)-y for d in (-limit,0,limit)])
        delta[tunnel] = 0
        err = delta-ndi.maximum_filter1d(np.maximum(0,delta-.08),3)
        clashes.extend(err[~tunnel])
    print('Roadbed residuals (m)',np.percentile(clashes,[0,50,95,99,99.9,100]),'intrusions',sum(np.array(clashes)>.28))
    mesh = Districts()
    quays(mesh)
    roads(mesh,h,paths)
    mesh.save(out)
    return paths

