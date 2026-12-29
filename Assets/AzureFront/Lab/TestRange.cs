using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureFront.Lab
{
    // The distant shore is a visual reference without collision.
    public sealed class TestRange
    {
        readonly Camera cam;
        readonly Renderer sea;
        readonly TerrainCollider ground;
        public Camera Camera => cam;
        float azimuth = 125, elevation = 15, distance = 336;
        public bool Profile;

        public TestRange(Shapes art, FjordMap fjord = null, int team = 0, SunriseOcean ocean = null)
        {
            cam = new GameObject("Chase camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.fieldOfView = 36;
            cam.nearClipPlane = 0.4f;
            cam.farClipPlane = 14000;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(202, 220, 228, 255);
            RenderSettings.fog = true;
            RenderSettings.fogColor = cam.backgroundColor;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.00025f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.65f, 0.77f, 0.90f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.55f, 0.64f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.42f, 0.47f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1, 0.91f, 0.80f);
            sun.intensity = 2.0f;
            sun.transform.rotation = Quaternion.Euler(38, -52, 0);
            sun.shadows = LightShadows.Soft;
            if (ocean || fjord)
            {
                sea = ocean ? ocean.Water : fjord.Water;
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.farClipPlane = 125000;
                cam.nearClipPlane = 1.5f;
                cam.gameObject.AddComponent<Atmosphere>().Initialize(cam, sun, ocean);
                if (ocean) SetOrbit(259, 7, 310);
                else
                {
                    ground = fjord.Ground;
                    SetOrbit(FjordMap.Bearing(team) + 153, 12, 350);
                }
                return;
            }
            var water = art.Part(null, "Sea", Vector3.down, new Vector3(80000, 2, 80000), "38788C");
            sea = water.GetComponent<Renderer>();
            sea.sharedMaterial = new Material(Resources.Load<Shader>("AzureFrontSea"));
            var rng = new System.Random(75);
            for (int j = -2; j < 20; j++)
            {
                Vector3 p = new Vector3(-85, 0, j * 250);
                art.Part(null, "Marker", p, new Vector3(4, 23, 4), "E4EBE9");
                art.Part(null, "Marker top", p + Vector3.up * 14, new Vector3(4.2f, 5, 4.2f), "DC593E");
            }
            for (int side = -1; side <= 1; side += 2)
                for (int j = 0; j < 20; j++)
                {
                    float radius = rng.Next(440, 1000);
                    var center = new Vector3(side * rng.Next(1800, 3300), -32, rng.Next(-3600, 6800));
                    var peak = center + new Vector3(rng.Next(-180, 180), rng.Next(160, 450), 0);
                    var points = new List<Vector3>();
                    var faces = new List<int>();
                    Vector3 Foot(float a) => center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius;
                    for (int k = 0; k < 9; k++)
                    {
                        points.Add(peak);
                        points.Add(Foot((k + 1) * Mathf.PI * 2 / 9));
                        points.Add(Foot(k * Mathf.PI * 2 / 9));
                        faces.AddRange(new[] { k * 3, k * 3 + 1, k * 3 + 2 });
                    }
                    art.Surface(null, "Ridge", j % 2 == 0 ? "4C656B" : "63796D", points, faces);
                }
        }

        public static Quaternion Orbit(ref float yaw, ref float pitch, Vector2 delta)
        {
            yaw = Mathf.Repeat(yaw + delta.x * 0.18f, 360f);
            pitch = Mathf.Repeat(pitch - delta.y * 0.16f, 360f);
            // Preserve camera-local up through both poles.
            return Quaternion.Euler(pitch, yaw + 180f, 0);
        }

        internal void SetOrbit(float bearing, float height, float zoom)
        {
            azimuth = bearing;
            elevation = height;
            distance = zoom;
        }

        public void Follow(Transform root, bool interactive, bool toggleProfile)
        {
            var mouse = interactive && Application.isFocused ? Mouse.current : null;
            if (mouse != null && toggleProfile) Profile = !Profile;
            var delta = mouse == null || Profile ? Vector2.zero : mouse.delta.ReadValue();
            if (interactive && Gamepad.current != null) delta += Gamepad.current.rightStick.ReadValue() * (1000 * Time.deltaTime);
            if (mouse != null) distance = Mathf.Clamp(distance * Mathf.Exp(-mouse.scroll.y.ReadValue() * 0.00082f), 95, 560);
            cam.orthographic = Profile;
            cam.orthographicSize = 64 / cam.aspect;
            var rotation = Profile
                ? Quaternion.Euler(0, root.eulerAngles.y - 90, 0)
                : Orbit(ref azimuth, ref elevation, delta);
            var eye = root.position - rotation * Vector3.forward * distance;
            if (ground && ground.Raycast(new Ray(root.position, eye - root.position), out var hit, distance))
                eye = hit.point + (root.position - hit.point).normalized * 4;
            cam.transform.SetPositionAndRotation(eye, rotation);
            // Keep the underside of the water plane from obscuring the ship.
            sea.enabled = eye.y > 0;
        }
    }
}
