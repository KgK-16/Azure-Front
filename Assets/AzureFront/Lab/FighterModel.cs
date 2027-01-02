using System;
using System.Collections.Generic;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Lab
{
    // Batches are in aircraft meters, relative to their own hinge where applicable.
    internal sealed class FighterModel
    {
        readonly Mechanism layout;
        readonly int[] surfaces;
        readonly Transform[] substitutes;
#pragma warning disable CS0649
        [Serializable] sealed class Model { public Batch[] batches; }
        [Serializable]
        sealed class Batch
        {
            public string color, finish;
            public int joint, owner;
            public float[] xyz, normals, pivot, axis;
            public int[] indices;
        }

#pragma warning restore CS0649
        // Local extremities from the same batches used by both aircraft.
        internal readonly Vector3[] extremities = new Vector3[4];
        readonly Transform[] controls = new Transform[20];
        readonly Vector3[] axes = new Vector3[20];

        static Vector3 Read(float[] v, int n = 0) => new(v[n], v[n + 1], v[n + 2]);

        internal static void Validate(VehicleSpec vehicle)
        {
            var model = JsonUtility.FromJson<Model>(Resources.Load<TextAsset>(vehicle.model).text);
            if (model.batches == null || model.batches.Length == 0) throw new InvalidOperationException(vehicle.id + ": empty geometry");
            if (!vehicle.Aircraft) return;
            var joints = new HashSet<int>();
            var data = vehicle.Plane();
            foreach (var b in model.batches)
            {
                if (b.joint >= 20 || (b.owner >= 20 ? b.owner - 20 >= data.profile.stores.Length : b.owner >= data.stations.Length))
                    throw new InvalidOperationException(vehicle.id + ": invalid animation or damage binding " + b.owner);
                joints.Add(b.joint);
            }
            void Require(int index)
            {
                if (!joints.Contains(index)) throw new InvalidOperationException(vehicle.id + ": missing joint " + index);
            }
            var m = vehicle.mechanism;
            for (int i = 0; i < m.surfaces.Length; i++) Require(i);
            foreach (int i in m.propJoints) Require(i);
            foreach (int i in m.flapJoints) Require(i);
            foreach (int i in m.slatJoints) Require(i);
        }

        public FighterModel(Transform root, Shapes art, string resource, AircraftData data)
        {
            layout = data.vehicle.mechanism;
            surfaces = Array.ConvertAll(layout.surfaces, data.Index);
            Load(root, art, resource, controls, axes, members, extremities);
            for (int i = 0; i < controls.Length; i++) if (controls[i]) hinges[i] = controls[i].localPosition;
            for (int i = 0; i < 2; i++) lower[i] = controls[layout.lowerStart + i] ?? UnityEngine.Object.Instantiate(controls[i], root, false);
            Undercarriage(root, art, data.profile);
            // Baked stores represent the original load. Alternate kits need their own silhouette.
            if (members.Exists(item => item.owner >= 20))
            {
                substitutes = new Transform[data.profile.stores.Length];
                for (int i = 0; i < substitutes.Length; i++)
                {
                    substitutes[i] = art.Part(root, "Alternate load", data.profile.stores[i].position,
                        new Vector3(.26f, .26f, 2.4f), "9397A0");
                    substitutes[i].gameObject.SetActive(false);
                }
            }
        }

        // Older SP2 batches identify finishes by their original palette slots.
        static Shapes.Finish FinishFor(Batch b, bool naval)
        {
            if (Enum.TryParse<Shapes.Finish>(b.finish, out var finish)) return finish;
            return b.color switch
            {
                "20394D" => Shapes.Finish.Glass,
                "233542" or "15191D" or "090D14" => Shapes.Finish.Recess,
                "87999F" or "B6BEC2" => Shapes.Finish.Metal,
                _ => naval ? Shapes.Finish.Naval : Shapes.Finish.Airframe
            };
        }

        public static void Load(Transform root, Shapes art, string resource, Transform[] joints = null, Vector3[] directions = null, List<(Transform, int)> members = null, Vector3[] tips = null, bool cache = false, Combat.HardpointData[] deck = null)
        {
            if (cache && art.airframe.Count > 0)
            {
                foreach (var part in art.airframe) UnityEngine.Object.Instantiate(part, root, false);
                return;
            }
            var model = JsonUtility.FromJson<Model>(Resources.Load<TextAsset>(resource).text);
            foreach (var b in model.batches)
            {
                var vertices = new List<Vector3>(b.xyz.Length / 3);
                for (int i = 0; i < b.xyz.Length; i += 3) vertices.Add(Read(b.xyz, i));
                var faces = new List<int>(b.indices);
                if (deck != null) DeckHatches.Split(art, deck, b.color, vertices, faces);
                var mesh = art.Surface(root, b.joint < 0 ? "Airframe" : "Control " + b.joint,
                    b.color, vertices, faces, FinishFor(b, deck != null));
                if (b.normals != null && b.normals.Length == b.xyz.Length)
                {
                    var normals = new Vector3[vertices.Count];
                    for (int i = 0; i < normals.Length; i++) normals[i] = Read(b.normals, i * 3);
                    mesh.GetComponent<MeshFilter>().sharedMesh.normals = normals;
                }
                mesh.localPosition = Read(b.pivot);
                if (tips != null)
                    foreach (var vertex in vertices)
                    {
                        Vector3 point = vertex + mesh.localPosition;
                        if (point.x < tips[0].x) tips[0] = point;
                        if (point.x > tips[1].x) tips[1] = point;
                        if (point.z < tips[2].z) tips[2] = point;
                        if (point.z > tips[3].z) tips[3] = point;
                    }
                if (b.owner >= 0) members?.Add((mesh, b.owner));
                if (cache) art.airframe.Add(mesh);
                if (b.joint < 0) continue;
                // Several paint batches can share a single hinge.
                if (joints[b.joint])
                {
                    mesh.SetParent(joints[b.joint], false);
                    mesh.localPosition = Vector3.zero;
                    continue;
                }
                joints[b.joint] = mesh;
                directions[b.joint] = Read(b.axis).normalized;
            }
        }

        readonly List<(Transform mesh, int owner)> members = new();
        readonly Transform[] lower = new Transform[2], legs = new Transform[3], tires = new Transform[3];
        readonly Vector3[] hinges = new Vector3[20];
        Transform[] doors;
        readonly Transform[] braces = new Transform[3], sliders = new Transform[3], twins = new Transform[3];

        static void Rod(Transform rod, Vector3 start, Vector3 end, float diameter)
        {
            var line = end - start;
            rod.localPosition = (start + end) * .5f;
            rod.localRotation = Quaternion.FromToRotation(Vector3.up, line);
            rod.localScale = new Vector3(diameter, line.magnitude * .5f, diameter);
        }

        void Undercarriage(Transform root, Shapes art, FlightProfile profile)
        {
            doors = new Transform[profile.doors.Length];
            for (int i = 0; i < doors.Length; i++)
                doors[i] = controls[layout.doorStart + i] ?? art.Part(root, "Bay door", profile.doors[i].pos, new Vector3(.38f, .025f, 1.14f), "475563");
            for (int i = 0; i < 3; i++)
            {
                var leg = profile.legs[i];
                legs[i] = art.Part(root, "Oleo", leg.pivot, Vector3.one, "A0ACB5", PrimitiveType.Cylinder, Shapes.Finish.Metal);
                float halfWidth = leg.width > 0 ? leg.width * .5f : .1f;
                tires[i] = art.Part(root, "Wheel", leg.pivot, new Vector3(leg.radius * 2, halfWidth, leg.radius * 2), "20272E", PrimitiveType.Cylinder, Shapes.Finish.Rubber);
                if (leg.width > 0)
                {
                    braces[i] = art.Part(root, "Drag brace", leg.pivot, Vector3.one, "565656", PrimitiveType.Cylinder, Shapes.Finish.Metal);
                    sliders[i] = art.Part(root, "Piston", leg.pivot, Vector3.one, "C0C0C0", PrimitiveType.Cylinder, Shapes.Finish.Metal);
                    art.Part(tires[i], "Axle", Vector3.zero, new Vector3(.21f, 1.65f, .21f), "565656", PrimitiveType.Cylinder, Shapes.Finish.Metal);
                }
                art.Part(tires[i], "Hub", Vector3.zero, new Vector3(.54f, 1.04f, .54f), "89939B", PrimitiveType.Cylinder, Shapes.Finish.Metal);
                art.Part(tires[i], "Hub mark", new Vector3(.12f, 0, 0), new Vector3(.05f, 2.1f, .09f), "D5DBDF");
                if (leg.twin)
                {
                    twins[i] = UnityEngine.Object.Instantiate(tires[i], root, false);
                    twins[i].name = "Companion wheel";
                }
            }
        }

        public void Show(StationFlight solver)
        {
            var state = solver.state;
            var sys = solver.systems;
            foreach (var (mesh, owner) in members)
            {
                int index = owner - 20;
                bool gone = index >= 0 ? sys.released[index] || sys.racks[index].Load != sys.racks[index].initial : state[owner].detached;
                if (mesh.gameObject.activeSelf == gone) mesh.gameObject.SetActive(!gone);
            }

            if (substitutes != null)
                for (int i = 0; i < substitutes.Length; i++)
                {
                    bool show = !sys.released[i] && sys.racks[i].Load != sys.racks[i].initial;
                    if (substitutes[i].gameObject.activeSelf != show) substitutes[i].gameObject.SetActive(show);
                }
            for (int i = 0; i < surfaces.Length; i++)
            {
                float angle = state[surfaces[i]].deflection * layout.surfaceSign;
                if (i < 2)
                {
                    float split = layout.splitDegrees * sys.brake;
                    if (controls[layout.lowerStart + i])
                    {
                        lower[i].localRotation = Quaternion.AngleAxis(Mathf.Max(-layout.splitDegrees, angle - split), axes[i]);
                        controls[i].localRotation = Quaternion.AngleAxis(Mathf.Min(layout.splitDegrees, angle + split), axes[i]);
                        continue;
                    }
                    lower[i].localRotation = Quaternion.AngleAxis(Mathf.Min(layout.splitDegrees, angle + split), axes[i]);
                    lower[i].gameObject.SetActive(split > 0 && !state[surfaces[i]].detached);
                    angle = Mathf.Max(-layout.splitDegrees, angle - split);
                }
                controls[i].localRotation = Quaternion.AngleAxis(angle, axes[i]);
            }
            for (int j = 0; j < layout.propJoints.Length; j++)
            {
                int i = layout.propJoints[j];
                controls[i].Rotate(axes[i], Time.deltaTime * state[solver.engine].rpm * (j % 2 == 0 ? 6 : -6));
            }
            HighLift(layout.flapJoints, layout.flapDegrees, -.21f);
            HighLift(layout.slatJoints, layout.slatDegrees, .11f);
            void HighLift(int[] joints, float angle, float travel)
            {
                foreach (int i in joints)
                {
                    controls[i].localRotation = Quaternion.AngleAxis(angle * sys.flap, axes[i]);
                    controls[i].localPosition = hinges[i] + Vector3.forward * (travel * sys.flap);
                }
            }
            for (int i = 0; i < doors.Length; i++)
            {
                var door = sys.profile.doors[i];
                float side = door.pos.x < 0 ? -1 : 1;
                if (door.openAt > 0)
                {
                    // The export stores each door relative to its closed hinge.
                    float fraction = Mathf.Clamp01(sys.gear * layout.gearSeconds / (door.duration * door.openAt));
                    doors[i].localRotation = Quaternion.AngleAxis(door.angle * fraction, axes[layout.doorStart + i]);
                    continue;
                }
                float angle = 92 * side * Mathf.Clamp01(sys.gear * 6 * 5 / door.duration);
                doors[i].localRotation = Quaternion.Euler(0, 0, angle);
                if (controls[layout.doorStart + i]) continue;
                var edge = Vector3.right * (.19f * side);
                doors[i].localPosition = door.pos + edge - doors[i].localRotation * edge;
            }
            for (int i = 0; i < 3; i++)
            {
                var leg = sys.profile.legs[i];
                var w = sys.wheels[i];
                var tire = tires[i];
                var strut = legs[i];
                float travel = sys.LegTravel(i);
                tire.gameObject.SetActive(travel > 0);
                strut.gameObject.SetActive(travel > 0);
                tire.localPosition = leg.Position(travel) + Vector3.up * w.compression;
                var swivel = leg.Orientation(travel) * Quaternion.Euler(0, w.steer, 0);
                tire.localPosition += swivel * Vector3.right * leg.axle;
                tire.localRotation = swivel * Quaternion.AngleAxis(w.angle, Vector3.right) * Quaternion.Euler(0, 0, 90);
                if (twins[i])
                {
                    twins[i].gameObject.SetActive(travel > 0);
                    twins[i].localPosition = tire.localPosition - swivel * Vector3.right * (2 * leg.axle);
                    twins[i].localRotation = tire.localRotation;
                }
                var delta = tire.localPosition - leg.pivot - swivel * Vector3.right * leg.axle;
                if (braces[i])
                {
                    braces[i].gameObject.SetActive(travel > 0);
                    sliders[i].gameObject.SetActive(travel > 0);
                    var elbow = leg.pivot + delta * .56f;
                    Rod(braces[i], leg.pivot + Vector3.forward * .42f, elbow, .065f);
                    Rod(sliders[i], elbow, leg.pivot + delta, .085f);
                    delta *= .58f;
                }
                strut.localPosition = leg.pivot + delta * .5f;
                strut.localRotation = Quaternion.FromToRotation(Vector3.up, delta);
                strut.localScale = new Vector3(.115f, delta.magnitude * .5f, .115f);
            }
        }
    }
}
