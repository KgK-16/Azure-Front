using System;
using AzureFront.Flight;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace AzureFront.Editor
{
    public sealed class FighterChecks : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) => Validate();

        [MenuItem("Azure Front/Check fighter tables")]
        public static void Validate()
        {
            var info = new System.Diagnostics.ProcessStartInfo("python", "-B -X utf8 Tools/BakeFighter.py --check")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
            using var p = System.Diagnostics.Process.Start(info);
            string errors = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0) throw new BuildFailedException(errors);
        }

        static void Check(bool ok, string detail)
        {
            if (!ok) throw new Exception("FAIL fighter " + detail);
            Debug.Log("[FIGHTER] " + detail);
        }

        public static void Run(PhysicsScene sim)
        {
            Validate();
            var data = AircraftData.Load();
            // Isolated half-wing with 5 degree spacing, independent of production tuning.
            var example = new AircraftData.Polar { cl = new float[72], cd = new float[72] };
            example.cl[38] = .9f;
            example.cl[39] = 1.1f;
            example.cd[38] = .065f;
            example.cd[39] = .12f;
            using var sample = new StationFlight(new AircraftData
            {
                stations = new[] { new AircraftData.Station { area_m2 = 10, trim_deg = 12.5f, limit_deg = 20, effect = 1 } },
                polars = new[] { example },
                air = new[] { new AircraftData.Point { rho_kg_m3 = 1.225f }, new AircraftData.Point { alt_m = 1 } }
            });
            sample.Step(Vector3.forward * 100, Vector3.zero, Vector3.zero, 0, default, .02f);
            var load = new Vector2(sample.Force.y, -sample.Force.z);
            Check(Mathf.Abs(load.x - 61250) < .01f && Mathf.Abs(load.y - 5665.625f) < .01f, $"fixture {load:F4}");
            foreach (var polar in data.polars)
            {
                Check((polar.Sample(-180.001f) - polar.Sample(179.999f)).magnitude < .0001f &&
                    polar.Sample(-10).x < 0 && polar.Sample(14.5f).x < polar.Sample(15).x &&
                    polar.Sample(15.5f).x < polar.Sample(15).x, "polar seam, sign and peak");
            }
            var wing = data.polars[data.stations[0].index];
            foreach (float x in new[] { -10, 0, 10, 14, 15, 16, 18, 22, 30, 90, 180 })
                Debug.Log($"[FIGHTER] incidence {x} CL/CD {wing.Sample(x):F4}");
            Check(wing.Sample(22).x < wing.Sample(15).x && wing.Sample(22).y > wing.Sample(15).y, "stall");
            using var s = new StationFlight(data);
            s.Prepare();
            var v = Vector3.forward * data.speed_mps;
            Vector3 Evaluate(Vector3 air, Vector3 input = default, Vector3 rate = default, int off = -1)
            {
                s.Reset();
                if (off >= 0) s.state[off].integrity = 0;
                s.Step(air, rate, data.com, data.alt_m, new Stick { axes = input, power = data.throttle }, .02f);
                for (int i = 0; i < s.state.Length; i++)
                {
                    var a = s.state[i];
                    var flow = air + Vector3.Cross(rate, data.stations[i].position - data.com);
                    if (!float.IsFinite(a.force.sqrMagnitude) || Vector3.Dot(flow, a.drag) > .01f ||
                        Mathf.Abs(Vector3.Dot(flow.normalized, a.lift.normalized)) > .0001f ||
                        (i == off && a.force != Vector3.zero)) throw new Exception("FAIL force " + i);
                }
                return s.Moment;
            }
            Evaluate(Vector3.zero);
            Check(s.state[0].force == Vector3.zero && s.state[6].force.z > 0, "static");
            Evaluate(Vector3.right * 80);
            Check(s.state[0].force == Vector3.zero, "spanwise");
            Evaluate(-v);
            Evaluate(Vector3.zero, rate: Vector3.up);
            Check(s.state[4].force.magnitude > 0, "rotation at rest");
            var m = Evaluate(v);
            {
                var changed = AircraftData.Load();
                for (int i = 0; i < changed.hull.Length; i++) changed.hull[i].cd *= 2;
                using var test = new StationFlight(changed);
                test.Step(v, Vector3.zero, data.com, data.alt_m, new Stick { power = data.throttle }, .02f);
                Check(Mathf.Abs(test.state[8].drag.z - 2 * s.state[8].drag.z) < .1f,
                    $"Double drag body N {s.state[8].drag.z} -> {test.state[8].drag.z}");
            }
            Check(s.state[0].lift.y > 0 && s.state[0].force == s.state[1].force &&
                Mathf.Abs(m.z) + Mathf.Abs(m.y) < .1f, $"symmetric {s.Force:F3} Nm {m:F3}");
            float pitch = Evaluate(v, Vector3.right).x, roll = Evaluate(v, Vector3.up).z, yaw = Evaluate(v, Vector3.forward).y;
            Check(pitch < 0 && roll < 0 && yaw > 0, $"pitch roll yaw Nm {pitch} {roll} {yaw}");
            var side = v + Vector3.right * 6;
            float both = Evaluate(side).y, one = Evaluate(side, off: 4).y;
            Check(both > one && one > 0, $"side restoring Nm {both} single {one}");
            float damping = Evaluate(v, rate: Vector3.forward * .1f).z;
            Check(damping < 0 && s.state[0].alpha > s.state[1].alpha,
                $"roll damping Nm {damping} incidence {s.state[0].alpha} {s.state[1].alpha}");
            foreach (int i in new[] { 0, 6 })
            {
                float left = Evaluate(v, off: i)[i == 0 ? 2 : 1], right = Evaluate(v, off: i + 1)[i == 0 ? 2 : 1];
                Check(left * right < 0 && Mathf.Abs(left + right) < .1f, $"loss {i} L/R Nm {left} {right}");
            }
            s.Reset();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) s.Step(v, Vector3.zero, data.com, data.alt_m, default, .02f);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Check(allocated == 0, $"1000 warmed solver ticks allocated {allocated} managed bytes");
            var rb = new GameObject("Trim").AddComponent<Rigidbody>();
            var flight = new FighterFlight(rb, data);
            flight.Spawn(Vector3.zero, 0);
            flight.wind = Vector3.left * 6;
            flight.Tick(.02f);
            Check(Mathf.Abs(flight.solver.Moment.y - both) < 1, "wind");
            sim.Simulate(.02f);
            flight.wind = Vector3.zero;
            flight.Spawn(Vector3.zero, 0);
            float ds = 0, dh = 0, bank = 0;
            for (int i = 0; i < 1000; i++)
            {
                flight.Tick(.02f);
                sim.Simulate(.02f);
                ds = Mathf.Max(ds, Mathf.Abs(rb.linearVelocity.magnitude / data.speed_mps - 1) * 100);
                dh = Mathf.Max(dh, Mathf.Abs(rb.position.y - data.alt_m));
                bank = Mathf.Max(bank, Mathf.Abs(Mathf.DeltaAngle(0, rb.rotation.eulerAngles.z)));
            }
            Check(ds < 5 && dh < 50 && bank < 5, $"20s max speed % {ds:F6} altitude m {dh:F6} bank deg {bank:F6}");
            float peak = 0;
            for (int i = 0; i < 400; i++)
            {
                flight.command.axes.x = i < 50 ? 1 : i < 70 ? -1 : 0;
                flight.Tick(.02f);
                sim.Simulate(.02f);
                peak = Mathf.Max(peak, flight.solver.state[0].alpha);
                if (i % 50 == 49)
                    Debug.Log($"[FIGHTER] pull {i + 1} {flight.solver.state[0].alpha:F2} speed {rb.linearVelocity.magnitude:F2} vy {rb.linearVelocity.y:F2}");
            }
            Check(peak > 20 && Mathf.Abs(flight.solver.state[0].alpha) < 8 && rb.position.y > 2000,
                $"recovery peak {peak:F2} altitude {rb.position.y:F1}");
            UnityEngine.Object.DestroyImmediate(rb.gameObject);
        }
    }
}
