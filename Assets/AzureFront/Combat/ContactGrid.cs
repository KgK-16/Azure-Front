using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Mathematics;
using UnityEngine;

namespace AzureFront.Combat
{
    // One registered body can have several independently damageable surfaces.
    // The grid only shortlists bodies. See Docs/Decisions/Projectiles.md.
    [BurstCompile]
    sealed class ContactGrid
    {
        sealed class Body
        {
            public readonly List<Collider> shapes = new(1);
            public float4 sphere;
            public uint visited;
        }

        struct Link
        {
            public int index, next;
        }

        const float Padding = 32f;
        readonly float scale;
        const int LargeSlots = 32768;
        int[] heads = new int[1024];
        bool sparse;
        Vector3 min, max;
        Link[] links = new Link[512];
        int used;
        uint query;
        readonly Dictionary<Transform, Body> roots = new();
        readonly List<Body> bodies = new();
        Body[] candidates = new Body[16];
        int count;
        public int SphereTests { get; private set; }
        public int SurfaceTests { get; private set; }

        public ContactGrid(float size)
        {
            if (!(size > 0)) throw new ArgumentOutOfRangeException(nameof(size));
            scale = 1f / size;
        }

        public void Add(Transform root, Collider shape)
        {
            if (!roots.TryGetValue(root, out var body))
            {
                roots.Add(root, body = new Body());
                bodies.Add(body);
            }
            body.shapes.Add(shape);
        }

        public void Remove(Transform root, Collider shape)
        {
            var body = roots[root];
            body.shapes.Remove(shape);
            if (body.shapes.Count != 0) return;
            roots.Remove(root);
            bodies.Remove(body);
        }

        int Cell(float x) => Mathf.FloorToInt(x * scale);
        int Slot(int x, int y, int z) =>
            unchecked((x * 73856093 ^ y * 19349663 ^ z * 83492791) & (heads.Length - 1));

        public void Rebuild()
        {
            // Small ranges fit a compact table. See Docs/HybridBench.md for the two workloads.
            sparse = bodies.Count <= 32;
            if (!sparse && heads.Length < LargeSlots) heads = new int[LargeSlots];
            else Array.Clear(heads, 0, heads.Length);
            used = SphereTests = SurfaceTests = 0;
            min = Vector3.positiveInfinity;
            max = Vector3.negativeInfinity;
            for (int i = 0; i < bodies.Count; i++)
            {
                var body = bodies[i];
                Bounds b = default;
                bool first = true;
                foreach (var shape in body.shapes)
                {
                    var bounds = shape.bounds;
                    if (bounds.size == Vector3.zero) continue;
                    if (first) { b = bounds; first = false; }
                    else b.Encapsulate(bounds);
                }
                if (first) continue;
                // World AABBs also cover rotating and offset modules. Allow for float rounding at map edges.
                float radius = b.extents.magnitude + 0.02f;
                body.sphere = new float4(b.center, radius * radius);
                Vector3 lo = b.min - Vector3.one * Padding, hi = b.max + Vector3.one * Padding;
                if (sparse)
                {
                    min = Vector3.Min(min, lo);
                    max = Vector3.Max(max, hi);
                }
                int x0 = Cell(lo.x), y0 = Cell(lo.y), z0 = Cell(lo.z);
                int x1 = Cell(hi.x), y1 = Cell(hi.y), z1 = Cell(hi.z);
                for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                        for (int z = z0; z <= z1; z++)
                        {
                            int slot = Slot(x, y, z);
                            if (++used == links.Length) Array.Resize(ref links, links.Length * 2);
                            links[used] = new Link { index = i, next = heads[slot] };
                            heads[slot] = used;
                        }
            }
        }

        // Hash aliases can add candidates. A query stamp prevents duplicate surface tests.
        int Head(Vector3 p) => heads[Slot(Cell(p.x), Cell(p.y), Cell(p.z))];

        void Collect(int head)
        {
            for (int j = head; j != 0; j = links[j].next)
            {
                var b = bodies[links[j].index];
                if (b.visited == query) continue;
                b.visited = query;
                if (count == candidates.Length) Array.Resize(ref candidates, count * 2);
                candidates[count++] = b;
            }
        }

