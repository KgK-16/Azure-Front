using AzureFront.Combat;
using AzureFront.Flight;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AzureFront.Editor
{
    public sealed class ReviewTests
    {
        SimulationMode old;
        Scene scene, previous;
        SpearSetup setup;
        [SetUp]
        public void Open()
        {
            old = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            previous = SceneManager.GetActiveScene();
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            setup = Object.Instantiate(AssetDatabase.LoadAssetAtPath<SpearSetup>("Assets/AzureFront/Lab/Resources/Spear.asset"));
        }
        [TearDown]
        public void Close()
        {
            Physics.simulationMode = old;
            Object.DestroyImmediate(setup);
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            if (scene.IsValid() && previous.IsValid()) EditorSceneManager.CloseScene(scene, true);
        }
        [Test] public void EngineShielding() => CombatChecks.EngineDamage(scene.GetPhysicsScene(), setup);
        [Test] public void RadarAndIncomingMissile() => CombatChecks.RadarAndLead();
        [Test] public void Segments() => SegmentChecks.Run(scene.GetPhysicsScene(), setup);
        [Test] public void Combat() => CombatChecks.Run(scene.GetPhysicsScene(), setup);
        [Test] public void Fighter() => FighterChecks.Run(scene.GetPhysicsScene());
        [Test] public void Guidance() => GuidanceChecks.SensorIsolation();
        [Test] public void Service() => LocalCombatChecks.DiagnoseSupply();
    }
}
