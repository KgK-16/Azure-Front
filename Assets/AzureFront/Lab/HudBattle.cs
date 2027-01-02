using AzureFront.Flight;
using AzureFront.Match;
using AzureFront.Sensors;
using UnityEngine;

namespace AzureFront.Lab
{
    // Reused for one render frame. Only include contacts visible to the local fleet.
    internal sealed class HudBattle
    {
        internal readonly HudContact[] markers;
        internal DetectionManager.Warning warning;
        internal Vector3 own, pending;
        internal int selected, minutes, group, orders, locks;
        internal bool commandMode, placing, assigned, lost;
        internal string Result, Summary;

        internal HudBattle(int count) => markers = new HudContact[count];

        // HUD slots always place the viewer first and friendlies before hostiles.
        internal HudBattle Capture(Network.FleetCodec feed, FlightState[] view, bool live)
        {
            own = view[feed.seat].position;
            Result = live ? feed.result : null;
            int side = markers.Length / 2;
            int next = 1;
            for (int team = 0; team < 2; team++)
                for (int i = 0; i < view.Length; i++)
                {
                    if (i == feed.seat || ((i < side) == (feed.seat < side)) != (team == 0)) continue;
                    ref var m = ref markers[next++];
                    m = default;
                    if (!live || !feed.visible[i] || (team == 0 && view[i].hullHp <= 0)) continue;
                    m.visible = true;
                    m.position = view[i].position;
                    m.velocity = view[i].velocity;
                    m.quality = feed.quality[i];
                    m.target = -1;
                }
            return this;
        }

        internal HudBattle Capture(FjordDuel duel, FlightState[] view)
        {
            var control = duel.control[0];
            var target = control.Missiles ? control.Top : control.Active.Target;
            locks = control.Count;
            assigned = target != null;
            lost = assigned && !target.IsDetected;
            group = control.Missiles ? 2 : control.Selected;
            orders = (control.Groups[0].IsFiringEnabled ? 1 : 0) | (control.Groups[1].IsFiringEnabled ? 2 : 0);
            warning = duel.detection.warnings[0];
            own = view[0].position;
            selected = duel.selected;
            commandMode = duel.commandMode;
            pending = duel.pending;
            placing = duel.placing;
            minutes = duel.rules.minutes;
            Result = duel.Result;
            Summary = duel.Summary;
            for (int i = 1; i < markers.Length; i++)
            {
                ref var m = ref markers[i];
                m = default;
                if (i >= duel.Side)
                {
                    var track = duel.Contact(i);
                    if (!track.IsDetected) continue;
                    m.visible = true;
                    m.track = track;
                    m.velocity = track.Velocity;
                    m.position = track.Position;
                    m.quality = track.Quality;
                    m.locked = control.Contains(track) || track == target;
                    continue;
                }
                ref var body = ref view[i];
                var pilot = duel.pilots[i];
                m.visible = body.hullHp > 0;
                m.position = body.position;
                m.hp = body.hullHp;
                m.velocity = body.velocity;
                m.target = duel.Crewed(i) ? -1 : pilot.Target;
                m.hasRoute = !duel.Crewed(i) && pilot.HasRoute;
                m.goal = pilot.Goal;
                m.steering = pilot.Steering;
            }
            return this;
        }
    }
}
