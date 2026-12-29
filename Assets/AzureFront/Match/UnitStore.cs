using System;
using UnityEngine;

namespace AzureFront
{
    // One dense module array per definition instance. The four turbine fields on
    // FlightState are a presentation projection for the S-70. See Docs/Decisions/Architecture.md.
    public sealed class UnitState
    {
        public readonly UnitDef definition;
        readonly int[] health;
        public UnitState(UnitDef definition)
        {
            this.definition = definition;
            health = new int[definition.modules.Length];
            Restore();
        }
        public void Restore()
        {
            for (int i = 0; i < health.Length; i++) health[i] = definition.modules[i].hp;
        }
        public int Health(int module) => health[module];
        internal void SetHealth(int module, int hp) => health[module] = Mathf.Clamp(hp, 0, definition.modules[module].hp);
        public int Damage(int module, int damage) => health[module] = Math.Max(0, health[module] - Math.Max(0, damage));
    }

    public sealed class UnitStore
    {
        readonly UnitState[] units;
        readonly int[] generations;
        public UnitStore(int capacity)
        {
            units = new UnitState[capacity];
            generations = new int[capacity];
        }
        public UnitId Bind(int slot, UnitState unit)
        {
            units[slot] = unit;
            return new UnitId(slot, ++generations[slot]);
        }
        public UnitState Resolve(UnitId id) => (uint)id.index < (uint)units.Length &&
            generations[id.index] == id.generation ? units[id.index] : null;
    }
}
