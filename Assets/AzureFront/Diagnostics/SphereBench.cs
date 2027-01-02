#if UNITY_EDITOR || AF_DIAGNOSTICS
using System;
using System.Collections.Generic;
using System.IO;
using AzureFront.Combat;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using Clock = System.Diagnostics.Stopwatch;

namespace AzureFront.Lab
{
    // Independent first-hit replays of the same volleys. See Docs/SphereBench.md.
    sealed class SphereBench : IDisposable
    {
        public const string Header = "width_m,scenario,seed,mode,median_us,p95_us,flight_us,segments,rays,part_tests,reference_hits,missed,extra,wrong_part,wrong_tick,ricochet_flips,max_angle_deg,max_point_m";
        const int Capacity = 10000;
        enum Mode { Direct, OldGrid, Grid, Sphere, Five, Full, Frozen }

        struct Shot
        {
            public int id, age;
            public Round type;
            public Vector3 p, v, from;
        }

        struct Impact
        {
            public int part, tick;
            public Vector3 point, normal, direction;
        }

        struct Prediction
        {
            public int until, due;
            public RaycastHit hit;
            public float fraction;
        }

        struct Actor
        {
            public Transform node;
            public Vector3 step;
            public float radius;
            public BoxCollider[] boxes;
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict)]
        struct FindPairs : IJob
        {
            [ReadOnly] public NativeArray<float4> spheres;
            [ReadOnly] public NativeArray<float3> starts, paths;
            public NativeList<int2> pairs;
            public int count;

            public void Execute()
            {
                for (int i = 0; i < count; i++)
                {
                    float3 a = starts[i], d = paths[i];
                    float len = math.lengthsq(d);
                    float lo = math.min(a.x, a.x + d.x), hi = math.max(a.x, a.x + d.x);
                    for (int j = 0; j < spheres.Length; j++)
                    {
                        float4 s = spheres[j];
                        if (s.x + s.w < lo || s.x - s.w > hi) continue;
                        float3 m = a - s.xyz;
                        float r2 = s.w * s.w, excess = math.lengthsq(m) - r2;
                        if (excess > 0)
                        {
                            float b = math.dot(m, d);
                            if (b >= 0) continue;
                            if (-b >= len ? math.lengthsq(m + d) > r2 : excess * len > b * b) continue;
                        }
                        pairs.Add(new int2(i, j));
                    }
                }
            }
        }

        sealed class Trial
        {
            public readonly Mode mode;
            public readonly Shot[] shots = new Shot[Capacity];
            public readonly Impact[] results = new Impact[Capacity];
            public readonly Dictionary<int, Prediction> cache = new(4096);
            public readonly TargetGrid grid = new(64);
            public readonly double[] times, flight;
            public int count, rays, tests, segments;
            public Trial(Mode mode, int samples)
            {
                this.mode = mode;
                times = new double[samples];
                flight = new double[samples];
            }
        }

        readonly Trial[] trials;
        readonly Actor[] actors;
        readonly List<BoxCollider> boxes = new();
        readonly Dictionary<Collider, int> ids = new();
        readonly RaycastHit[] buffer = new RaycastHit[320];
        readonly int warm;
        FindPairs scan;
        int nextId;

        public SphereBench(List<(Transform node, Vector3 start, Vector3 velocity)> bodies, int warm, int samples)
        {
            this.warm = warm;
            trials = Array.ConvertAll((Mode[])Enum.GetValues(typeof(Mode)), m => new Trial(m, samples));
            actors = new Actor[bodies.Count];
            for (int i = 0; i < actors.Length; i++)
            {
                var body = bodies[i];
                var shapes = body.node.GetComponents<BoxCollider>();
                float radius = 0;
                foreach (var box in shapes)
                {
                    boxes.Add(box);
                    ids.Add(box, boxes.Count);
                    radius = Mathf.Max(radius, box.center.magnitude + box.size.magnitude * 0.5f);
                }
                // Small numerical tolerance for world coordinates tens of kilometers from zero.
                actors[i] = new Actor { node = body.node, step = body.velocity * FireRange.Dt, radius = radius + 0.02f, boxes = shapes };
            }
            if (boxes.Count != 296) throw new Exception("Unexpected proxy count");
            scan = new FindPairs
            {
                spheres = new NativeArray<float4>(actors.Length, Allocator.Persistent),
                starts = new NativeArray<float3>(Capacity, Allocator.Persistent),
                paths = new NativeArray<float3>(Capacity, Allocator.Persistent),
                pairs = new NativeList<int2>(Capacity, Allocator.Persistent)
            };
            Debug.Log($"[AF SPHERE] Burst enabled={BurstCompiler.IsEnabled}");
        }

