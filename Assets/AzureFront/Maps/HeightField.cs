using System;
using UnityEngine;

namespace AzureFront
{
    // One authoritative height grid for physics, routing and visibility.
    public sealed class HeightField : ITerrain, IDisposable
    {
        readonly byte[] samples;
        Terrain land;
        TerrainData data;
        public RenderTexture HeightTexture => data.heightmapTexture;
        const int N = MapDefinition.GridSamples;
        public int CollisionMask => 1 << 30;
        public int GridSide => 256;
        public float CellSize => 320;
        public bool Raycast(Ray ray, out RaycastHit hit, float distance) => Ground.Raycast(ray, out hit, distance);
        public Site[] Sites { get; private set; }
        public TerrainCollider Ground { get; private set; }
        public float Height(Vector3 p) => land.SampleHeight(p) + land.transform.position.y;

        public HeightField(MapDefinition definition, byte[] raw)
        {
            Sites = definition.ReadSites();
            samples = raw;
        }

        public System.Collections.IEnumerator Prepare(string label, bool headless, Action<float> progress)
        {
            var raw = samples;
            if (raw.Length != N * N * 2) throw new InvalidOperationException("Expected 4097 x 4097 R16 LE");
            // Upload rows in reusable strips. Keep the 4097th row exactly once.
            data = new TerrainData { heightmapResolution = N, size = new Vector3(81920, 5000, 81920) };
            const int rows = 128;
            var elevation = new float[rows, N];
            int i = 0;
            for (int z = 0; z < N; z++)
            {
                if (z == N - 1) elevation = new float[1, N];
                int bz = Mathf.Min(z >> 4, 255);
                int high = 0;
                for (int x = 0; x < N; x++, i += 2)
                {
                    int sample = raw[i] + 256 * raw[i + 1];
                    elevation[z % rows, x] = sample / 65535f;
                    high = Mathf.Max(high, sample);
                    if (x == 0 || (x & 15) != 0) continue;
                    int bx = (x >> 4) - 1;
                    float top = high / 65535f * 5000 - 999;
                    peaks[bz, bx] = (z & 15) == 0 && z < N - 1 ? top : Mathf.Max(peaks[bz, bx], top);
                    if (z > 0 && z < N - 1 && (z & 15) == 0)
                        peaks[bz - 1, bx] = Mathf.Max(peaks[bz - 1, bx], top);
                    high = sample;
                }
                if (z % rows == rows - 1 || z == N - 1)
                {
                    data.SetHeightsDelayLOD(0, z - z % rows, elevation);
                    if (!headless && (z + 1) % (4 * rows) == 0)
                    {
                        progress?.Invoke((z + 1) * .8f / N);
                        yield return null;
                    }
                }
            }
            data.SyncHeightmap();
            var obj = UnityEngine.Terrain.CreateTerrainGameObject(data);
            obj.name = label + " / 20 m";
            obj.layer = 30; // Dedicated terrain mask for batched visibility queries.
            obj.transform.position = new Vector3(-40960, -1000, -40960);
            land = obj.GetComponent<Terrain>();
            Ground = obj.GetComponent<TerrainCollider>();
            if (!Ground)
            {
                Ground = obj.AddComponent<TerrainCollider>();
                Ground.terrainData = data;
            }
            // Keep simulation heights independent of visual LOD.
            land.drawHeightmap = false;
            land.drawTreesAndFoliage = false;
        }

        public void Dispose()
        {
            if (land) UnityEngine.Object.Destroy(land.gameObject);
            if (data) UnityEngine.Object.Destroy(data);
        }

        // Full-resolution collision is needed only below the highest point in the crossed blocks.
        // Each 320 m block includes the outer row and column of its neighbours.
        readonly float[,] peaks = new float[256, 256];
        // Bound each short segment by all terrain vertices supporting its cells.
        public float RoutePeak(Vector3 a, Vector3 b)
        {
            var raw = samples;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.z - a.z)) / 20));
            int high = 0;
            static int Cell(float v) => Mathf.Clamp(Mathf.FloorToInt((v + 40960) / 20), 0, N - 2);
            int x = Cell(a.x), z = Cell(a.z);
            for (int i = 1; i <= steps; i++)
            {
                var p = Vector3.Lerp(a, b, (float)i / steps);
                int u = Cell(p.x), v = Cell(p.z);
                for (int row = Mathf.Min(z, v); row <= Mathf.Max(z, v) + 1; row++)
                    for (int col = Mathf.Min(x, u); col <= Mathf.Max(x, u) + 1; col++)
                    {
                        int offset = 2 * (row * N + col);
                        high = Mathf.Max(high, raw[offset] + 256 * raw[offset + 1]);
                    }
                x = u; z = v;
            }
            return Mathf.Max(0, high / 65535f * 5000 - 999);
        }

        public static int Block(float v) => Mathf.Clamp(Mathf.FloorToInt((v + 40960) / 320), 0, 255);
        public float BlockPeak(int x, int z) => peaks[z, x];
        public bool NearGround(Vector3 a, Vector3 b)
        {
            float low = Mathf.Min(a.y, b.y);
            int x0 = Block(Mathf.Min(a.x, b.x)), x1 = Block(Mathf.Max(a.x, b.x));
            int z0 = Block(Mathf.Min(a.z, b.z)), z1 = Block(Mathf.Max(a.z, b.z));
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    if (low <= peaks[z, x]) return true;
            return false;
        }

    }
}
