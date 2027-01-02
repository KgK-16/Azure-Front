"""Civil plates from the delivered geometry. North is up. Run from the repository root."""
from pathlib import Path
import numpy as np
import cv2 as cv
import gzip, json, struct
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import map_coordinates

root = Path('Assets/StreamingAssets/Maps/straits')
out = Path('Logs/Straits')
out.mkdir(exist_ok=True,parents=True)
base = cv.imread(str(root/'Relief.png'))
pads = json.loads((root/'Reserves.json').read_text())
parts = []
heights = np.full((12801,12801),-150,dtype='f')
with gzip.open(root/'Heights.gz') as f:
    magic,count = struct.unpack('<4si',f.read(8))
    for _ in range(count):
        x,z = f.read(2)
        heights[::-1][z*512:z*512+513,x*512:x*512+513] = np.frombuffer(
            f.read(513**2*2),'<u2').reshape(513,513).astype('f')*(5000/65535)-1000

with gzip.open(root/'Civil.gz') as f:
    magic,count = struct.unpack('<4si',f.read(8))
    assert magic==b'AFC1'
    totals = [0,0]
    gaps = []
    for _ in range(count):
        solid,n,m = struct.unpack('<Bii',f.read(9))
        v = np.frombuffer(f.read(n*24),'<f4').reshape(n,6)
        idx = np.frombuffer(f.read(m*4),'<i4').reshape(-1,3)
        assert np.isfinite(v).all() and idx.min()>=0 and idx.max()<n
        totals[solid] += len(idx)
        xy = (v[:,[0,2]]*[1,-1]+250000)/1000
        typ = v[idx[:,0],5]
        for code in (1,2,3):
            tri = idx[typ==code]
            if not len(tri): continue
            if code!=3:
                ids = np.unique(tri)
                below = map_coordinates(heights,xy[ids,::-1].T*25.6,order=1)
                gaps.extend(v[ids,1]-below)
            parts.append((code,solid,xy[tri]))
    assert not f.read(1)
    print('Civil batches',count,'display only / contact',totals,'lowest deck vertex clearance',min(gaps))

def plate(title,name,west,north,width,height,scale,tick):
    w,h = int(width*scale),int(height*scale)
    mat = np.float32([[scale/6.4,0,-west*scale],[0,scale/6.4,-north*scale]])
    img = cv.warpAffine(base,mat,(w,h),flags=cv.INTER_CUBIC)
    origin = np.array([west,north])
    for code,solid,tris in sorted(parts,key=lambda item:-item[0]):
        px = np.rint((tris-origin)*scale).astype('i')
        if np.any(px.max(axis=(0,1))<0) or np.any(px.min(axis=(0,1))>[w,h]): continue
        if code==3:
            for poly in px: cv.fillConvexPoly(img,poly,(137,146,153))
        else:
            color = (245,235,105) if solid else (63,198,255) if code==2 else (219,228,228)
            cv.polylines(img,list(px),True,color,2 if code==2 or scale>15 else 1,cv.LINE_AA)
    page = Image.fromarray(img[:,:,::-1])
    d = ImageDraw.Draw(page,'RGBA')
    def font(n): return ImageFont.truetype('C:/Windows/Fonts/segoeuib.ttf',n)
    for record in pads:
        x = (250+record['x']/1000-west)*scale
        y = (250-record['z']/1000-north)*scale
        if not (0<x<w and 0<y<h): continue
        city = record['type']=='City'
        pts = cv.boxPoints(((x,y),(record['width']*scale/1000,record['length']*scale/1000),record['yaw']))
        d.polygon([tuple(p) for p in pts],fill='#f9c48e44',outline='#fff1d2',width=2)
        if not city: d.ellipse((x-5,y-5,x+5,y+5),fill='#ffffff')
        label = record['name'].upper() if city else record['type']
        d.text((x,y-13),label,anchor='mb',font=font(23 if city else 17),fill='white',stroke_width=3,stroke_fill='#0a1e2b')
    if width>200:
        d.text(((266-west)*scale,(259-north)*scale),'FACILITY',anchor='mm',font=font(23),fill='white',stroke_width=3,stroke_fill='#0a1e2b')
    d.rectangle((0,0,w,78),fill='#071d2df5')
    d.text((30,18),'STRAITS    /    '+title.upper(),font=font(28),fill='white')
    d.text((w-32,21),'AZURE FRONT     /     500 × 500 KM      ↑ N',font=font(20),fill='#a8dadd',anchor='ra')
    d.rectangle((0,h-78,w,h),fill='#071d2df5')
    for j,(color,label) in enumerate([('#ffc63f','Motorway'),('#e4e4db','Road'),('#69ebf5','Bridge'),('#999289','Quay'),('#ffebc6','Reserve')]):
        x=32+j*190
        d.rectangle((x,h-41,x+33,h-35),fill=color)
        d.text((x+44,h-51),label,font=font(18),fill='white')
    d.rectangle((w-34-tick*scale,h-31,w-34,h-26),fill='white')
    d.text((w-34,h-59),str(tick)+' km',font=font(18),fill='white',anchor='ra')
    page.save(out/(name+'.png'))
plate('Transport and site reserves','Network',22,0,456,500,5,50)
plate('Facility  /  industrial port','Facility',236,213,66,66,25,10)
plate('Kang-Lao  /  south waterfront','Kang-Lao',304,266,40,28,44,5)

