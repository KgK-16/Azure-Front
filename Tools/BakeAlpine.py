"""Bake linear normal XZ, sky visibility and horizon or relief for Alpine."""
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.interpolate import LinearNDInterpolator
from scipy.ndimage import map_coordinates

ROOT = Path(__file__).resolve().parents[1] / "Assets/AzureFront/Fjord"


def horizon(h, step, dx, dz, radii, repeat):
    """Maximum rise/run along a sampled ray. Clamp at the world border."""
    best = np.zeros_like(h)
    for r in radii:
        x, z = round(dx*r), round(dz*r)
        if repeat:
            sample = np.roll(h, (-z, -x), axis=(0, 1))
        else:
            n = len(h)
            sample = h.take(np.arange(n)+z, 0, mode="clip").take(np.arange(n)+x, 1, mode="clip")
        np.maximum(best, (sample-h) / (step*float(np.hypot(x, z))), out=best)
    return best


def bake(name, h, step, repeat, face_height=None):
    if repeat:
        dz, dx = [(np.roll(h, -1, a)-np.roll(h, 1, a))/(2*step) for a in (0, 1)]
        # A partial face average makes planes readable in ambient light.
        relief = h if face_height is None else .42*h + .58*face_height
        aux = .5 + .48*np.tanh(relief/2.5)
        radii = [1, 3, 8, 24, 64, 160]
    else:
        dz, dx = np.gradient(h, step)
        # Incoming light at Highlands heading -52 degrees. Encode slopes up to 2.
        ray = np.radians(52)
        aux = .5*horizon(h, step, np.sin(ray), -np.cos(ray),
                         [4, 6, 8, 10, 13, 16, 20, 25, 32, 40, 50, 64, 80, 100, 128, 160, 200, 256], False)
        radii = [2, 5, 12, 30, 75, 180]
    inv = .5/np.sqrt(1 + dx*dx + dz*dz)
    sky = np.ones_like(h)
    for a in np.arange(8)*np.pi/4:
        slope = horizon(h, step, np.cos(a), np.sin(a), radii, repeat)
        sky -= .125*slope/np.sqrt(1 + slope*slope)
    packed = np.stack([.5-dx*inv, .5-dz*inv, sky, aux], axis=-1)
    if repeat:
        packed = packed.reshape(512, 4, 512, 4, 4).mean(axis=(1, 3))
    data = np.rint(packed[::-1].clip(0, 1)*255).astype("uint8")
    Image.fromarray(data).save(ROOT / (name+".png"), compress_level=2)
    print(name, data.shape, data.mean(axis=(0, 1)), flush=True)


def bedrock():
    """Bake a seamless triangulated height surface without changing the game mesh."""
    rng = np.random.default_rng(4708)
    # Jittered sites keep large planes while avoiding a regular diamond pattern.
    shape = (19, 26)
    sites = (np.indices(shape).reshape(2, -1).T + rng.uniform(.03, .97, (np.prod(shape), 2))) / shape

    def beds(rows, cols):
        return map_coordinates(rng.standard_normal((rows, cols)),
                               (sites.T * [[rows], [cols]]), order=3, mode="grid-wrap")

    heights = 1.65*beds(4, 6) + 1.3*beds(6, 15) + .58*rng.standard_normal(len(sites))
    heights -= heights.mean()
    offsets = np.indices((3, 3)).reshape(2, -1).T - 1
    points = (sites[None, :, :] + offsets[:, None, :]).reshape(-1, 2)
    samples = np.tile(heights, len(offsets))
    terrain = LinearNDInterpolator(points, samples)
    axis = (np.arange(2048)+.5)/2048
    coords = np.stack(np.meshgrid(axis, axis, indexing="ij"), axis=-1)
    faces = terrain.tri.find_simplex(coords)
    assert faces.min() >= 0
    means = samples[terrain.tri.simplices].mean(axis=1)
    return terrain(coords).astype("f"), means[faces].astype("f")


def bake_bedrock():
    h, face_height = bedrock()
    bake("Bedrock", h, .125, True, face_height)


if __name__ == "__main__":
    bake_bedrock()
    grid = np.fromfile(ROOT / "Heights.bytes", "<u2").reshape(4097, 4097).astype("f")
    cells = (grid[:-1, :-1]+grid[1:, :-1]+grid[:-1, 1:]+grid[1:, 1:])*(1250/65535)-1000
    bake("Massif", cells, 20., False)
