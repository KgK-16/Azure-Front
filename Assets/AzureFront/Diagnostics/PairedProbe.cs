#if UNITY_EDITOR
using AzureFront.Flight;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;

// Identical pilot schedule and body-axis conventions in both simulators.
public sealed class Card
{
    public static readonly int[] Order = { 6, 7, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 1, 2, 3, 4, 5, 8, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32 };
    public int id;
    public bool recon;
    public float t, h, speed, vy, nose, bank, heading, alpha, slip, p, r, y, power, stick, roll, yaw, flap, brake, dist, g;
    public bool gear;
    float integral;
    Vector3 prev;
    public float Cruise => recon ? 125 : 150;
    public float Approach => recon ? 78 : 101;
    public float Initial => id == 28 ? 240 : id >= 29 && id <= 31 ? Approach * (1 + .25f * (id - 29)) : id == 32 ? Cruise : id >= 25 ? Approach : id == 16 ? 0 : id == 20 ? 60 : id == 19 ? Approach : id == 13 || id == 21 || id == 22 ? 240 :
        id == 14 || id == 15 || id == 23 ? (recon ? 85 : 110) : id == 24 ? (recon ? 95 : 115) : Cruise;
    public bool Ground => id == 16 || id == 19 || id == 20;
    static readonly float[] Seconds = new float[] { 0, 30, 120, 25, 25, 40, 6, 6, 36, 6, 6, 10, 15, 15, 10, 16, 35, 16, 16, 25, 22, 6, 6, 6, 6, 10, 10, 10, 230, 45, 45, 45, 80 };
    public float Duration => Seconds[id];
    public void Read(Vector3 v, Quaternion q, Vector3 omega, float height, float dt)
    {
        h = height; vy = v.y; speed = v.magnitude;
        var local = Quaternion.Inverse(q) * v;
        var rates = Quaternion.Inverse(q) * omega * Mathf.Rad2Deg;
        var f = q * Vector3.forward;
        nose = Mathf.Asin(Mathf.Clamp(f.y, -1, 1)) * Mathf.Rad2Deg;
        bank = Mathf.Atan2(-(q * Vector3.right).y, (q * Vector3.up).y) * Mathf.Rad2Deg;
        heading = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        alpha = Mathf.Atan2(-local.y, local.z) * Mathf.Rad2Deg;
        slip = Mathf.Asin(local.normalized.x) * Mathf.Rad2Deg;
        p = -rates.x; r = -rates.z; y = rates.y;
        g = t == 0 ? 0 : Vector3.Dot((v - prev) / dt + Vector3.up * 9.81f, q * Vector3.up) / 9.81f;
        prev = v;
        if (t > 0) dist += new Vector2(v.x, v.z).magnitude * dt;
    }
    public void Fly(float dt)
    {
        bool hold = t >= .5f && t < 3.5f;
        power = id == 28 || id == 1 || id == 2 || id == 4 || id == 8 || id == 16 ? 1 : id >= 25 || id == 3 || id == 5 || id == 14 || id == 15 || id == 17 || id == 18 || id == 20 ? 0 : .6f;
        gear = Ground || id == 18 || id == 26; flap = id == 27 || id == 17 || id == 19 ? 1 : 0;
        brake = id == 20 ? 1 : 0;
        yaw = id == 10 && hold ? 1 : 0;
        stick = (id == 6 || id == 21) && hold ? 1 : id == 11 && t >= .5f && t < 1.3f ? .65f :
            (id == 14 || id == 15) && t >= .5f && t < 6 ? 1 : 0;
        roll = (id == 7 || id == 22 || id == 23 || id == 24) && hold ? 1 : id == 9 && hold ? (t < 2 ? 1 : -1) : 0;
        if (id >= 28 || id == 1 || id == 2 || id == 3 || id == 4 || id == 5 || id == 8 || id == 16 || id == 19 || id == 15 && t >= 6)
        {
            float target = id >= 29 && id <= 31 ? Mathf.Clamp((speed - Initial) * 1.5f, -45, 15) : id == 4 ? Mathf.Clamp(35 + (speed - Cruise) * .8f, 0, 85) :
                id == 5 ? Mathf.Clamp((speed - Cruise * .8f) * .7f, -45, 15) :
                id == 16 ? 10 : id == 19 ? Mathf.Lerp(-1, -3, Mathf.InverseLerp(3, 10, h)) : 0;
            float error = target - vy;
            integral = Mathf.Clamp(integral + error * dt * .019f, -.7f, .7f);
            stick = Mathf.Clamp(.048f * error + integral - .018f * p, -1, 1);
            roll = Mathf.Clamp(((id == 8 ? 45 : 0) - bank) * .024f - r * .004f, -1, 1);
            if (id == 16 && speed < (recon ? 65 : 85)) { stick = 0; integral = 0; }
            if (id == 19) { power = Mathf.Clamp01(.24f + (Approach - speed) * .05f); if (h < .2f) { power = stick = 0; brake = 1; } }
        }
    }
    public const string Header = "t,h,speed,vy,nose,bank,heading,alpha,slip,p,r,y,g,dist,power,stick,roll,yaw,gear,flap,brake,fuel";
    public void Write(StreamWriter w, float fuel)
    {
        w.WriteLine(System.FormattableString.Invariant($"{t:F3},{h:F3},{speed:F3},{vy:F3},{nose:F3},{bank:F3},{heading:F3},{alpha:F3},{slip:F3},{p:F3},{r:F3},{y:F3},{g:F3},{dist:F3},{power:F3},{stick:F3},{roll:F3},{yaw:F3},{(gear ? 1 : 0)},{flap},{brake},{fuel:F3}"));
    }
}

