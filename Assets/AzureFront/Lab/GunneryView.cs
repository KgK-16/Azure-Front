using System.Collections.Generic;
using AzureFront.Combat;
using UnityEngine;

namespace AzureFront.Lab
{
    // Presentation only. The host resolves impacts and damage.
    internal sealed class GunneryView : System.IDisposable
    {
        readonly Camera camera;
        readonly List<Vector3> vertices = new(8192);
        readonly List<Vector2> coords = new(8192);
        readonly List<Color> colors = new(8192);
        readonly List<int> indices = new(8192);
        readonly Mesh mesh = new() { name = "Shot effects" };
        readonly Material mat = new(Resources.Load<Shader>("AzureFrontTracer"));

        public GunneryView(Camera camera)
        {
            this.camera = camera;
            mesh.MarkDynamic();
        }

        void Glow(Vector3 center, Vector3 x, Vector3 y, Color color, bool solid = false)
        {
            int v = vertices.Count;
            vertices.Add(center - x - y); vertices.Add(center + x - y);
            vertices.Add(center + x + y); vertices.Add(center - x + y);
            float u = solid ? 4 : 0;
            coords.Add(new(u-1, -1)); coords.Add(new(u+1, -1)); coords.Add(new(u+1, 1)); coords.Add(new(u-1, 1));
            for (int i = 0; i < 4; i++) colors.Add(color);
            indices.Add(v); indices.Add(v + 1); indices.Add(v + 2);
            indices.Add(v); indices.Add(v + 2); indices.Add(v + 3);
        }

        // Short-lived visual fragments share the shot mesh and never enter physics.
        struct Fragment
        {
            public Vector3 start, velocity;
            public float born, radius;
        }
        readonly Fragment[] fragments = new Fragment[64];
        int cursor;
        float fragmentsUntil;

        internal void Scatter(Vector3 point, Vector3 velocity, float scale)
        {
            if (!camera || !camera.isActiveAndEnabled || (camera.transform.position - point).sqrMagnitude > 1500 * 1500) return;
            fragmentsUntil = Time.time + .95f;
            for (int i = 0; i < 7; i++)
            {
                float angle = cursor * 2.4f;
                fragments[cursor] = new Fragment {
                    start = point, born = Time.time, radius = scale * (.055f + i * .013f),
                    velocity = velocity + new Vector3(Mathf.Cos(angle), .35f + .12f*i, Mathf.Sin(angle)) * (5 + i)
                };
                cursor = (cursor + 1) % fragments.Length;
            }
        }

        internal void ClearFragments()
        {
            fragmentsUntil = 0;
            System.Array.Clear(fragments, 0, fragments.Length);
        }

        void Debris(Vector3 right, Vector3 up)
        {
            for (int i = 0; i < fragments.Length; i++)
            {
                ref var f = ref fragments[i];
                if (f.radius == 0) continue;
                float age = Time.time - f.born;
                if (age >= .95f) { f.radius = 0; continue; }
                float t = age * 12 + f.radius * 31;
                Vector3 p = f.start + age * (f.velocity + Vector3.down * (4.905f * age));
                float a = Mathf.Cos(t) * f.radius, b = Mathf.Sin(t) * f.radius;
                Glow(p, right*a + up*b, (up*a - right*b)*.46f, new Color(.13f,.12f,.1f,Mathf.Clamp01((.95f-age)*4)), true);
            }
        }

        CombatFrame drawn;
        int drawnStep;
        float snapshotTime;

        public void Draw(CombatFrame frame, int local, bool hidden, int step)
        {
            // The client receives alternating two and three tick intervals.
            bool newSnapshot = drawn != frame || drawnStep != step;
            if (local > 0 && newSnapshot) snapshotTime = Time.fixedTime;
            drawn = frame;
            drawnStep = step;
            if (hidden) { drawn = null; return; }
            if (frame.traces.Count == 0 && Time.time >= fragmentsUntil) return;
            float lag = local > 0 ? Mathf.Clamp(2.5f - (Time.time - snapshotTime) / Time.fixedDeltaTime, 0, 2.5f) :
                Mathf.Clamp01(1 - (Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            var eye = camera.transform;
            var position = eye.position;
            vertices.Clear(); colors.Clear(); indices.Clear(); coords.Clear();
            Vector3 right = eye.right, up = eye.up, forward = eye.forward;
            if (Time.time < fragmentsUntil) Debris(right, up);
            // Maintain a small screen footprint without turning distant tracers into walls.
            float pixel = 2 * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) / Mathf.Max(1, camera.pixelHeight);
            foreach (var fx in frame.traces)
            {
                Vector3 p = fx.a;
                float size = fx.size;
                Color orange = new(1, 0.21f, 0.012f, 1);
                if (fx.kind <= TraceKind.CIWS || fx.kind == TraceKind.Ricochet)
                {
                    orange.a = size;
                    float depth = Mathf.Max(0, Vector3.Dot(p - position, forward));
                    float width = Mathf.Clamp(depth * pixel * .85f, fx.kind == TraceKind.CIWS ? .045f : .12f, 3f);
                    Vector3 path = fx.b - p;
                    p -= path * lag;
                    Vector3 side = Vector3.Cross(forward, path).normalized;
                    if (side.sqrMagnitude == 0) side = right;
                    Glow(p + path * 0.5f, path * 0.59f, side * width, orange);
                    Glow(p + path, right * width * 1.6f, up * width * 1.6f, new Color(1, 0.66f, 0.13f, size));
                    continue;
                }
                if (fx.kind == TraceKind.Flash) p += fx.b * size;
                if (fx.kind == TraceKind.Water)
                {
                    // Separate a low spreading spray skirt from the vertical column.
                    var spray = new Color(.76f, .91f, 1, Mathf.Min(.9f, size * 2));
                    Glow(p + up * size, right * 5 * size, up * 1.5f * size, spray);
                    Glow(p + Vector3.up * 4 * size, right * 2 * size, Vector3.up * 5 * size, spray);
                    continue;
                }
                if (fx.kind == TraceKind.Blast)
                {
                    float radius = fx.b.y * (1 - size * size * 0.7f);
                    for (int i = 0; i < 13; i++)
                    {
                        float a = i * 2.4f;
                        Vector3 offset = (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius * (i / 19f);
                        Glow(p + offset, right * radius * 0.59f, up * radius * 0.59f, new Color(1, 0.085f, 0.003f, size));
                    }
                }
                float r = size * (fx.kind == TraceKind.Flash ? 2.6f : fx.kind == TraceKind.Impact ? 3.2f : 6);
                Glow(p, right * r, up * r, orange);
                Glow(p, right * r * 2, up * r * 0.18f, new Color(1, 0.68f, 0.19f));
            }
            mesh.Clear();
            if (vertices.Count == 0) return;
            if (vertices.Count > 65535 && mesh.indexFormat != UnityEngine.Rendering.IndexFormat.UInt32) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0, coords);
            mesh.SetTriangles(indices, 0);
            Graphics.DrawMesh(mesh, Matrix4x4.identity, mat, 0, camera, 0, null,
                UnityEngine.Rendering.ShadowCastingMode.Off, false);
        }

        public void Dispose()
        {
            Object.Destroy(mesh); Object.Destroy(mat);
        }
    }
}
