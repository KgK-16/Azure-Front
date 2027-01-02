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

        public OrdnanceProfile(OrdnanceKind kind, DragCurve curve, int lifeTicks, bool gravity = true,
            float ejectionSpeed = 0, float thrust = 0, int motorTicks = 0, float lift = 0, float steering = 0)
        {
            if (lifeTicks <= 0 || motorTicks < 0 || thrust < 0 || lift < 0 || steering < 0)
                throw new ArgumentOutOfRangeException(nameof(lifeTicks));
            this.kind = kind; this.curve = curve; this.lifeTicks = lifeTicks; this.gravity = gravity;
            this.ejectionSpeed = ejectionSpeed; this.thrust = thrust; this.motorTicks = motorTicks;
            this.lift = lift; this.steering = steering;
        }

        // Provisional game tuning. Warhead and hit volume are supplied by the launcher.
        public static readonly OrdnanceProfile Cruise = new(OrdnanceKind.Missile, DragCurve.Cruise, 3000,
            ejectionSpeed: 40, thrust: 25, motorTicks: 2000, lift: 9.81f, steering: 32);
        public static readonly OrdnanceProfile Glide = new(OrdnanceKind.Bomb, DragCurve.Glide, 4500, lift: 8);
        public static readonly OrdnanceProfile FreeFall = new(OrdnanceKind.Bomb, DragCurve.Glide, 4500);
    }

    public sealed partial class OrdnanceFlight
    {
        public readonly OrdnanceTarget target;
        public readonly OrdnanceProfile profile;
        internal readonly Collider shape;
        internal readonly Ammunition warhead;
        internal readonly byte owner;
        PhysicsPoint center;
        public Vector3 Position => center.position;
        public Vector3 Velocity => center.velocity;
        public Vector3 AngularVelocity { get; private set; }
        internal Guidance guide;
        internal bool reported;
        internal Round load;
        public int Age { get; private set; }
        public Transform Destination { get; private set; }
        public bool Active { get; internal set; } = true;
        internal Vector3 previous;

        internal OrdnanceFlight(OrdnanceTarget target, Collider shape, byte owner, OrdnanceProfile profile,
            Ammunition warhead, Vector3 velocity, Transform destination)
        {
            this.target = target; this.shape = shape; this.owner = owner; this.profile = profile;
            this.warhead = warhead; Destination = destination;
            center.position = target.signature.position;
            center.velocity = velocity;
        }

        public void LoseGuidance() => Destination = null;

        // Short game prediction from the observed motion. Re-evaluate each physics step.
        internal Vector3 Preview(Vector3 point, Vector3 motion)
        {
            float speed = Velocity.magnitude;
            float remaining = (profile.lifeTicks - Age) * FireRange.Dt;
            float powered = Mathf.Max(0, profile.motorTicks - Age) * FireRange.Dt;
            Vector3 forecast = point;
            for (int i = 0; i < 3; i++)
            {
                float distance = Vector3.Distance(forecast, Position);
                float estimate = (speed + Mathf.Sqrt(speed * speed + 2 * profile.thrust * distance)) * .5f;
                float pace = Mathf.Min(estimate, speed + profile.thrust * powered);
                if (departure != null && estimate > 0 && profile.thrust > 0 && 2 * estimate - speed > departure.cruise)
                {
                    float ramp = Mathf.Max(0, departure.cruise - speed) / profile.thrust;
                    float rest = distance - ramp * (speed + departure.cruise) * .5f;
                    pace = distance / Mathf.Max(FireRange.Dt, ramp + rest / departure.cruise);
                }
                forecast = point + motion * Mathf.Min(remaining, distance / Mathf.Max(1, pace));
            }
            return forecast;
        }

        Vector3 previousDestination;
        internal void Move()
        {
            Vector3 p = previous = Position, v = Velocity;
            const float dt = FireRange.Dt;
            if (departure != null && Age < departure.Duration)
            {
                StepLaunch();
                return;
            }
            // Run steering in the moving launch frame, then restore world motion.
            Vector3 drift = departure == null ? Vector3.zero : CarrierDrift(Age);
            v -= drift;
            float density = Mathf.Exp(-Mathf.Max(0, p.y) / 8500f);
            float speed = v.magnitude;
            Vector3 axis = shape ? shape.transform.forward : target.signature.forward;
            Vector3 travel = speed > .001f ? v / speed : axis;
            if (Destination && !Destination.gameObject.activeInHierarchy) LoseGuidance();
            Vector3 aim = p;
            bool guided = Destination;
            if (Destination)
            {
                Vector3 point = Destination.position;
                aim = Preview(point, Age > 0 ? (point - previousDestination) / dt : Vector3.zero);
                previousDestination = point;
            }
            if (guide != null) guided = guide.Sample(this, out aim);
            bool routed = guided && departure != null;
            if (routed) aim = RouteAim(aim);
            // Powered and lifting stores sample flow at a second point behind the center.
            float flow = departure != null ? (Tail.velocity - drift).magnitude :
                profile.steering > 0 || profile.lift > 0
                ? PhysicsPoint.At(p, v, AngularVelocity, -axis).velocity.magnitude : speed;
            float authority = density * Mathf.Clamp01(flow / 60);
            Vector3 acceleration = Age < profile.motorTicks ? axis * profile.thrust : Vector3.zero;
            if (speed > .001f)
            {
                acceleration += Vector3.ProjectOnPlane(Vector3.up, travel) * (authority * profile.lift);
                if (guided && profile.steering > 0)
                {
                    var spec = guide?.spec;
                    float cap = Mathf.Min(profile.steering, (spec?.limitG ?? 30) * 9.81f) * authority;
                    if (departure != null)
                    {
                        // Aft control authority is limited by the loaded mass and station offset.
                        float lever = -departure.tail / (length * .5f);
                        cap = Mathf.Min(cap, departure.finPower * lever / spec.mass);
                    }
                    // Provisional turn envelope and energy loss, Docs/Decisions/Projectiles.md.
                    float liftBudget = .00174f * density * speed * speed;
                    cap = Mathf.Min(cap, liftBudget + 20);
                    float rate = Mathf.Min((spec?.rate ?? 90) * Mathf.Deg2Rad, cap / speed);
                    Vector3 desired = (aim - p).normalized;
                    Vector3 cross = Vector3.Cross(travel, desired);
                    float demand = Vector3.Angle(travel, desired) * Mathf.Deg2Rad * (spec?.response ?? 4);
                    Vector3 turn = cross.normalized * Mathf.Min(rate, demand);
                    if (!routed && guide != null && guide.Navigation(Age, p, v, cap, out var command))
                        turn = Vector3.ClampMagnitude(Vector3.Cross(travel, command) / speed, rate);
                    AngularVelocity = Vector3.ClampMagnitude(Vector3.MoveTowards(AngularVelocity, turn, rate * dt * 12), rate);
                    Vector3 lateral = Vector3.Cross(AngularVelocity, v);
                    float bend = lateral.magnitude;
                    acceleration += lateral - travel * (bend * .35f * Mathf.Min(1, bend / Mathf.Max(1, liftBudget)));
                }
                else AngularVelocity = Vector3.zero;
            }
            Ballistics.Advance(ref p, ref v, profile.curve, profile.gravity, acceleration, density);
            Vector3 forward = v.normalized;
            if (departure != null && Exhaust)
            {
                // Net game drive includes longitudinal losses. Preserve the integrated lateral turn.
                float pace = Mathf.MoveTowards(speed, departure.cruise, profile.thrust * dt);
                v = forward * pace;
                p = previous + (travel * speed + v) * (.5f * dt);
            }
            if (departure != null && Age < departure.Duration + departure.driftTicks)
            {
                Vector3 nextDrift = CarrierDrift(Age + 1);
                p += (drift + nextDrift) * (.5f * dt);
                v += nextDrift;
            }
            center.position = p; center.velocity = v; Age++;
            target.signature.heat = Age < profile.motorTicks ? 1 : .12f;
            target.signature.forward = forward;
            target.signature.position = p;
            target.signature.velocity = v;
            if (departure != null) Face(forward);
            else if (shape) shape.transform.SetPositionAndRotation(p, v.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(v) : shape.transform.rotation);
        }
    }

    public sealed partial class FireRange
    {
        readonly List<OrdnanceFlight> flights = new();
        public int ActiveOrdnanceCount => flights.Count;

        // Use a dedicated volume under a stationary root. Recycle after Active becomes false.
        public OrdnanceFlight LaunchOrdnance(int owner, FlightState carrier, Collider shape,
            OrdnanceProfile profile, Ammunition warhead, int hp, Transform destination = null, int armour = 0, Round? load = null)
        {
            if ((uint)owner >= weapons.Length || profile.lifeTicks <= 0)
                throw new ArgumentOutOfRangeException(nameof(owner));
            if (!shape || shape.attachedRigidbody || !shape.gameObject.activeInHierarchy)
                throw new ArgumentException("Expected an independent active projectile volume.", nameof(shape));
            Vector3 arm = shape.transform.position - carrier.position;
            Vector3 v = LaunchVelocity(carrier, arm, shape.transform.forward, profile.ejectionSpeed);
            var handle = BindOrdnance(shape, profile.kind, hp, armour);
            handle.signature.team = owner;
            handle.signature.position = shape.transform.position;
            handle.signature.velocity = v;
            shape.enabled = true;
            var flight = new OrdnanceFlight(handle, shape, (byte)owner, profile, warhead, v, destination);
            flight.load = load ?? WeaponRegistry.First(profile.kind);
            flights.Add(flight);
            BeginStep();
            if (profile.kind == OrdnanceKind.Missile) frame.events.Add(BattleEventKind.Launched, owner, flight.Position, flight.load);
            return flight;
        }

        internal OrdnanceFlight LaunchFree(int owner, FlightState carrier, Vector3 origin, Vector3 axis,
            OrdnanceProfile profile, Ammunition warhead, int hp, Round load)
        {
            var handle = new OrdnanceTarget(profile.kind, hp, 0, new Bounds(Vector3.zero, Vector3.one * 2));
            handle.signature.position = origin;
            handle.signature.forward = axis;
            handle.signature.velocity = LaunchVelocity(carrier, origin - carrier.position, axis, profile.ejectionSpeed);
            var shot = new OrdnanceFlight(handle, null, (byte)owner, profile, warhead, handle.signature.velocity, null) { load = load };
            flights.Add(shot);
            BeginStep();
            if (profile.kind == OrdnanceKind.Missile) frame.events.Add(BattleEventKind.Launched, owner, origin, load);
            return shot;
        }

        void MoveOrdnance()
        {
            foreach (var flight in flights)
                if (flight.target.Hp > 0) flight.Move();
        }

        void ResolveOrdnance()
        {
            // Guns get the first opportunity to intercept at this tick's poses.
            foreach (var f in flights)
            {
                if (f.target.Hp == 0) continue;
                var s = new Shell { type = f.load, p = f.Position, v = f.Velocity, owner = f.owner, ticks = (ushort)(f.InTube ? 0 : Math.Min(f.Age - 1, 4)) };
                if (!Sweep(ref s, f.previous, in f.warhead, f.shape, f.target)) f.target.Hp = 0;
                else if (f.guide != null && f.guide.Proximity(f.previous, f.Position, out var near))
                {
                    s.p = near;
                    Blast(s, f.warhead, null, f.shape, f.target);
                    f.target.Hp = 0;
                }
                else if (f.Age >= f.profile.lifeTicks) f.target.Hp = 0;
            }
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                var f = flights[i];
                if (f.target.Hp > 0) continue;
                if (f.shape) RemoveVolume(f.shape);
                f.target.signature.alive = false;
                f.Active = false;
                if (f.shape) f.shape.enabled = false;
                flights.RemoveAt(i);
            }
        }
    }
}
