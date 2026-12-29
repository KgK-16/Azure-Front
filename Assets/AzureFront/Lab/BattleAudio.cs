using AzureFront.Combat;
using UnityEngine;

namespace AzureFront.Lab
{
    // Bounded presentation queue. Delayed arrivals never reserve a playing voice.
    internal sealed class BattleAudio
    {
        readonly Transform listener;
        readonly AudioClip heavy = Shot(true), light = Shot(false);
        readonly AudioSource[] voices = new AudioSource[28];
        readonly float[] levels = new float[28];
        struct Arrival { public SoundEvent cue; public float time, gain; }
        readonly Arrival[] pending = new Arrival[2048];
        int count, serial, step = -1;

        internal BattleAudio(Transform listener)
        {
            this.listener = listener;
            for (int i = 0; i < voices.Length; i++)
            {
                var source = voices[i] = new GameObject("Battle audio").AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1;
                source.dopplerLevel = 0;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.maxDistance = 30000;
            }
        }

        static AudioClip Shot(bool large)
        {
            const int rate = 24000;
            var samples = new float[large ? 21600 : 1680];
            var rng = new System.Random(large ? 203 : 20);
            float rumble = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                float crack = (float)rng.NextDouble() * 2 - 1;
                rumble = Mathf.Lerp(rumble, crack, large ? 0.065f : 0.31f);
                float tone = Mathf.Sin(2 * Mathf.PI * ((large ? 48 : 145) * t + 1.4f * (1 - Mathf.Exp(-85 * t))));
                samples[i] = (crack * 0.28f * Mathf.Exp(-115 * t) + (tone * 0.28f + rumble * 0.68f) *
                    Mathf.Exp(-(large ? 6 : 70) * t)) * Mathf.Min(1, 1500 * t);
            }
            var clip = AudioClip.Create(large ? "203 mm" : "20 mm", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        internal void Update(CombatFrame frame)
        {
            float now = Time.time;
            var events = frame.sounds;
            if (events != null && events.Count > 0)
            {
                int latest = events[events.Count - 1].step;
                if (latest < step) serial = count = 0;
                step = latest;
                foreach (var cue in events)
                {
                    if (cue.serial <= serial) continue;
                    serial = cue.serial;
                    float distance = Vector3.Distance(listener.position, cue.position);
                    bool small = cue.sound == BattleSound.Defence || cue.sound == BattleSound.Impact;
                    if (distance > (small ? 4500 : 18000)) continue;
                    float gain = (small ? .22f : .68f) / (1 + distance / (small ? 550 : 2400));
                    int index = count;
                    if (count == pending.Length)
                    {
                        if (small) continue;
                        index = 0;
                        while (index < count && pending[index].gain >= gain) index++;
                        if (index == count) continue;
                    }
                    else count++;
                    pending[index] = new Arrival { cue = cue, gain = gain, time = now + distance / 343 };
                }
            }
            for (int i = count - 1; i >= 0; i--)
            {
                var item = pending[i];
                if (item.time > now) continue;
                pending[i] = pending[--count];
                Play(item);
            }
        }

        void Play(Arrival item)
        {
            int best = -1;
            float least = item.gain;
            for (int i = 0; i < voices.Length; i++)
            {
                if (!voices[i].isPlaying) { best = i; break; }
                if (levels[i] < least) { best = i; least = levels[i]; }
            }
            if (best < 0) return;
            var source = voices[best];
            source.Stop();
            source.transform.position = item.cue.position;
            source.volume = levels[best] = item.gain;
            var sound = item.cue.sound;
            source.clip = sound == BattleSound.Defence || sound == BattleSound.Impact ? light : heavy;
            source.pitch = sound switch
            {
                BattleSound.Impact => .55f,
                BattleSound.Blast => .72f,
                BattleSound.Launch => 1.48f,
                _ => 1
            };
            source.Play();
        }

        internal void Dispose()
        {
            foreach (var voice in voices) if (voice) Object.Destroy(voice.gameObject);
            Object.Destroy(heavy);
            Object.Destroy(light);
        }
    }
}
