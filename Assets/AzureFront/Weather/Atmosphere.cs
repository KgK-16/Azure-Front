using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AzureFront.Lab
{
    // One static sky per arena. The chase camera also owns the menu preview.
    public sealed class Atmosphere : MonoBehaviour
    {
        const string Preference = "AzureFront.CloudQuality";
        static int quality = -1;
        public static int Quality => quality < 0 ? quality = Mathf.Clamp(PlayerPrefs.GetInt(Preference, 1), 0, 2) : quality;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetQuality() => quality = -1;
        public static void SetQuality(int value)
        {
            quality = Mathf.Clamp(value, 0, 2);
            PlayerPrefs.SetInt(Preference, quality);
            ApplyQuality(Quality);
        }

#if AF_DIAGNOSTICS
        internal static void PreviewLow()
        {
            quality = 0;
            ApplyQuality(quality);
        }
#endif

        internal static void ApplyQuality(int level)
        {
            Shader.SetGlobalFloat("_AFSpacing", level == 0 ? .052f : level == 1 ? .032f : .021f);
        }

        Texture3D banks, detail;
        Material air;
        VolumeProfile grade;

        static Texture3D Field(string name, int size, int layers, TextureFormat format)
        {
            var data = Resources.Load<TextAsset>(name);
            var field = new Texture3D(size, size, layers, format, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };
            field.SetPixelData(data.GetData<byte>(), 0);
            field.Apply(true, true);
            Resources.UnloadAsset(data);
            return field;
        }

        public void Initialize(Light sun, MapView map)
        {
            RenderSettings.fog = false;
            string fallback = map.OpenWater ? "Sunrise" : "Highlands";
            string weather = map.Definition.weather;
            var preset = string.IsNullOrEmpty(weather) ? null : Resources.Load<WeatherProfile>(weather);
            if (!preset) preset = Resources.Load<WeatherProfile>(fallback);
            SetLighting(sun, preset);
            ApplyQuality(Quality);

            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 5;
            volume.sharedProfile = grade = ScriptableObject.CreateInstance<VolumeProfile>();
            MissionGrade.Apply(grade.Add<ColorAdjustments>(), map.Grade ?? fallback);

            banks = Field("Cumulus", 256, 48, TextureFormat.RG16);
            banks.wrapModeW = TextureWrapMode.Clamp;
            detail = Field("Billows", 64, 64, TextureFormat.R8);
            air = new Material(Resources.Load<Shader>("AzureFrontAtmosphere"));
            Shader.SetGlobalTexture("_AFBanks", banks);
            Shader.SetGlobalTexture("_AFDetail", detail);
        }

        // Derive URP and custom shader inputs from the same world light.
        internal static void SetLighting(Light sun, WeatherProfile preset)
        {
            sun.transform.rotation = Quaternion.Euler(preset.elevation, preset.heading, 0);
            sun.color = preset.sunlight;
            sun.intensity = preset.intensity;
            RenderSettings.sun = sun;
            RenderSettings.ambientSkyColor = preset.ambient;
            RenderSettings.ambientEquatorColor = Color.Lerp(preset.horizon, preset.sunlight, .24f) * .76f;
            Shader.SetGlobalVector("_AFSun", -sun.transform.forward);
            Shader.SetGlobalVector("_AFDirect", sun.color.linear * (sun.intensity / 2.25f));
            RenderSettings.ambientGroundColor = Color.Lerp(preset.ambient, preset.horizon, .25f) * .55f;
            Shader.SetGlobalVector("_AFFill", preset.ambient.linear * .42f);
            Shader.SetGlobalFloat("_AFDawn", preset.dawnTint);
            Shader.SetGlobalVector("_AFAir", new Vector4(1 / Mathf.Max(500, preset.scaleHeight),
                1 / Mathf.Max(50, preset.lowHazeHeight), Mathf.Clamp01(preset.lowHazeFraction), 0));
            Shader.SetGlobalVector("_AFLayer", new Vector4(preset.baseAltitude, preset.thickness,
                preset.density, preset.shadow));
            Shader.SetGlobalFloat("_AFHaze", preset.haze * .001f);
            Shader.SetGlobalVector("_AFHorizon", preset.horizon.linear);
            Shader.SetGlobalVector("_AFZenith", preset.zenith.linear);
            Shader.SetGlobalVector("_AFCloudLight", preset.cloudLight.linear);
            Shader.SetGlobalVector("_AFCloudShade", preset.cloudShade.linear);
        }

        internal Material Material => air;

        void OnDestroy()
        {
            if (grade)
            {
                foreach (var component in grade.components) Destroy(component);
                Destroy(grade);
            }
            // Do not unbind a replacement sky during scene teardown.
            if (banks && Shader.GetGlobalTexture("_AFBanks") == banks)
            {
                Shader.SetGlobalTexture("_AFBanks", null);
                Shader.SetGlobalTexture("_AFDetail", null);
                Shader.SetGlobalVector("_AFLayer", Vector4.zero);
                Shader.SetGlobalFloat("_AFHaze", 0);
                Shader.SetGlobalVector("_AFFill", Vector4.zero);
                Shader.SetGlobalVector("_AFDirect", Vector4.zero);
            }
            if (air) Destroy(air);
            if (banks) Destroy(banks);
            if (detail) Destroy(detail);
        }
    }
}
