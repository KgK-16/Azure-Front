using System.Collections.Generic;
using UnityEngine;

namespace AzureFront.Lab
{
    // Visual primitives must not add colliders.
    public sealed class Shapes
    {
        readonly Material source;
        readonly Dictionary<string, Material> palette = new();
        readonly Dictionary<PrimitiveType, Mesh> primitives = new();
        readonly Dictionary<string, Mesh> assemblies = new();
        readonly List<Mesh> owned = new();
        internal readonly List<Transform> airframe = new();

        public void Dispose()
        {
            foreach (var mesh in owned) Object.Destroy(mesh);
            foreach (var paint in palette.Values) Object.Destroy(paint);
        }

        Mesh Primitive(PrimitiveType type)
        {
            if (primitives.TryGetValue(type, out var mesh)) return mesh;
            var sample = GameObject.CreatePrimitive(type);
            sample.SetActive(false);
            mesh = sample.GetComponent<MeshFilter>().sharedMesh;
            primitives.Add(type, mesh);
            Object.Destroy(sample);
            return mesh;
        }

        internal void Cylinders(Transform parent, string name, string paint, int count,
            System.Func<int, Matrix4x4> transform)
        {
            if (!assemblies.TryGetValue(name, out var mesh))
            {
                var pieces = new CombineInstance[count];
                for (int i = 0; i < count; i++)
                    pieces[i] = new CombineInstance { mesh = Primitive(PrimitiveType.Cylinder), transform = transform(i) };
                mesh = new Mesh { name = name };
                mesh.CombineMeshes(pieces);
                assemblies.Add(name, mesh);
                owned.Add(mesh);
            }
            Visual(parent, name, paint, mesh);
        }

        Transform Visual(Transform parent, string name, string paint, Mesh mesh)
        {
            var obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(parent, false);
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            obj.GetComponent<Renderer>().sharedMaterial = Paint(paint);
            return obj.transform;
        }

        public Shapes(Material source) { this.source = source; }

        public Material Paint(string hex)
        {
            if (palette.TryGetValue(hex, out var saved)) return saved;
            ColorUtility.TryParseHtmlString("#" + hex, out Color colour);
            var paint = new Material(source) { name = hex, color = colour };
            paint.SetFloat("_Smoothness", 0.26f);
            palette.Add(hex, paint);
            return paint;
        }

        public Transform Part(Transform parent, string name, Vector3 pos, Vector3 size,
            string paint, PrimitiveType type = PrimitiveType.Cube)
        {
            var part = Visual(parent, name, paint, Primitive(type));
            part.localPosition = pos;
            part.localScale = size;
            return part;
        }

        public Transform Surface(Transform parent, string name, string color, List<Vector3> vertices, List<int> indices)
        {
            var m = new Mesh { name = name };
            m.SetVertices(vertices);
            m.SetTriangles(indices, 0);
            m.RecalculateNormals();
            owned.Add(m);
            return Visual(parent, name, color, m);
        }
    }
}
