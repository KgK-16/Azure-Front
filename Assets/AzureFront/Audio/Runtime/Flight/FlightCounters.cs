#if AF_AUDIO_TRIAL || AF_AUDIO_CAPTURE
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace AzureFront.Audio.Flight
{
    public sealed class FlightCounters
    {
        // CPU time of the Windows thread actually invoking the listener callback.
        [DllImport("kernel32.dll")] static extern System.IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")] static extern bool GetThreadTimes(System.IntPtr thread,
            out long created,out long exited,out long kernel,out long user);
        static long ticks;
        long first;
        double start;

        internal static void Dsp()
        {
            if (GetThreadTimes(GetCurrentThread(),out _,out _,out long kernel,out long user))
                System.Threading.Interlocked.Exchange(ref ticks,kernel+user);
        }

        readonly List<ProfilerRecorder> counters=new();
        readonly List<string> labels=new();
        readonly List<long> peaks=new();
        public FlightCounters()
        {
            var available=new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(available);
            foreach (var h in available)
            {
                var d=ProfilerRecorderHandle.GetDescription(h);
                if (d.Category!=ProfilerCategory.Audio && !d.Name.Contains("Audio")) continue;
                if (!d.Name.Contains("Memory") && !d.Name.Contains("CPU") && !d.Name.Contains("Voices")) continue;
                labels.Add(d.Name+" "+d.UnitType);
                peaks.Add(0);
                counters.Add(ProfilerRecorder.StartNew(d.Category,d.Name));
            }
        }

        public void Sample()
        {
            if (first==0) { first=System.Threading.Interlocked.Read(ref ticks); start=Time.realtimeSinceStartupAsDouble; }
            for (int i=0;i<counters.Count;i++) peaks[i]=System.Math.Max(peaks[i],counters[i].LastValue);
        }

        public void Report()
        {
            double cpu=(System.Threading.Interlocked.Read(ref ticks)-first)*.00001/(Time.realtimeSinceStartupAsDouble-start);
            long bytes=0;
            foreach (var clip in Resources.FindObjectsOfTypeAll<AudioClip>())
                bytes+=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(clip);
            Debug.Log($"FLIGHT DSP thread percent={cpu:F3} clipBytes={bytes}");
            Debug.Log($"FLIGHT available counters={counters.Count} ram={SystemInfo.systemMemorySize}");
            for (int i=0;i<counters.Count;i++)
            {
                Debug.Log($"FLIGHT {labels[i]} peak={peaks[i]}");
                counters[i].Dispose();
            }
        }
    }
}
#endif
