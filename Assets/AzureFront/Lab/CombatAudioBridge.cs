using AzureFront.Audio;
using AzureFront.Combat;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Lab
{
    // One consumer per view. Local, network and tape frames carry the same source tick.
    internal sealed partial class CombatAudioBridge : System.IDisposable
    {
        readonly MatchAudio bank = new();
        readonly AudioTimeline timeline;
        readonly WeaponCue main, rapid, warning;
        int warningToken;
        readonly double gap;
        readonly bool aircraft;
        readonly Vector3[] history = new Vector3[128];
        readonly int[] stamps = new int[128];
        readonly System.Collections.Generic.Dictionary<long,int> lastShot = new(64);
        AudioListener listener;
        int previous = -1;
        double clock;
        bool warned;
        internal int Accepted => timeline.Inputs;
        internal int Duplicates { get; private set; }

        internal CombatAudioBridge(Camera camera,bool aircraft)
        {
            this.aircraft = aircraft;
            SetListener(camera);
            if (aircraft)
            {
                rapid = bank.Prepare("weapons.air.burst");
                warning = bank.Prepare("ui.warning.pull_up");
                gap = 2.5 / 30;
            }
            else
            {
                var layout = GunSet.Current;
                main = bank.Prepare(layout.mainCue);
                rapid = bank.Prepare(layout.defenceCue);
                gap = System.Math.Max(2,2.5 * layout.interval) * FireRange.Dt;
            }
            timeline = new AudioTimeline(bank);
            Reset();
        }

        internal void SetListener(Camera camera)
        {
            if (listener && listener.gameObject != camera.gameObject)
            {
                listener.enabled = false;
                timeline?.Flight?.Cut();
            }
            if (!camera.TryGetComponent(out listener)) listener = camera.gameObject.AddComponent<AudioListener>();
            listener.enabled = true;
            if (!camera.TryGetComponent<OutputGuard>(out _)) camera.gameObject.AddComponent<OutputGuard>();
        }

        internal void Warning(bool active)
        {
            if (active && !warned) warningToken = timeline.Centered(warning,false);
            if (!active && warned) timeline.Silence(warningToken);
            warned = active;
        }

        internal void Reset()
        {
            timeline.Reset();
            ClearFlight();
            warned = false;
            warningToken = 0;
            previous = -1;
            clock = 0;
            lastShot.Clear();
            System.Array.Fill(stamps,-1);
        }

        internal void Update(CombatFrame frame,int step,FlightState[] view,bool guest,bool ended)
        {
            bool discontinuity = step < previous || previous >= 0 && step - previous > 50;
            if (discontinuity) Reset();
            if (step < 0 || !listener) return;
            Vector3 ear = listener.transform.position;
            int k = step & 127;
            stamps[k] = step;
            history[k] = ear;
            double current = step * (double)FireRange.Dt;
            if (previous < 0) clock = current;
            else if (ended) clock += Time.unscaledDeltaTime;
            else if (guest) clock = System.Math.Max(clock,System.Math.Max(current-.06,
                System.Math.Min(current+.1,clock+Time.deltaTime)));
            else clock = current + Mathf.Clamp(Time.time-Time.fixedTime,0,FireRange.Dt);
            PresentFlight(frame,view,step,ear,guest,ended,discontinuity);
            foreach (var e in frame.sounds)
            {
                var item = e.item;
                if (item.kind == BattleEventKind.Launched) continue;
                if (item.kind != BattleEventKind.Fired)
                {
                    bank.Missing(item.kind switch
                    {
                        BattleEventKind.Blast => "effects.blast",
                        _ => "effects.impact"
                    });
                    continue;
                }
                int run = view != null && (uint)item.source < view.Length ? view[item.source].run : 0;
                long key = ((long)run << 32) | ((long)(ushort)item.source << 16) | (ushort)item.module;
                // The current battery emits at most one round per mount per tick.
                if (lastShot.TryGetValue(key,out int last) && last >= e.step) { Duplicates++; continue; }
                lastShot[key] = e.step;
                int index = e.step & 127;
                Vector3 origin = stamps[index] == e.step ? history[index] : ear;
                timeline.Fire(aircraft || item.module == 2 ? rapid : main,key,
                    item.point,origin,e.step*(double)FireRange.Dt,gap,!discontinuity && (!guest || previous >= 0));
            }
            frame.sounds.Clear();
            timeline.Tick(clock,ear,AudioSettings.dspTime);
            timeline.Flight?.Tick(clock,AudioSettings.dspTime,ear,listener.transform.right);
            previous = step;
        }

#if AF_AUDIO_CAPTURE
        readonly AzureFront.Audio.Flight.FlightCounters counters = new();
        readonly bool bypass = System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-noDispatch") >= 0;
        readonly float[] timing = new float[8192];
        readonly FrameTiming[] sample = new FrameTiming[1];
        long gc;
        int frames, slow, gpuFrames;
        double cpu, gpu, dispatch, worst;
        bool done;
        internal void Measure(CombatFrame frame,int step,FlightState[] view,bool replay)
        {
            if (done) return;
            long bytes = System.GC.GetAllocatedBytesForCurrentThread();
            long time = System.Diagnostics.Stopwatch.GetTimestamp();
            if (bypass) frame.sounds.Clear();
            else Update(frame,step,view,false,false);
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp()-time)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            bytes = System.GC.GetAllocatedBytesForCurrentThread()-bytes;
            counters.Sample();
            FrameTimingManager.CaptureFrameTimings();
            if (step > 50 && frames < timing.Length)
            {
                if (FrameTimingManager.GetLatestTimings(1,sample) > 0)
                {
                    cpu += sample[0].cpuFrameTime;
                    gpu += sample[0].gpuFrameTime;
                    gpuFrames++;
                }
                dispatch += ms;
                worst = System.Math.Max(ms,worst);
                gc += bytes;
                timing[frames++] = Time.unscaledDeltaTime*1000;
                if (Time.unscaledDeltaTime>.0125f) slow++;
            }
            if (step < (replay ? 800 : 850)) return;
            counters.Report();
            done = true;
            System.Array.Sort(timing,0,frames);
            Debug.Log($"AUDIO CAPTURE replay={replay} bypass={bypass} frames={frames} p95={timing[frames*95/100]:F3} p99={timing[frames*99/100]:F3} worst={timing[frames-1]:F3} slow={slow} dispatch={dispatch/frames:F4} max={worst:F4} gc={gc} inputs={Accepted} clips={timeline.Starts} peak={timeline.Peak} duplicates={Duplicates} lost={timeline.Drops} cpu={cpu/gpuFrames} gpu={gpu/gpuFrames} loops={timeline.Flight?.Loops} virtual={timeline.Flight?.Virtual} transitions={timeline.Flight?.Accepted} passes={timeline.Flight?.Passes} rejected={timeline.Flight?.Rejected} rate={AudioSettings.outputSampleRate} screen={Screen.width}x{Screen.height} quality={QualitySettings.GetQualityLevel()}");
            Application.Quit();
        }
#endif

        public void Dispose()
        {
            timeline.Dispose();
            bank.Dispose();
            if (listener) listener.enabled = false;
        }
    }
}
