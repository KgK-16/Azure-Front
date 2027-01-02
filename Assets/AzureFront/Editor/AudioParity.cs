using AzureFront.Combat;
using AzureFront.Flight;
using AzureFront.Network;
using AzureFront.Lab;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AzureFront.Editor
{
    public static class AudioParity
    {
        public static void CapturePlayer() => Capture(false);
        public static void ProfilePlayer() => Capture(true);
        static void Capture(bool profile)
        {
            Check();
            bool original = UnityEditor.PlayerSettings.enableFrameTimingStats;
            try
            {
                UnityEditor.PlayerSettings.enableFrameTimingStats = true;
                var report = UnityEditor.BuildPipeline.BuildPlayer(new UnityEditor.BuildPlayerOptions
                {
                    scenes = new[] { FjordBuild.Path, "Assets/AzureFront/FlightLab.unity", "Assets/AzureFront/Ocean/Sunrise Ocean.unity" },
                    options = profile ? UnityEditor.BuildOptions.Development : UnityEditor.BuildOptions.None,
                    locationPathName = "Logs/AudioCapture/Measure.exe",
                    target = UnityEditor.BuildTarget.StandaloneWindows64,
                    extraScriptingDefines = new[]{"AF_AUDIO_CAPTURE"}
                });
                if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                    throw new System.Exception("Audio measurement player failed");
            }
            finally { UnityEditor.PlayerSettings.enableFrameTimingStats = original; }
        }

        public static void Check()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            int jets=0, ships=0, missiles=0;
            foreach (var spec in VehicleRegistry.All)
            {
                var profile=spec.Aircraft ? spec.Plane().profile : null;
                var kind=CombatAudioBridge.Kind(spec,profile);
                if (kind==Audio.Flight.FlightKind.Jet) jets++;
                if (kind==Audio.Flight.FlightKind.Ship) ships++;
                Debug.Log($"Flight catalog {spec.id} {kind}");
            }
            for (int i=0;i<WeaponRegistry.Count;i++)
                if (WeaponRegistry.Get((Round)i).store?.flight.kind==OrdnanceKind.Missile) missiles++;
            Debug.Log($"Flight catalog jets={jets} ships={ships} missiles={missiles}/{WeaponRegistry.Count}");
            var setup = VehicleRegistry.Default(false).Ship();
            CombatChecks.EngineDamage(Physics.defaultPhysicsScene,setup);
            VerifyBridge(setup);
            var battery = new Battery();
            battery.Reset(0);
            var rng = new System.Random(9703);
            int hash = 17;
            for (int tick = 0; tick < 2000; tick++)
            {
                var pilot = new PilotCommand { firing = rng.Next(4) != 0, gatling = tick % 40 < 28 };
                int barrel = battery.Step(pilot,true,out var type);
                hash = unchecked(31 * hash + barrel + (int)type * 7 + battery.status.left);
            }
            Debug.Log($"Audio parity 9703 {hash} main {battery.status.mainShots} small {battery.status.smallShots}");
        }

        static void VerifyBridge(SpearSetup setup)
        {
            var camera = new GameObject("Test listener").AddComponent<Camera>();
            using var bridge = new CombatAudioBridge(camera,false);
            bridge.Configure(VehicleRegistry.Default(false),null);
            var second=new GameObject("Replacement camera").AddComponent<Camera>();
            bridge.SetListener(second);
            if (camera.GetComponent<AudioListener>().enabled || !second.GetComponent<AudioListener>().enabled)
                throw new System.Exception("Listener ownership");
            bridge.SetListener(camera);
            if (!camera.GetComponent<AudioListener>().enabled || second.GetComponent<AudioListener>().enabled)
                throw new System.Exception("Listener restoration");
            Debug.Log("Flight 02 listener transfer passed");
            var range = new FireRange(Physics.defaultPhysicsScene,null,setup) { RecordSounds = true, RecordTraces = false };
            var view = new FlightState[2];
            view[0] = new FlightState { position = Vector3.up*100, rotation = Quaternion.identity, hullHp = 1000 };
            range.Launch(0,view[0],0,GunSet.Current.Main);
            range.Launch(0,view[0],2,GunSet.Current.Small);
            range.Step();
            bridge.Update(range.frame,1,view,false,false);
            if (bridge.Accepted != 2) throw new System.Exception("Lost simultaneous fire");
            using var bytes = new MemoryStream();
            var reader = new BinaryReader(bytes);
            SnapshotCodec.WriteEvents(new BinaryWriter(bytes),range.frame.events,true);
            var received = new CombatFrame();
            var paths = new FleetTraces();
            for (int i=0;i<2;i++)
            {
                bytes.Position = 0;
                SnapshotCodec.ReadEvents(reader,received,2,paths);
                bridge.Update(received,3,view,true,false);
            }
            if (bridge.Accepted != 4 || bridge.Duplicates != 2) throw new System.Exception("Duplicate remote shot");
            view[0].run++;
            bytes.Position = 0;
            SnapshotCodec.ReadEvents(reader,received,2,paths);
            bridge.Update(received,3,view,true,false);
            if (bridge.Accepted != 6) throw new System.Exception("Generation collision");
            bridge.Update(received,0,view,false,false);
            Debug.Log("[Audio] local simultaneous fire, compact packet, duplicate and respawn passed");
        }
    }
}
