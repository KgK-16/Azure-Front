using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace AzureFront.Lab
{
    // Windows x64. Keep slow driver counter queries off the rendering thread.
    internal sealed class HudSystemLoad : IDisposable
    {
        public string GameCpu = "--", SystemCpu = "--", GameRam = "--", SystemRam = "--";
        public volatile string Graphics = "--", GameGraphics = "--";
        volatile bool stopped;

        public void Dispose() => stopped = true;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        struct Memory
        {
            public uint size, load;
            public ulong total, available, page, freePage, address, freeAddress, extended;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ProcessMemory
        {
            public uint size, faults;
            public UIntPtr peak, workingSet, peakPaged, paged, peakNonpaged, nonpaged, page, peakPage;
        }

        [DllImport("kernel32")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
        [DllImport("kernel32")] static extern bool GetProcessTimes(IntPtr process,out long start,out long end,out long kernel,out long user);
        [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref Memory memory);
        [DllImport("psapi")] static extern bool GetProcessMemoryInfo(IntPtr process,ref ProcessMemory memory,uint size);

        [DllImport("kernel32")] static extern uint GetCurrentProcessId();
        long lastTotal, lastIdle, lastGame;
        const double GiB = 1073741824.0;

        public HudSystemLoad()
        {
            Sample();
            Task.Run(ReadGraphics);
        }

        static string Percent(double value) => $"{Math.Clamp(value,0,100):F0}%";

        public void Sample()
        {
            var process = GetCurrentProcess();
            if (GetSystemTimes(out long idle,out long kernel,out long user) &&
                GetProcessTimes(process,out _,out _,out long pk,out long pu))
            {
                long total=kernel+user, game=pk+pu, elapsed=total-lastTotal;
                if (elapsed>0 && lastTotal>0)
                {
                    SystemCpu=Percent(100.0*(elapsed-(idle-lastIdle))/elapsed);
                    GameCpu=Percent(100.0*(game-lastGame)/elapsed);
                }
                lastTotal=total;
                lastIdle=idle;
                lastGame=game;
            }
            else SystemCpu=GameCpu="--";
            var ram=new Memory { size=(uint)Marshal.SizeOf<Memory>() };
            SystemRam=GlobalMemoryStatusEx(ref ram) ? $"{(ram.total-ram.available)/GiB:F1}/{ram.total/GiB:F0}" : "--";
            var app=new ProcessMemory { size=(uint)Marshal.SizeOf<ProcessMemory>() };
            GameRam=GetProcessMemoryInfo(process,ref app,app.size) ? $"{app.workingSet.ToUInt64()/GiB:F2}" : "--";
        }

        [StructLayout(LayoutKind.Sequential)]
        struct CounterItem
        {
            public IntPtr name;
            public uint status;
            public double value;
        }

        [DllImport("pdh")] static extern uint PdhOpenQueryW(IntPtr source,UIntPtr data,out IntPtr query);
        [DllImport("pdh",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr query,string path,UIntPtr data,out IntPtr counter);
        [DllImport("pdh")] static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh")] static extern uint PdhGetFormattedCounterArrayW(IntPtr counter,uint format,ref uint bytes,out uint count,IntPtr buffer);
        [DllImport("pdh")] static extern uint PdhCloseQuery(IntPtr query);

        // Group process instances on each physical 3D engine. Parallel engines can overlap.
        async Task ReadGraphics()
        {
            IntPtr query=IntPtr.Zero, buffer=IntPtr.Zero;
            uint capacity=0;
            const uint doubles=0x200, moreData=0x800007d2;
            var engines=new Dictionary<string,double>();
            var gameEngines=new Dictionary<string,double>();
            string prefix="pid_"+GetCurrentProcessId()+"_";
            try
            {
                if (PdhOpenQueryW(IntPtr.Zero,UIntPtr.Zero,out query)!=0 ||
                    PdhAddEnglishCounterW(query,@"\GPU Engine(*)\Utilization Percentage",UIntPtr.Zero,out var counter)!=0) return;
                int stride=Marshal.SizeOf<CounterItem>();
                PdhCollectQueryData(query);
                while (!stopped)
                {
                    await Task.Delay(1000).ConfigureAwait(false);
                    if (stopped) break;
                    if (PdhCollectQueryData(query)!=0)
                    {
                        Graphics=GameGraphics="--";
                        continue;
                    }
                    uint size=capacity;
                    uint result=PdhGetFormattedCounterArrayW(counter,doubles,ref size,out var count,buffer);
                    if (result==moreData)
                    {
                        size=0;
                        if (PdhGetFormattedCounterArrayW(counter,doubles,ref size,out _,IntPtr.Zero)!=moreData ||
                            size==0 || size>16*1024*1024)
                        {
                            Graphics=GameGraphics="--";
                            continue;
                        }
                        Marshal.FreeHGlobal(buffer);
                        buffer=IntPtr.Zero;
                        capacity=size;
                        buffer=Marshal.AllocHGlobal((int)capacity);
                        result=PdhGetFormattedCounterArrayW(counter,doubles,ref size,out count,buffer);
                    }
                    if (result!=0 || count>capacity/stride)
                    {
                        Graphics=GameGraphics="--";
                        continue;
                    }
                    engines.Clear();
                    gameEngines.Clear();
                    double peak=0, gamePeak=0;
                    for (int i=0;i<count;i++)
                    {
                        var item=Marshal.PtrToStructure<CounterItem>(buffer+i*stride);
                        if (item.status>1 || item.name==IntPtr.Zero) continue;
                        string name=Marshal.PtrToStringUni(item.name);
                        int at=name.IndexOf("_luid_",StringComparison.Ordinal);
                        if (at<0 || !name.EndsWith("_engtype_3D",StringComparison.OrdinalIgnoreCase)) continue;
                        string engine=name.Substring(at);
                        engines.TryGetValue(engine,out double previous);
                        engines[engine]=previous+item.value;
                        peak=Math.Max(peak,previous+item.value);
                        if (!name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)) continue;
                        gameEngines.TryGetValue(engine,out double own);
                        gameEngines[engine]=own+item.value;
                        gamePeak=Math.Max(gamePeak,own+item.value);
                    }
                    Graphics=engines.Count>0 ? Percent(peak) : "--";
                    GameGraphics=gameEngines.Count>0 ? Percent(gamePeak) : "--";
                }
            }
            catch (DllNotFoundException) { Graphics="--"; }
            catch (EntryPointNotFoundException) { Graphics="--"; }
            finally
            {
                Marshal.FreeHGlobal(buffer);
                if (query!=IntPtr.Zero) PdhCloseQuery(query);
            }
        }
#else
        public void Sample() { }
#endif
    }
}
