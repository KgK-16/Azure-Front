using System;
using UnityEngine;

namespace AzureFront.Audio
{
    // One presentation timeline per client. Source timestamps are seconds, never packet arrival times.
    public sealed class AudioTimeline : IDisposable
    {
        struct Shot
        {
            public WeaponCue cue;
            public Vector3 point;
            public float distance;
            public double time;
        }

        sealed class Series
        {
            internal long key, sequence;
            internal WeaponCue cue;
            internal Vector3 point;
            internal double onset, deadline, delay, nextCheck, retry;
            internal BurstState state;
            internal int body, drive, attack;
            internal bool ready, allowAttack;
            internal float obstruction;
        }

        readonly System.Collections.Generic.Dictionary<long,Series> latest = new(512);
        struct Release { internal int brake, tail; }
        readonly System.Collections.Generic.Dictionary<long,Release> releases = new(512);
        readonly Shot[] shots = new Shot[2048];
        readonly Series[] bursts = new Series[2048];
        readonly VoicePool pool;
        public Flight.FlightMix Flight { get; private set; }
        public Flight.FlightMix EnableFlight() => Flight ??= new Flight.FlightMix(pool);
        readonly MatchAudio bank;
        int pending, count;
        long sequence;
        bool initialized;
        public int Rejected, Late, Inputs, Virtual;
        public int Missing => bank.MissingCount;
        public int Voices => pool.Count;
        public int Starts => pool.Started;
        public int Drops => pool.Drops;
        public int Steals => pool.Steals;
        public int Tails => pool.Tails;
        public int Peak => pool.Peak;
        public int Active => count;
        public int Pending => pending;
        public const double Horizon = .055;
        public const float Radius = 6000;
        public static double Travel(float meters) => meters / 343.0;

        public AudioTimeline(MatchAudio bank, int voices = 64)
        {
            this.bank = bank;
            if (voices < 8 || voices > 255) throw new ArgumentOutOfRangeException(nameof(voices));
            pool = new VoicePool(bank,voices);
            for (int i = 0; i < bursts.Length; i++) bursts[i] = new Series();
        }

        public void Fire(WeaponCue cue,long mount,Vector3 position,Vector3 listener,double time,
            double gap,bool allowAttack = true)
        {
            Inputs++;
            if (!cue) return;
            float square = (position-listener).sqrMagnitude;
            if (cue.mode == FireMode.Shot)
            {
                if (square > Radius*Radius || pending == shots.Length) { Rejected++; return; }
                float d = Mathf.Sqrt(square);
                double arrival = time + Travel(d);
                // Descending order keeps the nearest arrival at the end.
                int j = pending++;
                while (j > 0 && shots[j-1].time < arrival) { shots[j] = shots[j-1]; j--; }
                shots[j] = new Shot { cue = cue, point = position, distance = d, time = arrival };
                return;
            }
            if (latest.TryGetValue(mount,out var old) && old.cue == cue && time <= old.deadline + 1e-6)
            {
                old.deadline = Math.Max(old.deadline,time+gap);
                old.point = position;
                return;
            }
            if (count == bursts.Length) { Rejected++; return; }
            var b = bursts[count++];
            latest[mount] = b;
            b.key = mount;
            b.sequence = ++sequence;
            b.point = position;
            b.cue = cue;
            b.deadline = time+gap;
            b.delay = square > Radius*Radius ? 0 : Travel(Mathf.Sqrt(square));
            b.onset = time + b.delay;
            b.allowAttack = allowAttack && square <= Radius*Radius;
            b.ready = false;
            b.state = default;
            b.body = b.drive = b.attack = 0;
            b.retry = b.nextCheck = 0;
            b.obstruction = 1;
        }

        static float Occlusion(Vector3 listener,Vector3 point)
        {
            var delta = point-listener;
            float d = delta.magnitude;
            return d > 5 && Physics.Raycast(listener,delta/d,d-2,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) ? .55f : 1;
        }

        public void Tick(double now,Vector3 ear,double dsp)
        {
            if (!initialized && Application.isPlaying) { bank.Apply(); initialized = true; }
            pool.Reap(dsp);
            while (pending > 0 && shots[pending-1].time <= now+Horizon)
            {
                var s = shots[--pending];
                shots[pending] = default;
                if (s.time < now) Late++;
                double at = dsp + Math.Max(.012,s.time-now);
                float factor = Occlusion(ear,s.point);
                if (pool.Play(s.cue,LayerRole.Main,s.point,s.distance,factor,at,95) == 0) continue;
                pool.Play(s.cue,LayerRole.Reflections,s.point,s.distance,factor,at,55);
                if (s.distance < 500) pool.Play(s.cue,LayerRole.Mechanism,s.point,s.distance,factor,at,18);
            }
            Virtual = 0;
            for (int i = 0; i < count;)
            {
                var b = bursts[i];
                if (b.onset > now+Horizon) { i++; continue; }
                double stop = b.deadline + b.delay;
                if (stop <= now)
                {
                    if (b.ready) End(b,ear,dsp,stop);
                    if (latest.TryGetValue(b.key,out var current) && current == b) latest.Remove(b.key);
                    bursts[i] = bursts[--count];
                    bursts[count] = b;
                    b.cue = null;
                    continue;
                }
                Update(b,ear,now,dsp,stop);
                if (!b.state.HasBody) Virtual++;
                i++;
            }
        }

