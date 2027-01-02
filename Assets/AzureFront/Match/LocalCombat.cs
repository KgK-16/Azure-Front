using AzureFront.Combat;
using AzureFront.Flight;
using AzureFront.Sensors;
using UnityEngine;

namespace AzureFront.Match
{
    // One simulation for both rendered and batch sessions. See Docs/Decisions/Duel.md.
    internal sealed class LocalCombat
    {
        internal readonly FireRange world;
        readonly DetectionManager radar;
        internal readonly FjordDuel duel;
        readonly Collider[] volumes;
        internal readonly Transform trainer;
        readonly Transform proxy;
        bool service, change;
        readonly Vector3 home;
        readonly ITerrain map;
        readonly FlightState[] single = new FlightState[1];
        readonly FighterFlight aircraft;
        internal readonly CombatOperations ops;
        internal readonly RangeTarget[] targets;

        public LocalCombat(ITerrain map, Vector3 start, FireRange range = null,
            FjordDuel duel = null, FighterFlight aircraft = null, bool groundRange = false, VehicleSpec vehicle = null)
        {
            this.map = map; this.duel = duel; home = start; this.aircraft = aircraft;
            world = range ?? new FireRange(Physics.defaultPhysicsScene, null, null);
            if (map != null) world.Terrain = map;
            radar = duel?.detection ?? new DetectionManager(map, 2, 2, split: 1, extra: 48);
            int count = duel?.Count ?? 1;
            if (duel == null)
            {
                var type = aircraft?.solver.data.vehicle ?? vehicle ?? AzureFront.Flight.VehicleRegistry.Default(false);
                radar.units[0] = DetectableComponent.Create(type, 0);
                radar.units[1] = DetectableComponent.Create(ContactType.Airship, 1);
                radar.units[1].alive = false;
                radar.sensors[0] = SensorComponent.Create(type);
                radar.sensors[1] = SensorComponent.Create(ContactType.Airship);
            }
            volumes = new Collider[radar.units.Length];
            ops = new CombatOperations(world, radar, count, Volume, null, aircraft?.solver.systems, groundRange ? VehicleRegistry.Ground.Count : 0, vehicle);
            if (groundRange)
            {
                targets = new RangeTarget[VehicleRegistry.Ground.Count];
                for (int i = 0; i < targets.Length; i++)
                    targets[i] = new RangeTarget(VehicleRegistry.Ground[i], i, targets.Length, world, radar);
                ops.groundTargets = targets;
            }
            if (duel != null) { duel.operations = ops; return; }
            trainer = new GameObject(VehicleRegistry.Trainer.label).transform;
            var target = trainer.gameObject.AddComponent<BoxCollider>();
            target.size = VehicleRegistry.Trainer.target.modules[0].size;
            target.isTrigger = true;
            world.BindActor(target, ops.trainer);
            trainer.gameObject.SetActive(false);
            if (aircraft == null) return;
            proxy = new GameObject("Airframe contact").transform;
            var hull = proxy.gameObject.AddComponent<BoxCollider>();
            hull.size = ops.airframe.unit.definition.modules[0].box.size;
            hull.isTrigger = true;
            world.BindActor(hull, ops.airframe);
            ops.airframe.damaged = LocalDamage;
        }

        void LocalDamage(int damage, Vector3 point)
        {
            // One proxy, one nearest surviving station. Never charge the same blast twice.
            var solver = aircraft.solver;
            var local = Quaternion.Inverse(aircraft.body.rotation) * (point - aircraft.body.position);
            float best = float.PositiveInfinity;
            int station = -1;
            for (int i = 0; i < solver.state.Length; i++)
            {
                if (solver.state[i].detached) continue;
                float sq = (solver.systems.unit.definition.modules[i + 1].box.center - local).sqrMagnitude;
                if (sq >= best) continue;
                station = i;
                best = sq;
            }
            if (station >= 0) solver.systems.Hit(station, damage / (float)solver.systems.unit.definition.modules[station + 1].hp, solver.state);
        }

        Collider Volume(int index)
        {
            if (volumes[index]) return volumes[index];
            var root = new GameObject("Ordnance").transform;
            var shape = root.gameObject.AddComponent<SphereCollider>();
            shape.radius = 1;
            shape.isTrigger = true;
            return volumes[index] = shape;
        }

        internal void RequestService(bool reload) { service = true; change = reload; }

        internal void ToggleTrainer(Vector3 origin, Quaternion rotation)
        {
            if (ops.Training) { ops.trainer.hp = 0; return; }
            ops.beacon = origin + rotation * VehicleRegistry.Trainer.target.home;
            ops.beacon.y = Mathf.Max(origin.y, ops.beacon.y, map != null ? map.Height(ops.beacon) + 60 : 60);
            trainer.position = ops.beacon;
            ops.trainer.hp = VehicleRegistry.Trainer.target.modules[0].hp;
            trainer.gameObject.SetActive(true);
            radar.BeginFlight(1, world.StepIndex);
        }

        bool AtBase(Vector3 position)
        {
            if (map == null) return false;
            foreach (var site in map.Sites)
            {
                if (duel != null && site.id[0] != 'B') continue;
                var p = Quaternion.Euler(0, -site.yaw, 0) * (position - site.Position);
                if (p.x >= site.Left && p.x <= site.Right && Mathf.Abs(p.z) <= site.HalfLength) return true;
            }
            return false;
        }

        public void Tick(FlightState[] states, int tick)
        {
            world.BeginStep();
            if (duel == null)
            {
                ops.Observe(states, tick);
                if (targets != null) foreach (var target in targets) target.Observe(tick);
                radar.Step(tick);
                ops.UpdateContacts();
                trainer.gameObject.SetActive(ops.Training);
            }
            if (aircraft == null)
            {
                var offset = states[0].position - home;
                offset.y = 0;
                float ground = map != null ? Mathf.Max(0, map.Height(states[0].position)) : 0;
                float clearance = states[0].position.y - ground;
                ops.CanService = (offset.sqrMagnitude <= 150 * 150 || AtBase(states[0].position)) &&
                    clearance >= 3 && clearance <= 12 && states[0].velocity.sqrMagnitude < 4 && states[0].hullHp > 0;
            }
            if (service) { ops.Service(change); service = false; }
            ops.Act(states, duel?.control, tick);
        }

        public bool AircraftTick(bool runway, bool cannon = false)
        {
            var body = aircraft.body;
            var sys = aircraft.solver.systems;
            ops.planeCenter = body.centerOfMass;
            proxy.SetPositionAndRotation(body.worldCenterOfMass, body.rotation);
            single[0] = new FlightState
            {
                position = body.worldCenterOfMass,
                rotation = body.rotation,
                velocity = body.linearVelocity,
                angularVelocity = body.angularVelocity,
                hullHp = ops.airframe.hp
            };
            bool pavement = runway && Mathf.Abs(body.position.x) < 36 && Mathf.Abs(body.position.z) < 2000;
            ops.CanService = (pavement || AtBase(body.position)) &&
                sys.Extended && sys.wheels[0].compression > 0 && sys.wheels[1].compression > 0 &&
                body.linearVelocity.sqrMagnitude < 4 && !aircraft.solver.state[0].detached && !aircraft.solver.state[1].detached;
            Tick(single, world.StepIndex);
            world.FixedGun(single[0], sys, body.centerOfMass, cannon && !sys.Locked);
            world.Step(true);
            return ops.airframe.hp > 0;
        }
    }
}
