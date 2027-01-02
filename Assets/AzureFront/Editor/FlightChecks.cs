using AzureFront.Flight;
using AzureFront.Lab;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;

namespace AzureFront.Editor
{
    public static class FlightChecks
    {
        static void Check(bool ok, string description)
        {
            if (!ok) throw new System.Exception("FAIL " + description);
            Debug.Log("[AF CHECK] " + description);
        }

        static void CheckMount(GunMount mount, float yawRate, float pitchRate, float ceiling)
        {
            const float dt = 0.02f;
            // Aim over the side to measure slew without hitting the radar.
            Vector3 aft = mount.Axis + new Vector3(0, 40, -50);
            Vector2 a = mount.Step(new Vector2(90, 0), aft, dt);
            Check(Mathf.Abs(a.x - 90 - yawRate * dt) < 0.001f && Mathf.Abs(a.y - pitchRate * dt) < 0.001f, $"traverse {yawRate}, lift {pitchRate} deg/s");
            for (int i = 0; i < 200; i++) a = mount.Step(a, mount.Axis + Vector3.up * 70, dt);
            Check(Mathf.Abs(a.y - ceiling) < 0.01f, $"upper stop {a.y:F2}");
            float min = 0, max = -90;
            for (int i = 0; i < 360; i += 2)
            {
                var target = NavigationSphere.Bearing(i) * 70 + Vector3.down * 50;
                for (int j = 0; j < 7; j++)
                {
                    var b = mount.Step(a, target, dt);
                    CheckTravel(a, b);
                    a = b;
                }
                min = Mathf.Min(min, a.y); max = Mathf.Max(max, mount.Floor(a.x));
            }
            Check(min < 0 && max > 0, $"clearance, min {min:F2}, raised limit {max:F2}");
            Vector3 point = new Vector3(0.8f, 0.6f, 0) * 71.5f;
            for (int i = 0; i < 650; i++) a = mount.Step(a, point, dt);
            var hit = NavigationSphere.Exit(mount.Joint(a.x), GunMount.Direction(a), 71.5f);
            Check(Vector3.Distance(hit, point) < 0.005f, $"convergence error {Vector3.Distance(hit, point):F5} m");
            void CheckTravel(Vector2 before, Vector2 after)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(before.x, after.x)) > yawRate * dt + 0.001f ||
                   Mathf.Abs(after.y - before.y) > pitchRate * dt + 0.001f || after.y + 0.001f < mount.Floor(after.x))
                    throw new System.Exception($"Mount limit {before} -> {after}");
            }
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new System.Exception("Run in a separate Unity batch process.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var setup = Object.Instantiate(AssetDatabase.LoadAssetAtPath<SpearSetup>("Assets/AzureFront/Lab/Resources/Spear.asset"));
            var oldMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            try
            {
                var sim = scene.GetPhysicsScene();
                FighterChecks.Run(sim);
                CombatChecks.Run(sim, setup);
                CheckMount(GunMount.Main, 20, 40, 45);
                CheckMount(GunMount.Defence, 60, 80, 90);
                float yaw = 125, pitch = 20;
                var eye = ChaseCamera.Orbit(ref yaw, ref pitch, Vector2.zero);
                var raised = ChaseCamera.Orbit(ref yaw, ref pitch, Vector2.up * 10);
                Check((raised * Vector3.forward).y > (eye * Vector3.forward).y, "inverted orbit");
                pitch = 0;
                var start = ChaseCamera.Orbit(ref yaw, ref pitch, Vector2.zero);
                var last = start;
                for (int i = 1; i <= 360; i++)
                {
                    var q = ChaseCamera.Orbit(ref yaw, ref pitch, Vector2.down * 6.25f);
                    if (Quaternion.Angle(last, q) > 1.01f) throw new System.Exception("Orbit flip at " + i);
                    if (i == 90 || i == 270) Check(Vector3.Dot(q * Vector3.forward, i == 90 ? Vector3.down : Vector3.up) > 0.99999f, "pole " + i);
                    last = q;
                }
                Check(Quaternion.Angle(last, start) < 0.05f, "continuous 360 degree orbit");
                Check(Vector3.Distance(NavigationSphere.Bearing(90), Vector3.right) < 0.001f, "east = 090");
                Vector3 marker = NavigationSphere.Surface(Vector3.zero, 63, new Vector3(3, 4, 0));
                Check(Mathf.Abs(marker.magnitude - 63) < 0.001f && marker.y > 50, "3D velocity on sphere");
                var go = new GameObject("Test");
                go.transform.position = Vector3.up * setup.initialAltitude;
                setup.FitHull(go.AddComponent<BoxCollider>());
                var rb = go.AddComponent<Rigidbody>();
                var flight = new SpearFlight(rb, setup);
                Check(rb.mass == 4000000 && setup.cruiseKmh == 200 && setup.maximumKmh == 275 && Mathf.Abs(setup.length - 98.15f) < .001f && setup.ceiling == 3000, "Spear.asset");
                Vector2 nozzle = Vector2.zero;
                for (int i = 0; i < 3000; i++)
                    nozzle = Turbine.Move(nozzle, Vector2.right * 180, 15, setup.pivotRate * 0.02f);
                Check(Mathf.Abs(nozzle.x - 120) < 0.01f, $"tilt at 60 s {nozzle.x:F3}");
                nozzle = Turbine.Move(nozzle, new Vector2(150, 90), setup.YawLimit(0), 180);
                Check(nozzle.x <= 120 && nozzle.y < 20 && nozzle.y > 0, $"side limit {nozzle.y:F2}");
                Check(Vector3.Dot(Turbine.Rotation(90, 0) * Vector3.forward, Vector3.up) > 0.999f, "vertical thrust");
                PilotCommand cmd = default;
                FlightState Tick(int n)
                {
                    for (int i = 0; i < n; i++) { flight.Step(cmd, 0.02f); sim.Simulate(0.02f); }
                    return flight.Read();
                }
                var hover = Tick(300);
                Check(hover.tilt == Vector4.zero && hover.swivel == Vector4.zero, "horizontal start");
                Check(Mathf.Abs(hover.position.y - setup.initialAltitude) < 0.05f, $"hover {hover.position.y:F3} m");
                cmd.sight = Vector3.right;
                var locked = Tick(15);
                cmd.freeLook = true;
                cmd.yaw = 1;
                cmd.sight = Vector3.left;
                var watched = Tick(125);
                Check(watched.mainGun == locked.mainGun && watched.defenceGun == locked.defenceGun &&
                      Quaternion.Angle(watched.rotation, locked.rotation) > 0.1f, "hold both mounts during turn");
                cmd.freeLook = false;
                var resumed = Tick(1);
                Check(resumed.mainGun != locked.mainGun && resumed.defenceGun != locked.defenceGun &&
                      Mathf.Abs(Mathf.DeltaAngle(resumed.mainGun.x, locked.mainGun.x)) < 0.401f &&
                      Mathf.Abs(Mathf.DeltaAngle(resumed.defenceGun.x, locked.defenceGun.x)) < 1.201f, "release at drive rates");
                cmd = new PilotCommand { reset = -1 };
                Tick(2);
                cmd = default;
                Tick(1);
                cmd.throttle = 1;
                var before = Tick(1999);
                var cruise = Tick(1);
                Debug.Log($"[AF CHECK] t=39.98 {before.velocity.z * 3.6f:F4} t=40 {cruise.velocity.z * 3.6f:F4} km/h, y {cruise.position.y:F2}");
                var timed = Tick(1);
                Check(timed.cruiseReached && timed.accelerationTime == 40f, "stopwatch 40 s");
                var steady = Tick(10000);
                Check(Mathf.Abs(steady.velocity.z * 3.6f - setup.maximumKmh) < .1f, "level full power after 240 s");
                cmd.ReleaseAxes();
                cmd.failures = 2;
                var fault = Tick(25);
                float rate = rb.angularVelocity.y;
                Check(fault.enginePower.y == 0 && fault.enginePower.w > 0 && rate < 0, $"left fault yaw {rate:F6}");
                cmd = new PilotCommand { reset = 1 };
                var reset = Tick(5);
                Check(reset.engineHp.y == setup.engineHp && reset.velocity.magnitude < 0.05f, "reset");
                cmd.failures = 2;
                Tick(50);
                Check(rb.angularVelocity.magnitude < 0.001f, "zero throttle fault has no scripted turn");
                cmd.yaw = 1;
                var idle = Tick(50);
                Check(idle.enginePower == Vector4.zero && idle.velocity.magnitude < 0.01f, "zero throttle steering");
                cmd = new PilotCommand { reset = 2 };
                Tick(1);
                cmd.throttle = 1;
                Tick(12001);
                cmd.throttle = 0;
                cmd.failures = 8;
                Tick(25);
                Check(rb.angularVelocity.y > 0 && Mathf.Abs(rate + rb.angularVelocity.y) < 0.001f, $"mirrored fault yaw {rb.angularVelocity.y:F6}");
                cmd = new PilotCommand { reset = 3 };
                Tick(2);
                cmd.climb = 1;
                cmd.throttle = 1;
                Tick(90);
                cmd.ReleaseAxes();
                cmd.yaw = 1;
                cmd.roll = 1;
                var bank = Tick(150);
                Debug.Log($"[AF CHECK] turn swivel {bank.swivel} tilt {bank.tilt}");
                cmd.ReleaseAxes();
                var hold = Tick(1200);
                float heading = hold.rotation.eulerAngles.y;
                float roll = Mathf.DeltaAngle(0, bank.rotation.eulerAngles.z);
                Debug.Log($"[AF CHECK] h {hold.position.y:F1}/{hold.altitude:F1} yaw {heading:F1}/{hold.heading:F1} bank {roll:F1} level {hold.rotation.eulerAngles.z:F2}");
                Check(before.velocity.z * 3.6f < 200 && cruise.velocity.z * 3.6f >= 200 && cruise.velocity.z * 3.6f < 200.03f, "cross 200 km/h on tick 2000");
                Check(roll < -1 && Mathf.Abs(Mathf.DeltaAngle(hold.rotation.eulerAngles.z, 0)) < 1, "bank and recovery");
                Check(Mathf.Abs(hold.position.y - hold.altitude) < 1 && Mathf.Abs(Mathf.DeltaAngle(heading, hold.heading)) < 1, "course and altitude hold");
                cmd.instructor++;
                Check(!Tick(5).assist, "manual");
                cmd = new PilotCommand { reset = 5 };
                Tick(2);
                cmd.instructor++;
                Tick(2);
                cmd.tilt = 1;
                cmd.swivel = 1;
                var deflected = Tick(50);
                Vector2 actual = new(deflected.tilt.y, deflected.swivel.y);
                Check(Mathf.Abs(actual.magnitude - 2f) < 0.01f, $"combined travel in one second {actual.magnitude:F3}");
                cmd.failures = 2;
                var stuck = Tick(50);
                Check(stuck.tilt.y == deflected.tilt.y && stuck.enginePower.y == 0 && stuck.tilt.w > deflected.tilt.w, "disabled joint");
                cmd = new PilotCommand { reset = 4 };
                setup.mass.kilograms *= 2;
                setup.mass.Apply(rb);
                Tick(2);
                cmd.throttle = 1;
                var heavy = Tick(2000);
                Check(Mathf.Abs(heavy.velocity.z * 3.6f - 118.58f) < 1, $"8000 t {heavy.velocity.z * 3.6f:F2} km/h");
                Debug.Log("[AF CHECK] PASS");
            }
            finally
            {
                Physics.simulationMode = oldMode;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Object.DestroyImmediate(setup);
            }
        }
    }
}
