using System.Collections.Generic;
using UnityEngine;

namespace AirFront.Lab
{
    // Только визуальные формы. Для физики у корпуса один отдельный коллайдер.
    public sealed class Shapes
    {
        readonly Material source;
        readonly Dictionary<string, Material> palette = new();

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
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            var col = obj.GetComponent<Collider>();
            col.enabled = false;
            Object.Destroy(col);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = pos;
            obj.transform.localScale = size;
            obj.GetComponent<Renderer>().sharedMaterial = Paint(paint);
            return obj.transform;
        }

        public Transform Surface(Transform parent, string name, string color, List<Vector3> vertices, List<int> indices)
        {
            var m = new Mesh { name = name };
            m.SetVertices(vertices);
            m.SetTriangles(indices, 0);
            m.RecalculateNormals();
            var obj = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(parent, false);
            obj.GetComponent<MeshFilter>().sharedMesh = m;
            obj.GetComponent<Renderer>().sharedMaterial = Paint(color);
            return obj.transform;
        }
    }
}
