using UnityEngine;

namespace AzureFront.Flight
{
    [System.Serializable]
    public sealed class MountSettings
    {
        public Vector3 axis;
        public float offset, length, radius, yaw, pitch, ceiling, spacing;
        internal GunMount Create(Vector4[] deck) => new(axis, offset, length, radius, yaw, pitch, ceiling, spacing, deck);
    }

    // Hull-local angles in degrees, X yaw and Y elevation.
    public readonly struct GunMount
    {
        public readonly Vector3 Axis;
        public readonly float Offset, Length, Radius, YawRate, ElevationRate, Ceiling;
        public readonly float spacing;
        readonly Vector4[] deck;
        public static GunMount Main => VehicleRegistry.Default(false).Ship().Main;
        public static GunMount Defence => VehicleRegistry.Default(false).Ship().Defence;
        public static float HalfSpacing => Main.spacing;
        public static float SightRadius(float length) => 0.65f * length;

        internal GunMount(Vector3 axis, float offset, float length, float radius, float yaw, float pitch, float max, float spacing, Vector4[] deck)
        {
            Axis = axis; Offset = offset; Length = length; Radius = radius;
            this.spacing = spacing; this.deck = deck;
            YawRate = yaw; ElevationRate = pitch; Ceiling = max;
        }

        // Deck and superstructure proxies also work on a headless host.
        static Bounds Slab(float halfWidth, float back, float front, float height) =>
            new(new Vector3(0, height / 2, (back + front) / 2), new Vector3(2 * halfWidth, height, front - back));

        static bool Clip(float origin, float direction, float lo, float hi, ref float near, ref float far)
        {
            if (Mathf.Abs(direction) < 0.00001f) return origin >= lo && origin <= hi;
            float a = (lo - origin) / direction, b = (hi - origin) / direction;
            near = Mathf.Max(near, Mathf.Min(a, b));
            far = Mathf.Min(far, Mathf.Max(a, b));
            return near <= far;
        }

        public float Floor(float yaw)
        {
            if (spacing > 0)
                return Mathf.Max(BarrelFloor(yaw, -spacing), BarrelFloor(yaw, spacing));
            return BarrelFloor(yaw, 0);
        }

        float BarrelFloor(float yaw, float lateral)
        {
            Vector3 flat = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 pivot = Axis + Offset * flat + Vector3.Cross(Vector3.up, flat) * lateral;
            float floor = -90;
            foreach (var slab in deck)
            {
                var box = Slab(slab.x, slab.y, slab.z, slab.w);
                float near = 0, far = Length;
                Vector3 lo = box.min - Vector3.one * Radius, hi = box.max + Vector3.one * Radius;
                if (!Clip(pivot.x, flat.x, lo.x, hi.x, ref near, ref far) ||
                    !Clip(pivot.z, flat.z, lo.z, hi.z, ref near, ref far)) continue;
                float height = hi.y - pivot.y;
                float limit;
                if (height >= 0)
                {
                    // Either clear the lip or keep the muzzle short of it.
                    limit = Mathf.Min(Mathf.Atan2(height, near), Mathf.Acos(Mathf.Clamp01(near / Length)));
                }
                else
                {
                    if (near * near + height * height >= Length * Length) continue;
                    limit = Mathf.Min(Mathf.Atan2(height, far), Mathf.Asin(height / Length));
                }
                floor = Mathf.Max(floor, limit * Mathf.Rad2Deg);
            }
            return floor;
        }

        public Vector3 Joint(float yaw) => Axis + Quaternion.Euler(0, yaw, 0) * Vector3.forward * Offset;
        public Vector3 Muzzle(Vector2 angles, int barrel) =>
            Joint(angles.x) + Direction(angles) * Length +
            Quaternion.Euler(0, angles.x, 0) * Vector3.right * (barrel == 2 ? 0 : barrel == 0 ? -spacing : spacing);
        public static Vector3 Direction(Vector2 angles) =>
            Quaternion.Euler(-angles.y, angles.x, 0) * Vector3.forward;

        public Vector2 Step(Vector2 current, Vector3 target, float dt)
        {
            Vector3 v = target - Axis;
            float yaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(v.y, Mathf.Sqrt(v.x * v.x + v.z * v.z) - Offset) * Mathf.Rad2Deg;
            float next = Mathf.MoveTowardsAngle(current.x, yaw, YawRate * dt);
            float floor = Floor(next);
            // Raise the barrel before traversing an obstacle, respecting both slew limits.
            if (floor > current.y + ElevationRate * dt || floor > Ceiling)
            {
                next = current.x;
                floor = Mathf.Max(floor, Floor(next));
            }
            float elevation = Mathf.MoveTowards(current.y, Mathf.Min(Ceiling, Mathf.Max(pitch, floor)), ElevationRate * dt);
            return new Vector2(Mathf.DeltaAngle(0, next), elevation);
        }
    }
}
