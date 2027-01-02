#if UNITY_EDITOR || AF_DIAGNOSTICS
using System;
using System.Globalization;
using AzureFront.Combat;
using AzureFront.Flight;
using AzureFront.Network;
using UnityEngine;
using Watch = System.Diagnostics.Stopwatch;

namespace AzureFront.Lab
{
    // Run with -batchmode -nographics -afBench. See Docs/ShootingBench.md.
    // Gun pairs share one physics scene but keep separate shell lists.
    static class ShootingBench
    {
        public static void Run(SpearSetup setup, FlightState[] view)
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Debug.Log($"[AF BENCH] {Application.version}, {SystemInfo.processorType}, step {FireRange.Dt} s, shell {FireRange.ShellBytes} B");
            foreach (int n in new[] { 1, 2, 10, 20 }) Measure(setup, view, n, 210);
            Measure(setup, view, 20, 3000);
            Debug.Log("[AF BENCH] PASS");
        }

        static void Measure(SpearSetup setup, FlightState[] view, int count, int altitude)
        {
            var groups = new FireRange[(count + 1) / 2];
            var shooters = new FlightState[count];
            var targets = new GameObject("Bench targets");
            var input = new PilotCommand { firing = true, gatling = true };
            for (int i = 0; i < groups.Length; i++)
                groups[i] = new FireRange(Physics.defaultPhysicsScene, null, setup);
            for (int i = 0; i < count; i++)
            {
                shooters[i] = view[0];
                shooters[i].position = new Vector3(300 + i * 100, altitude, 0);
                shooters[i].defenceGun = new Vector2(30 + i, 0);
                // Offset plates by 5 m to populate nearby cells without intercepting the stream.
                Vector3 dir = GunMount.Direction(shooters[i].defenceGun);
                var box = new GameObject("Near miss").AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.transform.SetParent(targets.transform);
                box.transform.position = shooters[i].position + GunMount.Defence.Muzzle(shooters[i].defenceGun, 2)
                    + dir * 70 + Vector3.Cross(Vector3.up, dir) * 5;
                box.size = new Vector3(1, 8, 1);
                groups[i / 2].BindPlate(i % 2, box);
            }
            Physics.SyncTransforms();

            void Tick()
            {
                for (int i = 0; i < count; i++) groups[i / 2].Fire(i % 2, input, shooters[i]);
                foreach (var group in groups) group.Step();
            }

            // Wait for the active shell count to stabilize.
            const int warm = 300;
            for (int i = 0; i < warm; i++) Tick();
            int active = 0;
            foreach (var group in groups) active += group.ActiveShellCount;
            int expected = count * (Ammunition.For(GunSet.Current.Small).lifeTicks - 1);
            if (active != expected) throw new Exception($"Lifetime cap {active} != {expected}");
            int modes = Enum.GetValues(typeof(ContactSearch)).Length;
            int samples = 100 * modes;
            var durations = new double[modes, samples];
            var casts = new int[modes];
            var timer = new Watch();
            GC.Collect();
            // Rotate test order across all starting positions.
            for (int series = 0; series < modes; series++)
                for (int order = 0; order < modes; order++)
                {
                    int mode = (order + series) % modes;
                    foreach (var group in groups) group.Search = (ContactSearch)mode;
                    for (int i = 0; i < 10; i++) Tick();
                    for (int i = 0; i < 100; i++)
                    {
                        timer.Restart();
                        Tick();
                        timer.Stop();
                        foreach (var group in groups) casts[mode] += group.CastsThisStep;
                        durations[mode, series * 100 + i] = timer.ElapsedTicks * 1000d / Watch.Frequency;
                    }
                    int after = 0;
                    foreach (var group in groups)
                    {
                        after += group.ActiveShellCount;
                    }
                    if (after != active) throw new Exception($"Unsteady load {active} -> {after}");
                }
            var sorted = new double[samples];
            for (int mode = 0; mode < modes; mode++)
            {
                for (int i = 0; i < samples; i++) sorted[i] = durations[mode, i];
                Array.Sort(sorted);
                Debug.Log($"[AF BENCH] {(ContactSearch)mode} guns={count} h={altitude} active={active} warm={warm} excludedPerBlock=10 samples={samples} raysTotal={casts[mode]} median={(sorted[samples / 2 - 1] + sorted[samples / 2]) * .5:F4}ms p95={sorted[samples * 95 / 100 - 1]:F4}ms");
            }
            targets.SetActive(false);
            UnityEngine.Object.Destroy(targets);
            if (count > 2) return;

            var codec = new SnapshotCodec();
            using var stream = new System.IO.MemoryStream(65536);
            using var writer = new System.IO.BinaryWriter(stream);
            var batch = new ShotBatch();
            timer.Restart();
            for (int i = 0; i < samples; i++)
            {
                stream.Position = 0;
                codec.Write(writer, groups[0].StepIndex, -1, shooters[0], shooters[count - 1], groups[0].frame, batch);
            }
            timer.Stop();
            Debug.Log($"[AF BENCH] Binary guns={count} payload={stream.Position} B mean={timer.Elapsed.TotalMilliseconds / samples:F4}ms");
        }
    }
}
#endif
