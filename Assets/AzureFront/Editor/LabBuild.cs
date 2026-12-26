using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using AzureFront.Flight;
using AzureFront.Lab;

namespace AzureFront.Editor
{
    public static class LabBuild
    {
        const string Dir = "Assets/AzureFront/";
        const string ScenePath = Dir + "FlightLab.unity";

        public static void Prepare()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lab = new GameObject("Azure Front").AddComponent<FlightLab>();
            lab.setup = ScriptableObject.CreateInstance<SpearSetup>();
            AssetDatabase.CreateAsset(lab.setup, Dir + "Spear.asset");
            lab.finish = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(lab.finish, Dir + "Surface.mat");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] {new EditorBuildSettingsScene(ScenePath, true)};
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Azure Front/Build Windows")]
        public static void Windows()
        {
            Prepare();
            FjordBuild.Check();
            var report = BuildPipeline.BuildPlayer(new[] { FjordBuild.Path, ScenePath, Dir+"Ocean/Sunrise Ocean.unity" },
                "Builds/Windows/Azure Front.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Windows build failed");
        }

        public static void VerifyAndBuild()
        {
            FlightChecks.Run();
            Windows();
        }
    }
}
