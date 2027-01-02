using System;

namespace AzureFront.Audio
{
    // One retained value per mount and match epoch. No Unity references or allocations.
    // Supply monotonically ordered sequence numbers, unwrapped before calling.
    // Times use the same presentation clock, after any propagation offset.
    [Flags]
    public enum BurstChange
    {
        None = 0, Attack = 1, BodyOn = 2, DriveOn = 4,
        DriveOff = 8, BodyOff = 16, Brake = 32, Tail = 64
    }

    public struct BurstState
    {
        private bool seen;
        private long sequence;
        private double start;
        private double deadline;
        public bool Active { get; private set; }
        public bool HasBody { get; private set; }
        public bool HasDrive { get; private set; }
        public long Sequence => sequence;
        public double StartedAt => start;

        // Call on a real onset, or a confirmed ongoing burst in a later snapshot.
        // Set allowAttack=false on late join, recovery, seek or late delivery.
        // validUntil is a fail-safe expiry, not a timer for each projectile.
        public BurstChange Begin(long id, double startedAt, double validUntil,
            bool allowAttack, bool grantBody, bool grantDrive)
        {
            if (seen && id < sequence) return BurstChange.None;
            if (seen && id == sequence)
            {
                if (Active)
                {
                    deadline = Math.Max(deadline, validUntil);
                    return Grant(grantBody, grantDrive);
                }
                return BurstChange.None; // no resurrection after Stop or expiry
            }

            // If a stop was lost, release old loops without fabricating a tail.
            var result = Grant(false, false);
            seen = true;
            sequence = id;
            start = startedAt;
            deadline = validUntil;
            Active = true;
            result |= Grant(grantBody, grantDrive);
            if (allowAttack && HasBody) result |= BurstChange.Attack;
            return result;
        }

        // Re-evaluate only on a change of distance tier or voice budget.
        // A virtual burst remains active without owning an AudioSource.
        public BurstChange Grant(bool body, bool drive)
        {
            body &= Active;
            drive &= body;
            BurstChange result = BurstChange.None;
            if (HasBody != body) result |= body ? BurstChange.BodyOn : BurstChange.BodyOff;
            if (HasDrive != drive) result |= drive ? BurstChange.DriveOn : BurstChange.DriveOff;
            HasBody = body;
            HasDrive = drive;
            return result;
        }

        // A stop received before its start is a tombstone. Order events by presentation
        // time first. A late stop for a previous sequence never closes a newer burst.
        public BurstChange End(long id, bool playRelease)
        {
            if (seen && id < sequence) return BurstChange.None;
            BurstChange result = BurstChange.None;
            if (Active && id == sequence && playRelease)
            {
                if (HasBody) result |= BurstChange.Tail;
                if (HasDrive) result |= BurstChange.Brake;
            }
            result |= Grant(false, false);
            seen = true;
            sequence = id;
            Active = false;
            return result;
        }

        public BurstChange Expire(double now)
        {
            return Active && now >= deadline ? End(sequence, false) : BurstChange.None;
        }

        // Use the common logical onset for both 4 s loops. Pitch is 1.
        public int PhaseSample(double now, int frequency, int samples)
        {
            if (!Active || samples <= 0 || frequency <= 0) return 0;
            return (int)(Math.Floor(Math.Max(0.0, now - start) * frequency) % samples);
        }
    }
}
