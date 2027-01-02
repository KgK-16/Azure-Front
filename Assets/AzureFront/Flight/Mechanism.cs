using System;
using UnityEngine;

namespace AzureFront.Flight
{
    [Serializable]
    public sealed class Mechanism
    {
        public bool automaticFlaps, cleanStart, externalPylons, tailBreak;
        public float flapRate, brakeRate, gearSeconds, gearLimit, fullFlapSpeed, cleanSpeed;
        public float flapDegrees, slatDegrees, surfaceSign, splitDegrees;
        public string[] surfaces, engines, wingIds;
        public string tailId;
        public int[] propJoints, flapJoints, slatJoints;
        public int doorStart, lowerStart;

        [Serializable]
        public struct Actuator
        {
            public string station;
            public float limit, rate, trim;
            public Vector3 mix;
        }
        public Actuator[] actuators;

        // Bind once per aircraft. The hot path uses numeric slots only.
        internal void Bind(AircraftData data)
        {
            foreach (var a in actuators)
            {
                var station = data.stations[data.Index(a.station)];
                if (station.type != 0 || a.limit <= 0 || a.rate <= 0 || Mathf.Abs(a.trim) > a.limit)
                    throw new InvalidOperationException(data.vehicle.id + ": invalid actuator " + a.station);
                station.limit_deg = a.limit;
                station.rate_dps = a.rate;
                station.trim_deg = a.trim;
                station.mix = a.mix;
            }
        }

        internal void Validate(AircraftData data)
        {
            if (gearSeconds <= 0 || gearLimit <= 0 || wingIds.Length != 2 || engines.Length == 0 ||
                data.profile.legs.Length != 3 || surfaces.Length < 2 || surfaceSign == 0)
                throw new InvalidOperationException(data.vehicle.id + ": incomplete mechanism");
            foreach (var id in surfaces) data.Index(id);
            foreach (var id in engines) data.Index(id);
            foreach (var id in wingIds) data.Index(id);
            data.Index(tailId);
        }

        public int NextFlap(int mode) => automaticFlaps ? (mode + 1) % 3 : mode == 2 ? 1 : 2;

        internal static float Deflect(AircraftData.Station s, float current, Vector3 axes, float dt)
        {
            float demand = Vector3.Dot(s.mix, axes);
            float target = s.limit_deg > 0 ? s.trim_deg + demand - Mathf.Abs(demand) * s.trim_deg / s.limit_deg : 0;
            return Mathf.MoveTowards(current, Mathf.Clamp(target, -s.limit_deg, s.limit_deg), s.rate_dps * dt);
        }

        internal void Travel(FlightSystems s, float speed, float dt)
        {
            float request = s.flapMode == 0 ? Mathf.InverseLerp(cleanSpeed, fullFlapSpeed, speed) : s.flapMode == 1 ? 0 : 1;
            s.flap = Mathf.MoveTowards(s.flap, s.profile.highLift ? request : 0, dt * flapRate);
            s.brake = Mathf.MoveTowards(s.brake, s.braking ? 1 : 0, dt * brakeRate);
            s.gear = Mathf.MoveTowards(s.gear, s.gearDown && !s.gearBroken ? 1 : 0, dt / gearSeconds);
            if (s.Extended && speed > gearLimit) s.gearBroken = true;
            if (s.gearBroken) s.gear = 0;
            s.sweep = Mathf.MoveTowards(s.sweep, s.profile.sweep * Mathf.InverseLerp(210, 390, speed), dt * 8);
        }
    }
}
