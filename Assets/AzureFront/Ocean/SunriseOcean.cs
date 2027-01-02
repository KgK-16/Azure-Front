using UnityEngine;
using UnityEngine.Rendering;

namespace AzureFront
{
    // One world-space quad. Collision and ballistic impacts use the shared sea level at y=0.
    public sealed class SunriseOcean : MapView
    {
        public Shader waterShader, skyShader;
        Renderer waterRenderer;
        public override Renderer Water => waterRenderer;
        public override bool OpenWater => true;
        public override ITerrain Terrain => null;
        public Mesh Surface { get; private set; }
        Material water, sky;
        public const string SceneName = "Sunrise Ocean";
        public override System.Collections.IEnumerator Prepare(bool headless, System.Action<float> progress)
        {
            if (headless) yield break;
            float radius = Definition.Radius;
            var obj = new GameObject(Definition.label, typeof(MeshFilter), typeof(MeshRenderer));
            Surface = new Mesh
            {
                name = "Ocean  /  2 triangles",
                vertices = new[] {
                    new Vector3(-radius,0,-radius), new Vector3(-radius,0,radius),
                    new Vector3(radius,0,radius), new Vector3(radius,0,-radius)
                },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            obj.GetComponent<MeshFilter>().sharedMesh = Surface;
            waterRenderer = obj.GetComponent<MeshRenderer>();
            Water.sharedMaterial = water = new Material(waterShader);
            Water.shadowCastingMode = ShadowCastingMode.Off;
            Water.receiveShadows = false;
            sky = new Material(skyShader);
            RenderSettings.skybox = sky;
        }

        void OnDestroy()
        {
            if (Surface) Destroy(Surface);
            if (water) Destroy(water);
            if (sky && RenderSettings.skybox == sky) RenderSettings.skybox = null;
            if (sky) Destroy(sky);
        }
    }
}
