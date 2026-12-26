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
        static bool CheckRadarTiming()
        {
            var radar=new Sensors.DetectionManager(null,3,1);
            radar.sensors[0]=Sensors.SensorComponent.Create(Sensors.ContactType.Spear);
            radar.sensors[0].searchTicks=150;
            radar.sensors[0].trackTicks=100;
            radar.sensors[0].optics=0;
            for(int i=0;i<3;i++)
            {
                radar.units[i]=Sensors.DetectableComponent.Create(Sensors.ContactType.Spear,i==0?0:1);
                radar.units[i].position=new Vector3(0,1000,15000*i);
            }
            radar.units[2].baseline=0;
            for(int tick=0;tick<=250;tick++)
            {
                if(tick==110) { radar.units[1].baseline=0; radar.units[2].baseline=1; }
                if(tick==160) radar.units[2].baseline=0;
                radar.Step(tick);
                if(radar.Contact(0,1).IsDetected!=(tick<200) ||
                    radar.Contact(0,2).IsDetected!=(tick>=150 && tick<250)) return false;
            }
            return true;
        }

        IEnumerator CheckLobbyMatch()
        {
            while(ticks<35) yield return null;
            bool timing=CheckRadarTiming();
            bool ok=timing && ocean && count==6 && duel.Side==2 && duel.rules.opponents==4 &&
                view[0].hullHp==9000 && view[2].hullHp==9500 && duel.detection.sensors[5].radar==95000 &&
                duel.Contact(2).IsDetected && duel.pilots[5].Target>=0;
            Debug.Log($"Lobby probe {(ok?"PASS":"FAIL")} {duel.Side} vs {duel.rules.opponents} timing={timing} enemy hull {view[2].hullHp} radar {duel.detection.sensors[5].radar}");
            Application.Quit(ok?0:1);
        }
    }
}
