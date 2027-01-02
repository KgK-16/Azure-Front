using System;
using UnityEngine;
using UnityEngine.Audio;

namespace AzureFront.Audio
{
    internal sealed class VoicePool : IDisposable
    {
        internal sealed class Slot
        {
            internal AudioSource source;
            internal VoiceFilter filter;
            internal AudioHighPassFilter high;
            internal int priority, token;
            internal double start, end;
            internal LayerRole role;
            internal float gain;
            internal bool fading;
        }

        readonly GameObject root = new("Client audio");
        readonly Slot[] slots;
        readonly int[] active, free;
        readonly MatchAudio bank;
        int count, available, generation;
        public int Started, Drops, Steals, Peak;
        public int Count => count;
        public bool ExtraRoom => available > 8;
        public int Tails { get; private set; }

        internal VoicePool(MatchAudio bank, int capacity)
        {
            this.bank = bank;
            slots = new Slot[capacity];
            active = new int[capacity];
            free = new int[capacity];
            var flat = AnimationCurve.Linear(0,1,1,1);
            for (int i = 0; i < capacity; i++)
            {
                var obj = new GameObject("Voice " + i);
                obj.transform.SetParent(root.transform,false);
                var src = obj.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.rolloffMode = AudioRolloffMode.Custom;
                src.maxDistance = 100000;
                src.SetCustomCurve(AudioSourceCurveType.CustomRolloff,flat);
                src.dopplerLevel = src.reverbZoneMix = 0;
                src.bypassReverbZones = true;
                var high = obj.AddComponent<AudioHighPassFilter>();
                high.enabled = false;
                high.highpassResonanceQ = .7071f;
                var filter = obj.AddComponent<VoiceFilter>();
                filter.enabled = false;
                slots[i] = new Slot { source = src, filter = filter, high = high };
                free[available++] = i;
            }
        }

        static float Curve(float d,float a,float b,float c,float e) =>
            d <= 100 ? Mathf.Lerp(a,b,(d-25)/75) :
            d <= 500 ? Mathf.Lerp(b,c,(d-100)/400) :
            d <= 2000 ? Mathf.Lerp(c,e,(d-500)/1500) : e * 2000/d;

        static void Set(Slot s,Vector3 position,float d,float obstruction)
        {
            s.source.transform.position = position;
            bool echo = s.role == LayerRole.Reflections;
            bool shot = echo || s.role == LayerRole.Main || s.role == LayerRole.Mechanism;
            float level = s.role switch
            {
                LayerRole.Main => Curve(d,1,.752f,.465f,.257f),
                LayerRole.Mechanism => Curve(d,1,.205f,0,0),
                LayerRole.Reflections => Curve(d,1,.740f,.444f,.201f),
                _ => Curve(d,1,.61f,.32f,.15f)
            };
            if (s.role is LayerRole.Drive or LayerRole.Brake) level *= Curve(d,1,.29f,0,0);
            s.filter.cutoff = Mathf.Max(550, echo ? Curve(d,19000,7040,3260,1220) :
                shot ? Curve(d,19000,8140,4210,1550) : Curve(d,19000,10800,5000,1900));
            s.filter.wet = !shot || d >= 2000 ? 1 : echo ? Curve(d,0,.46f,.92f,.995f) : Curve(d,0,.36f,.84f,.989f);
            s.source.volume = s.gain * level * obstruction;
        }

        internal Slot Get(int token)
        {
            if (token == 0) return null;
            var slot = slots[token & 255];
            return slot.token == token && !slot.fading ? slot : null;
        }

        internal void Move(int token,Vector3 p,float distance,float obstruction)
        {
            var s = Get(token);
            if (s != null) Set(s,p,distance,obstruction);
        }

        internal void Fade(int token,double dsp,float target = 0)
        {
            var s = Get(token);
            if (s == null) return;
            s.filter.target = target;
            if (target > 0) return;
            s.fading = true;
            s.end = Math.Min(s.end,dsp + .025);
        }

