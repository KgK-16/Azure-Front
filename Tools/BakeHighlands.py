"""Fjord drainage, forest stands, distant crowns and jointed rock."""
import json
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates
from BakeAlpine import ROOT, bake
from BakeWoodland import bake_woodland


def save(name, *channels):
    a = np.stack(channels, axis=-1)[::-1]
    Image.fromarray(np.rint(a.clip(0, 1)*255).astype("uint8")).save(ROOT/(name+".png"))
    print(name, a.shape, a.mean(axis=(0, 1)), flush=True)


def smooth(lo, hi, x):
    t = ((x-lo)/(hi-lo)).clip(0, 1)
    return t*t*(3-2*t)


def field(rng, z, x, rows, cols):
    a = rng.standard_normal((rows, cols), dtype="f")
    return map_coordinates(a, (z*rows, x*cols), order=3, mode="grid-wrap")


def catchments():
    rng = np.random.default_rng(108)
    grid = np.fromfile(ROOT/"Heights.bytes", "<u2").reshape(4097, 4097).astype("f")
    h = grid[1::2, 1::2]*(5000/65535)-1000
    z, x = np.indices(h.shape, dtype="f")
    dz, dx = np.gradient(gaussian_filter(h, .85), 40.)
    slope = np.hypot(dx, dz)
    # Advect irregular streaks along both sides of the local fall line.
    seed = gaussian_filter(rng.standard_normal(h.shape, dtype="f"), .76)
    ribs = seed.copy()
    for sign in (-1, 1):
        scale = sign / np.maximum(slope, .09)
        uv = (z+dz*scale, x+dx*scale)
        step = seed
        for i in range(7):
            step = map_coordinates(step, uv, order=1, mode="nearest")
            ribs += step * (1-i/8)
    crest = (h-gaussian_filter(h, 4))/(12+85*slope)
    ribs = np.tanh(.39*ribs + .93*crest)
    gz, gx = np.gradient(ribs)
    patches = gaussian_filter(rng.standard_normal(h.shape, dtype="f"), 3)*10
    patch = .55*patches + .38*field(rng, z/2048, x/2048, 56, 61) + .27*seed
    # Use the same drainage and exposure as Alpine. World-space tree positions stay stable.
    with Image.open(ROOT/'Drainage.png') as image:
        drainage = np.asarray(image,dtype='f')[::-1]/255
    moisture = drainage[...,0]-.48*drainage[...,1]-.34*(drainage[...,2]-.5)
    forest = smooth(-.48,.31,patch-.39*ribs+.08+.46*(moisture-.24))
    forest *= smooth(6,23,h)*(1-smooth(350,720,h+100*ribs))*(1-smooth(.36,.83,slope))
    for s in json.loads((ROOT/"Sites.json").read_text())["sites"]:
        a = np.deg2rad(s["yaw"])
        u, v = x*40-40940-s["x"], z*40-40940-s["z"]
        width, length = (620,1770) if s["airfield"] else (345,345)
        border = np.maximum(abs(u*np.cos(a)-v*np.sin(a))-width, abs(u*np.sin(a)+v*np.cos(a))-length)
        forest *= smooth(40,170,border)
        assert not forest[border < 0].any()
    save("Catchments", .5-.72*gx, .5-.72*gz, .5+.5*ribs, forest)


def fractures():
    rng = np.random.default_rng(713)
    z, x = np.indices((2048, 2048), dtype="f") / 2048
    def layer(r, c):
        return field(rng, z, x, r, c)

    fold = layer(5, 6)
    x += .009*fold + .002*layer(31, 24)
    z += .012*layer(8, 5) + .003*layer(21, 28)
    crack = layer(8, 27) + .23*layer(21, 54)
    beds = np.maximum(layer(26, 11), -.6*layer(15, 9))
    h = .95*fold + 1.05*beds + .59*abs(layer(12, 31))
    h += .58*np.tanh(5*crack) - .55*np.exp(-35*crack**2)
    h += .31*layer(43, 61) + .19*abs(layer(87, 50)) + .10*layer(130, 170)
    bake("Fracture", h, .125, True)


if __name__ == "__main__":
    catchments()
    fractures()
    bake_woodland()
