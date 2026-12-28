"""AF terrain bake, south-first R16. The source remains independent of all outputs."""
from pathlib import Path
import json
import numpy as np
from PIL import Image
from scipy import ndimage as nd
from BakeAlpine import bake
from BakeHighlands import catchments
from FjordSplits import hierarchy


ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/AzureFront/Fjord'
SOURCE = ROOT / 'Tools/FjordSource.npz'


def smooth(x):
    v = np.clip(x, 0, 1)
    return v*v*(3-2*v)


def drainage(h):
    # Steepest of eight downhill paths. Edge padding prevents cross-map flow.
    surface = nd.gaussian_filter(h, .82)
    padded = np.pad(surface, 1, mode='edge')
    best = np.zeros_like(h)
    route = np.full(h.shape, h.size, np.int32)
    index = np.arange(h.size, dtype=np.int32).reshape(h.shape)
    for dz, dx in ((0,1),(0,-1),(-1,0),(1,0),(1,1),(1,-1),(-1,1),(-1,-1)):
        fall = (surface-padded[1+dz:1+dz+len(h),1+dx:1+dx+len(h)]) / (1.414214 if dx*dz else 1.)
        take = (fall > best) & (h > 0)
        route[take] = index[take] + dz*len(h)+dx
        np.maximum(best,fall,out=best)
    del padded, best, index, surface, fall, take
    # Double path length each step. An absorbing sentinel collects every outlet.
    upstream = (h > 0).astype('f').ravel()
    jump = np.append(route.ravel(),np.int32(h.size))
    for _ in range(25):
        active = np.flatnonzero(jump[:-1] < h.size)
        if not len(active):
            break
        np.add.at(upstream,jump[active],upstream[active])
        jump = jump[jump]
    else:
        raise ValueError('Drainage cycle')
    return upstream.reshape(h.shape), route


def protected(sites):
    free = np.ones((4097,4097),'f')
    for s in sites:
        a = np.deg2rad(s['yaw'])
        x = np.arange(-40960,40961,20,dtype='f')-s['x']
        z = np.arange(-40960,40961,20,dtype='f')-s['z']
        ix,iz = abs(x)<3500, abs(z)<3500
        x,z = x[ix][None,:],z[iz][:,None]
        w,l = (600,1750) if s['airfield'] else (310,310)
        side = abs(x*np.cos(a)-z*np.sin(a))-w
        along = abs(x*np.sin(a)+z*np.cos(a))-l
        free[np.ix_(iz,ix)] *= smooth((np.hypot(np.maximum(side,0),np.maximum(along,0))-55)/430)
    return free


def sculpt(h,free):
    area,route = drainage(h)
    channel = np.log1p(area)/10
    del area
    bank = nd.gaussian_filter(channel,1.05)
    valley = nd.gaussian_filter(channel,4)
    broad = nd.gaussian_filter(h,6)
    minor = h-nd.gaussian_filter(h,1.45)
    dz,dx = np.gradient(nd.gaussian_filter(h,.95),20)
    grade = np.hypot(dx,dz)
    del dz,dx
    mask = free*smooth((h-3)/46)
    # Deepen existing convergences while retaining the broad glacial cross section.
    run = np.clip(2.9*bank+1.6*valley-.54,0,1)
    gorge = np.clip((broad-h)/24,0,1)
    high = smooth((grade-.025)/.42)
    cut = high*(run*(6+12*gorge)+7*np.maximum(0,channel-bank))
    # Transport a fraction of removed material into gentler reaches.
    load = (cut*mask).ravel()
    deposited = np.zeros_like(load)
    stop = (.07+.68*(1-high)).ravel()
    route = route.ravel()
    valid = route<h.size
    for _ in range(9):
        moved = np.bincount(route[valid],weights=load[valid],minlength=h.size).astype('f')
        load = moved*(1-stop)
        deposited += moved-load
    del load, moved, route, valid, stop
    fans = nd.gaussian_filter(deposited.reshape(h.shape),1.6)
    talus = smooth((nd.maximum_filter(grade,9)-.48)/.7)*(1-smooth(grade/.63))
    crest = np.tanh((h-broad)/24)
    change = mask*(high*(5.6*crest+3.4*np.tanh(minor/4))-cut+
                   np.minimum(4.5,.47*fans)+talus*(2.2-.44*minor))
    final = h+np.clip(change,-.45*np.maximum(0,h),15)
    print('Height delta m, percentiles 1/50/99',np.percentile(change,[1,50,99]),flush=True)
    # RGB = channel influence, sediment, convexity. A is the pad protection blend.
    return final, (np.clip(1.7*bank+.7*valley-.17,0,1),
                   np.clip(.4*talus+.19*fans,0,1),.5+.5*crest,free)


def chart(h):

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
    Image.fromarray(np.uint8(np.clip(rgb,0,255))).save(OUT/'Relief.png')

def build():
    sites = json.loads((OUT/'Sites.json').read_text())['sites']
    with np.load(SOURCE) as src:
        base = np.cumsum(src['dx'],axis=1,dtype=np.uint16)
    h = base.astype('f')*(5000/65535)-1000
    free = protected(sites)
    result, layers = sculpt(h,free)
    if not np.isfinite(result).all() or result.min() < -1000 or result.max() > 4000:
        raise ValueError('Invalid elevation range')
    q = np.rint((result+1000)*65535/5000).astype('<u2')
    if not np.array_equal(q[free==0],base[free==0]) or not np.array_equal(q<13107,base<13107):
        raise ValueError('Site or sea mask changed')
    for x,z,y in [(-37800,-37800,1450),(37800,37800,2050)]:
        clearance = y-result[2048+z//20,2048+x//20]
        print('Entry clearance',clearance)
        if clearance<100:
            raise ValueError('Entry obstructed')
    q.tofile(OUT/'Heights.bytes')
    chart(q[::-1].astype('f')*(5000/65535)-1000)
    # Store cell averages in a 40 m material map with no new world-space repeats.
    mapped = np.stack([a[:-1,:-1].reshape(2048,2,2048,2).mean((1,3)) for a in layers],-1)
    Image.fromarray(np.rint(mapped[::-1]*255).astype('uint8')).save(OUT/'Drainage.png')
    del layers,base,result,h
    grid = q.astype('f')*(5000/65535)-1000
    cells = (grid[:-1,:-1]+grid[1:,:-1]+grid[:-1,1:]+grid[1:,1:])*.25
    bake('Massif',cells,20.,False)
    catchments()
    hierarchy(grid,free,OUT/'Splits.bytes')


if __name__ == '__main__':
    build()
