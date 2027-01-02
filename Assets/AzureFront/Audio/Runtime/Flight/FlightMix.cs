using System;
using UnityEngine;

namespace AzureFront.Audio.Flight
{
    // One slot per presentation identity. Only the nearest engines lease real voices.
    public sealed class FlightMix
    {
        struct Source
        {
            public FlightCue cue;
            public int generation, serial, loop, start, stop, pass;
            public bool seen, powered, running, selected, locked, coast, crossed, burned;
            public Vector3 point, previous, axis, velocity, cameraRight;
            public double phase, edge, onset, release, retry, closest;
            public float power, distance, aspect, low, high, gain, pitch, gate, releaseGain;
        }

        struct Edge
        {
            public int index, serial;
            public bool on;
            public double time;
            public Vector3 point;
            public AudioClip clip;
            public float gain;
        }

        readonly VoicePool pool;
        readonly Source[] sources = new Source[1024];
        readonly Edge[] pending = new Edge[2048];
        readonly int[] nearest = new int[24];
        int queued, serial, limit, frame;
        double last = -1;
        Vector3 oldEar, oldRight;
        bool cameraCut = true;
        public int Loops, Virtual, Lost, Late, Passes, Rejected, Accepted, Duplicates;
        public int Pending => queued;
        public double FirstArrival => queued > 0 ? pending[0].time : -1;
        internal FlightMix(VoicePool pool) => this.pool = pool;

        public void Cut() => cameraCut = true;
        public void Reset()
        {
            Array.Clear(sources,0,limit);
            Array.Clear(pending,0,queued);
            limit = queued = Loops = Virtual = 0;
            last = -1;
            Cut();
        }

        void Remove(ref Source s,double dsp)
        {
            pool.Fade(s.loop,dsp);
            pool.Fade(s.pass,dsp);
            s = default;
            Lost++;
        }

        public void Submit(int index,int generation,FlightCue cue,Vector3 position,Vector3 axis,
            Vector3 velocity,float power,bool on,double now,Vector3 ear,bool restore = false)
        {
            if (!cue || (uint)index >= sources.Length) { Rejected++; return; }
            limit = Math.Max(limit,index+1);
            ref Source s = ref sources[index];
            if (s.cue && (s.generation != generation || s.cue != cue)) Remove(ref s,AudioSettings.dspTime);
            bool fresh = !s.cue;
            if (fresh)
            {
                s = new Source { cue=cue, generation=generation, serial=++serial, previous=position,
                    phase=(index*.381966+serial*.117)%1, pitch=1, gate=1, low=72, high=5350, edge=-1 };
                s.running = s.powered = on && restore;
                s.onset = now-1;
            }
            if (s.seen) Duplicates++;
            s.seen = true;
            s.point = position;
            s.axis = axis;
            s.velocity = velocity;
            s.power = Mathf.Clamp(power,.15f,1);
            if (on == s.powered) return;
            s.burned = !on;
            s.powered = on;
            float distance = Vector3.Distance(position,ear);
            bool audible = distance <= AudioTimeline.Radius && cue.kind != FlightKind.Jet;
            double at = Math.Max(s.edge, now + (audible ? AudioTimeline.Travel(distance) : 0));
            s.edge = at;
            if (queued == pending.Length)
            {
                Rejected++;
                // Invalidate queued commands even on overload.
                s.serial = ++serial;
                s.running = on;
                s.onset = now;
                s.release = now;
                return;
            }
            int i = queued++;
            while (i > 0 && pending[i-1].time > at) { pending[i] = pending[i-1]; i--; }
            pending[i] = new Edge { index=index, serial=s.serial, on=on, point=position,
                clip=audible ? (on ? cue.start : cue.stop) : null, gain=Attenuate(distance), time=at };
            if (pending[i].clip) Accepted++;
        }

        static float Attenuate(float d) => .8f*Mathf.Pow(Mathf.Min(1,25/Mathf.Max(1,d)),.48f);
        static float Rise(in Source s,double t) => s.cue.riseToSeconds == 0 ? 1 :
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(s.cue.riseFromSeconds,s.cue.riseToSeconds,(float)(t-s.onset)));

