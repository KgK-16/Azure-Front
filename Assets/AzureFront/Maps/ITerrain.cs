using System;
using UnityEngine;

namespace AzureFront
{
    public interface ITerrain
    {
        int CollisionMask { get; }
        int GridSide { get; }
        float CellSize { get; }
        bool Raycast(Ray ray, out RaycastHit hit, float distance);
        bool NearGround(Vector3 from, Vector3 to);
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
        public float Left => airfield ? -34 : -170;
        public float Right => airfield ? 460 : 170;
        public float HalfLength => airfield ? 1252 : 135;
        public Vector3 Position => new(x, y, z);
    }
}
