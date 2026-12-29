using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Lab
{
    // The exported S-70 excludes the moving weapons and turbine assemblies.
    public sealed class SpearModel
    {
        const string Hull = "596E7B", Dark = "233542", Steel = "87999F", Red = "AA4039";
        readonly Shapes art;
        readonly Transform root;
        readonly Renderer[] exhausts = new Renderer[4];
        readonly Transform[] plumes = new Transform[4];
        readonly Transform[] pivots = new Transform[4];
        public Transform MainBarrel { get; private set; }
        public Transform DefenceBarrel { get; private set; }
        Transform mainBase, mainJoint, defenceBase, defenceJoint;

        public SpearModel(Transform root, Shapes art, SpearSetup setup)
        {
            this.root = root;
            this.art = art;
            FighterModel.Load(root, art, "S70");
            Deck();
            for (int i = 0; i < 4; i++) Engine(i, setup);
        }

        void Deck()
        {
            mainBase = Pivot(root, "Main traverse", GunMount.Main.Axis);
            art.Part(mainBase, "Twin 203 mm", new Vector3(0, -.35f, 0), new Vector3(6.4f, 2.55f, 7.4f), Hull);
            art.Part(mainBase, "Face", new Vector3(0, -.2f, 3.55f), new Vector3(5.1f, 1.9f, 1.4f), Steel);
            art.Part(mainBase, "Sight", new Vector3(-1.1f, 1.48f, -2.5f), new Vector3(1.5f, 1.15f, 1.5f), Dark);
            mainJoint = Pivot(mainBase, "Elevation", Vector3.forward * GunMount.Main.Offset);
            MainBarrel = Pivot(mainJoint, "Common sight", Vector3.zero);
            MainBarrel.localRotation = Quaternion.Euler(90, 0, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                var axis = Pivot(mainJoint, "203 mm", Vector3.right * (side * GunMount.HalfSpacing));
                Barrel(axis, GunMount.Main);
                art.Part(axis, "Mantlet", Vector3.forward * 1.35f, new Vector3(1.4f, 1.55f, 1.4f), Steel, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90, 0, 0);
                art.Part(axis, "Muzzle ring", Vector3.forward * (GunMount.Main.Length - 0.36f), new Vector3(0.95f, 0.35f, 0.95f), Steel, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90, 0, 0);
            }
            defenceBase = Pivot(root, "CIWS traverse", GunMount.Defence.Axis);
            art.Part(defenceBase, "CIWS", Vector3.zero, new Vector3(3.4f, 2.2f, 4.4f), Hull);
            art.Part(defenceBase, "CIWS sight", new Vector3(0, 1.25f, -1.4f), new Vector3(2.9f, 0.53f, 2.8f), Steel).localRotation = Quaternion.Euler(-22, 0, 0);
            defenceJoint = Pivot(defenceBase, "Elevation", Vector3.forward * GunMount.Defence.Offset);
            DefenceBarrel = Pivot(defenceJoint, "20 mm Gatling", Vector3.zero);
            DefenceBarrel.localRotation = Quaternion.Euler(90, 0, 0);
            float length = GunMount.Defence.Length;
            art.Cylinders(DefenceBarrel, "Tubes", Dark, 6, i =>
                Matrix4x4.TRS(Quaternion.Euler(0, 60 * i, 0) * Vector3.right * .215f + Vector3.up * (length / 2),
                    Quaternion.identity, new Vector3(.165f, length / 2, .165f)));
            art.Cylinders(DefenceBarrel, "Bands", Steel, 3, i =>
                Matrix4x4.TRS(Vector3.up * (i == 0 ? .9f : i == 1 ? length * .6f : length - .44f),
                    Quaternion.identity, new Vector3(.69f, .16f, .69f)));
        }

        static Transform Pivot(Transform parent, string name, Vector3 position)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = position;
            return joint;
        }

        Transform Barrel(Transform joint, GunMount gun)
        {
            var barrel = art.Part(joint, "Barrel", Vector3.forward * (gun.Length / 2),
                new Vector3(gun.Radius * 2, gun.Length / 2, gun.Radius * 2), Dark, PrimitiveType.Cylinder);
            barrel.localRotation = Quaternion.Euler(90, 0, 0);
            return barrel;
        }

        void Engine(int index, SpearSetup setup)
        {
            var frame = new GameObject("Engine " + (index + 1)).transform;
            pivots[index] = frame;
            frame.SetParent(root, false);
            frame.localPosition = setup.Mount(index);
            frame.localRotation = Quaternion.identity;
            art.Part(root, "Pivot", frame.localPosition, new Vector3(2.2f, 1.6f, 2.2f), Steel,
                PrimitiveType.Cylinder).localEulerAngles = Vector3.forward * 90;
            void Ring(string name, float z, float diameter, float depth, string color)
            {
                var piece = art.Part(frame, name, Vector3.forward * z, new Vector3(diameter, depth * 0.5f, diameter), color, PrimitiveType.Cylinder);
                piece.localEulerAngles = new Vector3(90, 0, 0);
            }
            Ring("Nacelle", -2.95f, 3.4f, 11.9f, Hull);
            static Matrix4x4 Pose(float z, float diameter, float depth) =>
                Matrix4x4.TRS(Vector3.forward * z, Quaternion.Euler(90, 0, 0), new Vector3(diameter, depth * .5f, diameter));
            art.Cylinders(frame, "Collar and lip", Steel, 2, i => i == 0 ? Pose(-7.7f, 3.5f, .6f) : Pose(2.85f, 3.42f, .65f));
            art.Cylinders(frame, "Outlet and intake", Dark, 2, i => i == 0 ? Pose(-8.65f, 3.25f, 1.1f) : Pose(3.18f, 2.89f, .12f));
            Ring("Hub", 3.2f, 1, .42f, "465B6A");
            Ring("Exhaust", -9.2f, 2.65f, .1f, Red);
            exhausts[index] = frame.GetChild(frame.childCount - 1).GetComponent<Renderer>();
            plumes[index] = art.Part(frame, "Thrust", Vector3.back * 9, Vector3.one, "FF846A", PrimitiveType.Sphere);
        }

        readonly string[] exhaustPaint = new string[4];
        float rotor;


        public void Hide()
        {
            rotor = 0;
        }

        public void Show(FlightState state, bool fired)
        {
            if (fired) rotor = Time.time + 0.04f;
            if (Time.time < rotor) DefenceBarrel.Rotate(0, 3000 * Time.deltaTime, 0);
            mainBase.localRotation = Quaternion.Euler(0, state.mainGun.x, 0);
            mainJoint.localRotation = Quaternion.Euler(-state.mainGun.y, 0, 0);
            defenceBase.localRotation = Quaternion.Euler(0, state.defenceGun.x, 0);
            defenceJoint.localRotation = Quaternion.Euler(-state.defenceGun.y, 0, 0);
            for (int i = 0; i < 4; i++)
            {
                float p = state.enginePower[i];
                pivots[i].localRotation = Turbine.Rotation(state.tilt[i], state.swivel[i]);
                string paint = state.engineHp[i] == 0 ? "110F14" : p > 0 ? "FF624A" : Red;
                if (exhaustPaint[i] != paint) exhausts[i].sharedMaterial = art.Paint(exhaustPaint[i] = paint);
                plumes[i].localScale = new Vector3(2.4f, 2.4f, 12) * p;
            }
        }
    }
}
