using UnityEngine;
using AzureFront.Flight;
using AzureFront.Combat;
using AzureFront.Sensors;
using AzureFront.AI;

namespace AzureFront.Match
{
    internal sealed class FjordDuel
    {
        public readonly SkirmishRules rules;
        public int Count => rules.Count;
        public int Side => rules.Side;
        readonly ITerrain map;
        readonly int[] flashUntil;
        readonly FleetCommander commander;
        internal readonly RoutePlanner routes;
        public readonly Vector3[] spawn;
        public readonly float bearing;
        public readonly int seed;
        public string Summary { get; private set; }
        public readonly DetectionManager detection;
        public readonly WeaponControlSystem[] control;
        public readonly SpearPilot[] pilots;
        public readonly PilotCommand[] commands;
        public string Result { get; private set; }
        public bool commandMode, placing;
        public int selected = -1;
        public Vector3 pending;
        public int Team(int id) => id < Side ? 0 : 1;
        public Track Contact(int id) => detection.Contact(0, id);
        public float Height(Vector3 p) => map != null ? Mathf.Max(0, map.Height(p)) : 0;

        public float RoutePeak(Vector3 a, Vector3 b) => map != null ? map.RoutePeak(a, b) : 0;

        public FjordDuel(ITerrain map, SkirmishRules rules, int? matchSeed = null)
        {
            this.map = map;
            if (map != null) routes = new RoutePlanner(map);
            this.rules = rules;
            rules.Validate();
            commander = new FleetCommander(Count);
            flashUntil = new int[Count];
            spawn = new Vector3[Count];
            control = new WeaponControlSystem[Count];
            pilots = new SpearPilot[Count];
            commands = new PilotCommand[Count];
            Ballistics.WarmUp();
            seed = matchSeed ?? Random.Range(1, int.MaxValue);
            var random = new System.Random(seed);
            float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());
            bearing = rules.heading == 0 ? Range(0f, 360f) : (rules.heading - 1) * 45;
            Quaternion facing = Quaternion.Euler(0, bearing, 0);
            Vector3 min = Vector3.zero, max = Vector3.zero;
            for (int i = 0; i < Count; i++)
            {
                spawn[i] = facing * rules.Offset(i);
                min = Vector3.Min(min, spawn[i]);
                max = Vector3.Max(max, spawn[i]);
            }
            float limit = rules.Map.SpawnLimit;
            Vector3 center = new(Range(-limit - min.x, limit - max.x), 0,
                Range(-limit - min.z, limit - max.z));
            float peak = 0, highestSpawn = 0;
            for (int i = 0; i < Count; i++)
            {
                spawn[i] += center;
                highestSpawn = Mathf.Max(highestSpawn, Height(spawn[i]));
                if (map == null) continue;
                Vector3 end = spawn[i] + facing * Vector3.forward * ((Team(i) == 0 ? 1 : -1) * rules.gap * 1000);
                for (int j = 0; j <= rules.gap * 10; j++)
                    peak = Mathf.Max(peak, Height(Vector3.Lerp(spawn[i], end, j / (rules.gap * 10f))));
            }
            float altitude = Mathf.Max(highestSpawn + 100, Mathf.Min(3000, peak + rules.clearance));
            detection = new DetectionManager(map, Count, Count, split: Side, extra: Count * 32) { CloseRange = rules.proximity * 1000 };
            for (int i = 0; i < Count; i++)
            {
                var fleet = rules.Fleet(i);
                spawn[i].y = altitude;
                control[i] = new WeaponControlSystem(Count);
                if (i != 0) pilots[i] = new SpearPilot(i, Team(i), fleet, random);
                detection.units[i] = DetectableComponent.Create(ContactType.Airship, Team(i));
                detection.units[i].baseline = fleet.signature * .01f;
                ref var sensor = ref detection.sensors[i];
                sensor = SensorComponent.Create(ContactType.Airship);
                sensor.radar = fleet.radar * 1000;
                sensor.optics = fleet.optics * 1000;
                sensor.clutter = rules.clutter * .01f;
            }
        }

        // Both teams have an assigned launch area even on maps without sites.
        internal Vector3 RefitPoint(int id, Vector3 position)
        {
            Vector3 best = spawn[id];
            if (map != null)
                foreach (var site in map.Sites)
                {
                    if (site.id[0] != (Team(id) == 0 ? 'B' : 'R')) continue;
                    if ((site.Position - position).sqrMagnitude < (best - position).sqrMagnitude) best = site.Position;
                }
            best.y = Height(best) + 150;
            return best;
        }

