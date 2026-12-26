using UnityEngine;

namespace AzureFront.Flight
{
    // Joint angles in degrees, X downward tilt and Y lateral swivel.
    public static class Turbine
    {
        public const float Radius = 2.35f;
        public const float Reach = 9; // Upper bound from pivot to nozzle rim.

        public static float SideLimit(float distanceToHull)
        {
            // Keep the entire nozzle cylinder clear of the hull.
            float space = distanceToHull - Radius - 0.1f;
            return Mathf.Asin(Mathf.Clamp01(space / Reach)) * Mathf.Rad2Deg;
        }

        public static Vector2 Move(Vector2 angles, Vector2 target, float sideLimit, float step)
        {
            target.x = Mathf.Clamp(target.x, 0, 120);
            target.y = Mathf.Clamp(target.y, -sideLimit, sideLimit);
            return Vector2.MoveTowards(angles, target, step);
        }

        public static Quaternion Rotation(float tilt, float side) =>
            Quaternion.AngleAxis(-tilt, Vector3.right) * Quaternion.AngleAxis(side, Vector3.up);
    }
}