namespace AzureFront.Lab
{
    public static class PairedProbe
    {
        public static void Run() => Execute(false);
        public static void Profile() => Execute(true);

        static void Execute(bool profile)
        {
            if (!Application.isBatchMode) throw new System.InvalidOperationException();
            var sim = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single).GetPhysicsScene();
            var prior = Physics.simulationMode;
            var old = FighterGuidance.Mode;
            Physics.simulationMode = SimulationMode.Script;
            FighterGuidance.Mode = FighterGuidance.Scheme.Keyboard;
            Directory.CreateDirectory("Logs/SP2");
            try
            {
                bool recon = false;
                foreach (int id in profile ? new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 } : Card.Order)
                {
                    var k = new Card { recon = recon, id = profile ? 12 : id };
                    string file = "Logs/SP2/AF" + (recon ? "Recon" : "Seablade") + id + ".csv";
                    if (profile) file = "Logs/SP2/Pulse" + id + ".csv";
                    using var output = new StreamWriter(file);
                    output.WriteLine(Card.Header);
                    var rb = new GameObject("Paired probe").AddComponent<Rigidbody>();
                    var flight = new FighterFlight(rb, AircraftData.Load(recon ? "ReconFlight" : "TwinFin"));
                    var s = flight.solver;
                    s.Prepare();
                    try
                    {
                        flight.Spawn(Vector3.zero, 50);
                        var guide = new FighterGuidance();
                        guide.Reset(rb.rotation);
                        var sys = s.systems;
                        k.Fly(0);
                        sys.gearDown = k.gear;
                        sys.gear = k.gear ? 1 : 0;
                        sys.flapMode = k.flap > 0 ? 2 : 1;
                        sys.flap = sys.profile.highLift ? k.flap : 0;
                        rb.position = Vector3.up * (k.Ground ? (id == 19 ? 18.5f : 2.5f) : 3000);
                        rb.linearVelocity = rb.rotation * Vector3.forward * (profile ? new[] { 110, 150, 240 }[id / 4] : k.Initial) + Vector3.down * (id == 19 ? 3 : 0);
                        for (int i = 0; i < (profile ? 175 : k.Duration * 50); i++)
                        {
                            k.t = i * .02f;
                            k.Read(rb.linearVelocity, rb.rotation, rb.angularVelocity, rb.position.y - (k.Ground ? 2.5f : 0), .02f);
                            if (profile)
                            {
                                // Match the native recorder's free pulses at 50 Hz.
                                bool hold = i >= 25 && i < 125;
                                k.power = .6f;
                                k.stick = id % 4 == 1 && hold ? 1 : 0;
                                k.roll = id % 4 == 2 && hold ? (i < 80 ? 1 : -1) : 0;
                                k.yaw = id % 4 == 3 && hold ? 1 : 0;
                            }
                            else k.Fly(.02f);
                            k.Write(output, sys.fuel);
                            if (k.h < -4 || (!k.Ground && k.h < 300)) break;
                            sys.braking = k.brake > 0;
                            sys.clearance = rb.position.y;
                            flight.command.power = k.power;
                            guide.Inject(new Vector3(k.stick, k.roll, k.yaw), true);
                            flight.command.axes = guide.Command(flight, .02f);
                            flight.Tick(.02f);
                            if (k.Ground) WheelContact.Step(flight, _ => 0, 0, .02f);
                            sim.Simulate(.02f);
                        }
                    }
                    finally { s.Dispose(); Object.DestroyImmediate(rb.gameObject); }
                }
            }
            finally { FighterGuidance.Mode = old; Physics.simulationMode = prior; }
        }
    }
}
#endif
