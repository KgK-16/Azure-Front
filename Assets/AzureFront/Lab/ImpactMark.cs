using System.Collections.Generic;
using UnityEngine;

namespace AzureFront.Lab
{
    // One persistent wound per hull. Resolve the proxy contact against the visible skin once.
    internal sealed class ImpactMark
    {
        readonly Transform root;
        readonly Shapes art;
        readonly float radius;
        Transform patch;
        Vector3 local;
        bool pending, marked;
        static readonly List<MeshFilter> filters = new();
        static readonly List<Vector3> vertices = new();
        static readonly List<int> indices = new();

        internal ImpactMark(Transform root, Shapes art, float radius)
        {
            this.root = root;
            this.art = art;
            this.radius = radius;
        }

        internal void Hit(Vector3 point)
        {
            if (marked || pending) return;
            local = point;
            pending = true;
        }

        internal void Reset()
        {
            pending = marked = false;
            if (patch) patch.gameObject.SetActive(false);
        }

        internal void Present()
        {
            if (!pending) return;
            pending = false;
            float best = float.PositiveInfinity;
            Vector3 center = default, normal = default;
            Transform surface = null;
            root.GetComponentsInChildren(false, filters);
            foreach (var filter in filters)
            {
                if (!filter.name.StartsWith("Airframe", System.StringComparison.Ordinal)) continue;
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                var target = filter.transform.InverseTransformPoint(root.TransformPoint(local));
                if (mesh.bounds.SqrDistance(target) >= best) continue;
                mesh.GetVertices(vertices);
                mesh.GetTriangles(indices, 0);
                for (int i = 0; i < indices.Count; i += 3)
                {
                    Vector3 a = vertices[indices[i]], b = vertices[indices[i+1]], c = vertices[indices[i+2]];
                    var n = Vector3.Cross(b-a, c-a);
                    if (n.sqrMagnitude < 1e-12f) continue;
                    var p = target - n*(Vector3.Dot(target-a,n)/n.sqrMagnitude);
                    if (Outside(a,b,p,n) || Outside(b,c,p,n) || Outside(c,a,p,n))
                    {
                        Vector3 ab = Edge(a,b,target), bc = Edge(b,c,target), ca = Edge(c,a,target);
                        p = (ab-target).sqrMagnitude < (bc-target).sqrMagnitude ? ab : bc;
                        if ((ca-target).sqrMagnitude < (p-target).sqrMagnitude) p = ca;
                    }
                    float distance = (target-p).sqrMagnitude;
                    if (distance >= best) continue;
                    best = distance;
                    center = p;
                    normal = n.normalized;
                    surface = filter.transform;
                }
            }
            filters.Clear();
            if (!surface) return;
            if (!patch)
            {
                patch = new GameObject("Scorched plating").transform;
                art.Part(patch, "Backing", Vector3.zero, new Vector3(1.7f,.18f,1.32f),
                    "211E21", PrimitiveType.Sphere, Shapes.Finish.Recess);
                for (int i = 0; i < 5; i++)
                {
                    var turn = Quaternion.Euler(0, 72*i, 0);
                    var lip = art.Part(patch, "Torn lip", turn * new Vector3(.54f,.06f,0),
                        new Vector3(.23f,.06f,.33f + .06f*i), "55443C", PrimitiveType.Cube, Shapes.Finish.Metal);
                    lip.localRotation = turn * Quaternion.Euler(7*i,0,22);
                }
            }
            patch.SetParent(surface, false);
            patch.localPosition = center;
            patch.localRotation = Quaternion.FromToRotation(Vector3.up, normal);
            patch.localScale = Vector3.one * radius;
            patch.gameObject.SetActive(true);
            marked = true;
        }

        static bool Outside(Vector3 a, Vector3 b, Vector3 p, Vector3 n) =>
            Vector3.Dot(Vector3.Cross(b-a,p-a),n) < 0;
        static Vector3 Edge(Vector3 a, Vector3 b, Vector3 p) =>
            a + (b-a)*Mathf.Clamp01(Vector3.Dot(p-a,b-a)/(b-a).sqrMagnitude);
    }
}
