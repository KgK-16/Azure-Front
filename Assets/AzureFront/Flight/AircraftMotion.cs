using UnityEngine;

namespace AzureFront.Flight
{
    internal struct AirCommand
    {
        internal Stick stick;
        internal int restart, flap;
        internal bool gear, brake, engineOff, burner, feather, hook, launch;
        internal float propPitch, vector;

        internal static AirCommand Sample(FlightSystems s, Stick stick, int restart) => new()
        {
            stick = stick,
            restart = restart,
            flap = s.flapMode,
            gear = s.gearDown,
            brake = s.braking,
            engineOff = s.off,
            burner = s.burner,
            feather = s.feather,
            hook = s.hook,
            launch = s.launch,
            propPitch = s.propPitch,
            vector = s.vector
        };

        internal void Apply(FlightSystems s)
        {
            s.flapMode = flap; s.gearDown = gear; s.braking = brake; s.off = engineOff;
            s.burner = burner; s.feather = feather; s.hook = hook; s.launch = launch;
            s.propPitch = propPitch; s.vector = vector;
        }
    }

    // Fixed-step flight over open water. The same integrator runs on both peers.
    // See Docs/Decisions/Architecture.md.
    internal sealed class AircraftMotion
    {
        internal readonly StationFlight solver;
        readonly Vector3 spawn;
        readonly Quaternion initial, principal;
        internal Vector3 position, velocity, angular;
        internal Quaternion rotation;
        internal AirCommand command;
        internal bool crashed;

        internal AircraftMotion(StationFlight solver, Vector3 start, float heading)
        {
            this.solver = solver;
            spawn = new Vector3(start.x, solver.data.alt_m, start.z);
            initial = Quaternion.Euler(0, heading, 0);
            principal = Quaternion.Euler(solver.data.axes);
            Reset(0);
        }

        internal void Reset(int generation)
        {
            solver.Reset();
            position = spawn;
            rotation = initial;
            angular = Vector3.zero;
            velocity = rotation * Vector3.forward * solver.data.speed_mps;
            command = AirCommand.Sample(solver.systems, new Stick { power = solver.data.throttle }, generation);
            crashed = false;
        }

        internal void Step(AirCommand input)
        {
            const float dt = SimulationTime.Step;
            if (input.restart != command.restart) Reset(input.restart);
            if (crashed) return;
            var s = solver.systems;
            if (s.Locked)
            {
                input = command;
                input.stick.axes = Vector3.zero;
                input.brake = false;
            }
            input.Apply(s);
            command = input;
            s.clearance = position.y;
            s.Travel(velocity.magnitude, dt);
            var (mass, center, inertia) = s.MassProperties(solver.state);
            var inverse = Quaternion.Inverse(rotation);
            var arm = rotation * center;
            solver.Step(inverse * velocity, inverse * angular, center, position.y + arm.y, input.stick, dt);
            s.Pilot(solver.Force.y / (mass * 9.81f), dt);
            velocity += (Vector3.down * 9.81f + rotation * solver.Force / mass) * dt;
            var torque = Quaternion.Inverse(principal) * solver.Moment;
            for (int i = 0; i < 3; i++) torque[i] /= Mathf.Max(.001f, inertia[i]);
            angular = Vector3.ClampMagnitude(angular + rotation * (principal * torque) * dt, 7);
            float speed = angular.magnitude;
            if (speed > 1e-6f)
                rotation = Quaternion.Normalize(Quaternion.AngleAxis(speed * Mathf.Rad2Deg * dt, angular / speed) * rotation);
            position += velocity * dt + arm - rotation * center;
            if (position.y > 1) return;
            crashed = true;
            s.unit.SetHealth(0, 0);
            velocity = angular = Vector3.zero;
        }
    }
}