        [BurstCompile(CompileSynchronously = true)]
        static int Four(in float4 a, in float4 b, in float4 c, in float4 d, in float3 start, in float3 path, float inverse)
        {
            float4 x = new float4(a.x, b.x, c.x, d.x) - start.x;
            float4 y = new float4(a.y, b.y, c.y, d.y) - start.y;
            float4 z = new float4(a.z, b.z, c.z, d.z) - start.z;
            float4 t = math.saturate((x * path.x + y * path.y + z * path.z) * inverse);
            x -= path.x * t; y -= path.y * t; z -= path.z * t;
            return math.bitmask(x * x + y * y + z * z <= new float4(a.w, b.w, c.w, d.w));
        }

        static bool Intersects(float4 sphere, float3 start, float3 path, float lengthSq)
        {
            float3 m = sphere.xyz - start;
            float excess = math.lengthsq(m) - sphere.w;
            if (excess <= 0) return true;
            float b = math.dot(m, path);
            if (b <= 0) return false;
            if (b >= lengthSq) return math.lengthsq(m - path) <= sphere.w;
            return excess * lengthSq <= b * b;
        }

        public bool Query(Vector3 from, Vector3 path)
        {
            if (used == 0) return false;
            float lenSq = path.sqrMagnitude;
            if (sparse && lenSq < Padding * Padding && (from.y < min.y || from.y > max.y || from.x < min.x ||
                from.x > max.x || from.z < min.z || from.z > max.z)) return false;
            int head = Head(from);
            if (lenSq < Padding * Padding)
            {
                if (head == 0) return false;
                if (links[head].next == 0)
                {
                    SphereTests++;
                    var body = bodies[links[head].index];
                    if (!Intersects(body.sphere, from, path, lenSq)) return false;
                    candidates[0] = body;
                    count = 1;
                    return true;
                }
            }
            return Filter(head, from, path, lenSq);
        }

        void BeginQuery()
        {
            count = 0;
            if (++query == 0)
            {
                foreach (var b in bodies) b.visited = 0;
                query = 1;
            }
        }

        // Every registered AABB already occupies a 32 m halo. Larger blasts visit extra cells.
        internal void Overlap(Vector3 center, float radius, List<Collider> output)
        {
            output.Clear();
            if (used == 0) return;
            BeginQuery();
            float extra = Mathf.Max(0, radius - Padding);
            int x1 = Cell(center.x + extra), y1 = Cell(center.y + extra), z1 = Cell(center.z + extra);
            for (int x = Cell(center.x - extra); x <= x1; x++)
                for (int y = Cell(center.y - extra); y <= y1; y++)
                    for (int z = Cell(center.z - extra); z <= z1; z++) Collect(heads[Slot(x, y, z)]);
            for (int i = 0; i < count; i++)
            {
                var body = candidates[i];
                float limit = radius + math.sqrt(body.sphere.w);
                if (math.lengthsq(body.sphere.xyz - (float3)center) > limit * limit) continue;
                output.AddRange(body.shapes);
            }
        }

        bool Filter(int head, Vector3 from, Vector3 path, float lenSq)
        {
            BeginQuery();
            Collect(head);
            if (lenSq >= Padding * Padding)
            {
                int pieces = 1 + (int)(Mathf.Sqrt(lenSq) / Padding);
                for (int i = 1; i < pieces; i++) Collect(Head(from + path * ((float)i / pieces)));
            }
            if (count == 0) return false;
            SphereTests += count;
            int n = 0, j = 0;
            float inverse = count >= 4 && lenSq > 0 ? 1f / lenSq : 0;
            float3 p = from, v = path;
            for (; j + 4 <= count; j += 4)
            {
                int mask = Four(candidates[j].sphere, candidates[j + 1].sphere, candidates[j + 2].sphere,
                    candidates[j + 3].sphere, p, v, inverse);
                for (int k = 0; k < 4; k++)
                    if ((mask & (1 << k)) != 0) candidates[n++] = candidates[j + k];
            }
            for (; j < count; j++)
            {
                if (Intersects(candidates[j].sphere, p, v, lenSq)) candidates[n++] = candidates[j];
            }
            count = n;
            return count != 0;
        }

        // Consume immediately after Query. Damage eligibility and nearest-hit ordering stay in FireRange.
        public int Cast(Ray ray, float distance, ref RaycastHit[] hits)
        {
            int n = 0;
            for (int i = 0; i < count; i++)
                foreach (var shape in candidates[i].shapes)
                {
                    SurfaceTests++;
                    if (!shape.Raycast(ray, out var hit, distance)) continue;
                    if (n == hits.Length) Array.Resize(ref hits, n * 2);
                    hits[n++] = hit;
                }
            return n;
        }
    }
}
