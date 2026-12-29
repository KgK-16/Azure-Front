using UnityEngine;
using UnityEngine.Rendering;

namespace AzureFront
{
    // One world-space quad. Collision and ballistic impacts use the shared sea level at y=0.
    public sealed class SunriseOcean : MonoBehaviour
    {
        public Shader waterShader, skyShader;
        public Renderer Water { get; private set; }
        public Mesh Surface { get; private set; }
        Material water, sky;
        public const string SceneName = "Sunrise Ocean";
        public const float Radius = 37500;
        public static Vector3 StartPoint(int team, float altitude)
        {
            float p = team == 0 ? -Radius + 700 : Radius - 700;
            return new Vector3(p, altitude, p);
        }

        public void Build()
        {
            var obj = new GameObject("Sunrise Ocean  /  75 km", typeof(MeshFilter), typeof(MeshRenderer));
            Surface = new Mesh
            {
                name = "Ocean  /  2 triangles",
                vertices = new[] {
                    new Vector3(-Radius,0,-Radius), new Vector3(-Radius,0,Radius),
                    new Vector3(Radius,0,Radius), new Vector3(Radius,0,-Radius)
                },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            obj.GetComponent<MeshFilter>().sharedMesh = Surface;
            Water = obj.GetComponent<MeshRenderer>();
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
            if (sky) Destroy(sky);
        }
    }
}
