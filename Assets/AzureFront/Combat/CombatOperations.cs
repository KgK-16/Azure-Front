using System;
using AzureFront.Flight;
using AzureFront.Sensors;
using UnityEngine;

namespace AzureFront.Combat
{
    // One world, one set of sensor identities. No projectile slots for gun rounds.
    internal sealed class CombatOperations
    {
        internal readonly DetectionManager radar;
        readonly FireRange world;
        readonly int carriers,first;
        readonly float[] ranges;
        readonly PowerBus[] buses;
        readonly Hardpoint[][] racks;
        readonly FlightSystems plane;
        readonly Flare[] flares;
        readonly int[] charges, cooldown, runs;
        readonly OrdnanceFlight[] active;
        readonly Func<int,Collider> volume;
        readonly Action<int,Vector3,bool> showFlare;
        internal readonly Vitality trainer=new(), airframe=new();
        internal Vector3 beacon,planeCenter;
        internal int selected;
        internal int LastThreat=-1;
        internal bool CanService;
        internal string notice="";
        int until;
        readonly int[] sequence;
        bool launch,flare,incoming,salvo;
        internal PowerBus Power(int id)=>buses[id];

        // EW equipment can supply passive attenuation and an allied coverage volume.
        internal void SetCountermeasures(int id,float signatureFactor,float radius,float coverageFactor)
        {
            ref var u=ref radar.units[id];
            u.ecm=Mathf.Clamp01(signatureFactor);
            u.jammerRadius=Mathf.Max(0,radius);
            u.jammerFactor=Mathf.Clamp01(coverageFactor);
        }
        internal bool Sandbox=>first==2 && carriers==1;
        internal bool Training=>trainer.hp>0;
        internal Hardpoint Station=>racks[0][selected];
        internal int Stock(Round type)=>world.Stock(0)[type];

        public CombatOperations(FireRange world,DetectionManager radar,int carriers,
            Func<int,Collider> volume,Action<int,Vector3,bool> showFlare,FlightSystems plane=null)
        {
            this.world=world; this.radar=radar; this.volume=volume; this.showFlare=showFlare;
            this.carriers=carriers; this.plane=plane;
            first=carriers==1?2:carriers;
            active=new OrdnanceFlight[radar.units.Length-first];
            buses=new PowerBus[first]; ranges=new float[first];
            sequence=new int[first]; charges=new int[first]; cooldown=new int[first]; runs=new int[first];
            racks=new Hardpoint[first][];
            flares=new Flare[first*8];
            for(int i=0;i<flares.Length;i++) flares[i]=new Flare();
            for(int i=0;i<first;i++)
            {
                buses[i]=new PowerBus();
                ranges[i]=radar.sensors[i].radar;
                charges[i]=16;
                if(i==0 && plane!=null) racks[i]=plane.racks;
                else
                {
                    racks[i]=new Hardpoint[16];
                    for(int j=0;j<16;j++)
                        racks[i][j]=new Hardpoint(new Vector3((j%4-1.5f)*2,6.6f,-14-3*(j/4)),
                            MountType.Silo,(Round)((int)Round.Heat+j%5),Round.Heat,Round.Active,
                            Round.SemiActive,Round.Emitter,Round.Camera);
                }
            }
            airframe.hp=500; airframe.owner=0; trainer.owner=1;
        }

        public void Reset()
        {
            foreach(var f in active) if(f!=null) { world.Cancel(f); f.shape.gameObject.SetActive(false); }
            Array.Clear(active,0,active.Length);
            for(int i=0;i<flares.Length;i++) { flares[i].heat=0; showFlare(i,default,false); }
            for(int i=0;i<first;i++) { buses[i]=new PowerBus(); cooldown[i]=0; charges[i]=16; }
            if(plane==null) foreach(var h in racks[0]) h.Service(h.Load);
            trainer.hp=0; airframe.hp=500; selected=0;
            for(int j=first;j<radar.units.Length;j++) radar.units[j].alive=false;
            launch=flare=incoming=CanService=false;
            LastThreat=-1; until=0;
        }

        void Report(string message) { notice=message; until=world.StepIndex+125; }
        public void SelectNext()=>selected=(selected+1)%racks[0].Length;
        public void ToggleRadar()=>buses[0].requested=!buses[0].requested;
        public void Request(bool fire,bool decoy,bool test,bool all)
        { salvo|=fire && all; launch|=fire; flare|=decoy; incoming|=test && Sandbox; }

        public void Service(bool change)
        {
            if(!CanService) { Report("LAND AT SERVICE AREA"); return; }
            var h=Station;
            if(change)
            {
                Round next=h.Load;
                do next=next==Round.Bomb?Round.Heat:(Round)((int)next+1); while(!h.Allows(next));
                h.Service(next);
            }
            if(plane!=null) plane.Restock();
            else foreach(var cell in racks[0]) cell.Service(cell.Load);
            charges[0]=16;
            world.Stock(0).Fill();
            Report("REARMED");
        }

