using UnityEngine;

namespace AzureFront.Flight
{
    // One force model with either Unity integration or a scene-independent step.
    internal sealed class CarrierMotion
    {
        readonly Rigidbody scene;
        Vector3 p, v, w, force, torque;
        Quaternion q;
        float kg;
        readonly Vector3 inertiaPerKg;
        internal Vector3 position { get => scene ? scene.position : p; set { if (scene) scene.position = value; else p = value; } }
        internal Vector3 linearVelocity { get => scene ? scene.linearVelocity : v; set { if (scene) scene.linearVelocity = value; else v = value; } }
        internal Vector3 angularVelocity { get => scene ? scene.angularVelocity : w; set { if (scene) scene.angularVelocity = value; else w = value; } }
        internal Quaternion rotation { get => scene ? scene.rotation : q; set { if (scene) scene.rotation = value; else q = value; } }
        internal float mass { get => scene ? scene.mass : kg; set { if (scene) scene.mass = value; else kg = value; } }
        internal Vector3 inertiaTensor => scene ? scene.inertiaTensor : inertiaPerKg * kg;
        internal float gravity => scene ? -Physics.gravity.y : 9.81f;

        internal CarrierMotion(Rigidbody scene, Vector3 start, UnitDef unit)
        {
            this.scene = scene;
            p = start;
            if (scene)
            {
                scene.centerOfMass = Vector3.zero;
                scene.linearDamping = 0;
                scene.angularDamping = .08f;
            }
            var size = unit.modules[0].box.size;
            inertiaPerKg = (Vector3.one * size.sqrMagnitude - Vector3.Scale(size, size)) / 12;
            mass = unit.massKg;
        }

        internal void Push(Vector3 applied, Vector3 local)
        {
            if (scene) scene.AddForceAtPosition(applied, PhysicsPoint.On(scene, local).position);
            else { force += applied; torque += Vector3.Cross(local, Quaternion.Inverse(q) * applied); }
        }
        internal void AddRelativeTorque(Vector3 value)
        {
            if (scene) scene.AddRelativeTorque(value);
            else torque += value;
        }

        internal void Advance()
        {
            if (scene) return;
            const float dt = SimulationTime.Step;
            v += (force / kg + Vector3.down * gravity) * dt;
            p += v * dt;
            var inertia = inertiaTensor;
            for (int j = 0; j < 3; j++) torque[j] /= inertia[j];
            w = Vector3.ClampMagnitude((w + q * torque * dt) * (1 - .08f * dt), 7);
            float speed = w.magnitude;
            if (speed > 1e-6f) q = Quaternion.Normalize(Quaternion.AngleAxis(speed * dt * Mathf.Rad2Deg, w / speed) * q);
            torque = force = Vector3.zero;
        }
    }
}
