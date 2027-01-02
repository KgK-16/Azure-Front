"""Generate the Straits archipelago in metres, north at the top until serialization."""
from pathlib import Path
import cv2 as cv
import numpy as np
import json, gzip, struct, sys, hashlib


root = Path(__file__).resolve().parents[1]
out = root/'Assets/StreamingAssets/Maps/straits'
logs = root/'Logs'
logs.mkdir(exist_ok=True)
out.mkdir(parents=True, exist_ok=True)
cv.setNumThreads(5)
step = 500000 / 12800
def smooth(t):
    t = np.clip(t,0,1)
    return t*t*(3-2*t)

def blur(x,s):
    return cv.GaussianBlur(x,(0,0),s)

def sample(grid,x,y):
    return cv.remap(grid,x,y,cv.INTER_CUBIC,borderMode=cv.BORDER_REFLECT)

def dem(key):
    raw = (root/'Authoring/DEM'/(key+'.hgt.gz')).read_bytes()
    hashes = json.loads((root/'Tools/StraitsDEM.json').read_text())
    if hashlib.sha256(raw).hexdigest()!=hashes[key]:
        raise ValueError('DEM checksum mismatch: '+key)
    return np.frombuffer(gzip.decompress(raw),'>i2').reshape(3601,3601).astype('f')

def overview(h,filename,pixel):
    dy,dx = np.gradient(h,pixel)
    slope = np.hypot(dx,dy)
    shade = (.72+dx*.53+dy*.46)/np.sqrt(1+slope*slope)
    shade += np.clip((h-blur(h,4))/220,-.32,.2)
    water = smooth(1-cv.distanceTransform((h<0).astype('u1'),cv.DIST_L2,5)*pixel/2600)
    colors = []
    for deep,reef,low,mid,high,rock,sand in zip((6,24,44),(33,111,125),(114,143,80),(32,85,62),(93,109,84),(160,147,127),(215,198,150)):
        c = low+(mid-low)*smooth(h/290)
        c += (high-mid)*smooth((h-700)/1200)
        c += (rock-c)*smooth((slope-.29)/.48)
        c += (sand-c)*smooth(1-h/12)
        colors.append(np.where(h<0,deep+(reef-deep)*water,c*np.clip(.25+shade,.27,1.62)))
    cv.imwrite(str(filename),np.clip(np.stack(colors[::-1],axis=2),0,255).astype('u1'))

S = 12801
from StraitsWorks import construct, chart, protect, sites, sizes
def grade(h):
    plans = []
    for name,kind,x,y,yaw,alt in sites:
        w,l,r = np.array(sizes[kind])/step
        angle = np.deg2rad(yaw)
        c,s = np.cos(angle),np.sin(angle)
        radius = int(np.hypot(w,l)+r+1)
        a,b = round(x*1000/step),round(y*1000/step)
        box = np.s_[b-radius:b+radius+1,a-radius:a+radius+1]
        j,i = np.mgrid[-radius:radius+1,-radius:radius+1].astype('f')
        border = np.hypot(np.maximum(abs(i*c-j*s)-w,0),np.maximum(abs(j*c+i*s)-l,0))
        patch = h[box]
        patch[:] += (alt-patch)*(1-smooth(border/r))
        patch[border==0] = alt
        plans.append(dict(name=name,type=kind,x=(a-6400)*step,z=(6400-b)*step,y=float(alt),yaw=yaw,
                          width=sizes[kind][0]*2,length=sizes[kind][1]*2))
    (out/'Reserves.json').write_text(json.dumps(plans,indent=2)+'\n')

