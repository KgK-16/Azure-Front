#if UNITY_EDITOR || AF_DIAGNOSTICS
using System.Collections;
using UnityEngine;

namespace AzureFront.Lab
{
    internal sealed partial class FlightDiagnostics
    {
        IEnumerator WaitForProbeTick(string mode, int target)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (owner.ticks < target)
            {
                if (owner.duel.Result != null || Time.realtimeSinceStartupAsDouble >= deadline)
                {
                    Debug.LogError($"{mode} {owner.gameObject.scene.name} stopped at {owner.ticks}/{target} result={owner.duel.Result ?? "timeout"} selected={owner.duel.selected} contact={owner.duel.Contact(owner.duel.Side).IsDetected}");
                    owner.StopAllCoroutines();
                    Application.Quit(2);
                    yield break;
                }
                yield return null;
            }
        }

        // Exercise the real map projection, order handler, ship controllers and batteries.
        IEnumerator CheckDuel()
        {
            yield return WaitForProbeTick("-afDuelProbe", 50);
            owner.mapOpen = owner.duel.commandMode = true;
            yield return null;
            yield return null;
            string failure = null;
            for (int i = 0; i < owner.count; i++)
                if (owner.view[i].hullHp != 9000) failure = "hull";
            Vector2 Point(int id) => MapView.Bounds.center +
                new Vector2(owner.view[id].position.x, -owner.view[id].position.z) * (MapView.Bounds.width / owner.mapView.Definition.span);
            owner.ChartOrder(Point(1), true, false, false, 0);
            var ai = owner.duel.pilots[1];
            if (owner.duel.selected != 1 || owner.count != 6) failure = "formation selection";
            Vector2 goal = MapView.Bounds.center;
            owner.ChartOrder(goal, false, true, false, 120);
            if (!owner.duel.placing || Mathf.Abs(owner.duel.pending.y - owner.OrderAltitude(owner.OrderAltitude(owner.view[1].position.y) + 100)) > .1f)
                failure = "altitude preview";
            owner.ChartOrder(goal, false, false, true, 0);
            Vector3 destination = ai.Destination;
            if (!owner.duel.Contact(3).IsDetected || owner.hud.PickShip(Point(3), true) != 3 || owner.duel.selected != 1)
            {
                Debug.LogError($"-afDuelProbe {owner.gameObject.scene.name} prerequisite failed tick={owner.ticks} contact={owner.duel.Contact(3).IsDetected} pick={owner.hud.PickShip(Point(3), true)} selected={owner.duel.selected}");
                Application.Quit(2);
                yield break;
            }
            owner.ChartOrder(Point(3), true, false, false, 0);
            int start = owner.ticks;
            yield return WaitForProbeTick("-afDuelProbe", start + 12);
            if (!ai.Moving || ai.Destination != destination || ai.Target != 3) failure = "independent orders";
            owner.mapOpen = false;
            bool fired = false, evaded = false;
            double deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (owner.ticks < 450 && owner.duel.Result == null && Time.realtimeSinceStartupAsDouble < deadline && !(fired && evaded))
            {
                for (int i = 1; i < owner.count; i++)
                {
                    fired |= owner.combat.guns[i].mainShots > 0;
                    evaded |= owner.duel.pilots[i].Evading(owner.ticks) && owner.duel.commands[i].yaw != 0;
                }
                yield return null;
            }
            if (!fired || !evaded) failure = $"fire and evasion at {owner.ticks} result={owner.duel.Result} scene={owner.gameObject.scene.name}";
            Debug.Log($"Skirmish probe {owner.gameObject.scene.name} {failure ?? "PASS"} count={owner.count} target={ai.Target} altitude={destination.y} fire={fired} evade={evaded}");
            Application.Quit(failure == null ? 0 : 1);
        }
    }
}
#endif
