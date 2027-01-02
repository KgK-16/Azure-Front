using AzureFront.Flight;
using AzureFront.Sensors;
using UnityEngine;

namespace AzureFront.Combat
{
    internal sealed class Flare
    {
        public PhysicsPoint point;
        public float heat;
        public int owner, serial;
        public void Step()
        {
            heat = Mathf.Max(0, heat - FireRange.Dt);
            point.velocity *= .97f;
            point.velocity.y -= 9.81f * FireRange.Dt;
            point.position += point.velocity * FireRange.Dt;
        }
    }

    // One immutable designation. Losing the link never grants a replacement target.
    internal sealed class Guidance
    {
        readonly DetectionManager sensors;
        readonly Track contact;
        readonly Flare[] flares;
        readonly ITerrain terrain;
        readonly int source;
        public readonly StoreSpec spec;
        public int Target => contact?.Slot ?? -1;
        public bool Decoyed { get; private set; }
        public bool Tracking { get; private set; }
        public bool Lost { get; private set; }
        Vector3 known, motion;
        bool first = true, hasPrediction;
        internal Vector3 AimPoint { get; private set; }
        int stale;
        Flare diverted;
        int divertSerial;
        // IR alone needs per-flare continuity. Each owner has a fixed pool of eight slots.
        struct Challenge { public int serial; public float score; }
        readonly Challenge[] challenges;
        float confidence;
        readonly BattleTuning tuning = BattleTuning.Current;

        public Guidance(StoreSpec spec, int source, Track contact, DetectionManager sensors,
            Flare[] flares, ITerrain terrain)
        {
            this.spec = spec; this.source = source; this.contact = contact;
            if (spec.seeker == Seeker.IR) challenges = new Challenge[flares.Length];
            this.sensors = sensors; this.flares = flares; this.terrain = terrain;
            // A launch cue lets a vertical cell turn into view. It never grants a lock.
            if (contact != null)
            {
                known = contact.Position;
                if (contact.IsDetected) motion = contact.Velocity;
            }
        }

        // Refresh the launch cue only from a visible team track.
        internal Vector3 DepartureCue(OrdnanceFlight round, float seconds)
        {
            if (contact != null && contact.IsAlive && contact.IsDetected)
            {
                known = contact.Position;
                motion = contact.Velocity;
            }
            return round.Preview(known + motion * seconds, motion);
        }

        bool Visible(Vector3 p, Vector3 forward, Vector3 delta, float reach)
        {
            float sq = delta.sqrMagnitude;
            float dot = Vector3.Dot(forward, delta);
            if (reach <= 0 || sq > reach * reach || dot < 0 || dot * dot < spec.coneCos * spec.coneCos * sq)
                return false;
            return terrain == null || sq < .01f || !terrain.Raycast(new Ray(p, delta), out _, Mathf.Sqrt(sq));
        }

        bool Observe(Vector3 p, Vector3 forward)
        {
            ref var unit = ref sensors.units[Target];
            float reach = spec.range;
            switch (spec.seeker)
            {
                case Seeker.AR:
                    // The missile owns this radar. Team visibility is irrelevant after release.
                    reach *= unit.Signature * Mathf.Clamp01(unit.ecm);
                    break;
                case Seeker.SAR:
                    if (!sensors.Paints(source, Target)) return false;
                    break;
                case Seeker.IR: reach *= unit.heat; break;
                case Seeker.AAR: if (!unit.radiating) return false; break;
                case Seeker.Optical: reach *= unit.Optical; break;
                default: return false;
            }
            Vector3 delta = unit.position - p;
            if (!Visible(p, forward, delta, reach)) return false;
            if (spec.seeker == Seeker.IR)
            {
                // A sustained challenger must win the focus contest. Never inherit a recycled flare's progress.
                float strongest = 0;
                Flare winner = null;
                Vector3 bearing = delta.normalized;
                for (int i = 0; i < flares.Length; i++)
                {
                    var flare = flares[i];
                    ref var c = ref challenges[i];
                    if (c.serial != flare.serial) c = new Challenge { serial = flare.serial };
                    if (flare.owner != Target || flare.heat <= unit.heat) { c.score = 0; continue; }
                    Vector3 offset = flare.point.position - p;
                    float overlap = Mathf.InverseLerp(.96f, 1, Vector3.Dot(offset.normalized, bearing));
                    if (overlap <= 0 || !Visible(p, forward, offset, spec.range)) { c.score = 0; continue; }
                    c.score += (flare.heat * overlap - unit.heat) * FireRange.Dt;
                    c.score = Mathf.Max(0, c.score);
                    if (c.score <= strongest) continue;
                    strongest = c.score;
                    winner = flare;
                }
                if (winner != null && strongest >= spec.focus + confidence)
                {
                    diverted = winner;
                    divertSerial = winner.serial;
                    Decoyed = true;
                    return false;
                }
                // A settled track has more inertia. Competing signals interrupt the buildup.
                if (winner == null) confidence = Mathf.MoveTowards(confidence, spec.focus, unit.heat * FireRange.Dt);
            }
            known = unit.position;
            return true;
        }

