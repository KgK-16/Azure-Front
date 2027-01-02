using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AzureFront.Audio.Editor
{
    // Explicit editor commands only. No global asset import hooks, no game startup code.
    internal static class WeaponSetup
    {
        const string Root = "Assets/AzureFront/Audio";
        const string Folder = Root + "/Profiles";
        const string Menu = "Tools/Azure Front/Audio/";

        sealed class Entry
        {
            public readonly string Name, Id;
            public readonly FireMode Mode;
            public readonly LayerRole[] Parts;

            public Entry(string name, string id, FireMode mode, params LayerRole[] parts)
            {
                Name = name; Id = id; Mode = mode; Parts = parts;
            }

            public string PathFor(LayerRole part)
            {
                string file = Mode == FireMode.Burst ? Name + "_" + part : "AF_203_" + part + "_06";
                return Root + "/Clips/" + Name + "/" + file + ".flac";
            }
            public string Output => Folder + "/" + Name + ".asset";
        }

        static readonly LayerRole[] BurstParts = {
            LayerRole.Attack, LayerRole.Body, LayerRole.Drive, LayerRole.Brake, LayerRole.Tail
        };
        static readonly Entry[] Catalog = {
            new Entry("Gun203", "weapons.naval.203.shot", FireMode.Shot,
                      LayerRole.Main, LayerRole.Mechanism, LayerRole.Reflections),
            new Entry("CIWS", "weapons.ciws.burst", FireMode.Burst, BurstParts),
            new Entry("Air", "weapons.air.burst", FireMode.Burst, BurstParts)
        };

        static float Gain(LayerRole role) => role == LayerRole.Attack ? .5f : 1f;

        static void ValidateClips()
        {
            foreach (var e in Catalog)
            foreach (var part in e.Parts)
            {
                string path = e.PathFor(part);
                var a = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                var settings = importer.ContainsSampleSettingsOverride("Standalone")
                    ? importer.GetOverrideSampleSettings("Standalone") : importer.defaultSampleSettings;
                var codec = part == LayerRole.Attack || part == LayerRole.Brake ?
                    AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
                if (importer.forceToMono || settings.compressionFormat != codec ||
                    settings.loadType != AudioClipLoadType.DecompressOnLoad ||
                    settings.sampleRateSetting != AudioSampleRateSetting.PreserveSampleRate ||
                    codec == AudioCompressionFormat.Vorbis && Mathf.Abs(settings.quality - .85f) > .001f)
                    throw new InvalidOperationException("Check standalone import " + path);
                if (!a) throw new InvalidOperationException("Clip missing: " + path);
                bool stereo = part == LayerRole.Tail || part == LayerRole.Reflections;
                if (a.channels != (stereo ? 2 : 1) || a.frequency != 48000)
                    throw new InvalidOperationException("Check channels / frequency: " + path);
                if ((part == LayerRole.Body || part == LayerRole.Drive) && a.samples != 192000)
                    throw new InvalidOperationException("Check 4-second loop: " + path);
            }
        }

        public static void Install()
        {
            ApplyImport();
            Create();
            Bind();
            BurstStateChecks.Check();
        }

        public static void Bind()
        {
            const string dir = Root + "/Resources/Cues";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Root + "/Resources","Cues");
            foreach (var e in Catalog)
            {
                string path = dir + "/" + e.Id + ".asset";
                if (AssetDatabase.LoadAssetAtPath<CueBinding>(path)) continue;
                var entry = ScriptableObject.CreateInstance<CueBinding>();
                entry.profile = AssetDatabase.LoadAssetAtPath<WeaponCue>(e.Output);
                AssetDatabase.CreateAsset(entry,path);
            }
            AssetDatabase.SaveAssets();
            Validate();
            using var bank = new MatchAudio();
            foreach (var e in Catalog)
                if (!bank.Prepare(e.Id)) throw new InvalidOperationException("Missing " + e.Id);
            foreach (var bus in FrontMix.Channels)
                if (!bank.mixer.GetFloat(bus,out _)) throw new InvalidOperationException("Missing bus " + bus);
        }

        [MenuItem(Menu + "1 Apply trial import to 13 clips")]
        static void ApplyImport()
        {
            var list = new List<AudioImporter>();
            foreach (var e in Catalog)
            foreach (var part in e.Parts)
            {
                var importer = AssetImporter.GetAtPath(e.PathFor(part)) as AudioImporter;
                if (!importer) throw new InvalidOperationException("No AudioImporter: " + e.PathFor(part));
                list.Add(importer);
            }
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Azure Front",
                "Apply trial default settings to the 13 weapon clips? Platform overrides remain unchanged.",
                "Apply", "Cancel")) return;
            int n = 0;
            foreach (var e in Catalog)
            foreach (var part in e.Parts)
            {
                var a = list[n++];
                a.forceToMono = false;
                a.ambisonic = false;
                var s = a.defaultSampleSettings;
                s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.preloadAudioData = true;
                s.compressionFormat = part == LayerRole.Attack || part == LayerRole.Brake
                    ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
                if (s.compressionFormat == AudioCompressionFormat.Vorbis) s.quality = .85f;
                a.defaultSampleSettings = s;
                a.SaveAndReimport();
            }
            ValidateClips();
            Debug.Log("Azure Front: 13 clips checked. Verify the Standalone overrides and listen to both loops.");
        }

        [MenuItem(Menu + "2 Create missing weapon profiles")]
        static void Create()
        {
            ValidateClips();
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                string guid = AssetDatabase.CreateFolder(Root, "Profiles");
                if (AssetDatabase.GUIDToAssetPath(guid) != Folder)
                    throw new InvalidOperationException("Check folder: " + Folder);
            }
            foreach (var e in Catalog)
            {
                if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(e.Output)) ||
                    System.IO.File.Exists(e.Output))
                {
                    Debug.Log("Preserved existing asset: " + e.Output);
                    continue;
                }
                var profile = ScriptableObject.CreateInstance<WeaponCue>();
                profile.eventId = e.Id;
                profile.mode = e.Mode;
                profile.layers = new CueLayer[e.Parts.Length];
                for (int i = 0; i < e.Parts.Length; i++)
                {
                    var r = e.Parts[i];
                    profile.layers[i] = new CueLayer {
                        role = r, gain = Gain(r),
                        clip = AssetDatabase.LoadAssetAtPath<AudioClip>(e.PathFor(r))
                    };
                }
                AssetDatabase.CreateAsset(profile, e.Output);
                AssetDatabase.SaveAssetIfDirty(profile);
            }
            Validate();
        }

        [MenuItem(Menu + "3 Validate weapon profiles")]
        internal static void Validate()
        {
            ValidateClips();
            foreach (var e in Catalog)
            {
                var p = AssetDatabase.LoadAssetAtPath<WeaponCue>(e.Output);
                if (!p || p.eventId != e.Id || p.mode != e.Mode ||
                    p.layers == null || p.layers.Length != e.Parts.Length)
                    throw new InvalidOperationException("Invalid profile: " + e.Output);
                var used = new HashSet<LayerRole>();
                foreach (var l in p.layers)
                {
                    if (Array.IndexOf(e.Parts,l.role)<0 || !used.Add(l.role) || !l.clip ||
                        AssetDatabase.GetAssetPath(l.clip) != e.PathFor(l.role) ||
                        !Mathf.Approximately(l.gain, Gain(l.role)))
                        throw new InvalidOperationException("Check role, clip or gain: " + e.Output + " / " + l.role);
                }
            }
            Debug.Log("Azure Front: 3 weapon profiles and 13 clips match the delivery settings.");
        }
    }
}
