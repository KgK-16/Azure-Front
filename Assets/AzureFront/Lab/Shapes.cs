using System.Collections.Generic;
using UnityEngine;

namespace AzureFront.Lab
{
    // Visual primitives must not add colliders.
    public sealed class Shapes
    {
        readonly Material source;
        internal Mesh cover;
        internal readonly Dictionary<string, Transform> stores = new();
        readonly Dictionary<(string, Finish), Material> palette = new();
        public enum Finish { Paint, Airframe, Naval, Glass, Metal, Rubber, Recess, Lamp }
        readonly Dictionary<PrimitiveType, Mesh> primitives = new();
        readonly Dictionary<string, Mesh> assemblies = new();
        readonly List<Object> owned = new();
        internal readonly List<Transform> airframe = new();

        public void Dispose()
        {
            foreach (var asset in owned) Object.Destroy(asset);
            foreach (var paint in palette.Values) Object.Destroy(paint);
        }

        internal Material CreateMaterial(Shader shader)
        {
            var material = new Material(shader);
            owned.Add(material);
            return material;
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

        internal Transform Visual(Transform parent, string name, string paint, Mesh mesh, Finish finish = Finish.Paint)
        {
            var obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(parent, false);
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            obj.GetComponent<Renderer>().sharedMaterial = Paint(paint, finish);
            return obj.transform;
        }

        public Shapes(Material source) { this.source = source; }

        public Material Paint(string hex, Finish finish = Finish.Paint)
        {
            if (palette.TryGetValue((hex, finish), out var saved)) return saved;
            ColorUtility.TryParseHtmlString("#" + hex, out Color colour);
            var paint = new Material(source) { name = hex, color = colour };
            // The same pigment can appear on paint, exposed hardware or glass.
            var (smoothness, metallic) = finish switch
            {
                Finish.Airframe => (.56f, 0f),
                Finish.Naval => (.40f, 0f),
                Finish.Glass => (.92f, 0f),
                Finish.Metal => (.63f, .9f),
                Finish.Rubber => (.16f, 0f),
                Finish.Recess => (.19f, 0f),
                _ => (.26f, 0f)
            };
            paint.SetFloat("_Smoothness", smoothness);
            paint.SetFloat("_Metallic", metallic);
            if (finish == Finish.Lamp)
            {
                paint.EnableKeyword("_EMISSION");
                paint.SetColor("_EmissionColor", colour.linear * 3);
            }
            palette.Add((hex, finish), paint);
            return paint;
        }

        public Transform Part(Transform parent, string name, Vector3 pos, Vector3 size,
            string paint, PrimitiveType type = PrimitiveType.Cube, Finish finish = Finish.Paint)
        {
            var part = Visual(parent, name, paint, Primitive(type), finish);
            part.localPosition = pos;
            part.localScale = size;
            return part;
        }

        public Transform Surface(Transform parent, string name, string color, List<Vector3> vertices, List<int> indices, Finish finish = Finish.Paint)
        {
            var m = new Mesh { name = name };
            m.SetVertices(vertices);
            m.SetTriangles(indices, 0);
            m.RecalculateNormals();
            owned.Add(m);
            return Visual(parent, name, color, m, finish);
        }
    }
}
