using UnityEngine;

namespace AzureFront.Flight
{
    // One point for a free projectile, or a sample on any rigid carrier (including ground vehicles).
    public struct PhysicsPoint
    {
        public Vector3 position, velocity;

        public static Vector3 Flow(Vector3 linear, Vector3 angular, Vector3 arm) =>
            linear + Vector3.Cross(angular, arm);

        public static PhysicsPoint At(Vector3 center, Vector3 linear, Vector3 angular, Vector3 arm) =>
            new() { position = center + arm, velocity = Flow(linear, angular, arm) };

        public static PhysicsPoint On(Rigidbody body, Vector3 station) =>
            At(body.worldCenterOfMass, body.linearVelocity, body.angularVelocity,
                body.rotation * (station - body.centerOfMass));
    }
}
