using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using AirFront.Flight;
using AirFront.Lab;

namespace AirFront.Editor
{
    public static class LabBuild
    {
        const string Dir = "Assets/AirFront/";
        const string ScenePath = Dir + "FlightLab.unity";

        public static void Prepare()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lab = new GameObject("Air Front").AddComponent<FlightLab>();
            lab.setup = ScriptableObject.CreateInstance<SpearSetup>();
            AssetDatabase.CreateAsset(lab.setup, Dir + "Spear.asset");
            lab.finish = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(lab.finish, Dir + "Surface.mat");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] {new EditorBuildSettingsScene(ScenePath, true)};
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Air Front/Build Windows")]
        public static void Windows()
        {
            Prepare();
            var report = BuildPipeline.BuildPlayer(new[] { ScenePath },
                "Builds/Windows/Air Front.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Windows build failed");
        }

        public static void VerifyAndBuild()
        {
            FlightChecks.Run();
            Windows();
        }
    }
}
