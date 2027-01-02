using System.Collections.Generic;
using AzureFront.Combat;
using UnityEngine;

namespace AzureFront.Network
{
    // Cosmetic trajectories only. Authoritative hits arrive independently.
    internal sealed class FleetTraces
    {
        struct Path
        {
            public BattleEvent shot;
            public int born, step, stop;
        }
        readonly List<Path> paths = new(128);
        public void Clear() => paths.Clear();

        public void Add(BattleEvent shot, int tick)
        {
            int life = shot.round == GunSet.Current.Small ? FireRange.TracerTicks : Ammunition.For(shot.round).lifeTicks;
            paths.Add(new Path { shot = shot, born = tick, step = tick, stop = tick + life });
        }

        public void Stop(BattleEvent hit, int tick)
        {
            int best = -1;
            float distance = 80 * 80;
            for (int i = 0; i < paths.Count; i++)
            {
                var path = paths[i];
                var s = path.shot;
                if (s.source != hit.source || s.round != hit.round || path.stop <= tick) continue;
                var predicted = s.point + s.velocity * ((tick + 1 - path.step) * FireRange.Dt);
                float d = (predicted - hit.point).sqrMagnitude;
                if (d >= distance) continue;
                distance = d;
                best = i;
            }
            if (best < 0) return;
            var found = paths[best];
            found.stop = tick + 1;
            paths[best] = found;
        }

        public void Draw(int tick, CombatFrame frame)
        {
            frame.traces.Clear();
            for (int i = paths.Count - 1; i >= 0; i--)
            {
                var path = paths[i];
                if (tick > path.stop || path.shot.point.y < 0) { paths.RemoveAt(i); continue; }
                if (tick <= path.step) continue;
                var s = path.shot;
                if (path.step == path.born)
                    frame.traces.Add(new Trace { a = s.point, b = s.velocity.normalized, kind = TraceKind.Flash, size = s.module == 2 ? .36f : 1 });
                Vector3 from = s.point;
                for (; path.step < tick; path.step++)
                {
                    from = s.point;
                    Ballistics.Advance(ref s.point, ref s.velocity, s.round);
                }
                frame.traces.Add(new Trace { a = from, b = s.point, kind = GunSet.Current.Trace(s.round), size = 1 });
                path.shot = s;
                paths[i] = path;
            }
        }
    }
}
