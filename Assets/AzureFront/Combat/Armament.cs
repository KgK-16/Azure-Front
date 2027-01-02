using System;
using UnityEngine;

namespace AzureFront.Combat
{
    public enum MunitionType { Shell, Ordnance, Decoy }
    public enum Seeker { None, IR, AR, SAR, AAR, Optical }
    public enum PathMode { Direct, Cruise, Glide, Ballistic, ShallowArc }
    public enum MountType { External, Internal, Silo }

    // Only ordnance has a flight package. Shell slots retain just point, owner, age and ID.
    public sealed class StoreSpec
    {
        public readonly Seeker seeker;
        public readonly PathMode path;
        public readonly float mass, area, signature, range, rate, limitG, radius;
        public readonly int hp;
        public readonly float coneCos, response, focus;
        public readonly OrdnanceProfile flight;
        public StoreSpec(Seeker seeker, PathMode path, float mass, float area, float signature, float range,
            float rate, float limitG, float radius, int hp, OrdnanceProfile flight, float halfCone = 60, float response = 3, float focus = .9f)
        {
            if (!(halfCone > 0 && halfCone <= 90)) throw new ArgumentOutOfRangeException(nameof(halfCone));
            if (!(response > 0)) throw new ArgumentOutOfRangeException(nameof(response));
            if (!(focus > 0)) throw new ArgumentOutOfRangeException(nameof(focus));
            this.focus = focus;
            this.response = response;
            coneCos = Mathf.Max(0, Mathf.Cos(halfCone * Mathf.Deg2Rad));
            this.seeker = seeker; this.path = path; this.mass = mass; this.area = area;
            this.signature = signature; this.range = range; this.rate = rate; this.limitG = limitG;
            this.radius = radius; this.hp = hp; this.flight = flight;
        }
    }

    public readonly struct Armament
    {
        public readonly Round id;
        public readonly StoreSpec store;
        public readonly int capacity;
        public readonly MunitionType Type;
        public readonly Ammunition Payload;
        internal Armament(Round id, int capacity, Ammunition payload, StoreSpec store = null, MunitionType type = MunitionType.Shell)
        { Type = store == null ? type : MunitionType.Ordnance; Payload = payload; this.id = id; this.capacity = capacity; this.store = store; }

        public static ref readonly Armament Get(Round id) => ref WeaponRegistry.Get(id);
        internal static int Count => WeaponRegistry.Count;
    }

    public sealed class Magazine
    {
        readonly int[] stock = new int[Armament.Count];
        public int this[Round id] => stock[(int)id];
        public Magazine() => Fill();
        internal void Fill()
        {
            for (int i = 0; i < stock.Length; i++) stock[i] = GunSet.Current.Contains((Round)i) ? Armament.Get((Round)i).capacity : 0;
        }
        internal bool Take(Round id)
        {
            if (this[id] <= 0) return false;
            stock[(int)id]--;
            return true;
        }
    }

    public sealed class Hardpoint
    {
        public readonly Vector3 position;
        public readonly MountType mount;
        readonly Round[] allowed;
        public Round Load { get; private set; }
        public bool Loaded { get; private set; }
        public int ReloadTicks { get; private set; }
        public int Reserve { get; private set; }
        public StoreSpec Spec => Armament.Get(Load).store;
        public float Mass => Loaded ? Spec.mass : 0;
        public float Signature => Loaded && mount == MountType.External ? Spec.signature : 0;
        public float DragArea => Loaded && mount == MountType.External ? Spec.area : 0;

        internal readonly Round initial;
        internal readonly int doorTicks;
        internal Sensors.Track pending;
        internal UnitId pendingId;
        internal int openedAt, shutAt;
        internal bool Opening => pending != null;
        internal float Door(int tick)
        {
            if (doorTicks == 0 || !Opening && (shutAt == 0 || tick >= shutAt + doorTicks)) return 0;
            float age = Opening ? tick - openedAt : Mathf.Min(shutAt - openedAt, shutAt - tick + doorTicks);
            return Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / doorTicks));
        }
        readonly int reserve, reload;
        internal Round Next => allowed[(Array.IndexOf(allowed, Load) + 1) % allowed.Length];

        internal Hardpoint(Vector3 position, MountType mount, Round load, int reserve, int reload, Round[] allowed, int doorTicks)
        {
            this.position = position; this.mount = mount; this.doorTicks = doorTicks;
            this.allowed = allowed; initial = load; this.reserve = reserve; this.reload = reload;
            Service(load);
        }
        public bool Allows(Round id) => Array.IndexOf(allowed, id) >= 0 && Armament.Get(id).Type == MunitionType.Ordnance;
        public void Service(Round id)
        {
            if (!Allows(id)) throw new ArgumentException("Incompatible store");
            pending = null; shutAt = openedAt = 0;
            Load = id; Loaded = true; ReloadTicks = 0; Reserve = reserve;
        }
        public void Release()
        {
            if (!Loaded) return;
            Loaded = false;
            if (Reserve > 0) { Reserve--; ReloadTicks = reload; }
        }
        public void Tick()
        {
            if (ReloadTicks > 0 && --ReloadTicks == 0) Loaded = true;
        }
    }

    public sealed class PowerBus
    {
        public float Charge { get; private set; } = 100;
        public float generation = 1, radarDraw = .6f, otherDraw;
        public bool requested = true;
        public bool Radar { get; private set; }
        public bool Spend(float amount)
        {
            if (!(amount >= 0 && amount <= Charge)) return false;
            Charge -= amount;
            return true;
        }
        public void Tick(bool fitted)
        {
            Charge = Mathf.Clamp(Charge + (generation - otherDraw) * FireRange.Dt, 0, 100);
            Radar = fitted && requested && Spend(radarDraw * FireRange.Dt);
        }
    }
}
