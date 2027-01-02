using System;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Combat
{
    [Serializable]
    public struct HitReport
    {
        public int armour, remaining, damage, target, ship, ticks, count;
        public Result result;
        public Round round;
    }

    [Serializable]
    public struct GunStatus
    {
        public int left, right, delay, next, mainShots, smallShots;
        public HitReport[] hits;
        public Result result => hits != null && hits.Length > 0 ? hits[0].result : Result.None;
    }

    // At 50 Hz each barrel reloads independently. The battery spacing follows the configured reload.
    public sealed class Battery
    {
        public static int Reload => GunSet.Current.reloadTicks;
        public static int AutoInterval => GunSet.Current.interval;
        public GunStatus status;
        public readonly Magazine magazine = new();
        internal int reloadTicks = Reload;
        int previousTrigger, autoDelay, burst;
        readonly HitReport[] history = new HitReport[3];

        public void Reset(int trigger)
        {
            magazine.Fill();
            previousTrigger = trigger;
            status = default;
            autoDelay = burst = 0;
            Array.Clear(history, 0, history.Length);
        }

        public int Step(PilotCommand input, bool enabled, out Round type)
        {
            type = input.gatling ? GunSet.Current.Small : input.highExplosive ? GunSet.Current.Alternate : GunSet.Current.Main;
            if (status.left > 0) status.left--;
            if (status.right > 0) status.right--;
            if (status.delay > 0) status.delay--;
            for (int i = 0; i < history.Length; i++)
                if (history[i].ticks > 0) history[i].ticks--;
            if (autoDelay > 0) autoDelay--;
            bool fire = input.firing || input.trigger != previousTrigger;
            previousTrigger = input.trigger;
            if (!enabled || !fire) return -1;
            if (input.gatling)
            {
                return Defence();
            }
            return Main(type);
        }

        internal int Defence(bool automatic = false)
        {
            if (autoDelay > 0 || !magazine.Take(GunSet.Current.Small)) return -1;
            status.smallShots++;
            autoDelay = AutoInterval;
            if (automatic && ++burst >= GunSet.Current.burst) { autoDelay = GunSet.Current.pause; burst = 0; }
            return 2;
        }

        internal int Main(Round type)
        {
            int barrel = status.next;
            if (status.delay > 0 || (barrel == 0 ? status.left : status.right) > 0 || !magazine.Take(type)) return -1;
            if (barrel == 0) status.left = reloadTicks;
            else status.right = reloadTicks;
            status.delay = reloadTicks / 2;
            status.next = 1 - barrel;
            status.mainShots++;
            return barrel;
        }

        internal void Report(Result result, int ship, int target, int armour, int damage, int remaining, Round round)
        {
            int index = history.Length - 1;
            int count = 1;
            for (int i = 0; i < history.Length; i++)
            {
                var old = history[i];
                if (old.ticks <= 0 || old.ship != ship || old.target != target || old.result != result ||
                    old.round != round || old.armour != armour) continue;
                damage += old.damage;
                count += old.count;
                index = i;
                break;
            }
            for (int i = index; i > 0; i--) history[i] = history[i - 1];
            history[0] = new HitReport
            {
                ship = ship,
                target = target,
                armour = armour,
                damage = damage,
                remaining = remaining,
                round = round,
                result = result,
                count = count,
                ticks = 145
            };
            status.hits = history;
        }
    }
}
