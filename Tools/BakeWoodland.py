"""Coordinated near trees, distant crowns and lowland materials for Fjord."""
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates
from scipy.spatial import cKDTree

ROOT = Path(__file__).resolve().parents[1] / "Assets/AzureFront/Fjord"


def save(name, *channels):
    a = np.stack(channels, axis=-1)[::-1]
    Image.fromarray(np.rint(a.clip(0, 1)*255).astype("uint8")).save(ROOT/(name+".png"))


def noise(rng, z, x, rows, cols):
    grid = rng.standard_normal((rows, cols), dtype="f")
    return map_coordinates(grid, (z*rows, x*cols), order=3, mode="grid-wrap")


def conifer(rng, variant):
    width = [.19,.27,.25,.29,.21,.23,.33,.31][variant]
    base = [.12,.08,.23,.15,.38,.29,.44,.47][variant]
    lean = rng.uniform(-.075,.075)
    branches = []
    for i in range(125):
        t = i/125
        y = base+(.98-base)*t
        angle = 2.4*i+rng.uniform(-.4,.4)
        along = np.array([np.cos(angle), 0, np.sin(angle)])
        side = np.array([-along[2], 0, along[0]])
        radius = width*(1-t)**(.74 if variant<4 else .48)*rng.uniform(.52,1.08)
        if variant>=6:
            radius *= .58+.58*np.sin(t*np.pi)
        if rng.random()<.14 and t<.86:
            continue
        u = rng.random((29, 1, 1))
        v = rng.random((29, 53, 1))
        spread = rng.choice([-1,1],(29,1,1))
        pts = radius*(along*(u+.24*v*(1-u)) + side*.34*spread*v*(1-.82*u))
        droop = .68 if variant<4 else .23
        pts[:,:,1] = y + radius*(-droop*u+.27*u*u+.18*v)[:,:,0]
        pts[:,:,0] += lean*y*y
        pts += rng.normal(size=pts.shape)*(.002+.006*(1-y))
        brightness = (.25+.84*y)*(.31+.9*v+.46*u)*rng.uniform(.55,1.32)
        branches.append(np.concatenate([pts,brightness],axis=-1).reshape(-1,4))
    return np.concatenate(branches)


def deciduous(rng, variant):
    # Offset secondary crowns around a tapered central leader.
    width = [.29,.25,.36,.25,.30,.34,.22,.33][variant]
    base = [.3,.24,.34,.18,.39,.2,.29,.22][variant]
    lean = rng.uniform(-.08,.08)
    clusters = []
    leaders = rng.uniform(-.19,.19,(6,2))
    for i in range(54):
        t = rng.uniform(.03,.94)
        angle = 2.4*i
        y = base+t*(.92-base)
        r = width*(1-(2*t-1)**2)**.42*rng.uniform(.18,.75)
        x,z = leaders[i%6]*y+[r*np.cos(angle)+lean*y, r*np.sin(angle)]
        # A visible branch connects each cloud of leaves to the trunk.
        l = rng.random(260)
        stem = np.stack([x*l, y-.21*(1-l), z*l, .19+.08*l],axis=1)
        clusters.append(stem)
        center = np.array([x,y,z])
        for _ in range(7):
            c = center+rng.normal(0,.038,3)
            pt = rng.normal(size=(410,3))
            pt /= np.maximum(1,np.linalg.norm(pt,axis=1)[:,None])
            pt *= rng.random((410,1))**.35
            lit = (.24+.91*y)*(.72+.46*pt[:,1]+.23*pt[:,0])*rng.uniform(.64,1.44)
            pts = c+pt*[.079,.078,.079]*rng.uniform(.65,1.24)
            clusters.append(np.column_stack((pts,lit)))
    return np.concatenate(clusters)


