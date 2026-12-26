"""Generate the seamless density and approximate skylight field for the URP sky."""
from pathlib import Path
import numpy as np
from scipy.ndimage import map_coordinates

output = Path(__file__).resolve().parents[1] / "Assets/AzureFront/Lab/Resources"
rng = np.random.default_rng(7014)


def noise(shape, cells):
    field = rng.standard_normal(cells).astype("f")
    uv = np.indices(shape, dtype="f")
    for axis, n in enumerate(cells):
        uv[axis] *= n / shape[axis]
    return map_coordinates(field, uv, order=3, mode="grid-wrap")


def unit(x):
    return np.clip(x, 0, 1)


def save(name, data):
    (output / (name + ".bytes")).write_bytes((unit(data)*255 + .5).astype("uint8").tobytes())


def bake():
    # Unity X runs fastest. Z in the texture is altitude.
    shape = (48, 256, 256)
    h = (np.arange(48, dtype="f")[:, None, None]+.5)/48
    banks = noise((256, 256), (5, 5))
    towers = noise((256, 256), (12, 12))
    cap = .215 + .195*banks + .155*towers
    billows = sum(noise(shape, (k, 6*k, 6*k))*amp for k, amp in
                  [(2, .105), (4, .063), (8, .046), (16, .021), (32, .009)])
    # Broad bases narrow into rounded towers. Preserve gaps between banks.
    density = unit((cap + billows - .155 - .41*h - .54*h*h)*4.3)
    density *= unit((h-.085+.32*billows)*16)*unit((1-h)*9)
    # Integrate towards the lit side of the banks. This is baked once.
    shade = np.zeros_like(density)
    for i in range(46, -1, -1):
        above = np.roll(shade[i+1]+density[i+1], -1, axis=1)
        shade[i] = .94*(.55*above + .45*(shade[i+1]+density[i+1]))
    light = .115+.29*h+.595*np.exp(-.24*shade)
    save("Cumulus", np.stack((density, light), axis=-1))
    fine = sum(noise((64,)*3, (k,)*3)*amp for k, amp in [(6, .18), (12, .095), (24, .055), (48, .027)])
    save("Billows", .5+fine)


if __name__ == "__main__":
    bake()
