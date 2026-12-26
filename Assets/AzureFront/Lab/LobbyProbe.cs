using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    public sealed partial class MainMenu
    {
        IEnumerator CheckLobby()
        {
            yield return null;
            foreach(string id in new[]{"singleplayer","skirmish","resetLobby","arenaUp","alliesDown",
                "opponentsUp","tab2","hullUp","radarDown","deploy"})
            {
                var button=card.parent.Q<Button>(id);
                if(button==null) { Debug.LogError("Missing lobby button "+id); Application.Quit(1); yield break; }
                using(var e=NavigationSubmitEvent.GetPooled())
                {
                    e.target=button;
                    button.SendEvent(e);
                }
                yield return null;
                yield return null;
            }
        }
    }

    public sealed partial class FlightLab
    {
        IEnumerator CheckLobbyMatch()
        {
            while(ticks<35) yield return null;
            bool ok=ocean && count==6 && duel.Side==2 && duel.rules.opponents==4 &&
                view[0].hullHp==9000 && view[2].hullHp==9500 && duel.detection.sensors[5].radar==95000 &&
                duel.Contact(2).IsDetected && duel.pilots[5].Target>=0;
            Debug.Log($"Lobby probe {(ok?"PASS":"FAIL")} {duel.Side} vs {duel.rules.opponents} enemy hull {view[2].hullHp} radar {duel.detection.sensors[5].radar}");
            Application.Quit(ok?0:1);
        }
    }
}
