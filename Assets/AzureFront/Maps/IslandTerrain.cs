using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace AzureFront
{
    // Sparse physics cells share their border samples. See Docs/Decisions/Straits.md.
    public sealed class IslandTerrain : ITerrain, IDisposable
    {
        public const int Count = 25, Edge = 512, Side = Edge + 1, Width = 20000;
        const int Blocks = Edge / 16, Half = Count * Width / 2;
        public const float Step = (float)Width / Edge;
        public int CollisionMask => 1 << 30;
        public int GridSide => Count * Blocks;
        public float CellSize => Step * 16;
        public Site[] Sites => Array.Empty<Site>();
        readonly float[,] peaks = new float[Count * Blocks, Count * Blocks];
        readonly CivilWorks works;
        readonly float[,] structures;
        readonly Cell[,] cells = new Cell[Count, Count];

        public sealed class Cell
        {
            public byte[] heights, ranks;
            internal TerrainData data;
            internal GameObject body;
        }

        public Cell At(int x, int z) => cells[z,x];

        // File I/O and decompression only. Unity objects are built on the main thread.
        public IslandTerrain(MapDefinition package, bool headless)
        {
            int occupied = Read(package.FilePath("Heights.gz"), false);
            if (!headless && Read(package.FilePath("Splits.gz"), true) != occupied)
                throw new InvalidDataException("Mismatched terrain cells");
            if (package.civil)
            {
                structures = new float[GridSide, GridSide];
                works = new CivilWorks(package.FilePath("Civil.gz"), headless, Include);
            }
        }

        // Keep the land mask independent of bridge spans crossing empty sea cells.
        void Include(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 low = Vector3.Min(a, Vector3.Min(b,c)), high = Vector3.Max(a, Vector3.Max(b,c));
            int x1 = Block(high.x), z1 = Block(high.z);
            for (int z = Block(low.z); z <= z1; z++)
                for (int x = Block(low.x); x <= x1; x++)
                    structures[z,x] = Mathf.Max(structures[z,x], high.y + 1);
        }

        int Read(string path, bool ranks)
        {
            using var file = File.OpenRead(path);
            using var stream = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new BinaryReader(stream);
            if (reader.ReadInt32() != 0x32484641) throw new InvalidDataException("Expected AFH2");
            int count = reader.ReadInt32();
            if (count < 1 || count > Count * Count) throw new InvalidDataException("Invalid cell count");
            for (int i = 0; i < count; i++)
            {
                int x = reader.ReadByte(), z = reader.ReadByte();
                if (x >= Count || z >= Count || (ranks ? cells[z,x] == null || cells[z,x].ranks != null : cells[z,x] != null))
                    throw new InvalidDataException("Invalid terrain cell");
                int length = Side * Side * (ranks ? 1 : 2);
                var raw = reader.ReadBytes(length);
                if (raw.Length != length) throw new EndOfStreamException(path);
                if (ranks) cells[z,x].ranks = raw;
                else cells[z,x] = new Cell { heights = raw };
            }
            if (stream.ReadByte() != -1) throw new InvalidDataException("Unexpected trailing terrain data");
            return count;
        }

        public IEnumerator Prepare(bool headless, Action<float> progress, Material material)
        {
            var strip = new float[Side,Side];
            int batch = 0;
            for (int z = 0; z < Count; z++)
                for (int x = 0; x < Count; x++)
                {
                    var cell = cells[z,x];
                    if (cell == null) continue;
                    var raw = cell.heights;
                    for (int j = 0, k = 0; j < Side; j++)
                        for (int i = 0; i < Side; i++, k += 2)
                            strip[j,i] = (raw[k] + 256 * raw[k+1]) / 65535f;
                    for (int j = 0; j < Blocks; j++)
                        for (int i = 0; i < Blocks; i++)
                        {
                            float high = 0;
                            for (int v = j*16; v <= j*16+16; v++)
                                for (int u = i*16; u <= i*16+16; u++)
                                    high = Mathf.Max(high,strip[v,u]);
                            peaks[z*Blocks+j,x*Blocks+i] = high*5000-999;
                        }
                    cell.data = new TerrainData { heightmapResolution = Side, size = new Vector3(Width,5000,Width) };
                    cell.data.SetHeights(0,0,strip);
                    cell.body = new GameObject($"Land {x} {z}") { layer = 30 };
                    cell.body.transform.position = new Vector3(x*Width-Half,-1000,z*Width-Half);
                    cell.body.AddComponent<TerrainCollider>().terrainData = cell.data;
                    if (headless) cell.heights = null;
                    if (!headless && ++batch % 4 == 0)
                    {
                        progress?.Invoke(.8f * (z*Count+x) / (Count*Count));
                        yield return null;
                    }
                }
            if (works != null)
            {
                var job = works.Prepare(material);
                while (job.MoveNext()) yield return job.Current;
            }
            Physics.SyncTransforms();
        }


        public float Height(Vector3 p)
        {
            float x = (p.x + Half) / Width, z = (p.z + Half) / Width;
            if (x < 0 || z < 0 || x >= Count || z >= Count) return 0;
            float structure = structures == null ? 0 : structures[Block(p.z),Block(p.x)];
            if (structure > 0)
            {
                float start = BlockPeak(Block(p.x),Block(p.z)) + 1;
                if (Raycast(new Ray(new Vector3(p.x,start,p.z), Vector3.down), out var hit, start + 1))
                    return hit.point.y;
            }
            var cell = cells[(int)z,(int)x];
            return cell == null ? 0 : cell.data.GetInterpolatedHeight(x-(int)x,z-(int)z)-1000;
        }

        public bool Raycast(Ray ray, out RaycastHit hit, float distance) =>
            Physics.Raycast(ray, out hit, distance, CollisionMask, QueryTriggerInteraction.Ignore);

        public float LandPeak(int x, int z) => peaks[z,x];
        public float BlockPeak(int x, int z) => structures == null ? peaks[z,x] : Mathf.Max(peaks[z,x],structures[z,x]);
        int Block(float v) => Mathf.Clamp(Mathf.FloorToInt((v+Half)/CellSize),0,GridSide-1);
        public bool NearGround(Vector3 a, Vector3 b)
        {
            float low = Mathf.Min(a.y,b.y);
            int x0 = Block(Mathf.Min(a.x,b.x)), x1 = Block(Mathf.Max(a.x,b.x));
            int z0 = Block(Mathf.Min(a.z,b.z)), z1 = Block(Mathf.Max(a.z,b.z));
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    if (low <= BlockPeak(x,z)) return true;
            return false;
        }

        static int Grid(float v) => Mathf.Clamp(Mathf.FloorToInt((v+Half)/Step),0,Count*Edge-2);
        public float RoutePeak(Vector3 a, Vector3 b)
        {
            int steps = Mathf.Max(1,Mathf.CeilToInt(Mathf.Max(Mathf.Abs(b.x-a.x),Mathf.Abs(b.z-a.z))/Step));
            int x = Grid(a.x), z = Grid(a.z);
            float high = 0;
            for (int i = 1; i <= steps; i++)
            {
                var p = Vector3.Lerp(a,b,(float)i/steps);
                int u = Grid(p.x), v = Grid(p.z);
                for (int j = Mathf.Min(z,v); j <= Mathf.Max(z,v)+1; j++)
                    for (int k = Mathf.Min(x,u); k <= Mathf.Max(x,u)+1; k++)
                    {
                        if (structures != null)
                            high = Mathf.Max(high,structures[Math.Min(j/16,GridSide-1),Math.Min(k/16,GridSide-1)]);
                        var cell = cells[j/Edge,k/Edge];
                        if (cell != null) high = Mathf.Max(high,cell.data.GetHeight(k%Edge,j%Edge)-999);
                    }
                x = u; z = v;
            }
            return high;
        }

        public void Dispose()
        {
            works?.Dispose();
            foreach (var cell in cells)
            {
                if (cell == null) continue;
                if (cell.body) UnityEngine.Object.Destroy(cell.body);
                if (cell.data) UnityEngine.Object.Destroy(cell.data);
            }
        }
    }
}