        internal int Play(WeaponCue cue,LayerRole role,Vector3 position,float distance,float obstruction,
            double dsp,int priority,int sample = 0,float strength = 1,AudioMixerGroup centered = null)
        {
            foreach (var part in cue.layers)
            {
                if (part.role != role) continue;
                // Keep two transition slots and four protected warning/voice slots.
                int reserve = centered ? 0 : 4;
                if (available <= reserve + 2)
                {
                    Slot victim = null;
                    for (int i = 0; i < count; i++)
                    {
                        var v = slots[active[i]];
                        if (!v.fading && v.priority < priority && (victim == null || v.priority < victim.priority))
                            victim = v;
                    }
                    if (victim != null) { Fade(victim.token,AudioSettings.dspTime); Steals++; }
                    if (available <= reserve || !centered && priority < 95)
                    { Drops++; return 0; }
                }
                int index = free[--available];
                active[count++] = index;
                var s = slots[index];
                var src = s.source;
                s.token = (++generation << 8) | index;
                s.priority = priority;
                s.role = role;
                s.gain = part.gain * strength;
                s.fading = false;
                src.clip = part.clip;
                src.loop = part.Loop;
                src.priority = 128-priority;
                src.spatialBlend = centered ? 0 : 1;
                src.spread = part.clip.channels == 2 ? 80 : 0;
                src.outputAudioMixerGroup = centered ? centered :
                    role is LayerRole.Tail or LayerRole.Reflections ? bank.reflections : bank.weapons;
                Set(s,position,distance,obstruction);
                s.start = dsp;
                s.end = part.Loop ? double.PositiveInfinity : dsp + part.clip.samples/(double)part.clip.frequency;
                var filter = s.filter;
                if (centered) filter.wet = 0;
                filter.rate = AudioSettings.outputSampleRate;
                filter.attack = role == LayerRole.Body ? .012f : role == LayerRole.Drive ? .028f : 0;
                filter.onset = dsp;
                filter.target = 1;
                filter.generation = s.token;
                filter.enabled = true;
                if (part.Loop) src.timeSamples = sample;
                src.PlayScheduled(dsp);
                Started++;
                if (role == LayerRole.Tail) Tails++;
                Peak = Math.Max(count,Peak);
                return s.token;
            }
            return 0;
        }

        internal int Engine(AudioClip clip, Vector3 point, double at, float volume,
            int sample = 0, bool loop = false, bool stereo = false, bool swap = false)
        {
            if (!clip || clip.loadState != AudioDataLoadState.Loaded || sample >= clip.samples) return 0;
            // Keep space for guns and alerts. Passes yield before continuous engines.
            if (available <= (stereo ? 24 : loop ? 14 : 18)) { Drops++; return 0; }
            int index = free[--available];
            active[count++] = index;
            var s = slots[index];
            s.token = (++generation << 8) | index;
            s.priority = stereo ? 3 : loop ? 44 : 12;
            s.role = LayerRole.Main;
            s.fading = false;
            s.start = at;
            s.end = loop ? double.PositiveInfinity : at + (clip.samples-sample)/(double)clip.frequency;
            var src = s.source;
            src.outputAudioMixerGroup = bank.engines;
            src.transform.position = point;
            src.clip = clip;
            src.loop = loop;
            src.priority = 128-s.priority;
            src.spatialBlend = stereo ? 0 : 1;
            src.volume = volume;
            src.timeSamples = sample;
            var f = s.filter;
            f.rate = AudioSettings.outputSampleRate;
            f.attack = sample > 0 || loop ? .025f : 0;
            f.onset = at;
            f.swap = swap;
            f.target = 1;
            f.wet = 0;
            f.cutoff = 19000;
            f.generation = s.token;
            f.enabled = true;
            src.PlayScheduled(at);
            Started++;
            Peak = Math.Max(count,Peak);
            return s.token;
        }

        internal void Reap(double dsp)
        {
            for (int i = count-1; i >= 0; i--)
            {
                int index = active[i];
                var s = slots[index];
                if (dsp < s.end) continue;
                var src = s.source;
                // Unity may destroy scene-owned emitters before the view receives OnDestroy.
                if (src)
                {
                    src.Stop();
                    src.clip = null;
                    src.loop = false;
                    src.volume = src.spread = src.panStereo = 0;
                    src.pitch = 1;
                    src.outputAudioMixerGroup = null;
                    src.transform.localPosition = Vector3.zero;
                    if (s.filter)
                    {
                        s.high.enabled = false;
                        s.filter.swap = false;
                        s.filter.enabled = false;
                        s.filter.generation = 0;
                    }
                }
                s.token = 0;
                if (s.role == LayerRole.Tail) Tails--;
                free[available++] = index;
                active[i] = active[--count];
            }
        }

        public void Dispose()
        {
            Reap(double.PositiveInfinity);
            if (!root) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(root);
            else UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
