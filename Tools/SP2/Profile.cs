using System;
using System.IO;
using System.Linq;
using Assets.Scripts.Craft;
using Assets.Scripts.Craft.Parts.Modifiers;
using Assets.Scripts.Flight;
using UnityEngine;

// Passive during normal play. Only the explicit solo launch owns controls.
public sealed class FlightProfile : MonoBehaviour
{
    static readonly string[] Tests = { "neutral", "pitch", "roll", "yaw" };
    readonly float[] speeds = { 110, 150, 240 };
    AircraftScript craft;
    JWingScript[] wings;
    StreamWriter trace, sections, tunnel;
    string folder, expected;
    bool map, observe, launched, done, saved;
    float start, clock, next, stick, roll, yaw;
    int trial = -1, step, parts;
    Vector3 previous;

    void Start()
    {
        var args = Environment.GetCommandLineArgs();
        map = args.Contains("-afMap");
        observe = args.Contains("-afObserve");
        if (!map && !observe) return;
        Application.runInBackground = true;
        start = Time.realtimeSinceStartup;
        expected = File.ReadAllText(Path.Combine(Application.persistentDataPath, "FlightRecorder", "request.txt")).Trim();
    }

    void Update()
    {
        if ((!map && !observe) || launched || done) return;
        var scene = Assets.Scripts.Game.Instance.SceneManager;
        if (Time.realtimeSinceStartup - start < 4 || !scene.InMenuScene || scene.SceneTransitionInProgress) return;
        launched = true;
        scene.LoadFlight(null, "__editor__.xml");
    }