# Each cutout is a contiguous mosaic of one-degree DEMs. Coordinates in
# the source atlas are 135 units/degree, increasing east and south.
# Grid bounds, source outline, source center, destination (km E/S from NW),
# scale (km/atlas unit), clockwise rotation, relief scale, edge feather (km).
cuts = [
    ((21,25,120,121),[(0,65),(270,65),(270,590),(0,590)],
     (138,309),(363,175),(.665,.645),-19,.79,4),
    ((9,11,122,123),[(23,259),(103,257),(102,184),(130,125),(229,120),(193,224),(160,288),(187,361),(163,405),(23,405)],
     (131,266),(128,231),(.59,.622),-11,.54,3),
    ((9,11,124,125),[(19,36),(79,19),(58,81),(105,94),(131,48),(139,144),(201,281),(140,303),(88,240),(88,158),(15,155)],
     (104,167),(247,334),(.72,.80),3,.79,9),
    ((-9,-9,114,115),[(57,1),(255,1),(250,119),(97,125),(96,66),(54,52)],
     (142,51),(125,428),(.866,.95),-25,.52,3),
    ((10,11,122,123),[(7,36),(153,38),(185,123),(54,184),(6,151)],
     (72,117),(223,250),(.42,.39),-41,.44,13),
    ((8,8,98,98),[(10,19),(112,4),(126,114),(15,128)],
     (68,73),(359,76),(.72,.69),162,.84,14),
    ((16,16,107,107),[(2,23),(121,16),(122,124),(9,131)],
     (77,78),(338,194),(.86,.61),-111,.66,16),
    ((20,20,107,107),[(4,3),(101,1),(107,54),(1,74)],
     (40,17),(270,228),(.64,.78),24,1.27,8),
    ((7,8,98,98),[(9,135),(132,121),(130,227),(7,235)],
     (60,148),(151,214),(.51,.42),-67,1.02,6),
    # Coral islands and the drowned arc between the two inland seas.
    ((20,21,106,107),[(122,57),(160,54),(241,24),(266,41),(262,178),(132,205),(109,157)],
     (177,141),(278,244),(.59,.53),155,1.27,8),
    ((22,22,113,114),[(95,11),(238,5),(253,60),(216,130),(100,133)],
     (169,83),(408,212),(.51,.55),-94,1.04,8),
    ((7,8,98,98),[(9,51),(57,44),(87,75),(130,81),(127,223),(4,207)],
     (66,123),(211,363),(.42,.49),58,.97,8),
    ((12,13,109,109),[(1,12),(107,6),(117,253),(1,249)],
     (22,111),(414,128),(.64,.52),6,.81,12),
    ((-9,-9,116,116),[(4,14),(120,3),(127,98),(85,132),(4,127)],
     (55,61),(167,407),(.56,.59),-17,.41,8),
    ((9,9,124,124),[(0,0),(110,0),(108,73),(0,72)],
     (54,25),(117,266),(.54,.56),-44,.66,6),
    ((10,10,122,122),[(55,6),(113,6),(113,98),(53,92)],
     (82,53),(147,232),(.41,.44),12,.83,4),
]

def sheet(bounds,res):
    a,b,c,d = bounds
    tiles = np.empty(((b-a+1)*res,(d-c+1)*res),'f')
    for lat in range(a,b+1):
        for lon in range(c,d+1):
            key = f"{'N' if lat>=0 else 'S'}{abs(lat):02d}E{lon:03d}"
            i,j = (b-lat)*res,(lon-c)*res
            tiles[i:i+res,j:j+res] = cv.resize(dem(key)[:-1,:-1],(res,res),interpolation=cv.INTER_AREA)
    return tiles

def collage(n):
    spacing = 500/(n-1)
    h = np.full((n,n),-110,'f')
    res = 540 if n<5000 else 2430
    for bounds,outline,src,center,scale,angle,gain,fade in cuts:
        region = sheet(bounds,res)
        t = np.deg2rad(angle)
        ca,sa = np.float32(np.cos(t)),np.float32(np.sin(t))
        polygon = np.asarray(outline,'f')
        points = (polygon-src)*scale
        dst = points@np.array([[ca,sa],[-sa,ca]])+center
        left,top = np.maximum(0,(dst.min(axis=0)-17)/spacing).astype(int)
        right,bottom = np.minimum(n,(dst.max(axis=0)+17)/spacing).astype(int)
        # Interpolate source-sheet margins in water and along overlap zones.
        mask = np.zeros(region.shape,'u1')
        cv.fillPoly(mask,[np.rint(polygon*(res/135)).astype('i')],1)
        mask[[0,-1],:] = 0
        mask[:,[0,-1]] = 0
        blend = smooth(cv.distanceTransform(mask,cv.DIST_L2,5)*(135*min(scale)/(res*fade)))
        for start in range(top,bottom,144):
            stop = min(start+144,bottom)
            y,x = np.mgrid[start:stop,left:right].astype('f')
            x *= spacing
            y *= spacing
            # One smooth deformation field keeps entire watersheds together.
            u = x-center[0]+5.1*np.sin(y*.066+x*.023)+2.4*np.sin(y*.104-x*.078)
            v = y-center[1]+4.4*np.sin(x*.056-y*.019)+1.2*np.sin(x*.141+y*.053)
            if bounds[2]==120:
                u += 14*np.sin(y*.029+.13)+7*np.sin(y*.047)
                u += .185*(x-363)*np.cos(y*.037)
                v += 10*np.sin(x*.045+.28)
            mx = ((u*ca+v*sa)/scale[0]+src[0])*(res/135)
            my = ((v*ca-u*sa)/scale[1]+src[1])*(res/135)
            raw = cv.remap(region,mx,my,cv.INTER_LINEAR,borderMode=cv.BORDER_CONSTANT)
            weight = cv.remap(blend,mx,my,cv.INTER_LINEAR,borderMode=cv.BORDER_CONSTANT)
            patch = h[start:stop,left:right]
            z = raw*gain*weight - (1-weight)**2 * (140+52*np.sin(x*.45+y*.62)+27*np.sin(x*1.72-y*.75))
            z[(raw<.75)|(weight<.01)] = -110
            np.maximum(patch,z,out=patch)
        del region,blend
    return splice(h,spacing)

