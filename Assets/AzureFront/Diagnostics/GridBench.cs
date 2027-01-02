#if UNITY_EDITOR || AF_DIAGNOSTICS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using AzureFront.Combat;
using AzureFront.Flight;
using UnityEngine;
using Clock = System.Diagnostics.Stopwatch;

namespace AzureFront.Lab
{
    // One world and one shell list per search mode. See Docs/GridBench.md.
    static class GridBench
    {
        static readonly int[] sizes = { 0, 16, 32, 64, 128, 256 };
        const int Warm = 270, Samples = 240, InitialHp = 1000000;

        sealed class Trial
        {
            public readonly FireRange range;
            public readonly List<OrdnanceTarget> parts = new();
            public readonly double[] times = new double[Samples];
            public readonly int[] rays = new int[Samples];
            public readonly int[] spheres = new int[Samples], surfaces = new int[Samples];

            public Trial(SpearSetup setup, int size, bool hybrid)
            {
                range = new FireRange(Physics.defaultPhysicsScene, null, setup, size == 0 ? 64 : Math.Abs(size));
                range.Search = size == 0 ? ContactSearch.Direct : hybrid && size > 0 ? ContactSearch.Hybrid : ContactSearch.Grid;
            }

            public void Compare(Trial baseline, int tick, int size)
            {
                var a = range.frame.traces;
                var b = baseline.range.frame.traces;
                if (range.ActiveShellCount != baseline.range.ActiveShellCount || a.Count != b.Count)
                    throw new Exception($"Count mismatch at {tick}, cell {size}");
                for (int i = 0; i < parts.Count; i++)
                    if (parts[i].Hp != baseline.parts[i].Hp)
                        throw new Exception($"Damage mismatch at {tick}, cell {size}, part {i}");
                for (int i = 0; i < a.Count; i++)
                {
                    var x = a[i];
                    var y = b[i];
                    float tolerance = range.Search == ContactSearch.Hybrid ? 0.005f : 0;
                    if (x.kind != y.kind || (x.a - y.a).sqrMagnitude > tolerance * tolerance ||
                        (x.b - y.b).sqrMagnitude > tolerance * tolerance || x.size != y.size)
                        throw new Exception($"Trace mismatch at {tick}, cell {size}, trace {i}");
                }
            }
        }

        public static void Run(SpearSetup setup, bool spheres = false, bool hybrid = false)
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var file = Path.Combine(Application.temporaryCachePath, spheres ? "SphereBench.csv" : hybrid ? "HybridBench.csv" : "GridBench.csv");
            Debug.Log($"[AF GRID] {SystemInfo.processorType}, {Application.version}, {file}");
            using var output = new StreamWriter(file);
            output.WriteLine(spheres ? SphereBench.Header : "width_m,scenario,seed,tick,cell_m,step_ms,segments,rays,impacts,final_grid_fraction" +
                (hybrid ? ",mode,sphere_tests,surface_tests" : ""));
            for (int seed = 0; seed < 3; seed++)
                foreach (string scenario in new[] { "air4", "air16", "mixed16" })
                    for (int i = 0; i < 3; i++)
                        Measure(setup, new[] { 8000, 3000, 900 }[(i + seed) % 3], scenario, seed, output, spheres, hybrid);
            Debug.Log(spheres ? "[AF SPHERE] PASS" : hybrid ? "[AF HYBRID] PASS" : "[AF GRID] PASS");
        }

