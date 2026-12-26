using UnityEngine;

namespace AzureFront.Flight
{
    // Host simulation. Local +X starboard, +Y up, +Z bow.
    public sealed class SpearFlight
    {
        readonly SpearSetup setup;
        readonly Rigidbody body;
        readonly Vector3 start;
        readonly float heading;
        PilotCommand previous;
        FlightState state;
        int elapsedTicks;

        public SpearFlight(Rigidbody body, SpearSetup setup, float heading=0)
        {
            this.body = body;
            this.setup = setup;
            start = body.position;
            this.heading=heading;
            setup.mass.Apply(body);
            body.centerOfMass = Vector3.zero;
            body.linearDamping = 0;
            body.angularDamping = 0.08f;
            ResetFlight(0);
        }

        void ResetFlight(int run)
        {
            body.position = start;
            body.rotation = Quaternion.Euler(0,heading,0);
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            state = new FlightState {
                altitude = start.y, heading=heading, assist = true, run = run,
                engineHp = Vector4.one * setup.engineHp, hullHp = setup.hullHp,
                mainGun = new Vector2(0,10), defenceGun = new Vector2(180,30)
            };
            elapsedTicks = 0;
        }

        public void PlaceForSurvey(Vector3 p)
        {
            body.position=p;
            body.linearVelocity=body.angularVelocity=Vector3.zero;
            state.altitude=p.y;
            state.throttle=0;
        }

        public FlightState Read()
        {
            state.position = body.position;
            state.rotation = body.rotation;
            state.velocity = body.linearVelocity;
            state.angularVelocity = body.angularVelocity;
            return state;
        }

        public int Hit(int damage, int engine)
        {
            if (engine < 0) return state.hullHp = Mathf.Max(0,state.hullHp-damage);
            state.engineHp[engine] = Mathf.Max(0,state.engineHp[engine]-damage);
            return (int)state.engineHp[engine];
        }

        public void Step(PilotCommand input, float dt)
        {
            if (input.reset != previous.reset)
            {
                ResetFlight(input.reset);
                input.ReleaseAxes();
            }
            else
            {
                // Cutting thrust alone must produce the failure response.
                for (int i = 0; i < 4; i++)
                    if ((input.failures & (1 << i)) != 0) state.engineHp[i] = 0;
                if (input.instructor != previous.instructor) state.assist = !state.assist;
            }
            previous = input;
            if (state.hullHp == 0)
            {
                state.lift = state.throttle = 0;
                state.enginePower = Vector4.zero;
                ApplyDrag();
                return;
            }
            // Both mounts converge on the far side of the centered camera ray.
            // Free look locks hull-relative joint angles.
            if (!input.freeLook && input.sight.sqrMagnitude > 0.9f && input.sight.sqrMagnitude < 1.1f)
            {
                var target = Quaternion.Inverse(body.rotation) * input.sight.normalized * GunMount.SightRadius(setup.length);
                state.mainGun = GunMount.Main.Step(state.mainGun,target,dt);
                state.defenceGun = GunMount.Defence.Step(state.defenceGun,target,dt);
            }
            // The timer measures acceleration without driving it.
            if (!state.cruiseReached && (input.throttle > 0 || elapsedTicks > 0))
            {
                state.cruiseReached = body.linearVelocity.magnitude * 3.6f >= setup.cruiseKmh;
                if (!state.cruiseReached) elapsedTicks++;
                state.accelerationTime = elapsedTicks * dt;
            }
            state.throttle = Mathf.Clamp01(state.throttle + input.throttle * setup.throttleRate * dt);
            Vector3 angles = body.rotation.eulerAngles;
            Vector3 omega = Quaternion.Inverse(body.rotation) * body.angularVelocity;

            if (state.assist)
            {
                state.heading = Mathf.Repeat(state.heading + input.yaw * setup.turnRate * dt, 360);
                state.altitude = Mathf.Clamp(state.altitude + input.climb * setup.climbRate * dt, 10, setup.ceiling);
            }
            else
            {
                state.heading = angles.y;
                state.altitude = body.position.y;
            }

            // Requested angular acceleration accounts for existing rotation.
            Vector3 error = new Vector3(
                Mathf.DeltaAngle(angles.x, 0),
                Mathf.DeltaAngle(angles.y, state.heading),
                Mathf.DeltaAngle(angles.z, -input.roll * setup.bankAngle)) * Mathf.Deg2Rad;
            Vector3 demand = error * 0.85f - omega * 1.65f;
            Vector3 gyro = state.assist
                ? Vector3.ClampMagnitude(demand, setup.gyroAcceleration * Mathf.Deg2Rad)
                : Vector3.zero;
            body.AddRelativeTorque(Vector3.Scale(gyro, body.inertiaTensor));
            Vector3 torque = Vector3.Scale(demand - gyro, body.inertiaTensor);

            Vector3 thrust = ApplyEngines(input, torque, dt);
            ApplyChambers(input, torque.x - thrust.x, thrust.y);
            ApplyDrag();
        }

