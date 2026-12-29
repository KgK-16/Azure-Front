using UnityEngine;
using AzureFront.Flight;
using AzureFront.Match;

namespace AzureFront.AI
{
    internal sealed class SpearPilot
    {
        readonly int id, team;
        int attacker = -1, evadeUntil, forced = -1;
        public int Target { get; private set; } = -1;
        bool holding;
        public bool Moving { get; private set; }
        public Vector3 Destination { get; private set; }
        public Vector3 Steering { get; private set; }
        public Vector3 Goal { get; private set; }
        public bool HasRoute { get; private set; }

        readonly FleetRules fleet;
        readonly BattleTuning tuning = BattleTuning.Current;
        readonly float standoff, phaseOffset, evasion, withdraw;
        readonly int decisionOffset;
        enum Tactic { Press, Evade, Refit }
        Tactic tactic;
        bool refit, planRoute;
        internal float band;
        internal Vector3 rally;
        readonly System.Collections.Generic.List<Vector3> turns = new();
        Vector3 servicePoint;
        int serviceStart = -1;

        public SpearPilot(int id, int team, FleetRules fleet, System.Random random)
        {
            this.id = id; this.team = team; this.fleet = fleet;
            float Vary() => .85f + .3f * (float)random.NextDouble();
            standoff = fleet.standoff * Vary();
            phaseOffset = 2 * Mathf.PI * (float)random.NextDouble();
            evasion = Vary();
            withdraw = tuning.withdrawAt * Vary();
            decisionOffset = random.Next(fleet.reaction);
        }

        internal bool DecisionDue(int tick) => !ready || (tick + decisionOffset) % fleet.reaction == 0;

        internal void UpdateService(in FlightState ship, FjordDuel battle, int tick)
        {
            var ops = battle.operations;
            if (ops == null) return;
            if (!refit)
            {
                float ammo = ops.MainFraction(id);
                float hull = ship.hullHp / (float)fleet.hull;
                float retreat = ammo <= withdraw ? 1 : ammo < .6f ? Mathf.Max(0, 1 - hull * 1.6f) : 0;
                float evade = Evading(tick) ? fleet.evasion * .01f : 0;
                float press = ammo * hull * (Target >= 0 && (battle.detection.Contact(team, Target).Position - ship.position).sqrMagnitude < standoff * standoff ? .4f : 1);
                if (ammo <= withdraw || retreat > Mathf.Max(evade, press) + tuning.switchMargin) tactic = Tactic.Refit;
                else if (evade > press + tuning.switchMargin) tactic = Tactic.Evade;
                else if (evade <= 0 || press > evade + tuning.switchMargin) tactic = Tactic.Press;
                if (tactic != Tactic.Refit) return;
                servicePoint = battle.RefitPoint(id, ship.position);
                refit = planRoute = true;
                holding = ready = false;
            }
            Vector3 offset = ship.position - servicePoint;
            if (offset.x * offset.x + offset.z * offset.z > 200 * 200 || ship.velocity.sqrMagnitude > 8 * 8)
                serviceStart = -1;
            else if (serviceStart < 0) serviceStart = tick;
            else if (tick - serviceStart >= tuning.serviceSeconds * SimulationTime.Frequency)
            {
                ops.Rearm(id);
                tactic = Tactic.Press;
                serviceStart = -1;
                refit = holding = ready = false;
                turns.Clear();
                planRoute = Moving;
            }
        }
        public void Move(Vector3 point) { Destination = point; Moving = true; if (!refit) { planRoute = true; holding = false; } }
        public void Attack(int enemy) => forced = enemy;
        internal bool Evading(int tick) => tick < evadeUntil;
        public void UnderFire(int source, int tick, int duration)
        {
            attacker = source;
            evadeUntil = Mathf.Max(evadeUntil, tick + duration);
        }

