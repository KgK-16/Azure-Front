using System;
using UnityEngine;

namespace AzureFront
{
    public static class SimulationTime
    {
        public const int Frequency = 50;
        public const float Step = 1f / Frequency;
    }

    public interface ITerrain
    {
        TerrainCollider Ground { get; }
        Site[] Sites { get; }
        float Height(Vector3 p);
        float RoutePeak(Vector3 from, Vector3 to);
        float BlockPeak(int x, int z);
    }

    [Serializable]
    public class Site
    {
        public string id;
        public float x, z, y, yaw;
        public bool airfield;
        public Vector3 Position => new(x, y, z);
    }
}
