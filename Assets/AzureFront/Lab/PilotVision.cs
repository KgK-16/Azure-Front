using AzureFront.Flight;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    // A separate volume preserves the arena grade when the pilot recovers.
    internal sealed class PilotVision : System.IDisposable
    {
        readonly Volume volume;
        readonly VolumeProfile profile;
        readonly Vignette tunnel;
        readonly ColorAdjustments colors;

        internal PilotVision(Camera camera)
        {
            volume = new GameObject("Pilot vision").AddComponent<Volume>();
            volume.transform.SetParent(camera.transform, false);
            volume.isGlobal = true;
            volume.priority = 50;
            volume.weight = 0;
            volume.sharedProfile = profile = ScriptableObject.CreateInstance<VolumeProfile>();
            tunnel = profile.Add<Vignette>();
            tunnel.smoothness.Override(.55f);
            colors = profile.Add<ColorAdjustments>();
            colors.saturation.Override(-100);
        }

        internal void Draw(PilotState state, bool crashed, VisualElement overlay)
        {
            float red = state.Red;
            volume.weight = crashed ? 0 : Mathf.Max(state.Tunnel, red);
            colors.active = state.Grey > 0;
            colors.saturation.value = -100 * state.Grey;
            tunnel.intensity.Override(.62f);
            tunnel.color.Override(Color.Lerp(Color.black, new Color(.65f,0,0), red));
            overlay.style.backgroundColor = Color.Lerp(Color.black, new Color(.62f,0,0), red * (1 - state.Darkness));
            overlay.style.opacity = crashed ? 0 : Mathf.Max(state.Darkness, red * .48f);
        }

        public void Dispose()
        {
            if (volume) Object.Destroy(volume.gameObject);
            foreach (var component in profile.components) Object.Destroy(component);
            Object.Destroy(profile);
        }
    }
}
