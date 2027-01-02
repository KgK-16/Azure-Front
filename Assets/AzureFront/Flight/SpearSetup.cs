using UnityEngine;

namespace AzureFront.Flight
{
    [CreateAssetMenu(menuName = "Azure Front/Airship setup")]
    public sealed class SpearSetup : ScriptableObject
    {
        [Header("Dimensions and flight / m, km/h")]
        public float length;
        public float cruiseKmh;
        public float ceiling;
        public MassProperties mass;

        [Header("Test rig / provisional")]
        [Min(1)] public float thrustNewton; // Per turbine.
        [Min(1)] public float chamberNewton; // Per chamber.
        [Min(1)] public float maximumKmh;
        public float AxialDrag => 4 * thrustNewton / Mathf.Pow(maximumKmh / 3.6f, 2);
        [Min(1)] public int engineHp;
        [Min(1)] public int hullHp;
        public float initialAltitude;
        public Vector3 rightAft;
        public Vector3 rightMid;
        public HoverMechanism mechanism;
        public float pivotRate => mechanism.pivotRate;
        public float hullClearance;
        public Vector3 fore;
        public Vector3 starboard;
        public Vector3 aft;
        public Vector3 port;
        public Vector2 crossSection;
        public Vector3 HullSize => new(crossSection.x, crossSection.y, length);
        public Vector3 HullCenter;
        public MountSettings main, defence;
        public Vector4[] deck;
        public GunMount Main => main.Create(deck);
        public GunMount Defence => defence.Create(deck);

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
                mounts = new[] { MountData(Main, 2), MountData(Defence, 1) }
            };
        }

        public void FitHull(BoxCollider box)
        {
            box.size = HullSize;
            box.center = HullCenter;
        }

        public HoverControl control;

        public Vector3 Mount(int i)
        {
            Vector3 p = (i % 2 == 0) ? rightAft : rightMid;
            if (i < 2) p.x = -p.x;
            return p;
        }

        public float YawLimit(int i) => Turbine.SideLimit(Mathf.Abs(Mount(i).x) - hullClearance);
    }
}
