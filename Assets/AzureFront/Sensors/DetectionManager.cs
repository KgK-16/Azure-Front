using System;
using UnityEngine;
using AzureFront.Combat;

namespace AzureFront.Sensors
{
    // Stable slots for one encounter. Each observer contributes at most one team vote per target.
    public sealed class DetectionManager
    {
        public float CloseRange=5000;
        const int Side=16;
        const float CellSize=5000;
        readonly FjordMap map;
        readonly TerrainCollider terrain;
        readonly int[] head=new int[Side*Side], next;
        readonly Track[] tracks;
        readonly int[] search, follow, optical, revisit;
        readonly byte[] votes;
        readonly int[] active, activeCount, slot;
        readonly float[] height, interference;
        readonly int count, observers;
        readonly int[] jammers;
        public readonly DetectableComponent[] units;
        public readonly SensorComponent[] sensors;
        public struct Warning
        {
            public Vector3 bearing;
            public int tick, duration;
            public bool painted;
        }
        public readonly Warning[] warnings;
        public Track Contact(int team,int target) => tracks[team*count+target];

        public DetectionManager(FjordMap map,int count,int observers,int teams=2)
        {
            this.map=map;
            terrain=map?map.Ground:null;
            this.count=count;
            this.observers=observers;
            units=new DetectableComponent[count];
            sensors=new SensorComponent[observers];
            next=new int[count];
            jammers=new int[count];
            height=new float[count];
            interference=new float[count];
            tracks=new Track[count*teams];
            for(int i=0;i<tracks.Length;i++) tracks[i]=new Track();
            votes=new byte[observers*count];
            revisit=new int[votes.Length];
            active=new int[votes.Length];
            slot=new int[votes.Length];
            activeCount=new int[observers];
            warnings=new Warning[count];
            search=new int[observers];
            follow=new int[observers];
            optical=new int[observers];
            for(int i=0;i<observers;i++)
            {
                search[i]=i%50;
                follow[i]=int.MaxValue;
                optical[i]=(i+5)%13;
            }
        }

        static int Cell(float x) => Mathf.Clamp(Mathf.FloorToInt(x/CellSize)+Side/2,0,Side-1);
        static float Square(float x) => x*x;

        public void Step(int tick)
        {
            bool due=false,radarDue=false;
            for(int i=0;i<observers;i++)
            {
                if(!units[i].alive)
                {
                    while(activeCount[i]>0) Vote(i,active[i*count+activeCount[i]-1],0);
                    follow[i]=int.MaxValue;
                    continue;
                }
                due|=tick>=optical[i];
                radarDue|=tick>=search[i] || tick>=follow[i];
            }
            if(due || radarDue) UpdateScans(tick,radarDue);
            for(int i=0;i<tracks.Length;i++)
            {
                ref var u=ref units[i%count];
                var t=tracks[i];
                t.IsAlive=u.alive;
                t.IsDetected=u.alive && t.reports>0;
                if(t.IsDetected) { t.Position=u.position; t.Velocity=u.velocity; }
                else t.Position+=t.Velocity*FireRange.Dt;
            }
        }

        void UpdateScans(int tick,bool radarDue)
        {
            Array.Fill(head,-1);
            float maxRadar=0,maxVisual=0;
            int jammerCount=0;
            for(int i=0;i<count;i++)
            {
                ref var u=ref units[i];
                if(!u.alive) continue;
                int cell=Cell(u.position.z)*Side+Cell(u.position.x);
                next[i]=head[cell];
                head[cell]=i;
                maxVisual=Mathf.Max(maxVisual,u.Optical);
                if(!radarDue) continue;
                maxRadar=Mathf.Max(maxRadar,u.Signature);
                if(u.jammerRadius>0) jammers[jammerCount++]=i;
                height[i]=map?Mathf.Max(0,map.Height(u.position)):0;
            }
            for(int i=0;radarDue && i<count;i++)
            {
                ref var u=ref units[i];
                interference[i]=Mathf.Clamp01(u.ecm);
                for(int j=0;j<jammerCount;j++)
                {
                    ref var source=ref units[jammers[j]];
                    if(source.team==u.team && (source.position-u.position).sqrMagnitude<=Square(source.jammerRadius))
                        interference[i]=Mathf.Min(interference[i],Mathf.Clamp01(source.jammerFactor));
                }
            }
            for(int i=0;i<observers;i++)
            {
                bool scan=tick>=search[i], track=tick>=follow[i], visual=tick>=optical[i];
                if(!units[i].alive || (!scan && !track && !visual)) continue;
                ref var s=ref sensors[i];
                if(scan) search[i]=tick+Math.Max(1,s.searchTicks);
                if(visual) optical[i]=tick+Math.Max(1,s.visualTicks);
                Scan(i,tick,scan,track,visual,maxRadar,maxVisual);
                if(!scan && !track) continue;
                // Search can acquire new contacts between two visits to an existing track.
                int earliest=int.MaxValue;
                for(int k=0;k<activeCount[i];k++)
                {
                    int pair=i*count+active[i*count+k];
                    if((votes[pair]&Radar)!=0) earliest=Math.Min(earliest,revisit[pair]);
                }
                follow[i]=earliest;
            }
        }