        // Returns pitch torque and vertical thrust.
        Vector3 ApplyEngines(PilotCommand input, Vector3 torque, float dt)
        {
            float maxForce = setup.thrustNewton;
            float authority = maxForce * (setup.rightAft.x + setup.rightMid.x);
            float bank = state.assist ? Mathf.Clamp(-torque.z / (0.32f * authority), -1, 1) : input.roll;
            float steer = state.assist ? Mathf.Clamp(torque.y / authority, -1, 1) : input.yaw;
            Vector3 result = Vector3.zero;
            for (int i = 0; i < 4; i++)
            {
                // Differential thrust responds while the slow turbine joints turn.
                float trim = steer * Mathf.Min(0.46f, state.throttle);
                float power = Mathf.Clamp01(state.throttle + (i < 2 ? trim : -trim));
                state.enginePower[i] = state.engineHp[i] > 0 ? power : 0;
                if (state.engineHp[i] > 0) Aim(i, input, bank, steer, dt);
                Quaternion rotation = Turbine.Rotation(state.tilt[i], state.swivel[i]);
                Vector3 localForce = rotation * Vector3.forward * (state.enginePower[i] * maxForce);
                Vector3 worldForce = body.rotation * localForce;
                Push(worldForce, setup.Mount(i));
                result.x += Vector3.Cross(setup.Mount(i), localForce).x;
                result.y += worldForce.y;
            }
            return result;
        }

        void Aim(int i, PilotCommand input, float bank, float steer, float dt)
        {
            Vector2 angles = new(state.tilt[i], state.swivel[i]);
            Vector2 target = angles;
            if (state.assist)
            {
                target.x = (i < 2 ? 1 : -1) * bank * 10;
                target.y = -steer * setup.YawLimit(i);
            }
            else if (input.roll != 0) target.x = (i < 2 ? 1 : -1) * bank * 120;
            if (!state.assist && input.yaw != 0) target.y = -steer * setup.YawLimit(i);
            if (input.tilt != 0) target.x = input.tilt > 0 ? 120 : 0;
            if (input.swivel != 0) target.y = input.swivel * setup.YawLimit(i);
            angles = Turbine.Move(angles, target, setup.YawLimit(i), setup.pivotRate * dt);
            state.tilt[i] = angles.x;
            state.swivel[i] = angles.y;
        }

        void ApplyChambers(PilotCommand input, float pitchTorque, float engineLift)
        {
            float gravity = -Physics.gravity.y;
            float arm = Mathf.Max(0.1f, setup.chamberArm);
            float vertical = state.assist
                ? 0.55f * (state.altitude - body.position.y) - 1.35f * body.linearVelocity.y
                : 2.5f * input.climb;
            vertical = Mathf.Clamp(vertical, -4, 4);
            float hover = body.mass * gravity / 2;
            float pitch = state.assist ? -pitchTorque / (2 * arm) : 0;
            float baseForce = hover + (body.mass * vertical - (state.assist ? engineLift : 0)) / 2;
            state.lift = 0;
            for (int end = -1; end <= 1; end += 2)
            {
                float force = Mathf.Clamp(baseForce + end * pitch, 0, setup.chamberNewton);
                // Hull-relative attachment, world-vertical lift. See Docs/Decisions/Flight.md.
                Push(Vector3.up * force, new Vector3(0, 0, end * arm));
                state.lift += force / (2 * hover);
            }
        }

        void Push(Vector3 worldForce, Vector3 localPoint)
        {
            body.AddForceAtPosition(worldForce, body.position + body.rotation * localPoint);
        }

        void ApplyDrag()
        {
            // Mass affects acceleration through the rigidbody, not the drag force.
            Vector3 v = Quaternion.Inverse(body.rotation) * body.linearVelocity;
            Vector3 drag = new(1120000 * v.x, 480000 * v.y, setup.axialDrag * v.z * Mathf.Abs(v.z));
            body.AddRelativeForce(-drag);
        }
    }
}
