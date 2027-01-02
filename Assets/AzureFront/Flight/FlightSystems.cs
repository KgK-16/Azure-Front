using System;
using AzureFront.Combat;
using UnityEngine;

namespace AzureFront.Flight
{
    [Serializable]
    public sealed class FlightProfile
    {
        public int wingSamples;
        public float induced, sampleSpacing;
        public bool prop, highLift, carrier;
        public float span, burn;
        public float afterburner, spoiler, sweep, vectorAngle;
        public Part[] tanks, stores;
        public Leg[] legs;
        public Door[] doors;
        [Serializable] public struct Door { public Vector3 pos; public float duration, angle, openAt; }
        [Serializable] public struct Key { public Vector3 p; public float t; public Quaternion orientation; }
        [Serializable]
        public struct Leg
        {
            public Vector3 pivot;
            public float steer, radius, duration;
            public Key[] keys;
            public float width, axle;
            public bool twin;
            public Quaternion Orientation(float t)
            {
                if (width <= 0) return Quaternion.identity;
                int i = 1;
                while (i < keys.Length - 1 && keys[i].t < t) i++;
                var a = keys[i - 1];
                var b = keys[i];
                return Quaternion.Slerp(a.orientation, b.orientation, Mathf.InverseLerp(a.t, b.t, t));
            }
            public Vector3 Position(float t)
            {
                int i = 1;
                while (i < keys.Length - 1 && keys[i].t < t) i++;
                var a = keys[i - 1];
                var b = keys[i];
                return Vector3.Lerp(a.p, b.p, Mathf.InverseLerp(a.t, b.t, t));
            }
        }
        [Serializable]
        public struct Part
        {
            public int id, owner;
            public float litres, kg, dragArea;
            public Vector3 position;
        }
    }

    // The loaded, armed aircraft is the mass reference. Fuel only changes scalar mass.
    public sealed class FlightSystems
    {
        public const float Sound = 1225f / 3.6f;
        public readonly FlightProfile profile;
        public readonly UnitState unit;
        public readonly bool[] released;
        public readonly Hardpoint[] racks;
        internal int rounds, gunDelay, burstCount;
        internal void Restock()
        {
            rounds = Vehicle.cannon?.capacity ?? 0;
            gunDelay = burstCount = 0;
            for (int i = 0; i < racks.Length; i++)
            {
                racks[i].Service(racks[i].Load);
                released[i] = false;
            }
            dirty = true;
        }
        internal readonly Round[] uniformKits;
        internal void Rearm(Round? uniform = null)
        {
            for (int i = 0; i < racks.Length; i++)
            {
                Round round = uniform ?? racks[i].initial;
                if (!racks[i].Allows(round)) continue;
                racks[i].Service(round);
                released[i] = false;
            }
            dirty = true;
        }
        public readonly float[] contents;
        internal VehicleSpec Vehicle => data.vehicle;
        readonly AircraftData data;
        readonly float capacity;
        public float flap, brake, gear, clearance, fuel, sweep, vector, propPitch;
        public bool gearDown, braking, off, burner, feather, gearBroken;
        public bool hook, launch;
        public struct Wheel { public float compression, angle, steer, spin; }
        public readonly Wheel[] wheels = new Wheel[3];
        public bool reduced { get; private set; }
        bool distant;
        public int flapMode;
        public readonly Mechanism mechanism;
        public readonly PilotState pilot;
        public float load => pilot.load;
        public bool Locked => pilot.Locked;
        public bool Extended => gear == 1 && gearDown && !gearBroken;
        public float LegTravel(int i) => Mathf.Clamp01(1 - (1 - gear) * mechanism.gearSeconds / profile.legs[i].duration);
        public float FuelFraction => capacity > 0 ? fuel / capacity : 1;
        bool dirty;
        public FlightSystems(AircraftData source)
        {
            data = source;
            var modules = new ModuleDef[source.stations.Length + 1];
            modules[0] = new ModuleDef("Airframe", ModuleKind.Hull, source.vehicle.hullHp, 0, new Bounds(Vector3.zero, source.vehicle.hullSize));
            for (int i = 0; i < source.stations.Length; i++)
            {
                var s = source.stations[i];
                var type = s.type == 1 ? ModuleKind.Engine : s.type == 0 ? ModuleKind.Surface : ModuleKind.Hull;
                modules[i + 1] = new ModuleDef(s.id, type, source.vehicle.stationHp, 0, new Bounds(s.position, Vector3.one), 0);
            }
            unit = new UnitState(new UnitDef
            {
                kind = UnitClass.Fighter,
                motion = MotionKind.Wing,
                massKg = source.kg,
                modules = modules
            });
            profile = source.profile;
            mechanism = source.vehicle.mechanism;
            pilot = new PilotState(source.vehicle.pilot);
            released = new bool[profile.stores.Length];
            racks = source.vehicle.BuildRacks(profile.stores);
            var kits = new System.Collections.Generic.List<Round>();
            for (int i = 0; i < Armament.Count; i++)
            {
                var id = (Round)i;
                if (Array.TrueForAll(racks, h => h.Allows(id))) kits.Add(id);
            }
            uniformKits = kits.ToArray();
            contents = new float[profile.tanks.Length + released.Length];
            foreach (var tank in profile.tanks) capacity += tank.litres;
            foreach (var store in profile.stores) capacity += store.litres;
            Reset();
        }

