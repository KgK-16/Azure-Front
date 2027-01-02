using System;
using System.Collections.Generic;
using UnityEngine;
using AzureFront.Combat;

namespace AzureFront.Flight
{
    [Serializable]
    public sealed class VehicleSpec
    {
        public string id, label, kind, model, physics, legacyFlag;
        public int order;
        public float radar, signature, visual;
        public int hullHp, stationHp;
        public Vector3 hullSize;
        public PilotLimits pilot;
        public ControlLaw fbw;
        public Mechanism mechanism;
        public FlightProfile.Part[] pylons;
        public RangeUnits target;
        public HardpointData[] hardpoints;
        public string battery, decoy;
        [Serializable]
        public sealed class FixedGun
        {
            public string ammo;
            public Vector3 muzzle;
            public int capacity, interval, burst, pause;
            public float spread;
        }
        public FixedGun cannon;
        public int launchTicks, otherLaunchTicks;

        internal Hardpoint[] BuildRacks(FlightProfile.Part[] stores = null)
        {
            if (hardpoints == null || hardpoints.Length == 0 || Aircraft && stores?.Length != hardpoints.Length)
                throw new InvalidOperationException(id + ": missing or mismatched hardpoints");
            var result = new Hardpoint[hardpoints.Length];
            for (int i = 0; i < result.Length; i++)
            {
                var point = hardpoints[i];
                result[i] = point.Create(Aircraft ? stores[i].position : point.position);
            }
            return result;
        }
        public bool Playable => Aircraft || kind == "airship";
        public bool Ground => kind == "tank" || kind == "building";
        public bool Aircraft => kind == "aircraft";

        public SpearSetup Ship()
        {
            var asset = Resources.Load<SpearSetup>(physics);
            if (!asset) throw new InvalidOperationException(id + ": missing airship setup " + physics);
            return asset;
        }

        public AircraftData Plane()
        {
            var asset = Resources.Load<TextAsset>(physics);
            if (!asset) throw new InvalidOperationException(id + ": missing aircraft physics " + physics);
            var data = JsonUtility.FromJson<AircraftData>(asset.text);
            data.vehicle = this;
            mechanism.Bind(data);
            if (pylons is { Length: > 0 }) data.profile.stores = pylons;
            return data;
        }
    }

    // One descriptor per resource. Keep selection stable across scene transitions.
    public static class VehicleRegistry
    {
        static VehicleSpec[] entries, playable, ground;
        public static IReadOnlyList<VehicleSpec> Playable => playable ??= Array.FindAll(entries ??= Discover(), v => v.Playable);
        public static IReadOnlyList<VehicleSpec> Ground => ground ??= Array.FindAll(entries ??= Discover(), v => v.Ground);
        public static VehicleSpec Trainer => Array.Find(entries ??= Discover(), v => v.kind == "trainer");
        public static IReadOnlyList<VehicleSpec> All => entries ??= Discover();
        public static VehicleSpec Default(bool aircraft)
        {
            foreach (var v in All) if (v.Playable && v.Aircraft == aircraft) return v;
            throw new InvalidOperationException("Missing vehicle family");
        }

        public static VehicleSpec Find(string id)
        {
            foreach (var v in All) if (v.id == id) return v;
            throw new ArgumentException("Unknown vehicle " + id);
        }

        internal static VehicleSpec ByPhysics(string resource)
        {
            foreach (var v in All) if (v.Aircraft && v.physics == resource) return v;
            throw new ArgumentException("Unregistered aircraft physics " + resource);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => entries = playable = ground = null;

        static VehicleSpec[] Discover()
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<VehicleSpec>();
            foreach (var file in Resources.LoadAll<TextAsset>("Vehicles"))
            {
                var v = JsonUtility.FromJson<VehicleSpec>(file.text);
                if (v == null || string.IsNullOrWhiteSpace(v.id) || !ids.Add(v.id) ||
                    string.IsNullOrWhiteSpace(v.label) || (!v.Playable && !v.Ground && v.kind != "trainer") ||
                    v.Playable && (
                    string.IsNullOrWhiteSpace(v.model) || string.IsNullOrWhiteSpace(v.physics) || v.pilot == null))
                    throw new InvalidOperationException("Invalid or duplicate vehicle in " + file.name);
                list.Add(v);
            }
            list.Sort((a,b) => a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.id,b.id));
            return list.ToArray();
        }

        public static void Validate()
        {
            Reset();
            WeaponRegistry.Reset();
            Debug.Log($"Registered {WeaponRegistry.Count} ammunition profiles");
            Default(false);
            Default(true);
            if (Array.FindAll(entries, v => v.kind == "trainer").Length != 1 || Ground.Count >= 48)
                throw new InvalidOperationException("Expected one trainer and fewer than 48 ground targets");
            foreach (var v in All)
            {
                if (!v.Playable)
                {
                    if (v.kind == "trainer" && !Array.Exists(v.BuildRacks(), h => h.Spec.seeker == Seeker.IR))
                        throw new InvalidOperationException(v.id + ": missing training missile");
                    if (v.target?.modules == null || v.target.modules.Length == 0 || v.target.modules[0].hp <= 0)
                        throw new InvalidOperationException(v.id + ": incomplete range target");
                    continue;
                }
                if (!Resources.Load<TextAsset>(v.model)) throw new InvalidOperationException(v.id + ": missing geometry");
                v.pilot.Validate(v.id);
                if (v.launchTicks < 0 || v.otherLaunchTicks < 0 ||
                    Armament.Get(WeaponRegistry.Find(v.decoy)).Type != MunitionType.Decoy)
                    throw new InvalidOperationException(v.id + ": invalid dispenser or launch interval");
                if (!v.Aircraft)
                {
                    v.BuildRacks();
                    if (v.battery == null) throw new InvalidOperationException(v.id + ": missing battery");
                    GunSet.Find(v.battery);
                    var setup = v.Ship();
                    if (setup.mass.kilograms <= 0 || setup.length <= 0 || setup.crossSection.x <= 0 ||
                        setup.control == null || setup.mechanism.pivotRate <= 0 || setup.deck.Length == 0 ||
                        setup.main.length <= 0 || setup.defence.length <= 0)
                        throw new InvalidOperationException(v.id + ": incomplete airship setup");
                    Debug.Log($"Registered {v.id}: {v.kind}");
                    continue;
                }
                var data = v.Plane();
                v.mechanism.Validate(data);
                v.BuildRacks(data.profile.stores);
                if (v.cannon is { capacity: > 0 } gun &&
                    (gun.interval < 1 || gun.burst < 1 || gun.pause < 1 || !(gun.spread >= 0 && gun.spread < 90) ||
                     WeaponRegistry.Find(gun.ammo) != GunSet.Current.Small))
                    throw new InvalidOperationException(v.id + ": invalid fixed gun or unsupported tracer feed");
                Debug.Log($"Registered {v.id}: {data.stations.Length} stations, FBW {v.fbw.enabled}, pilot {v.pilot.enabled}");
                if (v.fbw.enabled && (v.fbw.trimCurve == null || v.fbw.trimCurve.Length < 2 ||
                    v.fbw.rollReference <= 0 || v.fbw.assist < 0 || v.fbw.assist > 1 ||
                    v.fbw.referenceLiftAngle <= 0))
                    throw new InvalidOperationException(v.id + ": invalid feedback or missing trim incidence");
            }
        }
    }
}
