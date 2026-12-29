using AzureFront.Flight;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureFront.Lab
{
    // Commands are world directions. Only the view reads the filtered camera basis.
    internal sealed class FighterGuidance
    {
        // JsonUtility populates the serialized fields from SeabladeView.
#pragma warning disable CS0649
        [System.Serializable]
        sealed class Tuning
        {
            public float sensitivity, orbitSensitivity, distance, minimumZoom, maximumZoom, fov;
            public float framing, downAngle, lookAhead, damping, rollCoupling;
            public float releaseSeconds;
        }

#pragma warning restore CS0649
        readonly BattleTuning assistance = BattleTuning.Current;
        readonly Tuning tune = JsonUtility.FromJson<Tuning>(Resources.Load<TextAsset>("SeabladeView").text);
        internal const string ModeKey = "AzureFront.Seablade.Keyboard";
        internal enum Scheme { Mouse, Keyboard, Manual }
        internal static Scheme Mode = Scheme.Keyboard;
        internal static Scheme Saved => (Scheme)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, 1), 0, 1);
        internal static Scheme Next(Scheme mode) => (Scheme)(((int)mode + 1) % (LaunchRequest.FighterProbeActive ? 3 : 2));
        internal static string Name(Scheme mode) => mode switch
        {
            Scheme.Mouse => "Mouse assist",
            Scheme.Keyboard => "Keyboard",
            _ => "Full manual"
        };
        public bool Assisted => Mode == Scheme.Mouse;
        public Vector3 Target { get; private set; }
        Vector3 input, held, manual, authority, guided;
        Vector2 orbit;
        Quaternion basis;
        float range, zoom;
        bool free, discard, resetView;

        public void Reset(Quaternion rotation)
        {
            Limit = true;
            guided = Target = rotation * Vector3.forward;
            basis = rotation;
            manual = authority = Vector3.zero;
            orbit = Vector2.zero;
            range = zoom = tune.distance;
            resetView = true;
            Suspend();
        }

        public void Suspend()
        {
            input = held = Vector3.zero;
            free = false;
            discard = true;
        }

        public void Read(HudActions k, Mouse mouse, Vector3 forward)
        {
            if (k.Pressed("Limit")) Limit = !Limit;
            if (k.Pressed("Assist"))
            {
                Mode = Next(Mode);
                guided = Target = forward;
                discard = true;
            }
            float Axis(bool plus, bool minus) => (plus ? 1 : 0) - (minus ? 1 : 0);
            bool up = k.Held("PitchUp"), down = k.Held("PitchDown");
            bool left = k.Held("RollLeft"), right = k.Held("RollRight");
            bool rudderL = k.Held("YawLeft"), rudderR = k.Held("YawRight");
            input = new(Axis(up, down), Axis(right, left), Axis(rudderR, rudderL));
            held = new(up || down ? 1 : 0, left || right ? 1 : 0, rudderL || rudderR ? 1 : 0);
            bool wasFree = free;
            free = !Assisted || (mouse != null && mouse.rightButton.isPressed);
            if (mouse == null) return;
            zoom = Mathf.Clamp(zoom - mouse.scroll.ReadValue().y * .025f, tune.minimumZoom, tune.maximumZoom);
            var delta = mouse.delta.ReadValue();
            if (Gamepad.current != null) delta += Gamepad.current.rightStick.ReadValue() * (1000 * Time.deltaTime);
            if (discard || (wasFree && !free)) delta = Vector2.zero;
            discard = false;
            if (!Assisted && mouse.rightButton.wasPressedThisFrame) orbit = Vector2.zero;
            else if (free)
            {
                orbit.x = Mathf.DeltaAngle(0, orbit.x + delta.x * tune.orbitSensitivity);
                orbit.y = Mathf.Clamp(orbit.y - delta.y * tune.orbitSensitivity, -82, 82);
            }
            else if (Assisted && delta.sqrMagnitude > 0)
            {
                float heading = Mathf.Atan2(Target.x, Target.z) * Mathf.Rad2Deg + delta.x * tune.sensitivity;
                float elevation = Mathf.Asin(Mathf.Clamp(Target.y, -1, 1)) * Mathf.Rad2Deg + delta.y * tune.sensitivity;
                Target = Quaternion.Euler(-Mathf.Clamp(elevation, -89, 89), heading, 0) * Vector3.forward;
            }
        }

        static float Bank(Quaternion q) => Mathf.Atan2(-(q * Vector3.right).y, (q * Vector3.up).y) * Mathf.Rad2Deg;

