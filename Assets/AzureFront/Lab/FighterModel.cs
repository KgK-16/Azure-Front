using System;
using System.Collections.Generic;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Lab
{
    // Batches are in aircraft meters, relative to their own hinge where applicable.
    internal sealed class FighterModel
    {
        public const string Recon = "XFA Recon";
        public const string Name = "XFA Seablade 6.1";
#pragma warning disable CS0649
        [Serializable] sealed class Model { public Batch[] batches; }
        [Serializable]
        sealed class Batch
        {
            public string color;
            public int joint, owner;
            public float[] xyz, pivot, axis;
            public int[] indices;
        }

#pragma warning restore CS0649
        // Local extremities from the same batches used by both aircraft.
        internal readonly Vector3[] extremities = new Vector3[4];
        readonly Transform[] controls = new Transform[11];
        readonly Vector3[] axes = new Vector3[11];

        static Vector3 Read(float[] v, int n = 0) => new(v[n], v[n + 1], v[n + 2]);

        public FighterModel(Transform root, Shapes art, string resource, FlightProfile profile)
        {
            Load(root, art, resource, controls, axes, members, extremities);
            for (int i = 0; i < controls.Length; i++) if (controls[i]) hinges[i] = controls[i].localPosition;
            for (int i = 0; i < 2; i++) lower[i] = UnityEngine.Object.Instantiate(controls[i], root, false);
            Undercarriage(root, art, profile);
        }

        public static void Load(Transform root, Shapes art, string resource, Transform[] joints = null, Vector3[] directions = null, List<(Transform, int)> members = null, Vector3[] tips = null)
        {
            if (resource == "S70" && art.airframe.Count > 0)
            {
                foreach (var part in art.airframe) UnityEngine.Object.Instantiate(part, root, false);
                return;
            }
            var model = JsonUtility.FromJson<Model>(Resources.Load<TextAsset>(resource).text);
            foreach (var b in model.batches)
            {
                var vertices = new List<Vector3>(b.xyz.Length / 3);
                for (int i = 0; i < b.xyz.Length; i += 3) vertices.Add(Read(b.xyz, i));
                var mesh = art.Surface(root, b.joint < 0 ? "Airframe" : "Control " + b.joint,
                    b.color, vertices, new List<int>(b.indices));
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
                if (resource == "S70") art.airframe.Add(mesh);
                if (b.color == "20394D") art.Paint(b.color).SetFloat("_Smoothness", .92f);
                if (b.joint < 0) continue;
                joints[b.joint] = mesh;
                directions[b.joint] = Read(b.axis).normalized;
            }
        }

        readonly List<(Transform mesh, int owner)> members = new();
        readonly Transform[] lower = new Transform[2], legs = new Transform[3], tires = new Transform[3];
        readonly Vector3[] hinges = new Vector3[11];
        Transform[] doors;

        void Undercarriage(Transform root, Shapes art, FlightProfile profile)
        {
            doors = new Transform[profile.doors.Length];
            for (int i = 0; i < doors.Length; i++)
                doors[i] = art.Part(root, "Bay door", profile.doors[i].pos, new Vector3(.38f, .025f, 1.14f), "475563");
            for (int i = 0; i < 3; i++)
            {
                var leg = profile.legs[i];
                legs[i] = art.Part(root, "Oleo", leg.pivot, Vector3.one, "A0ACB5", PrimitiveType.Cylinder);
                tires[i] = art.Part(root, "Wheel", leg.pivot, new Vector3(leg.radius * 2, .1f, leg.radius * 2), "20272E", PrimitiveType.Cylinder);
                art.Part(tires[i], "Hub", Vector3.zero, new Vector3(.54f, 1.04f, .54f), "89939B", PrimitiveType.Cylinder);
                art.Part(tires[i], "Hub mark", new Vector3(.12f, 0, 0), new Vector3(.05f, 2.1f, .09f), "D5DBDF");
            }
        }

        public void Show(StationFlight solver)
        {
            var state = solver.state;
            var sys = solver.systems;
            foreach (var (mesh, owner) in members)
            {
                bool gone = owner >= 20 ? sys.released[owner - 20] : state[owner].detached;
                if (mesh.gameObject.activeSelf == gone) mesh.gameObject.SetActive(!gone);
            }
            bool propeller = sys.profile.prop;
            for (int i = 0; i < (propeller ? 5 : 6); i++)
            {
                float angle = state[i].deflection;
                if (i < 2)
                {
                    float split = 80 * sys.brake;
                    lower[i].localRotation = Quaternion.AngleAxis(Mathf.Min(80, angle + split), axes[i]);
                    lower[i].gameObject.SetActive(split > 0 && !state[i].detached);
                    angle = Mathf.Max(-80, angle - split);
                }
                controls[i].localRotation = Quaternion.AngleAxis(angle, axes[i]);
            }
            if (propeller)
            {
                float step = Time.deltaTime * state[5].rpm * 6;
                controls[5].Rotate(axes[5], step);
                controls[6].Rotate(axes[6], -step);
            }
            else for (int i = 7; i <= 10; i++)
                {
                    controls[i].localRotation = Quaternion.AngleAxis((i < 9 ? 30 : -45) * sys.flap, axes[i]);
                    controls[i].localPosition = hinges[i] + sys.flap * (i < 9 ? Vector3.back * .21f : Vector3.forward * .11f);
                }
            for (int i = 0; i < doors.Length; i++)
            {
                var door = sys.profile.doors[i];
                float side = door.pos.x < 0 ? -1 : 1;
                float angle = 92 * side * Mathf.Clamp01(sys.gear * 6 * 5 / door.duration);
                doors[i].localRotation = Quaternion.Euler(0, 0, angle);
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
                tire.localRotation = Quaternion.Euler(0, w.steer, 0) * Quaternion.AngleAxis(w.angle, Vector3.right) * Quaternion.Euler(0, 0, 90);
                var delta = tire.localPosition - leg.pivot;
                strut.localPosition = leg.pivot + delta * .5f;
                strut.localRotation = Quaternion.FromToRotation(Vector3.up, delta);
                strut.localScale = new Vector3(.115f, delta.magnitude * .5f, .115f);
            }
        }
    }
}