    void Open(AircraftScript a)
    {
        craft = a;
        parts = a.Parts.Count;
        clock = next = 0;
        previous = a.Velocity;
        wings = a.Wings.OfType<JWingScript>().ToArray();
        folder = Path.Combine(Application.persistentDataPath, "FlightRecorder", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-ffff") + "-" + a.GetInstanceID());
        Directory.CreateDirectory(folder);
        Debug.Log("AF profile output " + folder);
        trace = new StreamWriter(Path.Combine(folder, "flight.csv"));
        trace.WriteLine("trial,axis,t,speed,air,h,vy,nose,bank,alpha,p,r,y,g,pitch,roll,yaw,power,gear,flaps,fuel,dragNative");
        sections = new StreamWriter(Path.Combine(folder, "wings.csv"));
        sections.WriteLine("trial,t,part,slices,area,flow,alphaRaw,effRaw,alphaZeroRaw,slopeRaw,liftMaxRaw");
        Snapshot(a);
        if (!map) return;
        tunnel = new StreamWriter(Path.Combine(folder, "sweep.csv"));
        tunnel.WriteLine("speed,alpha,step,air,measuredAlpha,g,ax,pitchAccel,density,dragNative");
        var input = Assets.Scripts.Game.Inputs;
        a.Controls.SetInputOverride(input.Pitch, () => -stick);
        a.Controls.SetInputOverride(input.Roll, () => roll);
        a.Controls.SetInputOverride(input.Yaw, () => yaw);
        a.Controls.SetInputOverride(input.Throttle, () => .6f);
    }

    void Snapshot(AircraftScript a)
    {
        var inv = Quaternion.Inverse(Quaternion.Euler(a.Rotation));
        var origin = a.Position;
        var scale = Assets.Scripts.GameWorld.Instance.MassScale;
        File.WriteAllLines(Path.Combine(folder, "craft.txt"), new[]{
            a.Aircraft.Name, map?"map":"passive",
            FormattableString.Invariant($"parts={parts} wings={wings.Length} massNative={a.CurrentMass} massScale={scale} dt={Time.fixedDeltaTime}"),
            FormattableString.Invariant($"fuel={a.Fuel} airDensity={a.AtmosphereSample.AirDensity} sound={a.AtmosphereSample.SpeedOfSound}")});
        using (var bodies = new StreamWriter(Path.Combine(folder, "bodies.csv")))
        {
            bodies.WriteLine("id,massNative,x,y,z,Ix,Iy,Iz,qx,qy,qz,qw");
            foreach (var body in a.Bodies)
            {
                var rb = body.RigidBody;
                if (rb == null || body.IsDebris || !body.ConnectedToMainCockpit) continue;
                var pos = inv * (rb.worldCenterOfMass - origin);
                var inertia = rb.inertiaTensor;
                var q = inv * rb.rotation * (rb.PhysxRigidBody ? rb.PhysxRigidBody.inertiaTensorRotation : Quaternion.identity);
                bodies.WriteLine(FormattableString.Invariant($"{body.Id},{rb.mass},{pos.x},{pos.y},{pos.z},{inertia.x},{inertia.y},{inertia.z},{q.x},{q.y},{q.z},{q.w}"));
            }
        }

    }

    // Read solved wing sections without scheduling jobs or modifying their buffers.
    void Wings(float t)
    {
        foreach (var wing in wings)
        {
            if (!wing || !wing.PhysicsInitialised) continue;
            var solver = wing.Physics;
            var flow = solver.SliceAeroData;
            var polar = solver.SlicePolars;
            var geometry = solver.SliceData;
            if (!flow.IsCreated || !polar.IsCreated || !geometry.IsCreated) continue;
            int n = Math.Min(flow.Length, Math.Min(geometry.Length, polar.Length));
            float area = 0, speed = 0, alpha = 0, eff = 0, zero = 0, slope = 0, max = 0;
            for (int j = 0; j < n; j++)
            {
                float w = geometry[j].spanWidth * geometry[j].chordLength;
                area += w;
                speed += flow[j].freeStreamSpeed * w;
                alpha += flow[j].alpha * w;
                eff += flow[j].effectiveAlpha * w;
                zero += polar[j].alphaZero * w;
                slope += polar[j].liftGradient * w;
                max += polar[j].stallPositive.liftMax * w;
            }
            if (area <= 0) continue;
            sections.WriteLine(FormattableString.Invariant($"{trial},{t:F3},{wing.PartScript.Part.Id},{n},{area:F4},{speed / area:F3},{alpha / area:F6},{eff / area:F6},{zero / area:F6},{slope / area:F5},{max / area:F4}"));
        }
    }

    void ResetPose(float speed)
    {
        var q = Quaternion.Euler(0, 50, 0);
        craft.Rotation = q.eulerAngles;
        craft.GlobalPosition += Vector3.up * (3000 - craft.Altitude);
        foreach (var body in craft.Bodies)
            if (body.RigidBody != null && !body.RigidBody.isKinematic) body.RigidBody.angularVelocity = Vector3.zero;
        previous = q * Vector3.forward * speed;
        craft.SetVelocity(previous, true);
        Physics.SyncTransforms();
    }

    void Sample(float t, float dt)
    {
        var c = craft.Controls;
        var v = craft.Velocity;
        var q = Quaternion.Euler(craft.Rotation);
        var inv = Quaternion.Inverse(q);
        var w = inv * craft.AngularVelocity * Mathf.Rad2Deg;
        var air = inv * (v - craft.WindVelocity);
        float alpha = Mathf.Atan2(-air.y, air.z) * Mathf.Rad2Deg;
        float g = Vector3.Dot((v - previous) / dt - Physics.gravity, q * Vector3.up) / 9.81f;
        float nose = Mathf.Asin(Mathf.Clamp((q * Vector3.forward).y, -1, 1)) * Mathf.Rad2Deg;
        float bank = Mathf.Atan2(-(q * Vector3.right).y, (q * Vector3.up).y) * Mathf.Rad2Deg;
        previous = v;
        if (!map && t < next) return;
        next = t + .049f;
        string axis = map ? Tests[trial % 4] : "manual";
        trace.WriteLine(FormattableString.Invariant($"{trial},{axis},{t:F3},{v.magnitude:F3},{air.magnitude:F3},{craft.Altitude:F2},{v.y:F3},{nose:F3},{bank:F3},{alpha:F3},{-w.x:F3},{-w.z:F3},{w.y:F3},{g:F3},{-c.Pitch:F3},{c.Roll:F3},{c.Yaw:F3},{c.Throttle:F3},{(c.LandingGearDown ? 1 : 0)},{c.Flaps:F3},{craft.Fuel:F2},{craft.TotalDragForceMagnitude:F4}"));
        if (step % (map ? 10 : 50) == 0 && t > .05f) Wings(t);
        if (step % 200 == 0) { trace.Flush(); sections.Flush(); }
    }

    void FixedUpdate()
    {
        if (done) return;
        try { Tick(); }
        catch (Exception ex) { Debug.LogException(ex); Finish(false); }
    }

    void Tick()
    {
        if ((map || observe) && !launched) return;
        if (!Assets.Scripts.Game.Instance.SceneManager.InFlightScene) { if (trace != null) Close(); return; }
        var scene = FlightSceneScript.Instance;
        var player = scene ? scene.LocalPlayer : null;
        var a = player == null ? null : player.Aircraft;
        if (trace != null && (!a || a != craft))
        {
            if (map || observe) { Finish(false); return; }
            Close();
        }
        if (!a || !a.GenerationComplete || player.IsLoadingCraft) return;
        if (trace == null)
        {
            if ((map || observe) && a.Aircraft.Name != expected) { Debug.LogError("Unexpected editor craft"); Finish(false); return; }
            Open(a);
        }
        float dt = Time.fixedDeltaTime;
        if (!map)
        {
            if (!saved && clock >= 1) { Snapshot(a); saved = true; }
            Sample(clock, dt); clock += dt; step++;
            if (observe && clock >= 4) Finish(true);
            return;
        }
        if (a.Parts.Count != parts) { Finish(false); return; }
        Time.timeScale = 4;
        clock += dt;
        if (clock < 1) return;
        if (trial < 0) { trial = 0; ResetPose(speeds[0]); step = 0; }
        var ctrl = a.Controls;
        ctrl.LandingGearDown = false;
        ctrl.ParkingBrake = false;
        ctrl.Flaps = ctrl.Brake = 0;
        ctrl.Throttle = .6f;
        if (clock < 5) return;
        if (!saved) { Snapshot(a); saved = true; }
        if (trial >= speeds.Length * 4) { Sweep(dt); return; }
        float t = step * dt;
        if (step == 0) ResetPose(speeds[trial / 4]);
        int axis = trial % 4;
        bool hold = t >= .5f && t < 2.5f;
        stick = axis == 1 && hold ? 1 : 0;
        roll = axis == 2 && hold ? (t < 1.6f ? 1 : -1) : 0;
        yaw = axis == 3 && hold ? 1 : 0;
        ctrl.Pitch = -stick; ctrl.Roll = roll; ctrl.Yaw = yaw;
        Sample(t, dt);
        if (++step * dt < 3.49f) return;
        step = 0;
        trial++;
    }

    // Hold body-relative inflow. Read the next native physics step before resetting it.
    readonly float[] angles = { -4, 0, 4, 8, 12, 16, 20, 24, 0 };
    Quaternion lastFrame;
    void Sweep(float dt)
    {
        int point = trial - speeds.Length * 4;
        float speed = speeds[point / angles.Length], angle = angles[point % angles.Length];
        var a = craft;
        var c = a.Controls;
        c.Pitch = c.Roll = c.Yaw = stick = roll = yaw = 0;
        if (step == 0) ResetPose(speed);
        if (step > 0)
        {
            var inv = Quaternion.Inverse(lastFrame);
            // The craft velocity cache can still contain our imposed value here.
            float mass = 0;
            Vector3 momentum = Vector3.zero;
            foreach (var body in a.Bodies)
            {
                var rb = body.RigidBody;
                if (rb == null || !body.ConnectedToMainCockpit || rb.isKinematic) continue;
                mass += rb.mass;
                momentum += rb.velocity * rb.mass;
            }
            if (mass <= 0) throw new InvalidDataException("No dynamic body");
            var velocity = momentum / mass;
            var accel = inv * ((velocity - previous) / dt - Physics.gravity);
            var flow = inv * (velocity - a.WindVelocity);
            float pitch = -(inv * a.AngularVelocity).x * Mathf.Rad2Deg / dt;
            float measured = Mathf.Atan2(-flow.y, flow.z) * Mathf.Rad2Deg;
            tunnel.WriteLine(FormattableString.Invariant($"{speed},{angle},{step},{flow.magnitude:F3},{measured:F3},{accel.y / 9.81f:F4},{accel.z:F3},{pitch:F3},{a.AtmosphereSample.AirDensity:F4},{a.TotalDragForceMagnitude:F4}"));
        }
        if (step >= 40)
        {
            step = 0;
            if (++trial == speeds.Length * (4 + angles.Length)) Finish(true);
            return;
        }
        lastFrame = Quaternion.Euler(a.Rotation);
        previous = lastFrame * Quaternion.Euler(angle, 0, 0) * Vector3.forward * speed + a.WindVelocity;
        foreach (var body in a.Bodies)
            if (body.RigidBody != null && !body.RigidBody.isKinematic) body.RigidBody.angularVelocity = Vector3.zero;
        a.SetVelocity(previous, true);
        step++;
    }

    void Close()
    {
        trace?.Dispose(); sections?.Dispose(); tunnel?.Dispose(); saved = false;
        trace = sections = null;
        craft = null; step = 0;
    }
    void Finish(bool ok)
    {
        done = true;
        Close();
        if (folder != null) File.WriteAllText(Path.Combine(folder, "status"), ok ? "complete" : "interrupted");
        if (map || observe) { Time.timeScale = 1; Application.Quit(); }
    }
    void OnDestroy() { Close(); }
    void OnApplicationQuit() { Close(); }
}
