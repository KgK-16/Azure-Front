using System;
using UnityEngine;

namespace AzureFront.Flight
{
    [Serializable]
    public sealed class PilotLimits
    {
        public bool enabled;
        public float tunnel, grey, positiveLimit, positiveSeconds;
        public float negativeComfort, negativeLimit, negativeSeconds, recovery, fade;
        internal void Validate(string id)
        {
            if (enabled && !(tunnel > 1 && grey > tunnel &&
                positiveLimit > grey && negativeLimit > negativeComfort && negativeComfort > 0 &&
                positiveSeconds > 0 && negativeSeconds > 0 && recovery > fade && fade > 0))
                throw new InvalidOperationException(id + ": invalid pilot limits");
        }
    }

    // Signed exposure keeps positive and negative loads from adding together.
    public sealed class PilotState
    {
        readonly PilotLimits limits;
        public float load, exposure, unconscious, strain;
        public bool Locked => unconscious > 0;
        public float Darkness => Locked ? Mathf.Clamp01(unconscious / limits.fade) :
            FadeIn(Mathf.Abs(exposure));

        // Ease in gently even when a short spike reaches the maximum rate.
        static float FadeIn(float x) => x * x * x * (4 - 3 * x);
        public float Red => Mathf.Clamp01(-strain);
        public float Tunnel => Mathf.Clamp01(strain);
        public float Grey => Mathf.InverseLerp((limits.grey - limits.tunnel) /
            Mathf.Max(.01f, limits.positiveLimit - limits.tunnel), 1, strain);

        public PilotState(PilotLimits limits) { this.limits = limits; Reset(); }
        public void Reset() { load = 1; exposure = unconscious = strain = 0; }

        public void Step(float g, float dt)
        {
            load = g;
            if (!limits.enabled) return;
            if (Locked)
            {
                strain = Mathf.MoveTowards(strain, 0, dt);
                unconscious = Mathf.Max(0, unconscious - dt);
                return;
            }
            bool negative = g < 0;
            float onset = negative ? limits.negativeComfort : limits.tunnel;
            float limit = negative ? limits.negativeLimit : limits.positiveLimit;
            float seconds = negative ? limits.negativeSeconds : limits.positiveSeconds;
            float magnitude = Mathf.Abs(g);
            float target = 0;
            if (magnitude < onset)
                exposure = Mathf.MoveTowards(exposure, 0, dt * 1.4f);
            else
            {
                if (exposure * g < 0) exposure = 0;
                // Include the threshold itself and bound the rate during extreme maneuvers.
                float severity = (magnitude - onset) / (limit - onset);
                float rate = Mathf.Min(1.25f, .5f + .5f * severity);
                float cap = magnitude < limit ? .4f + .15f * severity : 1;
                float speed = Mathf.Abs(exposure) > cap ? 1.4f : rate / seconds;
                float next = Mathf.MoveTowards(Mathf.Abs(exposure), cap, dt * speed);
                exposure = negative ? -next : next;
                target = Mathf.SmoothStep(0, 1, next) * Mathf.Lerp(.4f, 1, severity);
                if (negative) target = -target;
            }
            strain = Mathf.MoveTowards(strain, target, dt * 1.2f);
            if (Mathf.Abs(exposure) >= .99999f) { unconscious = limits.recovery; exposure = 0; }
        }
    }
}
