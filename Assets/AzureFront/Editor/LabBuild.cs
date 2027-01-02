using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using AzureFront.Flight;

namespace AzureFront.Editor
{
    public static class LabBuild
    {
        const string Dir = "Assets/AzureFront/";
        const string ScenePath = Dir + "FlightLab.unity";

        static void Require<T>(string path) where T : UnityEngine.Object
        {
            if (!AssetDatabase.LoadAssetAtPath<T>(path))
                throw new UnityEditor.Build.BuildFailedException("Missing or invalid build input: " + path);
        }

        [MenuItem("Azure Front/Build Windows")]
        public static void Windows()
        {
            Require<SceneAsset>(ScenePath);
            Require<SceneAsset>(FjordBuild.Path);
            Require<SceneAsset>(Dir + "Ocean/Sunrise Ocean.unity");
            VehicleRegistry.Validate();
            AzureFront.Lab.HudLayout.Validate();
            foreach (var vehicle in VehicleRegistry.Playable) AzureFront.Lab.FighterModel.Validate(vehicle);
            Require<Material>(Dir + "Surface.mat");
            Require<BattleTuning>(Dir + "Lab/Resources/BattleTuning.asset");
            Require<UnityEngine.InputSystem.InputActionAsset>(Dir + "Lab/Resources/HudControls.inputactions");
            Require<UnityEngine.UIElements.StyleSheet>(Dir + "Lab/Resources/HudFlight.uss");
            FjordBuild.Check();
            var report = BuildPipeline.BuildPlayer(new[] { FjordBuild.Path, ScenePath, Dir + "Ocean/Sunrise Ocean.unity" },
                "Builds/Windows/Azure Front.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Windows build failed");
        }

        public static void RenderReview()
        {
            FjordBuild.Check();
            bool original = PlayerSettings.enableFrameTimingStats;
            try
            {
                PlayerSettings.enableFrameTimingStats = true;
                BuildReview();
            }
            finally { PlayerSettings.enableFrameTimingStats = original; }
        }

        static void BuildReview()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { FjordBuild.Path, ScenePath, Dir + "Ocean/Sunrise Ocean.unity" },
                locationPathName = "Builds/RenderReview/Review.exe",
                target = BuildTarget.StandaloneWindows64,
                extraScriptingDefines = new[] { "AF_DIAGNOSTICS" }
            });
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Review build failed");
        }

        public static void VerifyAndBuild()
        {
            FlightChecks.Run();
            Windows();
        }
    }
}
