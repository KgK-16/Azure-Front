"""Condense native measurements into one small transfer record. No AF writes."""
import argparse
import json
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
STORE = Path.home() / "AppData/LocalLow/Jundroo/SimplePlanes 2/FlightRecorder"


def latest(mode):
    for folder in sorted(STORE.iterdir(), reverse=True):
        info = folder / 'craft.txt'
        if not info.exists() or (folder/'excluded.txt').exists():
            continue
        if mode == info.read_text(encoding='utf-8-sig').splitlines()[1]:
            if mode == 'passive' or ((folder/'status').exists() and (folder/'status').read_text()=='complete'):
                return folder
    raise ValueError('No matching recording')


def read(file):
    rows = np.genfromtxt(file, delimiter=',', names=True, dtype=None, encoding='utf8', ndmin=1).view(np.recarray)
    if not len(rows):
        raise ValueError(f'No samples in {file}')
    for col in rows.dtype.names:
        if rows[col].dtype.kind in 'fi' and not np.isfinite(rows[col]).all():
            raise ValueError(f'Non-finite {col} in {file}')
    return rows


def metrics(trials):
    neutral, pitch, roll, yaw = trials
    def at(a, t):
        return a[np.argmin(abs(a.t-t))]
    def peak(a, field, end):
        return max(abs(a[field][(a.t>=.5)&(a.t<end)]))
    crossed = roll.t[(roll.t>=1.6)&(roll.r<=0)]
    return dict(pitch=peak(pitch,'p',2.5), normal=peak(pitch,'g',2.5),
                roll=peak(roll,'r',1.6), yaw=peak(yaw,'y',2.5),
                pitch_half=at(pitch,1).p-at(neutral,1).p,
                roll_half=at(roll,1).r-at(neutral,1).r,
                reverse_s=crossed[0]-1.6 if len(crossed) else None,
                speed_delta=at(pitch,2.5).speed-at(neutral,2.5).speed,
                pitch_release=at(pitch,3).p, neutral_vy=at(neutral,3).vy)