def trees():
    atlas = np.zeros((2048,2048,4),dtype="uint8")
    for i in range(16):
        rng = np.random.default_rng(411+i)
        pts = conifer(rng,i) if i<8 else deciduous(rng,i-8)
        x,y,z,light = pts.T
        y *= .98/y.max()
        scale = .42/max(.42,abs(x).max(),abs(z).max())
        x *= scale
        z *= scale
        tint = ([88,127,99],[105,142,81],[125,147,72],[86,122,75],
                [123,152,79],[144,166,81],[109,150,84],[161,159,74])[i//2]
        for top in (0,1):
            u = np.rint(128+x*282).astype(int).clip(3,252)
            v = np.rint(256-z*428 if top else 474-y*437).astype(int).clip(3,508)
            order = np.argsort(y if top else z,kind="stable")
            row = (1-i//8)*512 + (1-top)*1024
            tile = atlas[2048-row-512:2048-row,(i%8)*256:(i%8+1)*256]
            if not top:
                tile[262:508,126:130] = [66,53,40,255]
            shade = np.clip(light*(.79+.45*np.tanh(9*x)+.22*top),.085,1.5)
            color = np.column_stack((shade[:,None]*tint,np.full_like(x,255))).astype("uint8")
            for dx,dv in ((0,1),(-1,0),(1,0),(0,-1),(0,0)):
                tile[v[order]+dv,u[order]+dx] = color[order]
    # Vertical supersampling keeps branch edges without storing 512 rows per view.
    Image.fromarray(atlas).resize((2048,1024),Image.Resampling.BOX).save(ROOT/"Pines.png")
    return atlas


def space_stems(records, rng):
    # Resolve overlaps after quantization, including across tile boundaries.
    row,col,_ = np.indices(records.shape[:3])
    origins = np.stack((col,row),axis=-1).reshape(-1,2)*255
    offsets = records[...,:2].reshape(-1,2).astype(int)
    for _ in range(32):
        points = (origins+offsets)%(32*255)
        tree = cKDTree(points,boxsize=32*255)
        pairs = tree.query_pairs(3*255/40,output_type="ndarray")
        if not len(pairs):
            records[...,:2] = offsets.reshape(records.shape[:3]+(2,))
            return
        move = np.unique(pairs[:,1])
        offsets[move] = rng.integers(0,255,(len(move),2))
    raise RuntimeError("Could not separate tree stems by three metres")


def woodland(atlas):
    rng = np.random.default_rng(506)
    # Each 40 m block stores 16 shuffled tree records. Rank determines draw range.
    z,x = np.indices((128,128),dtype="f")/128
    age = noise(rng,z,x,16,16)
    mix = .66*noise(rng,z,x,9,10)+.23*age+.85*rng.standard_normal(x.shape)
    species = rng.integers(0,8,x.shape)+8*(mix>.47)
    height = np.clip(.52+.20*age+.22*rng.standard_normal(x.shape)-.11*(species>=8),0,1)
    # Cluster and bend the jittered lattice. Keep the same centers at every LOD.
    dx = (x*128%4+.5+rng.uniform(-.48,.48,x.shape)+.48*noise(rng,z,x,27,24))/4
    dz = (z*128%4+.5+rng.uniform(-.48,.48,x.shape)+.48*noise(rng,z,x,25,29))/4
    records = np.stack((dx%1,dz%1,height,(species*16+rng.integers(0,16,x.shape))/255),axis=-1)
    records = records.reshape(32,4,32,4,4).transpose(0,2,1,3,4).reshape(32,32,16,4)
    rank = np.argsort(rng.random((32,32,16))-.34*records[:,:,:,2],axis=2)
    records = np.take_along_axis(records,rank[...,None],axis=2)
    records = np.rint(records.clip(0,1)*255).astype("uint8")
    space_stems(records,rng)
    Image.fromarray(records.reshape(32,512,4)[::-1]).save(ROOT/"Stand.png")

    # Project actual top sprites to a 1280 m tile with depth and directional shade.
    top = atlas[1024:,:,:3].reshape(2,512,8,256,3).transpose(0,2,1,3,4).reshape(16,512,256,3)
    row,col,_ = np.indices((32,32,16))
    a = (row+records[...,1]/255)*32-.5
    b = (col+records[...,0]/255)*32-.5
    size = (8+records[...,2]/255*16)*.8
    kind = records[...,3]//16
    light = np.zeros((1024,1024),dtype="f")
    pigment = np.zeros_like(light)
    heights = np.zeros_like(light)
    for i in range(-9,10):
        for j in range(-9,10):
            u = (np.rint(b)+j-b)/size
            v = (np.rint(a)+i-a)/size
            sample = top[kind,np.rint(256-428*v).astype(int).clip(0,511),
                         np.rint(128+282*u).astype(int).clip(0,255)]
            dest = ((np.rint(a).astype(int)+i)%1024,(np.rint(b).astype(int)+j)%1024)
            lit = sample[...,1]/153
            np.maximum.at(light,dest,lit)
            np.maximum.at(pigment,dest,lit*(kind>=8))
            np.maximum.at(heights,dest,size*np.maximum(.04,1-1.6*np.hypot(u,v))*(lit>.015))
    shadow = np.zeros_like(light)
    for reach in range(24):
        projected = np.roll(heights,(round(.616*reach),round(-.788*reach)),axis=(0,1))
        shadow = np.maximum(shadow,projected-reach*.65)
    shadow = gaussian_filter(np.minimum(1,shadow*.23),.83,mode="wrap")
    # Include filtered light from neighboring foliage in the low-frequency canopy.
    fringe = gaussian_filter(light,1.7,mode="wrap")
    save("Canopy", .65*light+.58*fringe, pigment*.69, heights/18, shadow)


def meadows():
    rng = np.random.default_rng(250)
    z,x = np.indices((1024,1024),dtype="f")/1024
    def layer(r,c):
        return noise(rng,z,x,r,c)
    fine = layer(317,370)
    z += .012*layer(7,8)+.0018*layer(23,31)+.00056*fine
    x += .017*layer(8,6)+.002*layer(32,22)+.0005*layer(150,160)
    wet = .53*layer(8,11)+.34*layer(25,36)+.24*layer(68,53)+.09*fine
    # Narrow damp seams between patches of heath, with irregular dry interiors.
    points = rng.random((106,2))
    d,idx = cKDTree(points,boxsize=1).query(np.stack((z%1,x%1),axis=-1),k=2)
    seam = np.exp(-320*(d[:,:,1]-d[:,:,0]))
    parcel = rng.uniform(-1,1,len(points))[idx[:,:,0]]
    tufts = .52*layer(91,140)+.3*layer(214,165)+.3*fine
    dry = .34*layer(14,9)+.21*layer(58,37)+.16*tufts+.56*parcel
    drainage = np.exp(-14*(wet-.44)**2)
    save("Meadow",.5+.32*wet,.5+.36*dry,.5+.37*tufts,.65*seam+.35*drainage)


def bake_woodland():
    woodland(trees())
    meadows()


if __name__ == "__main__":
    bake_woodland()