        static void Measure(SpearSetup setup, int width, string scenario, int seed, StreamWriter output, bool spheres, bool hybrid)
        {
            var random = new System.Random(4813 + seed);
            float Noise() => (float)random.NextDouble() - 0.5f;
            int[] cells = hybrid ? new[] { 0, -64, 64 } : sizes;
            var trials = spheres ? Array.Empty<Trial>() : Array.ConvertAll(cells, s => new Trial(setup, s, hybrid));
            var root = new GameObject("Grid benchmark");
            var actors = new List<(Transform node, Vector3 start, Vector3 velocity)>();
            var ships = new Vector3[16];
            var lateral = new Vector3[16];
            var drift = new Vector3[16];
            var planes = new Vector3[16];
            var planeSpeed = new Vector3[16];
            var ground = new Transform[16];

            Transform Body(Vector3 position, Vector3 velocity, Quaternion rotation)
            {
                var node = new GameObject("Proxy").transform;
                node.SetParent(root.transform, false);
                node.SetPositionAndRotation(position, rotation);
                actors.Add((node, position, velocity));
                return node;
            }
            void Box(Transform node, Vector3 size, Vector3 center = default)
            {
                var box = node.gameObject.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = size;
                box.center = center;
                foreach (var t in trials)
                    t.parts.Add(t.range.BindOrdnance(box, OrdnanceKind.Missile, InitialHp));
            }

            for (int sector = 0; sector < 4; sector++)
            {
                var origin = new Vector3((sector % 2 == 0 ? -1 : 1) * 14500 + Noise() * 500,
                                         0, (sector < 2 ? -1 : 1) * 14500 + Noise() * 500);
                Vector3 Point(float height) => origin + new Vector3(Noise() * width, height, Noise() * width);
                for (int i = 0; i < 40; i++)
                {
                    var vehicle = Body(Point(2), Vector3.forward * (Noise() * 16), Quaternion.Euler(0, Noise() * 360, 0));
                    Box(vehicle, new Vector3(4, 4, 9));
                    if (i < 4) ground[sector * 4 + i] = vehicle;
                }
                for (int i = 0; i < 4; i++)
                {
                    int id = sector * 4 + i;
                    var heading = Quaternion.Euler(0, Noise() * 90 + (i < 2 ? 0 : 180), 0);
                    lateral[id] = heading * Vector3.right;
                    drift[id] = heading * Vector3.forward * 24;
                    ships[id] = origin + new Vector3(((i % 2 == 0 ? -1 : 1) * 0.22f + Noise() * 0.1f) * width,
                        380 + Noise() * 150, ((i < 2 ? -1 : 1) * 0.24f + Noise() * 0.1f) * width);
                    var ship = Body(ships[id], drift[id], heading);
                    Box(ship, setup.HullSize, setup.HullCenter);
                    for (int j = 0; j < 4; j++) Box(ship, Turbine.Size, setup.Mount(j) + Turbine.Center);

                    // Cross the firing lanes at a fixed range so sparse layouts also exercise real hits.
                    planeSpeed[id] = lateral[id] * 140;
                    planes[id] = ships[id] + heading * new Vector3(-700, 140, 1100);
                    Box(Body(planes[id], planeSpeed[id], heading * Quaternion.Euler(0, 90, 0)), new Vector3(13, 4, 17));
                }
                for (int i = 0; i < 2; i++)
                    Box(Body(Point(600 + Noise() * 600), Vector3.right * 150, Quaternion.identity), new Vector3(16, 5, 14));
                for (int i = 0; i < 8; i++)
                    Box(Body(Point(450 + Noise() * 400), Vector3.forward * (i % 2 == 0 ? 250 : -250), Quaternion.identity),
                        new Vector3(0.6f, 0.6f, 5));
            }
            if (actors.Count != 232 || (!spheres && trials[0].parts.Count != 296)) throw new Exception("Invalid population");
            using var sweep = spheres ? new SphereBench(actors, Warm, Samples) : null;
            var segments = new int[Samples];
            var impacts = new int[Samples];
            int contacts = 0;
            GC.Collect();
            for (int tick = 0; tick < Warm + Samples; tick++)
            {
                float time = tick * FireRange.Dt;
                foreach (var actor in actors) actor.node.position = actor.start + actor.velocity * time;
                Physics.SyncTransforms();
                for (int i = 0; i < 16; i++)
                {
                    var start = ships[i] + drift[i] * time + Vector3.up * 15;
                    if (scenario != "air4" || i % 4 == seed)
                    {
                        var aim = planes[i] + planeSpeed[i] * (time + 1.35f + Noise() * 0.32f)
                                  + Vector3.up * ((hybrid ? 0 : 10) + Noise() * 13) - start;
                        var muzzle = start;
                        if (scenario == "mixed16" && i % 2 == 0)
                        {
                            muzzle = ground[i].position + Vector3.up * 2.5f;
                            aim = ground[i + 1].position - muzzle;
                            if (hybrid) aim.y += Noise() * 6;
                            else aim.y = aim.magnitude * (0.008f + Noise() * 0.008f);
                        }
                        sweep?.Fire(muzzle, aim.normalized * Ammunition.For(GunSet.Current.Small).speed, GunSet.Current.Small);
                        foreach (var t in trials)
                            t.range.InjectForBench(muzzle, aim.normalized * Ammunition.For(GunSet.Current.Small).speed, GunSet.Current.Small);
                    }
                    if ((tick + i * 20) % (Battery.Reload / 2) == 0)
                    {
                        var aim = ships[i ^ 2] + drift[i ^ 2] * time - start;
                        sweep?.Fire(start, aim.normalized * Ammunition.For(GunSet.Current.Main).speed, GunSet.Current.Main);
                        foreach (var t in trials)
                            t.range.InjectForBench(start, aim.normalized * Ammunition.For(GunSet.Current.Main).speed, GunSet.Current.Main);
                    }
                }
                int sample = tick - Warm;
                if (spheres)
                {
                    sweep.Step(tick, seed);
                    continue;
                }
                int count = trials[0].range.ActiveShellCount;
                for (int j = 0; j < trials.Length; j++)
                {
                    var t = trials[(tick + j + seed) % trials.Length];
                    long begin = Clock.GetTimestamp();
                    t.range.Step();
                    long elapsed = Clock.GetTimestamp() - begin;
                    if (sample < 0) continue;
                    t.times[sample] = elapsed * 1000d / Clock.Frequency;
                    t.rays[sample] = t.range.CastsThisStep;
                    t.spheres[sample] = t.range.SphereTests;
                    t.surfaces[sample] = t.range.SurfaceTests;
                }
                for (int j = 1; j < trials.Length; j++) trials[j].Compare(trials[0], tick, cells[j]);
                if (sample < 0) continue;
                segments[sample] = count;
                foreach (var fx in trials[0].range.frame.traces)
                    if (fx.kind == TraceKind.Impact && (fx.size == 1 || fx.size == 0.48f)) impacts[sample]++;
                contacts += impacts[sample];
            }
            if (spheres) sweep.Report(width, scenario, seed, output);
            for (int j = 0; j < trials.Length; j++)
            {
                float fraction = trials[j].range.Search == ContactSearch.Grid ? trials[j].range.GridOccupancy : 0;
                for (int k = 0; k < Samples; k++)
                    output.WriteLine($"{width},{scenario},{seed},{k},{Math.Abs(cells[j])},{trials[j].times[k]:F6},{segments[k]},{trials[j].rays[k]},{impacts[k]},{fraction:F6}" +
                        (hybrid ? $",{trials[j].range.Search},{trials[j].spheres[k]},{trials[j].surfaces[k]}" : ""));
            }
            output.Flush();
            if (!spheres) Debug.Log($"[AF GRID] width={width} mode={scenario} seed={seed} hits={contacts} parity OK");
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }
    }
}
#endif
