"""Bake the original spindle-shaped game mesh in local +Z, in AF units."""
import json
import math
from pathlib import Path

root = Path(__file__).resolve().parents[1] / "Assets/AzureFront/Lab/Resources"
profile = json.loads((root / "Weapons/ASM11.json").read_text())
batches = {}


def batch(color):
    return batches.setdefault(color, dict(color=color, joint=-1, xyz=[], indices=[], pivot=[0]*3, axis=[0]*3))


def surface(color, rings):
    b = batch(color)
    start = len(b["xyz"]) // 3
    count = len(rings[0])
    for n, ring in enumerate(rings):
        for i, point in enumerate(ring):
            b["xyz"].extend(round(c, 6) for c in point)
            if n:
                a = start + (n-1)*count + i
                c = start + (n-1)*count + (i+1) % count
                b["indices"].extend([a, c, a+count, c, c+count, a+count])


def lathe(color, sections):
    surface(color, [[(r*math.cos(i*math.tau/32), r*math.sin(i*math.tau/32), z)
                     for i in range(32)] for z, r in sections])


lathe("A0B4C3", [(-3.55,.342),(-3.45,.37),(-3.32,.38),(2.3,.38),
                  (2.54,.373),(2.8,.349),(3,.307),(3.13,.263),(3.19,.224)])
lathe("435568", [(-3.6,.32),(-3.55,.342),(-3.5,.345)])
lathe("202936", [(-3.34,.001),(-3.34,.245),(-3.6,.275),(-3.6,.32)])
lathe("314052", [(3.19,.224),(3.16,.19),(3.11,.145),(3.11,.001)])
lathe("D1DCE3", [(3.11,.155),(3.25,.126),(3.6,.001)])
for z in (-3.29,-1.62,1.9):
    lathe("72899B", [(z,.381),(z+.026,.381)])
for j in range(4):
    a = j * math.pi/2
    for inner, outer, front, back, sweep, thick in [
            (.35,.739,-2.36,-3.47,.69,.038),(.35,.568,-.42,-1.9,1.13,.025),
            (.362,.399,1.40,-2.45,.26,.037)]:
        def ring(r,z,t):
            return [(r*math.cos(a)-w*math.sin(a), r*math.sin(a)+w*math.cos(a), f)
                    for w,f in [(t,back),(t,z),(-t,z),(-t,back)]]
        surface("8BA0B2", [ring(inner,front,thick),ring(outer,front-sweep,thick*.48),
                           ring(outer,front-sweep,.00001)])
points = [b["xyz"][i:i+3] for b in batches.values() for i in range(0,len(b["xyz"]),3)]
length = max(p[2] for p in points) - min(p[2] for p in points)
span = 2*max(math.hypot(*p[:2]) for p in points)
assert length <= profile["length"] and span <= profile["span"]
print(length, span, sum(len(b["indices"])//3 for b in batches.values()))
(root / (profile["model"] + ".bytes")).write_text(json.dumps(dict(batches=list(batches.values())),separators=(",",":")))
