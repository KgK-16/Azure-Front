using System.Collections.Generic;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Lab
{
    // World-aligned patches follow the ship's position only.
    public sealed class NavigationSphere : System.IDisposable
    {
        readonly float radius;
        readonly GameObject globe;
        readonly Mesh mesh = new() { name = "HUD sphere" };
        readonly Material material;
        readonly Texture2D texture;
        readonly List<Vector3> vertices = new(2048);
        readonly List<Vector2> uv = new(2048);
        readonly List<int> indices = new(8192);
        int belt, beltFaces;
        float scale;

        public NavigationSphere(float length, HudStyle style)
        {
            radius = GunMount.SightRadius(length);
            globe = new GameObject("Navigation sphere", typeof(MeshFilter), typeof(MeshRenderer));
            texture = CompassInk.Make();
            material = new Material(Resources.Load<Shader>("AzureFrontCompass")) { mainTexture = texture };
            globe.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = globe.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.allowOcclusionWhenDynamic = false;
            mesh.MarkDynamic();
            Style(style);
        }

        public void Style(HudStyle style)
        {
            material.SetColor("_Ink", style.Ink);
            if (scale == style.Scale) return;
            scale = style.Scale;
            vertices.Clear();
            indices.Clear();
            uv.Clear();
            for (int i = 0; i < 12; i++)
            {
                int start = vertices.Count;
                for (int y = 0; y <= 2; y++)
                    for (int x = 0; x <= 30; x++)
                    {
                        // Scale the digit patch about its bearing. Keep the 5-degree ticks fixed.
                        int offset = 15 - x;
                        float longitude = 30 * i + (Mathf.Abs(offset) <= 3 ? offset * scale : offset);
                        float lat = (y - 1) * scale * 2.5f * Mathf.Deg2Rad;
                        vertices.Add(radius * (Bearing(longitude) * Mathf.Cos(lat) + Vector3.up * Mathf.Sin(lat)));
                        uv.Add(CompassInk.UV(i, x / 30f, y / 2f));
                    }
                Connect(start, 30, 2);
            }
            belt = vertices.Count;
            beltFaces = indices.Count;
        }

        public static Vector3 Bearing(float angle) => Quaternion.Euler(0, angle, 0) * Vector3.forward;
        public static Vector3 Surface(Vector3 origin, float r, Vector3 direction) => origin + r * direction.normalized;

        // Use the far intersection, allowing for the off-center mount.
        public static Vector3 Exit(Vector3 offset, Vector3 direction, float r)
        {
            float dot = Vector3.Dot(offset, direction);
            float length = Mathf.Sqrt(Mathf.Max(0, dot * dot + r * r - offset.sqrMagnitude)) - dot;
            return offset + direction * length;
        }

        void Connect(int start, int width, int height)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int a = start + y * (width + 1) + x, b = a + width + 1;
                    indices.Add(a); indices.Add(b); indices.Add(b + 1);
                    indices.Add(a); indices.Add(b + 1); indices.Add(a + 1);
                }
        }

        void Mark(Vector3 d, int tile)
        {
            d.Normalize();
            Vector3 right = Vector3.Cross(d, Vector3.up);
            if (right.sqrMagnitude < 0.00001f) right = Vector3.left;
            else right.Normalize();
            Vector3 up = Vector3.Cross(right, d);
            int start = vertices.Count;
            const int n = 6;
            for (int y = 0; y <= n; y++)
                for (int x = 0; x <= n; x++)
                {
                    float u = (float)x / n, v = (float)y / n;
                    Vector3 point = d + 0.155f * scale * ((u - 0.5f) * right + (v - 0.5f) * up);
                    vertices.Add(Surface(Vector3.zero, radius, point));
                    uv.Add(CompassInk.UV(tile, u, v));
                }
            Connect(start, n, n);
        }

        public void Draw(Transform ship, SpearModel model, FlightState state, bool visible)
        {
            if (globe.activeSelf != visible) globe.SetActive(visible);
            if (!visible) return;
            globe.transform.position = ship.position;
            vertices.RemoveRange(belt, vertices.Count - belt);
            uv.RemoveRange(belt, uv.Count - belt);
            indices.RemoveRange(beltFaces, indices.Count - beltFaces);
            Mark(ship.forward, CompassInk.Nose);
            Mark(Bearing(state.heading), CompassInk.Course);
            if (state.velocity.sqrMagnitude > 0.01f) Mark(state.velocity, CompassInk.Speed);
            Mark(Exit(model.MainBarrel.position - ship.position, model.MainBarrel.up, radius), CompassInk.Main);
            Mark(Exit(model.DefenceBarrel.position - ship.position, model.DefenceBarrel.up, radius), CompassInk.Defence);
            mesh.Clear();
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(indices, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * radius * 2);
        }

        public void Dispose()
        {
            Object.Destroy(globe); Object.Destroy(mesh);
            Object.Destroy(material); Object.Destroy(texture);
        }
    }
}
