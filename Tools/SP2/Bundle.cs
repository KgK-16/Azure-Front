using UnityEditor;
using System.IO;
public static class Bundle
{
    public static void Build()
    {
        Directory.CreateDirectory("Output");
        var build = new AssetBundleBuild { assetBundleName = "recorder", assetNames = Directory.GetFiles("Assets/_ModAssets_", "*.bytes") };
        if (!BuildPipeline.BuildAssetBundles("Output", new[] { build }, BuildAssetBundleOptions.UncompressedAssetBundle, BuildTarget.StandaloneWindows64))
            throw new System.Exception("Bundle failed");
    }
}
