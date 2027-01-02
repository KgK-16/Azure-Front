using System;
using UnityEditor;
using UnityEngine;
using B = AzureFront.Audio.BurstChange;

namespace AzureFront.Audio.Editor
{
    internal static class BurstStateChecks
    {
        static void Expect(B actual, B wanted, string label)
        {
            if (actual != wanted) throw new InvalidOperationException(label + ": " + actual + " vs " + wanted);
        }

        [MenuItem("Tools/Azure Front/Audio/4 Check burst state")]
        internal static void Check()
        {
            var s = new BurstState();
            Expect(s.Begin(1,0,1,true,true,true), B.Attack|B.BodyOn|B.DriveOn,"start");
            for(int i=0; i<750; i++)
                Expect(s.Begin(1,0,11,true,true,true), B.None,"duplicate start");
            Expect(s.Expire(1.5), B.None,"heartbeat");
            Expect(s.Grant(true,false), B.DriveOff,"distance");
            Expect(s.Grant(false,false), B.BodyOff,"virtual");
            Expect(s.Grant(true,true), B.BodyOn|B.DriveOn,"return");
            if (s.PhaseSample(9.25,48000,192000)!=60000) throw new InvalidOperationException("phase");
            Expect(s.End(1,true), B.BodyOff|B.DriveOff|B.Brake|B.Tail,"end");
            Expect(s.End(1,true), B.None,"duplicate end");
            Expect(s.Begin(1,0,12,true,true,true), B.None,"stale start");
            Expect(s.Begin(2,12,13,false,true,false), B.BodyOn,"late join");
            Expect(s.End(1,true), B.None,"stale end");
            Expect(s.Expire(13), B.BodyOff,"lost stop");
            Expect(s.End(3,true), B.None,"stop before start");
            Expect(s.Begin(3,14,15,true,true,true), B.None,"tombstone");
            Expect(s.Begin(4,16,19,true,false,true), B.None,"no body");
            Expect(s.Grant(true,true), B.BodyOn|B.DriveOn,"grant");
            Expect(s.Begin(5,17,20,true,true,false), B.BodyOff|B.DriveOff|B.BodyOn|B.Attack,"replace");
            Expect(s.End(5,true), B.BodyOff|B.Tail,"far stop");
            Debug.Log("Azure Front: logical burst transitions passed. Audio output needs a separate play test.");
        }
    }
}
