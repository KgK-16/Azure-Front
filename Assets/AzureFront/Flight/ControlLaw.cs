using System;
using UnityEngine;

namespace AzureFront.Flight
{
    [Serializable]
    public sealed class ControlLaw
    {
        public bool enabled;
        public float referenceLiftAngle, rollReference, trimSlope, bodySlope, thrustCorrection;
        public float[] trimCurve;
        public float mouseGain, bankGain, assist, roll, pitch, yaw, maxG, minG, upper, lower, bank;

        internal Vector3 Resolve(FighterFlight plane, Vector3 request, bool Limit, bool skipTrim, float density, float rollLimit, out Vector3 demand)
        {
            var profile = this;
            var solver = plane.solver;
            var body = plane.body;
            var q = body.rotation;
            var inverse = Quaternion.Inverse(q);
            var omega = inverse * plane.Angular;
            var rates = new Vector3(-omega.x, -omega.z, omega.y);
            var v = inverse * plane.Velocity;
            float speed = v.magnitude;
            float alpha = Mathf.Atan2(-v.y, v.z) * Mathf.Rad2Deg;
            float wing = alpha - solver.data.stations[solver.left].rotation.x;
            float slip = Mathf.Atan2(v.x, Mathf.Max(1, v.z));
            float reference = solver.data.speed_mps;
            if (solver.systems.Locked) request = Vector3.zero;
            // Invert the clean lift slope about the authored trim. No altitude reference.
            float flap = solver.systems.flap;
            float incidence = profile.referenceLiftAngle;
            float scale = density * speed * speed / (.909f * reference * reference) * solver.data.kg / body.mass;
            float vertical = (q * Vector3.up).y;
            float baseLoad = solver.systems.Extended ? Mathf.InverseLerp(30, 75, speed) : 1;
            float neutral = (vertical * Mathf.Cos(alpha * Mathf.Deg2Rad)
                + (q * Vector3.forward).y * Mathf.Sin(alpha * Mathf.Deg2Rad)) * baseLoad;
            // Reserve post-stall travel for deliberate large commands with protection off.
            float available = profile.upper - 1;
            if (!Limit) available = Mathf.Lerp(available, 22, Mathf.InverseLerp(.7f, 1, Mathf.Abs(request.x)));
            float capacity = scale * (1 + .17f * flap) * available / incidence;
            float upper = Mathf.Min(profile.maxG, capacity);
            float lower = -Mathf.Min(profile.minG, capacity);
            float load = Mathf.Lerp(Mathf.Clamp(neutral, lower, upper), request.x > 0 ? upper : lower, Mathf.Abs(request.x));
            float slope = incidence / (Mathf.Max(.08f, scale) * (1 + .17f * flap));
            float clean = load * slope;
            float maxAlpha = Limit ? profile.upper - 1 : 22;
            float minAlpha = Limit ? profile.lower : -19;
            float desiredWing = Mathf.Clamp(clean, minAlpha, maxAlpha) * (1 + .19f * flap) - 4 * flap;
            // Fuselage normal force shares the lift slope around the trim condition.
            float desiredBody = (desiredWing + solver.data.stations[solver.left].rotation.x) / (1 + profile.bodySlope);
            float desiredG = Mathf.Clamp(clean, minAlpha, maxAlpha) / slope;
            float pitchRate = (desiredG - neutral) * 9.81f / Mathf.Max(40, speed);
            // Follow moving incidence trim while accelerating, without holding altitude.
            float longitudinal = solver.Force.z / body.mass;
            pitchRate -= Mathf.Clamp(2 * clean * longitudinal / Mathf.Max(60, speed), -2, 2) * Mathf.Deg2Rad;
            float bankRadians = Mathf.Atan2(-(q * Vector3.right).y, (q * Vector3.up).y);
            float coordination = 9.81f * Mathf.Sin(bankRadians) / Mathf.Max(speed, 45);
            float slipTarget = -request.z * .10f;
            var target = new Vector3(pitchRate, request.y * rollLimit, coordination);
            float gain = Mathf.Clamp(reference / Mathf.Max(40, speed), .35f, 1.5f);
            // Tail incidence balances wing moment. Add local flow from pitch rotation.
            float lever = -solver.data.stations[solver.tail].position.z;
            float tailFlow = lever * pitchRate * Mathf.Rad2Deg / Mathf.Max(45, speed);
            // Thrust along a nose-down body axis contributes a downward load.
            if (desiredBody < 0)
                desiredBody -= profile.thrustCorrection * desiredBody * slope * Mathf.Deg2Rad * Mathf.Clamp01(longitudinal / 9.81f);
            // Empirical high-speed correction to the linearized trim curve.
            float lookup = Mathf.Clamp(-desiredBody, 0, profile.trimCurve.Length - 1);
            int k = Mathf.Min((int)lookup, profile.trimCurve.Length - 2);
            desiredBody += Mathf.Lerp(profile.trimCurve[k], profile.trimCurve[k + 1], lookup - k);
            float trim = profile.trimSlope * desiredBody + tailFlow * .089f - .055f * flap;
            if (desiredBody > 0) trim -= desiredBody * .026f;
            float pitch = trim + (desiredBody - alpha) * .068f + (pitchRate - rates.x) * 1.37f * gain;
            float rollFeed = target.y * reference / Mathf.Max(45, speed) / profile.rollReference;
            float roll = rollFeed + (target.y - rates.y) * .43f * gain;
            float yaw = request.z * .72f + (slip - slipTarget) * 2.1f + (coordination - rates.z) * 1.85f * gain;
            var axes = new Vector3(pitch, roll, yaw);
            float blend = Mathf.InverseLerp(20, 50, v.z) * profile.assist;
            axes = Vector3.Lerp(request, axes, blend);
#if UNITY_EDITOR
            if (skipTrim) axes.x -= trim * Mathf.InverseLerp(20, 50, v.z);
#endif
            // Preserve neutral feedforward even with reduced stabilization.
            axes.x += trim * (1 - profile.assist) * Mathf.InverseLerp(20, 50, v.z);
            if (Limit && v.z > 20)
            {
                float prediction = wing + (rates.x - pitchRate) * 9;
                float high = profile.upper + flap;
                axes.x -= Mathf.Clamp((prediction - high) * .105f, 0, .8f);
                axes.x += Mathf.Clamp((profile.lower - prediction) * .105f, 0, .8f);
            }
            demand = target;
            for (int i = 0; i < 3; i++) axes[i] = Mathf.Clamp(axes[i], -1, 1);
            return axes;
        }

    }
}