        public void Dispose()
        {
            scan.spheres.Dispose();
            scan.starts.Dispose();
            scan.paths.Dispose();
            scan.pairs.Dispose();
        }

        public void Fire(Vector3 p, Vector3 v, Round type)
        {
            var shot = new Shot { id = nextId++, p = p, v = v, type = type };
            foreach (var trial in trials) trial.shots[trial.count++] = shot;
        }

        public void Step(int tick, int seed)
        {
            for (int j = 0; j < trials.Length; j++)
            {
                var trial = trials[(tick + seed + j) % trials.Length];
                if (tick == warm) trial.rays = trial.tests = trial.segments = 0;
                long start = Clock.GetTimestamp();
                Advance(trial, tick);
                if (tick >= warm) trial.times[tick - warm] = (Clock.GetTimestamp() - start) * 1e6 / Clock.Frequency;
            }
        }

        void Advance(Trial t, int tick)
        {
            bool old = t.mode == Mode.OldGrid;
            bool grid = old || t.mode == Mode.Grid;
            bool spheres = (int)t.mode >= (int)Mode.Sphere;
            Vector3 gravity = Physics.gravity;
            t.segments += t.count;
            long start = Clock.GetTimestamp();
            for (int i = 0; i < t.count; i++)
            {
                ref var s = ref t.shots[i];
                s.from = s.p;
                if (old) Ballistics.Reference(ref s.p, ref s.v, FireRange.Dt, Ammunition.For(s.type).gravity ? gravity : Vector3.zero, Ammunition.For(s.type).drag);
                else Ballistics.Advance(ref s.p, ref s.v, s.type);
            }
            if (tick >= warm) t.flight[tick - warm] = (Clock.GetTimestamp() - start) * 1e6 / Clock.Frequency;
            if (grid)
            {
                t.grid.Clear();
                foreach (var box in boxes) t.grid.Mark(box.bounds);
            }
            if (spheres)
            {
                for (int j = 0; j < actors.Length; j++)
                    scan.spheres[j] = new float4(actors[j].node.position, actors[j].radius);
                for (int i = 0; i < t.count; i++)
                {
                    scan.starts[i] = t.shots[i].from;
                    scan.paths[i] = t.shots[i].p - t.shots[i].from;
                }
                scan.count = t.count;
                scan.pairs.Clear();
                scan.Run();
            }

            int kept = 0, cursor = 0;
            for (int i = 0; i < t.count; i++)
            {
                var s = t.shots[i];
                var d = s.p - s.from;
                float limit = s.p.y > 0 ? 1f : s.from.y / (s.from.y - s.p.y);
                RaycastHit best = default;
                if (spheres)
                {
                    while (cursor < scan.pairs.Length && scan.pairs[cursor].x == i)
                    {
                        int actor = scan.pairs[cursor++].y;
                        if (t.mode == Mode.Sphere)
                        {
                            var ray = new Ray(s.from, d);
                            float length = d.magnitude;
                            t.rays++;
                            foreach (var box in actors[actor].boxes)
                            {
                                t.tests++;
                                if (!box.Raycast(ray, out var hit, limit * length)) continue;
                                limit = hit.distance / length;
                                best = hit;
                            }
                        }
                        else Forecast(t, in s, d, actor, tick, ref limit, ref best);
                    }
                }
                else if (!grid || t.grid.MayHit(s.from, d))
                {
                    float length = d.magnitude;
                    t.rays++;
                    int n = Physics.defaultPhysicsScene.Raycast(s.from, d / length, buffer, limit * length, ~0, QueryTriggerInteraction.Collide);
                    if (n == buffer.Length) throw new Exception("Hit buffer full");
                    for (int j = 0; j < n; j++)
                    {
                        var hit = buffer[j];
                        if (hit.distance > limit * length || !ids.ContainsKey(hit.collider)) continue;
                        best = hit;
                        limit = hit.distance / length;
                    }
                }
                if (best.collider)
                {
                    t.results[s.id] = new Impact
                    {
                        tick = tick,
                        part = ids[best.collider],
                        point = best.point,
                        direction = old ? s.v : d,
                        normal = best.normal
                    };
                }
                else if (s.p.y > 0 && ++s.age < Ammunition.For(s.type).lifeTicks) t.shots[kept++] = s;
            }
            t.count = kept;
        }

