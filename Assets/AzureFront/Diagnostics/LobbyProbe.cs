#if UNITY_EDITOR || AF_DIAGNOSTICS
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    internal static class MenuDiagnostics
    {
        internal static IEnumerator CheckLobby(MainMenu menu)
        {
            yield return null;
            foreach (string id in new[]{"singleplayer","skirmish","resetLobby","arenaUp","alliesDown",
                "opponentsUp","tab2","hullUp","radarDown","deploy"})
            {
                var button = menu.card.parent.Q<Button>(id);
                if (button == null) { Debug.LogError("Missing lobby button " + id); Application.Quit(1); yield break; }
                using (var e = NavigationSubmitEvent.GetPooled())
                {
                    e.target = button;
                    button.SendEvent(e);
                }
                yield return null;
                yield return null;
            }
        }
    }

    internal sealed partial class FlightDiagnostics
    {
        static bool CheckDetectionTiming()
        {
            // Targets at phases 50, 100 and 150 use radar, optics and proximity respectively.
            var manager = new Sensors.DetectionManager(null, 4, 1);
            manager.sensors[0] = Sensors.SensorComponent.Create(Sensors.ContactType.Airship);
            for (int i = 0; i < 4; i++)
            {
                ref var unit = ref manager.units[i];
                unit = Sensors.DetectableComponent.Create(Sensors.ContactType.Airship, i == 0 ? 0 : 1);
                unit.position = new Vector3(0, 1000, i == 0 ? 0 : i == 1 ? 15000 : i == 2 ? 9000 : 3000);
                if (i >= 2) unit.baseline = 0;
                if (i == 3) unit.visual = 0;
            }
            for (int tick = 0; tick <= 550; tick++)
            {
                for (int j = 1; j <= 3; j++)
                {
                    if (tick == 50 * j + 1) manager.units[j].position.z += 150000;
                    if (tick == 50 * j + 201) manager.units[j].position.z -= 150000;
                }
                manager.Step(tick);
                for (int j = 1; j <= 3; j++)
                {
                    int age = tick - 50 * j;
                    bool visible = (age >= 0 && age < 200) || age >= 400;
                    var contact = manager.Contact(0, j);
                    if (contact.IsDetected != visible || (visible && contact.Position != manager.units[j].position))
                        return false;
                }
            }
            manager.units[3].alive = false;
            manager.Step(551);
            return !manager.Contact(0, 3).IsDetected;
        }

        IEnumerator CheckLobbyMatch()
        {
            yield return WaitForProbeTick("-afLobbyProbe", 55);
            bool timing = CheckDetectionTiming();
            bool ok = timing && owner.ocean && owner.count == 6 && owner.duel.Side == 2 && owner.duel.rules.opponents == 4 &&
                owner.view[0].hullHp == 9000 && owner.view[2].hullHp == 9500 && owner.duel.detection.sensors[5].radar == 95000 &&
                owner.duel.Contact(2).IsDetected && owner.duel.pilots[5].Target >= 0;
            Debug.Log($"Lobby probe {(ok ? "PASS" : "FAIL")} {owner.duel.Side} vs {owner.duel.rules.opponents} timing={timing} enemy hull {owner.view[2].hullHp} radar {owner.duel.detection.sensors[5].radar}");
            Application.Quit(ok ? 0 : 1);
        }
    }
}
#endif
