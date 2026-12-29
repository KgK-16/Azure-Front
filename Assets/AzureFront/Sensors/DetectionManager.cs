using System;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using AzureFront.Combat;

namespace AzureFront.Sensors
{
    // Visibility is sampled per target. See Docs/Decisions/Duel.md.
    public sealed class DetectionManager
    {
        public const int Period = 200; // Four simulation seconds at 50 Hz.
        public float CloseRange = 5000;
        readonly ITerrain map;
        readonly TerrainCollider terrain;
        readonly Track[] tracks;
        readonly bool[] returns, online;

        // A shared track may come from optics or another ship. SAR needs this exact pair.
        internal bool Paints(int observer, int slot) =>
            (uint)observer < (uint)observers && (uint)slot < (uint)count &&
            units[observer].alive && units[observer].radiating && sensors[observer].radar > 0 &&
            units[slot].alive && returns[observer * count + slot];

        void ClearPaint(int slot)
        {
            for (int i = 0; i < observers; i++) returns[i * count + slot] = false;
        }
        readonly int[] phase, active, jammers;
        readonly bool[] registered;
        readonly int fixedCount;
        readonly bool adaptive;
        readonly int[] last;
        readonly float[] ranks;
        readonly int[] queue;
        const int RayBudget = 32;
        internal void Prioritize(Track track) { if (track != null) track.designated = true; }
        int activeCount, jammerCount;
        readonly int count, observers;
        public readonly DetectableComponent[] units;
        public readonly SensorComponent[] sensors;
        public struct Warning
        {
            public Vector3 bearing;
            public int tick, duration;
            public bool painted;
        }
        public readonly Warning[] warnings;
        public Track Contact(int team, int target) => tracks[team * count + target];

        public DetectionManager(ITerrain map, int count, int observers, int teams = 2, int split = 0, int extra = 0)
        {
            this.map = map;
            terrain = map != null ? map.Ground : null;
            int carriers = count;
            count += extra;
            this.count = count;
            this.observers = observers;
            units = new DetectableComponent[count];
            sensors = new SensorComponent[observers];
            returns = new bool[observers * count];
            online = new bool[observers];
            tracks = new Track[count * teams];
            for (int i = 0; i < tracks.Length; i++) tracks[i] = new Track { Id = new UnitId(i % count, 1) };
            warnings = new Warning[count];

            // Interleave the two fleets so both get contacts early. Keep slots stable after losses.
            phase = new int[count];
            adaptive = extra > 0;
            last = new int[count];
            ranks = new float[count];
            queue = new int[Math.Max(1, RayBudget / Math.Max(1, observers))];
            Array.Fill(last, -Period);
            active = new int[count];
            jammers = new int[count];
            registered = new bool[count];
            fixedCount = activeCount = carriers;
            for (int i = 0; i < carriers; i++) { active[i] = i; registered[i] = true; }
            for (int j = carriers; j < count; j++) phase[j] = -1;
            int slot = 0;
            for (int i = 0; i < Math.Max(split, carriers - split); i++)
            {
                if (i < split) phase[i] = slot++ * Period / carriers;
                if (split + i < carriers) phase[split + i] = slot++ * Period / carriers;
            }
        }

        // A recycled slot must not retarget an existing designation.
        internal void BeginFlight(int slot, int tick)
        {
            if (!registered[slot])
            {
                registered[slot] = true;
                active[activeCount++] = slot;
            }
            last[slot] = tick - Period;
            phase[slot] = tick % Period;
            ClearPaint(slot);
            for (int k = slot; k < tracks.Length; k += count)
            {
                tracks[k].IsDetected = tracks[k].IsAlive = false;
                tracks[k] = new Track { Id = new UnitId(slot, tracks[k].Id.generation + 1) };
            }
        }

        static float Square(float x) => x * x;

        public void Step(int tick)
        {
            int now = tick % Period;
            for (int i = 0; i < observers; i++)
            {
                bool active = units[i].alive && units[i].radiating && sensors[i].radar > 0;
                if (online[i] && !active) Array.Clear(returns, i * count, count);
                online[i] = active;
            }
            jammerCount = 0;
            for (int p = 0; p < activeCount; p++)
            {
                int slot = active[p];
                if (units[slot].alive && units[slot].jammerRadius > 0) jammers[jammerCount++] = slot;
            }
            if (adaptive) Schedule(tick);
            for (int p = 0; p < activeCount; p++)
            {
                int j = active[p];
                ref var target = ref units[j];
                if (j >= fixedCount && !target.alive)
                {
                    registered[j] = false;
                    active[p--] = active[--activeCount];
                    ClearPaint(j);
                }
                if (!adaptive && target.alive && phase[j] == now) ScanTarget(j, tick, default, 0);
                for (int k = j; k < tracks.Length; k += count)
                {
                    var track = tracks[k];
                    track.IsAlive = target.alive;
                    track.Radius = target.radius > 0 ? target.radius : 16;
                    track.designated = false;
                    if (!target.alive) { track.IsDetected = false; track.Quality = 0; }
                    if (track.IsDetected && track.observed)
                    {
                        track.Position = target.position;
                        track.Velocity = target.velocity;
                    }
                    else track.Position += track.Velocity * FireRange.Dt;
                }
            }
        }

