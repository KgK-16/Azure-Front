using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AzureFront.Lab
{
    // Grades affect the world camera only. Missing overrides fall back to neutral.
    [CreateAssetMenu(menuName = "Azure Front/Mission grade")]
    public sealed class MissionGrade : ScriptableObject
    {
        [Range(-1, 1)] public float exposure;
        [Range(-30, 30)] public float contrast;
        [Range(-30, 30)] public float saturation;
        public Color filter = Color.white;

        internal static void Apply(ColorAdjustments colors, string id)
        {
            var profile = string.IsNullOrEmpty(id) ? null : Resources.Load<MissionGrade>("Grades/" + id);
            colors.postExposure.Override(profile ? Mathf.Clamp(profile.exposure, -1, 1) : 0);
            colors.contrast.Override(profile ? Mathf.Clamp(profile.contrast, -30, 30) : 0);
            colors.saturation.Override(profile ? Mathf.Clamp(profile.saturation, -30, 30) : 0);
            colors.colorFilter.Override(profile ? profile.filter : Color.white);
        }
    }
}