        public bool Sample(OrdnanceFlight round, out Vector3 aim)
        {
            Vector3 p = round.Position, forward = round.shape ? round.shape.transform.forward : round.target.signature.forward;
            aim = AimPoint;
            bool continuous = Tracking, launch = first;
            first = false;
            Vector3 previous = known;
            Tracking = false;
            if (Lost || contact == null || !contact.IsAlive || !sensors.units[Target].alive ||
               spec.seeker == Seeker.None)
            {
                Lost = true;
                round.target.signature.radiating = false;
                return false;
            }

            bool returning = Decoyed;
            if (returning)
            {
                if (diverted.serial == divertSerial && diverted.heat > 0 &&
                   Visible(p, forward, diverted.point.position - p, spec.range))
                {
                    aim = AimPoint = round.Preview(diverted.point.position, diverted.point.velocity);
                    return true;
                }
                // Retry only the original designation. Its last position is stale after diversion.
                Decoyed = false;
            }
            Tracking = Observe(p, forward);
            if (!Tracking && challenges != null && (continuous || Decoyed))
            {
                confidence = 0;
                System.Array.Clear(challenges, 0, challenges.Length);
            }
            if (Decoyed)
            {
                aim = AimPoint = round.Preview(diverted.point.position, diverted.point.velocity);
                return true;
            }
            if (!Tracking)
            {
                // Freeze the predicted point, never the object's last visible position.
                if (returning || ++stale > tuning.memoryTicks)
                {
                    Lost = true;
                    round.target.signature.radiating = false;
                    return false;
                }
                if (launch)
                {
                    aim = AimPoint = round.Preview(known, motion);
                    hasPrediction = true;
                }
                return hasPrediction;
            }

            stale = 0;
            if (spec.path == PathMode.Glide)
            {
                aim = known;
                float remaining = (known - p).magnitude;
                if (remaining > tuning.terminalRange) aim.y = Mathf.Max(aim.y, p.y - remaining * tuning.glideSlope);
                AimPoint = aim;
                hasPrediction = true;
                return true;
            }
            // A new observation after a gap needs a second sample before steering resumes.
            if (continuous) motion = (known - previous) / FireRange.Dt;
            else if (!launch)
            {
                hasPrediction = false;
                return false;
            }
            hasPrediction = true;
            aim = AimPoint = round.Preview(known, motion);
            return true;
        }

        // Preserve the launch turn and reacquisition behavior until range is decreasing.
        internal bool Navigation(int age, Vector3 p, Vector3 velocity, float cap, out Vector3 lateral)
        {
            lateral = default;
            if (age < tuning.turnTicks || !Tracking || Decoyed || spec.path == PathMode.Glide) return false;
            var r = known - p;
            var relative = motion - velocity;
            float closing = -Vector3.Dot(r, relative) / Mathf.Max(1, r.magnitude);
            if (closing <= tuning.closingThreshold) return false;
            var omega = Vector3.Cross(r, relative) / Mathf.Max(1, r.sqrMagnitude);
            lateral = Vector3.ClampMagnitude(tuning.navigationGain * closing * Vector3.Cross(omega, r.normalized), cap);
            return true;
        }

        public bool Proximity(Vector3 from, Vector3 to, out Vector3 at)
        {
            at = to;
            if (!Tracking || spec.radius <= 0) return false;
            // Closest point on the relative sweep, including the observed target motion.
            Vector3 relative = to - from - motion * FireRange.Dt;
            float fraction = Mathf.Clamp01(Vector3.Dot(known - from, relative) / Mathf.Max(.001f, relative.sqrMagnitude));
            at = Vector3.Lerp(from, to, fraction);
            return (known - from - relative * fraction).sqrMagnitude <= spec.radius * spec.radius;
        }
    }
}
