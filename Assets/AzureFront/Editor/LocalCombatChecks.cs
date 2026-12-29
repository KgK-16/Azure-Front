#if UNITY_EDITOR
using AzureFront.Flight;
using AzureFront.Match;
using UnityEngine;

namespace AzureFront.Combat
{
    public static class LocalCombatChecks
    {
        // Reproduce missing local operations and stock exhaustion without a rendered player.
        public static void DiagnoseSupply()
        {
            var rules = new SkirmishRules { allies = 0, opponents = 1, gap = 2 };
            rules.red.hull = 30000;
            var battle = new FjordDuel(null, rules, 851);
            var range = new FireRange(Physics.defaultPhysicsScene, null, null) { RecordTraces = false, Rules = rules };
            var local = new LocalCombat(null, battle.spawn[0], range, battle);
            var ops = battle.operations;
            var view = new FlightState[2];
            for (int i = 0; i < 2; i++)
                view[i] = new FlightState
                {
                    position = battle.spawn[i],
                    rotation = Quaternion.identity,
                    hullHp = rules.Fleet(i).hull
                };
            ops.Observe(view, 0);
            battle.detection.Step(0);
            battle.detection.Step(100);
            battle.control[0].Lock(battle.Contact(1));
            ops.Request(true, true, false, false);
            local.Tick(view, 100);
            range.Step(true);
            if (range.ActiveOrdnanceCount != 1 || ops.Charges(0) != 15 || !ops.Power(0).Radar)
                throw new System.Exception("Missing headless combat");
            Debug.Log("[AF CHECK] Local launch, flare and radar without HUD");
            var pilot = battle.pilots[1];
            while (range.Stock(1).Take(Round.AP203)) { }
            pilot.UpdateService(view[1], battle, 100);
            pilot.UpdateService(view[1], battle, 2599);
            if (ops.MainFraction(1) > 0) throw new System.Exception("Early rearm");
            pilot.UpdateService(view[1], battle, 2600);
            if (ops.MainFraction(1) != 1) throw new System.Exception("AI rearm failed");
            Debug.Log("[AF CHECK] AI service at spawn after 2500 ticks");
            for (int i = 0; i < 2; i++)
            {
                while (range.Stock(i).Take(Round.AP203)) { }
                foreach (var cell in ops.Loadout(i))
                {
                    cell.Release();
                    while (cell.ReloadTicks > 0) cell.Tick();
                    cell.Release();
                }
            }
            view[1].hullHp = 15000;
            battle.Resolve(view, range.frame, 2650);
            if (battle.Result != null) throw new System.Exception("Active weapon ignored");
            var shot = ops.Flights[0];
            range.Cancel(shot);
            Object.DestroyImmediate(shot.shape.gameObject);
            battle.Resolve(view, range.frame, 2700);
            if (battle.Result != "VICTORY") throw new System.Exception("Fleet fraction scoring");
            Debug.Log("[AF CHECK] Exhaustion waited for ordnance and compared 9000/9000 vs 15000/30000");
        }
    }
}
#endif