def splice(h,spacing):
    # Recessed windows follow coastlines or existing foothills on the mosaic.
    for key,cx,cy,rx,ry,sx,sy,rot,factor,datum,gain in [
        ("N18E098",361,159,70,44,174,169,-11,2.4,256,.69),
        ("N24E110",335,198,45,36,149,137,19,3.8,87,.88),
        ("N29E110",263,362,26,48,167,133,72,3.1,175,.83),
        ("N14E108",142,420,39,35,131,185,23,2.9,395,.64),
        ("N21E104",342,108,38,47,218,122,51,2.6,198,.65),
        ("N22E103",376,258,37,42,44,210,41,2.6,372,.7)]:
        src = dem(key)
        ca,sa = np.float32(np.cos(np.deg2rad(rot))),np.float32(np.sin(np.deg2rad(rot)))
        for top in range(int((cy-ry)/spacing),int((cy+ry)/spacing),160):
            stop = min(top+160,int((cy+ry)/spacing))
            left,right = int((cx-rx)/spacing),int((cx+rx)/spacing)
            y,x = np.mgrid[top:stop,left:right].astype('f')*spacing
            x -= cx
            y -= cy
            patch = h[top:stop,left:right]
            u = sx*3600/310+(x*ca+y*sa)*factor*11.6129
            v = sy*3600/310+(y*ca-x*sa)*factor*11.6129
            land = np.maximum(0,(sample(src,u,v)-datum)*gain)+24
            r = np.hypot(x/rx,y/ry)
            w = smooth((1-r)/(.46+.14*np.sin(x*.15+y*.09)))
            w *= smooth(np.minimum(np.minimum(u,v),3600-np.maximum(u,v))/440)
            w *= smooth(patch/140)
            patch += (land-patch)*w
    return h


def relax(h):
    # Limit abrupt cuts along the contact between different source landscapes.
    for start in range(0,S,512):
        top = max(0,start-24)
        a = h[top:min(S,start+536)].copy()
        for _ in range(16):
            b = cv.dilate(a,None)-cv.erode(a,None)
            if b.max()<80: break
            a += smooth((b-77)/68)*(blur(a,1.3)-a)
        h[start:start+512] = a[start-top:start-top+512]

def finish():
    h = np.load(logs/'collage.npy')
    # Drown the low saddle between the eastern and central ranges.
    for y0,y1,axis,half in [
        (254,332,[251,256,259,262,259,257,260,266,267,269],2.65),
        (195,258,[249,248,244,246,251,249,244,240],1.45)]:
        from scipy.interpolate import PchipInterpolator
        line = PchipInterpolator(np.linspace(y0,y1,len(axis)),axis)
        box = np.s_[round(y0*25.6):round(y1*25.6),round(210*25.6):round(300*25.6)]
        y,x = np.mgrid[box].astype('f')/25.6
        bend = line(y)+.48*np.sin(y*1.35)+.15*np.sin(y*4)
        width = half*(1+.18*np.sin(y*.91)+.12*np.cos(x*1.8+y*.83))
        w = smooth((y-y0)/8)*smooth((y1-y)/8)*smooth(1-(abs(x-bend)-width)/9)
        patch = h[box]
        patch -= w*(np.maximum(patch,0)+39)
    # Close sub-grid voids, feather the shelf, and preserve narrow offshore stacks.
    coast = (h > 0).astype('u1')
    closed = cv.morphologyEx(coast,cv.MORPH_CLOSE,cv.getStructuringElement(cv.MORPH_ELLIPSE,(7,7)))
    gaps = (closed>coast)
    h[gaps] = 1.5
    del gaps,coast
    depth = cv.distanceTransform(1-closed,cv.DIST_L2,5)
    np.maximum(h,-depth*1.6,out=h)
    del depth,closed
    for start in range(0,S,512):
        top = max(0,start-12)
        a = h[top:min(S,start+524)]
        h[start:start+512] = blur(a,.72)[start-top:start-top+512]
    relax(h)
    h.tofile(logs/'shelf.f32')

