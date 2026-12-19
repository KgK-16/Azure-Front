using UnityEngine;

namespace AirFront.Flight
{
    // Углы шарнира в градусах. X — наклон сопла вниз, Y — боковой поворот.
    public static class Turbine
    {
        public const float Radius = 2.35f;
        public const float Reach = 9; // верхняя оценка от шарнира до края сопла

        public static float SideLimit(float distanceToHull)
        {
            // Весь цилиндр должен остаться снаружи боковой границы корпуса.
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
