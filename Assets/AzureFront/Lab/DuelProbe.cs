using System.Collections;
using UnityEngine;

namespace AzureFront.Lab
{
    public sealed partial class FlightLab
    {
        // Exercise the real map projection, order handler, ship controllers and batteries.
        IEnumerator CheckDuel()
        {
            while(ticks<10) yield return null;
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
            if(!duel.placing || Mathf.Abs(duel.pending.y-Mathf.Min(setup.ceiling,view[1].position.y+100))>.1f)
                failure="altitude preview";
            ChartOrder(goal,false,false,true,0);
            Vector3 destination=ai.Destination;
            ChartOrder(Point(3),true,false,false,0);
            int start=ticks;
            while(ticks-start<12) yield return null;
            if(!ai.Moving || ai.Destination!=destination || ai.Target!=3) failure="independent orders";
            mapOpen=false;
            bool fired=false,evaded=false;
            while(ticks<450 && !(fired && evaded))
            {
                for(int i=1;i<count;i++)
                {
                    fired|=combat.guns[i].mainShots>0;
                    evaded|=duel.pilots[i].Evading(ticks) && duel.commands[i].yaw!=0;
                }
                yield return null;
            }
            if(!fired || !evaded) failure="fire and evasion";
            Debug.Log($"Skirmish probe {failure??"PASS"} count={count} target={ai.Target} altitude={destination.y} fire={fired} evade={evaded}");
            Application.Quit(failure==null?0:1);
        }
    }
}
