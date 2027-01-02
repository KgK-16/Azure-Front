using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AzureFront
{
    // One resident mesh per tile. See Docs/Decisions/FjordTerrain.md.
    sealed class FjordSurface : IDisposable
    {
        const int Block = 256, Side = Block + 1;
        readonly int stride;
        readonly float step, width;
        static readonly float[] ranges = { 3800, 10300, 26800, 0 };
        readonly FjordMap map;
        readonly List<Tile> tiles = new(256);
        readonly List<Vector3> vertices = new(Side * Side);
        readonly List<Vector2> morph = new(Side * Side);
        readonly List<int> indices = new(6 * Block * Block);
        readonly int[] lookup = new int[Side * Side];
        byte[] heights;
        byte[] ranks;
        int offset, level;
        bool first = true;

        sealed class Tile
        {
            public byte[] heights, ranks;
            public int offset, level;
            public Mesh mesh;
            public Vector3 center;
        }

        public FjordSurface(FjordMap map)
        {
            this.map = map;
            bool tiled = map.Terrain is IslandTerrain;
            stride = tiled ? IslandTerrain.Side : FjordMap.N;
            step = tiled ? IslandTerrain.Step : 20;
            width = Block * step;
        }

        public System.Collections.IEnumerator Prepare(Action<float> progress)
        {
            var islands = map.Terrain as IslandTerrain;
            int edge = map.Terrain.GridSide * 16;
            float radius = edge * step * .5f;
            var parent = new GameObject(map.Definition.label + " relief").transform;
            parent.SetParent(map.transform, false);
            for (int z = 0; z < edge; z += Block)
                for (int x = 0; x < edge; x += Block)
                {
                    var cell = islands?.At(x / IslandTerrain.Edge, z / IslandTerrain.Edge);
                    if (islands != null && cell == null) continue;
                    bool land = false;
                    for (int dz = 0; dz < Block && !land; dz += 16)
                        for (int dx = 0; dx < Block; dx += 16)
                        {
                            int u = (x + dx) >> 4, v = (z + dz) >> 4;
                            if ((islands?.LandPeak(u,v) ?? map.Terrain.BlockPeak(u,v)) >= 1)
                            { land = true; break; }
                        }
                    if (!land) continue;
                    var go = new GameObject($"Relief {x / Block} {z / Block}", typeof(MeshFilter), typeof(MeshRenderer));
                    var center = new Vector3(x * step - radius + width / 2, 0, z * step - radius + width / 2);
                    go.transform.SetParent(parent, false);
                    go.transform.position = center;
                    var t = new Tile
                    {
                        heights = cell?.heights ?? map.Samples, ranks = cell?.ranks ?? map.Ranks,
                        offset = z % (stride-1) * stride + x % (stride-1),
                        center = center, mesh = new Mesh { name = go.name }
                    };
                    Build(t, 3);
                    go.GetComponent<MeshFilter>().sharedMesh = t.mesh;
                    var renderer = go.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = map.SurfaceMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                    tiles.Add(t);
                    // Spread initial coarse mesh creation over the loading screen.
                    if (islands != null && tiles.Count % 20 == 0)
                    {
                        progress?.Invoke(.80f + .19f * z / edge);
                        yield return null;
                    }
                }
        }

        Vector3 lastEye;
        float lastZoom;
        bool settled;

        internal void Select(Camera camera)
        {
            Vector3 eye = camera.transform.position;
            float zoom = Mathf.Clamp(Mathf.Abs(camera.projectionMatrix.m11) * .57735f, .7f, 2f);
            // Orientation alone cannot change distance-based LOD or forest coverage.
            if (settled && lastEye.Equals(eye) && lastZoom == zoom) return;
            lastEye = eye;
            lastZoom = zoom;
            map.CullForest(eye);
            // Keep the two most urgent changes in a single traversal. No per-frame sorting.
            (Tile tile, int lod, float score) best = default, second = default;
            float dy = Mathf.Max(0, eye.y - 2400);
            float invZoom = 1 / zoom;
            foreach (var tile in tiles)
            {
                Vector3 delta = eye - tile.center;
                float dx = Mathf.Max(0, Mathf.Abs(delta.x) - width / 2);
                float dz = Mathf.Max(0, Mathf.Abs(delta.z) - width / 2);
                float d = Mathf.Sqrt(dx * dx + dz * dz + dy * dy) * invZoom;
                int wanted = 0;
                while (wanted < 3 && d > ranges[wanted] + (tile.level <= wanted ? 480 : 180)) wanted++;
                if (wanted == tile.level) continue;
                if (first)
                {
                    Build(tile, wanted);
                    continue;
                }
                float score = wanted < tile.level ? 2 + 1 / (1 + d * .001f) : d / 1000000f;
                if (score > best.score)
                {
                    second = best;
                    best = (tile, wanted, score);
                }
                else if (score > second.score) second = (tile, wanted, score);
            }
            if (best.tile != null) Build(best.tile, best.lod);
            if (second.tile != null) Build(second.tile, second.lod);
            settled = best.tile == null;
            first = false;
        }

        void Build(Tile tile, int lod)
        {
            heights = tile.heights;
            ranks = tile.ranks;
            offset = tile.offset;
            level = tile.level = lod;
            Array.Clear(lookup, 0, lookup.Length);
            vertices.Clear();
            indices.Clear();
            morph.Clear();
            const int end = Side * Side - 1;
            Point(0); Point(end); Point(Block); Point(Block * Side);
            Split(0, end, Block);
            Split(end, 0, Block * Side);
            Mesh mesh = tile.mesh;
            mesh.Clear();
            mesh.indexFormat = vertices.Count > 65534 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, morph);
            mesh.SetTriangles(indices, 0, false);
            mesh.RecalculateBounds();
        }

        int Global(int i) => offset + i / Side * stride + i % Side;

        void Point(int i, int a = -1, int b = -1)
        {
            if (lookup[i] != 0) return;
            int at = Global(i);
            float h = Mathf.Max(-6, (heights[at * 2] | heights[at * 2 + 1] << 8) * (5000f / 65535) - 1000);
            float parent = h;
            if (a >= 0 && ranks[at] == level + 1)
                parent = (morph[lookup[a] - 1].x + morph[lookup[b] - 1].x) * .5f;
            vertices.Add(new Vector3(i % Side * step - width / 2, h, i / Side * step - width / 2));
            morph.Add(new Vector2(parent, ranges[level]));
            lookup[i] = vertices.Count;
        }

        void Split(int a, int b, int c)
        {
            if (((a % Side ^ b % Side) & 1) == 0 && ((a / Side ^ b / Side) & 1) == 0)
            {
                int mid = (a + b) / 2;
                if (ranks[Global(mid)] > level)
                {
                    Point(mid, a, b);
                    Split(c, a, mid);
                    Split(b, c, mid);
                    return;
                }
            }
            indices.Add(lookup[a] - 1);
            indices.Add(lookup[b] - 1);
            indices.Add(lookup[c] - 1);
        }

        public void Dispose()
        {
            foreach (var tile in tiles) UnityEngine.Object.Destroy(tile.mesh);
        }
    }
}