        internal int Choose(Vector3 origin, FjordDuel battle, int tick, bool planning = false)
        {
            var sensors = battle.detection;
            if (forced >= 0 && !sensors.Contact(team, forced).IsAlive) forced = -1;
            if (forced >= 0) return forced;
            if (fleet.priority == TargetPriority.Attacker && tick < evadeUntil && attacker >= 0 && sensors.Contact(team, attacker).IsDetected) return attacker;
            int assigned = battle.Assignment(id);
            if (!planning && assigned >= 0 && sensors.Contact(team, assigned).IsDetected) return assigned;
            int nearest = -1;
            float best = float.NegativeInfinity;
            for (int i = team == 0 ? battle.Side : 0; i < (team == 0 ? battle.Count : battle.Side); i++)
            {
                var track = sensors.Contact(team, i);
                if (!track.IsDetected) continue;
                float sq = (track.Position - origin).sqrMagnitude;
                float danger = FireAssessment.Threat(track, origin, attacker == i && tick < evadeUntil);
                float score = FireAssessment.Priority(sq, danger, battle.Committed(id, i));
                if (i == Target) score *= tuning.retention;
                if (score > best) { best = score; nearest = i; }
            }
            return nearest;
        }

        float desiredHeading, desiredAltitude, desiredPower;
        bool ready;

        public void Steer(in FlightState ship, ref PilotCommand command)
        {
            command.ReleaseAxes();
            command.freeLook = true;
            if (!ready) return;
            float turn = Mathf.DeltaAngle(ship.heading, desiredHeading);
            command.yaw = turn > 1 ? 1 : turn < -1 ? -1 : 0;
            // A small residual thrust can keep a returning hull above the service speed.
            command.throttle = desiredPower <= 0 && ship.throttle > 0 ? -1 :
                ship.throttle < desiredPower - .02f ? 1 : ship.throttle > desiredPower + .02f ? -1 : 0;
            command.climb = ship.altitude < desiredAltitude - 1 ? 1 : ship.altitude > desiredAltitude + 1 ? -1 : 0;
        }

