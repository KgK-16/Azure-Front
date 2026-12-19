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
            Debug.Log($"[AF BENCH] {Application.version}, {SystemInfo.processorType}, step {FireRange.Dt} s, shell {FireRange.ShellBytes} B");
            foreach(int n in new[]{1,2,10,20}) Measure(setup,view,n,210);
            Measure(setup,view,20,3000);
            Debug.Log("[AF BENCH] PASS");
        }

        static void Measure(SpearSetup setup,FlightState[] view,int count,int altitude)
        {
            var groups=new FireRange[(count+1)/2];
            var shooters=new FlightState[count];
            var targets=new GameObject("Bench targets");
            var input=new PilotCommand {firing=true,gatling=true};
            for(int i=0;i<groups.Length;i++)
                groups[i]=new FireRange(Physics.defaultPhysicsScene,null,setup);
            for(int i=0;i<count;i++)
            {
                shooters[i]=view[0];
                shooters[i].position=new Vector3(300+i*100,altitude,0);
                shooters[i].defenceGun=new Vector2(30+i,0);
                // Небольшой щит в 5 м сбоку от траектории. Есть занятые и пустые ячейки.
                Vector3 dir=GunMount.Direction(shooters[i].defenceGun);
                var box=new GameObject("Near miss").AddComponent<BoxCollider>();
                box.isTrigger=true;
                box.transform.SetParent(targets.transform);
                box.transform.position=shooters[i].position+GunMount.Defence.Muzzle(shooters[i].defenceGun,2)
                    +dir*70+Vector3.Cross(Vector3.up,dir)*5;
                box.size=new Vector3(1,8,1);
                groups[i/2].BindPlate(i%2,box);
            }
            Physics.SyncTransforms();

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
            int casts=0;
            foreach(var group in groups) casts+=group.CastsThisStep;
            Debug.Log($"[AF BENCH] guns={count} h={altitude} active={active} casts={casts} median={durations[150]:F4}ms p95={durations[284]:F4}ms");
            if(count==20)
            {
                foreach(var group in groups) group.ForceAllCasts=true;
                for(int i=0;i<samples;i++)
                {
                    timer.Restart();
                    Tick();
                    timer.Stop();
                    durations[i]=timer.ElapsedTicks*1000d/Watch.Frequency;
                }
                Array.Sort(durations);
                int all=0;
                foreach(var group in groups) all+=group.ActiveShellCount;
                if(all!=active) throw new Exception("Grid and direct sweeps disagree");
                Debug.Log($"[AF BENCH] direct h={altitude} active={all} median={durations[150]:F4}ms p95={durations[284]:F4}ms");
            }
            targets.SetActive(false);
            UnityEngine.Object.Destroy(targets);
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
