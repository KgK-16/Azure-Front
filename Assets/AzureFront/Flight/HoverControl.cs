using UnityEngine;

namespace AzureFront.Flight
{
    [System.Serializable]
    public sealed class HoverControl
    {
        public bool enabled;
        public float climbRate, turnRate, bankAngle, gyroAcceleration;
        public float attitudeGain, damping, heightGain, climbDamping;

        internal float Vertical(FlightState state, CarrierMotion motion) =>
            heightGain * (state.altitude - motion.position.y) - climbDamping * motion.linearVelocity.y;

        internal Vector3 Resolve(ref FlightState state, PilotCommand input, CarrierMotion motion,
            ITerrain terrain, float ceiling, float dt, out Vector3 gyro)
        {
            Vector3 angles = motion.rotation.eulerAngles;
            Vector3 omega = Quaternion.Inverse(motion.rotation) * motion.angularVelocity;

            if (state.assist)
            {
                state.heading = Mathf.Repeat(state.heading + input.yaw * turnRate * dt, 360);
                float ground = terrain != null ? Mathf.Max(0, terrain.Height(motion.position)) : 0;
                state.altitude = Mathf.Clamp(state.altitude + input.climb * climbRate * dt,
                    Mathf.Min(ground + 10, ceiling), ceiling);
            }
            else
            {
                state.heading = angles.y;
                state.altitude = motion.position.y;
            }

            // Requested angular acceleration accounts for existing rotation.
            Vector3 error = new Vector3(
                Mathf.DeltaAngle(angles.x, 0),
                Mathf.DeltaAngle(angles.y, state.heading),
                Mathf.DeltaAngle(angles.z, -input.roll * bankAngle)) * Mathf.Deg2Rad;
            Vector3 demand = error * attitudeGain - omega * damping;
            gyro = state.assist
                ? Vector3.ClampMagnitude(demand, gyroAcceleration * Mathf.Deg2Rad)
                : Vector3.zero;
            return demand;
        }
    }

    [System.Serializable]
    public sealed class HoverMechanism
    {
        public float throttleRate, pivotRate, assistedTilt, manualTilt, differential;

        internal void Aim(SpearSetup setup, ref FlightState state, int i, PilotCommand input, float bank, float steer, float dt)
        {
            Vector2 angles = new(state.tilt[i], state.swivel[i]);
            Vector2 target = angles;
            if (state.assist)
            {
                target.x = (i < 2 ? 1 : -1) * bank * assistedTilt;
                target.y = -steer * setup.YawLimit(i);
            }
            else if (input.roll != 0) target.x = (i < 2 ? 1 : -1) * bank * manualTilt;
            if (!state.assist && input.yaw != 0) target.y = -steer * setup.YawLimit(i);
            if (input.tilt != 0) target.x = input.tilt > 0 ? manualTilt : 0;
            if (input.swivel != 0) target.y = input.swivel * setup.YawLimit(i);
            angles = Turbine.Move(angles, target, setup.YawLimit(i), pivotRate * dt);
            state.tilt[i] = angles.x;
            state.swivel[i] = angles.y;
        }

    }
}
