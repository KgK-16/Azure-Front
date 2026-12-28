using UnityEngine;
using AzureFront.Flight;
using AzureFront.Match;

namespace AzureFront.AI
{
    internal sealed class SpearPilot
    {
        readonly int id, team;
        int attacker=-1, evadeUntil, forced=-1;
        public int Target { get; private set; }=-1;
        bool holding;
        public bool Moving { get; private set; }
        public Vector3 Destination { get; private set; }
        public Vector3 Steering { get; private set; }
        public Vector3 Goal { get; private set; }
        public bool HasRoute { get; private set; }

        readonly FleetRules fleet;
        public SpearPilot(int id,int team,FleetRules fleet) { this.id=id; this.team=team; this.fleet=fleet; }
        public void Move(Vector3 point) { Destination=point; Moving=true; holding=false; }
        public void Attack(int enemy) => forced=enemy;
        internal bool Evading(int tick) => tick<evadeUntil;
        public void UnderFire(int source,int tick,int duration)
        {
            attacker=source;
            evadeUntil=Mathf.Max(evadeUntil,tick+duration);
        }

        int Choose(Vector3 origin,FjordDuel battle,int tick)
        {
            var sensors=battle.detection;
            if(forced>=0 && !sensors.Contact(team,forced).IsAlive) forced=-1;
            if(forced>=0) return forced;
            if(fleet.priority==0 && tick<evadeUntil && attacker>=0 && sensors.Contact(team,attacker).IsDetected) return attacker;
            int nearest=-1;
            float best=float.NegativeInfinity;
            for(int i=team==0?battle.Side:0;i<(team==0?battle.Count:battle.Side);i++)
            {
                var track=sensors.Contact(team,i);
                if(!track.IsDetected) continue;
                float sq=(track.Position-origin).sqrMagnitude;
                float danger=FireAssessment.Threat(track,origin,attacker==i && tick<evadeUntil);
                float score=FireAssessment.Priority(sq,danger,battle.Committed(id,i));
                if(score>best) { best=score; nearest=i; }
            }
            return nearest;
        }

        float desiredHeading,desiredAltitude,desiredPower;
        bool ready;

        public void Steer(in FlightState ship,ref PilotCommand command)
        {
            command.ReleaseAxes();
            command.freeLook=true;
            if(!ready) return;
            float turn=Mathf.DeltaAngle(ship.heading,desiredHeading);
            command.yaw=turn>1?1:turn< -1?-1:0;
            command.throttle=ship.throttle<desiredPower-.02f?1:ship.throttle>desiredPower+.02f?-1:0;
            command.climb=ship.altitude<desiredAltitude-1?1:ship.altitude>desiredAltitude+1?-1:0;
        }

        public void Think(in FlightState ship,FjordDuel battle,int tick,float climbRate)
        {
            var weapons=battle.control[id];
            Target=Choose(ship.position,battle,tick);
            var track=Target>=0?battle.detection.Contact(team,Target):null;
            bool live=track!=null && track.IsDetected;
            for(int g=0;g<2;g++)
            {
                if(live && weapons.Groups[g].Target!=track)
                {
                    weapons.Select(g);
                    weapons.Lock(track);
                }
                weapons.Groups[g].IsFiringEnabled=live;
            }

            Vector3 position=ship.position;
            bool dodge=fleet.evasion>0 && Evading(tick);
            Vector3 goal=Moving?Destination:live?track.Position:battle.spawn[team==0?battle.Side:0];
            Vector3 delta=goal-position;
            delta.y=0;
            float sq=delta.sqrMagnitude;
            float distance=Mathf.Sqrt(sq);
            Vector3 axis=distance>1?delta/distance:ship.rotation*Vector3.forward;
            float speed=new Vector2(ship.velocity.x,ship.velocity.z).magnitude;
            float remaining=Moving?distance:Mathf.Max(0,distance-(live?fleet.standoff:0));
            // Start braking before arrival. The S-70 coasts for a long time at idle.
            float throttle=Mathf.Clamp01((remaining-10*speed)/1800);
            if(Moving && distance<120) holding=true;
            if(distance>260) holding=false;
            if(holding) throttle=0;
            float altitude=Moving?goal.y:live?ship.altitude:ship.altitude+60;
            float heading=Mathf.Atan2(axis.x,axis.z)*Mathf.Rad2Deg;
            if(dodge && (!Moving || remaining>400))
            {
                float phase=tick*(.0038f+.0002f*id)+id*2.39f;
                float wave=Mathf.Sin(phase);
                float blend=Mathf.Clamp01(remaining/1600);
                if(!Moving) blend=1;
                blend*=fleet.evasion*.01f;
                heading+=blend*(wave*36+Mathf.Clamp(wave*4,-1,1)*18);
                throttle=Mathf.Max(throttle,.82f*blend);
                if(!Moving) altitude=battle.spawn[id].y+95*blend*Mathf.Sin(phase*.72f);
            }
            // Turn broadside to use lateral resistance on final approach.
            if(Moving && speed>9 && distance<speed*10)
            {
                heading=Mathf.Atan2(ship.velocity.x,ship.velocity.z)*Mathf.Rad2Deg+80;
                throttle=0;
            }
            else if(holding) heading=ship.heading;
            if(Mathf.Abs(Mathf.DeltaAngle(ship.heading,heading))>65) throttle=0;
            Vector3 course=Quaternion.Euler(0,heading,0)*Vector3.forward;
            float safe=100+Mathf.Max(battle.RoutePeak(position,position+ship.velocity*12),
                battle.RoutePeak(position,position+course*Mathf.Min(distance,1100)));
            // Reserve the first 12 s for response lag. Start climbing before a distant ridge
            // enters the braking window, without forcing a climb to every distant summit.
            if(speed>1)
            {
                for(int seconds=12;seconds<60;seconds+=12)
                {
                    var from=position+ship.velocity*seconds;
                    var to=from+ship.velocity*12;
                    float required=100+battle.RoutePeak(from,to)-climbRate*(seconds-12);
                    altitude=Mathf.Max(altitude,required);
                }
            }
            if(ship.position.y<safe-1) throttle=0;
            desiredAltitude=altitude=Mathf.Max(altitude,safe);
            desiredHeading=heading;
            desiredPower=throttle;
            ready=true;
            HasRoute=Moving || (live && (remaining>100 || dodge));
            Goal=Moving?Destination:position+axis*remaining;
            if(!Moving) Goal= new Vector3(Goal.x,altitude,Goal.z);
            if(!Moving && dodge && remaining<500) Goal=position+course*1250;
            Steering=position+course*Mathf.Min(1800,(Goal-position).magnitude*.5f);
        }
    }
}
