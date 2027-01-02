#if UNITY_EDITOR
using System;
using System.IO;
using AzureFront.Flight;
using UnityEngine;
using UnityEditor.SceneManagement;

namespace AzureFront.Lab
{
    // One row per physics step. Poses and velocities precede integration.
    public static class EnvelopeProbe
    {
        // Instantaneous balance at fixed speed and thrust, excluding axial acceleration.
        static void Balance(StationFlight s, string name)
        {
            float a = 0, b = 0;
            Vector2 Evaluate(float incidence, float command)
            {
                s.Reset();
                var q = Quaternion.Euler(-incidence, 0, 0);
                for (int j = 2; j <= 3; j++)
                {
                    var p = s.data.stations[j];
                    s.state[j].deflection = p.trim_deg + command * p.mix.x - Mathf.Abs(command * p.mix.x) * p.trim_deg / p.limit_deg;
                }
                s.Step(Quaternion.Inverse(q) * Vector3.forward * 240, Vector3.zero, s.data.com, 3000,
                    new Stick { axes = new Vector3(command, 0, 0), power = s.data.throttle }, .02f);
                return new Vector2((q * s.Force).y / (s.data.kg * 9.81f) - 1, s.Moment.x / s.data.inertia.x);
            }
            for (int j = 0; j < 7; j++)
            {
                var v = Evaluate(a, b);
                var x = (Evaluate(a + .01f, b) - v) / .01f;
                var y = (Evaluate(a, b + .001f) - v) / .001f;
                float det = x.x * y.y - y.x * x.y;
                a -= (v.x * y.y - v.y * y.x) / det;
                b -= (x.x * v.y - x.y * v.x) / det;
            }
            var error = Evaluate(a, b);
            Debug.Log($"AF BALANCE {name} incidence={a:F4} pitch={b:F4} tail={s.state[2].deflection:F3} residual={error.magnitude:F6}");
        }

