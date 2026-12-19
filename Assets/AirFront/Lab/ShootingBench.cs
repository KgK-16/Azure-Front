using System;
using System.Globalization;
using AirFront.Combat;
using AirFront.Flight;
using AirFront.Network;
using UnityEngine;
using Watch = System.Diagnostics.Stopwatch;

namespace AirFront.Lab
{
    // Запуск в отдельной сборке с -batchmode -nographics -afBench.
    // Физическая сцена общая. В каждой паре стрелков своя очередь снарядов.
    static class ShootingBench
    {
        public static void Run(SpearSetup setup,FlightState[] view)
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            Debug.Log($"[AF BENCH] {Application.version}, {SystemInfo.processorType}, step {FireRange.Dt} s");
            foreach(int n in new[]{1,2,10,20}) Measure(setup,view,n,210);
            Measure(setup,view,20,3000);
            Debug.Log("[AF BENCH] PASS");
        }

        static void Measure(SpearSetup setup,FlightState[] view,int count,int altitude)
        {
            var groups=new FireRange[(count+1)/2];
            var shooters=new FlightState[count];
            var input=new PilotCommand {firing=true,gatling=true};
            for(int i=0;i<groups.Length;i++)
                groups[i]=new FireRange(Physics.defaultPhysicsScene,null,setup);
            for(int i=0;i<count;i++)
            {
                shooters[i]=view[0];
                shooters[i].position=new Vector3(300+i*100,altitude,0);
                shooters[i].defenceGun=new Vector2(30+i,0);
            }

            void Tick()
            {
                for(int i=0;i<count;i++) groups[i/2].Fire(i%2,input,shooters[i]);
                foreach(var group in groups) group.Step();
            }

            // Дождаться выхода на постоянное число пуль до замера.
            int warm=altitude==210?650:2200;
            for(int i=0;i<warm;i++) Tick();
            int active=0;
            foreach(var group in groups) active+=group.ActiveShellCount;
            const int samples=300;
            var durations=new double[samples];
            var timer=new Watch();
            GC.Collect();
            for(int i=0;i<samples;i++)
            {
                timer.Restart();
                Tick();
                timer.Stop();
                durations[i]=timer.ElapsedTicks*1000d/Watch.Frequency;
            }
            int after=0;
            foreach(var group in groups) after+=group.ActiveShellCount;
            if(active!=after || active==0) throw new Exception($"Unsteady load {active} -> {after}");
            Array.Sort(durations);
            Debug.Log($"[AF BENCH] guns={count} h={altitude} active={active} median={durations[150]:F4}ms p95={durations[284]:F4}ms");
            if(count>2) return;

            var snapshot=new LocalLink.Snapshot{tick=warm+samples,host=shooters[0],guest=shooters[count-1],combat=groups[0].frame};
            LocalLink.Encode(snapshot);
            timer.Restart();
            int size=0;
            for(int i=0;i<samples;i++) size=LocalLink.Encode(snapshot).Length;
            timer.Stop();
            Debug.Log($"[AF BENCH] JSON guns={count} traces={snapshot.combat.traces.Count} payload={size} B mean={timer.Elapsed.TotalMilliseconds/samples:F4}ms");
        }
    }
}
