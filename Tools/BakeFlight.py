"""Bake per-tick drag and gravity for Azure Front's point projectiles."""
from pathlib import Path
import math
import re
import struct

root = Path(__file__).resolve().parents[1]
src = (root / "Assets/AzureFront/Combat/Ammunition.cs").read_text(encoding="utf-8")
dt = float(re.search(r"Fixed Timestep: ([.0-9]+)", (root / "ProjectSettings/TimeManager.asset").read_text())[1])
gravity = (root / "ProjectSettings/DynamicsManager.asset").read_text()
g = [float(v) for v in re.search(r"m_Gravity: \{x: (.*?), y: (.*?), z: (.*?)\}", gravity).groups()]
assert dt == 0.02 and g[0] == g[2] == 0
coeffs = [float(re.search(name + r"=([.0-9]+)f", src)[1])
          for name in ("Drag203", "Drag20", "DragCruise", "DragGlide")]
values = [dt, g[1] * dt, *coeffs]
# Bake the slope and intercept for one lookup at the gravity half-step.
def weights(sq, drag):
    k = drag * dt * math.sqrt(sq)
    half = 1 - k/2
    return k * half * half, 1 - k * half / 2


for drag in coeffs:
    for i in range(42*256):
        exponent, fraction = divmod(i, 256)
        lo = math.ldexp(1 + fraction / 256, exponent - 16)
        hi = math.ldexp(1 + (fraction+1) / 256, exponent - 16)
        for a,b in zip(weights(lo,drag), weights(hi,drag)):
            slope = (b-a)/(hi-lo)
            values.extend((slope, a-slope*lo))
out = root / "Assets/AzureFront/Lab/Resources/FlightSteps.bytes"
out.write_bytes(struct.pack(f"<{len(values)}f", *values))
print(out.name, out.stat().st_size)