        // Called before the existing staggered scans. Preserve the fleet's configured ranges.
        internal void Observe(FlightState[] states,int tick)
        {
            if(Sandbox && runs[0]!=states[0].run) { runs[0]=states[0].run; Reset(); }
            for(int i=0;i<first;i++)
            {
                ref var u=ref radar.units[i];
                if(Sandbox && i==1)
                {
                    u.position=beacon; u.alive=Training; u.forward=Vector3.back;
                    u.velocity=Vector3.zero;
                }
                else
                {
                    var s=states[i];
                    u.position=s.position; u.velocity=s.velocity; u.forward=s.rotation*Vector3.forward;
                    u.alive=s.hullHp>0;
                }
                if(cooldown[i]>0) cooldown[i]--;
                var bus=buses[i];
                bus.Tick(u.alive && ranges[i]>0);
                u.radiating=bus.Radar;
                radar.sensors[i].radar=bus.Radar?ranges[i]:0;
                u.heat=i>=carriers ? 1 : plane!=null ? (plane.off ? .25f : plane.burner ? 1.6f : 1)
                    : .8f+states[i].throttle*.4f;
                u.stores=0;
                float change=0;
                foreach(var h in racks[i])
                {
                    h.Tick();
                    u.stores+=h.Signature;
                    if(h.mount==MountType.Silo) change+=h.Mass-85;
                }
                if(plane==null && i<carriers) world.CellLoad(i,change);
            }
            for(int j=0;j<active.Length;j++)
            {
                var f=active[j];
                if(f==null) continue;
                if(f.guide.Decoyed && f.owner!=0 && f.guide.Target==0 && !f.reported)
                {
                    Report("IR DIVERTED");
                    f.reported=true;
                }
                if(!f.Active)
                {
                    f.shape.gameObject.SetActive(false);
                    active[j]=null;
                    radar.units[first+j].alive=false;
                }
                else radar.units[first+j]=f.target.signature;
            }
            for(int i=0;i<flares.Length;i++)
            {
                var decoy=flares[i];
                if(decoy.heat<=0) continue;
                decoy.Step();
                showFlare(i,decoy.point.position,decoy.heat>0);
            }
        }

        internal int Assigned(int slot)
        {
            int n=0;
            foreach(var f in active)
                if(f!=null && f.Active && !f.guide.Lost && !f.guide.Decoyed && f.guide.Target==slot) n++;
            return n;
        }

        bool Eligible(int id,StoreSpec spec,Track target)
        {
            if(spec.seeker==Seeker.None) return true;
            if(target==null || !target.IsAlive || !target.IsDetected || target.Slot==id) return false;
            ref var u=ref radar.units[target.Slot];
            if(u.team==radar.units[id].team || !u.alive) return false;
            float sq=(target.Position-radar.units[id].position).sqrMagnitude;
            if(sq>spec.range*spec.range || sq<80*80) return false;
            return spec.seeker switch {
                Seeker.SAR=>radar.Paints(id,target.Slot),
                Seeker.AAR=>u.radiating,
                Seeker.IR=>u.heat>0,
                Seeker.Optical=>u.Optical>0,
                _=>true};
        }

        bool Release(int id,Hardpoint h,FlightState state,Track t,int tick,bool test=false)
        {
            if(!test && (!h.Loaded || cooldown[id]>0 || !Eligible(id,h.Spec,t))) return false;
            int slot=Array.IndexOf(active,null);
            if(slot<0) return false;
            var spec=h.Spec;
            var shape=volume(slot);
            Vector3 axis=state.rotation*Vector3.forward;
            Vector3 origin=state.position+state.rotation*(h.position-(id==0?planeCenter:Vector3.zero));
            if(h.mount==MountType.Silo)
            {
                axis=Vector3.up;
                if(test) { origin=state.position; axis=(t.Position-origin).normalized; }
            }
            shape.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(axis,
                Mathf.Abs(axis.y)>.99f?Vector3.forward:Vector3.up));
            shape.gameObject.SetActive(true);
            if(spec.seeker==Seeker.None) t=null;
            var shot=world.LaunchOrdnance(id,state,shape,spec.flight,Armament.Get(h.Load).Payload,spec.hp);
            shot.guide=new Guidance(spec,id,t,radar,flares,world.Terrain);
            shot.target.signature.team=radar.units[id].team;
            shot.target.signature.radiating=spec.seeker==Seeker.AR;
            shot.target.signature.baseline=spec.signature;
            shot.target.signature.heat=spec.flight.motorTicks>0?1:.12f;
            active[slot]=shot;
            radar.BeginFlight(first+slot,tick+1);
            if(!test)
            {
                if(plane!=null && id==0) plane.Drop(Array.IndexOf(racks[0],h));
                else h.Release();
                cooldown[id]=id==0?12:350;
            }
            return true;
        }

