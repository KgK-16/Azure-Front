using UnityEngine;

namespace AzureFront.Flight
{
    [CreateAssetMenu(menuName = "Azure Front/Spear setup")]
    public sealed class SpearSetup : ScriptableObject
    {
        [Header("Dimensions and flight / m, km/h")]
        public float length = 98.15004f;
        public float cruiseKmh = 200;
        public float ceiling = 3000;
        public MassProperties mass = new(4000000);

        [Header("Test rig / provisional")]
        [Min(1)] public float thrustNewton = 1838507.44f; // Per turbine.
        [Min(1)] public float chamberNewton = 21000000; // Per chamber.
        [Min(1)] public float maximumKmh = 275;
        public float AxialDrag => 4 * thrustNewton / Mathf.Pow(maximumKmh / 3.6f, 2);
        [Min(1)] public int engineHp = 100;
        [Min(1)] public int hullHp = 9000;
        public float initialAltitude = 210;
        // S-70 XML coordinates relative to part 108. See Docs/Decisions/Flight.md.
        public Vector3 rightAft = new(9.43452f, .78492f, -11.928162f);
        public Vector3 rightMid = new(9.136148f, -2.792319f, 8.298384f);
        public float pivotRate = 2f;
        public float hullClearance = 6.8f;
        public Vector3 fore = new(0, 3.148438f, 20.635978f);
        public Vector3 starboard = new(3.2188f, 3.148438f, -2.726562f);
        public Vector3 aft = new(0, 3.148438f, -22.564042f);
        public Vector3 port = new(-3.2188f, 3.148438f, -2.726562f);
        public Vector3 HullSize => new(13.6f, 10, length);
        public Vector3 HullCenter => new(0, 1, 5.98285f);

        public UnitDef Definition(int armour = 4, float signature = 1)
        {
            var modules = new ModuleDef[5];
            modules[0] = new ModuleDef("Hull", ModuleKind.Hull, hullHp, armour, new Bounds(HullCenter, HullSize));
            for (int i = 0; i < 4; i++)
                modules[i + 1] = new ModuleDef("Turbine " + (i + 1), ModuleKind.Engine, engineHp, 1,
                    new Bounds(Mount(i) + Turbine.Center, Turbine.Size), 0);
            static MountDef MountData(GunMount mount, int barrels) => new MountDef
            {
                axis = mount.Axis,
                barrels = barrels,
                yawRate = mount.YawRate,
                pitchRate = mount.ElevationRate,
                ceiling = mount.Ceiling
            };
            return new UnitDef
            {
                kind = UnitClass.Airship,
                motion = MotionKind.Hover,
                massKg = mass.kilograms,
                modules = modules,
                signature = signature,
                mounts = new[] { MountData(GunMount.Main, 2), MountData(GunMount.Defence, 1) }
            };
        }

        public void FitHull(BoxCollider box)
        {
            box.size = HullSize;
            box.center = HullCenter;
        }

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