def works():
    h = np.fromfile(logs/'shelf.f32',dtype='f').reshape(S,S)
    grade(h)
    roads = construct(h,out,logs)
    overview(h[::4,::4].copy(),out/'Relief.png',step*4)
    chart(out/'Relief.png',roads)
    h.tofile(logs/'strata.f32')
    print('Extrema, land fraction',h.min(),h.max(),(h>=0).mean(),flush=True)

if __name__=='__main__' and 'collage' in sys.argv:
    np.save(logs/'collage.npy',collage(S))
    print('Mosaic assembled',flush=True)
if __name__=='__main__' and 'finish' in sys.argv:
    finish()
if __name__=='__main__' and ({'works','finish'} & set(sys.argv)):
    works()

def package():
    from FjordSplits import hierarchy
    h = np.memmap(logs/'strata.f32',dtype='f',mode='r',shape=(S,S))
    # Quantize once before computing shared edge errors, south row first.
    raw = np.empty(h.shape,dtype='<u2')
    for i in range(0,S,256):
        raw[i:i+256] = np.rint((h[::-1][i:i+256]+1000)*(65535/5000))
    dem16 = raw.astype('f')
    dem16 *= 5000/65535
    dem16 -= 1000
    free = np.ones(dem16.shape,dtype='u1')
    for p in json.loads((out/'Reserves.json').read_text()):
        center = (6400+p['x']/step,6400+p['z']/step)
        corners = cv.boxPoints((center,(p['width']/step+4,p['length']/step+4),-p['yaw']))
        cv.fillConvexPoly(free,np.rint(corners).astype('i'),0)
    protect(free,logs)
    ranks = hierarchy(dem16,free,None,limits=(1.35,5.,18.,60.))
    del free
    del dem16
    cells = []
    for z in range(25):
        for x in range(25):
            box = np.s_[z*512:z*512+513,x*512:x*512+513]
            if raw[box].max()>=13107: cells.append((x,z,box))
    for name,data in [('Heights',raw),('Splits',ranks)]:
        with gzip.GzipFile(str(out/(name+'.gz')),'wb',compresslevel=3,mtime=0) as f:
            f.write(struct.pack('<4si',b'AFH2',len(cells)))
            for x,z,box in cells:
                f.write(bytes([x,z]))
                f.write(data[box].tobytes())
    print('Occupied cells',len(cells),flush=True)
    # Pack normal XZ, sky exposure and a conservative sun horizon.
    a = cv.resize(h,(4096,4096),interpolation=cv.INTER_AREA)
    dy,dx = np.gradient(a,500000/4096)
    norm = np.sqrt(1+dy*dy+dx*dx)
    sky = np.clip(.99+(a-blur(a,4))/575,.45,1)
    horizon = np.zeros_like(a)
    for i in [1,2,4,8,16,32,64]:
        j = round(i*.78)
        horizon[:-j,:-i] = np.maximum(horizon[:-j,:-i],(a[j:,i:]-a[:-j,:-i])/(2*122*np.hypot(i,j)))
    channels = [sky,.5+.5*dy/norm,.5-.5*dx/norm,horizon]
    pixels = np.clip(np.stack(channels,axis=2)*255+.5,0,255).astype('u1')
    pixels[a<-40] = (255,128,128,0)
    cv.imwrite(str(out/'Normals.png'),pixels)
    info = dict(version=2,id='straits',label='Straits',order=2,template='archipelago',
                civil=True,span=500000,margin=5000,entries=[dict(x=24500,y=1350,z=6500,yaw=65),
                dict(x=55000,y=1550,z=35000,yaw=235)])
    (out/'map.json').write_text(json.dumps(info,indent=2)+'\n')
    print('Entry heights',[h[round(6400-e['z']/step),round(6400+e['x']/step)] for e in info['entries']])

if __name__=='__main__' and 'pack' in sys.argv:
    package()

