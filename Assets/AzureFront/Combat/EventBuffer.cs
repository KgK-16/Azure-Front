using System.Collections.Generic;
using UnityEngine;

namespace AzureFront.Combat
{
    public enum BattleEventKind { Fired, Launched, Flare, Impact, Blast, Damage, Blocked, Ricochet, Lost, Rearmed }
    public struct BattleEvent
    {
        public BattleEventKind kind;
        public int source, target, module, value;
        public Round round;
        public Vector3 point, velocity;
    }

    // Consumers finish reading the borrowed list before the next simulation step.
    public sealed class EventBuffer
    {
        readonly List<BattleEvent> items = new(64);
        public int Count => items.Count;
        public BattleEvent this[int index] => items[index];
        internal void Clear() => items.Clear();
        internal void Add(BattleEventKind kind, int source, Vector3 point, Round round = default,
            int target = -1, int module = -1, int value = 0, Vector3 velocity = default)
        {
            items.Add(new BattleEvent
            {
                kind = kind,
                source = source,
                target = target,
                module = module,
                point = point,
                velocity = velocity,
                round = round,
                value = value
            });
        }
    }
}
