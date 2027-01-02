using System;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace AzureFront.Flight
{
    [Serializable]
    public sealed class AircraftData
    {
        public float kg, alt_m, speed_mps, throttle, throttle_per_s;
        public Vector3 com, inertia, axes;
        public FlightProfile profile;
        public Station[] stations;
        public Polar[] polars;
        public Jet[] jets;
        public Point[] air, hull, dragArea;

        [Serializable]
        public sealed class Station
        {
            public string id;
            public int type, index;
            public Vector3 position, rotation, mix, sampleOffset;
            public float massKg;
            public float area_m2, trim_deg, limit_deg, rate_dps, effect;
        }

        [Serializable]
        public struct Point
        {
            public float speed_mps, newton, tau_s, alt_m, rho_kg_m3, thrust, deg, cd, cl;
        }

        [Serializable] public sealed class Jet { public Point[] points; }

        [Serializable]
        public sealed class Polar
        {
            public float[] cl, cd;

            public Vector2 Sample(float angle)
            {
                float x = Mathf.Repeat(angle + 180, 360) * (cl.Length / 360f);
                int i = Mathf.FloorToInt(x) % cl.Length, j = (i + 1) % cl.Length;
                return Vector2.Lerp(new(cl[i], cd[i]), new(cl[j], cd[j]), x - Mathf.Floor(x));
            }
        }

        public VehicleSpec vehicle;
        public int Index(string id)
        {
            int index = Array.FindIndex(stations, s => s.id == id);
            if (index < 0) throw new InvalidOperationException(vehicle.id + ": missing station " + id);
            return index;
        }

        public static AircraftData Load(string resource = null) =>
            (resource == null ? VehicleRegistry.Default(true) : VehicleRegistry.ByPhysics(resource)).Plane();
    }

    public struct Stick
    {
        public Vector3 axes; // Pitch up, roll right, yaw right.
        public float power;
    }

    public sealed class StationFlight : IDisposable
    {
        public struct State
        {
            public float deflection, spool, integrity, alpha, rpm, strength;
            public bool detached, failed;
            public Vector3 force, lift, drag;
        }

        public readonly State[] state;
        public readonly AircraftData data;
        readonly Vector3[] chord, normal;
        public Vector3 Force { get; private set; }
        public Vector3 Moment { get; private set; }

        public StationFlight(AircraftData config)
        {
            data = config;
            systems = config.profile != null ? new FlightSystems(config) : null;
            while (surfaces < config.stations.Length && config.stations[surfaces].type == 0) surfaces++;
            if (systems != null)
            {
                var layout = systems.mechanism;
                left = data.Index(layout.wingIds[0]);
                right = data.Index(layout.wingIds[1]);
                tail = data.Index(layout.tailId);
                engine = data.Index(layout.engines[0]);
                lastEngine = data.Index(layout.engines[^1]);
            }
            offsets = new int[config.polars.Length + 1];
            for (int j = 0; j < config.polars.Length; j++) offsets[j + 1] = offsets[j] + config.polars[j].cl.Length;
            int n = config.stations.Length;
            samples = systems == null ? 1 : Mathf.Clamp(data.profile.wingSamples, 1, 3);
            arms = new Vector3[surfaces + 2 * (samples - 1)];
            cruise = new float[surfaces];
            for (int j = 0; j < surfaces; j++)
            {
                var station = config.stations[j];
                cruise[j] = config.polars[station.index].Sample(-station.rotation.x).x;
            }
            chord = new Vector3[n];
            normal = new Vector3[n];
            state = new State[n];
            for (int i = 0; i < n; i++)
            {
                var q = Quaternion.Euler(config.stations[i].rotation);
                chord[i] = q * Vector3.forward;
                normal[i] = q * Vector3.up;
            }
            Reset();
        }

        public void Reset()
        {
            systems?.Reset();
            Force = Moment = Vector3.zero;
            for (int i = 0; i < state.Length; i++)
                state[i] = new State { integrity = 1, strength = 1, deflection = data.stations[i].trim_deg, spool = data.throttle };
        }

        readonly int surfaces, samples;
        internal readonly int left, right, tail, engine, lastEngine;
        readonly float[] cruise;
        readonly Vector3[] arms;
        readonly int[] offsets;
        PanelLoads job;
        bool persistent;
        public readonly FlightSystems systems;
        public float Density { get; private set; }

        public void Prepare()
        {
            persistent = true;
            Allocate(Allocator.Persistent);
        }

        void Allocate(Allocator allocator)
        {
            if (job.panels.IsCreated) return;
            job.panels = new NativeArray<PanelLoads.Panel>(arms.Length, allocator);
            job.loads = new NativeArray<PanelLoads.Load>(arms.Length, allocator);
            job.table = new NativeArray<Vector2>(offsets[offsets.Length - 1], allocator);
            for (int j = 0; j < data.polars.Length; j++)
            {
                var p = data.polars[j];
                for (int i = 0; i < p.cl.Length; i++) job.table[offsets[j] + i] = new Vector2(p.cl[i], p.cd[i]);
            }
        }

        public void Dispose()
        {
            if (!job.panels.IsCreated) return;
            job.panels.Dispose();
            job.loads.Dispose();
            job.table.Dispose();
            persistent = false;
        }

        public float Atmosphere(float altitude, out float power)
        {
            var air = data.air;
            int j = 1;
            while (j < air.Length - 1 && air[j].alt_m < altitude) j++;
            var low = air[j - 1];
            var high = air[j];
            float t = Mathf.InverseLerp(low.alt_m, high.alt_m, altitude);
            power = Mathf.Lerp(low.thrust, high.thrust, t);
            return Mathf.Lerp(low.rho_kg_m3, high.rho_kg_m3, t);
        }

        public void Step(Vector3 velocity, Vector3 omega, Vector3 com, float altitude, Stick stick, float dt)
        {
            Allocate(Allocator.TempJob);
            Density = job.density = Atmosphere(altitude, out float power);
            Force = Moment = Vector3.zero;
            var sys = systems;
            var profile = data.profile;
            float ground = sys == null || sys.reduced ? 0 : Mathf.InverseLerp(profile.span * .6f, 0, sys.clearance);
            int count = sys != null && sys.reduced ? 1 : samples;
            int panelCount = 0;
            for (int i = 0; i < surfaces; i++)
            {
                var s = data.stations[i];
                ref var a = ref state[i];
                a.deflection = Mechanism.Deflect(s, a.deflection, stick.axes, dt);
                bool wing = sys != null && (i == left || i == right);
                float sweep = wing && sys != null ? Mathf.Cos(sys.sweep * Mathf.Deg2Rad) : 1;
                int slices = wing ? count : 1;
                var panel = new PanelLoads.Panel
                {
                    chord = chord[i],
                    normal = normal[i],
                    area = s.area_m2 * sweep / slices,
                    wing = wing,
                    induced = profile?.induced ?? 0,

                    offset = offsets[s.index],
                    count = data.polars[s.index].cl.Length,
                    angle = a.deflection * s.effect,
                    strength = a.detached ? 0 : a.integrity,
                    cruiseCl = cruise[i],
                    ground = ground,
                    flap = sys?.flap ?? 0,
                    brake = sys?.brake ?? 0,
                    spoiler = (profile?.spoiler ?? 0) * (sys?.brake ?? 0)
                };
                // Symmetric samples preserve the area and centroid of an intact panel.
                for (int j = 0; j < slices; j++)
                {
                    var r = s.position - com;
                    if (slices > 1) r.x += (j - (slices - 1) * .5f) * profile.sampleSpacing;
                    arms[panelCount] = r;
                    panel.v = PhysicsPoint.Flow(velocity, omega, r + s.sampleOffset);
                    job.panels[panelCount++] = panel;
                }
            }
            // One local aircraft. Avoid scheduling a handful of panels and waiting immediately.
            job.Run(panelCount);
            float burn = 0;
            for (int i = surfaces; i < state.Length; i++)
            {
                var s = data.stations[i];
                ref var a = ref state[i];
                a.force = a.lift = a.drag = Vector3.zero;
                if (a.detached || a.integrity <= 0) { a.spool = 0; continue; }
                var v = PhysicsPoint.Flow(velocity, omega, s.position - com);
                float speed = v.magnitude;
                if (s.type == 1)
                {
                    var jet = data.jets[s.index].points;
                    int k = 1;
                    while (k < jet.Length - 1 && jet[k].speed_mps < speed) k++;
                    var p = jet[k - 1];
                    var q = jet[k];
                    float f = Mathf.InverseLerp(p.speed_mps, q.speed_mps, speed);
                    float tau = Mathf.Lerp(p.tau_s, q.tau_s, f);
                    bool running = !a.failed && (sys == null || (!sys.off && sys.fuel > 0));
                    float demand = running ? Mathf.Clamp01(stick.power) : 0;
                    a.spool = Mathf.Lerp(a.spool, demand, 1 - Mathf.Exp(-dt / tau));
                    float thrust = Mathf.Lerp(p.newton, q.newton, f) * a.spool * power;
                    if (sys != null)
                    {
                        if (profile.prop)
                        {
                            float rpm = sys.feather ? 0 : Mathf.Sqrt(a.spool);
                            if (!running && !sys.feather) rpm = Mathf.Max(rpm, Mathf.Clamp01(speed / 280));
                            a.rpm = rpm * 1100;
                            thrust = Mathf.Min(thrust, 14980000f * a.spool / Mathf.Max(40, speed)) * sys.propPitch;
                            if (sys.feather) thrust = 0;
                        }
                        float boost = sys.burner && stick.power > .95f ? profile.afterburner : 0;
                        thrust *= 1 + boost;
                        if (running) burn += profile.burn * a.spool * (1 + boost * 3) / (state.Length - surfaces - 1);
                    }
                    var axis = sys == null || profile.vectorAngle == 0 ? chord[i] :
                        Quaternion.AngleAxis(-sys.vector * profile.vectorAngle, Vector3.right) * chord[i];
                    a.force = running ? axis * thrust : Vector3.zero;
                    if (profile != null && profile.prop && !running && !sys.feather)
                        a.force -= v * (.14f * Density * speed);
                }
                else
                {
                    var hull = data.hull;
                    bool measured = data.dragArea != null && data.dragArea.Length > 1;
                    float angle = measured ? Mathf.Abs(Mathf.Atan2(-v.y, v.z) * Mathf.Rad2Deg) : Vector3.Angle(v, chord[i]);
                    int k = 1;
                    while (k < hull.Length - 1 && hull[k].deg < angle) k++;
                    var p = hull[k - 1];
                    var q = hull[k];
                    float cd = Mathf.Lerp(p.cd, q.cd, Mathf.InverseLerp(p.deg, q.deg, angle));
                    float area = s.area_m2 * cd + (sys != null && sys.Extended ? .72f : 0);
                    // The measured curve already includes airframe and mounted store drag.
                    if (measured)
                    {
                        var curve = data.dragArea;
                        int j = 1;
                        while (j < curve.Length - 1 && curve[j].speed_mps < speed) j++;
                        var low = curve[j - 1];
                        var high = curve[j];
                        area += Mathf.Lerp(low.cd, high.cd, Mathf.InverseLerp(low.speed_mps, high.speed_mps, speed));
                    }
                    a.force = a.drag = v * (-.5f * Density * area * speed);
                    a.force.x -= .5f * Density * v.x * Mathf.Abs(v.x) * s.area_m2;
                    // Residual lift acts normal to the flow. See Docs/FighterChecks/Seablaze.md.
                    if (measured && v.y < 0)
                    {
                        float cl = Mathf.Lerp(p.cl, q.cl, Mathf.InverseLerp(p.deg, q.deg, angle));
                        float attached = (state[left].integrity + state[right].integrity) * .5f;
                        a.lift = new Vector3(0, v.z, -v.y) * (.5f * Density * speed * cl * attached);
                        a.force += a.lift;
                    }
                    else if (!measured) a.force.y -= .5f * Density * v.y * (Mathf.Abs(v.y) * .4f + Mathf.Abs(v.z) * .65f) * s.area_m2;
                }
            }
            int cursor = 0;
            for (int i = 0; i < state.Length; i++)
            {
                ref var a = ref state[i];
                if (i < surfaces)
                {
                    int slices = i == left || i == right ? count : 1;
                    a.alpha = 0;
                    a.lift = a.drag = Vector3.zero;
                    for (int j = 0; j < slices; j++, cursor++)
                    {
                        var result = job.loads[cursor];
                        a.alpha += result.alpha / slices;
                        a.lift += result.lift;
                        a.drag += result.drag;
                        Moment += Vector3.Cross(arms[cursor], result.lift + result.drag);
                    }
                    a.force = a.lift + a.drag;
                }
                Force += a.force;
                if (i >= surfaces) Moment += Vector3.Cross(data.stations[i].position - com, a.force);
            }
            if (sys != null)
            {
                sys.Consume(burn * dt);
                for (int j = 0; j < sys.released.Length; j++)
                {
                    // Loaded trim already includes mounted stores. Remove their contribution on release.
                    float area = profile.stores[j].dragArea - sys.racks[j].DragArea;
                    if (area == 0) continue;
                    var store = profile.stores[j];
                    var flow = PhysicsPoint.Flow(velocity, omega, store.position - com);
                    var drag = flow * (.5f * Density * flow.magnitude * area);
                    Force += drag;
                    Moment += Vector3.Cross(store.position - com, drag);
                }
            }
            if (!persistent) Dispose();
        }
    }

    public sealed class FighterFlight
    {
        public readonly Rigidbody body;
        public readonly StationFlight solver;
        public Stick command;
        public Vector3 wind;
        internal AircraftMotion predicted;
        internal Vector3 Velocity => predicted?.velocity ?? body.linearVelocity;
        internal Vector3 Angular => predicted?.angular ?? body.angularVelocity;

        public FighterFlight(Rigidbody rigidbody, AircraftData config)
        {
            body = rigidbody;
            solver = new StationFlight(config);
            body.useGravity = true;
            body.angularDamping = body.linearDamping = 0;
            body.mass = config.kg;
            body.centerOfMass = config.com;
            body.inertiaTensor = config.inertia;
            body.inertiaTensorRotation = Quaternion.Euler(config.axes);
        }

        public void Spawn(Vector3 point, float bearing)
        {
            var config = solver.data;
            point.y = config.alt_m;
            body.position = point;
            body.rotation = Quaternion.Euler(0, bearing, 0);
            body.linearVelocity = body.rotation * Vector3.forward * config.speed_mps;
            body.angularVelocity = Vector3.zero;
            solver.Reset();
            solver.systems?.Balance(body, solver.state);
            command = new Stick { power = config.throttle };
        }

        public void Tick(float dt)
        {
            var q = body.rotation;
            var inverse = Quaternion.Inverse(q);
            var sys = solver.systems;
            sys?.Travel(body.linearVelocity.magnitude, dt);
            sys?.Balance(body, solver.state);
            var center = body.worldCenterOfMass;
            solver.Step(inverse * (body.linearVelocity - wind), inverse * body.angularVelocity,
                inverse * (center - body.position), center.y, command, dt);
            sys?.Pilot(solver.Force.y / (body.mass * 9.81f), dt);
            body.AddForce(q * solver.Force, ForceMode.Force);
            body.AddTorque(q * solver.Moment, ForceMode.Force);
        }
    }
}