        const byte Radar=1, Visual=2, Nearby=4;
        void Vote(int i,int j,byte value)
        {
            ref byte old=ref votes[i*count+j];
            int offset=i*count;
            if(old==0 && value!=0)
            {
                Contact(units[i].team,j).reports++;
                int index=offset+activeCount[i]++;
                active[index]=j;
                slot[offset+j]=index;
            }
            else if(old!=0 && value==0)
            {
                Contact(units[i].team,j).reports--;
                activeCount[i]--;
                int index=slot[offset+j], last=active[offset+activeCount[i]];
                active[index]=last;
                slot[offset+last]=index;
            }
            old=value;
        }

        void Scan(int i,int tick,bool scan,bool track,bool visual,float maxRadar,float maxVisual)
        {
            ref var own=ref units[i];
            ref var s=ref sensors[i];
            Vector3 p=own.position;
            float radius=CloseRange;
            if(scan || track) radius=Mathf.Max(radius,s.radar*Mathf.Max(1,maxRadar));
            if(visual) radius=Mathf.Max(radius,s.optics*maxVisual*s.weather);
            int x0=Cell(p.x-radius),x1=Cell(p.x+radius),z0=Cell(p.z-radius),z1=Cell(p.z+radius);
            // Expire old reports even when their target has left the queried cells.
            for(int k=activeCount[i]-1;k>=0;k--)
            {
                int j=active[i*count+k];
                byte old=votes[i*count+j];
                if(!units[j].alive) Vote(i,j,0);
                else if((units[j].position-p).sqrMagnitude>radius*radius)
                    Vote(i,j,(byte)(old & ~((tick>=revisit[i*count+j]?Radar:0)|(visual?Visual|Nearby:0))));
            }
            float cone=Square(Mathf.Sin(s.maxElevation*Mathf.Deg2Rad));
            float arc=Mathf.Cos(s.halfArc*Mathf.Deg2Rad);
            for(int z=z0;z<=z1;z++)
            for(int x=x0;x<=x1;x++)
            for(int j=head[z*Side+x];j>=0;j=next[j])
            {
                ref var target=ref units[j];
                if(target.team==own.team) continue;
                Vector3 d=target.position-p;
                float sq=d.sqrMagnitude;
                if(sq>radius*radius) continue;
                byte bits=votes[i*count+j];
                bool radar=(bits&Radar)!=0 ? tick>=revisit[i*count+j] : scan;
                if(!radar && !visual) continue;
                if(visual) bits=(byte)((bits&~(Visual|Nearby))|(sq<=Square(CloseRange)?Nearby:0));
                if(radar) bits=(byte)(bits&~Radar);
                float dot=Vector3.Dot(own.forward,d);
                bool sector=dot>=0 ? arc<=0 || dot*dot>=arc*arc*sq : arc<0 && dot*dot<=arc*arc*sq;
                float range=0;
                bool beam=radar && sector && s.radar>0 && d.y*d.y<=sq*cone;
                if(beam)
                {
                    float env=interference[j]*(target.position.y-height[j]<s.clutterHeight?s.clutter:1);
                    range=s.radar*target.Signature*env;
                    beam=sq<=Square(Mathf.Max(range,s.radar));
                }
                bool eye=visual && (bits&Nearby)==0 && sector && sq<=Square(s.optics*target.Optical*s.weather) &&
                    Horizon(p,target.position);
                if((beam || eye) && Clear(p,d,sq,radius))
                {
                    if(eye) bits|=Visual;
                    if(beam)
                    {
                        bool hit=sq<=range*range;
                        if(hit)
                        {
                            bits|=Radar;
                            revisit[i*count+j]=tick+Math.Max(1,s.trackTicks);
                        }
                        warnings[j]=new Warning { bearing=-d, tick=tick, painted=hit,
                            duration=hit?s.trackTicks:s.searchTicks };
                    }
                }
                Vote(i,j,bits);
            }
        }

        // Squared form of the sum of two horizon distances above sea level.
        static bool Horizon(Vector3 a,Vector3 b)
        {
            float x=12742000*Mathf.Max(0,a.y), y=12742000*Mathf.Max(0,b.y);
            float gap=Square(a.x-b.x)+Square(a.z-b.z)-x-y;
            return gap<=0 || gap*gap<=4*x*y;
        }

        bool Clear(Vector3 origin,Vector3 delta,float sq,float limit)
        {
            if(!terrain || sq<.01f) return true;
            limit=Mathf.Min(limit,Mathf.Abs(delta.x)+Mathf.Abs(delta.y)+Mathf.Abs(delta.z));
            return !terrain.Raycast(new Ray(origin,delta),out var hit,limit) || hit.distance*hit.distance>=sq;
        }
    }
}