        // The supported matches have at most 16 observers. Reserve a whole scan before casting.
        void Schedule(int tick)
        {
            int length = 0;
            for (int p = 0; p < activeCount; p++)
            {
                int j = active[p];
                ref var target = ref units[j];
                if (!target.alive) continue;
                int age = tick - last[j];
                float urgency = 0;
                for (int i = 0; i < observers; i++)
                {
                    ref var own = ref units[i];
                    if (!own.alive || own.team == target.team) continue;
                    Vector3 delta = target.position - own.position;
                    float distance = delta.magnitude;
                    float closing = Vector3.Dot(own.velocity - target.velocity, delta) / Mathf.Max(1, distance);
                    urgency = Mathf.Max(urgency, (Contact(own.team, j).designated ? 1 : 0) +
                        Mathf.Clamp01(closing / 600) + Mathf.InverseLerp(20000, 3000, distance));
                }
                if (j >= fixedCount) urgency += 2;
                if (age < Mathf.Max(2, Mathf.RoundToInt(Period / (1 + urgency * 10)))) continue;
                float rank = age >= Period ? 100 + age : age * (1 + urgency * 10) / Period;
                int pos = length;
                while (pos > 0 && ranks[queue[pos - 1]] < rank) pos--;
                if (pos >= queue.Length) continue;
                if (length < queue.Length) length++;
                for (int k = length - 1; k > pos; k--) queue[k] = queue[k - 1];
                ranks[j] = rank;
                queue[pos] = j;
            }
            if (length == 0) return;
            if (!terrain || observers < 4)
            {
                for (int k = 0; k < length; k++) ScanTarget(queue[k], tick, default, 0);
                return;
            }
            int rays = length * observers;
            using var storage = new NativeArray<RaycastCommand>(rays, Allocator.TempJob);
            var commands = storage;
            using var hits = new NativeArray<RaycastHit>(rays, Allocator.TempJob);
            var query = new QueryParameters(1 << terrain.gameObject.layer, false, QueryTriggerInteraction.Ignore, false);
            for (int k = 0; k < length; k++)
                for (int i = 0; i < observers; i++)
                {
                    var origin = units[i].position;
                    var d = units[queue[k]].position - origin;
                    float distance = d.magnitude;
                    commands[k * observers + i] = new RaycastCommand(origin, distance > .1f ? d / distance : Vector3.up, query, distance);
                }
            RaycastCommand.ScheduleBatch(commands, hits, 8, 1).Complete();
            for (int k = 0; k < length; k++) ScanTarget(queue[k], tick, hits, k * observers);
        }

        void ScanTarget(int j, int tick, NativeArray<RaycastHit> hits, int offset)
        {
            ref var target = ref units[j];
            last[j] = tick;
            ClearPaint(j);
            for (int k = j; k < tracks.Length; k += count) tracks[k].IsDetected = false;
            float interference = Mathf.Clamp01(target.ecm);
            for (int k = 0; k < jammerCount; k++)
            {
                ref var source = ref units[jammers[k]];
                if (source.alive && source.team == target.team && source.jammerRadius > 0 &&
                   (source.position - target.position).sqrMagnitude <= Square(source.jammerRadius))
                    interference = Mathf.Min(interference, Mathf.Clamp01(source.jammerFactor));
            }
            float height = map != null ? Mathf.Max(0, map.Height(target.position)) : 0;
            for (int i = 0; i < observers; i++)
            {
                ref var own = ref units[i];
                if (!own.alive || target.team == own.team) continue;
                ref var s = ref sensors[i];
                Vector3 p = own.position;
                Vector3 d = target.position - p;
                float sq = d.sqrMagnitude;
                bool nearby = sq <= Square(CloseRange);
                var contact = Contact(own.team, j);
                if (nearby) contact.IsDetected = true;

                float dot = Vector3.Dot(own.forward, d);
                float arc = Mathf.Cos(s.halfArc * Mathf.Deg2Rad);
                bool sector = s.halfArc >= 180 || (dot >= 0 ? arc <= 0 || dot * dot >= arc * arc * sq :
                    arc < 0 && dot * dot <= arc * arc * sq);
                if (!sector) continue;
                float env = interference * (target.position.y - height < s.clutterHeight ? s.clutter : 1);
                float range = s.radar * target.Signature * env;
                bool beam = s.radar > 0 && d.y * d.y <= sq * Square(Mathf.Sin(s.maxElevation * Mathf.Deg2Rad))
                    && sq <= Square(Mathf.Max(range, s.radar));
                bool eye = !nearby && s.optics > 0 && sq <= Square(s.optics * target.Optical * s.weather)
                    && Horizon(p, target.position);
                if (!(beam || eye)) continue;
                if (hits.IsCreated ? hits[offset + i].collider == terrain && hits[offset + i].distance * hits[offset + i].distance < sq : !Clear(p, d, sq)) continue;
                if (eye) contact.IsDetected = true;
                if (!beam) continue;
                bool hit = sq <= range * range;
                if (hit)
                {
                    contact.IsDetected = true;
                    returns[i * count + j] = online[i];
                }
                warnings[j] = new Warning { bearing = -d, tick = tick, painted = hit, duration = Period };
            }
            for (int k = j; k < tracks.Length; k += count)
            {
                var track = tracks[k];
                track.observed = track.IsDetected;
                track.Quality = adaptive ? Mathf.Clamp01(track.Quality + (track.observed ? .5f : -.35f)) : track.observed ? 1 : 0;
                track.IsDetected = track.Quality > .2f;
            }
        }

        // Squared form of the sum of two horizon distances above sea level.
        static bool Horizon(Vector3 a, Vector3 b)
        {
            float x = 12742000 * Mathf.Max(0, a.y), y = 12742000 * Mathf.Max(0, b.y);
            float gap = Square(a.x - b.x) + Square(a.z - b.z) - x - y;
            return gap <= 0 || gap * gap <= 4 * x * y;
        }

        bool Clear(Vector3 origin, Vector3 delta, float sq)
        {
            if (!terrain || sq < .01f) return true;
            float limit = Mathf.Sqrt(sq);
            return !terrain.Raycast(new Ray(origin, delta), out var hit, limit) || hit.distance * hit.distance >= sq;
        }
    }
}
