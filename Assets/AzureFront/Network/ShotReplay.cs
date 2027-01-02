using System;
using System.Collections.Generic;
using AzureFront.Combat;
using UnityEngine;

namespace AzureFront.Network
{
    // One gun shot per pilot per tick. The low bit identifies the pilot in the two-seat lab.
    [Serializable]
    public struct ShotLaunch
    {
        public int id;
        public Round type;
        public Vector3 position, velocity;
    }

    [Serializable]
    public sealed class ShotBatch
    {
        public int step;
        public List<int> visible = new();
        public List<ShotLaunch> launches = new();
    }

    public sealed class ShotReplay
    {
        struct Point
        {
            public int step;
            public Round type;
            public Vector3 p, v;
        }

        readonly Dictionary<int, ShotLaunch> active = new();
        readonly ShotBatch batch = new();
        Dictionary<int, Point> current = new(), next = new();

        public void Track(FireRange range)
        {
            range.Launched = (id, type, position, velocity) => active[id] = new ShotLaunch
            {
                id = id,
                type = type,
                position = position,
                velocity = velocity
            };
            range.Ended = id => active.Remove(id);
        }

        public ShotBatch Capture(int step, bool keyframe)
        {
            batch.step = step;
            batch.visible.Clear();
            batch.launches.Clear();
            foreach (var pair in active)
            {
                int age = step - (pair.Key >> 1);
                if (pair.Value.type == GunSet.Current.Small && age > FireRange.TracerTicks) continue;
                batch.visible.Add(pair.Key);
                // Three snapshots carry each launch. A keyframe repairs missing or late joins.
                if (keyframe || age <= 8) batch.launches.Add(pair.Value);
            }
            return batch;
        }

        // Recreate only visible paths. Host effects, health and shot removals always win.
        public void Draw(ShotBatch packet, CombatFrame frame, bool reset = false)
        {
            if (reset) current.Clear();
            if (packet?.visible == null || packet.launches == null) return;
            foreach (var e in packet.launches)
            {
                if ((int)e.type >= Armament.Count || !GunSet.Current.Contains(e.type) || e.id < 0 || current.ContainsKey(e.id)) continue;
                current[e.id] = new Point { step = e.id >> 1, p = e.position, v = e.velocity, type = e.type };
            }
            next.Clear();
            foreach (int id in packet.visible)
            {
                if (!current.TryGetValue(id, out var point) || point.step >= packet.step ||
                    (long)packet.step - (id >> 1) > Ammunition.For(point.type).lifeTicks) continue;
                Vector3 from = point.p;
                for (; point.step < packet.step; point.step++)
                {
                    from = point.p;
                    Ballistics.Advance(ref point.p, ref point.v, point.type);
                }
                next[id] = point;
                frame.traces.Add(new Trace { a = from, b = point.p, kind = GunSet.Current.Trace(point.type), size = 1 });
            }
            (next, current) = (current, next);
        }
    }
}
