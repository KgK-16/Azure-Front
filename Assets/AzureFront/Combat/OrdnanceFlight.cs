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
        public Vector3 Position { get; private set; }
        public Vector3 Velocity { get; private set; }
        public int Age { get; private set; }
        public Transform Destination { get; private set; }
        public bool Active { get; internal set; }=true;
        internal Vector3 previous;

        internal OrdnanceFlight(OrdnanceTarget target,Collider shape,byte owner,OrdnanceProfile profile,
            Ammunition warhead,Vector3 velocity,Transform destination)
        {
            this.target=target; this.shape=shape; this.owner=owner; this.profile=profile;
            this.warhead=warhead; Destination=destination;
            Position=shape.transform.position;
            Velocity=velocity;
        }

        public void LoseGuidance()=>Destination=null;

        internal void Move()
        {
            Vector3 p=previous=Position,v=Velocity;
            Vector3 axis=shape.transform.forward;
            Vector3 acceleration=Age<profile.motorTicks ? axis*profile.thrust : Vector3.zero;
            if(Destination && !Destination.gameObject.activeInHierarchy) LoseGuidance();
            // The wing and steering contributions are transverse and fade near standstill.
            float speed=v.magnitude;
            if(speed>0.001f)
            {
                Vector3 travel=v/speed;
                float authority=Mathf.Clamp01(speed/60f);
                Vector3 lift=Vector3.ProjectOnPlane(Vector3.up,travel)*profile.lift;
                Vector3 steer=Vector3.zero;
                if(Destination && profile.steering>0)
                {
                    Vector3 aim=(Destination.position-p).normalized;
                    steer=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(aim,travel)*speed*2f,profile.steering);
                }
                acceleration+=(lift+steer)*authority;
            }
            Ballistics.Advance(ref p,ref v,profile.curve,profile.gravity,acceleration);
            Position=p; Velocity=v; Age++;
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
            Physics.SyncTransforms();
        }

        void ResolveOrdnance()
        {
            // Guns get the first opportunity to intercept at this tick's poses.
            foreach(var f in flights)
            {
                if(f.target.Hp==0) continue;
                var s=new Shell {p=f.Position,v=f.Velocity,owner=f.owner,ticks=(ushort)Math.Min(f.Age-1,4)};
                if(!Sweep(ref s,f.previous,in f.warhead,f.shape) || f.Age>=f.profile.lifeTicks)
                    f.target.Hp=0;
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
