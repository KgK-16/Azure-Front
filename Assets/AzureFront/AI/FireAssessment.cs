using AzureFront.Sensors;
using UnityEngine;

namespace AzureFront.AI
{
    internal static class FireAssessment
    {
        // Only observed motion and actual firing events contribute to danger.
        public static float Threat(Track track, Vector3 origin, bool firing)
        {
            float closing = Vector3.Dot(track.Velocity, (origin - track.Position).normalized);
            return Mathf.Clamp01(closing / 80) + (firing ? 1 : 0);
        }

        // Retain a pursuit goal outside gun range. Alignment and fire permission are separate.
        public static float Priority(float squaredDistance, float danger, int assigned) =>
            (1 + danger) / ((1 + assigned * .6f) * (1 + squaredDistance / 25000000));
    }
}
