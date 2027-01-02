using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AzureFront.Lab
{
    // One policy for the menu, range and world cameras. Effects own their volumes.
    internal sealed class WorldRendering : MonoBehaviour
    {
        const string Key = "AzureFront.AntiAliasing";
        static readonly string[] Labels = { "Off", "FXAA", "SMAA Medium", "SMAA High" };
        static int Mode => Mathf.Clamp(PlayerPrefs.GetInt(Key, 2), 0, Labels.Length - 1);
        internal static string Label => Labels[Mode];

        static event System.Action<int> ModeChanged;
        Camera view;
        MapView map;
        UniversalAdditionalCameraData data;

        internal static void Configure(Camera camera, MapView map)
        {
            camera.gameObject.AddComponent<WorldRendering>().map = map;
        }

        void OnEnable()
        {
            view = GetComponent<Camera>();
            data = view.GetUniversalAdditionalCameraData();
            data.requiresDepthTexture = true;
            view.allowMSAA = false;
            SetMode(Mode);
            ModeChanged += SetMode;
            RenderPipelineManager.beginCameraRendering += BeforeRender;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeRender;
            ModeChanged -= SetMode;
        }

        void SetMode(int mode) => Apply(data, mode);

        // Only this view drives its map. Auxiliary passes must not move terrain LOD.
        void BeforeRender(ScriptableRenderContext context, Camera camera)
        {
            if (camera == view && map && map.isActiveAndEnabled) map.PrepareView(view);
        }

        internal static void Cycle(int direction)
        {
            int mode = (Mode + Labels.Length + direction) % Labels.Length;
            PlayerPrefs.SetInt(Key,mode);
            ModeChanged?.Invoke(mode);
        }

        internal static void Apply(UniversalAdditionalCameraData data, int mode)
        {
            data.renderPostProcessing = true;
            data.antialiasing = mode switch {
                0 => AntialiasingMode.None,
                1 => AntialiasingMode.FastApproximateAntialiasing,
                _ => AntialiasingMode.SubpixelMorphologicalAntiAliasing
            };
            data.antialiasingQuality = mode == 3 ? AntialiasingQuality.High : AntialiasingQuality.Medium;
        }
    }
}
