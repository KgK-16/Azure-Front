using UnityEngine;

namespace AzureFront
{
    [CreateAssetMenu(menuName = "Azure Front/Battle tuning")]
    public sealed class BattleTuning : ScriptableObject
    {
        static BattleTuning cached;
        public static BattleTuning Current => cached ? cached : cached = Resources.Load<BattleTuning>("BattleTuning");

        [Header("Fleet")]
        [Min(1), Tooltip("Team planning interval in 50 Hz ticks")] public int planTicks = 25;
        [Min(1), Tooltip("Score multiplier for retaining a detected target")] public float retention = 1.25f;
        [Min(0), Tooltip("Evasion phase advance in radians per tick")] public float evasionRate = .0038f;
        [Min(0), Tooltip("Additional radians per tick per ship index")] public float evasionSpread = .0002f;
        [Min(0), Tooltip("Minimum terrain clearance in metres")] public float clearance = 100;
        [Range(0, 1), Tooltip("AP fraction triggering withdrawal before personality variation")] public float withdrawAt = .15f;
        [Range(0, 1), Tooltip("Utility advantage required to switch tactics")] public float switchMargin = .15f;
        [Min(1), Tooltip("Continuous service time in seconds")] public int serviceSeconds = 50;
        [Min(1), Tooltip("Untimed stalemate delay after hull loss in seconds")] public int stalemateSeconds = 600;
        [Range(0, 90), Tooltip("CIWS clearance turn in degrees")] public float clearanceTurn = 25;
        [Header("Guidance")]
        [Min(0), Tooltip("Initial turn before navigation in 50 Hz ticks")] public int turnTicks = 50;
        [Min(0), Tooltip("Minimum closing speed for navigation in metres per second")] public float closingThreshold = 100;
        [Min(0), Tooltip("Dimensionless navigation constant")] public float navigationGain = 3.5f;
        [Min(0), Tooltip("Prediction after loss of track in 50 Hz ticks")] public int memoryTicks = 60;
        [Min(0), Tooltip("Final glide approach distance in metres")] public float terminalRange = 500;
        [Range(0, 1), Tooltip("Maximum glide descent in metres per metre of range")] public float glideSlope = .25f;
        [Header("Fighter mouse assistance")]
        [Min(0), Tooltip("Aim smoothing rate in inverse seconds")] public float aimRate = 16;
        [Range(0, 1), Tooltip("Fraction of velocity direction blended into nose direction")] public float pathBlend = .24f;
    }
}
