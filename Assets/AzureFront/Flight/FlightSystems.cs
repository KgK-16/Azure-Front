using System;
using AzureFront.Combat;
using UnityEngine;

namespace AzureFront.Flight
{
    [Serializable]
    public sealed class FlightProfile
    {
        public float rollReference, trimSlope, bodySlope, thrustCorrection;
        public float[] trimCurve;
        public int wingSamples;
        public float sampleSpacing, mouseGain, bankGain;
        public bool prop, highLift, carrier;
        public float assist, roll, pitch, yaw, maxG, minG, upper, lower, bank, span, burn;
        public float afterburner, spoiler, sweep, vectorAngle;
        public Part[] tanks, stores;
        public Leg[] legs;
        public Door[] doors;
        [Serializable] public struct Door { public Vector3 pos; public float duration; }
        [Serializable] public struct Key { public Vector3 p; public float t; }
        [Serializable]
        public struct Leg
        {
            public Vector3 pivot;
            public float steer, radius, duration;
            public Key[] keys;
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
        internal void Restock()
        {
            for (int i = 0; i < racks.Length; i++)
            {
                racks[i].Service(racks[i].Load);
                released[i] = false;
            }
            dirty = true;
        }
        internal void Rearm(Round? uniform = null)
        {
            for (int i = 0; i < racks.Length; i++)
            {
                Round round = uniform ?? (Round)((int)Round.Heat + i % 5);
                if (!racks[i].Allows(round)) continue;
                racks[i].Service(round);
                released[i] = false;
            }
            dirty = true;
        }
        public readonly float[] contents;
        readonly AircraftData data;
        readonly float capacity;
        public float flap, brake, gear, clearance, load, darkness, fuel, sweep, vector, propPitch;
        public bool gearDown, braking, off, burner, feather, gearBroken;
        public bool hook, launch;
        public struct Wheel { public float compression, angle, steer, spin; }
        public readonly Wheel[] wheels = new Wheel[3];
        public bool reduced { get; private set; }
        bool distant;
        public int flapMode;
        public float gearLimit = 135;
        internal float exposure, unconscious;
        public bool Locked => unconscious > 0;
        public bool Extended => gear == 1 && gearDown && !gearBroken;
        public float LegTravel(int i) => Mathf.Clamp01(1 - (1 - gear) * 4.6f / profile.legs[i].duration);
        public float FuelFraction => capacity > 0 ? fuel / capacity : 1;
        bool dirty;
        public FlightSystems(AircraftData source)
        {
            data = source;
            var modules = new ModuleDef[source.stations.Length + 1];
            modules[0] = new ModuleDef("Airframe", ModuleKind.Hull, 500, 0, new Bounds(Vector3.zero, new Vector3(9, 3, 13)));
            for (int i = 0; i < source.stations.Length; i++)
            {
                var s = source.stations[i];
                var type = s.type == 1 ? ModuleKind.Engine : s.type == 0 ? ModuleKind.Surface : ModuleKind.Hull;
                modules[i + 1] = new ModuleDef(s.id, type, 400, 0, new Bounds(s.position, Vector3.one), 0);
            }
            unit = new UnitState(new UnitDef
            {
                kind = UnitClass.Fighter,
                motion = MotionKind.Wing,
                massKg = source.kg,
                modules = modules
            });
            profile = source.profile;
            // Recon has no modeled stores. Its two test pylons start empty.
            if (profile.prop && profile.stores.Length == 0)
                profile.stores = new FlightProfile.Part[] {
                    new(){position=new Vector3(-2,-.55f,0)},new(){position=new Vector3(2,-.55f,0)} };
            released = new bool[profile.stores.Length];
            racks = new Hardpoint[released.Length];
            for (int i = 0; i < racks.Length; i++)
                racks[i] = new Hardpoint(profile.stores[i].position, MountType.External, Round.Heat,
                    Round.Heat, Round.Active, Round.SemiActive, Round.Emitter, Round.Camera, Round.Glide, Round.Bomb);
            contents = new float[profile.tanks.Length + released.Length];
            foreach (var tank in profile.tanks) capacity += tank.litres;
            foreach (var store in profile.stores) capacity += store.litres;
            Reset();
        }

        public void Reset()
        {
            unit.Restore();
            hook = launch = false;
            Array.Clear(wheels, 0, wheels.Length);
            Rearm();
            if (profile.prop) for (int i = 0; i < racks.Length; i++) { racks[i].Release(); released[i] = true; }
            for (int i = 0; i < contents.Length; i++) contents[i] = i < profile.tanks.Length ? profile.tanks[i].litres : profile.stores[i - profile.tanks.Length].litres;
            fuel = capacity;
            dirty = true;
            flap = gear = brake = exposure = unconscious = darkness = vector = sweep = 0;
            clearance = 10000;
            propPitch = load = 1;
            flapMode = 0;
            gearDown = gearBroken = off = braking = burner = feather = reduced = distant = false;
        }

        public void Travel(float speed, float dt)
        {
            float request = flapMode == 0 ? Mathf.InverseLerp(109, 67, speed) : flapMode == 1 ? 0 : 1;
            flap = Mathf.MoveTowards(flap, profile.highLift ? request : 0, dt * .65f);
            brake = Mathf.MoveTowards(brake, braking ? 1 : 0, dt * 1.25f);
            gear = Mathf.MoveTowards(gear, gearDown && !gearBroken ? 1 : 0, dt / 4.6f);
            if (Extended && speed > gearLimit) gearBroken = true;
            if (gearBroken) gear = 0;
            sweep = Mathf.MoveTowards(sweep, profile.sweep * Mathf.InverseLerp(210, 390, speed), dt * 8);
            // The local aircraft always retains the full calculation.
            reduced = distant && (reduced ? clearance > 100 : clearance > 200);
        }

        public void Detail(float distance, bool local, float acceleration)
        {
            distant = !local && acceleration < 2 && distance > (distant ? 8000 : 12000);
        }

        public void Pilot(float normalG, float dt)
        {
            load = normalG;
            exposure = Mathf.Clamp01(exposure + dt * (normalG > 10.5f ? (normalG - 10) / 3 : -1.4f));
            if (exposure >= 1 && unconscious <= 0) { unconscious = 3.5f; exposure = 0; }
            unconscious = Mathf.Max(0, unconscious - dt);
            darkness = Locked ? Mathf.Clamp01(unconscious / .65f) : exposure;
        }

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
            if (i < 2)
                for (int j = 0; j < released.Length; j++)
                    if ((profile.stores[j].position.x < 0) == (i == 0)) Drop(j);
            if (profile.prop && i == 4) { Detach(2, states); Detach(3, states); }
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
