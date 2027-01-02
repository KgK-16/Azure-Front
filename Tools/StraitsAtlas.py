"""Draw topographic plates from the packaged grid. Run from the project root on Windows."""
import numpy as np, cv2 as cv, gzip,struct,json
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
root=Path('Assets/StreamingAssets/Maps/straits')
out=Path('Logs/Straits')
out.mkdir(exist_ok=True)
h=np.full((12801,12801),-150,dtype='f')
def readtiles(name,kind):
    with gzip.open(root/name) as f:
        code,n=struct.unpack('<4si',f.read(8))
        cells={}
        for i in range(n):
            x,z=f.read(2)
            cells[x,z]=np.frombuffer(f.read(513**2*np.dtype(kind).itemsize),kind).reshape(513,513)
        joins=0
        for (x,z),a in cells.items():
            if (x+1,z) in cells:
                assert np.array_equal(a[:,-1],cells[x+1,z][:,0])
                joins+=1
            if (x,z+1) in cells:
                assert np.array_equal(a[-1],cells[x,z+1][0])
                joins+=1
        print(name,len(cells),joins)
        return cells
cells=readtiles('Heights.gz','<u2')
ranks=readtiles('Splits.gz','u1')
assert cells.keys()==ranks.keys()
tiles=0
for (x,z),a in cells.items():
    h[::-1][z*512:z*512+513,x*512:x*512+513]=a.astype('f')*(5000/65535)-1000
    for i in [0,256]:
        for j in [0,256]:
            tiles+=int(a[i:i+257,j:j+257].max()>=13107)
print('Tiles',tiles,'Peak',h.max(),'area',(h>=0).mean()*250000)
del cells,ranks
for p in json.loads((root/'Reserves.json').read_text()):
    a,b=round(p['x']/39.0625)+6400,6400-round(p['z']/39.0625)
    y,x=np.mgrid[-200:201,-200:201]*39.0625
    t=np.deg2rad(p['yaw'])
    c,s=np.cos(t),np.sin(t)
    core=(abs(x*c-y*s)<=p['width']/2)&(abs(x*s+y*c)<=p['length']/2)
    heights=h[b-200:b+201,a-200:a+201][core]
    assert np.ptp(heights)<.1, p
print('Reserves',len(json.loads((root/'Reserves.json').read_text())))
def atlas(s,name,pixel):
    # Use distance to exposed land for the water tint. Empty sea has no bathymetry.
    sea = s < 0
    s[sea] = -np.minimum(150,cv.distanceTransform(sea.astype("u1"),cv.DIST_L2,5)[sea]*pixel*.020)
    dy,dx=np.gradient(s,pixel)
    light=(.77+dx*.75+dy*.57)/np.sqrt(1+dx*dx+dy*dy)
    light+=np.clip((s-cv.GaussianBlur(s,(0,0),5))/360,-.35,.17)
    key=[-140,-20,-.01,0,40,120,280,510,880,1350,1850,2600,3050]
    rgb=['0a1a2c','12435a','257383','70cdc0','76dba2','83d985','badd78','f2e98a','f1b269','df7354','b54c51','f4b5a3','fff5ee']
    colors=np.array([list(bytes.fromhex(c)) for c in rgb])
    scale=np.where(s<0,1,np.clip(.4+light*.83,.36,1.35))
    px=np.stack([np.interp(s,key,c)*scale for c in colors.T],axis=-1).clip(0,255).astype('u1')
    im=Image.fromarray(px)
    d=ImageDraw.Draw(im)
    def font(n):return ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf',n)
    w=im.width
    d.text((40,32),'STRAITS    /    '+name.upper(),fill='white',font=font(36),stroke_width=2,stroke_fill='#0a1a2c')
    length=50000 if w*pixel>200000 else 10000
    y=im.height-58
    d.rectangle((26,y-25,96+length/pixel,y+40),fill='#0a1a2c')
    d.rectangle((40,y,40+length/pixel,y+6),fill='white')
    d.text((40,y+11),str(length//1000)+' km',font=font(20))
    for j,k in enumerate([3,5,7,9,10,11,12]):
        x=w-710+95*j
        d.rectangle((x,y-25,x+96,y+40),fill='#0a1a2c')
        d.rectangle((x,y,x+94,y+6),fill='#'+rgb[k])
        d.text((x+4,y+11),str(key[k])+' m',font=font(18))
    im.save(out/(name+'.jpg'),quality=95,subsampling=0)
atlas(cv.resize(np.load("Logs/collage.npy",mmap_mode="r"),(2400,2400),interpolation=cv.INTER_NEAREST),"Collage",500000/2400)
atlas(cv.resize(h,(2400,2400),interpolation=cv.INTER_AREA),'Overview',500000/2400)
atlas(h[1710:4960,7950:11200].copy(),'Eastern ranges',39.0625)
atlas(h[8050:10700,5400:8000].copy(),'Central folds',39.0625)
atlas(h[5100:6700,6360:8460].copy(),'Karst passage',39.0625)


def view(cx,cy,km,bearing,pitch,name):
    # Oblique profiles, equal horizontal and vertical units.
    size=2200
    d=km*1000/(39.0625*size)
    rad=np.deg2rad(bearing)
    t=np.deg2rad(pitch)
    y,x=np.mgrid[-2100:2100,-1100:1100].astype('f')*d
    u=(cx*12800/1100+np.cos(rad)*x-np.sin(rad)*y).astype('f')
    v=(cy*12800/1100+np.cos(rad)*y+np.sin(rad)*x).astype('f')
    z=cv.remap(h,u,v,cv.INTER_LINEAR)
    del u,v,x,y
    dy,dx=np.gradient(z,39.0625*d)
    slope=np.hypot(dx,dy)
    shade=(.73+.8*dx+.61*dy)/np.sqrt(1+slope*slope)
    shade+=np.clip((z-cv.GaussianBlur(z,(0,0),12))/190,-.28,.22)
    img=np.empty((4200,size,3),'u1')
    rock=np.clip((slope-.33)*1.95,0,1)
    for k,(stone,tree,low,sea,fog) in enumerate([(166,51,141,25,156),(159,105,154,99,181),(140,76,87,121,194)]):
        col=tree+(low-tree)*np.clip(1-z/235,0,1)
        col+=(stone-col)*rock
        col*=np.clip(.36+shade*.88,.33,1.43)
        col[z<0]=sea+18*np.clip(1+z[z<0]/30,0,1)
        col+=(fog-col)*(.32*np.linspace(1,0,len(col),dtype='f')[:,None]**2)
        img[:,:,k]=np.clip(col,0,255)
    height=(np.arange(4200,dtype='f')[:,None]-2100)*np.sin(t)+680-np.maximum(0,z)/(39.0625*d)*np.cos(t)
    height=np.rint(height).astype('i')
    result=np.zeros((1150,size,3),'u1')
    cols=np.arange(size)
    for j in range(len(height)-1):
        a,b=height[j],height[j+1]
        for offset in range(0,max(1,(b-a).max())):
            mask=(a+offset>=0)&(a+offset<1150)&(b>a+offset)
            result[a[mask]+offset,cols[mask]]=img[j,mask]
    Image.fromarray(result).save(out/(name+'.jpg'),quality=95,subsampling=0)
view(603,508,33,-25,24,'Islets')
view(845,351,92,-34,27,'Basin')
view(573,802,50,62,28,'Escarpment')

