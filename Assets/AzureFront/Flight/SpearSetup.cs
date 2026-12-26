using UnityEngine;

namespace AzureFront.Flight
{
    [CreateAssetMenu(menuName = "Azure Front/Spear setup")]
    public sealed class SpearSetup : ScriptableObject
    {
        [Header("Dimensions and flight / m, km/h")]
        public float length = 110;
        public float cruiseKmh = 200;
        public float ceiling = 3000;
        public MassProperties mass = new(4000000);

        [Header("Test rig / provisional")]
        [Min(1)] public float thrustNewton = 2516363; // Per turbine.
        [Min(1)] public float chamberNewton = 42000000; // Per chamber.
        [Min(0)] public float axialDrag = 2771.91f; // N / (m/s)²
        [Min(1)] public int engineHp = 100;
        [Min(1)] public int hullHp = 1500;
        public float initialAltitude = 210;
        public Vector3 rightAft = new(13.5f, -1.0f, -22.5f);
        public Vector3 rightMid = new(12.9f, -6, -0.5f);
        public float pivotRate = 2f;
        public float hullClearance = 8.8f;
        public float chamberArm = 34; // Fore and aft offsets from the center, in meters.

        [Header("Flight assist / provisional")]
        public float throttleRate = 0.30f; // Full-scale fraction per second.
        public float climbRate = 15;        // Altitude setpoint change, m/s.
        public float turnRate = 9;          // Heading setpoint change, deg/s.
        public float bankAngle = 18;        // Degrees.
        public float gyroAcceleration = 1.1f; // deg/s²

        public Vector3 Mount(int i)
        {
            Vector3 p = (i % 2 == 0) ? rightAft : rightMid;
            if (i < 2) p.x = -p.x;
            return p;
        }

        public float YawLimit(int i) => Turbine.SideLimit(Mathf.Abs(Mount(i).x) - hullClearance);
    }
}
