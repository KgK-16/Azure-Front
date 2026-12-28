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
        static bool CheckDetectionTiming()
        {
            // Targets at phases 50, 100 and 150 use radar, optics and proximity respectively.
            var manager=new Sensors.DetectionManager(null,4,1);
            manager.sensors[0]=Sensors.SensorComponent.Create(Sensors.ContactType.Spear);
            for(int i=0;i<4;i++)
            {
                ref var unit=ref manager.units[i];
                unit=Sensors.DetectableComponent.Create(Sensors.ContactType.Spear,i==0?0:1);
                unit.position=new Vector3(0,1000,i==0?0:i==1?15000:i==2?9000:3000);
                if(i>=2) unit.baseline=0;
                if(i==3) unit.visual=0;
            }
            for(int tick=0;tick<=550;tick++)
            {
                for(int j=1;j<=3;j++)
                {
                    if(tick==50*j+1) manager.units[j].position.z+=150000;
                    if(tick==50*j+201) manager.units[j].position.z-=150000;
                }
                manager.Step(tick);
                for(int j=1;j<=3;j++)
                {
                    int age=tick-50*j;
                    bool visible=(age>=0 && age<200) || age>=400;
                    var contact=manager.Contact(0,j);
                    if(contact.IsDetected!=visible || (visible && contact.Position!=manager.units[j].position))
                        return false;
                }
            }
            manager.units[3].alive=false;
            manager.Step(551);
            return !manager.Contact(0,3).IsDetected;
        }

        IEnumerator CheckLobbyMatch()
        {
            yield return WaitForProbeTick("-afLobbyProbe",55);
            bool timing=CheckDetectionTiming();
            bool ok=timing && ocean && count==6 && duel.Side==2 && duel.rules.opponents==4 &&
                view[0].hullHp==9000 && view[2].hullHp==9500 && duel.detection.sensors[5].radar==95000 &&
                duel.Contact(2).IsDetected && duel.pilots[5].Target>=0;
            Debug.Log($"Lobby probe {(ok?"PASS":"FAIL")} {duel.Side} vs {duel.rules.opponents} timing={timing} enemy hull {view[2].hullHp} radar {duel.detection.sensors[5].radar}");
            Application.Quit(ok?0:1);
        }
    }
}
