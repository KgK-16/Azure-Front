using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AirFront.Lab
{
    // Координаты в метрах. Дальний берег служит зрительным ориентиром без коллизий.
    public sealed class TestRange
    {
        readonly Camera cam;
        public Camera Camera => cam;
        float azimuth = 125, elevation = 15, distance = 336;
        public bool Profile;

        public TestRange(Shapes art)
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
            RenderSettings.ambientSkyColor = new Color(0.65f,0.77f,0.90f);
            RenderSettings.ambientEquatorColor = new Color(0.48f,0.55f,0.64f);
            RenderSettings.ambientGroundColor = new Color(0.36f,0.42f,0.47f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1,0.91f,0.80f);
            sun.intensity = 2.0f;
            sun.transform.rotation = Quaternion.Euler(38,-52,0);
            sun.shadows = LightShadows.Soft;
            var water = art.Part(null, "Sea", Vector3.down, new Vector3(80000,2,80000), "38788C");
            water.GetComponent<Renderer>().sharedMaterial = new Material(Resources.Load<Shader>("AirFrontSea"));
            var rng = new System.Random(75);
            for (int j = -2; j < 20; j++)
            {
                Vector3 p = new Vector3(-85, 0, j * 250);
                art.Part(null, "Marker", p, new Vector3(4,23,4), "E4EBE9");
                art.Part(null, "Marker top", p + Vector3.up * 14, new Vector3(4.2f,5,4.2f), "DC593E");
            }
            for (int side = -1; side <= 1; side += 2)
            for (int j = 0; j < 20; j++)
            {
                float radius = rng.Next(440,1000);
                var center = new Vector3(side * rng.Next(1800,3300), -32, rng.Next(-3600,6800));
                var peak = center + new Vector3(rng.Next(-180,180), rng.Next(160,450),0);
                var points = new List<Vector3>();
                var faces = new List<int>();
                Vector3 Foot(float a) => center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius;
                for (int k = 0; k < 9; k++)
                {
                    points.Add(peak);
                    points.Add(Foot((k+1)*Mathf.PI*2/9));
                    points.Add(Foot(k*Mathf.PI*2/9));
                    faces.AddRange(new[] {k*3, k*3+1, k*3+2});
                }
                art.Surface(null, "Ridge", j % 2 == 0 ? "4C656B" : "63796D", points, faces);
            }
        }

        // Мировая орбита: угол не зависит от ориентации корабля.
        public static Vector3 Orbit(ref float yaw, ref float pitch, Vector2 delta)
        {
            yaw = Mathf.Repeat(yaw + delta.x * 0.18f, 360f);
            pitch = Mathf.Clamp(pitch - delta.y * 0.16f, -87, 87);
            return Quaternion.Euler(-pitch, yaw, 0) * Vector3.forward;
        }

        internal void SetOrbit(float bearing,float height,float zoom)
        {
            azimuth=bearing;
            elevation=height;
            distance=zoom;
        }

        public void Follow(Transform root, bool interactive)
        {
            var mouse = interactive && Application.isFocused ? Mouse.current : null;
            if (mouse != null && Keyboard.current?.vKey.wasPressedThisFrame == true) Profile = !Profile;
            var delta = mouse == null || Profile ? Vector2.zero : mouse.delta.ReadValue();
            if (mouse != null) distance = Mathf.Clamp(distance * Mathf.Exp(-mouse.scroll.y.ReadValue() * 0.00082f), 95, 560);
            cam.orthographic = Profile;
            cam.orthographicSize = 64 / cam.aspect;
            var offset = Profile
                ? Quaternion.Euler(0,root.eulerAngles.y,0) * Vector3.right
                : Orbit(ref azimuth, ref elevation, delta);
            if (root.position.y + offset.y*distance < 2)
            {
                elevation = Mathf.Asin(Mathf.Clamp((2-root.position.y)/distance,-1,1))*Mathf.Rad2Deg;
                offset = Orbit(ref azimuth, ref elevation, Vector2.zero);
            }
            var eye = root.position + offset * distance;
            cam.transform.position = eye;
            cam.transform.LookAt(root.position, Vector3.up);
        }
    }
}
