using UnityEngine;
using AzureFront.Flight;
using AzureFront.Combat;
using AzureFront.Sensors;
using AzureFront.AI;

namespace AzureFront.Match
{
    internal sealed class FjordDuel
    {
        public readonly SkirmishRules rules;
        public int Count=>rules.Count;
        public int Side=>rules.Side;
        readonly FjordMap map;
        readonly int[] lastMain,lastSmall,flashUntil;
        public readonly Vector3[] spawn;
        public readonly float bearing;
        public readonly DetectionManager detection;
        public readonly WeaponControlSystem[] control;
        public readonly SpearPilot[] pilots;
        public readonly PilotCommand[] commands;
        public string Result { get; private set; }
        public bool commandMode, placing;
        public int selected=-1;
        public Vector3 pending;
        public int Team(int id) => id<Side?0:1;
        public Track Contact(int id) => detection.Contact(0,id);
        public float Height(Vector3 p) => map?Mathf.Max(0,map.Height(p)):0;

        public float RoutePeak(Vector3 a,Vector3 b) => map?map.RoutePeak(a,b):0;

        public FjordDuel(FjordMap map,SkirmishRules rules)
        {
            this.map=map;
            this.rules=rules;
            rules.Validate();
            lastMain=new int[Count];
            lastSmall=new int[Count];
            flashUntil=new int[Count];
            spawn=new Vector3[Count];
            control=new WeaponControlSystem[Count];
            pilots=new SpearPilot[Count];
            commands=new PilotCommand[Count];
            Ballistics.WarmUp();
            bearing=rules.heading==0?Random.Range(0f,360f):(rules.heading-1)*45;
            Quaternion facing=Quaternion.Euler(0,bearing,0);
            Vector3 min=Vector3.zero,max=Vector3.zero;
            for(int i=0;i<Count;i++)
            {
                spawn[i]=facing*rules.Offset(i);
                min=Vector3.Min(min,spawn[i]);
                max=Vector3.Max(max,spawn[i]);
            }
            Vector3 center=new(Random.Range(-36500-min.x,36500-max.x),0,
                Random.Range(-36500-min.z,36500-max.z));
            float peak=0, highestSpawn=0;
            for(int i=0;i<Count;i++)
            {
                spawn[i]+=center;
                highestSpawn=Mathf.Max(highestSpawn,Height(spawn[i]));
                if(!map) continue;
                Vector3 end=spawn[i]+facing*Vector3.forward*((Team(i)==0?1:-1)*rules.gap*1000);
                for(int j=0;j<=rules.gap*10;j++)
                    peak=Mathf.Max(peak,Height(Vector3.Lerp(spawn[i],end,j/(rules.gap*10f))));
            }
            float altitude=Mathf.Max(highestSpawn+100,Mathf.Min(3000,peak+rules.clearance));
            detection=new DetectionManager(map,Count,Count,split:Side,extra:Count*32) { CloseRange=rules.proximity*1000 };
            for(int i=0;i<Count;i++)
            {
                var fleet=rules.Fleet(i);
                spawn[i].y=altitude;
                control[i]=new WeaponControlSystem(Count);
                if(i!=0) pilots[i]=new SpearPilot(i,Team(i),fleet);
                detection.units[i]=DetectableComponent.Create(ContactType.Spear,Team(i));
                detection.units[i].baseline=fleet.signature*.01f;
                ref var sensor=ref detection.sensors[i];
                sensor=SensorComponent.Create(ContactType.Spear);
                sensor.radar=fleet.radar*1000;
                sensor.optics=fleet.optics*1000;
                sensor.clutter=rules.clutter*.01f;
            }
        }

        internal CombatOperations operations;
        internal int Committed(int id,int target)
        {
            int assigned=operations?.Assigned(target)??0;
            var track=detection.Contact(Team(id),target);
            for(int i=0;i<Count;i++)
            {
                if(i==id || Team(i)!=Team(id) || !detection.units[i].alive) continue;
                var main=control[i].Groups[0];
                if(main.Target==track && main.Authorized) assigned++;
            }
            return assigned;
        }
        public void BeforeStep(SpearFlight[] ships,FlightState[] view,int tick)
        {
            for(int i=0;i<Count;i++)
            {
                var state=view[i]=ships[i].Read();
                ref var u=ref detection.units[i];
                u.position=state.position;
                u.velocity=state.velocity;
                u.forward=state.rotation*Vector3.forward;
                u.alive=state.hullHp>0;
                u.emissions=tick<flashUntil[i]?.3f:0;
            }
            operations?.Observe(view,tick);
            detection.Step(tick);
            for(int i=1;i<Count;i++)
            {
                if(!detection.units[i].alive) continue;
                if((tick+i)%rules.Fleet(i).reaction==0)
                    pilots[i].Think(view[i],this,tick,ships[i].ClimbRate);
                pilots[i].Steer(view[i],ref commands[i]);
            }
        }

        // A designation alone is silent. Notify only after the battery really released a round.
        void Threat(int source,int group,int tick)
        {
            var target=control[source].Groups[group].Target;
            if(target==null) return;
            int team=Team(source);
            for(int i=1;i<Count;i++)
                if(team!=Team(i) && detection.Contact(team,i)==target)
                    pilots[i].UnderFire(source,tick,group==0?1500:250);
        }

        public void Resolve(FlightState[] view,CombatFrame frame,int tick)
        {
            int friends=0, enemies=0;
            for(int i=0;i<Count;i++)
            {
                var guns=frame.guns[i];
                if(guns.mainShots!=lastMain[i]) Threat(i,0,tick);
                if(guns.smallShots!=lastSmall[i]) Threat(i,1,tick);
                if(guns.mainShots!=lastMain[i] || guns.smallShots!=lastSmall[i]) flashUntil[i]=tick+21;
                lastMain[i]=guns.mainShots;
                lastSmall[i]=guns.smallShots;
                if(view[i].hullHp>0)
                {
                    if(Team(i)==0) friends++; else enemies++;
                    continue;
                }
                if(selected==i) { selected=-1; placing=false; }
                var track=detection.Contact(1-Team(i),i);
                track.IsAlive=track.IsDetected=false;
            }
            for(int i=0;i<Count;i++) control[i].Prune();
            if(friends>0 && enemies>0 && (rules.minutes==0 || tick+1<rules.minutes*3000)) return;
            Result=friends>enemies?"VICTORY":enemies>friends?"DEFEAT":"DRAW";
            for(int i=0;i<Count;i++)
                foreach(var group in control[i].Groups) group.IsFiringEnabled=false;
        }
    }
}
