using System;
using UnityEngine;
using AzureFront.Lab;

namespace AzureFront
{
    public sealed class FjordMap : MonoBehaviour, ITerrain
    {
        public TextAsset heights, layout, splits;
        FjordSurface surface;
        public Texture2D relief, pineAtlas, stands;
        public Material alpine;
        public Shader seaShader, skyShader, forestShader, pavementShader;
        Mesh forestGrid;
        Material forest;
        MeshRenderer crowns;
        Terrain land;
        TerrainData data;
        Material sea, sky, pavement;
        readonly System.Collections.Generic.List<Mesh> planes = new();
        public Renderer Water { get; private set; }

        [Serializable] public class Layout { public Site[] sites; }
        public Site[] Sites { get; private set; }
        public TerrainCollider Ground => land.GetComponent<TerrainCollider>();
        public float Height(Vector3 p) => land.SampleHeight(p) + land.transform.position.y;
        public const int N = 4097;
        public const float Radius = 37500;
        public static Vector3 StartPoint(int team) => team == 0 ? new Vector3(-37800, 1450, -37800) : new Vector3(37800, 2050, 37800);
        public static float Bearing(int team) => team == 0 ? 45 : 225;

        public System.Collections.IEnumerator Build(bool headless, Action<float> progress)
        {
            Sites = JsonUtility.FromJson<Layout>(layout.text).sites;
            var raw = heights.GetData<byte>();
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
            var obj = Terrain.CreateTerrainGameObject(data);
            obj.name = "Fjord   /   20 m";
            obj.layer = 30; // Dedicated terrain mask for batched visibility queries.
            obj.transform.position = new Vector3(-40960, -1000, -40960);
            land = obj.GetComponent<Terrain>();
            if (!Ground) obj.AddComponent<TerrainCollider>().terrainData = data;
            // Keep simulation heights independent of visual LOD.
            land.drawHeightmap = false;
            land.drawTreesAndFoliage = false;
            if (headless) yield break;
            surface = new FjordSurface(this);
            progress?.Invoke(.9f);
            yield return null;
            BuildForest();
            sky = new Material(skyShader);
            RenderSettings.skybox = sky;
            sea = new Material(seaShader);
            Water = Plane("Fjord sea", null, -40960, 40960, 40960, sea);
            pavement = new Material(pavementShader);
            foreach (var site in Sites)
                if (site.airfield) Plane(site.id, site, -34, 460, 1252, pavement);
                else Plane(site.id, site, -170, 170, 135, pavement);
        }

