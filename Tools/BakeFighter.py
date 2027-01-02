"""Validate v1 SI tables and bake a Unity Resources TextAsset."""
import argparse
import bisect
import csv
import json
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'Docs/Fighter'
TARGET = ROOT / 'Assets/AzureFront/Lab/Resources/TwinFin.bytes'
IDS = 'WingL WingR TailL TailR FinL FinR EngineL EngineR Body'.split()


class Row(dict):
    def require(self, ok, field, reason):
        if not ok:
            raise ValueError(f'{self.where}: {field}: {reason}')


def read(folder, name, fields, keys=None):
    path = folder / (name + '.csv')
    with path.open(encoding='utf-8-sig', newline='') as stream:
        lines = csv.reader(stream)
        if next(lines, []) != fields.split():
            raise ValueError(f'{path}:1: header: expected {fields}')
        rows = []
        for number, values in enumerate(lines, 2):
            row = Row()
            row.where = f'{path}:{number}'
            row.require(len(values) == len(fields.split()), 'columns', 'wrong count')
            for key, value in zip(fields.split(), values):
                if key in ('id', 'kind', 'profile'):
                    row.require(value.isidentifier(), key, 'expected identifier')
                else:
                    try:
                        value = float(value)
                    except ValueError:
                        row.require(False, key, 'expected number')
                    row.require(math.isfinite(value) and abs(value) < 1e30, key, 'invalid float')
                    if key in 'kg ix iy iz speed_mps throttle_per_s limit_deg rate_dps tau_s rho_kg_m3'.split():
                        row.require(value > 0 or (name == 'Engines' and key == 'speed_mps' and value == 0),
                                    key, 'expected positive value (static engine speed may be zero)')
                    if key in ('cd', 'newton', 'thrust', 'area_m2'):
                        row.require(value >= 0, key, 'negative')
                row[key] = value
            rows.append(row)
    if not rows:
        raise ValueError(f'{path}:2: rows: empty')
    if keys is None:
        return rows
    result = {}
    for r in rows:
        key = r['id']
        r.require(key in keys and key not in result, 'id', 'unknown or duplicate')
        result[key] = r
    rows[-1].require(len(result) == len(keys), 'id', f'missing {set(keys)-result.keys()}')
    return result


def vector(row, fields):
    return dict(zip('xyz', (row[k] for k in fields.split())))


def curves(rows, key, first=None, last=None):
    groups = {}
    for r in rows:
        group = groups.setdefault(r.get('profile', ''), [])
        r.require(not group or r[key] > group[-1][key], key, 'must increase')
        group.append(r)
    for group in groups.values():
        group[0].require(first is None or group[0][key] == first, key, f'expected {first}')
        group[-1].require(len(group) >= 2 and (last is None or group[-1][key] == last), key, 'incomplete range')
    return groups


def polar(group):
    angles = [r['deg'] for r in group]
    for r in group:
        r.require(r['deg'] == round(r['deg']), 'deg', 'use whole degrees')
    result = {}
    for key in ('cl', 'cd'):
        group[-1].require(group[-1][key] == group[0][key], key, 'open seam')
        values = []
        for i in range(-180, 180):
            x = i
            j = bisect.bisect_right(angles, x)
            a, b = group[j-1], group[j]
            values.append(round(a[key]+(b[key]-a[key])*(x-angles[j-1])/(angles[j]-angles[j-1]), 8))
        result[key] = values
    return result


