using System;
using System.Collections.Generic;
using AirFront.Flight;
using UnityEngine;

namespace AirFront.Combat
{
    [Serializable]
    public struct Trace
    {
        public Vector3 a,b;
        public int kind; // 0 ББ, 1 ОФ, 2 ПВО, 3 вспышка, 4 попадание, 5 вода, 6 взрыв
        public float size;
    }

    [Serializable]
    public sealed class CombatFrame
    {
        public GunStatus[] guns = new GunStatus[2];
        public int[] hp = new int[6];
        public List<Trace> traces = new(256);
    }

    public static class Plates
    {
        public const int MaxHp=1000;
        public static readonly Vector3 Size=new(58,84,2);
        public static Quaternion Rotation(int id) => Quaternion.Euler(0,-94+id*10,0);
        public static Vector3 Position(int id) => Rotation(id)*Vector3.forward*400+Vector3.up*65;
    }

    public sealed class FireRange
    {
        struct Shell
        {
            public Vector3 p,v;
            public ushort ticks;
            public byte owner;
            public Round type;
        }

        readonly struct Part
        {
            public readonly int ship, engine, armour;
            public Part(int ship,int engine,int armour)
            { this.ship=ship; this.engine=engine; this.armour=armour; }
        }

        public readonly CombatFrame frame = new();
        readonly List<Shell> shells = new(256);
        public int ActiveShellCount => shells.Count;
        readonly List<Trace> bursts = new(64);
        readonly Dictionary<Collider,Part> parts = new();
        readonly Battery[] weapons = {new(),new()};
        readonly int[] runs = new int[2];
        readonly int[] repair = new int[6];
        RaycastHit[] hits = new RaycastHit[24];
        readonly TargetGrid grid = new();
        internal bool ForceAllCasts { get; set; }
        internal int CastsThisStep { get; private set; }
        internal static int ShellBytes => System.Runtime.InteropServices.Marshal.SizeOf<Shell>();
        readonly SpearFlight[] ships;
        readonly PhysicsScene scene;
        readonly Transform[,] engines=new Transform[2,4];
        readonly SpearSetup setup;
        public const float Dt=0.02f;

        public FireRange(PhysicsScene scene,SpearFlight[] ships,SpearSetup setup)
        {
            this.scene=scene; this.ships=ships; this.setup=setup;
            for(int i=0;i<6;i++) frame.hp[i]=Plates.MaxHp;
        }

        public void BindPlate(int id, Collider shape) => parts.Add(shape,new Part(-1,-1,id));

        public void BindShip(int id, Transform root)
        {
            parts.Add(root.GetComponent<BoxCollider>(),new Part(id,-1,4));
            for(int i=0;i<4;i++)
            {
                var obj=new GameObject("Engine hitbox "+(i+1));
                obj.transform.SetParent(root,false);
                obj.transform.localPosition=setup.Mount(i);
                engines[id,i]=obj.transform;
                var box=obj.AddComponent<BoxCollider>();
                box.isTrigger=true;
                box.size=new Vector3(4.6f,4.6f,16.9f);
                parts.Add(box,new Part(id,i,1));
            }
        }

        public void Fire(int id,PilotCommand command,FlightState ship)
        {
            for(int i=0;i<4;i++)
                if(engines[id,i]) engines[id,i].localRotation=Turbine.Rotation(ship.tilt[i],ship.swivel[i]);
            if(runs[id]!=ship.run)
            {
                runs[id]=ship.run;
                weapons[id].Reset(command.trigger);
                for(int i=shells.Count-1;i>=0;i--)
                    if(shells[i].owner==id) RemoveShell(i);
                return;
            }
            int barrel=weapons[id].Step(command,ship.hullHp>0,out Round round);
            if(barrel<0) return;
            var mount=barrel==2?GunMount.Defence:GunMount.Main;
            Vector2 angles=barrel==2?ship.defenceGun:ship.mainGun;
            Vector3 arm=ship.rotation*mount.Muzzle(angles,barrel);
            Vector3 forward=ship.rotation*GunMount.Direction(angles);
            Vector3 muzzle=ship.position+arm;
            Vector3 inherited=ship.velocity+Vector3.Cross(ship.angularVelocity,arm);
            var ammo=Ammunition.For(round);
            shells.Add(new Shell {owner=(byte)id,type=round,p=muzzle,v=inherited+forward*ammo.speed});
            bursts.Add(new Trace {a=muzzle,b=forward,kind=3,size=barrel==2?0.36f:1});
        }

        void RemoveShell(int index)
        {
            shells[index]=shells[shells.Count-1];
            shells.RemoveAt(shells.Count-1);
        }

        public void Step()
        {
            Vector3 gravity=Physics.gravity;
            frame.traces.Clear();
            for(int i=0;i<repair.Length;i++)
                if(repair[i]>0 && --repair[i]==0) frame.hp[i]=Plates.MaxHp;
            CastsThisStep=0;
            if(shells.Count>0 && !ForceAllCasts)
            {
                grid.Clear();
                foreach(var pair in parts)
                    if(pair.Key.enabled && pair.Key.gameObject.activeInHierarchy)
                        grid.Mark(pair.Key.bounds);
            }
            for(int i=shells.Count-1;i>=0;i--)
            {
                Shell s=shells[i];
                Vector3 start=s.p;
                bool alive=Travel(ref s,gravity);
                s.ticks++;
                // Ограничена передача визуальных следов. Физика продолжается за их пределами.
                if(s.ticks<=80 || s.type!=Round.APDS20)
                    frame.traces.Add(new Trace {a=start,b=s.p,kind=(int)s.type,size=1});
                if(!alive || s.ticks>=12000 || Mathf.Max(Mathf.Abs(s.p.x),Mathf.Abs(s.p.z))>37500)
                    RemoveShell(i);
                else shells[i]=s;
            }
            for(int i=bursts.Count-1;i>=0;i--)
            {
                var fx=bursts[i];
                frame.traces.Add(fx);
                fx.size-=fx.kind==3?0.18f:0.105f;
                if(fx.size<=0) bursts.RemoveAt(i); else bursts[i]=fx;
            }
            for(int i=0;i<2;i++) frame.guns[i]=weapons[i].status;
        }