        // The shader anchors these crown slots to world cells. See Docs/Decisions/Alpine.md.
        void BuildForest()
        {
            // One shuffled rank per 40 m block. Pad by the block diagonal for camera snapping.
            int[] ranges = { 1900, 1640, 1300, 1100, 970, 890, 790, 740, 670, 640, 600, 550, 520, 490, 450, 420 };
            var vertices = new System.Collections.Generic.List<Vector3>(128000);
            // Near blocks first so their opaque pixels can reject more distant foliage.
            int extent = (ranges[0] + 57) / 40;
            for (int ring = 0; ring <= extent; ring++)
                for (int z = -ring; z <= ring; z++)
                    for (int x = -ring; x <= ring; x++)
                    {
                        if (Mathf.Abs(x) != ring && Mathf.Abs(z) != ring) continue;
                        int distanceSquared = (x * x + z * z) * 1600;
                        for (int rank = 0; rank < ranges.Length; rank++)
                        {
                            int radius = ranges[rank] + 57;
                            if (distanceSquared > radius * radius) break;
                            for (int k = 0; k < 4; k++)
                                vertices.Add(new Vector3(x, 64 * ranges[rank] + 4 * rank + k, z));
                        }
                    }
            var indices = new int[vertices.Count / 4 * 6];
            int cursor = 0;
            for (int start = 0; start < vertices.Count; start += 4)
            {
                indices[cursor++] = start; indices[cursor++] = start + 2; indices[cursor++] = start + 1;
                indices[cursor++] = start + 1; indices[cursor++] = start + 2; indices[cursor++] = start + 3;
            }
            forestGrid = new Mesh { name = "Fjord crowns", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            forestGrid.SetVertices(vertices);
            forestGrid.SetIndices(indices, MeshTopology.Triangles, 0, false);
            forestGrid.bounds = new Bounds(Vector3.zero, new Vector3(83000, 8000, 83000));
            forestGrid.UploadMeshData(true);
            forest = new Material(forestShader);
            forest.SetTexture("_Stand", stands);
            forest.SetTexture("_Pines", pineAtlas);
            forest.SetTexture("_Ground", data.heightmapTexture);
            forest.SetTexture("_Catchments", alpine.GetTexture("_Catchments"));
            forest.SetTexture("_Massif", alpine.GetTexture("_Massif"));
            var obj = new GameObject("Fjord woodland");
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = forestGrid;
            var renderer = obj.AddComponent<MeshRenderer>();
            crowns = renderer;
            renderer.sharedMaterial = forest;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        internal void CullForest(Vector3 eye)
        {
            if (!crowns) return;
            // Shader radius 1900 m plus block snapping and the full support cell.
            bool visible = false;
            if (eye.y <= 2800)
            {
                int xmax = Block(eye.x + 2050), zmax = Block(eye.z + 2050);
                for (int z = Block(eye.z - 2050); z <= zmax && !visible; z++)
                    for (int x = Block(eye.x - 2050); x <= xmax; x++)
                        if (peaks[z, x] >= 0) { visible = true; break; }
            }
            if (crowns.enabled != visible) crowns.enabled = visible;
        }

        // Full-resolution collision is needed only below the highest point in the crossed blocks.
        // Each 320 m block includes the outer row and column of its neighbours.
        readonly float[,] peaks = new float[256, 256];
        // Bound each short segment by all terrain vertices supporting its cells.
        public float RoutePeak(Vector3 a, Vector3 b)
        {
            var raw = heights.GetData<byte>();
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

        static int Block(float v) => Mathf.Clamp(Mathf.FloorToInt((v + 40960) / 320), 0, 255);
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

        // A single draw per site. The same footprint is used in each depth and color pass.
        Renderer Plane(string label, Site site, float left, float right, float length, Material material)
        {
            var obj = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            obj.transform.SetParent(transform, false);
            var mesh = new Mesh
            {
                name = label,
                vertices = new[] {
                    new Vector3(left,0,-length),new Vector3(left,0,length),
                    new Vector3(right,0,length),new Vector3(right,0,-length)
                },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            planes.Add(mesh);
            if (site != null)
            {
                obj.transform.SetPositionAndRotation(site.Position + Vector3.up * .14f, Quaternion.Euler(0, site.yaw, 0));
                var flags = new Vector2(site.airfield ? 1 : 0, site.id[0] == 'B' ? 1 : 0);
                mesh.uv = new[] { flags, flags, flags, flags };
            }
            obj.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        public static Rect Bounds
        {
            get
            {
                float side = Mathf.Min(Screen.width - 24, Screen.height - 98);
                return new Rect((Screen.width - side) * .5f, 45, side, side);
            }
        }

        public Vector3 Point(Vector2 screen)
        {
            Vector3 p = SeaPoint(screen);
            p.y += Mathf.Max(0, Height(p));
            return p;
        }

        public static Vector3 SeaPoint(Vector2 screen)
        {
            Rect r = Bounds;
            return new Vector3((screen.x - r.center.x) * 75000 / r.width, 440, (r.center.y - screen.y) * 75000 / r.height);
        }

        void OnDestroy()
        {
            surface?.Dispose();
            if (forestGrid) Destroy(forestGrid);
            if (forest) Destroy(forest);
            if (data) Destroy(data);
            foreach (var plane in planes) Destroy(plane);
            if (pavement) Destroy(pavement);
            if (sea) Destroy(sea);
            if (sky) Destroy(sky);
        }
    }
}
