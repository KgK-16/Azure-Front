#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using AzureFront.Combat;
using AzureFront.Flight;
using AzureFront.Sensors;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AzureFront.Lab
{
    // Batch-only two-aircraft fixture. No renderers, input devices or scene assets.
    public static class DuelProbe
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        public static void Run()
        {
            if (!Application.isBatchMode) throw new System.InvalidOperationException();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single).GetPhysicsScene();
            var mode = Physics.simulationMode;
            var old = FighterGuidance.Mode;
            try
            {
                Physics.simulationMode = SimulationMode.Script;
                FighterGuidance.Mode = FighterGuidance.Scheme.Keyboard;
                using var log = new StreamWriter("Logs/DuelProbe.csv");
                log.WriteLine("weapon,range,yaw,keys,flareTick,radarOffTick,mutual,owner,age,lockTicks,divertTick,lostTick,minCenterM,hp0,hp1,active,flareCount");
                foreach (var kind in new[] { WeaponRegistry.Find("Heat"), WeaponRegistry.Find("Active"), WeaponRegistry.Find("SemiActive") })
                {
                    foreach (int yaw in new[] { 0, 90, 180 })
                        foreach (int range in new[] { 1000, 3000, 5000 })
                            foreach (bool keys in new[] { false, true })
                                foreach (int flare in new[] { -1, 50 })
                                    Trial(scene, log, kind, range, yaw, keys, flare, -1, false);
                    Trial(scene, log, kind, 3000, 0, false, -1, 50, false);
                    Trial(scene, log, kind, 3000, 180, false, -1, -1, true);
                    Trial(scene, log, kind, 3000, 180, false, 50, -1, true);
                }
                foreach (int tick in new[] { 0, 10, 100, 200, 300, 400, 500 })
                    Trial(scene, log, WeaponRegistry.Find("Heat"), 3000, 0, false, tick, -1, false);
            }
            finally { Physics.simulationMode = mode; FighterGuidance.Mode = old; }
        }

        static void Trial(PhysicsScene scene, StreamWriter log, Round kind, int range, int yaw, bool keys, int flare, int off, bool mutual)
        {
            var root = new GameObject("Trial");
            T Make<T>() where T : Component
            {
                var obj = new GameObject(typeof(T).Name);
                obj.transform.SetParent(root.transform);
                return obj.AddComponent<T>();
            }
            Collider Volume(int slot)
            {
                var c = Make<SphereCollider>();
                c.isTrigger = true;
                c.radius = 1;
                return c;
            }
            var jets = new FighterFlight[2];
            try
            {
                var world = new FireRange(scene, null, null);
                var radar = new DetectionManager(null, 2, 2, split: 1, extra: 4);
                var pilot = new FighterGuidance[2];
                var poses = new FlightState[2];
                var boxes = new BoxCollider[2];
                var hp = new Vitality[2];
                for (int i = 0; i < 2; i++)
                {
                    var rb = Make<Rigidbody>();
                    var jet = jets[i] = new FighterFlight(rb, AircraftData.Load("TwinFin"));
                    jet.solver.Prepare();
                    jet.Spawn(Vector3.zero, i == 0 ? 0 : yaw);
                    jet.solver.systems.Rearm(kind);
                    rb.position = new Vector3(0, 3000, i * range);
                    rb.linearVelocity = rb.rotation * Vector3.forward * 150;
                    pilot[i] = new FighterGuidance();
                    pilot[i].Reset(rb.rotation);
                    boxes[i] = Make<BoxCollider>();
                    boxes[i].isTrigger = true;
                    boxes[i].size = new Vector3(9, 3, 13);
                    hp[i] = new Vitality { owner = i, hp = 500 };
                    world.BindActor(boxes[i], hp[i]);
                    radar.units[i] = DetectableComponent.Create(AzureFront.Flight.VehicleRegistry.Default(true), i);
                    radar.sensors[i] = SensorComponent.Create(AzureFront.Flight.VehicleRegistry.Default(true));
                }
                var ops = new CombatOperations(world, radar, 2, Volume, (_, _, _) => { }, jets[0].solver.systems);
                // Bypass fleet AI. Feed the second aircraft rack into the same release path.
                var type = typeof(CombatOperations);
                var racks = (Hardpoint[][])type.GetField("racks", Private).GetValue(ops);
                racks[1] = jets[1].solver.systems.racks;
                var active = (OrdnanceFlight[])type.GetField("active", Private).GetValue(ops);
                var decoy = type.GetMethod("Decoy", Private);
                var release = type.GetMethod("Release", Private);
                int n = mutual ? 2 : 1, count = 0;
                var shots = new OrdnanceFlight[n];
                int[] locks = { 0, 0 }, divert = { -1, -1 }, loss = { -1, -1 };
                float[] closest = { float.PositiveInfinity, float.PositiveInfinity };
                for (int t = 0; t < 4001; t++)
                {
                    int tick = t + DetectionManager.Period / 2;
                    for (int i = 0; i < 2; i++)
                    {
                        var rb = jets[i].body;
                        boxes[i].transform.SetPositionAndRotation(rb.worldCenterOfMass, rb.rotation);
                        poses[i] = new FlightState
                        {
                            position = rb.worldCenterOfMass,
                            rotation = rb.rotation,
                            velocity = rb.linearVelocity,
                            angularVelocity = rb.angularVelocity,
                            hullHp = hp[i].hp
                        };
                    }
                    if (t == off) ops.ToggleRadar();
                    ops.Observe(poses, tick);
                    ops.planeCenter = jets[0].body.centerOfMass;
                    if (t == 0 && mutual) radar.Step(0);
                    radar.Step(tick);
                    if (t == 0)
                        for (int i = 0; i < n; i++)
                        {
                            var s = poses[i];
                            if (i == 1) s.position -= s.rotation * jets[i].body.centerOfMass;
                            if (!(bool)release.Invoke(ops, new object[] { i, racks[i][0], s, radar.Contact(i, 1 - i), tick, false }))
                                throw new System.Exception($"Release rejected {kind} {range} {yaw} {i}");
                            if (i == 1) jets[i].solver.systems.Drop(0);
                            shots[i] = active[i];
                        }
                    if (t == flare && hp[1].hp > 0) { decoy.Invoke(ops, new object[] { 1 }); count++; }
                    world.Step(true);
                    for (int i = 0; i < n; i++)
                    {
                        var f = shots[i];
                        if (f.Age != t + 1) continue;
                        if (f.guide.Tracking) locks[i]++;
                        if (f.guide.Decoyed && divert[i] < 0) divert[i] = t;
                        if (f.guide.Lost && loss[i] < 0) loss[i] = t;
                        closest[i] = Mathf.Min(closest[i], Vector3.Distance(f.Position, poses[1 - i].position));
                    }
                    if (world.ActiveOrdnanceCount == 0) break;
                    for (int i = 0; i < 2; i++)
                    {
                        var jet = jets[i];
                        jet.solver.systems.clearance = jet.body.position.y;
                        bool turn = i == 1 && keys;
                        pilot[i].Inject(new Vector3(turn && t >= 50 && t < 175 ? 1 : 0, turn && t < 35 ? 1 : 0, 0), true);
                        jet.command.axes = pilot[i].Command(jet, .02f);
                        jet.command.power = .6f;
                        jet.Tick(.02f);
                    }
                    scene.Simulate(.02f);
                }
                for (int i = 0; i < n; i++)
                    log.WriteLine(System.FormattableString.Invariant($"{kind},{range},{yaw},{keys},{flare},{off},{mutual},{i},{shots[i].Age},{locks[i]},{divert[i]},{loss[i]},{closest[i]:F2},{hp[0].hp},{hp[1].hp},{shots[i].Active},{count}"));
                log.Flush();
            }
            finally
            {
                foreach (var jet in jets) jet?.solver.Dispose();
                Object.DestroyImmediate(root);
            }
        }
    }
}
#endif