        void Dispatch(double now,double dsp)
        {
            int n = 0;
            while (n < queued && pending[n].time <= now)
            {
                var e = pending[n++];
                ref Source s = ref sources[e.index];
                int token = e.clip ? pool.Engine(e.clip,e.point,dsp+.012,e.gain,(int)((now-e.time)*e.clip.frequency)) : 0;
                if (e.clip && token == 0) Rejected++;
                // A detached event retains its emission point but never owns a reused slot.
                if (s.serial != e.serial) continue;
                s.running = e.on;
                if (e.on)
                {
                    pool.Fade(s.stop,dsp);
                    s.start = token;
                    s.onset = e.time;
                    s.release = 0;
                }
                else
                {
                    pool.Fade(s.start,dsp);
                    s.stop = token;
                    s.releaseGain = Rise(s,e.time);
                    s.release = e.time+s.cue.releaseSeconds;
                }
            }
            if (n == 0) return;
            queued -= n;
            Array.Copy(pending,n,pending,0,queued);
            Array.Clear(pending,queued,n);
        }

        public void Tick(double now,double dsp,Vector3 ear,Vector3 right)
        {
            Dispatch(now,dsp);
            float dt = last < 0 ? 0 : Mathf.Max(0,(float)(now-last));
            bool cut = cameraCut || dt > .25f || (ear-oldEar).sqrMagnitude > 10000 || Vector3.Dot(right,oldRight)<.85f;
            Vector3 cameraVelocity = cut || dt < .0001f ? default : (ear-oldEar)/dt;
            int count = 0;
            Virtual = Loops = 0;
            frame++;
            for (int i=0;i<limit;i++)
            {
                ref Source s = ref sources[i];
                if (!s.cue) continue;
                if (!s.seen) { Remove(ref s,dsp); continue; }
                s.seen = s.selected = false;
                if (s.cue.kind==FlightKind.Jet)
                    s.pitch=Mathf.Lerp(s.pitch,.68f+.32f*s.power,1-Mathf.Exp(-dt/.075f));
                if (s.running && s.cue.loop) s.phase = (s.phase + dt*s.pitch/s.cue.loop.length)%1;
                if (cut || (s.point-s.previous).sqrMagnitude > 40000)
                {
                    pool.Fade(s.pass,dsp);
                    s.pass = 0;
                    if (s.locked) s.crossed=true;
                    s.previous = s.point;
                }
                if (!cut && s.distance > 6500 && ((frame+i)&7)!=0) { s.previous=s.point; continue; }
                float sq = (ear-s.point).sqrMagnitude;
                s.distance = Mathf.Sqrt(sq);
                if (sq <= 36000000 && (s.running || s.release>now || s.cue.passes.Length>0))
                {
                    int j = count;
                    while (j>0 && sources[nearest[j-1]].distance > s.distance) j--;
                    if (j < nearest.Length)
                    {
                        count = Math.Min(nearest.Length,count+1);
                        for (int k=count-1;k>j;k--) nearest[k]=nearest[k-1];
                        nearest[j]=i;
                    }
                }
            }
            for (int j=0;j<count;j++)
            {
                ref Source s = ref sources[nearest[j]];
                s.selected = true;
                if (!cut && dt > .0001f && s.cue.passes.Length>0)
                    Pass(ref s,now,dsp,ear,right,cameraVelocity);
                if (s.running || s.release>now) Engine(ref s,now,dsp,ear,dt);
                else { pool.Fade(s.loop,dsp); s.loop=0; }
            }
            for (int i=0;i<limit;i++)
            {
                ref Source s = ref sources[i];
                if (!s.cue) continue;
                if (!s.selected)
                {
                    pool.Fade(s.loop,dsp);
                    pool.Fade(s.pass,dsp);
                    s.loop=s.pass=0;
                    if (s.distance>2500 && Vector3.Dot(s.point-ear,s.velocity-cameraVelocity)>0) s.locked=false;
                }
                s.previous=s.point;
                if (s.loop!=0) Loops++;
                else if (s.running) Virtual++;
            }
            last=now;
            oldEar=ear;
            oldRight=right;
            cameraCut=false;
        }

