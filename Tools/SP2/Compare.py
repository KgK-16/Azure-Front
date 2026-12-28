"""Generate the offline Seablade comparison from the two fixed-step logs."""
import csv
import json
import sys
from pathlib import Path
import numpy as np

root = Path(__file__).resolve().parents[2]
folder = root / 'Logs/SP2'
native = Path(sys.argv[1]) if len(sys.argv)>1 else folder
out = folder / 'SeabladeStudy'
out.mkdir(parents=True, exist_ok=True)
durations = [30,120,25,25,40,6,6,36,6,6,10,15,15,10,16,35,16,16,25,22,6,6,6,6,10,10,10,230,45,45,45,80]
labels = ['Acceleration','Level speed','Zero throttle','Climb','Glide','Full pull','Full roll','Banked turn','Roll reversal','Rudder','Release','Neutral','Fast neutral','Slow pull','Recovery','Takeoff','Flaps','Gear','Approach','Braking','Fast pull','Fast roll','Slow roll','Intermediate roll','Clean control','Gear control','Flap control','Extended speed','Glide A','Glide B','Glide C','Deceleration']
fields = 't h speed vy nose bank heading alpha slip p r y g dist power stick roll yaw gear flap brake fuel'.split()
traces = {}
summary = []
for prefix,source,step in [('SP2',native,.01),('AF',folder,.02)]:
    table = {}
    for i,duration in enumerate(durations,1):
        name = ('AF' if prefix=='AF' else '') + f'Seablade{i}.csv'
        path = source/name
        raw = np.loadtxt(path,skiprows=1,delimiter=',')
        assert path.open().readline().strip().split(',')==fields and raw.shape[1]==len(fields)
        assert np.isfinite(raw).all() and abs(raw[-1,0]-duration)<.04 and raw[0,0]==0, name
        assert np.max(abs(np.diff(raw[:,0])-step))<.0011, name
        a = np.rec.fromarrays(raw.T,names=fields)
        if i not in (16,19,20):
            assert abs(a.h[0]-3000)<.1 and abs(a.vy[0])<.1, name
        table[i]=a
        (out/name).write_bytes(path.read_bytes())
        # Keep the full signal in CSV. Thin the interactive preview only.
        indices=np.unique(np.linspace(0,len(a)-1,min(len(a),850)).astype(int))
        traces.setdefault(i,[]).append(raw[indices].round(3).tolist())
    def row(i,metric,v,unit,channel,limit=''):
        summary.append([prefix,i,labels[i-1],metric,round(float(v),3),unit,channel,limit])
    def at(a,t):
        return a[np.argmin(abs(a.t-t))]
    a=table[1]
    row(1,'Speed at 30 s',a.speed[-1]*3.6,'km/h','speed')
    for i in [2,28]:
        a=table[i]
        row(i,'Final speed',a.speed[-1]*3.6,'km/h','speed','Use 28 to check convergence')
        row(i,'Change over final 10 s',a.speed[-1]-at(a,a.t[-1]-10).speed,'m/s','speed')
        row(i,'Final height error',a.h[-1]-3000,'m','h')
    a=table[3]
    row(3,'Speed lost in 25 s',a.speed[0]-a.speed[-1],'m/s','speed','Zero command, no independent engine cutoff')
    row(3,'Height change',a.h[-1]-3000,'m','h')
    row(4,'Mean climb over 25 s',(table[4].h[-1]-3000)/25,'m/s','vy','Scripted target, not maximum')
    for i in [5,29,30,31]:
        a=table[i]
        b=at(a,a.t[-1]-10)
        row(i,'Final 10 s ground glide ratio',(a.dist[-1]-b.dist)/(b.h-a.h[-1]),'m/m','vy','Zero throttle, changing airspeed')
        row(i,'Final speed',a.speed[-1],'m/s','speed')
    for i in [6,21]:
        a=table[i]
        row(i,'Peak nose-up rate',max(a.p),'deg/s','p')
        row(i,'Peak normal acceleration',max(a.g[5:]),'g','g','Body normal from velocity differences')
    for i in [7,22,23,24]:
        a=table[i]
        row(i,'Peak roll rate',max(abs(a.r)),'deg/s','r')
        row(i,'Mean roll rate 1-3 s',a.r[(a.t>=1)&(a.t<3)].mean(),'deg/s','r')
    a=table[8]
    row(8,'Heading change 5-30 s',(at(a,30).heading-at(a,5).heading)%360,'deg','heading','45 degree target, accelerating')
    row(8,'Mean bank 5-30 s',a.bank[(a.t>=5)&(a.t<30)].mean(),'deg','bank')
    a=table[9]
    row(9,'Reversal to zero rate',a.t[(a.t>=2)&(a.r<=0)][0]-2,'s','r')
    row(10,'Peak yaw rate',max(abs(table[10].y)),'deg/s','y')
    row(11,'Pitch rate 2 s after release',at(table[11],3.3).p,'deg/s','p')
    for i in [12,13]:
        a=table[i]
        row(i,'Height change in 15 s',a.h[-1]-3000,'m','h','Zero stick, 60% power, AF guidance on')
        row(i,'Final nose angle',a.nose[-1],'deg','nose')
    row(14,'Peak body incidence',max(table[14].alpha),'deg','alpha','No common stall criterion')
    row(15,'Final vertical speed',table[15].vy[-1],'m/s','vy','Recovery command at 6 s, no verified stall')
    a=table[16]
    j=np.where(a.h>1)[0][0]
    row(16,'Distance to +1 m',a.dist[j],'m','h','Relative reference height, not wheel sensor')
    row(16,'Speed at +1 m',a.speed[j],'m/s','speed')
    row(17,'Nose angle change vs clean at 1 s',at(table[27],1).nose-at(table[25],1).nose,'deg','nose','Cards 27 and 25, initial speed 101 m/s')
    row(18,'Speed change vs clean at 10 s',table[26].speed[-1]-table[25].speed[-1],'m/s','speed','Cards 26 and 25, includes path differences')
    a=table[19]
    row(19,'Vertical speed below +0.2 m',a.vy[a.h<.2][0],'m/s','vy','First crossing only. SP2 crashed, AF bounced')
    a=table[20]
    row(20,'Distance to below 1 m/s',a.dist[a.speed<1][0],'m','dist','Separate 60 m/s ground start')
    row(32,'Minimum speed',min(table[32].speed),'m/s','speed','Not a measured stall speed')

with (out/'Results.csv').open('w',newline='') as file:
    writer=csv.writer(file)
    writer.writerow(['Sim','Card','Test','Metric','Value','Unit','Plot','Scope'])
    writer.writerows(summary)
left,right=np.split(np.array(summary,dtype=object),2)
assert (left[:,1:4]==right[:,1:4]).all()
pairs=sorted([[a[1],a[2],a[3],a[4],b[4],a[5],a[6],a[7]] for a,b in zip(left,right)],key=lambda x:x[0])
for i,name,metric,x,y,unit,_,note in pairs:
    print(i,metric,x,y,unit)
template=Path(__file__).with_name('Report.html').read_text(encoding='utf-8-sig')
(out/'Seablade.html').write_text(template.replace('/*DATA*/',json.dumps([labels,fields,traces,pairs],separators=(',',':'))),encoding='utf8')

