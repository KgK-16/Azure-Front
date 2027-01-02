using UnityEngine;

namespace AzureFront.Audio.Flight
{
    public static class PassGeometry
    {
        // A cheap closest approach query for a previously selected nearby object.
        // Coordinates in metres, world axes fixed for the duration of this step.
        // The caller handles teleports, first observations and per-object cooldown.
        public static bool ClosestInStep(Vector3 from, Vector3 to,
            Vector3 earFrom, Vector3 earTo, Vector3 up, Vector3 right,
            out float stepFraction, out float signedHeight,
            out float lateralMiss, out float distance, out float travelSign)
        {
            stepFraction = signedHeight = lateralMiss = distance = travelSign = 0f;
            Vector3 p = from - earFrom;
            Vector3 delta = (to - earTo) - p;
            float sq = delta.sqrMagnitude;
            if (sq < 1e-8f || up.sqrMagnitude < 1e-8f) return false;
            float a = -Vector3.Dot(p,delta)/sq;
            if (a <= 0f || a > 1f) return false;
            Vector3 at = p + a*delta;
            Vector3 vertical = up.normalized;
            stepFraction = a;
            signedHeight = Vector3.Dot(at,vertical);
            lateralMiss = (at - signedHeight * vertical).magnitude;
            distance = at.magnitude;
            // Do not infer motion direction from an orbiting camera.
            float side = Vector3.Dot(to-from,right);
            travelSign = Mathf.Abs(side)<1e-5f ? 0f : Mathf.Sign(side);
            return true;
        }
    }
}
