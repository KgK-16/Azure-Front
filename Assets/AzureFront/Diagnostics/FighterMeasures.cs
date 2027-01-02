#if UNITY_EDITOR
using AzureFront.Flight;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AzureFront.Lab
{
    public static class FighterMeasures
    {
        // Model-free controller diagnostics in a private physics scene.
        public static void Measure()
        {
            if (!Application.isBatchMode) throw new System.InvalidOperationException("Run diagnostics in batch mode.");
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            var prior = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            var obj = new GameObject("Instrumented body");

            var body = obj.AddComponent<Rigidbody>();
            var sim = scene.GetPhysicsScene();
            var previous = FighterGuidance.Mode;
            try
            {
                FighterGuidance.Mode = FighterGuidance.Scheme.Keyboard;
                foreach (string aircraft in new[] { "SeablazeFlight", "ReconFlight" })
                {
                    var f = new FighterFlight(body, AircraftData.Load(aircraft));
                    var guide = new FighterGuidance();
                    f.solver.Prepare();
                    try
                    {
                        foreach (string maneuver in new[] { "trim", "pull", "roll", "yaw", "stall", "engine", "wing", "store", "turn", "climb", "accelerate", "landing", "takeoff" })
                        {
                            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pitchOnly") >= 0 && maneuver != "pull" && maneuver != "trim") continue;
                            foreach (float speed in maneuver == "pull" ? new float[] { 100, 150, 200, 240 } : new[] { f.solver.data.speed_mps })
                            {
                                f.Spawn(Vector3.zero, 0);
                                body.linearVelocity = Vector3.forward * speed;
                                var sys = f.solver.systems;
                                bool runway = maneuver == "landing" || maneuver == "takeoff";
                                if (runway)
                                {
                                    sys.gearDown = true;
                                    sys.gear = 1;
                                    body.position = Vector3.up * (maneuver == "landing" ? 3 : 2.5f);
                                    body.linearVelocity = maneuver == "landing" ? new Vector3(0, -2, 65) : Vector3.zero;
                                    sys.braking = maneuver == "landing";
                                }
                                guide.Reset(body.rotation);
                                float peak = -999, low = 999, high = -999, residual = 0;
                                using var log = new FlightRecorder(aircraft + "-" + maneuver + "-" + speed);
                                for (int i = 0; i < 400; i++)
                                {
                                    bool hold = i >= 25 && i < 175;
                                    Vector3 command = maneuver == "pull" || maneuver == "stall" || maneuver == "climb" ? Vector3.right :
                                        maneuver == "roll" ? Vector3.up : maneuver == "yaw" ? Vector3.forward :
                                        maneuver == "turn" ? new Vector3(.35f, i < 49 ? .65f : 0, 0) : Vector3.zero;
                                    if (i == 25)
                                    {
                                        if (maneuver == "engine") f.solver.state[sys.profile.prop ? 5 : 6].failed = true;
                                        if (maneuver == "wing") sys.Detach(0, f.solver.state);
                                        if (maneuver == "store") sys.Drop(0);
                                    }
                                    if (maneuver == "accelerate" || maneuver == "climb" || maneuver == "takeoff") f.command.power = 1;
                                    if (maneuver == "landing") f.command.power = 0;
                                    if (maneuver == "takeoff" && body.linearVelocity.z > 62) { hold = true; command = Vector3.right; }
                                    sys.clearance = body.position.y;
                                    guide.Inject(hold ? command : Vector3.zero, maneuver != "stall");
                                    f.command.axes = guide.Command(f, .02f);
                                    f.Tick(.02f);
                                    if (runway) WheelContact.Step(f, _ => 0, 0, .02f);
                                    log.Write(f, guide.Demand, .02f);
                                    sim.Simulate(.02f);
                                    float alpha = f.solver.state[0].alpha;
                                    peak = Mathf.Max(peak, alpha);
                                    if (i >= 100 && i < 175) { low = Mathf.Min(low, alpha); high = Mathf.Max(high, alpha); }
                                    if (i >= 350) residual = Mathf.Max(residual, body.angularVelocity.magnitude);
                                }
                                Debug.Log($"AF MEASURE {aircraft} {maneuver} {speed} peak={peak:F2} hold={low:F2}..{high:F2} endRate={residual:F3} height={body.position.y:F1}");
                            }
                        }
                    }
                    finally { f.solver.Dispose(); }
                }
            }
            finally
            {
                FighterGuidance.Mode = previous;
                Physics.simulationMode = prior;
                Object.DestroyImmediate(obj);
            }
        }
    }
}
#endif
