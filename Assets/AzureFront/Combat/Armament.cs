using System;
using UnityEngine;

namespace AzureFront.Combat
{
    public enum MunitionType { Shell, Ordnance }
    public enum Seeker { None, IR, AR, SAR, AAR, Optical }
    public enum PathMode { Direct, Cruise, Glide, Ballistic }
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
        public MunitionType Type => store == null ? MunitionType.Shell : MunitionType.Ordnance;
        public readonly Ammunition Payload;
        Armament(Round id, int capacity, Ammunition payload, StoreSpec store = null)
        { Payload = payload; this.id = id; this.capacity = capacity; this.store = store; }

        // Provisional game values. See Docs/Decisions/Projectiles.md.
        static Armament Rocket(Round id, Seeker sensor, float range, int damage, float blast, PathMode mode = PathMode.Direct) =>
            new(id, 0, Ammunition.Warhead(damage, 4, blast), new StoreSpec(sensor, mode, 85, .004f, .1f, range, 65, 16, 5, 10,
                new OrdnanceProfile(OrdnanceKind.Missile, DragCurve.Cruise, 4000,
                    ejectionSpeed: 72, thrust: 58, motorTicks: 1500, lift: 9.81f, steering: 150)));

        static readonly Armament[] all ={
            new(Round.AP203,80,new Ammunition(300,4,800,DragCurve.Main,4304)),
            new(Round.HE203,40,new Ammunition(500,2,800,DragCurve.Main,4304,18)),
            new(Round.APDS20,3000,new Ammunition(5,1,1000,DragCurve.CIWS,254,gravity:false)),
            new(Round.ReferenceAP120,0,Ammunition.Warhead(80,3)),
            Rocket(Round.Heat,Seeker.IR,6500,420,10),Rocket(Round.Active,Seeker.AR,16000,550,12),
            Rocket(Round.SemiActive,Seeker.SAR,16000,550,12),Rocket(Round.Emitter,Seeker.AAR,18000,500,12),
            Rocket(Round.Camera,Seeker.Optical,9500,640,16,PathMode.Cruise),
            new(Round.Glide,0,Ammunition.Warhead(850,4,20),new StoreSpec(Seeker.Optical,PathMode.Glide,160,.012f,.06f,8000,24,4,0,15,
                new OrdnanceProfile(OrdnanceKind.Bomb,DragCurve.Glide,4500,lift:8,steering:34))),
            new(Round.Bomb,0,Ammunition.Warhead(1100,5,24),new StoreSpec(Seeker.None,PathMode.Ballistic,210,.016f,.05f,0,0,0,0,20,
                OrdnanceProfile.FreeFall))
        };
        static Armament()
        {
            if (Enum.GetValues(typeof(Round)).Length != all.Length)
                throw new InvalidOperationException("Incomplete ammunition catalog");
            for (int i = 0; i < all.Length; i++)
                if ((int)all[i].id != i) throw new InvalidOperationException("Mismatched round ID");
        }
        public static ref readonly Armament Get(Round id) => ref all[(int)id];
        internal static int Count => all.Length;
    }

    public sealed class Magazine
    {
        readonly int[] stock = new int[Armament.Count];
        public int this[Round id] => stock[(int)id];
        public Magazine() => Fill();
        internal void Fill()
        {
            for (int i = 0; i < stock.Length; i++) stock[i] = Armament.Get((Round)i).capacity;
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

        public Hardpoint(Vector3 position, MountType mount, Round load, params Round[] allowed)
        {
            this.position = position; this.mount = mount;
            this.allowed = (Round[])allowed.Clone();
            Service(load);
        }
        public bool Allows(Round id) => Array.IndexOf(allowed, id) >= 0 && Armament.Get(id).Type == MunitionType.Ordnance;
        public void Service(Round id)
        {
            if (!Allows(id)) throw new ArgumentException("Incompatible store");
            Load = id; Loaded = true; ReloadTicks = 0; Reserve = mount == MountType.Silo ? 1 : 0;
        }
        public void Release()
        {
            if (!Loaded) return;
            Loaded = false;
            if (Reserve > 0) { Reserve--; ReloadTicks = 600; }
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
