using System;
using AzureFront.Audio.Flight;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace AzureFront.Audio
{
    public static class FrontMix
    {
        public static readonly string[] Channels = { "Music", "Interface", "Effects", "Voice" };
        public static int Level(string bus) => Mathf.Clamp(PlayerPrefs.GetInt("AzureFront.Audio." + bus,
            PlayerPrefs.GetInt("AzureFront.Volume", 100)),0,100);

        public static void Set(AudioMixer mixer, string bus, int value, bool save)
        {
            if (save) PlayerPrefs.SetInt("AzureFront.Audio." + bus,value);
            if (mixer && !mixer.SetFloat(bus, value == 0 ? -80 : 20 * Mathf.Log10(value * .01f)))
                Debug.LogError("Missing mixer fader " + bus);
        }
    }

    // Only selected combat profiles are held for the lifetime of a match.
    public sealed class MatchAudio : IDisposable
    {
        readonly Dictionary<string,WeaponCue> cues = new();
        readonly HashSet<string> missing = new();
        readonly HashSet<AudioClip> prepared = new();
        public readonly AudioMixer mixer = Resources.Load<AudioMixer>("Front");
        public readonly AudioMixerGroup weapons, reflections, alerts, voice, engines;
        readonly FlightCue[] flight = new FlightCue[4];
        public int MissingCount => missing.Count;
        public MatchAudio()
        {
            engines = mixer.FindMatchingGroups("Engines")[0];
            weapons = mixer.FindMatchingGroups("Weapons")[0];
            reflections = mixer.FindMatchingGroups("Reflections")[0];
            alerts = mixer.FindMatchingGroups("Interface")[0];
            voice = mixer.FindMatchingGroups("Voice")[0];
        }

        public FlightCue Prepare(FlightKind kind)
        {
            string id = FlightCue.ProfileIdFor(kind);
            if (id == null) return null;
            if (flight[(int)kind]) return flight[(int)kind];
            var binding = Resources.Load<FlightBinding>("Cues/" + id);
            var cue = binding ? binding.profile : null;
            if (!cue || cue.kind != kind || cue.profileId != id) { Missing(id); return null; }
            void Load(AudioClip clip,string role)
            {
                if (!clip || prepared.Add(clip) && clip.loadState != AudioDataLoadState.Loaded &&
                    (!clip.LoadAudioData() || clip.loadState != AudioDataLoadState.Loaded)) Missing(id + "." + role);
            }
            Load(cue.loop,"loop");
            if (kind != FlightKind.Jet) { Load(cue.start,"start"); Load(cue.stop,"stop"); }
            for (int i=0;i<cue.passes.Length;i++) Load(cue.passes[i].clip,"pass"+i);
            return flight[(int)kind] = cue;
        }

        public void Apply()
        {
            foreach (string bus in FrontMix.Channels) FrontMix.Set(mixer,bus,FrontMix.Level(bus),false);
        }

        public void Missing(string id)
        {
            if (missing.Add(id)) Debug.LogWarning("No recording for " + id);
        }

        public WeaponCue Prepare(string id)
        {
            if (string.IsNullOrEmpty(id)) { Missing("unassigned weapon"); return null; }
            if (cues.TryGetValue(id,out var cue)) return cue;
            var binding = Resources.Load<CueBinding>("Cues/" + id);
            cue = binding ? binding.profile : null;
            if (cue && cue.eventId == id)
            {
                foreach (var part in cue.layers)
                {
                    var clip = part.clip;
                    if (!clip || (prepared.Add(clip) && clip.loadState != AudioDataLoadState.Loaded &&
                        !clip.LoadAudioData()) || clip.loadState != AudioDataLoadState.Loaded)
                    { cue = null; break; }
                }
            }
            else cue = null;
            if (!cue) Missing(id);
            cues.Add(id,cue);
            return cue;
        }

        public void Dispose()
        {
            Array.Clear(flight,0,flight.Length);
            prepared.Clear();
            cues.Clear();
            missing.Clear();
        }
    }
}
