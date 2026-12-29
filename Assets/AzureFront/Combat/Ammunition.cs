using UnityEngine;

namespace AzureFront.Combat
{
    public enum Round : byte { AP203, HE203, APDS20, ReferenceAP120, Heat, Active, SemiActive, Emitter, Camera, Glide, Bomb }
    public enum Result { None, Water, Penetrated, Blocked, Ricochet }
    public enum DragCurve { Main, CIWS, Cruise, Glide, None }

    public readonly struct Ammunition
    {
        public readonly int damage, penetration;
        // Drag fitted to Docs/Ballistics-reference.csv before the muzzle speeds changed.
        const float Drag203 = 0.00004538f, Drag20 = 0.00032466f;
        // Prototype flight profiles, independent of the warhead.
        const float DragCruise = 0.00023f, DragGlide = 0.00012f;
        internal static float Drag(DragCurve curve) => curve switch
        {
            DragCurve.Main => Drag203,
            DragCurve.CIWS => Drag20,
            DragCurve.Cruise => DragCruise,
            DragCurve.Glide => DragGlide,
            DragCurve.None => 0,
            _ => throw new System.ArgumentOutOfRangeException(nameof(curve))
        };
        public readonly float speed, blastRadius;
        public readonly DragCurve curve;
        public readonly bool gravity;
        public float drag => Drag(curve);
        public readonly ushort lifeTicks;
        internal Ammunition(int damage, int penetration, float speed, DragCurve curve, ushort lifeTicks, float blastRadius = 0, bool gravity = true)
        {
            this.damage = damage; this.penetration = penetration; this.speed = speed;
            this.curve = curve; this.blastRadius = blastRadius; this.gravity = gravity;
            this.lifeTicks = lifeTicks;
        }

        public static ref readonly Ammunition For(Round round) => ref Armament.Get(round).Payload;

        public static Ammunition Warhead(int damage, int penetration, float blastRadius = 0)
        {
            if (damage < 0 || penetration < 0 || blastRadius < 0) throw new System.ArgumentOutOfRangeException();
            return new Ammunition(damage, penetration, 0, DragCurve.None, 0, blastRadius);
        }

        public Result Resolve(int armour, Vector3 velocity, Vector3 normal)
        {
            // Measured from the normal, including exactly 70 degrees.
            float cosine = Mathf.Abs(Vector3.Dot(velocity.normalized, normal.normalized));
            if (cosine <= Mathf.Cos(70 * Mathf.Deg2Rad) + 0.000001f) return Result.Ricochet;
            return penetration >= armour ? Result.Penetrated : Result.Blocked;
        }
    }

    public static class Ballistics
    {
        const int Count = 42 * 256 * 4;
        const int Start = 111 << 23;
        const int Header = 6;
        static readonly float[] table = new float[Header + 4 * Count];
        static readonly float gravityStep;

        static Ballistics()
        {
            var data = Resources.Load<TextAsset>("FlightSteps");
            var bytes = data ? data.bytes : null;
            if (bytes == null || bytes.Length != table.Length * 4)
                throw new System.InvalidOperationException("Run Tools/BakeFlight.py before building.");
            System.Buffer.BlockCopy(bytes, 0, table, 0, table.Length * 4);
            gravityStep = table[1];
            if (table[0] != FireRange.Dt || Mathf.Abs(gravityStep - Physics.gravity.y * FireRange.Dt) > 1e-6f ||
               Physics.gravity.x != 0 || Physics.gravity.z != 0 ||
               table[2] != Ammunition.Drag(DragCurve.Main) || table[3] != Ammunition.Drag(DragCurve.CIWS) ||
               table[4] != Ammunition.Drag(DragCurve.Cruise) || table[5] != Ammunition.Drag(DragCurve.Glide))
                throw new System.InvalidOperationException("Stale flight data. Run Tools/BakeFlight.py.");
        }

        internal static void WarmUp() { }

        public static void Advance(ref Vector3 p, ref Vector3 v, Round type)
        {
            ref readonly var profile = ref Ammunition.For(type);
            Advance(ref p, ref v, in profile);
        }

        internal static void Advance(ref Vector3 p, ref Vector3 v, in Ammunition profile)
        {
            float g = profile.gravity ? gravityStep : 0;
            float y = v.y + g * 0.5f;
            Weights(profile.curve, v.x * v.x + y * y + v.z * v.z, out float k, out float response);
            Apply(ref p, ref v, -k * v.x, g * response - k * v.y, -k * v.z);
        }

        public static void Advance(ref Vector3 p, ref Vector3 v, DragCurve curve, bool gravity, Vector3 acceleration, float density = 1)
        {
            Vector3 impulse = acceleration * FireRange.Dt;
            if (gravity) impulse.y += gravityStep;
            Weights(curve, (v + impulse * 0.5f).sqrMagnitude * density * density, out float k, out float response);
            Vector3 change = impulse * response - v * k;
            Apply(ref p, ref v, change.x, change.y, change.z);
        }

        // Exponent and upper mantissa select a baked interval. See Docs/Decisions/Projectiles.md.
        static void Weights(DragCurve curve, float sq, out float k, out float response)
        {
            if (curve == DragCurve.None) { k = 0; response = 1; return; }
            int bin = (System.BitConverter.SingleToInt32Bits(sq) - Start) >> 15;
            if (bin < 0) bin = 0;
            if (bin >= Count / 4) { bin = Count / 4 - 1; sq = 67108864f; }
            int i = Header + (int)curve * Count + (bin << 2);
            k = table[i] * sq + table[i + 1];
            response = table[i + 2] * sq + table[i + 3];
        }

        static void Apply(ref Vector3 p, ref Vector3 v, float dx, float dy, float dz)
        {
            p.x += (v.x + dx * 0.5f) * FireRange.Dt;
            p.y += (v.y + dy * 0.5f) * FireRange.Dt;
            p.z += (v.z + dz * 0.5f) * FireRange.Dt;
            v.x += dx;
            v.y += dy;
            v.z += dz;
        }

        // Previous integrator for comparison tests only.
        public static void Reference(ref Vector3 position, ref Vector3 velocity, float seconds, Vector3 gravity, float drag)
        {
            float dt = seconds * 0.5f;
            float scale = 1 - drag * velocity.magnitude * dt;
            float x = velocity.x * scale + gravity.x * dt;
            float y = velocity.y * scale + gravity.y * dt;
            float z = velocity.z * scale + gravity.z * dt;
            float k = drag * Mathf.Sqrt(x * x + y * y + z * z);
            float dx = (gravity.x - k * x) * seconds;
            float dy = (gravity.y - k * y) * seconds;
            float dz = (gravity.z - k * z) * seconds;
            position.x += (velocity.x + dx * 0.5f) * seconds;
            position.y += (velocity.y + dy * 0.5f) * seconds;
            position.z += (velocity.z + dz * 0.5f) * seconds;
            velocity.x += dx;
            velocity.y += dy;
            velocity.z += dz;
        }
    }
}
