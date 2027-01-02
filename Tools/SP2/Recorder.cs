using System.IO;
using System.Linq;
using Assets.Scripts.Craft;
using Assets.Scripts.Flight;
using Assets.Scripts.Mods;
using UnityEngine;
public sealed class RecorderMod : GameMod
{
    static readonly RecorderMod instance = GetModInstance<RecorderMod>();
    protected override void OnModInitialized()
    {
        Debug.Log("AF recorder initialized");
        var root = new GameObject("SP2 Flight Recorder");
        Object.DontDestroyOnLoad(root);
        if (System.Environment.GetCommandLineArgs().Contains("-afGeometry")) root.AddComponent<GeometryExport>();
        else if (System.Environment.GetCommandLineArgs().Contains("-afRecorder")) root.AddComponent<Recorder>();
        else root.AddComponent<FlightProfile>();
    }
}

public class Recorder : MonoBehaviour
{
    string dir;
    bool launched, ready;
    float start;
    void Log(object x) { File.AppendAllText(dir + "status", x + "\n"); }
    void Start()
    {
        Application.runInBackground = true;
        var args = System.Environment.GetCommandLineArgs();
        recon = args.Contains("-afRecon");
        if (args.Contains("-afExtras")) index = 23;
        dir = Path.Combine(Application.persistentDataPath, "FlightRecorder", System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")) + "/";
        Directory.CreateDirectory(dir);
        Debug.Log("AF recorder output " + dir);
        start = Time.realtimeSinceStartup;
    }
    bool Ready()
    {
        var game = Assets.Scripts.Game.Instance;
        if (!launched && Time.realtimeSinceStartup - start > 4 && game.SceneManager.InMenuScene && !game.SceneManager.SceneTransitionInProgress)
        {
            launched = true;
            game.SceneManager.LoadFlight(null, recon ? "XFA Recon.xml" : "XFA Seablade 6.1.xml");
        }
        if (!launched || !game.SceneManager.InFlightScene || !FlightSceneScript.Instance) return false;
        var p = FlightSceneScript.Instance.LocalPlayer;
        return p != null && p.Aircraft && p.Aircraft.GenerationComplete && !p.IsLoadingCraft;
    }
    AircraftScript a;
    Card k;
    int index = -1, old;
    float warm, baseH;
    StreamWriter w;
    bool restart = true;
    bool recon = false;
    void Update()
    {
        if (!ready) { ready = Ready(); if (!ready) return; }
        if (!restart) return;
        restart = false;
        var player = FlightSceneScript.Instance.LocalPlayer;
        old = player.Aircraft ? player.Aircraft.GetInstanceID() : 0;
        player.SpawnAircraft(false);
        warm = 0; a = null;
    }
    void Pose(float height)
    {
        var q = Quaternion.Euler(0, 50, 0);
        a.Rotation = q.eulerAngles;
        a.GlobalPosition += Vector3.up * (height - a.Altitude);
        foreach (var body in a.Bodies) if (body.RigidBody != null && !body.RigidBody.isKinematic) body.RigidBody.angularVelocity = Vector3.zero;
        a.SetVelocity(q * Vector3.forward * k.Initial + Vector3.down * (k.id == 19 ? 3 : 0), true);
        Physics.SyncTransforms();
    }
    void FixedUpdate()
    {
        if (restart || !ready) return;
        float dt = Time.fixedDeltaTime;
        // Each run starts with a fresh native aircraft.
        if (!a)
        {
            a = FlightSceneScript.Instance.LocalPlayer.Aircraft;
            if (!a || a.GetInstanceID() == old || !a.GenerationComplete) { a = null; return; }
            if (a.Parts.Count != (recon ? 74 : 111)) { Log("wrong craft " + a.Parts.Count); enabled = false; return; }
            k = new Card { recon = recon, id = Card.Order[++index] };
            Log($"starting {recon} {k.id} {a.Altitude} {a.Fuel} flaps {a.RequiresFlapsSlider}");
            var i = Assets.Scripts.Game.Inputs;
            var ctrl = a.Controls;
            ctrl.SetInputOverride(i.Pitch, () => -k.stick);
            ctrl.SetInputOverride(i.Roll, () => k.roll);
            ctrl.SetInputOverride(i.Yaw, () => k.yaw);
            ctrl.SetInputOverride(i.Throttle, () => k.power);
            ctrl.SetInputOverride(i.Brake, () => k.brake);
            ctrl.SetInputOverride(i.Flaps, () => k.flap);
        }
        Time.timeScale = index < 24 ? 5 : 8;
        if (index >= 24) Time.maximumDeltaTime = .8f;
        var c = a.Controls;
        // Settle on the runway before repositioning airborne starts.
        if (w == null)
        {
            warm += dt;
            if (warm < 1) return;
            if (baseH == 0) baseH = a.Altitude;
            if (!k.Ground && warm < 1 + dt) Pose(3000);
            k.power = k.Ground ? 0 : .6f;
            c.LandingGearDown = k.Ground || k.id == 18 || k.id == 26;
            c.Flaps = k.flap = k.id == 27 || k.id == 17 || k.id == 19 ? 1 : 0;
            c.Throttle = k.power;
            if (warm < (k.Ground ? 2 : 5)) return;
            if (!k.Ground) Pose(3000);
            if (k.id == 19) Pose(baseH + 16);
            if (k.id == 20) a.SetVelocity(Quaternion.Euler(0, 50, 0) * Vector3.forward * 60, true);
            w = new StreamWriter(dir + (recon ? "Recon" : "Seablade") + k.id + ".csv");
            w.WriteLine(Card.Header);
        }
        k.Read(a.Velocity, Quaternion.Euler(a.Rotation), a.AngularVelocity, a.Altitude - (k.Ground ? baseH : 0), dt);
        k.Fly(dt);
        c.ParkingBrake = false; c.Brake = k.brake; c.Pitch = -k.stick; c.Roll = k.roll; c.Yaw = k.yaw; c.Throttle = k.power; c.Flaps = k.flap; c.LandingGearDown = k.gear;
        k.Write(w, a.Fuel);
        k.t += dt;
        if (k.t >= k.Duration || k.h < -4 || (!k.Ground && k.h < 300))
        {
            Log($"end {k.id} {k.t:F2} {k.speed:F1} {k.h:F1} {a.Parts.Count} {c.Flaps}");
            w.Dispose(); w = null;
            if (index == Card.Order.Length - 1) { enabled = false; Time.timeScale = 1; Log("complete"); Application.Quit(); }
            else restart = true;
        }
    }
    void OnDestroy() { w?.Dispose(); Time.timeScale = 1; }
}
