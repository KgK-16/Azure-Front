#if AF_AUDIO_TRIAL
using System;
using AzureFront.Audio.Flight;
using UnityEngine;
using UnityEngine.Profiling;

namespace AzureFront.Audio
{
    // Dedicated measurement player only. No gameplay or production entry point.
    public sealed class AudioTrial : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var host = new GameObject("Audio trial",typeof(Camera),typeof(AudioListener),typeof(OutputGuard));
            host.AddComponent<AudioTrial>();
        }

        MatchAudio bank;
        AudioTimeline output;
        WeaponCue shot, naval, air;
        readonly float[] samples = new float[1024], frames = new float[10000];
        double start, total, peakMs;
        float peak;
        int previous = -1, count, slow;
        long allocated;
        bool baseline;
        FlightCue jet, heavy, missile;
        FlightMix mix;
        FlightCounters counters;
        int maxLoops,maxVirtual;

        void FlightScene(double t)
        {
            float angle=(float)t*Mathf.PI/15;
            var ear=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*25;
            transform.SetPositionAndRotation(ear,Quaternion.LookRotation(-ear));
            if (t<30)
            {
                mix.Submit(0,1,jet,default,Vector3.forward,default,1,true,t,ear);
                mix.Submit(1,1,jet,Vector3.up*150,Vector3.forward,default,.4f,true,t,ear);
            }
            if (t>29 && t<36) mix.Submit(2,1,heavy,ear,Vector3.forward,default,1,t<35,t,ear);
            if (t>=30 && t<37)
            {
                for (int i=0;i<100;i++)
                {
                    float age=(float)t-30-i*.02f;
                    if (age<0) break;
                    Vector3 p=ear+new Vector3((age-2)*268,10,16+i);
                    mix.Submit(3+i,1,missile,p,Vector3.right,Vector3.right*268,1,age<2.1,t,ear);
                }
                if (previous<1610 && t>=32.2) mix.Cut();
            }
            mix.Tick(t,AudioSettings.dspTime,ear,transform.right);
            maxLoops=Math.Max(maxLoops,mix.Loops);
            maxVirtual=Math.Max(maxVirtual,mix.Virtual);
        }

        void Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 120;
            baseline = Array.IndexOf(Environment.GetCommandLineArgs(),"-noDispatch") >= 0;
            bank = new MatchAudio();
            shot = bank.Prepare("weapons.naval.203.shot");
            naval = bank.Prepare("weapons.ciws.burst");
            air = bank.Prepare("weapons.air.burst");
            output = new AudioTimeline(bank);
            counters=new FlightCounters();
            jet=bank.Prepare(FlightKind.Jet);
            heavy=bank.Prepare(FlightKind.Ship);
            missile=bank.Prepare(FlightKind.Missile);
            mix=output.EnableFlight();
            AudioSettings.GetDSPBufferSize(out int length,out int buffers);
            Debug.Log($"TRIAL baseline={baseline} rate={AudioSettings.outputSampleRate} buffer={length}x{buffers} cpu={SystemInfo.processorType} gpu={SystemInfo.graphicsDeviceName}");
            start = Time.realtimeSinceStartupAsDouble;
        }

        void Update()
        {
            double t = Time.realtimeSinceStartupAsDouble-start;
            if (previous < 0)
            {
                output.Tick(0,Vector3.zero,AudioSettings.dspTime);
                foreach(string name in FrontMix.Channels)
                {
                    bool ok = bank.mixer.SetFloat(name,-26) && bank.mixer.GetFloat(name,out float db) && Mathf.Abs(db+26)<.01;
                    Debug.Log($"TRIAL {name} fader={ok}");
                }
            }
            if (previous < 0) bank.Apply();
            int tick = (int)(t*50);
            long before = GC.GetAllocatedBytesForCurrentThread();
            long clock = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!baseline)
            {
                for (int i = previous+1; i<=tick; i++)
                {
                    if (i==10) output.Fire(shot,0,Vector3.forward*25,default,i*.02,0);
                    if (i>=275 && i<775) output.Fire(naval,1,Vector3.forward*25,default,i*.02,.05);
                    if (i>=925 && i<1425) output.Fire(air,2,Vector3.forward*25,default,i*.02,.084);
                    if (i>=1550 && i<1650 || i>=1700 && i<1800)
                        for (int j=0;j<300;j++)
                        {
                            float range = i < 1650 ? 100+j*150 : 25+j%10;
                            var pos = Vector3.forward*range;
                            output.Fire(naval,100+j,pos,default,i*.02,.05);
                            if (i==1790 && j<10) output.Fire(shot,500+j,pos,default,i*.02,0);
                        }
                }
                output.Tick(t,default,AudioSettings.dspTime);
                FlightScene(t);
            }
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp()-clock)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            long bytes = GC.GetAllocatedBytesForCurrentThread()-before;
            if (t>1 && count<frames.Length)
            {
                total += ms;
                peakMs = Math.Max(ms,peakMs);
                allocated += bytes;
                frames[count++] = Time.unscaledDeltaTime*1000;
                if (Time.unscaledDeltaTime>.0125f) slow++;
            }
            counters.Sample();
            AudioListener.GetOutputData(samples,0);
            foreach (float f in samples) peak = Mathf.Max(peak,Mathf.Abs(f));
            if (tick/50 != previous/50)
            {
                Debug.Log($"TRIAL t={tick/50} peak={peak:F7} voices={output.Voices} tails={output.Tails} virtual={output.Virtual} starts={output.Starts} drops={output.Drops} steals={output.Steals}");
                peak = 0;
            }
            previous = tick;
            if (t < 42) return;
            Array.Sort(frames,0,count);
            Debug.Log($"TRIAL DONE frames={count} p95={frames[count*95/100]:F3} p99={frames[count*99/100]:F3} worst={frames[count-1]:F3} slow={slow} dispatchMean={total/count:F4} dispatchPeak={peakMs:F4} gc={allocated} totalAllocated={Profiler.GetTotalAllocatedMemoryLong()}");
            counters.Report();
            Debug.Log($"FLIGHT loops={maxLoops} virtual={maxVirtual} passes={mix.Passes} accepted={mix.Accepted} rejected={mix.Rejected} late={mix.Late} lost={mix.Lost} remaining={mix.Loops} pending={mix.Pending}");
            output.Dispose();
            bank.Dispose();
            enabled = false;
            Application.Quit();
        }
    }
}
#endif
