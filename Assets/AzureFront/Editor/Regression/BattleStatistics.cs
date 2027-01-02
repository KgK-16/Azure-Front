using System;
using AzureFront.Combat;
using AzureFront.Match;
using AzureFront.Flight;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using NUnit.Framework;

namespace AzureFront.Editor
{
    public sealed class BattleStatistics
    {
        public struct Score
        {
            public int tick, shots, lost;
            public float separation;
            public string result, health;
        }
        static Score Run(int seed, bool effects, int limit)
        {
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, Application.isBatchMode ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var prior = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            var setup = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<SpearSetup>("Assets/AzureFront/Lab/Resources/Spear.asset"));
            try
            {
                var rules = new SkirmishRules { mapId = MapRegistry.SeaId };
                var battle = new FjordDuel(null, rules, seed);
                var ships = new SpearFlight[battle.Count];
                var poses = new FlightState[battle.Count];
                var range = new FireRange(Physics.defaultPhysicsScene, ships, setup) { Rules = rules, RecordTraces = effects };
                for (int i = 0; i < ships.Length; i++)
                {
                    var go = new GameObject("Test carrier");
                    go.transform.position = battle.spawn[i];
                    setup.hullHp = rules.Fleet(i).hull;
                    setup.FitHull(go.AddComponent<BoxCollider>());
                    var body = go.AddComponent<Rigidbody>();
                    ships[i] = new SpearFlight(body, setup, battle.bearing + 180 * battle.Team(i));
                    go.AddComponent<HullImpact>().ship = ships[i];
                    range.BindShip(i, go.transform);
                }
                var water = new GameObject("Sea").AddComponent<BoxCollider>();
                water.size = new Vector3(80000, 10, 80000);
                water.center = Vector3.down * 5;
                var local = new LocalCombat(null, battle.spawn[0], range, battle);
                var world = new BattleWorld(ships, poses, range, local);
                var commands = new PilotCommand[1];
                var s = new Score { separation = float.PositiveInfinity };
                while (world.Tick < limit && battle.Result == null)
                {
                    world.Step(commands);
                    Physics.Simulate(SimulationTime.Step);
                    for (int i = 0; i < range.frame.events.Count; i++)
                    {
                        var e = range.frame.events[i];
                        if (e.kind == BattleEventKind.Launched) s.shots++;
                        if (e.kind == BattleEventKind.Lost && e.module == (int)HitPart.Missile) s.lost++;
                    }
                    for (int i = 0; i < poses.Length; i++)
                        for (int j = 0; j < i; j++)
                            if (battle.Team(i) == battle.Team(j) && poses[i].hullHp > 0 && poses[j].hullHp > 0)
                                s.separation = Mathf.Min(s.separation, Vector3.Distance(poses[i].position, poses[j].position));
                }
                s.tick = world.Tick; s.result = battle.Result;
                foreach (var pose in poses) s.health += pose.hullHp + "/";
                Debug.Log($"AF STATS {seed} {effects} {s.tick} {s.result ?? "TIMEOUT"} {s.health} {s.lost}/{s.shots} {s.separation:F2}");
                return s;
            }
            finally
            {
                Physics.simulationMode = prior;
                UnityEngine.Object.DestroyImmediate(setup);
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
                if (scene.IsValid() && previous.IsValid()) EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void TwentyBattles()
        {
            int lost = 0, shots = 0, unfinished = 0;
            float closest = float.PositiveInfinity;
            int shortest = int.MaxValue, longest = 0;
            for (int i = 0; i < 20; i++)
            {
                var score = Run(851 + i, false, 150000);
                if (score.result == null) unfinished++;
                lost += score.lost; shots += score.shots;
                closest = Mathf.Min(closest, score.separation);
                shortest = Math.Min(shortest, score.tick);
                longest = Math.Max(longest, score.tick);
            }
            Assert.That(unfinished, Is.Zero);
            Assert.That(closest, Is.GreaterThan(10));
            Assert.That(shortest, Is.GreaterThan(500));
            Assert.That(longest, Is.LessThan(150000));
            Assert.That(shots, Is.Positive);
            Assert.That(lost / (float)shots, Is.InRange(.01f, .99f));
        }

        [Test]
        public void PresentationParity()
        {
            var a = Run(851, false, 150000);
            var b = Run(851, true, 150000);
            Assert.That(a.result, Is.Not.Null);
            Assert.That(b.tick, Is.EqualTo(a.tick));
            Assert.That(b.health, Is.EqualTo(a.health));
        }
    }
}