        internal CombatOperations operations;
        internal int Assignment(int id) => commander.Assignment(id);
        internal int Committed(int id, int target) => commander.OtherCommitments(id, target) + (operations?.Assigned(target) ?? 0);

        internal bool Crewed(int i) => operations?.manual is bool[] slots && i < slots.Length && slots[i];

        public void BeforeStep(SpearFlight[] ships, FlightState[] view, int tick)
        {
            for (int i = 0; i < Count; i++)
            {
                var state = view[i] = ships[i].Read();
                ref var u = ref detection.units[i];
                u.position = state.position;
                u.velocity = state.velocity;
                u.forward = state.rotation * Vector3.forward;
                u.alive = state.hullHp > 0;
                u.emissions = tick < flashUntil[i] ? .3f : 0;
            }
            operations?.Observe(view, tick);
            foreach (var system in control)
                foreach (var group in system.Groups) detection.Prioritize(group.Target as Track);
            detection.Step(tick);
            operations?.UpdateContacts();
            commander.Plan(this, tick);
            commander.Observe(this);
            for (int i = 1; i < Count; i++)
            {
                if (!detection.units[i].alive || Crewed(i)) continue;
                pilots[i].UpdateService(view[i], this, tick);
                if (pilots[i].DecisionDue(tick))
                {
                    pilots[i].Think(view[i], this, tick, ships[i].ClimbRate);
                    commander.Update(this, i);
                }
                pilots[i].Steer(view[i], ref commands[i]);
            }
        }

        // A designation alone is silent. Notify only after the battery really released a round.
        void Threat(int source, int group, int tick)
        {
            var target = control[source].Groups[group].Target;
            if (target is not Track track || track.Slot <= 0 || track.Slot >= Count) return;
            int team = Team(source);
            if (team != Team(track.Slot) && detection.Contact(team, track.Slot) == track)
                pilots[track.Slot].UnderFire(source, tick, group == 0 ? 1500 : 250);
        }

        readonly int stallTicks = BattleTuning.Current.stalemateSeconds * SimulationTime.Frequency;
        int lastDamage, lastHealth = -1;
        public void Resolve(FlightState[] view, CombatFrame frame, int tick)
        {
            for (int i = 0; i < frame.events.Count; i++)
            {
                var e = frame.events[i];
                if (e.kind != BattleEventKind.Fired) continue;
                Threat(e.source, e.round == GunSet.Current.Small ? 1 : 0, tick);
                flashUntil[e.source] = tick + 21;
            }
            int friends = 0, enemies = 0;
            for (int i = 0; i < Count; i++)
            {
                if (view[i].hullHp > 0)
                {
                    if (Team(i) == 0) friends++; else enemies++;
                    continue;
                }
                if (selected == i) { selected = -1; placing = false; }
                var track = detection.Contact(1 - Team(i), i);
                track.IsAlive = track.IsDetected = false;
            }
            for (int i = 0; i < Count; i++) control[i].Prune();
            int total = 0;
            foreach (var body in view) total += body.hullHp;
            if (total != lastHealth) { lastHealth = total; lastDamage = tick; }
            // Avoid an indefinite resupply loop after fleets have already exchanged damage.
            bool stalled = rules.minutes == 0 && tick - lastDamage >= stallTicks &&
                total < rules.blue.hull * Side + rules.red.hull * (Count - Side) && friends > 0 && enemies > 0;
            bool exhausted = friends > 0 && enemies > 0 && (rules.minutes == 0 || tick + 1 < rules.minutes * 3000);
            long score = friends - enemies;
            if (exhausted)
            {
                if (tick % 50 != 0 || operations == null || (!stalled && operations.InFlight)) return;
                // Compare fractions of the original fleet HP without rounding. See Docs/Decisions/Duel.md.
                long blue = 0, red = 0;
                for (int i = 0; i < Count; i++)
                {
                    if (view[i].hullHp <= 0) continue;
                    bool ally = Team(i) == 0;
                    if (!stalled && operations.CanHurtShips(i, ally ? rules.red.armor : rules.blue.armor)) return;
                    if (ally) blue += view[i].hullHp; else red += view[i].hullHp;
                }
                score = blue * rules.red.hull * (Count - Side) - red * rules.blue.hull * Side;
            }
            Result = score > 0 ? "VICTORY" : score < 0 ? "DEFEAT" : "DRAW";
            Summary = Result + (stalled ? "  /  STALEMATE" : exhausted ? "  /  AMMO DEPLETED" : "") + "  /  SEED " + seed;
            Debug.Log($"Skirmish {Summary} at tick {tick}");
            for (int i = 0; i < Count; i++)
                foreach (var group in control[i].Groups) group.IsFiringEnabled = false;
        }
    }
}
