using UnityEngine;

namespace AzureFront.Sensors
{
    // Team-specific snapshot. Hidden tracks never expose the current transform.
    public interface IDetectableTarget
    {
        Vector3 Position { get; }
        Vector3 Velocity { get; }
        bool IsDetected { get; }
        bool IsAlive { get; }
    }

    public sealed class Track : IDetectableTarget
    {
        public UnitId Id { get; internal set; }
        public int Slot => Id.index;
        public float Radius { get; internal set; } = 16;
        public float Quality { get; internal set; }
        internal bool observed, designated;
        public bool CanShoot => IsDetected && Quality > .6f;
        public Vector3 Position { get; internal set; }
        public Vector3 Velocity { get; internal set; }
        public bool IsDetected { get; internal set; }
        public bool IsAlive { get; internal set; }
    }
}
