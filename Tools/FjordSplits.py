"""Nested diamond bisection. See Docs/Decisions/FjordTerrain.md."""
import numpy as np

BLOCK = 256
LIMIT = (.55, 3.2, 12., 42.)


def hierarchy(grid, free, path, limits=LIMIT):
    # A vertex stores how many levels require its split. Shared midpoints synchronize
    # both triangles. Child demand propagates to both parents before coarsening.
    h = np.maximum(grid, -6.)
    n = len(h)
    err = np.zeros_like(h)
    levels = np.zeros_like(h,dtype='u1')
    levels[::BLOCK,::BLOCK] = len(limits)
    def split(y,x,endpoints,children):
        # Keep temporary arrays bounded on large terrain bakes.
        for start in range(0,len(y),192):
            rows(y[start:start+192],x,endpoints,children)

    def rows(y,x,endpoints,children):
        at = np.ix_(y,x)
        v = h[at]
        e = np.zeros_like(v)
        protect = np.zeros_like(v,dtype=bool)
        for dy,dx in endpoints:
            a = h[np.ix_(y-dy,x-dx)]
            b = h[np.ix_(y+dy,x+dx)]
            np.maximum(e,abs(v-.5*(a+b)),out=e)
            protect |= ((a<0)!=(b<0)) | ((v<0)!=(a<0))
        if free is not None: e[(free[at]==0) & (e>.015)] = 100
        e[protect] = 100
        for dy,dx in children:
            cy,cx = y+dy,x+dx
            valid_y,valid_x = (cy>=0)&(cy<n),(cx>=0)&(cx<n)
            e[np.ix_(valid_y,valid_x)] = np.maximum(e[np.ix_(valid_y,valid_x)],
                err[np.ix_(cy[valid_y],cx[valid_x])]*1.075)
        edge = ((y[:,None]%BLOCK)==0) | ((x[None,:]%BLOCK)==0)
        e[edge & (e>limits[0])] = 100
        err[at] = np.minimum(e,100)
        levels[at] = np.searchsorted(limits,e,side='left')
    d = 1
    while d < BLOCK:
        even = np.arange(0,n,2*d)
        odd = np.arange(d,n,2*d)
        sub = [(i,j) for i in (-d//2,d//2) for j in (-d//2,d//2)] if d>1 else []
        split(even,odd,[(0,d)],sub)
        split(odd,even,[(d,0)],sub)
        # Bound both diagonals conservatively, independent of the root orientation.
        split(odd,odd,[(d,d),(d,-d)],[(0,d),(0,-d),(d,0),(-d,0)])
        d *= 2
    for edge in (levels[::BLOCK,:],levels[:,::BLOCK]):
        if np.any((edge!=0)&(edge!=len(limits))):
            raise ValueError('Unstable border')
    print('Split ranks',np.bincount(levels.ravel()),flush=True)
    # Euler counts include shared vertices separately in each renderer.
    totals = np.zeros(4,dtype=np.int64)
    for y in range(0,n-1,BLOCK):
        for x in range(0,n-1,BLOCK):
            box = np.s_[y:y+BLOCK+1,x:x+BLOCK+1]
            if grid[box].max()<0:
                continue
            tile = levels[box]
            for i in range(len(totals)):
                keep = tile>i
                boundary = keep[[0,-1]].sum()+keep[1:-1,[0,-1]].sum()
                totals[i] += 2*keep.sum()-boundary-2
    print('Uniform level triangle counts before culling',totals)
    if path is not None: levels.tofile(path)
    return levels


if __name__ == '__main__':
    from BakeFjord import OUT, protected
    import json
    sites=json.loads((OUT/'Sites.json').read_text())['sites']
    h=np.fromfile(OUT/'Heights.bytes','<u2').reshape(4097,4097).astype('f')*(5000/65535)-1000
    hierarchy(h,protected(sites),OUT/'Splits.bytes')