        public void Reset()
        {
            unit.Restore();
            rounds = Vehicle.cannon?.capacity ?? 0;
            gunDelay = burstCount = 0;
            hook = launch = false;
            Array.Clear(wheels, 0, wheels.Length);
            Rearm();
            if (mechanism.cleanStart) for (int i = 0; i < racks.Length; i++) { racks[i].Release(); released[i] = true; }
            for (int i = 0; i < contents.Length; i++) contents[i] = i < profile.tanks.Length ? profile.tanks[i].litres : profile.stores[i - profile.tanks.Length].litres;
            fuel = capacity;
            dirty = true;
            flap = gear = brake = vector = sweep = 0;
            clearance = 10000;
            propPitch = 1;
            pilot.Reset();
            flapMode = mechanism.automaticFlaps ? 0 : 1;
            gearDown = gearBroken = off = braking = burner = feather = reduced = distant = false;
        }

        public void Travel(float speed, float dt)
        {
            mechanism.Travel(this, speed, dt);
            reduced = distant && (reduced ? clearance > 100 : clearance > 200);
        }

        public void Detail(float distance, bool local, float acceleration)
        {
            distant = !local && acceleration < 2 && distance > (distant ? 8000 : 12000);
        }

        public void Pilot(float normalG, float dt) => pilot.Step(normalG, dt);

        public bool Drop(int index)
        {
            if (index < 0 || index >= released.Length || released[index]) return false;
            // External fuel uses the same quarter-load rule as internal fuel.
            int tank = profile.tanks.Length + index;
            if (contents[tank] > 0)
            {
                fuel = Mathf.Max(0, fuel - contents[tank]);
                contents[tank] = 0;
            }
            racks[index].Release();
            released[index] = dirty = true;
            return true;
        }

        public void Consume(float litres)
        {
            if (fuel <= 0 || litres <= 0) return;
            int before = Mathf.CeilToInt(4 * FuelFraction);
            float ratio = Mathf.Clamp01(1 - litres / fuel);
            for (int i = 0; i < contents.Length; i++) contents[i] *= ratio;
            fuel *= ratio;
            if (Mathf.CeilToInt(4 * FuelFraction) != before) dirty = true;
        }

        // A hit reduces structural reserve independently of actuator or engine travel.
        public void Hit(int index, float damage, StationFlight.State[] states)
        {
            if (index < 0 || index >= states.Length || damage <= 0) return;
            ref var state = ref states[index];
            int capacityHp = unit.definition.modules[index + 1].hp;
            state.strength = unit.Damage(index + 1, Mathf.RoundToInt(damage * capacityHp)) / (float)capacityHp;
            var part = data.stations[index];
            if (part.type == 1) state.failed = true;
            else state.integrity = Mathf.Max(.1f, state.strength);
            if (state.strength == 0 && part.type != 2) Detach(index, states);
        }

        public void Detach(int i, StationFlight.State[] states)
        {
            if (i < 0 || i >= states.Length || states[i].detached) return;
            for (int j = 0; j < contents.Length; j++)
                if (j < profile.tanks.Length && profile.tanks[j].owner == i)
                {
                    fuel = Mathf.Max(0, fuel - contents[j]);
                    contents[j] = 0;
                }
            unit.SetHealth(i + 1, 0);
            states[i].detached = true;
            states[i].integrity = 0;
            dirty = true;
            if (i == data.Index(mechanism.wingIds[0]) || i == data.Index(mechanism.wingIds[1]))
                for (int j = 0; j < released.Length; j++)
                    if ((profile.stores[j].position.x < 0) == (i == data.Index(mechanism.wingIds[0]))) Drop(j);
            if (mechanism.tailBreak && i == data.Index(mechanism.surfaces[4])) { Detach(data.Index(mechanism.surfaces[2]), states); Detach(data.Index(mechanism.surfaces[3]), states); }
        }

        public void Balance(Rigidbody body, StationFlight.State[] states)
        {
            if (!dirty) return;
            dirty = false;
            var balance = MassProperties(states);
            body.mass = balance.mass;
            body.centerOfMass = balance.center;
            body.inertiaTensor = balance.inertia;
            body.inertiaTensorRotation = Quaternion.Euler(data.axes);
        }

        internal (float mass, Vector3 center, Vector3 inertia) MassProperties(StationFlight.State[] states)
        {
            float mass = data.kg;
            Vector3 first = Vector3.zero, inertia = data.inertia;
            void Remove(float kg, Vector3 position)
            {
                var r = position - data.com;
                mass -= kg;
                first -= kg * r;
                inertia -= kg * (Vector3.one * r.sqrMagnitude - Vector3.Scale(r, r));
            }
            for (int i = 0; i < released.Length; i++)
                Remove(profile.stores[i].kg - racks[i].Mass, racks[i].position);
            for (int i = 0; i < states.Length; i++)
                if (states[i].detached)
                {
                    var s = data.stations[i];
                    Remove(s.massKg, s.position);
                }
            mass = Mathf.Max(mass, data.kg * .25f);
            Vector3 shift = first / mass;
            inertia -= mass * (Vector3.one * shift.sqrMagnitude - Vector3.Scale(shift, shift));
            return (Mathf.Max(mass - capacity * .803f * (1 - .25f * Mathf.CeilToInt(4 * FuelFraction)), data.kg * .1f),
                data.com + shift, Vector3.Max(data.inertia * .15f, inertia));
        }
    }
}
