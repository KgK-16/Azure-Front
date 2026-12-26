using System;
using UnityEngine;

namespace AzureFront.Flight
{
    [Serializable]
    public sealed class AircraftData
    {
        public float kg, alt_m, speed_mps, throttle, throttle_per_s;
        public Vector3 com, inertia, axes;
        public Station[] stations;
        public Polar[] polars;
        public Jet[] jets;
        public Point[] air, hull;

        [Serializable] public sealed class Station
        {
            public string id;
            public int type, index;
            public Vector3 position, rotation, mix;
            public float area_m2, trim_deg, limit_deg, rate_dps, effect;
        }

        [Serializable] public struct Point
        {
            public float speed_mps, newton, tau_s, alt_m, rho_kg_m3, thrust, deg, cd;
        }

        [Serializable] public sealed class Jet { public Point[] points; }

        [Serializable] public sealed class Polar
        {
            public float[] cl, cd;

            public Vector2 Sample(float angle)
            {
                float x = Mathf.Repeat(angle + 180, 360) * (cl.Length / 360f);
                int i = Mathf.FloorToInt(x) % cl.Length, j = (i + 1) % cl.Length;
                return Vector2.Lerp(new(cl[i],cd[i]), new(cl[j],cd[j]), x - Mathf.Floor(x));
            }
        }

        public static AircraftData Load(string resource="TwinFin") => JsonUtility.FromJson<AircraftData>(Resources.Load<TextAsset>(resource).text);
    }

    public struct Stick
    {
        public Vector3 axes; // Pitch up, roll right, yaw right.
        public float power;
    }

    public sealed class StationFlight
    {
        public struct State
        {
            public float deflection, spool, integrity, alpha;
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
            int n = config.stations.Length;
            chord = new Vector3[n];
            normal = new Vector3[n];
            state = new State[n];
            for (int i=0; i<n; i++)
            {
                var q = Quaternion.Euler(config.stations[i].rotation);
                chord[i] = q * Vector3.forward;
                normal[i] = q * Vector3.up;
            }
            Reset();
        }

        public void Reset()
        {
            for (int i=0; i<state.Length; i++)
                state[i] = new State { integrity=1, deflection=data.stations[i].trim_deg, spool=data.throttle };
        }

        // All cross products use body axes. The adapter rotates both resultants once.
        public void Step(Vector3 velocity, Vector3 omega, Vector3 com, float altitude, Stick stick, float dt)
        {
            var air = data.air;
            int j = 1;
            while (j < air.Length-1 && air[j].alt_m < altitude) j++;
            var low = air[j-1];
            var high = air[j];
            float t = Mathf.InverseLerp(low.alt_m, high.alt_m, altitude);
            float rho = Mathf.Lerp(low.rho_kg_m3, high.rho_kg_m3, t);
            float power = Mathf.Lerp(low.thrust, high.thrust, t);
            Force = Moment = Vector3.zero;
            for (int i=0; i<state.Length; i++)
            {
                var s = data.stations[i];
                ref var a = ref state[i];
                a.force = a.lift = a.drag = Vector3.zero;
                a.alpha = 0;
                if (a.integrity <= 0) continue;
                var r = s.position - com;
                var v = velocity + Vector3.Cross(omega,r);
                if (s.type == 0)
                {
                    // Full input reaches either stop even when neutral is trimmed off center.
                    float demand = Vector3.Dot(s.mix,stick.axes);
                    float target = s.limit_deg>0 ? s.trim_deg + demand - Mathf.Abs(demand)*s.trim_deg/s.limit_deg : 0;
                    target = Mathf.Clamp(target,-s.limit_deg,s.limit_deg);
                    a.deflection = Mathf.MoveTowards(a.deflection,target,s.rate_dps*dt);
                    float u = Vector3.Dot(v,chord[i]), w = Vector3.Dot(v,normal[i]);
                    float square = u*u + w*w;
                    if (square < 1e-8f) continue;
                    a.alpha = Mathf.Atan2(-w,u) * Mathf.Rad2Deg;
                    var c = data.polars[s.index].Sample(a.alpha + a.deflection*s.effect);
                    // One speed factor is already in the unnormalized direction.
                    float k = .5f*rho*s.area_m2*Mathf.Sqrt(square)*a.integrity;
                    a.lift = (u*normal[i] - w*chord[i]) * (k*c.x);
                    a.drag = -(u*chord[i] + w*normal[i]) * (k*c.y);
                    a.force = a.lift + a.drag;
                }
                else if (s.type == 1)
                {
                    var jet = data.jets[s.index].points;
                    float speed = v.magnitude;
                    int k = 1;
                    while (k < jet.Length-1 && jet[k].speed_mps < speed) k++;
                    var p = jet[k-1];
                    var q = jet[k];
                    float f = Mathf.InverseLerp(p.speed_mps,q.speed_mps,speed);
                    float tau = Mathf.Lerp(p.tau_s,q.tau_s,f);
                    a.spool = Mathf.Lerp(a.spool,Mathf.Clamp01(stick.power),1-Mathf.Exp(-dt/tau));
                    a.force = chord[i] * (Mathf.Lerp(p.newton,q.newton,f)*a.spool*power*a.integrity);
                }
                else
                {
                    if (v.sqrMagnitude < 1e-8f) continue;
                    var hull = data.hull;
                    float angle = Vector3.Angle(v,chord[i]);
                    int k = 1;
                    while (k < hull.Length-1 && hull[k].deg < angle) k++;
                    var p = hull[k-1];
                    var q = hull[k];
                    float cd = Mathf.Lerp(p.cd,q.cd,Mathf.InverseLerp(p.deg,q.deg,angle));
                    a.force = a.drag = v * (-.5f*rho*s.area_m2*cd*v.magnitude*a.integrity);
                }
                Force += a.force;
                Moment += Vector3.Cross(r,a.force);
            }
        }
    }

    public sealed class FighterFlight
    {
        public readonly Rigidbody body;
        public readonly StationFlight solver;
        public Stick command;
        public Vector3 wind;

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
            body.rotation = Quaternion.Euler(0,bearing,0);
            body.linearVelocity = body.rotation * Vector3.forward * config.speed_mps;
            body.angularVelocity = Vector3.zero;
            solver.Reset();
            command = new Stick { power=config.throttle };
        }

        public void Tick(float dt)
        {
            var q = body.rotation;
            var inverse = Quaternion.Inverse(q);
            var center = body.worldCenterOfMass;
            solver.Step(inverse*(body.linearVelocity-wind), inverse*body.angularVelocity,
                inverse*(center-body.position), center.y, command, dt);
            body.AddForce(q*solver.Force,ForceMode.Force);
            body.AddTorque(q*solver.Moment,ForceMode.Force);
        }
    }
}