        // Static sweeps isolate the available normal load from controller response.
        static void Sweep(StationFlight s, string name)
        {
            foreach (int height in new[] { 500, 3000, 6000 })
                foreach (float fraction in new[] { 1, .75f, .5f, .25f })
                    foreach (int flap in s.data.profile.highLift ? new[] { 0, 1 } : new[] { 0 })
                    {
                        float best = 0;
                        for (int angle = -3; angle <= 18; angle++)
                        {
                            s.Reset();
                            var sys = s.systems;
                            sys.flap = flap;
                            var q = Quaternion.Euler(-angle, 0, 0);
                            s.Step(Quaternion.Inverse(q) * Vector3.forward * 100, Vector3.zero, s.data.com, height, default, .02f);
                            best = Mathf.Max(best, (q * s.Force).y);
                        }
                        float weight = (s.data.kg - s.systems.fuel * .803f * (1 - fraction)) * 9.81f;
                        Debug.Log($"AF SWEEP {name} alt={height} fuel={fraction} flap={flap} peak100={best / weight:F2}g liftSpeed={100 * Mathf.Sqrt(weight / best):F1}");
                    }
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Batch only");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prior = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            var old = FighterGuidance.Mode;
            try
            {
                var sim = scene.GetPhysicsScene();
                FighterGuidance.Mode = FighterGuidance.Scheme.Keyboard;
                using var output = new StreamWriter("Logs/Envelope.csv");
                output.WriteLine("aircraft,scenario,control,t,speed,height,vy,nose,bank,heading,alpha,g,pitch,roll,yaw,pReq,rReq,yReq,pCmd,rCmd,yCmd,tail,aileron,rudder,wingN,tailN,moment,mass,contact,gear,locked,slip");
                foreach (var name in new[] { "SeablazeFlight", "ReconFlight" })
                    foreach (var test in new[] { "trim", "pull", "roll", "yaw", "stall", "engine", "wing", "store", "turn", "climb", "accelerate", "landing", "takeoff", "fast", "fastPull", "fastRoll", "fastYaw", "departure", "approach", "sustained", "level", "rotation" })
                        foreach (var mode in new[] { "on", "off", "direct", "noTrim" })
                        {
                            bool fast = test.StartsWith("fast");
                            if (mode == "direct" && !(fast || test == "pull" || test == "roll" || test == "yaw" || test == "accelerate")) continue;
                            if (mode == "noTrim" && test != "fast" && test != "accelerate") continue;
                            var rb = new GameObject("Probe").AddComponent<Rigidbody>();
                            var flight = new FighterFlight(rb, AircraftData.Load(name));
                            var s = flight.solver;
                            s.Prepare();
                            try
                            {
                                if (test == "fast" && mode == "on") { Balance(s, name); Sweep(s, name); }
                                var guide = new FighterGuidance();
                                flight.Spawn(Vector3.zero, 0);
                                var sys = s.systems;
                                bool landing = test == "landing", launch = test == "takeoff", ground = launch || landing;
                                bool departure = test == "departure", approach = test == "approach";
                                ground |= departure || approach;
                                if (ground)
                                {
                                    sys.gearDown = true;
                                    sys.gear = 1;
                                    rb.position = Vector3.up * (landing ? 3 : 2.5f);
                                    rb.linearVelocity = landing ? new Vector3(0, -2, 65) : Vector3.zero;
                                    sys.braking = landing;
                                    if (approach)
                                    {
                                        sys.gearDown = false;
                                        sys.gear = 0;
                                        rb.position = Vector3.up * 55;
                                        rb.linearVelocity = new Vector3(0, -3, sys.profile.prop ? 78 : 101);
                                    }
                                }
                                if (fast || test == "stall") rb.linearVelocity = Vector3.forward * (fast ? 240 : 85);
                                guide.Reset(rb.rotation);
                                int ticks = test == "accelerate" ? 3000 : ground ? 1000 : 500;
                                if (departure || approach || test == "level" || test == "sustained") ticks = approach ? 2500 : 1500;
                                bool airborne = false;
                                for (int i = 0; i < ticks; i++)
                                {
                                    bool hold = i >= 25 && i < 175;
                                    Vector3 input = test == "pull" || test == "fastPull" || test == "climb" || test == "stall" ? Vector3.right :
                                        test == "roll" || test == "fastRoll" ? Vector3.up :
                                        test == "yaw" || test == "fastYaw" ? Vector3.forward :
                                        test == "turn" ? new Vector3(.35f, i < 49 ? .65f : 0, 0) : Vector3.zero;
                                    if (!hold && !(test == "stall" && i >= 175 && i < 275)) input = Vector3.zero;
                                    if (i == 25)
                                    {
                                        if (test == "engine") s.state[sys.profile.prop ? 5 : 6].failed = true;
                                        if (test == "wing") sys.Detach(0, s.state);
                                        if (test == "store") sys.Drop(0);
                                    }
                                    if (test == "accelerate" || launch || test == "climb") flight.command.power = 1;
                                    if (landing || test == "stall") flight.command.power = 0;
                                    if (launch && rb.linearVelocity.z > 62) input = Vector3.right;
                                    if (test == "rotation") input = i >= 25 && i < 300 ? Vector3.up : Vector3.zero;
                                    if (test == "sustained")
                                    {
                                        float bankError = Mathf.DeltaAngle(-rb.rotation.eulerAngles.z, 40);
                                        input = new Vector3(Mathf.Clamp01(.1f - rb.linearVelocity.y * .06f), Mathf.Clamp(bankError * .02f, -1, 1), 0);
                                        flight.command.power = .45f;
                                    }
                                    if (test == "level")
                                    {
                                        flight.command.power = 1;
                                        input = Vector3.right * Mathf.Clamp((3000 - rb.position.y) * .002f - rb.linearVelocity.y * .02f, -.12f, .12f);
                                    }
                                    if (departure)
                                    {
                                        flight.command.power = 1;
                                        if (rb.position.y > 8) airborne = true;
                                        if (airborne) sys.gearDown = false;
                                        input = rb.linearVelocity.z > 65 ? Vector3.right * Mathf.Clamp((10 - rb.linearVelocity.y) * .065f, -.5f, .55f) : Vector3.zero;
                                    }
                                    if (approach)
                                    {
                                        sys.gearDown = true;
                                        if (sys.wheels[0].compression > 0 || sys.wheels[1].compression > 0) sys.braking = true;
                                        float approachSpeed = sys.profile.prop ? 78 : 101;
                                        flight.command.power = sys.braking ? 0 : Mathf.Clamp01(.26f + (approachSpeed - rb.linearVelocity.z) * .06f);
                                        float descent = Mathf.Lerp(-1.3f, -4, Mathf.InverseLerp(4, 16, rb.position.y));
                                        input = sys.braking ? Vector3.zero : Vector3.right * Mathf.Clamp((descent - rb.linearVelocity.y) * .22f, -.45f, .65f);
                                    }
                                    sys.clearance = rb.position.y;
                                    guide.Inject(input, mode == "on" || mode == "noTrim");
                                    guide.SkipTrim = mode == "noTrim";
                                    var cmd = guide.Command(flight, .02f);
                                    flight.command.axes = mode == "direct" ? input : cmd;
                                    flight.Tick(.02f);
                                    if (ground) WheelContact.Step(flight, _ => 0, 0, .02f);
                                    var q = rb.rotation;
                                    var v = rb.linearVelocity;
                                    var w = Quaternion.Inverse(q) * rb.angularVelocity * Mathf.Rad2Deg;
                                    var d = guide.Demand * Mathf.Rad2Deg;
                                    var c = flight.command.axes;
                                    var forward = q * Vector3.forward;
                                    float nose = Mathf.Asin(Mathf.Clamp(forward.y, -1, 1)) * Mathf.Rad2Deg;
                                    float bank = Mathf.Atan2(-(q * Vector3.right).y, (q * Vector3.up).y) * Mathf.Rad2Deg;
                                    float head = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                                    float slip = Mathf.Asin(Mathf.Clamp(Vector3.Dot(q * Vector3.right, v.normalized), -1, 1)) * Mathf.Rad2Deg;
                                    var a = s.state;
                                    float compression = sys.wheels[0].compression + sys.wheels[1].compression + sys.wheels[2].compression;
                                    output.WriteLine(FormattableString.Invariant($"{name},{test},{mode},{i * .02f:F2},{v.magnitude},{rb.position.y},{v.y},{nose},{bank},{head},{a[0].alpha},{sys.load},{-w.x},{-w.z},{w.y},{d.x},{d.y},{d.z},{c.x},{c.y},{c.z},{a[2].deflection},{a[0].deflection},{a[4].deflection},{a[0].force.y + a[1].force.y},{a[2].force.y + a[3].force.y},{-s.Moment.x},{rb.mass},{compression},{sys.gear},{sys.Locked},{slip}"));
                                    if (rb.position.y <= 1) break;
                                    sim.Simulate(.02f);
                                }
                            }
                            finally { s.Dispose(); UnityEngine.Object.DestroyImmediate(rb.gameObject); }
                        }
            }
            finally { FighterGuidance.Mode = old; Physics.simulationMode = prior; }
        }
    }
}
#endif
