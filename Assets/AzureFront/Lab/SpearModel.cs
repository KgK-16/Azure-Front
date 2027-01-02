using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Lab
{
    // The exported S-70 excludes the moving weapons and turbine assemblies.
    public sealed class SpearModel
    {
        const string Hull = "596E7B", Dark = "233542", Steel = "87999F", Red = "AA4039";
        internal readonly DeckHatches hatches;
        readonly Shapes art;
        readonly Transform root;
        readonly ImpactMark scar;
        readonly Transform[] covers = new Transform[4];
        int run;
        readonly Renderer[] exhausts = new Renderer[4];
        readonly Transform[] plumes = new Transform[4];
        readonly Transform[] pivots = new Transform[4];
        public Transform MainBarrel { get; private set; }
        public Transform DefenceBarrel { get; private set; }
        Transform mainBase, mainJoint, defenceBase, defenceJoint;

        public SpearModel(Transform root, Shapes art, SpearSetup setup, VehicleSpec vehicle)
        {
            this.root = root;
            this.art = art;
            scar = new ImpactMark(root, art, 2.2f);
            FighterModel.Load(root, art, vehicle.model, cache: true, deck: vehicle.hardpoints);
            hatches = new DeckHatches(root, art, vehicle.hardpoints);
            Deck(setup);
            for (int i = 0; i < 4; i++) Engine(i, setup);
        }

        void Deck(SpearSetup setup)
        {
            mainBase = Pivot(root, "Main traverse", setup.Main.Axis);
            art.Part(mainBase, "Twin 203 mm", new Vector3(0, -.35f, 0), new Vector3(6.4f, 2.55f, 7.4f), Hull);
            art.Part(mainBase, "Face", new Vector3(0, -.2f, 3.55f), new Vector3(5.1f, 1.9f, 1.4f), Steel);
            art.Part(mainBase, "Sight", new Vector3(-1.1f, 1.48f, -2.5f), new Vector3(1.5f, 1.15f, 1.5f), Dark);
            mainJoint = Pivot(mainBase, "Elevation", Vector3.forward * setup.Main.Offset);
            MainBarrel = Pivot(mainJoint, "Common sight", Vector3.zero);
            MainBarrel.localRotation = Quaternion.Euler(90, 0, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                var axis = Pivot(mainJoint, "203 mm", Vector3.right * (side * setup.Main.spacing));
                Barrel(axis, setup.Main);
                art.Part(axis, "Mantlet", Vector3.forward * 1.35f, new Vector3(1.4f, 1.55f, 1.4f), Steel, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90, 0, 0);
                art.Part(axis, "Muzzle ring", Vector3.forward * (setup.Main.Length - 0.36f), new Vector3(0.95f, 0.35f, 0.95f), Steel, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90, 0, 0);
            }
            defenceBase = Pivot(root, "CIWS traverse", setup.Defence.Axis);
            art.Part(defenceBase, "CIWS", Vector3.zero, new Vector3(3.4f, 2.2f, 4.4f), Hull);
            art.Part(defenceBase, "CIWS sight", new Vector3(0, 1.25f, -1.4f), new Vector3(2.9f, 0.53f, 2.8f), Steel).localRotation = Quaternion.Euler(-22, 0, 0);
            defenceJoint = Pivot(defenceBase, "Elevation", Vector3.forward * setup.Defence.Offset);
            DefenceBarrel = Pivot(defenceJoint, "20 mm Gatling", Vector3.zero);
            DefenceBarrel.localRotation = Quaternion.Euler(90, 0, 0);
            float length = setup.Defence.Length;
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


        internal void SyncRun(int id)
        {
            if (id == run) return;
            scar.Reset();
            run = id;
        }

        internal void HullHit(Vector3 point) => scar.Hit(point);

        void EngineLoss(int i, bool lost)
        {
            if (lost && !covers[i])
            {
                // Leave the nacelle volume in place behind the damaged outlet.
                var plate = art.Part(pivots[i], "Burned diffuser", Vector3.back * 9.28f,
                    new Vector3(3.18f,.09f,3.18f), "191B20", PrimitiveType.Cylinder, Shapes.Finish.Recess);
                plate.localRotation = Quaternion.Euler(90,0,0);
                covers[i] = plate;
                for (int j = 0; j < 4; j++)
                {
                    var bar = art.Part(plate, "Broken vane", new Vector3(0,-1.2f,0),
                        new Vector3(.79f,.38f,.06f), "644535");
                    bar.localRotation = Quaternion.Euler(0, j*43, 0);
                }
            }
            if (covers[i] && covers[i].gameObject.activeSelf != lost) covers[i].gameObject.SetActive(lost);
        }

        public void Hide()
        {
            rotor = 0;
        }

        public void Show(FlightState state, bool fired)
        {
            SyncRun(state.run);
            if (state.hullHp <= 0) scar.Hit(Vector3.up * 3);
            scar.Present();
            if (fired) rotor = Time.time + 0.04f;
            if (Time.time < rotor) DefenceBarrel.Rotate(0, 3000 * Time.deltaTime, 0);
            mainBase.localRotation = Quaternion.Euler(0, state.mainGun.x, 0);
            mainJoint.localRotation = Quaternion.Euler(-state.mainGun.y, 0, 0);
            defenceBase.localRotation = Quaternion.Euler(0, state.defenceGun.x, 0);
            defenceJoint.localRotation = Quaternion.Euler(-state.defenceGun.y, 0, 0);
            for (int i = 0; i < 4; i++)
            {
                bool lost = state.engineHp[i] <= 0 || state.hullHp <= 0;
                EngineLoss(i, lost);
                float p = lost ? 0 : Mathf.Clamp01(state.enginePower[i]);
                if (plumes[i].gameObject.activeSelf != (p > 0)) plumes[i].gameObject.SetActive(p > 0);
                pivots[i].localRotation = Turbine.Rotation(state.tilt[i], state.swivel[i]);
                string paint = lost ? "110F14" : p > 0 ? "FF624A" : Red;
                if (exhaustPaint[i] != paint) exhausts[i].sharedMaterial = art.Paint(exhaustPaint[i] = paint);
                plumes[i].localScale = new Vector3(2.4f, 2.4f, 12) * p;
            }
        }
    }
}
