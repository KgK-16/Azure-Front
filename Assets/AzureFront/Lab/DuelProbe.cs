using System.Collections;
using UnityEngine;

namespace AzureFront.Lab
{
    public sealed partial class FlightLab
    {
        IEnumerator WaitForProbeTick(string mode,int target)
        {
            double deadline=Time.realtimeSinceStartupAsDouble+30;
            while(ticks<target)
            {
                if(duel.Result!=null || Time.realtimeSinceStartupAsDouble>=deadline)
                {
                    Debug.LogError($"{mode} {gameObject.scene.name} stopped at {ticks}/{target} result={duel.Result??"timeout"} selected={duel.selected} contact={duel.Contact(duel.Side).IsDetected}");
                    StopAllCoroutines();
                    Application.Quit(2);
                    yield break;
                }
                yield return null;
            }
        }

        // Exercise the real map projection, order handler, ship controllers and batteries.
        IEnumerator CheckDuel()
        {
            yield return WaitForProbeTick("-afDuelProbe",50);
            mapOpen=duel.commandMode=true;
            yield return null;
            yield return null;
            string failure=null;
            for(int i=0;i<count;i++)
                if(view[i].hullHp!=9000) failure="hull";
            Vector2 Point(int id) => FjordMap.Bounds.center+
                new Vector2(view[id].position.x,-view[id].position.z)*(FjordMap.Bounds.width/75000);
            ChartOrder(Point(1),true,false,false,0);
            var ai=duel.pilots[1];
            if(duel.selected!=1 || count!=6) failure="formation selection";
            Vector2 goal=FjordMap.Bounds.center;
            ChartOrder(goal,false,true,false,120);
            if(!duel.placing || Mathf.Abs(duel.pending.y-OrderAltitude(OrderAltitude(view[1].position.y)+100))>.1f)
                failure="altitude preview";
            ChartOrder(goal,false,false,true,0);
            Vector3 destination=ai.Destination;
            if(!duel.Contact(3).IsDetected || hud.PickShip(Point(3),true)!=3 || duel.selected!=1)
            {
                Debug.LogError($"-afDuelProbe {gameObject.scene.name} prerequisite failed tick={ticks} contact={duel.Contact(3).IsDetected} pick={hud.PickShip(Point(3),true)} selected={duel.selected}");
                Application.Quit(2);
                yield break;
            }
            ChartOrder(Point(3),true,false,false,0);
            int start=ticks;
            yield return WaitForProbeTick("-afDuelProbe",start+12);
            if(!ai.Moving || ai.Destination!=destination || ai.Target!=3) failure="independent orders";
            mapOpen=false;
            bool fired=false,evaded=false;
            double deadline=Time.realtimeSinceStartupAsDouble+30;
            while(ticks<450 && duel.Result==null && Time.realtimeSinceStartupAsDouble<deadline && !(fired && evaded))
            {
                for(int i=1;i<count;i++)
                {
                    fired|=combat.guns[i].mainShots>0;
                    evaded|=duel.pilots[i].Evading(ticks) && duel.commands[i].yaw!=0;
                }
                yield return null;
            }
            if(!fired || !evaded) failure=$"fire and evasion at {ticks} result={duel.Result} scene={gameObject.scene.name}";
            Debug.Log($"Skirmish probe {gameObject.scene.name} {failure??"PASS"} count={count} target={ai.Target} altitude={destination.y} fire={fired} evade={evaded}");
            Application.Quit(failure==null?0:1);
        }
    }
}
