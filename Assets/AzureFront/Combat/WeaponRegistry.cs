using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureFront.Combat
{
    // Stable names in content, dense one-byte handles in simulation and snapshots.
    public readonly struct Round : IEquatable<Round>
    {
        readonly byte value;
        Round(byte index) => value = index;
        public static explicit operator Round(int i) => new(checked((byte)i));
        public static explicit operator int(Round id) => id.value;
        public static explicit operator byte(Round id) => id.value;
        public bool Equals(Round other) => value == other.value;
        public override bool Equals(object obj) => obj is Round other && Equals(other);
        public override int GetHashCode() => value;
        public static bool operator ==(Round a, Round b) => a.Equals(b);
        public static bool operator !=(Round a, Round b) => !a.Equals(b);
        public override string ToString() => WeaponRegistry.Data(this).id;
    }

    [Serializable]
    internal sealed class WeaponData
    {
        public string id, kind, label, curve, model;
        public float length, span;
        public Departure departure;
        public string[] tags;
        public int order, damage, penetration, capacity, lifeTicks;
        public float blast, speed;
        public bool gravity, detonateOnContact;
        public StoreData store;
        public DecoyData decoy;

        internal Armament Compile(Round index)
        {
            if (string.IsNullOrWhiteSpace(label) || capacity < 0 || damage < 0 || penetration < 0 || blast < 0)
                throw new InvalidOperationException(id + ": invalid payload");
            if (kind == "Decoy")
            {
                if (decoy == null || !(decoy.heat > 0) || capacity < 1)
                    throw new InvalidOperationException(id + ": invalid countermeasure");
                return new Armament(index, capacity, default, type: MunitionType.Decoy);
            }
            if (kind == "Reference")
                return new Armament(index, 0, Ammunition.Warhead(damage, penetration, blast));
            var drag = WeaponRegistry.Parse<DragCurve>(curve);
            if (lifeTicks <= 0) throw new InvalidOperationException(id + ": missing lifetime");
            if (kind == "Shell")
            {
                if (!(speed > 0) || lifeTicks > ushort.MaxValue) throw new InvalidOperationException(id + ": invalid shell");
                return new Armament(index, capacity, new Ammunition(damage, penetration, speed, drag,
                    (ushort)lifeTicks, blast, gravity));
            }
            var type = WeaponRegistry.Parse<OrdnanceKind>(kind);
            var s = store;
            if (s == null || !(s.mass > 0 && s.hp > 0 && s.area >= 0 && s.signature >= 0 &&
                s.range >= 0 && s.rate >= 0 && s.limitG >= 0 && s.radius >= 0))
                throw new InvalidOperationException(id + ": invalid store");
            // JsonUtility may create empty nested objects for absent fields.
            if (WeaponRegistry.Parse<PathMode>(s.path) != PathMode.ShallowArc) departure = null;
            else if (type != OrdnanceKind.Missile || departure == null || departure.ejectTicks < 1 ||
                 departure.turnTicks < 1 || departure.Duration >= s.motorTicks ||
                 departure.driftTicks < 1 || departure.turnSpeed <= 0 || departure.turnResponse <= 0 ||
                 !(departure.nose > 0 && departure.nose < length * .5f && departure.tail < 0 &&
                   departure.tail > -length * .5f && departure.portRadius > 0 && departure.jetPower > 0 &&
                   departure.finPower > 0 && departure.drivePower > 0 && departure.cruise > departure.turnSpeed) ||
                 departure.riseLengths <= 1 || departure.arcFraction <= 0 || s.ejectionSpeed <= 0 || length <= 0 || span <= 0 || !Resources.Load<TextAsset>(model))
                throw new InvalidOperationException(id + ": incomplete vertical launch profile");
            var flight = new OrdnanceProfile(type, drag, lifeTicks, gravity, s.ejectionSpeed,
                departure == null ? s.thrust : departure.drivePower / s.mass,
                s.motorTicks, s.lift, s.steering);
            return new Armament(index, 0, Ammunition.Warhead(damage, penetration, blast),
                new StoreSpec(WeaponRegistry.Parse<Seeker>(s.seeker), WeaponRegistry.Parse<PathMode>(s.path),
                    s.mass, s.area, s.signature, s.range, s.rate, s.limitG, s.radius, s.hp, flight,
                    s.halfCone, s.response, s.focus));
        }
    }

    [Serializable]
    internal sealed class Departure
    {
        public int ejectTicks, turnTicks, driftTicks;
        public float riseLengths, arcFraction, turnSpeed, turnResponse;
        public float nose, tail, portRadius, jetPower, finPower, drivePower, cruise;
        public int Duration => ejectTicks + turnTicks;
    }

    [Serializable]
    internal sealed class DecoyData
    {
        public float heat, offset, aft, down, side;
    }

    [Serializable]
    internal sealed class StoreData
    {
        public string seeker, path;
        public int hp, motorTicks;
        public float mass, area, signature, range, rate, limitG, radius, halfCone, response, focus;
        public float ejectionSpeed, thrust, lift, steering;
    }

    public static class WeaponRegistry
    {
        static WeaponData[] records;
        static Armament[] catalog;
        static Dictionary<string, Round> ids;
        internal static string Manifest { get { Ensure(); return manifest; } }
        static string manifest;
        internal static int Count { get { Ensure(); return catalog.Length; } }
        internal static WeaponData Data(Round id) { Ensure(); return records[(int)id]; }
        internal static ref readonly Armament Get(Round id) { Ensure(); return ref catalog[(int)id]; }
        // Synthetic diagnostic launches can omit a load ID.
        internal static Round First(OrdnanceKind kind)
        {
            Ensure();
            foreach (var item in catalog)
                if (item.store != null && item.store.flight.kind == kind) return item.id;
            throw new InvalidOperationException("No registered " + kind);
        }
        public static Round Find(string id)
        {
            Ensure();
            if (id != null && ids.TryGetValue(id, out var round)) return round;
            throw new InvalidOperationException("Unknown ammunition ID " + id);
        }

        internal static T Parse<T>(string text) where T : struct, Enum
        {
            if (Enum.TryParse<T>(text, out var result) && result.ToString() == text && Enum.IsDefined(typeof(T), result))
                return result;
            throw new InvalidOperationException("Unknown " + typeof(T).Name + " " + text);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset() { catalog = null; GunSet.Reset(); }

        static void Ensure()
        {
            if (catalog != null) return;
            var files = Resources.LoadAll<TextAsset>("Weapons");
            if (files.Length == 0 || files.Length > 256) throw new InvalidOperationException("Expected 1 to 256 ammunition profiles");
            var data = Array.ConvertAll(files, f => JsonUtility.FromJson<WeaponData>(f.text));
            Array.Sort(data, (x,y) => x.order != y.order ? x.order.CompareTo(y.order) : string.CompareOrdinal(x.id,y.id));
            var map = new Dictionary<string, Round>(StringComparer.OrdinalIgnoreCase);
            var items = new Armament[data.Length];
            var signature = new System.Text.StringBuilder();
            for (int i = 0; i < items.Length; i++)
            {
                var d = data[i];
                if (string.IsNullOrWhiteSpace(d.id) || !map.TryAdd(d.id, (Round)i))
                    throw new InvalidOperationException("Missing or duplicate ammunition ID " + d.id);
                items[i] = d.Compile((Round)i);
                signature.Append(JsonUtility.ToJson(d)).Append('|');
            }
            manifest = signature.ToString();
            records = data;
            ids = map;
            catalog = items;
        }
    }

    [Serializable]
    public sealed class HardpointData
    {
        public string mount, load;
        public string[] allowed, tags;
        public Vector3 position;
        public int reserve, reloadTicks, doorTicks;
        public float hatchWidth, hatchLength, depth;

        internal Hardpoint Create(Vector3 origin)
        {
            var options = new List<Round>();
            foreach (var name in allowed ?? Array.Empty<string>())
                if (Armament.Get(WeaponRegistry.Find(name)).store == null)
                    throw new InvalidOperationException("Unsupported store " + name);
            // Resolve the union once. Catalog order controls service cycling.
            for (int i = 0; i < WeaponRegistry.Count; i++)
            {
                var id = (Round)i;
                var d = WeaponRegistry.Data(id);
                if (Armament.Get(id).store == null) continue;
                if (allowed != null && Array.Exists(allowed, x => WeaponRegistry.Find(x) == id) ||
                    tags != null && d.tags != null && Array.Exists(tags, t => Array.IndexOf(d.tags,t) >= 0))
                    options.Add(id);
            }
            if (tags != null)
                foreach (string tag in tags)
                    if (string.IsNullOrWhiteSpace(tag) || !options.Exists(x =>
                        Array.IndexOf(WeaponRegistry.Data(x).tags ?? Array.Empty<string>(),tag) >= 0))
                        throw new InvalidOperationException("Unknown store tag " + tag);
            if (reserve < 0 || reserve > 0 && reloadTicks <= 0)
                throw new InvalidOperationException("Invalid launcher reserve or timing");
            var kind = WeaponRegistry.Parse<MountType>(mount);
            if (doorTicks < 0 || doorTicks > 0 && (kind != MountType.Silo || hatchWidth <= 0 || hatchLength <= 0 || depth <= 0))
                throw new InvalidOperationException("Invalid deck opening");
            foreach (var id in options)
            {
                var store = WeaponRegistry.Data(id);
                if (store.departure != null && (doorTicks == 0 || store.length > depth ||
                    store.span > Mathf.Min(hatchWidth, hatchLength)))
                    throw new InvalidOperationException(store.id + ": incompatible cell dimensions");
            }
            return new Hardpoint(origin, kind, WeaponRegistry.Find(load), reserve, reloadTicks, options.ToArray(), doorTicks);
        }
    }

    [Serializable]
    public sealed class GunSet
    {
        public string id, mainName, smallName, primary, secondary, defence;
        public string mainCue, defenceCue;
        internal string PrimaryLabel => WeaponRegistry.Data(Main).label;
        internal string AlternateLabel => WeaponRegistry.Data(Alternate).label;
        internal string DefenceLabel => WeaponRegistry.Data(Small).label;
        public int reloadTicks, interval, burst, pause;
        [NonSerialized] internal Round Main, Alternate, Small;
        static GunSet active;
        // The current fleet and compact shot format share one three-feed gun layout.
        static Dictionary<string, GunSet> batteries;
        internal static GunSet Current => active ??= Find(Flight.VehicleRegistry.Default(false).battery);
        internal static void Reset() { active = null; batteries = null; }
        internal static void Select(string id) => active = string.IsNullOrEmpty(id) ? null : Find(id);
        internal static GunSet Find(string id)
        {
            if (batteries == null)
            {
                var entries = new Dictionary<string, GunSet>(StringComparer.OrdinalIgnoreCase);
                foreach (var file in Resources.LoadAll<TextAsset>("Batteries"))
                {
                    var item = JsonUtility.FromJson<GunSet>(file.text);
                    if (string.IsNullOrWhiteSpace(item.id) || string.IsNullOrWhiteSpace(item.mainName) ||
                        string.IsNullOrWhiteSpace(item.smallName) || !entries.TryAdd(item.id, item.Bind()))
                        throw new InvalidOperationException("Invalid or duplicate battery " + file.name);
                }
                batteries = entries;
            }
            if (id == null || !batteries.TryGetValue(id, out var set))
                throw new InvalidOperationException("Unknown battery " + id);
            return set;
        }
        GunSet Bind()
        {
            Main = Feed(primary); Alternate = Feed(secondary); Small = Feed(defence);
            if (Main == Alternate || Main == Small || Alternate == Small ||
                reloadTicks < 2 || interval < 1 || burst < 1 || pause < 1)
                throw new InvalidOperationException("Invalid battery feeds or timing");
            return this;
        }
        static Round Feed(string name)
        {
            Round id = WeaponRegistry.Find(name);
            if (WeaponRegistry.Data(id).kind != "Shell" || Armament.Get(id).capacity <= 0)
                throw new InvalidOperationException("Invalid gun feed " + name);
            return id;
        }
        internal bool Contains(Round id) => id == Main || id == Alternate || id == Small;
        internal TraceKind Trace(Round id) => id == Main ? TraceKind.AP : id == Alternate ? TraceKind.HE :
            id == Small ? TraceKind.CIWS : throw new InvalidOperationException("Unknown gun feed");
        internal Round Decode(int slot) => slot switch { 0 => Main, 1 => Alternate, 2 => Small,
            _ => throw new InvalidOperationException("Invalid gun slot") };
    }
}
