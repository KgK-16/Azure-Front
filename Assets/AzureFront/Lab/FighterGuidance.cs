using AzureFront.Flight;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureFront.Lab
{
    // Commands are world directions. Camera angles are independent of flight commands.
    internal sealed class FighterGuidance
    {
        // JsonUtility populates the serialized fields from AircraftView.
#pragma warning disable CS0649
        [System.Serializable]
        sealed class Tuning
        {
            public float sensitivity, orbitSensitivity, distance, minimumZoom, maximumZoom, fov;
            public float downAngle, lookAhead, damping;
            public float releaseSeconds;
        }

#pragma warning restore CS0649
        readonly BattleTuning assistance = BattleTuning.Current;
        readonly Tuning tune = JsonUtility.FromJson<Tuning>(Resources.Load<TextAsset>("AircraftView").text);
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
        internal bool Direct;
        public bool Assisted => !Direct && Mode == Scheme.Mouse;
        public Vector3 Target { get; private set; }
        Vector3 input, held, manual, authority, guided;
        Vector2 orbit, viewAngles;
        float range, zoom;
        bool dragging, discard, trackAim;

        Vector2 RearView(Vector3 forward)
        {
            float yaw = forward.x * forward.x + forward.z * forward.z < .0001f
                ? viewAngles.x : Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            return new Vector2(viewAngles.x + Mathf.DeltaAngle(viewAngles.x, yaw), tune.downAngle);
        }

        public void Reset(Quaternion rotation)
        {
            Limit = !Direct;
            guided = Target = rotation * Vector3.forward;
            manual = authority = Vector3.zero;
            viewAngles = orbit = RearView(Target);
            range = zoom = tune.distance;
            trackAim = Assisted;
            Suspend();
        }

        public void Suspend()
        {
            input = held = Vector3.zero;
            dragging = false;
            discard = true;
        }

        public void Read(HudActions k, Mouse mouse, Vector3 forward)
        {
            if (!Direct && k.Pressed("Limit")) Limit = !Limit;
            if (!Direct && k.Pressed("Assist"))
            {
                Mode = Next(Mode);
                trackAim = Assisted;
                guided = Target = forward;
                discard = true;
            }
            float Axis(bool plus, bool minus) => (plus ? 1 : 0) - (minus ? 1 : 0);
            bool up = k.Held("PitchUp"), down = k.Held("PitchDown");
            bool left = k.Held("RollLeft"), right = k.Held("RollRight");
            bool rudderL = k.Held("YawLeft"), rudderR = k.Held("YawRight");
            input = new(Axis(up, down), Axis(right, left), Axis(rudderR, rudderL));
            held = new(up || down ? 1 : 0, left || right ? 1 : 0, rudderL || rudderR ? 1 : 0);
            bool released = dragging && (mouse == null || !mouse.leftButton.isPressed);
            dragging = mouse != null && mouse.leftButton.isPressed;
            var delta = mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
            if (discard || released) delta = Vector2.zero;
            discard = false;
            if (mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                zoom = Mathf.Clamp(zoom - wheel * .025f, tune.minimumZoom, tune.maximumZoom);
                if (mouse.rightButton.wasPressedThisFrame)
                {
                    orbit = RearView(forward);
                    trackAim = Assisted;
                    return;
                }
            }

            var stick = Gamepad.current != null ? Gamepad.current.rightStick.ReadValue() : Vector2.zero;
            if (dragging || (!Assisted && stick.sqrMagnitude > 0))
            {
                if (trackAim) orbit = viewAngles;
                trackAim = false;
                // Mouse deltas already represent travel since the previous frame.
                float dpi = Screen.dpi > 0 ? Screen.dpi : 96f;
                var travel = dragging ? delta * (tune.orbitSensitivity / dpi) : Vector2.zero;
                travel += stick * (160f * Time.unscaledDeltaTime);
                orbit.x += travel.x;
                orbit.y = Mathf.Clamp(orbit.y - travel.y, -89, 89);
                return;
            }

            delta += stick * (1000 * Time.deltaTime);
            if (Assisted && delta.sqrMagnitude > 0)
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
            if (plane.solver.systems.Locked) return Demand = Vector3.zero;
            if (!plane.solver.data.vehicle.fbw.enabled) return Demand = input;
            if (Mode == Scheme.Manual && LaunchRequest.FighterProbeActive) return input;
            var solver = plane.solver;
            var profile = solver.data.vehicle.fbw;
            var body = plane.body;
            var q = body.rotation;
            var inverse = Quaternion.Inverse(q);
            var v = inverse * plane.Velocity;
            float speed = v.magnitude;
            float density = solver.Atmosphere(body.position.y, out _);
            float reference = solver.data.speed_mps;
            float ratio = Mathf.Clamp(speed / reference, .3f, 3) * Mathf.Sqrt(density / .91f);
            float authorityFactor = Mathf.Clamp(ratio, .45f, 1);
            float pitchLimit = Mathf.Min(profile.pitch * authorityFactor, profile.maxG * 9.81f / Mathf.Max(35, speed));
            float rollLimit = profile.roll * authorityFactor;
            var request = input;
            if (Assisted)
            {
                var omega = inverse * plane.Angular;
                var rates = new Vector3(-omega.x, -omega.z, omega.y);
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
            bool skip = false;
#if UNITY_EDITOR
            skip = SkipTrim;
#endif
            var axes = profile.Resolve(plane, request, Limit, skip, density, rollLimit, out var demand);
            Demand = demand;
            return axes;
        }

        public void Follow(Camera camera, Transform root, ITerrain terrain)
        {
            float dt = Time.unscaledDeltaTime;
            float smooth = 1 - Mathf.Exp(-tune.damping * dt);
            if (Assisted && trackAim)
            {
                var forward = Vector3.Slerp(root.forward, Target, tune.lookAhead);
                orbit = RearView(forward);
                orbit.y = Mathf.Clamp(orbit.y - Mathf.Asin(Mathf.Clamp(forward.y, -1, 1)) * Mathf.Rad2Deg, -89, 89);
            }
            // Only the pivot follows the airframe during free orbit. Keep the horizon level.
            // Keep rapid drags in their original direction even across multiple turns.
            viewAngles.x = Mathf.Lerp(viewAngles.x, orbit.x, smooth);
            float turns = Mathf.Round(viewAngles.x / 360) * 360;
            viewAngles.x -= turns;
            orbit.x -= turns;
            viewAngles.y = Mathf.Lerp(viewAngles.y, orbit.y, smooth);
            range = Mathf.Lerp(range, zoom, smooth);
            camera.fieldOfView = tune.fov;
            var view = Quaternion.Euler(viewAngles.y, viewAngles.x, 0);
            var focus = root.position;
            var pos = focus - view * Vector3.forward * range;
            float floor = Mathf.Max(0, terrain != null ? terrain.Height(pos) : 0);
            if (terrain != null && Physics.Linecast(focus, pos, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                floor = Mathf.Max(floor, hit.point.y);
            if (pos.y < floor + .5f)
            {
                pos.y = floor + .5f;
                view = Quaternion.LookRotation(focus - pos, Vector3.up);
            }
            camera.transform.SetPositionAndRotation(pos, view);
        }
    }
}
