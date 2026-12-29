using System;
using AzureFront.Match;
using AzureFront.Sensors;

namespace AzureFront.AI
{
    // One target belongs to one hostile team. Update counts between decisions in the same tick.
    internal sealed class FleetCommander
    {
        readonly int[] counts, targets, orders;
        readonly BattleTuning tuning = BattleTuning.Current;

        public FleetCommander(int size)
        {
            counts = new int[size];
            targets = new int[size];
            orders = new int[size];
            Array.Fill(orders, -1);
        }

        public int Assignment(int id) => orders[id];

        // Reserve each choice immediately so later captains see earlier assignments.
        public void Plan(FjordDuel battle, int tick)
        {
            int interval = Math.Max(1, tuning.planTicks);
            if (tick % interval != 0) return;
            Observe(battle);
            for (int i = 1; i < orders.Length; i++)
            {
                if (battle.Crewed(i)) { orders[i] = -1; continue; }
                ref var ship = ref battle.detection.units[i];
                int rank = i < battle.Side ? i : i - battle.Side;
                var pilot = battle.pilots[i];
                pilot.band = ((rank + 1) / 2) * (rank % 2 == 0 ? 110 : -110);
                int leader = i < battle.Side ? 0 : battle.Side;
                int opposite = i < battle.Side ? battle.Side : 0;
                pilot.rally = UnityEngine.Vector3.Lerp(battle.spawn[leader], battle.spawn[opposite], .60f)
                    + battle.spawn[i] - battle.spawn[leader];
                orders[i] = ship.alive ? battle.pilots[i].Choose(ship.position, battle, tick, true) : -1;
                if (targets[i] >= 0) counts[targets[i]]--;
                targets[i] = orders[i];
                if (targets[i] >= 0) counts[targets[i]]++;
            }
        }

        public void Observe(FjordDuel battle)
        {
            Array.Clear(counts, 0, counts.Length);
            Array.Fill(targets, -1);
            for (int i = 0; i < targets.Length; i++) Update(battle, i);
        }

        public void Update(FjordDuel battle, int id)
        {
            if (targets[id] >= 0) counts[targets[id]]--;
            var main = battle.control[id].Groups[0];
            int target = !battle.Crewed(id) && battle.detection.units[id].alive && main.Authorized && main.Target is Track t ? t.Slot : -1;
            targets[id] = target < counts.Length ? target : -1;
            if (targets[id] >= 0) counts[targets[id]]++;
        }
        public int OtherCommitments(int id, int target) => counts[target] - (targets[id] == target ? 1 : 0);
    }
}
