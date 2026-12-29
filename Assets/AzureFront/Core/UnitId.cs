using System;

namespace AzureFront
{
    [Serializable]
    public readonly struct UnitId : IEquatable<UnitId>
    {
        public readonly int index, generation;
        public UnitId(int index, int generation) { this.index = index; this.generation = generation; }
        public bool Equals(UnitId other) => index == other.index && generation == other.generation;
        public override bool Equals(object obj) => obj is UnitId id && Equals(id);
        public override int GetHashCode() => unchecked(index * 397 ^ generation);
    }
}
