using System;
using UnityEngine;
using AzureFront.Lab;

namespace AzureFront
{
    public sealed class FjordMap : MapView
    {
#if UNITY_EDITOR
        public TextAsset heights, layout, splits;
        public Texture2D relief;
#endif
        internal byte[] Samples { get; private set; }
        internal byte[] Ranks { get; private set; }
        Texture2D chart;
        public override Texture2D Chart => chart;
        HeightField field;
        IslandTerrain islands;
        Material tropical;
        Texture2D normals;
        internal Material SurfaceMaterial => tropical ? tropical : alpine;
        public override ITerrain Terrain => (ITerrain)islands ?? field;
        public override bool OpenWater => false;
        FjordSurface surface;
        public Texture2D pineAtlas, stands;
        public Material alpine;
        public Shader seaShader, skyShader, forestShader, pavementShader;
        Mesh forestGrid;
        Material forest;
        MeshRenderer crowns;
        Material sea, sky, pavement;
        readonly System.Collections.Generic.List<Mesh> planes = new();
        Renderer water;
        public override Renderer Water => water;

        public const int N = MapDefinition.GridSamples;
        public override System.Collections.IEnumerator Prepare(bool headless, Action<float> progress)
        {
            var package = Definition;
            // Keep file I/O off the rendered frame. The server needs heights only.
            byte[] Read(string name) => System.IO.File.ReadAllBytes(package.FilePath(name));
            System.Collections.IEnumerator upload;
            if (package.Tiled)
            {
                if (headless) islands = new IslandTerrain(package,true);
                else
                {
                    var job = System.Threading.Tasks.Task.Run(() =>
                        (new IslandTerrain(package,false), Read("Normals.png"), Read("Relief.png")));
                    while (!job.IsCompleted) yield return null;
                    var result = job.GetAwaiter().GetResult();
                    islands = result.Item1;
                    normals = Decode(result.Item2,true);
                    chart = Decode(result.Item3,false);
                    tropical = new Material(alpine);
                    tropical.SetTexture("_Massif",normals);
                    tropical.SetFloat("_IslandSpan",package.span);
                }
                if (package.civil && !headless)
                {
                    pavement = new Material(pavementShader);
                    pavement.SetInt("_FaceCull", (int)UnityEngine.Rendering.CullMode.Off);
                }
                upload = islands.Prepare(headless,progress,pavement);
            }
            else
            {
                if (headless) Samples = Read("Heights.bytes");
                else
                {
                    var job = System.Threading.Tasks.Task.Run(() =>
                        (Read("Heights.bytes"), Read("Splits.bytes"), Read("Relief.png")));
                    while (!job.IsCompleted) yield return null;
                    var result = job.GetAwaiter().GetResult();
                    Samples = result.Item1;
                    Ranks = result.Item2;
                    if (Ranks.Length != N * N) throw new InvalidOperationException("Invalid subdivision grid");
                    chart = Decode(result.Item3,false);
                }
                field = new HeightField(package, Samples);
                upload = field.Prepare(package.label, headless, progress);
            }
            while (upload.MoveNext()) yield return upload.Current;
            if (headless) yield break;
            surface = new FjordSurface(this);
            var meshes = surface.Prepare(progress);
            while (meshes.MoveNext()) yield return meshes.Current;
            progress?.Invoke(.99f);
            yield return null;
            if (field != null && package.templateForest) BuildForest();
            sky = new Material(skyShader);
            RenderSettings.skybox = sky;
            sea = new Material(seaShader);
            float extent = package.Tiled ? package.Radius + 125000 : 40960;
            water = Plane(package.label + " sea", null, -extent, extent, extent, sea);
            if (package.Tiled) yield break;
            pavement = new Material(pavementShader);
            foreach (var site in field.Sites)
                Plane(site.id, site, site.Left, site.Right, site.HalfLength, pavement);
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
            forest.SetTexture("_Ground", field.HeightTexture);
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
                int xmax = HeightField.Block(eye.x + 2050), zmax = HeightField.Block(eye.z + 2050);
                for (int z = HeightField.Block(eye.z - 2050); z <= zmax && !visible; z++)
                    for (int x = HeightField.Block(eye.x - 2050); x <= xmax; x++)
                        if (field.BlockPeak(x, z) >= 0) { visible = true; break; }
            }
            if (crowns.enabled != visible) crowns.enabled = visible;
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
            renderer.receiveShadows = site != null;
            return renderer;
        }

        static Texture2D Decode(byte[] bytes, bool linear)
        {
            var image = new Texture2D(2,2,TextureFormat.RGBA32,true,linear) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = linear ? 4 : 1 };
            if (image.LoadImage(bytes,true)) return image;
            Destroy(image);
            throw new InvalidOperationException("Invalid map image");
        }

        internal override void PrepareView(Camera camera) => surface?.Select(camera);

        void OnDestroy()
        {
            surface?.Dispose();
            if (chart) Destroy(chart);
            if (forestGrid) Destroy(forestGrid);
            if (forest) Destroy(forest);
            field?.Dispose();
            islands?.Dispose();
            if (tropical) Destroy(tropical);
            if (normals) Destroy(normals);
            foreach (var plane in planes) Destroy(plane);
            if (pavement) Destroy(pavement);
            if (sea) Destroy(sea);
            if (sky && RenderSettings.skybox == sky) RenderSettings.skybox = null;
            if (sky) Destroy(sky);
        }
    }
}