def bake(folder=SOURCE, aircraft="TwinFin"):
    recon = aircraft == "Recon"
    ids = "WingL WingR TailL TailR Fin Prop Body".split() if recon else IDS
    surfaces = 5 if recon else 6
    def table(*args):
        shared = recon and args[0] in ("Atmosphere","Polars","Body")
        return read(folder.parent if shared else folder, *args)
    a = table('Aircraft', 'id version kg cx cy cz ix iy iz rx ry rz alt_m speed_mps throttle throttle_per_s',
              [aircraft])[aircraft]
    a.require(a['version'] == 1, 'version', 'expected 1')
    a.require(2*max(a['ix'],a['iy'],a['iz']) <= a['ix']+a['iy']+a['iz'], 'ix/iy/iz', 'impossible inertia tensor')
    a.require(0 <= a['throttle'] <= 1, 'throttle', 'outside 0..1')
    a.require(a['alt_m'] > 0, 'alt_m', 'expected airborne')
    a.update(com=vector(a, 'cx cy cz'), inertia=vector(a, 'ix iy iz'), axes=vector(a, 'rx ry rz'))
    sections = table('Stations', 'id kind x_m y_m z_m pitch_deg yaw_deg roll_deg area_m2 profile', ids)
    controls = table('Controls', 'id pitch roll yaw trim_deg limit_deg rate_dps effect', ids[:surfaces])
    profiles = curves(table('Polars', 'profile deg cl cd'), 'deg', -180, 180)
    engines = curves(table('Engines', 'profile speed_mps newton tau_s'), 'speed_mps', 0)
    bodies = curves(table('Body', 'profile deg cd'), 'deg', 0, 180)
    air = curves(table('Atmosphere', 'alt_m rho_kg_m3 thrust'), 'alt_m', 0)['']
    a.update(air=air, polars=[polar(g) for g in profiles.values()], stations=[])
    for i, key in enumerate(ids):
        r = sections[key]
        kind = 'surface' if i < surfaces else 'engine' if key != 'Body' else 'body'
        r.require(r['kind'] == kind, 'kind', f'expected {kind}')
        r.require(kind == 'engine' or r['area_m2'] > 0, 'area_m2', 'must be positive')
        p = r['profile']
        groups = dict(surface=profiles, engine=engines, body=bodies)[kind]
        r.require(p in groups, 'profile', 'unknown reference')
        # Approximate removable masses inside the authored loaded mass budget.
        r['massKg'] = a['kg']*(.044 if key.startswith('Wing') else .035 if kind=='engine' else .011 if kind=='surface' else 0)
        r.update(position=vector(r, 'x_m y_m z_m'), rotation=vector(r, 'pitch_deg yaw_deg roll_deg'),
                 type=['surface', 'engine', 'body'].index(kind), index=list(groups).index(p))
        if kind == 'surface':
            c = controls[key]
            c.require(abs(c['trim_deg']) <= c['limit_deg'], 'trim_deg', 'outside travel')
            r.update(c)
            r['mix'] = vector(c, 'pitch roll yaw')
        a['stations'].append(r)
    a['profile'] = json.loads((folder/'Systems.json').read_text(encoding='utf-8-sig'))
    profile = a['profile']
    if len(profile['trimCurve']) < 2 or profile['rollReference'] <= 0:
        raise ValueError('Systems.json: invalid trim curve or roll authority')
    if profile['wingSamples'] not in (1, 2, 3) or not 0 <= profile['assist'] <= 1:
        raise ValueError('Systems.json: invalid wing subdivision or assist')
    if len(profile['legs']) != 3 or any(len(leg['keys']) < 2 for leg in profile['legs']):
        raise ValueError('Systems.json: expected three animated legs')
    a['jets'] = [dict(points=g) for g in engines.values()]
    a['hull'] = bodies[sections['Body']['profile']]
    # Control law settings live in the vehicle registration.
    for key in ['rollReference', 'trimSlope', 'bodySlope', 'thrustCorrection', 'trimCurve', 'mouseGain', 'bankGain', 'assist', 'roll', 'pitch', 'yaw', 'maxG', 'minG', 'upper', 'lower', 'bank']:
        profile.pop(key, None)
    return json.dumps(a, separators=(',', ':'), allow_nan=False).encode()


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check', action='store_true')
    args = parser.parse_args()
    for name, folder, target in [("TwinFin", SOURCE, TARGET), ("Recon", SOURCE/"Recon", TARGET.with_name("ReconFlight.bytes"))]:
        data = bake(folder, name)
        if args.check:
            if not target.exists() or target.read_bytes() != data:
                raise SystemExit(f'Stale {target.name}. Run python -B Tools/BakeFighter.py')
        else:
            target.write_bytes(data)
        print(name, 'v1 verified', len(data), 'bytes')