        public void Think(in FlightState ship, FjordDuel battle, int tick, float climbRate)
        {
            var weapons = battle.control[id];
            Target = Choose(ship.position, battle, tick);
            var track = Target >= 0 ? battle.detection.Contact(team, Target) : null;
            bool live = track != null && track.IsDetected && serviceStart < 0;
            for (int g = 0; g < 2; g++)
            {
                if (g == 1 && battle.operations?.Threat(id) != null) continue;
                if (live && weapons.Groups[g].Target != track)
                {
                    weapons.Select(g);
                    weapons.Lock(track);
                }
                weapons.Groups[g].IsFiringEnabled = live;
            }

            Vector3 position = ship.position;
            bool dodge = tactic == Tactic.Evade && !refit;
            bool navigating = refit || Moving;
            Vector3 goal = refit ? servicePoint : Moving ? Destination : live ? track.Position : rally;
            if (planRoute)
            {
                battle.routes?.Plan(battle, team, position, goal, turns);
                planRoute = false;
            }
            Vector3 waypoint = goal;
            while (turns.Count > 0)
            {
                var turn = turns[turns.Count - 1];
                turn.y = position.y;
                if ((turn - position).sqrMagnitude > 420 * 420) { waypoint = turn; break; }
                turns.RemoveAt(turns.Count - 1);
            }
            Vector3 delta = waypoint - position;
            delta.y = 0;
            float sq = delta.sqrMagnitude;
            float distance = Mathf.Sqrt(sq);
            Vector3 axis = distance > 1 ? delta / distance : ship.rotation * Vector3.forward;
            float speed = new Vector2(ship.velocity.x, ship.velocity.z).magnitude;
            bool intermediate = turns.Count > 0;
            float remaining = intermediate ? Mathf.Max(1800, distance) : navigating ? distance : Mathf.Max(0, distance - (live ? standoff : 0));
            // Start braking before arrival. The S-70 coasts for a long time at idle.
            float throttle = Mathf.Clamp01((remaining - 10 * speed) / 1800);
            if (navigating && !intermediate && distance < 120) holding = true;
            if (distance > (refit ? 190 : 260)) holding = false;
            if (holding) throttle = 0;
            float altitude = navigating ? goal.y : battle.spawn[id].y + band;
            float heading = Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg;
            if (dodge && (!Moving || remaining > 400))
            {
                float phase = tick * (tuning.evasionRate + tuning.evasionSpread * id) + phaseOffset;
                float wave = Mathf.Sin(phase);
                float blend = Mathf.Clamp01(remaining / 1600);
                if (!Moving) blend = 1;
                blend *= fleet.evasion * .01f * evasion;
                heading += blend * (wave * 36 + Mathf.Clamp(wave * 4, -1, 1) * 18);
                throttle = Mathf.Max(throttle, .82f * blend);
                if (!Moving) altitude = battle.spawn[id].y + band + 95 * blend * Mathf.Sin(phase * .72f);
            }
            var inbound = battle.operations?.Threat(id);
            if (!holding && !refit && inbound != null)
            {
                var bearing = Quaternion.Inverse(ship.rotation) * (inbound.Position - position);
                float azimuth = Mathf.Atan2(bearing.x, bearing.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(azimuth) < 20 && bearing.y < bearing.magnitude * .23f)
                    heading = ship.heading + (azimuth >= 0 ? -tuning.clearanceTurn : tuning.clearanceTurn);
            }
            // Turn broadside to use lateral resistance on final approach.
            if (navigating && !intermediate && speed > 9 && distance < speed * 10)
            {
                heading = Mathf.Atan2(ship.velocity.x, ship.velocity.z) * Mathf.Rad2Deg + 80;
                throttle = 0;
            }
            else if (holding) heading = ship.heading;
            if (Mathf.Abs(Mathf.DeltaAngle(ship.heading, heading)) > 65) throttle = 0;
            Vector3 course = Quaternion.Euler(0, heading, 0) * Vector3.forward;
            float safe = tuning.clearance + Mathf.Max(battle.RoutePeak(position, position + ship.velocity * 12),
                battle.RoutePeak(position, position + course * Mathf.Min(distance, 1100)));
            // Reserve the first 12 s for response lag. Start climbing before a distant ridge
            // enters the braking window, without forcing a climb to every distant summit.
            if (speed > 1)
            {
                for (int seconds = 12; seconds < 60; seconds += 12)
                {
                    var from = position + ship.velocity * seconds;
                    var to = from + ship.velocity * 12;
                    float required = tuning.clearance + battle.RoutePeak(from, to) - climbRate * (seconds - 12);
                    safe = Mathf.Max(safe, required);
                }
            }
            // Predict the closest pass. Never trade terrain clearance for separation.
            float lower = safe, upper = float.PositiveInfinity;
            for (int j = team == 0 ? 0 : battle.Side; j < (team == 0 ? battle.Side : battle.Count); j++)
            {
                ref var mate = ref battle.detection.units[j];
                if (j == id || !mate.alive) continue;
                Vector3 gap = mate.position - position, drift = mate.velocity - ship.velocity;
                float when = Mathf.Clamp(-Vector3.Dot(gap, drift) / Mathf.Max(1, drift.sqrMagnitude), 0, 40);
                Vector3 miss = gap + drift * when;
                if (miss.x * miss.x + miss.z * miss.z > 300 * 300 || Mathf.Abs(miss.y) > 90) continue;
                bool above = Mathf.Abs(gap.y) > 5 ? gap.y < 0 : id > j;
                if (above || (j == 0 && mate.position.y - 110 < safe))
                    lower = Mathf.Max(lower, mate.position.y + 110);
                else upper = Mathf.Min(upper, mate.position.y - 110);
            }
            altitude = Mathf.Clamp(altitude, lower, Mathf.Max(lower, upper));
            if (ship.position.y < safe - 1) throttle = 0;
            desiredAltitude = altitude = Mathf.Max(altitude, safe);
            desiredHeading = heading;
            desiredPower = throttle;
            ready = true;
            HasRoute = navigating || (live && (remaining > 100 || dodge));
            Goal = navigating ? goal : position + axis * remaining;
            if (!navigating) Goal = new Vector3(Goal.x, altitude, Goal.z);
            if (!Moving && dodge && remaining < 500) Goal = position + course * 1250;
            Steering = position + course * Mathf.Min(1800, (Goal - position).magnitude * .5f);
        }
    }
}
