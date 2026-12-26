using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AzureFront.Lab
{
    // One static sky per arena. The chase camera also owns the menu preview.
    public sealed class Atmosphere : MonoBehaviour
    {
        const string Preference = "AzureFront.CloudQuality";
        public static int Quality => Mathf.Clamp(PlayerPrefs.GetInt(Preference,1),0,2);
        public static void SetQuality(int value)
        {
            PlayerPrefs.SetInt(Preference,Mathf.Clamp(value,0,2));
            ApplyQuality(Quality);
        }

        internal static void ApplyQuality(int level)
        {
            Shader.SetGlobalFloat("_AFSpacing",level == 0 ? .052f : level == 1 ? .032f : .021f);
        }

        Texture3D banks, detail;
        Material air;
        VolumeProfile grade;

        static Texture3D Field(string name,int size,int layers,TextureFormat format)
        {
            var data = Resources.Load<TextAsset>(name);
            var field = new Texture3D(size,size,layers,format,true) {
                name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear
            };
            field.SetPixelData(data.GetData<byte>(),0);
            field.Apply(true,true);
            Resources.UnloadAsset(data);
            return field;
        }

        public void Initialize(Camera camera,Light sun,bool dawn)
        {
            RenderSettings.fog = false;
            var preset = Resources.Load<WeatherProfile>(dawn ? "Sunrise" : "Highlands");
            sun.transform.rotation = Quaternion.Euler(preset.elevation,preset.heading,0);
            sun.color = preset.sunlight;
            sun.intensity = preset.intensity;
            RenderSettings.sun = sun;
            RenderSettings.ambientSkyColor = preset.ambient;
            RenderSettings.ambientEquatorColor = Color.Lerp(preset.horizon,preset.sunlight,.24f)*.76f;
            Shader.SetGlobalVector("_AFSun",-sun.transform.forward);
            Shader.SetGlobalVector("_AFDirect",sun.color.linear * (sun.intensity / 2.25f));
            Shader.SetGlobalFloat("_AFDawn",dawn ? 1 : 0);
            Shader.SetGlobalVector("_AFLayer",new Vector4(preset.baseAltitude,preset.thickness,
                preset.density,preset.shadow));
            Shader.SetGlobalFloat("_AFHaze",preset.haze*.001f);
            Shader.SetGlobalVector("_AFHorizon",preset.horizon.linear);
            Shader.SetGlobalVector("_AFZenith",preset.zenith.linear);
            Shader.SetGlobalVector("_AFCloudLight",preset.cloudLight.linear);
            Shader.SetGlobalVector("_AFCloudShade",preset.cloudShade.linear);
            ApplyQuality(Quality);

            var pipeline = camera.GetUniversalAdditionalCameraData();
            pipeline.requiresDepthTexture = true;
            pipeline.renderPostProcessing = true;
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 5;
            volume.sharedProfile = grade = ScriptableObject.CreateInstance<VolumeProfile>();
            var colors = grade.Add<ColorAdjustments>();
            colors.contrast.Override(preset.contrast);
            colors.saturation.Override(preset.saturation);
            colors.postExposure.Override(preset.exposure);

            banks = Field("Cumulus",256,48,TextureFormat.RG16);
            banks.wrapModeW = TextureWrapMode.Clamp;
            detail = Field("Billows",64,64,TextureFormat.R8);
            air = new Material(Resources.Load<Shader>("AzureFrontAtmosphere"));
            Shader.SetGlobalTexture("_AFBanks",banks);
            Shader.SetGlobalTexture("_AFDetail",detail);
            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "Aerial perspective";
            var collider = screen.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            screen.transform.SetParent(transform,false);
            screen.transform.localPosition = Vector3.forward * 3;
            var surface = screen.GetComponent<Renderer>();
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.receiveShadows = false;
            surface.sharedMaterial = air;
        }

        void OnDestroy()
        {
            if (grade)
            {
                foreach (var component in grade.components) Destroy(component);
                Destroy(grade);
            }
            if (air) Destroy(air);
            if (banks) Destroy(banks);
            if (detail) Destroy(detail);
        }
    }
}
