using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AzureFront.Editor
{
    public static class FjordBuild
    {
        public const string Path = "Assets/AzureFront/Fjord/Fjord.unity";

        static void CheckBake(Material material, string slot, int size, TextureWrapMode wrap)
        {
            var map = material.GetTexture(slot) as Texture2D;
            if (!map || map.width != size || map.height != size || map.isDataSRGB ||
                map.wrapModeU != wrap || map.wrapModeV != wrap || map.mipmapCount < 2 ||
                map.format != TextureFormat.BC7)
                throw new System.Exception("Invalid Alpine bake or import settings for " + slot);
        }

        [MenuItem("Azure Front/Verify Fjord")]
        public static void Check()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Path);
            try
            {
                var map = scene.GetRootGameObjects()[0].GetComponent<FjordMap>();
                if (!map || !map.relief || !map.layout || !map.alpine || !map.seaShader || !map.skyShader || !map.forestShader || !map.pavementShader)
                    throw new System.Exception("Fjord assets missing");
                if (!map.heights || !map.splits || map.splits.GetData<byte>().Length != FjordMap.N * FjordMap.N)
                    throw new System.Exception("Missing Fjord surface hierarchy");
                CheckBake(map.alpine, "_Drainage", 2048, TextureWrapMode.Clamp);
                CheckBake(map.alpine, "_Massif", 4096, TextureWrapMode.Clamp);
                CheckBake(map.alpine, "_Bedrock", 512, TextureWrapMode.Repeat);
                CheckBake(map.alpine, "_Fracture", 512, TextureWrapMode.Repeat);
                CheckBake(map.alpine, "_Meadow", 1024, TextureWrapMode.Repeat);
                CheckBake(map.alpine, "_Canopy", 1024, TextureWrapMode.Repeat);
                CheckBake(map.alpine, "_Catchments", 2048, TextureWrapMode.Clamp);
                if (!map.pineAtlas || map.pineAtlas.isDataSRGB || map.pineAtlas.format != TextureFormat.BC7 ||
                    map.pineAtlas.width != 2048 || map.pineAtlas.height != 1024 || map.pineAtlas.mipmapCount < 2)
                    throw new System.Exception("Invalid pine atlas");
                if (!map.stands || map.stands.width != 512 || map.stands.height != 32 || map.stands.isDataSRGB ||
                    map.stands.format != TextureFormat.RGBA32 || map.stands.mipmapCount != 1)
                    throw new System.Exception("Invalid woodland records");
                var raw = map.heights.bytes;
                var sites = JsonUtility.FromJson<MapDefinition.Layout>(map.layout.text).sites;
                if (raw.Length != 2 * FjordMap.N * FjordMap.N || sites.Length != 8)
                    throw new System.Exception("Invalid grid or base count");
                foreach (var s in sites)
                {
                    var q = Quaternion.Euler(0, s.yaw, 0);
                    for (int i = -1; i <= 1; i++)
                        for (int j = -1; j <= 1; j++)
                        {
                            Vector3 p = s.Position + q * new Vector3(i * (s.airfield ? 600 : 310), 0, j * (s.airfield ? 1750 : 310));
                            int offset = 2 * ((2048 + Mathf.RoundToInt(p.z / 20)) * FjordMap.N + 2048 + Mathf.RoundToInt(p.x / 20));
                            float h = (raw[offset] + 256 * raw[offset + 1]) * 5000f / 65535 - 1000;
                            if (Mathf.Abs(h - s.y) > .05f) throw new System.Exception("Uneven pad " + s.id);
                        }
                }
                Debug.Log("[AF FJORD] 20 m heightfield, 8 level sites");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
