using System;
using System.Collections.Generic;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Combat
{
    public enum ContactSearch { Grid, Direct, Nearby, Hybrid }
    public enum OrdnanceKind { Missile, Bomb }

    // Both externally moved volumes and simulated ordnance use this damage handle.
    public sealed class OrdnanceTarget
    {
        public readonly OrdnanceKind kind;
        public Sensors.DetectableComponent signature;
        public readonly UnitState unit;
        public int Hp { get => unit.Health(0); internal set => unit.SetHealth(0, value); }
        internal OrdnanceTarget(OrdnanceKind kind, int hp, int armour, Bounds box)
        {
            this.kind = kind;
            unit = new UnitState(UnitDef.Single(UnitClass.Ordnance, MotionKind.Ballistic, hp, armour, box));
            signature = Sensors.DetectableComponent.Create(kind == OrdnanceKind.Missile ?
                Sensors.ContactType.Missile : Sensors.ContactType.Bomb, -1);
        }
    }

    public enum TraceKind : byte { AP, HE, CIWS, Flash, Impact, Water, Blast, Ricochet }
    public enum HitPart { Hull = 6, FirstEngine = 7, LastEngine = 10, Missile = 11, Bomb = 12, Structure = 13 }

    [Serializable]
    public struct Trace
    {
        public Vector3 a, b;
        public TraceKind kind;
        public float size;
    }

    // Value copy for clients consuming multiple fixed steps in one render frame.
    public struct SoundEvent
    {
        public int step;
        public BattleEvent item;
    }

    [Serializable]
    public sealed class CombatFrame
    {
        [NonSerialized] public readonly EventBuffer events = new();
        public GunStatus[] guns = new GunStatus[2];
        public int[] hp = new int[6];
        public List<Trace> traces = new(1024);
        [NonSerialized] public readonly List<SoundEvent> sounds = new(256);
        internal void QueueSound(BattleEvent item, int tick)
        {
            if (item.kind is BattleEventKind.Fired or BattleEventKind.Launched or
                BattleEventKind.Impact or BattleEventKind.Blast)
                sounds.Add(new SoundEvent { step = tick, item = item });
        }
    }

    public static class Plates
    {
        public const int MaxHp = 1000;
        public static readonly Vector3 Size = new(58, 84, 2);
        public static Quaternion Rotation(int id) => Quaternion.Euler(0, -94 + id * 10, 0);
        public static Vector3 Position(int id) => Rotation(id) * Vector3.forward * 400 + Vector3.up * 65;
    }

    public sealed class Vitality
    {
        public int owner = -1;
        public readonly UnitState unit;
        public Vitality(UnitState state = null)
        {
            unit = state ?? new UnitState(UnitDef.Single(UnitClass.Target, MotionKind.Static, 900, 0, new Bounds(Vector3.zero, Vector3.one)));
        }
        public int hp { get => unit.Health(0); set => unit.SetHealth(0, value); }
        public Action<int, Vector3> damaged;
    }

    public sealed partial class FireRange
    {
        struct Shell
        {
            public PhysicsPoint point;
            public Vector3 p { get => point.position; set => point.position = value; }
            public Vector3 v { get => point.velocity; set => point.velocity = value; }
            public ushort ticks;
            public int launchId;
            public byte owner;
            public Round type;
        }

        readonly struct Part
        {
            public readonly int ship, engine, armour;
            public readonly UnitId unit;
            public readonly OrdnanceTarget ordnance;
            public readonly Vitality actor;
            public Part(int ship, int engine, int armour, OrdnanceTarget ordnance = null, Vitality actor = null, UnitId unit = default)
            { this.unit = unit; this.ship = ship; this.engine = engine; this.armour = armour; this.ordnance = ordnance; this.actor = actor; }
        }

        public readonly CombatFrame frame = new();
        readonly BallisticProjectileManager projectiles = new();
        List<Shell> shells => projectiles.shells;
        public int ActiveShellCount => shells.Count;
        readonly List<Trace> bursts = new(256);
        readonly Dictionary<Collider, Part> parts = new();
        readonly Battery[] weapons;
        readonly List<Collider>[] modulesByUnit;
        internal readonly UnitStore units;
        readonly float[] nearest;
        readonly int[] shield, hullArmour;
        readonly Collider[] hulls;
        readonly int[] runs;
        readonly int[] repair = new int[6];
        RaycastHit[] hits = new RaycastHit[24];
        readonly float cellSize;
        TargetGrid grid;
        readonly ContactGrid contacts;
        internal int SphereTests => contacts.SphereTests;
        internal int SurfaceTests => contacts.SurfaceTests;
        readonly Collider[] nearby = new Collider[1];
        public ContactSearch Search { get; set; } = ContactSearch.Hybrid;
        public ITerrain Terrain { get; set; }
        internal int CastsThisStep { get; private set; }
        internal float GridOccupancy => grid?.OccupiedFraction() ?? 0;
        internal static int ShellBytes => System.Runtime.InteropServices.Marshal.SizeOf<Shell>();
        readonly SpearFlight[] ships;
        readonly PhysicsScene scene;
        readonly Transform[,] engines;
        readonly Vector2[,] engineAngles;
        internal bool RecordTraces = true;
        internal bool RecordSounds;
        readonly SpearSetup setup;
        public const float Dt = SimulationTime.Step;
        public const int TracerTicks = 80;
        public int StepIndex { get; private set; }
        internal Action<int, Round, Vector3, Vector3> Launched;
        internal Action<int> Ended;
        public FireRange(PhysicsScene scene, SpearFlight[] ships, SpearSetup setup, float cellSize = 64f, int extraUnits = 0)
        {
            int count = Math.Max(2, ships?.Length ?? 0);
            int capacity = count + extraUnits;
            units = new UnitStore(capacity);
            modulesByUnit = new List<Collider>[capacity];
            weapons = new Battery[count];
            nearest = new float[capacity]; shield = new int[capacity];
            runs = new int[count];
            hulls = new Collider[capacity]; hullArmour = new int[capacity];
            engines = new Transform[count, 4];
            engineAngles = new Vector2[count, 4];
            if (count != frame.guns.Length) frame.guns = new GunStatus[count];
            for (int i = 0; i < count; i++) weapons[i] = new Battery();
            this.cellSize = cellSize;
            contacts = new ContactGrid(cellSize);
            this.scene = scene; this.ships = ships; this.setup = setup;
            for (int i = 0; i < 6; i++) frame.hp[i] = Plates.MaxHp;
        }

        void Register(Collider shape, Part part, Transform body = null)
        {
            parts.Add(shape, part);
            if (part.ship >= 0) (modulesByUnit[part.ship] ??= new List<Collider>()).Add(shape);
            contacts.Add(body ? body : shape.transform, shape);
        }

        readonly UnitState[] plates = new UnitState[6];
        public void BindPlate(int id, Collider shape)
        {
            plates[id] ??= new UnitState(UnitDef.Single(UnitClass.Target, MotionKind.Static, Plates.MaxHp, id,
                new Bounds(Vector3.zero, shape.bounds.size)));
            Register(shape, new Part(-1, -1, id));
        }

        public OrdnanceTarget BindOrdnance(Collider shape, OrdnanceKind kind, int hp, int armour = 0)
        {
            if (hp <= 0) throw new ArgumentOutOfRangeException(nameof(hp));
            var target = new OrdnanceTarget(kind, hp, armour, new Bounds(Vector3.zero, shape.bounds.size));
            target.signature.position = shape.bounds.center;
            Register(shape, new Part(-1, -1, armour, target));
            return target;
        }

        public void UnbindOrdnance(Collider shape)
        {
            if (parts.TryGetValue(shape, out var part) && part.ordnance != null)
            {
                part.ordnance.signature.alive = false;
                for (int i = flights.Count - 1; i >= 0; i--)
                    if (flights[i].shape == shape)
                    {
                        flights[i].Active = false;
                        flights.RemoveAt(i);
                        break;
                    }
                RemoveVolume(shape);
            }
        }

        void RemoveVolume(Collider shape)
        {
            contacts.Remove(shape.transform, shape);
            parts.Remove(shape);
        }

        internal void CellLoad(int owner, float change) => ships?[owner]?.CellLoad(change);
        internal Magazine Stock(int id) => weapons[id].magazine;
        internal void BindActor(Collider shape, Vitality actor, int armor = 0) =>
            Register(shape, new Part(-1, -1, armor, actor: actor));
        internal void Cancel(OrdnanceFlight f)
        {
            if (!f.Active) return;
            if (f.shape) UnbindOrdnance(f.shape);
            else { f.Active = false; f.target.signature.alive = false; flights.Remove(f); }
        }
        UnitState HealthOwner(Part p) => p.actor?.unit ?? p.ordnance?.unit ??
            (p.ship < 0 ? plates[p.armour] : units.Resolve(p.unit));

        bool Inactive(Part p) => HealthOwner(p) is not UnitState unit || unit.Health(p.engine + 1) <= 0;

        internal Match.SkirmishRules Rules;
        public void BindShip(int id, Transform root)
        {
            var fleet = Rules?.Fleet(id);
            if (fleet != null) weapons[id].reloadTicks = Battery.Reload * fleet.reload / 100;
            BindUnit(id, root, ships[id].unit);
        }

        internal void BindUnit(int id, Transform root, UnitState state)
        {
            var unit = units.Bind(id, state);
            var modules = state.definition.modules;
            var hull = root.GetComponent<BoxCollider>() ?? root.gameObject.AddComponent<BoxCollider>();
            hull.size = modules[0].box.size;
            hull.center = modules[0].box.center;
            hull.isTrigger = state.definition.motion != MotionKind.Hover;
            hulls[id] = hull;
            hullArmour[id] = modules[0].armour;
            Register(hulls[id], new Part(id, -1, hullArmour[id], unit: unit));
            for (int i = 0; i < modules.Length - 1; i++)
            {
                var module = modules[i + 1];
                var obj = new GameObject(module.id);
                obj.transform.SetParent(root, false);
                bool turbine = state.definition.motion == MotionKind.Hover && module.kind == ModuleKind.Engine && i < 4;
                obj.transform.localPosition = turbine ? setup.Mount(i) : module.box.center;
                if (turbine)
                {
                    engines[id, i] = obj.transform;
                    engineAngles[id, i] = Vector2.positiveInfinity;
                }
                var box = obj.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = module.box.size;
                box.center = module.box.center - obj.transform.localPosition;
                Register(box, new Part(id, i, module.armour, unit: unit), root);
            }
        }

        static Vector3 LaunchVelocity(FlightState carrier, Vector3 arm, Vector3 forward, float speed) =>
            PhysicsPoint.Flow(carrier.velocity, carrier.angularVelocity, arm) + forward * speed;

        public void Fire(int id, PilotCommand command, FlightState ship)
        {
            for (int i = 0; i < 4; i++)
            {
                if (!engines[id, i]) continue;
                var angles = new Vector2(ship.tilt[i], ship.swivel[i]);
                if (engineAngles[id, i].Equals(angles)) continue;
                engineAngles[id, i] = angles;
                engines[id, i].localRotation = Turbine.Rotation(angles.x, angles.y);
            }
            if (runs[id] != ship.run)
            {
                runs[id] = ship.run;
                weapons[id].Reset(command.trigger);
                for (int i = shells.Count - 1; i >= 0; i--)
                    if (shells[i].owner == id) RemoveShell(i);
                return;
            }
            int barrel = weapons[id].Step(command, ship.hullHp > 0, out Round round);
            Launch(id, ship, barrel, round);
        }

        internal void Launch(int id, FlightState ship, int barrel, Round round)
        {
            if (barrel < 0) return;
            BeginStep();
            var mount = barrel == 2 ? setup.Defence : setup.Main;
            Vector2 angles = barrel == 2 ? ship.defenceGun : ship.mainGun;
            Vector3 arm = ship.rotation * mount.Muzzle(angles, barrel);
            Vector3 forward = ship.rotation * GunMount.Direction(angles);
            Vector3 muzzle = ship.position + arm;
            if (Rules != null)
            {
                // Reproducible angular spread, independent of global Unity random state.
                float angle = (StepIndex * 17 + id * 137 + barrel * 47) * 2.399963f;
                Vector3 right = Vector3.Cross(forward, Vector3.up).normalized;
                forward = (forward + .00075f * (right * Mathf.Cos(angle) + Vector3.Cross(right, forward) * Mathf.Sin(angle))).normalized;
            }
            EmitShell(id, ship, barrel, round, arm, forward, muzzle);
        }

        // A local retry owns the entire range, including rounds still in flight.
        internal void ResetSortieShots()
        {
            for (int i = shells.Count - 1; i >= 0; i--) RemoveShell(i);
            bursts.Clear();
            frame.traces.Clear();
            frame.sounds.Clear();
            frame.events.Clear();
        }

        internal void FixedGun(FlightState ship, FlightSystems sys, Vector3 center, bool held)
        {
            var gun = sys.Vehicle.cannon;
            if (gun == null || gun.capacity <= 0) return;
            if (!held) sys.burstCount = 0;
            if (sys.gunDelay > 0) sys.gunDelay--;
            if (!held || sys.gunDelay > 0 || sys.rounds <= 0 || ship.hullHp <= 0) return;
            var arm = ship.rotation * (gun.muzzle - center);
            float phase = sys.rounds * 2.399963f;
            var offset = new Vector3(Mathf.Cos(phase), Mathf.Sin(phase), 0) * Mathf.Tan(gun.spread * Mathf.Deg2Rad);
            var forward = ship.rotation * (Vector3.forward + offset).normalized;
            EmitShell(0, ship, 2, WeaponRegistry.Find(gun.ammo), arm, forward, ship.position + arm);
            sys.rounds--;
            sys.gunDelay = gun.interval;
            if (++sys.burstCount >= gun.burst)
            {
                sys.burstCount = 0;
                sys.gunDelay = gun.pause;
            }
        }

        void EmitShell(int id, FlightState ship, int barrel, Round round, Vector3 arm, Vector3 forward, Vector3 muzzle)
        {
            var ammo = Ammunition.For(round);
            Vector3 velocity = LaunchVelocity(ship, arm, forward, ammo.speed);
            int launchId = StepIndex * weapons.Length + id;
            shells.Add(new Shell { owner = (byte)id, type = round, p = muzzle, v = velocity, launchId = launchId });
            Launched?.Invoke(launchId, round, muzzle, velocity);
            frame.events.Add(BattleEventKind.Fired, id, muzzle, round, module: barrel, velocity: velocity);
            bursts.Add(new Trace { a = muzzle, b = forward, kind = TraceKind.Flash, size = barrel == 2 ? 0.36f : 1 });
        }

        // Replay identical volleys from more than two emitters without changing the pilot protocol.
        internal void InjectForBench(Vector3 position, Vector3 velocity, Round type) =>
            shells.Add(new Shell { p = position, v = velocity, type = type });

        void RemoveShell(int index)
        {
            Ended?.Invoke(shells[index].launchId);
            shells[index] = shells[shells.Count - 1];
            shells.RemoveAt(shells.Count - 1);
        }

        public void Step() => Step(false);

        internal void Step(bool syncScene)
        {
            BeginStep();
            frame.traces.Clear();
            // Keep recent cues until the next render update, including short catch-up bursts.
            int expired = 0;
            while (expired < frame.sounds.Count && frame.sounds[expired].step < StepIndex - 8) expired++;
            if (expired > 0) frame.sounds.RemoveRange(0, expired);
            for (int i = 0; i < repair.Length; i++)
                if (repair[i] > 0 && --repair[i] == 0)
                {
                    plates[i].Restore();
                    frame.hp[i] = plates[i].Health(0);
                }
            CastsThisStep = 0;
            if (flights.Count > 0) MoveOrdnance();
            // Include external scene writes and independent ordnance before spatial queries.
            if (Detached) RefreshContacts();
            else if (syncScene || flights.Count > 0) Physics.SyncTransforms();
            bool moving = shells.Count > 0 || flights.Count > 0;
            if (!Detached && moving && Search == ContactSearch.Hybrid) contacts.Rebuild();
            if (moving && Search == ContactSearch.Grid)
            {
                grid ??= new TargetGrid(cellSize);
                grid.Clear();
                foreach (var pair in parts)
                    if (!Inactive(pair.Value) && pair.Key.enabled && pair.Key.gameObject.activeInHierarchy)
                        grid.Mark(pair.Key.bounds);
            }
            projectiles.Advance(this);
            if (flights.Count > 0) ResolveOrdnance();
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var fx = bursts[i];
                if (RecordTraces) frame.traces.Add(fx);
                if (fx.kind == TraceKind.Ricochet)
                {
                    // Reflected traces live for 0.4 s without further collision tests.
                    Vector3 stride = fx.b - fx.a;
                    fx.a = fx.b;
                    fx.b += stride;
                    fx.size -= 0.05f;
                }
                else fx.size -= fx.kind == TraceKind.Flash ? 0.18f : 0.105f;
                if (fx.size <= 0) bursts.RemoveAt(i); else bursts[i] = fx;
            }
            for (int i = 0; i < weapons.Length; i++) frame.guns[i] = weapons[i].status;
            if (RecordSounds)
                for (int i = 0; i < frame.events.Count; i++) frame.QueueSound(frame.events[i], StepIndex);
            StepIndex++;
            completed = true;
        }

        bool completed;
        internal void BeginStep()
        {
            if (!completed) return;
            frame.events.Clear();
            completed = false;
        }

        int Cast(Vector3 from, Vector3 direction, float distance)
        {
            CastsThisStep++;
            if (Search == ContactSearch.Hybrid)
                return contacts.Cast(new Ray(from, direction), distance, ref hits);
            while (true)
            {
                int count = scene.Raycast(from, direction, hits, distance, ~0, QueryTriggerInteraction.Collide);
                if (count < hits.Length) return count;
                // A full buffer may omit the closest hit. Retry before choosing a surface.
                Array.Resize(ref hits, hits.Length * 2);
            }
        }

        bool MayHit(Vector3 from, Vector3 path)
        {
            if (Search == ContactSearch.Hybrid) return contacts.Query(from, path);
            if (Search == ContactSearch.Grid) return grid.MayHit(from, path);
            if (Search == ContactSearch.Direct) return true;
            // Enclose both ends of the segment.
            return scene.OverlapSphere(from + path * 0.5f, path.magnitude * 0.5f + 0.001f,
                nearby, ~0, QueryTriggerInteraction.Collide) > 0;
        }

        // Sweep one tick against current poses. See Docs/Decisions/Projectiles.md.
        bool Travel(ref Shell s, in Ammunition ammo)
        {
            Vector3 from = s.p;
            Ballistics.Advance(ref s.point.position, ref s.point.velocity, in ammo);
            return Sweep(ref s, from, in ammo, null);
        }

        bool Sweep(ref Shell s, Vector3 from, in Ammunition ammo, Collider self, OrdnanceTarget source = null)
        {
            Vector3 path = s.p - from;
            bool objects = !Detached && MayHit(from, path);
            bool water = s.p.y <= 0 || from.y <= 0;
            bool terrain = Terrain != null && Terrain.NearGround(from, s.p);
            if (!Detached && !objects && !water && !terrain) return true;
            float distance = path.magnitude;
            if (distance < 0.00001f) return !water;
            Vector3 direction = path / distance;
            float best = water ? (from.y <= 0 ? 0 : Mathf.Min(distance, from.y / -direction.y)) : distance;
            // Terrain is continuous, independent of the sparse grid of target colliders.
            bool ground = false;
            if (terrain && best > 0 && Terrain.Raycast(new Ray(from, direction), out var rock, best))
            {
                best = rock.distance;
                ground = true;
            }
            int index = -1;
            int n = objects && best > 0 ? Cast(from, direction, best) : 0;
            for (int j = 0; j < n; j++)
            {
                if (hits[j].distance > best || hits[j].collider == self || !parts.TryGetValue(hits[j].collider, out var p) ||
                   ((p.ship == s.owner || p.actor?.owner == s.owner) && s.ticks < 4) || Inactive(p)) continue;
                index = j;
                best = hits[j].distance;
            }
            Part target = default;
            RaycastHit hit = default;
            if (Detached)
            {
                if (Intersect(from, direction, best, s, source, out target, out hit)) index = 0;
            }
            else if (index >= 0) { hit = hits[index]; target = parts[hit.collider]; }
            if (index < 0 && !water && !ground) return true;

            s.p = index < 0 ? from + direction * best : hit.point;
            if (index < 0 && !ground) s.point.position.y = 0;
            bool small = s.type == GunSet.Current.Small;
            frame.events.Add(BattleEventKind.Impact, s.owner, s.p, s.type);
            bursts.Add(new Trace { a = s.p, b = Vector3.up, kind = index < 0 && !ground ? TraceKind.Water : TraceKind.Impact, size = small ? 0.48f : 1 });
            if (index < 0)
            {
                Blast(s, ammo, null, self, source);
                return false;
            }
            if (target.ship >= 0 && s.type == GunSet.Current.Main)
            {
                Penetrate(s, target, direction, hit);
                return false;
            }
            var outcome = ammo.Resolve(target.armour, direction, hit.normal);
            // Contact fuzes detonate even on a grazing hit. Armor still gates direct damage.
            if (outcome == Result.Ricochet && source != null && WeaponRegistry.Data(s.type).detonateOnContact)
                outcome = ammo.penetration >= target.armour ? Result.Penetrated : Result.Blocked;
            if (outcome == Result.Ricochet)
            {
                Vector3 reflected = Vector3.Reflect(s.v, hit.normal) * Dt;
                bursts.Add(new Trace { a = s.p, b = s.p + reflected, kind = TraceKind.Ricochet, size = 1 });
            }
            else Blast(s, ammo, Detached ? null : hit.collider, self, source, target);
            Apply(s.owner, target, ammo, outcome, s.p, s.type);
            return false;
        }

        // Probe the remainder of this body even when the next module lies beyond this tick.
        // See Docs/Decisions/Projectiles.md.
        readonly List<(Part part, RaycastHit hit)> chain = new(8);
        void Penetrate(Shell shell, Part first, Vector3 direction, RaycastHit entry)
        {
            chain.Clear();
            chain.Add((first, entry));
            var ray = new Ray(entry.point - direction * .05f, direction);
            if (Detached) CollectChain(first, ray);
            else foreach (var shape in modulesByUnit[first.ship])
                {
                    if (shape == entry.collider || !shape.enabled || !shape.gameObject.activeInHierarchy) continue;
                    var part = parts[shape];
                    if (Inactive(part) || !shape.Raycast(ray, out var hit, 500) || hit.distance < .05f) continue;
                    int at = chain.Count;
                    while (at > 1 && chain[at - 1].hit.distance > hit.distance) at--;
                    chain.Insert(at, (part, hit));
                }
            float energy = 1;
            var ammo = Ammunition.For(shell.type);
            foreach (var step in chain)
            {
                Part part = step.part;
                var module = units.Resolve(part.unit).definition.modules[part.engine + 1];
                float cosine = Mathf.Abs(Vector3.Dot(direction, step.hit.normal));
                float armour = module.armour * (1 + .25f * (1 / Mathf.Max(.001f, cosine) - 1));
                float pass = Mathf.InverseLerp(armour - 1, armour, ammo.penetration);
                var outcome = module.armour > 0 && cosine <= .34202015f ? Result.Ricochet :
                    pass > 0 ? Result.Penetrated : Result.Blocked;
                Apply(shell.owner, part, ammo, outcome, step.hit.point, shell.type, energy * pass);
                if (outcome == Result.Ricochet) bursts.Add(new Trace
                {
                    a = step.hit.point,
                    b = step.hit.point + Vector3.Reflect(shell.v, step.hit.normal) * Dt,
                    kind = TraceKind.Ricochet,
                    size = 1
                });
                if (outcome != Result.Penetrated) break;
                energy *= 1 - Mathf.Clamp01(module.absorption);
                if (energy <= .05f) break;
            }
        }

        readonly List<Collider> blastShapes = new(32);
        void Blast(Shell shell, Ammunition ammo, Collider direct, Collider self, OrdnanceTarget source = null, Part? struck = null)
        {
            if (ammo.blastRadius <= 0) return;
            frame.events.Add(BattleEventKind.Blast, shell.owner, shell.p, shell.type);
            bursts.Add(new Trace { a = shell.p, b = Vector3.up * ammo.blastRadius, kind = TraceKind.Blast, size = 1 });
            if (Detached) { Splash(shell, ammo, source, struck); return; }
            // Resolve the nearest surface once per vehicle. Hull protection gates interior splash.
            // See Docs/Decisions/Projectiles.md.
            if (Search == ContactSearch.Hybrid) contacts.Overlap(shell.p, ammo.blastRadius, blastShapes);
            else
            {
                blastShapes.Clear();
                foreach (var collider in parts.Keys) blastShapes.Add(collider);
            }
            Array.Fill(nearest, float.PositiveInfinity);
            foreach (var shape in blastShapes)
            {
                var part = parts[shape];
                if (part.ship < 0 || Inactive(part) || !shape.enabled || !shape.gameObject.activeInHierarchy) continue;
                float sq = (shape.ClosestPoint(shell.p) - shell.p).sqrMagnitude;
                if (sq >= nearest[part.ship]) continue;
                nearest[part.ship] = sq;
                shield[part.ship] = part.armour;
            }
            foreach (var shape in blastShapes)
            {
                Part part = parts[shape];
                if (shape == direct || shape == self || Inactive(part) || !shape.enabled || !shape.gameObject.activeInHierarchy) continue;
                Vector3 delta = shape.ClosestPoint(shell.p) - shell.p;
                float fraction = 1 - delta.sqrMagnitude / (ammo.blastRadius * ammo.blastRadius);
                if (fraction <= 0) continue;
                int armor = part.ship < 0 ? part.armour : Math.Max(part.armour, shield[part.ship]);
                // See Docs/Decisions/Projectiles.md for far-side shielding.
                if (part.engine >= 0 && delta.sqrMagnitude > .0001f &&
                    hulls[part.ship].Raycast(new Ray(shell.p, delta), out _, delta.magnitude))
                    armor = Math.Max(armor, hullArmour[part.ship]);
                Apply(shell.owner, part, ammo, ammo.penetration >= armor ? Result.Penetrated : Result.Blocked, shell.p + delta, shell.type, fraction);
            }
        }

        void Apply(int owner, Part target, Ammunition ammo, Result outcome, Vector3 point, Round round, float fraction = 1)
        {
            int damage = outcome == Result.Penetrated ? Mathf.RoundToInt(ammo.damage * fraction) : 0;
            if (Rules != null && target.ship >= 0)
            {
                if (Rules.friendlyFire == 0 && (owner < Rules.Side) == (target.ship < Rules.Side)) return;
                damage = Mathf.RoundToInt(damage * (Rules.Fleet(owner).damage * .01f));
            }
            var unit = HealthOwner(target);
            if (unit == null) return;
            int module = target.engine + 1;
            damage = Mathf.Min(damage, unit.Health(module));
            int remaining = unit.Damage(module, damage);

            // State changes above are shared. Mirror the result to the owning subsystem.
            if (target.actor != null)
            {
                if (damage > 0) target.actor.damaged?.Invoke(damage, point);
            }
            else if (target.ordnance != null) target.ordnance.signature.alive = remaining > 0;
            else if (target.ship < 0)
            {
                frame.hp[target.armour] = remaining;
                if (remaining == 0) repair[target.armour] = 250;
            }
            else if (ships != null && target.ship < ships.Length)
                ships[target.ship]?.ProjectHealth(target.engine, remaining);
            int targetId = target.actor != null ? (int)HitPart.Hull : target.ordnance != null
                ? (int)(target.ordnance.kind == OrdnanceKind.Missile ? HitPart.Missile : HitPart.Bomb)
                : target.ship < 0 ? target.armour : target.engine < 0 ? (int)HitPart.Hull : (int)HitPart.FirstEngine + target.engine;
            if (target.ship >= 0 && units.Resolve(target.unit)?.definition.kind != UnitClass.Airship)
                targetId = (int)HitPart.Structure + target.engine + 1;
            var kind = outcome == Result.Penetrated ? BattleEventKind.Damage :
                outcome == Result.Ricochet ? BattleEventKind.Ricochet : BattleEventKind.Blocked;
            frame.events.Add(kind, owner, point, round, target.ship, targetId, damage);
            if (remaining == 0 && damage > 0) frame.events.Add(BattleEventKind.Lost, owner, point, round, target.ship, targetId);
            weapons[owner].Report(outcome, target.ship, targetId, target.armour, damage, remaining, round);
        }
    }
}
