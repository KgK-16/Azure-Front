using System;
using UnityEngine;
using UnityEditor;
using AzureFront.Audio.Flight;

namespace AzureFront.Audio.Editor
{
    internal static class FlightSetup
    {
        const string Root = "Assets/AzureFront/Audio";
        const string Clips = Root + "/Clips/Flight/";
        const string Profiles = Root + "/Profiles/Flight";
        const string Menu = "Tools/Azure Front/Audio/Flight 02/";
        static readonly FlightKind[] Types = { FlightKind.Jet, FlightKind.Ship, FlightKind.Missile };

        public static void Install()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Clips.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                importer.forceToMono = importer.ambisonic = importer.loadInBackground = false;
                importer.ClearSampleSettingOverride("Standalone");
                importer.defaultSampleSettings = Settings(path);
                importer.SaveAndReimport();
            }
            Create();
            foreach (var k in Types)
            {
                var cue = AssetDatabase.LoadAssetAtPath<FlightCue>(PathFor(k));
                string path = Root + "/Resources/Cues/" + cue.profileId + ".asset";
                var binding = AssetDatabase.LoadAssetAtPath<FlightBinding>(path);
                if (!binding)
                {
                    binding = ScriptableObject.CreateInstance<FlightBinding>();
                    binding.profile = cue;
                    AssetDatabase.CreateAsset(binding,path);
                }
                if (binding.profile != cue) throw new InvalidOperationException(path);
            }
            AssetDatabase.SaveAssets();
        }

        static AudioImporterSampleSettings Settings(string path) => new()
        {
            sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
            compressionFormat = path.Contains("/Engine/") ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis,
            quality = .85f,
            loadType = path.Contains("/Flyby/") ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad,
            preloadAudioData = true
        };

        static AudioClip Read(string name, bool pass = false, int loopFrames = 0)
        {
            string path = Clips + (pass ? "Flyby/" : "Engine/") + name + ".flac";
            AudioClip a = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var actual = importer.ContainsSampleSettingsOverride("Standalone")
                ? importer.GetOverrideSampleSettings("Standalone") : importer.defaultSampleSettings;
            var expected = Settings(path);
            if (importer.forceToMono || importer.ambisonic || actual.loadType != expected.loadType ||
                !actual.preloadAudioData || actual.compressionFormat != expected.compressionFormat ||
                actual.sampleRateSetting != expected.sampleRateSetting || pass && Mathf.Abs(actual.quality-.85f)>.001f)
                throw new InvalidOperationException(path);
            if (!a || a.frequency != 48000 || a.channels != (pass ? 2 : 1)
                || (loopFrames > 0 && a.samples != loopFrames))
                throw new InvalidOperationException("Check import, channels, rate and length: " + path);
            return a;
        }

        static FlightPass Pass(string name, float anchor, bool rtl)
        {
            var a = Read(name, true);
            if (anchor < 0f || anchor >= a.length) throw new InvalidOperationException(name);
            return new FlightPass { clip = a, anchorSeconds = anchor, rightToLeft = rtl };
        }

        static void SetDefaults(FlightCue c, FlightKind k)
        {
            c.kind = k;
            c.profileId = FlightCue.ProfileIdFor(k);
            if (k == FlightKind.Jet)
            {
                c.loop = Read("Jet_Loop",false,480000);
                c.passes = new[] {
                    Pass("Jet_Close",5.71f,false), Pass("Jet_Low",2.81f,true),
                    Pass("Jet_Mid",3.43f,false), Pass("Jet_High",4.84f,true),
                    Pass("Jet_Supersonic",1.22f,false)
                };
                return;
            }
            bool ship = k == FlightKind.Ship;
            string prefix = ship ? "Heavy_" : "Missile_";
            c.start = Read(prefix + "Start");
            c.loop = Read(prefix + "Loop",false,288000);
            c.stop = Read(prefix + "Stop");
            c.riseFromSeconds = ship ? .177f : .045f;
            c.riseToSeconds = ship ? .688f : .227f;
            c.releaseSeconds = ship ? .570f : .175f;
            if (!ship) c.passes = new[] {
                Pass("Missile_Low",1.34f,false), Pass("Missile_Coast",1.34f,false),
                Pass("Missile_Mid",2.18f,true), Pass("Missile_High",3.55f,false)
            };
        }

        static void Folder(string parent, string name)
        {
            if (AssetDatabase.IsValidFolder(parent + "/" + name)) return;
            if (AssetDatabase.LoadMainAssetAtPath(parent + "/" + name))
                throw new InvalidOperationException("Path conflict: " + name);
            string id = AssetDatabase.CreateFolder(parent, name);
            if (AssetDatabase.GUIDToAssetPath(id) != parent + "/" + name)
                throw new InvalidOperationException("Cannot create folder: " + name);
        }

        static string PathFor(FlightKind k) => Profiles + "/" + k + ".asset";

        static bool Same(FlightCue a, FlightCue b)
        {
            if (!a || a.kind != b.kind || a.profileId != b.profileId ||
                a.start != b.start || a.loop != b.loop || a.stop != b.stop ||
                a.riseFromSeconds != b.riseFromSeconds || a.riseToSeconds != b.riseToSeconds ||
                a.releaseSeconds != b.releaseSeconds || a.passes == null ||
                a.passes.Length != b.passes.Length) return false;
            for (int i = 0; i < a.passes.Length; i++)
            {
                FlightPass p = a.passes[i], q = b.passes[i];
                if (p.clip != q.clip || p.anchorSeconds != q.anchorSeconds ||
                    p.rightToLeft != q.rightToLeft) return false;
            }
            return true;
        }

        [MenuItem(Menu + "1 Create missing profiles")]
        static void Create()
        {
            // Validate all sources and detect collisions before the first write.
            foreach (var k in Types)
            {
                var temp = ScriptableObject.CreateInstance<FlightCue>();
                try { SetDefaults(temp,k); }
                finally { UnityEngine.Object.DestroyImmediate(temp); }
                string path = PathFor(k);
                if (!AssetDatabase.LoadAssetAtPath<FlightCue>(path)
                    && (System.IO.File.Exists(path) || !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path))))
                    throw new InvalidOperationException("Path occupied: " + path);
            }
            Folder(Root,"Profiles");
            Folder(Root + "/Profiles","Flight");
            foreach (var k in Types)
            {
                string path = PathFor(k);
                if (AssetDatabase.LoadAssetAtPath<FlightCue>(path)) continue;
                var c = ScriptableObject.CreateInstance<FlightCue>();
                try
                {
                    SetDefaults(c,k);
                    AssetDatabase.CreateAsset(c,path);
                    if (AssetDatabase.LoadAssetAtPath<FlightCue>(path) != c)
                        throw new InvalidOperationException("Could not save " + path);
                }
                finally { if (!AssetDatabase.Contains(c)) UnityEngine.Object.DestroyImmediate(c); }
            }
            Validate();
        }

        [MenuItem(Menu + "2 Validate profiles")]
        internal static void Validate()
        {
            int differences = 0;
            foreach (var k in Types)
            {
                var temp = ScriptableObject.CreateInstance<FlightCue>();
                try
                {
                    SetDefaults(temp,k);
                    string path = PathFor(k);
                    if (!Same(AssetDatabase.LoadAssetAtPath<FlightCue>(path),temp))
                    {
                        differences++;
                        Debug.LogWarning("Flight 02: profile missing or customised. Check " + path);
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(temp); }
            }
            if (differences == 0) Debug.Log("Flight 02: 3 default profiles and 16 clips checked. Verify game bindings separately.");
        }
    }
}