#if UNITY_EDITOR
        internal bool SkipTrim;
        internal void Inject(Vector3 axes, bool limit) { input = axes; Limit = limit; }
#endif
        public bool Limit { get; private set; } = true;
        public Vector3 Demand { get; private set; }

        // Aircraft rates are positive nose up, right bank and right yaw.
        public Vector3 Command(FighterFlight plane, float dt)
        {
            if (Mode == Scheme.Manual && LaunchRequest.FighterProbeActive) return input;
            var solver = plane.solver;
            var profile = solver.data.profile;
            var body = plane.body;
            var q = body.rotation;
            var inverse = Quaternion.Inverse(q);
            var omega = inverse * plane.Angular;
            var rates = new Vector3(-omega.x, -omega.z, omega.y);
            var v = inverse * plane.Velocity;
            float speed = v.magnitude;
            float alpha = Mathf.Atan2(-v.y, v.z) * Mathf.Rad2Deg;
            float wing = alpha - solver.data.stations[0].rotation.x;
            float slip = Mathf.Atan2(v.x, Mathf.Max(1, v.z));
            float density = solver.Atmosphere(body.position.y, out _);
            float reference = solver.data.speed_mps;
            float ratio = Mathf.Clamp(speed / reference, .3f, 3) * Mathf.Sqrt(density / .91f);
            float authorityFactor = Mathf.Clamp(ratio, .45f, 1);
            float pitchLimit = Mathf.Min(profile.pitch * authorityFactor, profile.maxG * 9.81f / Mathf.Max(35, speed));
            float rollLimit = profile.roll * authorityFactor;
            var request = input;
            if (Assisted)
            {
                guided = Vector3.Slerp(guided, Target, 1 - Mathf.Exp(-assistance.aimRate * dt));
                var aim = inverse * guided;
                // Blend nose and flight path errors without chasing sideways drift.
                var path = Vector3.Lerp(Vector3.forward, v.normalized, assistance.pathBlend);
                float turn = Mathf.Atan2(aim.x - path.x, aim.z) * Mathf.Rad2Deg;
                float bank = Bank(q);
                float heading = Mathf.Atan2(Vector3.Dot(guided, Vector3.Cross(Vector3.up, q * Vector3.forward).normalized), aim.z);
                float maxBank = profile.bank * Mathf.Lerp(.48f, 1, Mathf.InverseLerp(40, reference, speed));
                float desired = maxBank * Mathf.Clamp(heading * profile.bankGain, -1, 1);
                float error = Mathf.DeltaAngle(bank, desired);
                float align = Mathf.Lerp(1, .23f, Mathf.InverseLerp(12, 75, Mathf.Abs(error)));
                float pitchError = Mathf.Atan2(aim.y - path.y, Mathf.Max(.12f, aim.z));
                float energy = Mathf.Lerp(.5f, 1, Mathf.InverseLerp(38, reference, speed));
                request.x = Mathf.Clamp((pitchError - rates.x * .21f) * profile.mouseGain / pitchLimit, -1, 1) * align;
                if (request.x > 0) request.x *= energy;
                request.y = Mathf.Clamp((error * Mathf.Deg2Rad - rates.y * .19f) * 2.6f / rollLimit, -1, 1);
                request.z = Mathf.Clamp(turn * .012f, -.35f, .35f) * align;
                for (int i = 0; i < 3; i++)
                {
                    if (held[i] > 0) { manual[i] = input[i]; authority[i] = 1; }
                    else authority[i] = Mathf.MoveTowards(authority[i], 0, dt / tune.releaseSeconds);
                    request[i] = Mathf.Lerp(request[i], manual[i], authority[i]);
                }
            }
            if (solver.systems.Locked) request = Vector3.zero;
            // Invert the clean lift slope about the authored trim. No altitude reference.
            float flap = solver.systems.flap;
            float incidence = -solver.data.stations[0].rotation.x;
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
            float desiredBody = (desiredWing - incidence) / (1 + profile.bodySlope);
            float desiredG = Mathf.Clamp(clean, minAlpha, maxAlpha) / slope;
            float pitchRate = (desiredG - neutral) * 9.81f / Mathf.Max(40, speed);
            // Follow moving incidence trim while accelerating, without holding altitude.
            float longitudinal = solver.Force.z / body.mass;
            pitchRate -= Mathf.Clamp(2 * clean * longitudinal / Mathf.Max(60, speed), -2, 2) * Mathf.Deg2Rad;
            float bankRadians = Bank(q) * Mathf.Deg2Rad;
            float coordination = 9.81f * Mathf.Sin(bankRadians) / Mathf.Max(speed, 45);
            float slipTarget = -request.z * .10f;
            var target = new Vector3(pitchRate, request.y * rollLimit, coordination);
            float gain = Mathf.Clamp(reference / Mathf.Max(40, speed), .35f, 1.5f);
            // Tail incidence balances wing moment. Add local flow from pitch rotation.
            float lever = -solver.data.stations[2].position.z;
            float tailFlow = lever * pitchRate * Mathf.Rad2Deg / Mathf.Max(45, speed);
            // Thrust along a nose-down body axis contributes a downward load.
            if (desiredBody < 0)
                desiredBody -= profile.thrustCorrection * desiredBody * slope * Mathf.Deg2Rad * Mathf.Clamp01(longitudinal / 9.81f);
            // Empirical high-speed correction to the linearized Seablade trim curve.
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
            if (SkipTrim) axes.x -= trim * Mathf.InverseLerp(20, 50, v.z);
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
            Demand = target;
            for (int i = 0; i < 3; i++) axes[i] = Mathf.Clamp(axes[i], -1, 1);
            return axes;
        }

        public void Follow(Camera camera, Transform root, FjordMap terrain)
        {
            float dt = Time.unscaledDeltaTime;
            float smooth = resetView ? 1 : 1 - Mathf.Exp(-tune.damping * dt);
            var forward = Vector3.Slerp(root.forward, Assisted ? Target : root.forward, tune.lookAhead);
            // Parallel transport at the poles, then unwind residual roll at a bounded speed.
            forward = Vector3.Slerp(basis * Vector3.forward, forward, smooth);
            var carried = Quaternion.FromToRotation(basis * Vector3.forward, forward) * basis;
            var right = Vector3.Cross(Vector3.up, forward);
            float level = Vector3.SignedAngle(carried * Vector3.right, right, forward);
            float maxStep = 115 * dt * Mathf.InverseLerp(.03f, .32f, right.magnitude);
            var reference = Quaternion.AngleAxis(Mathf.Clamp(level * smooth, -maxStep, maxStep), forward) * carried;
            basis = reference;
            if (Assisted && !free) orbit = Vector2.Lerp(orbit, Vector2.zero, 1 - Mathf.Exp(-9 * dt));
            range = Mathf.Lerp(range, zoom, smooth);
            camera.fieldOfView = tune.fov;
            float lean = -tune.rollCoupling * Mathf.Sin(Bank(root.rotation) * Mathf.Deg2Rad) * Mathf.Rad2Deg;
            var view = basis * Quaternion.Euler(tune.downAngle + orbit.y, orbit.x, lean);
            var focus = root.position + view * Vector3.up * (range * tune.framing);
            var pos = focus - view * Vector3.forward * range;
            float floor = Mathf.Max(0, terrain ? terrain.Height(pos) : 0);
            if (terrain && Physics.Linecast(focus, pos, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                floor = Mathf.Max(floor, hit.point.y);
            if (pos.y < floor + 3)
            {
                pos.y = floor + 3;
                view = Quaternion.LookRotation(focus - pos, view * Vector3.up);
            }
            camera.transform.SetPositionAndRotation(pos, view);
            resetView = false;
        }
    }
}
