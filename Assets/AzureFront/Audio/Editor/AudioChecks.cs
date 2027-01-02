using System;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace AzureFront.Audio.Editor
{
    internal sealed class AudioBuild : UnityEditor.Build.IPreprocessBuildWithReport
    {
        public int callbackOrder => 1;
        public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
        {
            WeaponSetup.Validate();
            FlightSetup.Validate();
            using var bank = new MatchAudio();
            foreach (var kind in new[]{Flight.FlightKind.Jet,Flight.FlightKind.Ship,Flight.FlightKind.Missile})
                if (!bank.Prepare(kind)) throw new InvalidOperationException("Missing flight binding "+kind);
            foreach (var channel in FrontMix.Channels)
                if (!bank.mixer.GetFloat(channel,out _)) throw new InvalidOperationException(channel);
            foreach (string id in new[]{"weapons.naval.203.shot","weapons.ciws.burst","weapons.air.burst"})
                if (!bank.Prepare(id)) throw new InvalidOperationException(id);
        }
    }

    internal static class AudioChecks
    {
        static void Require(bool ok,string name)
        {
            if (!ok) throw new InvalidOperationException(name);
            Debug.Log("[Audio] " + name);
        }

        public static void Audit()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Scene t:Prefab",new[]{"Assets"}))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var roots = path.EndsWith(".prefab") ? new[] {AssetDatabase.LoadAssetAtPath<GameObject>(path)} :
                    EditorSceneManager.OpenScene(path,OpenSceneMode.Single).GetRootGameObjects();
                foreach(var root in roots)
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) != 0 ||
                            t.GetComponent<AudioListener>() || t.GetComponent<AudioSource>())
                            throw new InvalidOperationException("Unexpected legacy component in " + path);
                    }
                Debug.Log("[Audio] " + path + " dependencies " + AssetDatabase.GetDependencies(path,true).Length);
            }
            foreach (string path in AssetDatabase.GetAllAssetPaths())
            {
                if (!path.StartsWith("Assets/") || !path.EndsWith(".bytes")) continue;
                Debug.Log("[Audio] " + path + " dependencies " + AssetDatabase.GetDependencies(path,true).Length);
            }
        }

        public static void Player()
        {
            Check();
            Audit();
            const string path = "Assets/AudioTrial.unity";
            if (System.IO.File.Exists(path) || System.IO.File.Exists(path+".meta")) throw new InvalidOperationException(path);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene,path)) throw new InvalidOperationException(path);
            try
            {
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    options = BuildOptions.Development,
                    scenes = new[] {path}, target = BuildTarget.StandaloneWindows64,
                    locationPathName = "Logs/AudioTrial/Trial.exe", extraScriptingDefines = new[]{"AF_AUDIO_TRIAL"} });
                if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                    throw new InvalidOperationException("Trial build failed");
            }
            finally { AssetDatabase.DeleteAsset(path); }
        }

        public static void Check()
        {
            WeaponSetup.Validate();
            FlightChecks.Check();
            BurstStateChecks.Check();
            using var bank = new MatchAudio();
            using var output = new AudioTimeline(bank);
            double start = AudioSettings.dspTime+.2;
            Vector3 ear = Vector3.zero;
            void Tick(double time) => output.Tick(time,ear,start+time);
            var shot = bank.Prepare("weapons.naval.203.shot");
            output.Fire(shot,0,Vector3.forward*25,ear,0,0);
            Tick(.03);
            Require(output.Voices == 3,"203 three layers");
            Tick(5.1);
            Require(output.Voices == 0,"five second tail");
            foreach (int d in new[] {3000,5900,6000,6100})
            {
                var point = Vector3.forward*d;
                output.Fire(shot,0,point,Vector3.zero,0,0);
                ear = d > 6000 ? point : Vector3.back*1100;
                Tick(d/343.0-.08);
                Require(output.Voices == 0,"no early shot " + d);
                Tick(d/343.0);
                Require(output.Voices == (d <= 6000 ? 2 : 0),"fixed arrival " + d);
                output.Reset();
            }
            ear = default;
            foreach (string id in new[]{"weapons.ciws.burst","weapons.air.burst"})
            {
                var cue = bank.Prepare(id);
                foreach(int d in new[]{25,1029})
                {
                    int before = output.Starts;
                    var point = Vector3.forward*d;
                    int hz = id.Contains("ciws") ? 75 : 30;
                    for (int i=0;i<10*hz;i++)
                    {
                        output.Fire(cue,1,point,ear,(double)i/hz,Math.Max(.04,2.5/hz));
                        Tick((double)i/hz);
                    }
                    Require(output.Voices == (d==25 ? 2 : 1),id + " steady " + d);
                    Tick(10.2+d/343.0);
                    Require(output.Starts-before == (d==25 ? 5 : 3),id + " starts " + (output.Starts-before));
                    output.Reset();
                }
                int initial = output.Starts;
                double time = 0;
                foreach(double t in new[]{.26,.47,1.12})
                {
                    output.Fire(cue,1,Vector3.zero,ear,time,t);
                    Tick(time);
                    Tick(time+t+.001);
                    time += t + (t < .3 ? .18 : .39);
                }
                Require(output.Starts-initial == 15,id + " rapid retrigger");
                output.Reset();
                output.Fire(cue,1,ear,ear,0,12);
                Tick(0);
                ear = Vector3.back*7000;
                Tick(1);
                Tick(2);
                Require(output.Virtual == 1 && output.Voices == 0,"virtual");
                ear = default;
                Tick(9.25);
                Require(output.Voices == 2,"phase resume without attack");
                output.Reset();
                foreach(int distance in new[]{25,7000})
                {
                    for(int i=0;i<300;i++) output.Fire(cue,i,Vector3.forward*distance,ear,0,10);
                    Tick(.1);
                    Tick(1);
                    Require(output.Active == 300 && output.Voices <= 60 && (distance < 6000 || output.Virtual == 300),
                        "300 mounts " + distance + " voices " + output.Voices + " virtual " + output.Virtual);
                    Tick(11);
                    Tick(15);
                    Require(output.Active == 0 && output.Voices == 0,"mass release");
                    output.Reset();
                }
            }
        }
    }
}