        void Decoy(int id)
        {
            if(charges[id]<=0) return;
            int n=8*id+sequence[id]++%8;
            var f=flares[n];
            ref var u=ref radar.units[id];
            charges[id]--;
            f.serial++; f.owner=id; f.heat=3;
            f.point.position=u.position-u.forward*7;
            var lateral=Vector3.Cross(Vector3.up,u.forward).normalized;
            f.point.velocity=u.velocity-u.forward*25+Vector3.down*18+lateral*(n%2==0?55:-55);
            showFlare(n,f.point.position,true);
        }

        internal Track Threat(int id)
        {
            Track best=null;
            float nearest=3000*3000;
            for(int i=0;i<active.Length;i++)
            {
                var f=active[i];
                if(f==null || !f.Active || f.target.signature.team==radar.units[id].team) continue;
                var track=radar.Contact(radar.units[id].team,first+i);
                if(!track.IsDetected || !track.IsAlive) continue;
                float sq=(track.Position-radar.units[id].position).sqrMagnitude;
                if(sq<nearest) { nearest=sq; best=track; }
            }
            return best;
        }

        public void Act(FlightState[] states,WeaponControlSystem[] control,int tick)
        {
            var threat=Threat(0);
            LastThreat=threat?.Slot??-1;
            if(states[0].hullHp>0)
            {
                if(flare) Decoy(0);
                if(incoming && Training)
                {
                    var t=radar.Contact(1,0);
                    if(!t.IsDetected || !Release(1,racks[1][0],new FlightState {position=beacon,rotation=Quaternion.identity},t,tick,true))
                        Report("WAIT FOR TRAINER PING");
                    else Report("INBOUND IR");
                }
                if(launch)
                {
                    var t=Sandbox?radar.Contact(0,1):control[0].Top as Track;
                    if(salvo && control!=null)
                    {
                        int fired=0;
                        if(cooldown[0]==0)
                            for(int j=0;j<control[0].Count;j++)
                            {
                                if(control[0].Recent(j) is not Track designated) continue;
                                for(int n=0;n<racks[0].Length;n++)
                                {
                                    var cell=racks[0][(selected+n)%racks[0].Length];
                                    if(!cell.Loaded || !Eligible(0,cell.Spec,designated)) continue;
                                    cooldown[0]=0;
                                    if(Release(0,cell,states[0],designated,tick)) fired++;
                                    break;
                                }
                            }
                        Report($"SALVO {fired}");
                    }
                    else if(!Station.Loaded) Report(Station.ReloadTicks>0?"RELOADING":"EMPTY");
                    else if(Release(0,Station,states[0],t,tick))
                    {
                        Report("RELEASED");
                        for(int j=0;j<racks[0].Length;j++) { SelectNext(); if(Station.Loaded) break; }
                    }
                    else Report("CHECK TRACK / RANGE / SENSOR");
                }
            }
            flare=launch=incoming=salvo=false;
            if(Sandbox) return;
            for(int id=1;id<carriers;id++)
            {
                if(!radar.units[id].alive) continue;
                var intercept=Threat(id);
                if(intercept!=null)
                {
                    var group=control[id].Groups[1];
                    if(group.Target!=intercept) group.Assign(intercept);
                    group.IsFiringEnabled=true;
                    if(active[intercept.Slot-first].guide.spec.seeker==Seeker.IR && tick%75==0) Decoy(id);
                }
                if(cooldown[id]>0 || tick%25!=id%25) continue;
                var main=control[id].Groups[0];
                if(!main.Authorized || main.Target is not Track t || Assigned(t.Slot)>=2) continue;
                foreach(var cell in racks[id])
                    if(Release(id,cell,states[id],t,tick)) break;
            }
        }

        public string Status()
        {
            var h=Station;
            string state=h.Loaded?"RDY":h.ReloadTicks>0?$"{h.ReloadTicks/50f:F1}s":"EMPTY";
            var b=buses[0];
            string name=h.Spec.seeker==Seeker.None?"BOMB":h.Spec.path==PathMode.Glide?"GLIDE":h.Spec.seeker.ToString();
            string text=$"{selected+1:00}  {name}  {state}   FLR {charges[0]}   RDR {(b.Radar?"ON":"OFF")}  {b.Charge:F0}%";
            if(LastThreat>=0) text+="   INBOUND";
            if(h.Reserve>0) text+="   +1";
            if(plane!=null) text+=$"   HP {airframe.hp}";
            if(CanService) text+="   BASE";
            if(world.StepIndex<until) text+="   "+notice;
            else if(Sandbox && Training) text+=$"   {(radar.Contact(0,1).IsDetected?"LOCK":"SCAN")} {trainer.hp}";

            return text;
        }
    }
}
