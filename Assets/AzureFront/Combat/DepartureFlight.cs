using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Combat
{
    public sealed partial class OrdnanceFlight
    {
        internal Departure departure;
        Vector3 launchUp, inherited, course, origin;
        float rise, length, startDistance;
        internal Quaternion previousPose, pose;
        internal Vector3 JetDemand { get; private set; }
        internal PhysicsPoint Nose => PhysicsPoint.At(Position, Velocity, AngularVelocity,
            pose * Vector3.forward * departure.nose);
        internal PhysicsPoint Tail => PhysicsPoint.At(Position, Velocity, AngularVelocity,
            pose * Vector3.forward * departure.tail);
        float turnBudget;
        internal bool InTube => departure != null && Vector3.Dot(Position - origin -
            inherited * (Age * FireRange.Dt), launchUp) <= length && Age <= departure.ejectTicks;
        internal bool Exhaust => Age >= (departure?.Duration ?? 0) && Age < profile.motorTicks;

        internal void BeginDeparture(Vector3 up, Vector3 cue, Vector3 motion)
        {
            var data = WeaponRegistry.Data(load);
            departure = data.departure;
            length = data.length;
            origin = Position;
            launchUp = up;
            inherited = Velocity - up * profile.ejectionSpeed;
            // The center starts half a body below the hatch.
            rise = length * (departure.riseLengths + .5f);
            float seconds = departure.Duration * FireRange.Dt;
            Vector3 exit = origin + inherited * seconds + launchUp * rise;
            Vector3 lead = Preview(cue + motion * seconds, motion);
            startDistance = Mathf.Max(1, HorizontalRange(lead - exit));
            course = (ArcPoint(exit, lead) - exit).normalized;
            if (course.sqrMagnitude < .01f) course = Vector3.forward;
            previousPose = pose = Quaternion.LookRotation(up,
                Mathf.Abs(up.y) > .99f ? Vector3.forward : Vector3.up);
            target.signature.forward = up;
        }

        // Keep carrier drift through ignition. Fade the moving frame only under power.
        Vector3 CarrierDrift(int tick)
        {
            float phase = Mathf.Clamp01((tick - departure.Duration) / (float)departure.driftTicks);
            return inherited * (1 - Mathf.SmoothStep(0, 1, phase));
        }

        // A single simulated body. The nose station drives rotation and the center carries momentum.
        void StepLaunch()
        {
            const float dt = FireRange.Dt;
            Vector3 axis = pose * Vector3.forward;
            Vector3 before = Velocity;
            JetDemand = Vector3.zero;
            if (Age >= departure.ejectTicks)
            {
                float remaining = (departure.Duration - Age) * dt;
                Vector3 cue = guide.DepartureCue(this, remaining);
                Vector3 exit = Position + inherited * remaining;
                startDistance = Mathf.Max(1, HorizontalRange(cue - exit));
                Vector3 next = (ArcPoint(exit, cue) - exit).normalized;
                if (next.sqrMagnitude > .01f) course = next;

                var nose = Nose;
                Vector3 arm = nose.position - Position;
                Vector3 tangent = Vector3.ProjectOnPlane(course, axis).normalized;
                float angle = Vector3.Angle(axis, course) * Mathf.Deg2Rad;
                float response = departure.turnResponse / (departure.turnTicks * dt);
                Vector3 demand = tangent * (angle * response * departure.nose) - (nose.velocity - Velocity);
                float limit = departure.jetPower / guide.spec.mass;
                Vector3 push = Vector3.ClampMagnitude(demand * response, limit);
                JetDemand = push / limit;
                float inertia = length * length / 12;
                AngularVelocity += Vector3.Cross(arm, push) * (dt / inertia);
                float step = AngularVelocity.magnitude * dt;
                if (step > 0) axis = Quaternion.AngleAxis(step * Mathf.Rad2Deg, AngularVelocity.normalized) * axis;

                // Keep the launch assist independent of pitch damping and braking pulses.
                float impulse = Mathf.Min(departure.turnSpeed - turnBudget,
                    departure.turnSpeed / departure.turnTicks);
                turnBudget += impulse;
                center.velocity += course * impulse;
            }
            float seconds = departure.Duration * dt;
            float fall = 2 * (profile.ejectionSpeed * seconds - rise) / (seconds * seconds);
            center.velocity -= launchUp * (fall * dt);
            center.position += (before + Velocity) * (.5f * dt);
            Age++;
            target.signature.position = Position;
            target.signature.velocity = Velocity;
            target.signature.heat = Exhaust ? 1 : .12f;
            Face(axis);
        }

        // Preserve roll across vertical flight and interpolate the same pose for smoke and skin.
        void Face(Vector3 facing)
        {
            previousPose = pose;
            pose = Quaternion.FromToRotation(pose * Vector3.forward, facing) * pose;
            target.signature.forward = facing;
            if (shape) shape.transform.SetPositionAndRotation(Position, pose);
        }

        static float HorizontalRange(Vector3 delta) => new Vector2(delta.x, delta.z).magnitude;

        // The tangent of a shallow parabola converges to the unmodified optical lead.
        Vector3 RouteAim(Vector3 lead) => ArcPoint(Position, lead);

        Vector3 ArcPoint(Vector3 from, Vector3 lead)
        {
            float range = HorizontalRange(lead - from);
            lead.y += 4 * departure.arcFraction * range * Mathf.Clamp01(range / startDistance);
            return lead;
        }
    }
}