        void Update(Series b,Vector3 ear,double now,double dsp,double stop)
        {
            bool first = !b.ready;
            double offset = Math.Max(.012,b.onset-now);
            double at = dsp+offset;
            float sq = (ear-b.point).sqrMagnitude;
            bool audible = sq <= Radius*Radius;
            bool near = sq < (b.state.HasDrive ? 490*490 : 425*425);
            if (first)
            {
                b.ready = true;
                b.state.Begin(b.sequence,b.onset,stop,false,false,false);
                if (releases.TryGetValue(b.key,out var old))
                {
                    pool.Fade(old.brake,dsp);
                    pool.Fade(old.tail,dsp,.35f);
                }
            }
            if (!audible)
            {
                pool.Fade(b.body,dsp);
                pool.Fade(b.attack,dsp);
                pool.Fade(b.drive,dsp);
                b.state.Grant(false,false);
                return;
            }
            float d = Mathf.Sqrt(sq);
            if (now >= b.nextCheck)
            {
                b.obstruction = Occlusion(ear,b.point);
                b.nextCheck = now + (d < 500 ? .1 : .35);
            }
            bool body = pool.Get(b.body) != null;
            if (!body && !first && now < b.retry) return;
            int phase = b.state.PhaseSample(now+offset,48000,192000);
            if (!body)
            {
                b.body = pool.Play(b.cue,LayerRole.Body,b.point,d,b.obstruction,at,d < 500 ? 90 : 75,phase);
                body = b.body != 0;
                if (!body) b.retry = now + .05 + (b.key & 7) * .006;
                if (body && first && b.allowAttack && now-b.onset < .08)
                    b.attack = pool.Play(b.cue,LayerRole.Attack,b.point,d,b.obstruction,at,65);
            }
            if (!near || !body) pool.Fade(b.drive,dsp);
            else if (pool.Get(b.drive) == null && pool.ExtraRoom)
                b.drive = pool.Play(b.cue,LayerRole.Drive,b.point,d,b.obstruction,at,25,phase);
            bool drive = pool.Get(b.drive) != null;
            if (body != b.state.HasBody || drive != b.state.HasDrive) b.state.Grant(body,drive);
            pool.Move(b.body,b.point,d,b.obstruction);
            pool.Move(b.drive,b.point,d,b.obstruction);
            pool.Move(b.attack,b.point,d,b.obstruction);
        }

        void End(Series b,Vector3 ear,double dsp,double stop)
        {
            float d = (ear-b.point).magnitude;
            var change = b.state.End(b.sequence,d <= Radius && pool.Get(b.body) != null);
            pool.Fade(b.body,dsp);
            pool.Fade(b.drive,dsp);
            pool.Fade(b.attack,dsp);
            if ((change & BurstChange.Tail) == 0) return;
            releases.TryGetValue(b.key,out var old);
            pool.Fade(old.tail,dsp);
            pool.Fade(old.brake,dsp);
            float t = (float)(stop-b.onset);
            double at = dsp+.012;
            old.tail = pool.Play(b.cue,LayerRole.Tail,b.point,d,b.obstruction,at,55,0,Mathf.Min(1,.46f+1.52f*t));
            old.brake = (change & BurstChange.Brake) != 0 && d < 500 ?
                pool.Play(b.cue,LayerRole.Brake,b.point,d,b.obstruction,at,20,0,Mathf.Min(1,.49f+1.88f*t)) : 0;
            releases[b.key] = old;
        }

        // Warnings use the protected reserve and never inherit world attenuation.
        public int Centered(WeaponCue cue,bool voice)
        {
            if (!cue) return 0;
            return pool.Play(cue,LayerRole.Main,Vector3.zero,0,1,AudioSettings.dspTime+.012,
                120,centered:voice ? bank.voice : bank.alerts);
        }

        public void Silence(int token) => pool.Fade(token,AudioSettings.dspTime);

        public void Reset()
        {
            Flight?.Reset();
            pool.Reap(double.PositiveInfinity);
            Array.Clear(shots,0,pending);
            for (int i=0; i<count; i++) bursts[i].cue = null;
            count = pending = Virtual = 0;
            releases.Clear();
            latest.Clear();
        }
        public void Dispose() { Reset(); pool.Dispose(); }
    }
}
