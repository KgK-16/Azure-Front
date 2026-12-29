using UnityEngine;

namespace AzureFront.Lab
{
    // One preset per map. Changes apply when the map opens.
    [CreateAssetMenu(menuName = "Azure Front/Weather profile")]
    public sealed class WeatherProfile : ScriptableObject
    {
        [Header("Sun and sky")]
        [Range(1, 85)] public float elevation = 34;
        [Range(-180, 180)] public float heading = -52;
        public Color sunlight = Color.white;
        [Range(0, 4)] public float intensity = 2;
        public Color zenith, horizon, ambient;
        [Tooltip("Horizontal haze at sea level, in inverse kilometres.")]
        [Range(.005f, .1f)] public float haze = .034f;

        [Header("Clouds in metres")]
        [Range(300, 6000)] public float baseAltitude = 1850;
        [Range(600, 3800)] public float thickness = 2350;
        [Range(0, 2)] public float density = 1;
        public Color cloudLight, cloudShade;
        [Range(0, .8f)] public float shadow = .45f;

        [Header("Color grade")]
        [Range(-1, 1)] public float exposure;
        [Range(-30, 30)] public float contrast;
        [Range(-30, 30)] public float saturation;
    }
}