        void Forecast(Trial t, in Shot s, Vector3 path, int index, int tick, ref float limit, ref RaycastHit best)
        {
            var actor = actors[index];
            int key = s.id * actors.Length + index;
            if (!t.cache.TryGetValue(key, out var prediction) || tick > prediction.until)
            {
                // In the target frame the current straight path advances by this much each tick.
                Vector3 motion = t.mode == Mode.Frozen ? Vector3.zero : actor.step;
                Vector3 relative = path - motion;
                float length = relative.magnitude;
                if (length < 1e-6f) return;
                Vector3 u = relative / length;
                Vector3 m = s.from - actor.node.position;
                float b = Vector3.Dot(m, u);
                float disc = b * b - m.sqrMagnitude + actor.radius * actor.radius;
                if (disc < 0) return;
                float distance = Mathf.Sqrt(disc) - b;
                if (distance <= 0) return;
                int horizon = Ammunition.For(s.type).lifeTicks - s.age;
                if (t.mode == Mode.Five) horizon = Math.Min(5, horizon);
                distance = Math.Min(horizon * length, distance);
                int ticks = Math.Max(1, Mathf.CeilToInt(distance / length));
                prediction = new Prediction { until = tick + ticks - 1, due = -1 };
                var ray = new Ray(s.from, u);
                t.rays++;
                foreach (var box in actor.boxes)
                {
                    t.tests++;
                    if (!box.Raycast(ray, out var hit, distance)) continue;
                    distance = hit.distance;
                    float when = distance / length;
                    int delay = Math.Max(0, Mathf.CeilToInt(when) - 1);
                    prediction.due = tick + delay;
                    prediction.fraction = when - delay;
                    hit.point += motion * when;
                    prediction.hit = hit;
                }
                if (prediction.until > tick) t.cache[key] = prediction;
            }
            if (prediction.due != tick || prediction.fraction > limit) return;
            best = prediction.hit;
            limit = prediction.fraction;
        }

        static float Angle(Impact hit) =>
            Vector3.Angle(-hit.direction, hit.normal);

        public void Report(int width, string scenario, int seed, StreamWriter output)
        {
            foreach (var t in trials)
            {
                int hits = 0, miss = 0, extra = 0, part = 0, time = 0, flips = 0;
                float angle = 0, point = 0;
                for (int i = 0; i < nextId; i++)
                {
                    var a = trials[0].results[i];
                    var b = t.results[i];
                    if (a.part == 0) { if (b.part != 0) extra++; continue; }
                    hits++;
                    if (b.part == 0) { miss++; continue; }
                    if (a.part != b.part) { part++; continue; }
                    if (a.tick != b.tick) time++;
                    angle = Mathf.Max(angle, Mathf.Abs(Angle(a) - Angle(b)));
                    point = Mathf.Max(point, Vector3.Distance(a.point, b.point));
                    var ammo = Ammunition.For(GunSet.Current.Small);
                    if (ammo.Resolve(0, a.direction, a.normal) != ammo.Resolve(0, b.direction, b.normal)) flips++;
                }
                Array.Sort(t.times);
                Array.Sort(t.flight);
                int n = t.times.Length;
                output.WriteLine($"{width},{scenario},{seed},{t.mode},{(t.times[(n - 1) / 2] + t.times[n / 2]) * .5:F3},{t.times[(int)Math.Ceiling(n * 0.95) - 1]:F3},{(t.flight[(n - 1) / 2] + t.flight[n / 2]) * .5:F3},{t.segments},{t.rays},{t.tests},{hits},{miss},{extra},{part},{time},{flips},{angle:F5},{point:F5}");
                if (t.mode == Mode.Grid && miss + extra + part + time + flips != 0) throw new Exception("Grid reference mismatch");
            }
            Debug.Log($"[AF SPHERE] {width} {scenario} seed {seed} correctness=all {nextId} shots including warmup, counters and timings exclude {warm} ticks, samples={trials[0].times.Length}");
        }
    }
}
#endif
