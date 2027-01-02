using UnityEngine;
using AzureFront.Flight;
using AzureFront.Sensors;

namespace AzureFront.Combat
{
    // Hull-local yaw about Y and negative elevation about X. See Docs/Decisions/Duel.md.
    public sealed class BallisticTurret
    {
        readonly GunMount mount;
        readonly bool defence;
        float flight, drop;
        public float HalfTraverse = 180, CenterYaw;
        public BallisticTurret(bool defence)
        {
            this.defence = defence;
            mount = defence ? GunMount.Defence : GunMount.Main;
        }
        public void Reset() => flight = drop = 0;

        public Vector2 Aim(in FlightState ship, Vector2 angles, int barrel, bool he,
            IDetectableTarget target, float dt, out bool aligned)
        {
            ref readonly var ammo = ref Ammunition.For(defence ? GunSet.Current.Small : he ? GunSet.Current.Alternate : GunSet.Current.Main);
            Vector3 arm = ship.rotation * mount.Muzzle(angles, barrel);
            Vector3 inherited = ship.velocity + Vector3.Cross(ship.angularVelocity, arm);
            Vector3 delta = target.Position - ship.position - arm;
            float gravity = ammo.gravity ? -Physics.gravity.y : 0;
            if (flight <= 0)
            {
                flight = delta.magnitude / ammo.speed;
                // Seed the drag corrections with the earliest positive vacuum intercept.
                Vector3 relative = target.Velocity - inherited;
                float closing = -Vector3.Dot(delta, relative);
                float disc = closing * closing + delta.sqrMagnitude * (ammo.speed * ammo.speed - relative.sqrMagnitude);
                if (disc >= 0 && closing + Mathf.Sqrt(disc) > .001f)
                    flight = delta.sqrMagnitude / (closing + Mathf.Sqrt(disc));
                drop = .5f * gravity * flight * flight;
            }
            Vector3 direction = default;
            float residual = 0;
            bool reachable = true;
            for (int pass = 0; pass < 4; pass++)
            {
                Vector3 lead = delta + target.Velocity * flight;
                Vector3 compensated = lead + Vector3.up * drop;
                float length = compensated.magnitude;
                Vector3 path = compensated / Mathf.Max(.001f, length);
                float along = Vector3.Dot(inherited, path);
                float speed = along + Mathf.Sqrt(Mathf.Max(0, ammo.speed * ammo.speed - inherited.sqrMagnitude + along * along));
                direction = (path * speed - inherited) / ammo.speed;
                float time = length / Mathf.Max(1, speed);
                float nextDrop = .5f * gravity * time * time;
                if (ammo.drag > 0)
                {
                    if (gravity == 0)
                        time = (Mathf.Exp(Mathf.Min(8, ammo.drag * length)) - 1) / (ammo.drag * Mathf.Max(1, speed));
                    else
                        DragCorrection(time, path.y, gravity, length, ammo.drag * length, out time, out nextDrop);
                }
                residual = Mathf.Abs(nextDrop - drop) + Mathf.Abs(time - flight) * target.Velocity.magnitude;
                reachable = time <= ammo.lifeTicks * FireRange.Dt && speed > 0;
                if (!reachable) { Reset(); break; }
                // On an inbound pass plain time substitution oscillates. Correct for range rate
                // but keep the residual measured against the actual (undamped) flight time.
                float radial = Vector3.Dot(target.Velocity, path);
                if (defence && radial < 0)
                {
                    float inverseSpeed = 1 / speed + ammo.drag * time;
                    flight += (time - flight) / (1 - radial * inverseSpeed);
                }
                else flight = time;
                drop = nextDrop;
            }
            Vector3 local = Quaternion.Inverse(ship.rotation) * direction;
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Asin(Mathf.Clamp(local.y, -1, 1)) * Mathf.Rad2Deg;
            float offset = Mathf.DeltaAngle(CenterYaw, yaw);
            bool limits = Mathf.Abs(offset) <= HalfTraverse && pitch >= mount.Floor(yaw) && pitch <= mount.Ceiling;
            if (HalfTraverse < 180)
            {
                float current = Mathf.DeltaAngle(CenterYaw, angles.x);
                float goal = Mathf.Clamp(offset, -HalfTraverse, HalfTraverse);
                yaw = CenterYaw + current + Mathf.Clamp(goal - current, -170, 170);
            }
            Vector3 aim = mount.Joint(yaw) + GunMount.Direction(new Vector2(yaw, pitch)) * 10000;
            Vector2 next = mount.Step(angles, aim, dt);
            Vector3 axis = GunMount.Direction(next);
            // The squared chord remains precise when the dot rounds to one.
            float tolerance = target is Track track ? Mathf.Clamp(track.Radius * .5f, .5f, 8) : 1;
            aligned = reachable && (!defence || flight < 2) && residual < tolerance && limits && Vector3.Dot(axis, local) > .999999f &&
                (axis - local).sqrMagnitude < 4e-8f;
            return next;
        }

        // Integrate inverse speed and drop over normalized horizontal distance.
        // Fixed Simpson weights, no trajectory objects or variable iteration count.
        static void DragCorrection(float vacuum, float vertical, float gravity, float length, float drag,
            out float time, out float drop)
        {
            const int strips = 12;
            float loss = 1, slope = 0, sum = 0, fall = 0;
            float g = gravity * vacuum * vacuum;
            float slopeScale = g / Mathf.Max(.001f, length);
            for (int i = 0; i <= strips; i++)
            {
                float w = i == 0 || i == strips ? 1 : (i & 1) == 0 ? 2 : 4;
                sum += w * loss;
                fall += w * (1 - i / (float)strips) * loss * loss;
                if (i == strips) break;
                float step = drag / strips;
                float mid = slope + .5f * slopeScale * loss * loss * (1 + step * .5f) / strips;
                float rate = step * Mathf.Sqrt(Mathf.Max(0, 1 + mid * (mid - 2 * vertical)));
                float ratio = Mathf.Exp(Mathf.Min(rate, 2));
                slope += slopeScale * loss * loss * ratio * (1 + rate * rate / 6) / strips;
                loss *= ratio;
            }
            time = vacuum * sum / (3 * strips);
            drop = g * fall / (3 * strips);
        }
    }
}
