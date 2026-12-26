"""Bake the 20 m heightfield. Run from project root, see Docs/Fjord.md."""
import io, json, math, sys, urllib.request
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import numpy as np
from PIL import Image
from scipy import ndimage as nd

cache = Path(sys.argv[1] if len(sys.argv)>1 else 'work/terrain')
cache.mkdir(parents=True,exist_ok=True)
out = Path('Assets/AzureFront/Fjord')
def tile(key):
    z,x,y = key
    path = cache/f'{z}-{x}-{y}.png'
    if not path.exists():
        for attempt in range(3):
            try:
                url = 'https://s3.amazonaws.com/elevation-tiles-prod/terrarium/'+f'{z}/{x}/{y}.png'
                b = urllib.request.urlopen(url,timeout=18).read()
                Image.open(io.BytesIO(b)).verify()
                path.write_bytes(b)
                break
            except Exception:
                if attempt==2: raise
    a = np.array(Image.open(path),dtype=np.float32)
    return a[:,:,0]*256+a[:,:,1]+a[:,:,2]/256-32768

def dem(z,width,n):
    # Local WGS84 distances, centred on the atlas square. Row zero faces north.
    lat = math.radians(68.425)
    k = 1-0.00669438*math.sin(lat)**2
    rx,ry = 6378137/k**.5,6378137*.99330562/k**1.5
    a = np.linspace(-width/2,width/2,n)
    ph = lat-a/ry
    def xx(p):return (17.42/360+.5+a[None,:]/(2*np.pi*rx*np.cos(p[:,None])))*2**z*256-.5
    yy = (.5-np.arcsinh(np.tan(ph))/(2*np.pi))*2**z*256-.5
    x0=int(xx(ph[:1]).min()//256); y0=int(yy.min()//256)
    cols=range(x0,int((xx(ph[:1]).max()+1)//256)+1)
    rows=range(y0,int((yy.max()+1)//256)+1)
    with ThreadPoolExecutor(8) as pool:
        tiles=list(pool.map(tile,[(z,x,y) for y in rows for x in cols]))
    stack=np.vstack([np.hstack(tiles[j:j+len(cols)]) for j in range(0,len(tiles),len(cols))])
    h=np.empty((n,n),'f')
    for i in range(0,n,128):
        xs=xx(ph[i:i+128])
        h[i:i+128]=nd.map_coordinates(stack,[yy[i:i+128,None]-256*y0+xs*0,xs-256*x0],order=1)
    return h

def smooth(x):
    t = np.clip(x,0,1)
    return t*t*(3-2*t)

h=dem(12,81920,4097)
# Retain the coastline from the annotated atlas. Its dry straits are intentional.
wet=dem(9,75000,720)<=.3
sd=(nd.distance_transform_edt(~wet)-nd.distance_transform_edt(wet))*75000/719
sd=nd.gaussian_filter(sd,.85)
dist=nd.affine_transform(sd,[719/3750]*2,offset=-173*719/3750,
    output_shape=h.shape,output=np.float32,mode='nearest',order=1)
rng=np.random.default_rng(75)
def noise(n):
    return nd.zoom(rng.normal(size=(n,n)).astype('f'),4097/n,order=1)
dist+=noise(130)*43+noise(457)*17+noise(1290)*6
# Gradually leave the simplified coast outside the playable boundary.
d=np.maximum(0,abs(np.arange(4097)-2048)-1875)*20
blend=smooth(np.maximum.outer(d,d).astype('f')/3300)
dist+=blend*(np.clip((h-.5)*8,-1200,1200)-dist)
del blend
h=nd.gaussian_filter(h,.65)
h*=1+.25*smooth((h-200)/1100)
low=15+noise(85)*6+noise(375)*1.8
h=np.maximum(h, np.maximum(low,4))
h*=smooth(dist/160)
h+=np.clip(dist,-1800,0)*(.105+.009*noise(81))
del dist,low
# Screen coordinates measured against the 15 km grid, strip azimuth clockwise from north.
sites=[]
for name,px,py,angle,alt in [
    ('B1',805,104,174,18),('B2',1256,169,46,226),
    ('R1',150,1126,19,83),('R2',437,1327,159,784),
    ('B3',617,373,0,105),('B4',1031,475,0,81),
    ('R3',174,720,0,18),('R4',654,1048,0,20)]:
    x=round((px+15.1)*3750/1587-1875)*20
    z=round(1875-(py+8.8)*3750/1587)*20
    air=name[1] in '12'
    a=math.radians(angle)
    dx=np.arange(-40960,40961,20)[None,:]-x
    dz=np.arange(40960,-40961,-20)[:,None]-z
    ix=np.abs(dx[0])<4000
    iz=np.abs(dz[:,0])<4000
    u=dx[:,ix]*math.sin(a)+dz[iz]*math.cos(a)
    v=dx[:,ix]*math.cos(a)-dz[iz]*math.sin(a)
    edge=np.hypot(np.maximum(abs(u)-(1750 if air else 310),0),np.maximum(abs(v)-(600 if air else 310),0))
    zone=np.ix_(iz,ix)
    h[zone]=alt+(h[zone]-alt)*smooth((edge-50)/(1300 if air else 540))
    sites.append(dict(id=name,x=x,z=z,y=alt,yaw=angle,airfield=air))
    print(sites[-1])
# R16 little endian, south first. Same scaling as Unity terrain.
q=np.round((h[::-1]+1000)*65535/5000)
assert q.min()>=0 and q.max()<=65535
q.astype('<u2').tofile(out/'Heights.bytes')
(out/'Sites.json').write_text(json.dumps(dict(sites=sites),indent=2)+'\n',encoding='utf8')
h=h[173:-173,173:-173]
print('Range',h.min(),h.max(),'water',round(float((h<0).mean()),4))
# Shaded relief, north up. Colour bands, fine contours and two scales of ambient occlusion.
a=nd.zoom(h,1536/3751,order=1)
gy,gx=np.gradient(a,75000/1535)
light=(.66+gx*1.35+gy*1.08)/(1+3*(gx**2+gy**2))**.5
light=np.clip(.67+.54*light+.0011*(a-nd.gaussian_filter(a,7)),.43,1.56)
levels=[-250,-40,0,1,80,330,600,900,1200,1500,1900,2400]
palette=np.array([[7,36,55],[14,66,88],[66,148,158],[189,202,155],[133,172,137],[93,145,118],[79,118,107],[163,159,112],[176,147,114],[159,132,119],[201,202,197],[245,248,255]])
rgb=np.stack([np.interp(a,levels,k) for k in palette.T],-1)
rgb*=np.where(a>0,light,1)[:,:,None]
rgb[abs(a)<2]=[167,218,206]
Image.fromarray(np.uint8(np.clip(rgb,0,255))).save(out/'Relief.png')
