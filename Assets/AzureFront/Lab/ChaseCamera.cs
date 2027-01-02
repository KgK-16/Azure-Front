using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureFront.Lab
{
    public sealed class ChaseCamera
    {
        readonly Camera cam;
        readonly Renderer sea;
        readonly ITerrain ground;
        public Camera Camera => cam;
        float azimuth = 125, elevation = 15, distance = 336;
        public bool Profile;

        public ChaseCamera(MapView map, int team = 0)
        {
            cam = new GameObject("Chase camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            WorldRendering.Configure(cam, map);
            cam.fieldOfView = 36;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 125000;
            cam.nearClipPlane = 1.5f;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            sun.shadows = LightShadows.Soft;
            sea = map.Water;
            cam.gameObject.AddComponent<Atmosphere>().Initialize(sun, map);
            if (map.OpenWater) SetOrbit(259, 7, 310);
            else
            {
                ground = map.Terrain;
                SetOrbit(map.Definition.entries[team].yaw + 153, 12, 350);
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
            if (ground != null && ground.Raycast(new Ray(root.position, eye - root.position), out var hit, distance))
                eye = hit.point + (root.position - hit.point).normalized * 4;
            cam.transform.SetPositionAndRotation(eye, rotation);
            // Keep the underside of the water plane from obscuring the ship.
            sea.enabled = eye.y > 0;
        }
    }
}