        int Sweep(Vector3 from,Vector3 halfSize,Vector3 direction,Quaternion rotation,float distance)
        {
            CastsThisStep++;
            while(true)
            {
                int count=scene.BoxCast(from,halfSize,direction,hits,rotation,distance,~0,QueryTriggerInteraction.Collide);
                if(count<hits.Length) return count;
                // При переполнении Unity может вернуть произвольное подмножество поверхностей.
                Array.Resize(ref hits,hits.Length*2);
            }
        }

        bool Travel(ref Shell s,Vector3 gravity)
        {
            ref readonly Ammunition ammo=ref Ammunition.For(s.type);
            Vector3 from=s.p;
            Ballistics.Move(ref s.p,ref s.v,Dt,gravity,ammo.drag);
            Vector3 path=s.p-from;
            bool objects=ForceAllCasts || grid.MayHit(from,path,ammo.radius);
            if(!objects && from.y>ammo.radius && s.p.y>ammo.radius) return true;
            float distance=path.magnitude;
            if(distance<0.00001f) return true;
            Vector3 direction=path/distance;
            var up=Mathf.Abs(direction.y)>0.99999f ? Vector3.forward : Vector3.up;
            Quaternion rotation=Quaternion.LookRotation(direction,up);
            Vector3 half=ammo.halfSize;
            float best=distance;
            bool water=false;
            if(from.y<=ammo.radius || s.p.y<=ammo.radius)
            {
                // Высота проекции повёрнутого объёма на мировую вертикаль.
                Vector3 axis=Quaternion.Inverse(rotation)*Vector3.up;
                float height=Mathf.Abs(axis.x)*half.x+Mathf.Abs(axis.y)*half.y+Mathf.Abs(axis.z)*half.z;
                water=from.y<=height || s.p.y<=height;
                if(water) best=from.y<=height?0:Mathf.Min(distance,(from.y-height)/-direction.y);
            }
            int index=-1;
            int n=objects?Sweep(from,half,direction,rotation,best):0;
            for(int j=0;j<n;j++)
            {
                if(hits[j].distance>best || !parts.TryGetValue(hits[j].collider,out var p) ||
                   (p.ship==s.owner && s.ticks<4) || (p.ship<0 && frame.hp[p.armour]==0)) continue;
                index=j;
                best=hits[j].distance;
            }
            if(index<0 && !water) return true;

            Vector3 center=from+direction*best;
            Vector3 contact;
            if(index<0) contact=new Vector3(center.x,0,center.z);
            else
            {
                var h=hits[index];
                // При начальном пересечении BoxCast может вернуть нулевую точку контакта.
                contact=h.distance<=0 || Vector3.Dot(direction,h.normal)<-0.99999f
                    ? h.collider.ClosestPoint(center) : h.point;
            }
            s.p=contact;
            bool small=s.type==Round.APDS20;
            bursts.Add(new Trace {a=contact,b=Vector3.up,kind=index<0?5:4,size=small?0.48f:1});
            if(index<0)
            {
                Blast(s,ammo,null);
                return false;
            }
            var hit=hits[index];
            Part target=parts[hit.collider];
            var outcome=ammo.Resolve(target.armour,s.v,hit.normal);
            if(outcome!=Result.Ricochet) Blast(s,ammo,hit.collider);
            Apply(s.owner,target,ammo,outcome);
            if(outcome!=Result.Ricochet) return false;
            s.v=Vector3.Reflect(s.v,hit.normal);
            // Оставляем центр со стороны прилёта с зазором для поворота призмы.
            s.p=center+hit.normal*0.006f;
            return true;
        }

        void Blast(Shell shell,Ammunition ammo,Collider direct)
        {
            if(ammo.blastRadius<=0) return;
            bursts.Add(new Trace {a=shell.p,b=Vector3.up*ammo.blastRadius,kind=6,size=1});
            // На стенде одна форма на запас HP. Корпус и каждый двигатель независимы.
            foreach(var pair in parts)
            {
                Part part=pair.Value;
                if(pair.Key==direct || (part.ship<0 && frame.hp[part.armour]==0)) continue;
                Vector3 delta=pair.Key.ClosestPoint(shell.p)-shell.p;
                if(delta.sqrMagnitude<=ammo.blastRadius*ammo.blastRadius)
                    Apply(shell.owner,part,ammo,ammo.penetration>=part.armour?Result.Penetrated:Result.Blocked);
            }
        }

        void Apply(int owner,Part target,Ammunition ammo,Result outcome)
        {
            int damage=outcome==Result.Penetrated?ammo.damage:0;
            int remaining;
            if(target.ship<0)
            {
                int plate=target.armour;
                remaining=frame.hp[plate]=Mathf.Max(0,frame.hp[plate]-damage);
                if(remaining==0) repair[plate]=250;
            }
            else remaining=ships[target.ship].Hit(damage,target.engine);
            int targetId=target.ship<0?target.armour:target.engine<0?6:7+target.engine;
            weapons[owner].Report(outcome,targetId,target.armour,damage,remaining);
        }
    }
}
