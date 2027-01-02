using System;
using AzureFront.Audio.Flight;
using UnityEngine;

namespace AzureFront.Audio.Editor
{
    internal static class FlightChecks
    {
        internal static void Check()
        {
            FlightSetup.Validate();
            using var bank=new MatchAudio();
            using var timeline=new AudioTimeline(bank);
            var mix=timeline.EnableFlight();
            var ship=bank.Prepare(FlightKind.Ship);
            var jet=bank.Prepare(FlightKind.Jet);
            var missile=bank.Prepare(FlightKind.Missile);
            if (!ship || !jet || !missile || bank.MissingCount!=0 || jet!=bank.Prepare(FlightKind.Jet))
                throw new InvalidOperationException("Flight bank");
            double dsp=AudioSettings.dspTime+.1;
            void Tick(double t)
            {
                timeline.Tick(t,default,dsp+t);
                mix.Tick(t,dsp+t,default,Vector3.right);
            }
            void Submit(int id,int run,FlightCue cue,float distance,bool on,double t) =>
                mix.Submit(id,run,cue,Vector3.forward*distance,Vector3.forward,default,1,on,t,default);
            foreach (int d in new[]{5999,6000,6001})
            {
                timeline.Reset();
                int count=mix.Accepted;
                Submit(0,1,ship,d,true,0);
                if (d<=6000 && Math.Abs(mix.FirstArrival-AudioTimeline.Travel(d))>.00001 ||
                    mix.Accepted-count!=(d<=6000 ? 1 : 0)) throw new InvalidOperationException("Flight range "+d);
                Tick(0);
                Submit(0,1,ship,0,true,.2);
                Tick(.2);
                if (d<=6000 && mix.Loops!=0) throw new InvalidOperationException("Moved arrival");
            }
            timeline.Reset();
            for (int i=0;i<100;i++)
            {
                double t=i*.3;
                Submit(0,i,missile,0,true,t);
                Submit(0,i,missile,0,true,t);
                Tick(t);
                Submit(0,i,missile,0,false,t+.02);
                Tick(t+.02);
                Submit(0,i,missile,0,false,t+.24);
                Tick(t+.24);
                if (mix.Loops!=0) throw new InvalidOperationException("Short motor restarted");
            }
            Tick(37);
            if (timeline.Voices!=0 || mix.Pending!=0 || mix.Duplicates!=100)
                throw new InvalidOperationException("Flight leak");
            timeline.Reset();
            Submit(0,1,ship,343,true,0);
            Tick(0);
            Submit(0,2,jet,10,true,.02);
            Submit(1,1,jet,15,true,.02);
            Tick(.02);
            Submit(0,2,jet,10,true,1);
            Submit(1,1,jet,15,true,1);
            Tick(1);
            if (mix.Loops!=2) throw new InvalidOperationException("Stale lease");
            timeline.Reset();
            Tick(0);
            for (int i=1;i<=200;i++)
            {
                double t=i*.02;
                mix.Submit(0,1,jet,new Vector3(242*((float)t-3),28,23),Vector3.right,
                    Vector3.right*242,1,true,t,default);
                Tick(t);
            }
            if (mix.Passes!=1) throw new InvalidOperationException("Repeated pass "+mix.Passes);
            Debug.Log("Flight 02 checks passed: range, camera, 100 short ignitions, reuse, two jets, single crossing.");
        }
    }
}
