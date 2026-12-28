using System;
using System.Collections.Generic;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Combat
{
    public enum ContactSearch { Grid, Direct, Nearby, Hybrid }
    public enum OrdnanceKind { Missile, Bomb }

    // Both externally moved volumes and simulated ordnance use this damage handle.
    public sealed class OrdnanceTarget
    {
        public readonly OrdnanceKind kind;
        public Sensors.DetectableComponent signature;
        public int Hp { get; internal set; }
        internal OrdnanceTarget(OrdnanceKind kind,int hp) { this.kind=kind; Hp=hp;
            signature=Sensors.DetectableComponent.Create(kind==OrdnanceKind.Missile?
                Sensors.ContactType.Missile:Sensors.ContactType.Bomb,-1); }
    }

    [Serializable]
    public struct Trace
    {
        public const int Ricochet=7;
        public Vector3 a,b;
        public int kind; // 0 AP, 1 HE, 2 CIWS, 3 flash, 4 impact, 5 water, 6 blast
        public float size;
    }

    [Serializable]
    public sealed class CombatFrame
    {
        public GunStatus[] guns = new GunStatus[2];
        public int[] hp = new int[6];
        public List<Trace> traces = new(1024);
    }

    public static class Plates
    {
        public const int MaxHp=1000;
        public static readonly Vector3 Size=new(58,84,2);
        public static Quaternion Rotation(int id) => Quaternion.Euler(0,-94+id*10,0);
        public static Vector3 Position(int id) => Rotation(id)*Vector3.forward*400+Vector3.up*65;
    }

    public sealed class Vitality
    {
        public int owner=-1;
        public int hp;
        public Action<int,Vector3> damaged;
    }

    public sealed partial class FireRange
    {
        struct Shell
        {
            public PhysicsPoint point;
            public Vector3 p { get=>point.position; set=>point.position=value; }
            public Vector3 v { get=>point.velocity; set=>point.velocity=value; }
            public ushort ticks;
            public byte owner;
            public Round type;
        }

        readonly struct Part
        {
            public readonly int ship, engine, armour;
            public readonly OrdnanceTarget ordnance;
            public readonly Vitality actor;
            public Part(int ship,int engine,int armour,OrdnanceTarget ordnance=null,Vitality actor=null)
            { this.ship=ship; this.engine=engine; this.armour=armour; this.ordnance=ordnance; this.actor=actor; }
        }

        public readonly CombatFrame frame = new();
        readonly BallisticProjectileManager projectiles=new();
        List<Shell> shells => projectiles.shells;
        public int ActiveShellCount => shells.Count;
        readonly List<Trace> bursts = new(256);
        readonly Dictionary<Collider,Part> parts = new();
        readonly Battery[] weapons;
        readonly float[] nearest;
        readonly int[] shield;
        readonly int[] runs;
        readonly int[] repair = new int[6];
        RaycastHit[] hits = new RaycastHit[24];
        readonly float cellSize;
        TargetGrid grid;
        readonly ContactGrid contacts;
        internal int SphereTests => contacts.SphereTests;
        internal int SurfaceTests => contacts.SurfaceTests;
        readonly Collider[] nearby=new Collider[1];
        public ContactSearch Search { get; set; }=ContactSearch.Hybrid;
        public TerrainCollider Terrain { get; set; }
        public Func<Vector3,Vector3,bool> NearGround { get; set; }
        internal int CastsThisStep { get; private set; }
        internal float GridOccupancy => grid?.OccupiedFraction()??0;
        internal static int ShellBytes => System.Runtime.InteropServices.Marshal.SizeOf<Shell>();
        readonly SpearFlight[] ships;
        readonly PhysicsScene scene;
        readonly Transform[,] engines;
        readonly Vector2[,] engineAngles;
        internal bool RecordTraces=true;
        readonly SpearSetup setup;
        public const float Dt=0.02f;
        public const int TracerTicks=80;
        public int StepIndex { get; private set; }
        internal Action<int,Round,Vector3,Vector3> Launched;
        internal Action<int> Ended;

        public FireRange(PhysicsScene scene,SpearFlight[] ships,SpearSetup setup,float cellSize=64f)
        {
            int count=Math.Max(2,ships?.Length??0);
            weapons=new Battery[count];
            nearest=new float[count]; shield=new int[count];
            runs=new int[count];
            engines=new Transform[count,4];
            engineAngles=new Vector2[count,4];
            if(count!=frame.guns.Length) frame.guns=new GunStatus[count];
            for(int i=0;i<count;i++) weapons[i]=new Battery();
            this.cellSize=cellSize;
            contacts=new ContactGrid(cellSize);
            this.scene=scene; this.ships=ships; this.setup=setup;
            for(int i=0;i<6;i++) frame.hp[i]=Plates.MaxHp;
        }

        void Register(Collider shape,Part part,Transform body=null)
        {
            parts.Add(shape,part);
            contacts.Add(body?body:shape.transform,shape);
        }

        public void BindPlate(int id, Collider shape) => Register(shape,new Part(-1,-1,id));

        public OrdnanceTarget BindOrdnance(Collider shape,OrdnanceKind kind,int hp,int armour=0)
        {
            if(hp<=0) throw new ArgumentOutOfRangeException(nameof(hp));
            var target=new OrdnanceTarget(kind,hp);
            target.signature.position=shape.bounds.center;
            Register(shape,new Part(-1,-1,armour,target));
            return target;
        }

        public void UnbindOrdnance(Collider shape)
        {
            if(parts.TryGetValue(shape,out var part) && part.ordnance!=null)
            {
                part.ordnance.signature.alive=false;
                for(int i=flights.Count-1;i>=0;i--)
                    if(flights[i].shape==shape)
                    {
                        flights[i].Active=false;
                        flights.RemoveAt(i);
                        break;
                    }
                RemoveVolume(shape);
            }
        }

        void RemoveVolume(Collider shape)
        {
            contacts.Remove(shape.transform,shape);
            parts.Remove(shape);
        }

        internal void CellLoad(int owner,float change)=>ships?[owner]?.CellLoad(change);
        internal Magazine Stock(int id)=>weapons[id].magazine;
        internal void BindActor(Collider shape,Vitality actor,int armor=0)=>
            Register(shape,new Part(-1,-1,armor,actor:actor));
        internal void Cancel(OrdnanceFlight f)
        {
            if(f.Active) UnbindOrdnance(f.shape);
        }
        bool Inactive(Part p) => p.actor!=null ? p.actor.hp<=0 : p.ordnance!=null ? p.ordnance.Hp<=0 : p.ship<0 && frame.hp[p.armour]==0;

        internal Match.SkirmishRules Rules;
        public void BindShip(int id, Transform root)
        {
            var fleet=Rules?.Fleet(id);
            if(fleet!=null) weapons[id].reloadTicks=Battery.Reload*fleet.reload/100;
            Register(root.GetComponent<BoxCollider>(),new Part(id,-1,fleet?.armor??4));
            for(int i=0;i<4;i++)
            {
                var obj=new GameObject("Engine hitbox "+(i+1));
                obj.transform.SetParent(root,false);
                obj.transform.localPosition=setup.Mount(i);
                engines[id,i]=obj.transform;
                engineAngles[id,i]=Vector2.positiveInfinity;
                var box=obj.AddComponent<BoxCollider>();
                box.isTrigger=true;
                box.size=Turbine.Size;
                box.center=Turbine.Center;
                Register(box,new Part(id,i,1),root);
            }
        }

        static Vector3 LaunchVelocity(FlightState carrier,Vector3 arm,Vector3 forward,float speed) =>
            PhysicsPoint.Flow(carrier.velocity,carrier.angularVelocity,arm)+forward*speed;

        public void Fire(int id,PilotCommand command,FlightState ship)
        {
            for(int i=0;i<4;i++)
            {
                if(!engines[id,i]) continue;
                var angles=new Vector2(ship.tilt[i],ship.swivel[i]);
                if(engineAngles[id,i].Equals(angles)) continue;
                engineAngles[id,i]=angles;
                engines[id,i].localRotation=Turbine.Rotation(angles.x,angles.y);
            }
            if(runs[id]!=ship.run)
            {
                runs[id]=ship.run;
                weapons[id].Reset(command.trigger);
                for(int i=shells.Count-1;i>=0;i--)
                    if(shells[i].owner==id) RemoveShell(i);
                return;
            }
            int barrel=weapons[id].Step(command,ship.hullHp>0,out Round round);
            Launch(id,ship,barrel,round);
        }

        internal void Launch(int id,FlightState ship,int barrel,Round round)
        {
            if(barrel<0) return;
            var mount=barrel==2?GunMount.Defence:GunMount.Main;
            Vector2 angles=barrel==2?ship.defenceGun:ship.mainGun;
            Vector3 arm=ship.rotation*mount.Muzzle(angles,barrel);
            Vector3 forward=ship.rotation*GunMount.Direction(angles);
            Vector3 muzzle=ship.position+arm;
            var ammo=Ammunition.For(round);
            Vector3 velocity=LaunchVelocity(ship,arm,forward,ammo.speed);
            shells.Add(new Shell {owner=(byte)id,type=round,p=muzzle,v=velocity});
            Launched?.Invoke(StepIndex*weapons.Length+id,round,muzzle,velocity);
            bursts.Add(new Trace {a=muzzle,b=forward,kind=3,size=barrel==2?0.36f:1});
        }

        // Replay identical volleys from more than two emitters without changing the pilot protocol.
        internal void InjectForBench(Vector3 position,Vector3 velocity,Round type) =>
            shells.Add(new Shell {p=position,v=velocity,type=type});

        void RemoveShell(int index)
        {
            if(Ended!=null)
            {
                var s=shells[index];
                Ended((StepIndex-s.ticks)*weapons.Length+s.owner);
            }
            shells[index]=shells[shells.Count-1];
            shells.RemoveAt(shells.Count-1);
        }

        public void Step() => Step(false);

        internal void Step(bool syncScene)
        {
            frame.traces.Clear();
            for(int i=0;i<repair.Length;i++)
                if(repair[i]>0 && --repair[i]==0) frame.hp[i]=Plates.MaxHp;
            CastsThisStep=0;
            if(flights.Count>0) MoveOrdnance();
            // Include external scene writes and independent ordnance before spatial queries.
            if(syncScene || flights.Count>0) Physics.SyncTransforms();
            bool moving=shells.Count>0 || flights.Count>0;
            if(moving && Search==ContactSearch.Hybrid) contacts.Rebuild();
            if(moving && Search==ContactSearch.Grid)
            {
                grid??=new TargetGrid(cellSize);
                grid.Clear();
                foreach(var pair in parts)
                    if(!Inactive(pair.Value) && pair.Key.enabled && pair.Key.gameObject.activeInHierarchy)
                        grid.Mark(pair.Key.bounds);
            }
            projectiles.Advance(this);
            if(flights.Count>0) ResolveOrdnance();
            for(int i=bursts.Count-1;i>=0;i--)
            {
                var fx=bursts[i];
                if(RecordTraces) frame.traces.Add(fx);
                if(fx.kind==Trace.Ricochet)
                {
                    // Reflected traces live for 0.4 s without further collision tests.
                    Vector3 stride=fx.b-fx.a;
                    fx.a=fx.b;
                    fx.b+=stride;
                    fx.size-=0.05f;
                }
                else fx.size-=fx.kind==3?0.18f:0.105f;
                if(fx.size<=0) bursts.RemoveAt(i); else bursts[i]=fx;
            }
            for(int i=0;i<weapons.Length;i++) frame.guns[i]=weapons[i].status;
            StepIndex++;
        }

        int Cast(Vector3 from,Vector3 direction,float distance)
        {
            CastsThisStep++;
            if(Search==ContactSearch.Hybrid)
                return contacts.Cast(new Ray(from,direction),distance,ref hits);
            while(true)
            {
                int count=scene.Raycast(from,direction,hits,distance,~0,QueryTriggerInteraction.Collide);
                if(count<hits.Length) return count;
                // A full buffer may omit the closest hit. Retry before choosing a surface.
                Array.Resize(ref hits,hits.Length*2);
            }
        }

        bool MayHit(Vector3 from,Vector3 path)
        {
            if(Search==ContactSearch.Hybrid) return contacts.Query(from,path);
            if(Search==ContactSearch.Grid) return grid.MayHit(from,path);
            if(Search==ContactSearch.Direct) return true;
            // Enclose both ends of the segment.
            return scene.OverlapSphere(from+path*0.5f,path.magnitude*0.5f+0.001f,
                nearby,~0,QueryTriggerInteraction.Collide)>0;
        }

        // Sweep one tick against current poses. See Docs/Decisions/Projectiles.md.
        bool Travel(ref Shell s,in Ammunition ammo)
        {
            Vector3 from=s.p;
            Ballistics.Advance(ref s.point.position,ref s.point.velocity,in ammo);
            return Sweep(ref s,from,in ammo,null);
        }

        bool Sweep(ref Shell s,Vector3 from,in Ammunition ammo,Collider self)
        {
            Vector3 path=s.p-from;
            bool objects=MayHit(from,path);
            bool water=s.p.y<=0 || from.y<=0;
            bool terrain=Terrain!=null && (NearGround==null || NearGround(from,s.p));
            if(!objects && !water && !terrain) return true;
            float distance=path.magnitude;
            if(distance<0.00001f) return !water;
            Vector3 direction=path/distance;
            float best=water?(from.y<=0?0:Mathf.Min(distance,from.y/-direction.y)):distance;
            // Terrain is continuous, independent of the sparse grid of target colliders.
            bool ground=false;
            if(terrain && best>0 && Terrain.Raycast(new Ray(from,direction),out var rock,best))
            {
                best=rock.distance;
                ground=true;
            }
            int index=-1;
            int n=objects && best>0?Cast(from,direction,best):0;
            for(int j=0;j<n;j++)
            {
                if(hits[j].distance>best || hits[j].collider==self || !parts.TryGetValue(hits[j].collider,out var p) ||
                   ((p.ship==s.owner || p.actor?.owner==s.owner) && s.ticks<4) || Inactive(p)) continue;
                index=j;
                best=hits[j].distance;
            }
            if(index<0 && !water && !ground) return true;

            s.p=index<0?from+direction*best:hits[index].point;
            if(index<0 && !ground) s.point.position.y=0;
            bool small=s.type==Round.APDS20;
            bursts.Add(new Trace {a=s.p,b=Vector3.up,kind=index<0 && !ground?5:4,size=small?0.48f:1});
            if(index<0)
            {
                Blast(s,ammo,null,self);
                return false;
            }
            var hit=hits[index];
            Part target=parts[hit.collider];
            var outcome=ammo.Resolve(target.armour,direction,hit.normal);
            if(outcome==Result.Ricochet)
            {
                Vector3 reflected=Vector3.Reflect(s.v,hit.normal)*Dt;
                bursts.Add(new Trace {a=s.p,b=s.p+reflected,kind=Trace.Ricochet,size=1});
            }
            else Blast(s,ammo,hit.collider,self);
            Apply(s.owner,target,ammo,outcome,s.p);
            return false;
        }

        void Blast(Shell shell,Ammunition ammo,Collider direct,Collider self)
        {
            if(ammo.blastRadius<=0) return;
            bursts.Add(new Trace {a=shell.p,b=Vector3.up*ammo.blastRadius,kind=6,size=1});
            // Resolve the nearest surface once per vehicle. Hull protection gates interior splash.
            // See Docs/Decisions/Projectiles.md.
            Array.Fill(nearest,float.PositiveInfinity);
            foreach(var pair in parts)
            {
                var part=pair.Value;
                if(part.ship<0 || !pair.Key.enabled || !pair.Key.gameObject.activeInHierarchy) continue;
                float sq=(pair.Key.ClosestPoint(shell.p)-shell.p).sqrMagnitude;
                if(sq>=nearest[part.ship]) continue;
                nearest[part.ship]=sq;
                shield[part.ship]=part.armour;
            }
            foreach(var pair in parts)
            {
                Part part=pair.Value;
                if(pair.Key==direct || pair.Key==self || Inactive(part) || !pair.Key.enabled || !pair.Key.gameObject.activeInHierarchy) continue;
                Vector3 delta=pair.Key.ClosestPoint(shell.p)-shell.p;
                if(delta.sqrMagnitude>ammo.blastRadius*ammo.blastRadius) continue;
                int armor=part.ship<0?part.armour:Math.Max(part.armour,shield[part.ship]);
                Apply(shell.owner,part,ammo,ammo.penetration>=armor?Result.Penetrated:Result.Blocked,shell.p+delta);
            }
        }

        void Apply(int owner,Part target,Ammunition ammo,Result outcome,Vector3 point)
        {
            int damage=outcome==Result.Penetrated?ammo.damage:0;
            if(Rules!=null && target.ship>=0)
            {
                if(Rules.friendlyFire==0 && (owner<Rules.Side)==(target.ship<Rules.Side)) return;
                damage=Mathf.RoundToInt(damage*(Rules.Fleet(owner).damage*.01f));
            }
            int remaining;
            if(target.actor!=null)
            {
                damage=Mathf.Min(damage,target.actor.hp);
                remaining=target.actor.hp-=damage;
                if(damage>0) target.actor.damaged?.Invoke(damage,point);
            }
            else if(target.ordnance!=null)
            {
                damage=Mathf.Min(damage,target.ordnance.Hp);
                remaining=target.ordnance.Hp=Mathf.Max(0,target.ordnance.Hp-damage);
                target.ordnance.signature.alive=remaining>0;
            }
            else if(target.ship<0)
            {
                int plate=target.armour;
                damage=Mathf.Min(damage,frame.hp[plate]);
                remaining=frame.hp[plate]=Mathf.Max(0,frame.hp[plate]-damage);
                if(remaining==0) repair[plate]=250;
            }
            else
            {
                var ship=ships[target.ship];
                var state=ship.SampledState;
                damage=Mathf.Min(damage,target.engine<0?state.hullHp:(int)state.engineHp[target.engine]);
                remaining=ship.Hit(damage,target.engine);
            }
            int targetId=target.actor!=null?6:target.ordnance!=null ? (target.ordnance.kind==OrdnanceKind.Missile?11:12)
                : target.ship<0?target.armour:target.engine<0?6:7+target.engine;
            weapons[owner].Report(outcome,targetId,target.armour,damage,remaining);
        }
    }
}