        void Engine(ref Source s,double now,double dsp,Vector3 ear,float dt)
        {
            var clip=s.cue.loop;
            if (!clip) return;
            bool jet=s.cue.kind==FlightKind.Jet;
            float w=1-Mathf.Exp(-dt/.075f);
            float level=Attenuate(s.distance);
            if (jet)
            {
                if (s.distance>.001f) s.aspect=Mathf.Clamp(Vector3.Dot(s.axis,(ear-s.point)/s.distance),-1,1);
                float u=s.aspect;
                float supersonic=Mathf.InverseLerp(340.28f,360,s.velocity.magnitude);
                float cone=1-.973f*supersonic*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,.82f,u));
                level*=Mathf.Lerp(.98f,u>=0?.89f:1.18f,Mathf.Abs(u))*(.16f+.84f*s.power)*cone;
                s.low=Mathf.Lerp(s.low,Mathf.Lerp(72,u>=0?142:32,Mathf.Abs(u)),w);
                float hi=Mathf.Lerp(5350,u>=0?11000:1480,Mathf.Abs(u));
                s.high=Mathf.Lerp(s.high,Mathf.Max(550,Mathf.Min(hi,16000/(1+s.distance/311))),w);

            }
            else if (s.cue.kind==FlightKind.Ship) level*=.35f+.65f*s.power;
            s.gate=Mathf.Lerp(s.gate,pool.Get(s.pass)==null ? 1 : .08f,w);
            s.gain=jet ? Mathf.Lerp(s.gain,level,w) : level;
            float envelope=s.running ? Rise(s,now) : s.releaseGain*Mathf.SmoothStep(0,1,(float)(s.release-now)/s.cue.releaseSeconds);
            float gain=s.gain*s.gate*envelope;
            var slot=pool.Get(s.loop);
            if (slot==null)
            {
                s.loop=0;
                if (!s.running || now<s.retry) return;
                s.loop=pool.Engine(clip,s.point,dsp+.012,gain,(int)(s.phase*clip.samples),true);
                slot=pool.Get(s.loop);
                if (slot==null) { s.retry=now+.15; Rejected++; return; }
            }
            slot.source.transform.position=s.point;
            slot.source.volume=gain;
            if (!jet) return;
            slot.high.enabled=true;
            slot.high.cutoffFrequency=s.low;
            slot.filter.wet=1;
            slot.filter.cutoff=s.high;
            slot.source.pitch=s.pitch;
        }

        void Pass(ref Source s,double now,double dsp,Vector3 ear,Vector3 right,Vector3 cameraVelocity)
        {
            Vector3 r=s.point-ear, v=s.velocity-cameraVelocity;
            float vv=v.sqrMagnitude, speed=s.velocity.magnitude;
            float t=vv>1 ? -Vector3.Dot(r,v)/vv : -1;
            bool jet=s.cue.kind==FlightKind.Jet;
            bool coast=!jet && !s.powered;
            float side=Vector3.Dot(s.velocity,right);
            if (s.locked)
            {
                if (PassGeometry.ClosestInStep(s.previous,s.point,oldEar,ear,Vector3.up,right,
                    out _,out _,out _,out _,out _)) s.crossed=true;
                if (pool.Get(s.pass)!=null && (Vector3.Dot(s.cameraRight,right)<.86f || coast!=s.coast ||
                    !s.crossed && Math.Abs(now+t-s.closest)>.45))
                {
                    pool.Fade(s.pass,dsp);
                    s.pass=0;
                }
                if (s.distance>(jet?2200:1250) && t<0 && pool.Get(s.pass)==null) s.locked=false;
                return;
            }
            if (speed<70 || vv<3600 || t<=0 || t>6 || Mathf.Abs(side)<speed*.55f ||
                Vector3.Dot(v,right)*side<=0 || coast && !s.burned) return;
            float miss=(r+t*v).magnitude;
            if (miss>(jet?1900:1050) || coast && miss>120) return;
            int index=jet ? speed>340.28f ? 4 : miss>700 ? 3 : miss>150 ? 2 : speed<165 ? 0 : 1
                : coast ? 1 : miss>430 ? 3 : miss>85 ? 2 : 0;
            if (index>=s.cue.passes.Length) return;
            var pass=s.cue.passes[index];
            if (!pass.clip) return;
            double elapsed=pass.anchorSeconds-t-AudioTimeline.Travel(miss);
            if (elapsed<-.015) return;
            s.locked=true;
            s.coast=coast;
            s.crossed=false;
            s.closest=now+t;
            s.cameraRight=right;
            if (elapsed>.08) Late++;
            int sample=Math.Max(0,(int)(elapsed*pass.clip.frequency));
            s.pass=pool.Engine(pass.clip,default,dsp+Math.Max(.012,-elapsed),1,sample,false,true,
                pass.rightToLeft!=(side<0));
            if (s.pass==0) Rejected++;
            else Passes++;
        }
    }
}