def aggregate(folder, compare):
    name,mode,*info = (folder/'craft.txt').read_text(encoding='utf-8-sig').splitlines()
    if (folder/'excluded.txt').exists():
        raise ValueError('Excluded development run')
    config=dict(x.split('=') for line in info for x in line.split())
    a=read(folder/'flight.csv')
    b=read(folder/'bodies.csv')
    scale=float(config['massScale'])
    mass=b.massNative/scale
    pos=np.column_stack([b.x,b.y,b.z])
    center=np.average(pos,weights=mass,axis=0)
    inertia=np.zeros((3,3))
    for part,offset,m in zip(b,pos-center,mass):
        x,y,z,q=part.qx,part.qy,part.qz,part.qw
        skew=np.array([[0,-z,y],[z,0,-x],[-y,x,0]])
        rot=np.eye(3)+2*(q*skew+skew@skew)
        inertia+=rot@np.diag([part.Ix,part.Iy,part.Iz])@rot.T/scale
        inertia+=m*((offset@offset)*np.eye(3)-np.outer(offset,offset))
    source=folder/'source.sha256'
    result=dict(name=name,mode=mode,source=source.read_text(encoding='utf-8-sig').strip() if source.exists() else None,
                samples=len(a),native=config,body_count=len(b),mass_est_kg=mass.sum(),
                center_m=center.tolist(),inertia_est_kg_m2=inertia.tolist())
    lines=[f'{name} | {mode} | {len(a)} rows | {len(b)} bodies | {mass.sum():.0f} kg estimated']
    if mode=='passive':
        good=a[(a.air>30)&(a.gear==0)]
        result['airborne_rows']=len(good)
        if len(good):
            result['observed_abs_peaks']={f:max(abs(good[f])) for f in ['air','p','r','y','g']}
            lines.append(str({k:round(float(v),2) for k,v in result['observed_abs_peaks'].items()}))
        else:
            lines.append('No gear-up samples above 30 m/s')
        return result, lines
    if (folder/'status').read_text()!='complete' or set(a.trial)!=set(range(12)):
        raise ValueError('Incomplete map')
    if compare:
        ledger=json.loads((ROOT/'Docs/Fighter/Seablade.json').read_text())
        if not result['source'] or result['source'].lower()!=ledger['sha256'].lower():
            raise ValueError('AF pulse comparison requires the matching Seablade snapshot')
    wings=folder/'wings.csv'
    if wings.stat().st_size>150:
        w=read(wings)
        result['surfaces']=[dict(part=int(i),sections=int(s.slices[0]),area=s.area[0],
                           slope_native=np.median(s.slopeRaw),lift_peak_native=np.median(s.liftMaxRaw))
                           for i in sorted(set(w.part)) if len(s:=w[w.part==i])]
        lines.append(f"{len(result['surfaces'])} surfaces | {sum(i['sections'] for i in result['surfaces'])} sections")
    sweep=read(folder/'sweep.csv')
    if len(sweep)!=1080 or np.ptp(sweep.g)<.1:
        raise ValueError('Invalid sweep response')
    result['response']=[]
    result['sweep']=[]
    lines.append('m/s sim pitch roll yaw g reverse_s pitch_half roll_half')
    for idx,v in enumerate([110,150,240]):
        group=[a[a.trial==idx*4+j] for j in range(4)]
        for j,t in enumerate(group):
            if (len(t)<100 or t.t[-1]<3.47 or abs(t.speed[0]-v)>.2 or abs(t.h[0]-3000)>.5
                    or max(abs(np.diff(t.t)-float(config['dt'])))>.0011):
                raise ValueError(f'Bad start or interval: {idx}/{j}')
        runs={'SP2':group}
        if compare:
            af=[read(ROOT/f'Logs/SP2/Pulse{idx*4+j}.csv') for j in range(4)]
            if any(len(x)!=175 or abs(x.speed[0]-v)>.2 or x.t[-1]!=3.48 for x in af):
                raise ValueError('AF pulse mismatch')
            runs['AF']=af
        for sim,trials in runs.items():
            m=metrics(trials)
            result['response'].append(dict(speed=v,sim=sim,**m))
            lines.append(f'{v} {sim} '+' '.join('n/a' if x is None else f'{x:.2f}' for x in
                         [m[k] for k in ('pitch','roll','yaw','normal','reverse_s','pitch_half','roll_half')]))
        for j,angle in enumerate([-4,0,4,8,12,16,20,24,0]):
            block=sweep[(idx*9+j)*40:(idx*9+j+1)*40]
            if not (all(block.speed==v) and all(block.alpha==angle) and all(block.step==np.arange(1,41))):
                raise ValueError('Sweep shape mismatch')
            t=block[20:]
            result['sweep'].append(dict(speed=v,alpha=angle,normal=t.g.mean(),sd=t.g.std(),
                pitch_accel=t.pitchAccel.mean(),pitch_sd=t.pitchAccel.std(),ax=t.ax.mean(),
                noisy=bool(t.pitchAccel.std()>3 or t.g.std()>.05)))
    return result,lines


if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('folder',nargs='?',type=Path)
    p.add_argument('--passive',action='store_true')
    p.add_argument('--af',action='store_true')
    opt=p.parse_args()
    folder=opt.folder or latest('passive' if opt.passive else 'map')
    result,lines=aggregate(folder,opt.af)
    def clean(x):
        if isinstance(x,dict):return {k:clean(v) for k,v in x.items()}
        if isinstance(x,list):return [clean(v) for v in x]
        return round(float(x),4) if isinstance(x,(float,np.floating)) else x
    path=folder/('comparison.json' if opt.af else 'profile.json')
    path.write_text(json.dumps(clean(result),ensure_ascii=False,allow_nan=False,indent=2),encoding='utf8')
    print(*lines,path,sep='\n')
