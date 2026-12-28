using System;
using System.Collections.Generic;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Combat
{
    // All accelerations are in m/s². Launch velocity is sampled once, including carrier rotation.
    public readonly struct OrdnanceProfile
    {
        public readonly OrdnanceKind kind;
        public readonly DragCurve curve;
        public readonly bool gravity;
        public readonly float ejectionSpeed, thrust, lift, steering;
        public readonly int motorTicks, lifeTicks;

        public OrdnanceProfile(OrdnanceKind kind,DragCurve curve,int lifeTicks,bool gravity=true,
            float ejectionSpeed=0,float thrust=0,int motorTicks=0,float lift=0,float steering=0)
        {
            if(lifeTicks<=0 || motorTicks<0 || thrust<0 || lift<0 || steering<0)
                throw new ArgumentOutOfRangeException(nameof(lifeTicks));
            this.kind=kind; this.curve=curve; this.lifeTicks=lifeTicks; this.gravity=gravity;
            this.ejectionSpeed=ejectionSpeed; this.thrust=thrust; this.motorTicks=motorTicks;
            this.lift=lift; this.steering=steering;
        }

        // Provisional game tuning. Warhead and hit volume are supplied by the launcher.
        public static readonly OrdnanceProfile Cruise=new(OrdnanceKind.Missile,DragCurve.Cruise,3000,
            ejectionSpeed:40,thrust:25,motorTicks:2000,lift:9.81f,steering:32);
        public static readonly OrdnanceProfile Glide=new(OrdnanceKind.Bomb,DragCurve.Glide,4500,lift:8);
        public static readonly OrdnanceProfile FreeFall=new(OrdnanceKind.Bomb,DragCurve.Glide,4500);
    }

    public sealed class OrdnanceFlight
    {
        public readonly OrdnanceTarget target;
        public readonly OrdnanceProfile profile;
        internal readonly Collider shape;
        internal readonly Ammunition warhead;
        internal readonly byte owner;
        PhysicsPoint center;
        public Vector3 Position=>center.position;
        public Vector3 Velocity=>center.velocity;
        public Vector3 AngularVelocity { get; private set; }
        internal Guidance guide;
        internal bool reported;
        public int Age { get; private set; }
        public Transform Destination { get; private set; }
        public bool Active { get; internal set; }=true;
        internal Vector3 previous;

        internal OrdnanceFlight(OrdnanceTarget target,Collider shape,byte owner,OrdnanceProfile profile,
            Ammunition warhead,Vector3 velocity,Transform destination)
        {
            this.target=target; this.shape=shape; this.owner=owner; this.profile=profile;
            this.warhead=warhead; Destination=destination;
            center.position=shape.transform.position;
            center.velocity=velocity;
        }

        public void LoseGuidance()=>Destination=null;

        // Short game prediction from the observed motion. Re-evaluate each physics step.
        internal Vector3 Preview(Vector3 point,Vector3 motion)
        {
            float speed=Velocity.magnitude;
            float remaining=(profile.lifeTicks-Age)*FireRange.Dt;
            float powered=Mathf.Max(0,profile.motorTicks-Age)*FireRange.Dt;
            Vector3 forecast=point;
            for(int i=0;i<3;i++)
            {
                float distance=Vector3.Distance(forecast,Position);
                float estimate=(speed+Mathf.Sqrt(speed*speed+2*profile.thrust*distance))*.5f;
                float pace=Mathf.Min(estimate,speed+profile.thrust*powered);
                forecast=point+motion*Mathf.Min(remaining,distance/Mathf.Max(1,pace));
            }
            return forecast;
        }

        Vector3 previousDestination;
        internal void Move()
        {
            Vector3 p=previous=Position,v=Velocity;
            const float dt=FireRange.Dt;
            float density=Mathf.Exp(-Mathf.Max(0,p.y)/8500f);
            float speed=v.magnitude;
            Vector3 axis=shape.transform.forward;
            Vector3 travel=speed>.001f?v/speed:axis;
            if(Destination && !Destination.gameObject.activeInHierarchy) LoseGuidance();
            Vector3 aim=p;
            bool guided=Destination;
            if(Destination)
            {
                Vector3 point=Destination.position;
                aim=Preview(point,Age>0?(point-previousDestination)/dt:Vector3.zero);
                previousDestination=point;
            }
            if(guide!=null) guided=guide.Sample(this,out aim);
            // Powered and lifting stores sample flow at a second point behind the center.
            float flow=profile.steering>0 || profile.lift>0
                ? PhysicsPoint.At(p,v,AngularVelocity,-axis).velocity.magnitude : speed;
            float authority=density*Mathf.Clamp01(flow/60);
            Vector3 acceleration=Age<profile.motorTicks?axis*profile.thrust:Vector3.zero;
            if(speed>.001f)
            {
                acceleration+=Vector3.ProjectOnPlane(Vector3.up,travel)*(authority*profile.lift);
                if(guided && profile.steering>0)
                {
                    var spec=guide?.spec;
                    float cap=Mathf.Min(profile.steering,(spec?.limitG??30)*9.81f)*authority;
                    float rate=Mathf.Min((spec?.rate??90)*Mathf.Deg2Rad,cap/speed);
                    Vector3 desired=(aim-p).normalized;
                    Vector3 cross=Vector3.Cross(travel,desired);
                    // Only the predicted waypoint requests a turn. The cone controls sensing only.
                    float demand=Vector3.Angle(travel,desired)*Mathf.Deg2Rad*(spec?.response??4);
                    Vector3 turn=cross.normalized*Mathf.Min(rate,demand);
                    AngularVelocity=Vector3.ClampMagnitude(Vector3.MoveTowards(AngularVelocity,turn,rate*dt*12),rate);
                    acceleration+=Vector3.Cross(AngularVelocity,v);
                }
                else AngularVelocity=Vector3.zero;
            }
            Ballistics.Advance(ref p,ref v,profile.curve,profile.gravity,acceleration,density);
            center.position=p; center.velocity=v; Age++;
            target.signature.heat=Age<profile.motorTicks?1:.12f;
            target.signature.forward=v.normalized;
            target.signature.position=p;
            target.signature.velocity=v;
            shape.transform.SetPositionAndRotation(p,v.sqrMagnitude>1e-6f?Quaternion.LookRotation(v):shape.transform.rotation);
        }
    }

    public sealed partial class FireRange
    {
        readonly List<OrdnanceFlight> flights=new();
        public int ActiveOrdnanceCount=>flights.Count;

        // Use a dedicated volume under a stationary root. Recycle after Active becomes false.
        public OrdnanceFlight LaunchOrdnance(int owner,FlightState carrier,Collider shape,
            OrdnanceProfile profile,Ammunition warhead,int hp,Transform destination=null,int armour=0)
        {
            if((uint)owner>=weapons.Length || profile.lifeTicks<=0)
                throw new ArgumentOutOfRangeException(nameof(owner));
            if(!shape || shape.attachedRigidbody || !shape.gameObject.activeInHierarchy)
                throw new ArgumentException("Expected an independent active projectile volume.",nameof(shape));
            Vector3 arm=shape.transform.position-carrier.position;
            Vector3 v=LaunchVelocity(carrier,arm,shape.transform.forward,profile.ejectionSpeed);
            var handle=BindOrdnance(shape,profile.kind,hp,armour);
            handle.signature.team=owner;
            handle.signature.position=shape.transform.position;
            handle.signature.velocity=v;
            shape.enabled=true;
            var flight=new OrdnanceFlight(handle,shape,(byte)owner,profile,warhead,v,destination);
            flights.Add(flight);
            return flight;
        }

        void MoveOrdnance()
        {
            foreach(var flight in flights)
                if(flight.target.Hp>0) flight.Move();
        }

        void ResolveOrdnance()
        {
            // Guns get the first opportunity to intercept at this tick's poses.
            foreach(var f in flights)
            {
                if(f.target.Hp==0) continue;
                var s=new Shell {p=f.Position,v=f.Velocity,owner=f.owner,ticks=(ushort)Math.Min(f.Age-1,4)};
                if(!Sweep(ref s,f.previous,in f.warhead,f.shape)) f.target.Hp=0;
                else if(f.guide!=null && f.guide.Proximity(f.previous,f.Position,out var near))
                {
                    s.p=near;
                    Blast(s,f.warhead,null,f.shape);
                    f.target.Hp=0;
                }
                else if(f.Age>=f.profile.lifeTicks) f.target.Hp=0;
            }
            for(int i=flights.Count-1;i>=0;i--)
            {
                var f=flights[i];
                if(f.target.Hp>0) continue;
                RemoveVolume(f.shape);
                f.target.signature.alive=false;
                f.Active=false;
                f.shape.enabled=false;
                flights.RemoveAt(i);
            }
        }
    }
}
