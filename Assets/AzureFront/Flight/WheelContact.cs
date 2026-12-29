using UnityEngine;

namespace AzureFront.Flight
{
    public static class WheelContact
    {
        // Terrain and deck providers return negative infinity over open water.
        public static void Step(FighterFlight plane, System.Func<Vector3, float> height, float steering, float dt, bool deck = false)
        {
            var body = plane.body;
            var sys = plane.solver.systems;
            var q = body.rotation;
            float speed = body.linearVelocity.magnitude;
            for (int i = 0; i < sys.wheels.Length; i++)
            {
                var leg = sys.profile.legs[i];
                ref var wheel = ref sys.wheels[i];
                wheel.compression = 0;
                wheel.steer = sys.Extended ? leg.steer * steering * Mathf.InverseLerp(50, 5, speed) : 0;
                if (!sys.Extended) { wheel.spin = 0; continue; }
                var point = body.position + q * (leg.Position(1) - Vector3.up * leg.radius);
                float depth = height(point) - point.y;
                float share = i == 2 ? .16f : .42f;
                if (depth > 0)
                {
                    var v = body.GetPointVelocity(point);
                    var forward = Vector3.ProjectOnPlane(q * Quaternion.Euler(0, wheel.steer, 0) * Vector3.forward, Vector3.up).normalized;
                    var right = Vector3.Cross(Vector3.up, forward);
                    float longitudinal = Vector3.Dot(v, forward);
                    wheel.compression = Mathf.Min(depth, .32f);
                    float normal = body.mass * share * Mathf.Clamp(depth * 90 - v.y * 14, 0, 72);
                    float brake = sys.braking && i < 2 ? .65f : .016f;
                    var force = Vector3.up - forward * (brake * Mathf.Clamp(longitudinal, -1, 1))
                        - right * (.7f * Mathf.Clamp(Vector3.Dot(v, right) * .35f, -1, 1));
                    body.AddForceAtPosition(force * normal, point);
                    wheel.spin = longitudinal / leg.radius;
                    if (deck && sys.profile.carrier && i == 2)
                    {
                        if (longitudinal >= 75) sys.launch = false;
                        if (sys.launch && longitudinal < 75) body.AddForce(forward * 28, ForceMode.Acceleration);
                        if (sys.hook && longitudinal > 0) body.AddForce(-forward * Mathf.Min(28, longitudinal / dt), ForceMode.Acceleration);
                    }
                }
                else wheel.spin = Mathf.MoveTowards(wheel.spin, 0, dt * 18);
                wheel.angle = Mathf.Repeat(wheel.angle + wheel.spin * dt * Mathf.Rad2Deg, 360);
            }
        }
    }
}
