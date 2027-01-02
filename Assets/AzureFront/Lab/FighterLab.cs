using AzureFront.Flight;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    public sealed partial class FighterLab : MonoBehaviour
    {
        internal FighterFlight flight;
        HudArmament stores;
        HudContacts contacts;
        HudActions actions;
        int sortieKit;
        GunneryView explosions;
        ImpactMark scar;
        CombatAudioBridge combatAudio;
        internal Camera chase;
        internal Label readout;
        internal bool review;
        internal VisualElement overlay;
        MapView map;
        ITerrain terrain => map ? map.Terrain : null;
        PanelSettings panel;
        HudSettings settings;
        Label controls, title, attitude;
        FighterGuidance guidance;
        FighterModel model;
        VisualElement cues;
        Vector2 commandPoint, nosePoint;
        bool showCommand, showNose;
        Vector3 start;
        float heading, throttleAxis, next;
        bool help = true, crashed;
        bool World => map;

        string callsign;
        VehicleSpec vehicle;
        VisualElement blackout;
        PilotVision vision;
        bool pullUp;
        float steering;
        System.Func<Vector3, float> ground;
        FlightRecorder recorder;
        Network.FighterStream formation;
        AircraftMotion wingman;
        Transform remote;
        FighterModel remoteModel;
        int restartId;

        internal void JoinFormation(Shapes art, bool guest)
        {
            var offset = Quaternion.Euler(0, heading, 0) * new Vector3(55, 0, -85);
            flight.predicted = new AircraftMotion(flight.solver, guest ? start + offset : start, heading);
            wingman = new AircraftMotion(new StationFlight(flight.solver.data), guest ? start : start + offset, heading);
            wingman.solver.Prepare();
            formation = new Network.FighterStream(guest, World ? map.Definition.SessionKey : gameObject.scene.name, vehicle.id, flight.predicted, wingman);
            remote = new GameObject("Wingman").transform;
            remoteModel = new FighterModel(remote, art, vehicle.model, flight.solver.data);
            remote.gameObject.SetActive(false);
            flight.body.isKinematic = true;
            flight.body.interpolation = RigidbodyInterpolation.None;
            SyncFlight();
        }

        void SyncFlight()
        {
            var motion = flight.predicted;
            flight.body.position = motion.position;
            flight.body.rotation = motion.rotation;
            flight.body.mass = Systems.MassProperties(flight.solver.state).mass;
            flight.command = motion.command.stick;
            crashed = motion.crashed;
            remote.gameObject.SetActive(formation.Connected && !wingman.crashed);
            remote.SetPositionAndRotation(wingman.position, wingman.rotation);
        }

        int formationTick;
        void FormationStep()
        {
            const float dt = SimulationTime.Step;
            if (!crashed && !Systems.Locked)
            {
                flight.command.power = Mathf.Clamp01(flight.command.power + throttleAxis * flight.solver.data.throttle_per_s * dt);
                flight.command.axes = guidance.Command(flight, dt);
            }
            formationTick++;
            formation.Step(AirCommand.Sample(Systems, flight.command, restartId));
            SyncFlight();
        }
        FlightSystems Systems => flight.solver.systems;

        float Surface(Vector3 p)
        {
            if (terrain != null)
            {
                float height = terrain.Height(p);
                if (height > 0) return height;
            }
            if (!World && Mathf.Abs(p.x) < 36 && Mathf.Abs(p.z) < 2000) return 1;
            return float.NegativeInfinity;
        }

        internal void Initialize(Shapes art, MapView world, VehicleSpec vehicle)
        {
            this.vehicle = vehicle;
            callsign = vehicle.label;
            actions = GetComponent<HudActions>();
            guidance = new FighterGuidance { Direct = !vehicle.fbw.enabled };
            map = world;
            chase = new TestRange(art, map).Camera;
            var plane = new GameObject(callsign);
            var body = plane.AddComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.Interpolate;
            flight = new FighterFlight(body, vehicle.Plane());
            flight.solver.Prepare();
            ground = Surface;
            if (!World)
            {
                art.Part(null, "Test runway", Vector3.zero, new Vector3(72, 2, 4000), "454B50");
                for (int i = -49; i <= 49; i++)
                    art.Part(null, "Centerline", new Vector3(0, 1.015f, i * 40), new Vector3(.5f, .02f, 15), "F1F1E9");
            }
            model = new FighterModel(plane.transform, art, vehicle.model, flight.solver.data);
            start = World ? map.Definition.Start(0,0) : Vector3.zero;
            stores = new HudArmament(art, chase, new Match.LocalCombat(terrain, start, aircraft: flight), flight);
            stores.simulation.world.RecordSounds = true;
            explosions = new GunneryView(art, chase, false);
            scar = new ImpactMark(plane.transform, art, .47f);
            stores.ops.airframe.damaged += OnAirframeHit;
            combatAudio = new CombatAudioBridge(chase, true);
            combatAudio.Configure(vehicle,flight.solver);
            heading = World ? map.Definition.entries[0].yaw : 0;
            Restart();

            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("HudTheme");
            var host = new GameObject("Fighter display");
            host.SetActive(false);
            host.transform.SetParent(transform, false);
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = panel;
            host.SetActive(true);
            overlay = document.rootVisualElement;
            overlay.style.unityFontDefinition = FontDefinition.FromFont(Resources.Load<Font>("Airborne"));
            cues = new VisualElement { pickingMode = PickingMode.Ignore };
            cues.StretchToParentSize();
            cues.generateVisualContent += DrawCues;
            overlay.Add(cues);
            overlay.styleSheets.Add(Resources.Load<StyleSheet>("HudFlight"));
            HudLayout.Mount("HudAircraft",overlay);
            title = overlay.Q<Label>("title");
            readout = overlay.Q<Label>("readout");
            attitude = overlay.Q<Label>("attitude");
            controls = overlay.Q<Label>("controls");
            contacts = new HudContacts(overlay);
            settings = new HudSettings(overlay, true);
            host.AddComponent<HudPerformance>().Attach(overlay, false);
            blackout = new VisualElement { pickingMode = PickingMode.Ignore };
            blackout.StretchToParentSize();
            blackout.style.backgroundColor = Color.black;
            blackout.style.opacity = 0;
            overlay.Add(blackout);
            vision = new PilotVision(chase);
            OnApplicationFocus(Application.isFocused);
        }

        void OnAirframeHit(int damage, Vector3 point)
        {
            if (damage <= 0) return;
            var body = flight.body;
            scar.Hit(Quaternion.Inverse(body.rotation) * (point - body.position));
            explosions.Scatter(point, body.linearVelocity, 1);
        }

        void Restart()
        {
            flight.body.isKinematic = false;
            flight.Spawn(start, heading);
            stores.ops.Reset();
            stores.ClearEffects();
            scar.Reset();
            explosions.ClearFragments();
            cannonHeld = false;
            combatAudio.Reset();
            crashed = pullUp = false;
            combatAudio.Warning(false);
            steering = 0;
            throttleAxis = next = 0;
            guidance.Reset(flight.body.rotation);
            model.Show(flight.solver);
        }

        void OnApplicationFocus(bool focus)
        {
            if (settings == null) return;
            guidance.Suspend();
            throttleAxis = 0;
            bool grab = focus && !settings.Editing;
            UnityEngine.Cursor.lockState = grab ? CursorLockMode.Locked : CursorLockMode.None;
            UnityEngine.Cursor.visible = !grab;
        }

        bool cannonHeld;
        internal void ReadInput()
        {
            cannonHeld = false;
            var k = actions;
            throttleAxis = steering = 0;
            Systems.braking = false;

            bool esc = k.Pressed("Back"), toggle = k.Pressed("Settings");
            if (settings.Editing || toggle)
            {
                if (!settings.Editing) settings.Open();
                else if (toggle || esc || settings.Closing) settings.Close();
                OnApplicationFocus(Application.isFocused);
                return;
            }
            if (k == null || (!Application.isFocused && !LaunchRequest.FighterProbeActive))
            {
                guidance.Suspend();
                return;
            }
            if (esc) { FlightLab.ReturnToMenu(); return; }
            if (formation == null && (k.Pressed("ChangeRange") || k.Pressed("ChangeWorld")))
            {
                LaunchRequest.Switch(Scenario.Fighter, vehicle, map, k.Pressed("ChangeWorld"));
                return;
            }

            if (k.Pressed("Restart"))
            {
                if (formation != null)
                {
                    flight.predicted.Reset(++restartId);
                    SyncFlight();
                    guidance.Reset(flight.body.rotation);
                    return;
                }
                sortieKit = k.Held("Alternate") ? (sortieKit + 1) % (Systems.uniformKits.Length + 1) : 0;
                Restart();
                if (sortieKit > 0)
                {
                    Systems.Rearm(Systems.uniformKits[sortieKit - 1]);
                    Systems.Balance(flight.body, flight.solver.state);
                    model.Show(flight.solver);
                }
                return;
            }
            if (Systems.Locked && !crashed) { guidance.Suspend(); return; }
            if (formation == null && k.Pressed("Recorder"))
            {
                if (recorder == null) recorder = new FlightRecorder(callsign);
                else { recorder.Dispose(); recorder = null; }
            }
            if (k.Pressed("Gear") && !Systems.gearBroken) Systems.gearDown = !Systems.gearDown;
            if (Systems.profile.carrier)
            {
                if (k.Pressed("LaunchBar")) Systems.launch = !Systems.launch;
                if (k.Pressed("Hook")) Systems.hook = !Systems.hook;
            }
            if (Systems.profile.highLift && k.Pressed("Flaps")) Systems.flapMode = Systems.mechanism.NextFlap(Systems.flapMode);
            if (k.Pressed("Engine")) Systems.off = !Systems.off;
            if (k.Pressed("BurnerOrFeather"))
            {
                if (Systems.profile.prop) Systems.feather = !Systems.feather;
                else if (Systems.profile.afterburner > 0) Systems.burner = !Systems.burner;
            }
            if (Systems.profile.prop)
                Systems.propPitch = Mathf.Clamp(Systems.propPitch + Time.deltaTime * ((k.Held("PitchIncrease") ? 1 : 0) - (k.Held("PitchDecrease") ? 1 : 0)), .45f, 1);
            if (Systems.profile.vectorAngle > 0)
                Systems.vector = Mathf.Clamp01(Systems.vector + Time.deltaTime * ((k.Held("VectorUp") ? 1 : 0) - (k.Held("VectorDown") ? 1 : 0)));
            if (formation == null && !crashed && !Systems.Locked)
            {
                contacts.SandboxInput(stores.ops);
                stores.Input(k, flight.body.position, flight.body.rotation);
            }
            if (formation == null && k.Pressed("Jettison"))
                for (int i = 0; i < Systems.released.Length; i++) if (Systems.Drop(i)) break;
            cannonHeld = k.Held("Cannon");
            Systems.braking = k.Held("Brakes");
            steering = (k.Held("YawRight") ? 1 : 0) - (k.Held("YawLeft") ? 1 : 0);
            if (k.Pressed("Help")) help = !help;
            throttleAxis = (k.Held("ThrottleUp") ? 1 : 0) - (k.Held("ThrottleDown") ? 1 : 0);
            guidance.Read(k, Mouse.current, flight.body.rotation * Vector3.forward);
        }

        bool GroundStrike()
        {
            if (Systems.clearance <= 1) return true;
            var body = flight.body;
            foreach (var local in model.extremities)
            {
                Vector3 point = body.position + body.rotation * local;
                if (point.y <= Mathf.Max(0, Surface(point))) return true;
            }
            return false;
        }

        internal void Step()
        {
            if (formation != null) { FormationStep(); return; }
            if (crashed) return;
            if (Systems.Locked)
            {
                throttleAxis = steering = 0;
                Systems.braking = false;
            }
            var p = flight.body.position;
            var sys = Systems;
            sys.Detail(0, true, 0);
            sys.clearance = p.y - Mathf.Max(0, Surface(p));
            var future = p + flight.body.linearVelocity * 3;
            pullUp = !sys.Extended && future.y < Mathf.Max(0, Surface(future)) + 18 && flight.body.linearVelocity.y < -4;
            combatAudio.Warning(pullUp);
            if (GroundStrike() || !stores.simulation.AircraftTick(!World, cannonHeld))
            {
                combatAudio.Warning(false);
                crashed = true;
                stores.ClearEffects();
                stores.simulation.world.frame.traces.Clear();
                flight.body.isKinematic = true;
                return;
            }
            float dt = Time.fixedDeltaTime;
            flight.command.power = Mathf.Clamp01(flight.command.power + throttleAxis * flight.solver.data.throttle_per_s * dt);
            flight.command.axes = guidance.Command(flight, dt);
            flight.Tick(dt);
            WheelContact.Step(flight, ground, steering, dt, !World);
            recorder?.Write(flight, guidance.Demand, dt);
        }

        internal void Follow() => guidance.Follow(chase, flight.body.transform, terrain);

        bool Project(Vector3 direction, out Vector2 pixel)
        {
            var local = chase.transform.InverseTransformDirection(direction);
            pixel = Vector2.zero;
            if (local.z <= 0) return false;
            var p = chase.WorldToScreenPoint(chase.transform.position + direction * 1000);
            pixel = new(p.x, Screen.height - p.y);
            return p.x > 0 && p.x < Screen.width && p.y > 0 && p.y < Screen.height;
        }

        void DrawCues(MeshGenerationContext ctx)
        {
            if (crashed || settings.Editing || review) return;
            var pen = ctx.painter2D;
            float scale = Mathf.Max(.55f, settings.Style.Scale);
            pen.strokeColor = settings.Style.Ink;
            pen.lineWidth = 1.6f * scale;
            if (showCommand)
            {
                pen.BeginPath();
                for (int i = 0; i <= 36; i++)
                {
                    float theta = i * Mathf.PI / 18;
                    var pt = commandPoint + new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * 11 * scale;
                    if (i == 0) pen.MoveTo(pt);
                    else pen.LineTo(pt);
                }
                pen.Stroke();
            }
            if (!showNose) return;
            pen.BeginPath();
            pen.MoveTo(nosePoint + new Vector2(-7, 2) * scale);
            pen.LineTo(nosePoint + Vector2.down * 2 * scale);
            pen.LineTo(nosePoint + Vector2.up * 3 * scale);
            pen.LineTo(nosePoint + Vector2.down * 2 * scale);
            pen.LineTo(nosePoint + new Vector2(7, 2) * scale);
            pen.Stroke();
        }

        internal void Present()
        {
            if (review) return;
            Follow();
            combatAudio.Aircraft(flight,crashed,formation?.Connected == true ? wingman : null,
                formation == null ? stores.ops : null);
            if (formation == null)
            {
                if (!crashed) stores.DrawModels(false);
                scar.Present();
                var world = stores.simulation.world;
                combatAudio.Update(world.frame, world.StepIndex, null, false, crashed);
                explosions.Draw(world.frame, 0, false, world.StepIndex);
            }
            else
            {
                if (formation.Connected) remoteModel.Show(wingman.solver);
                combatAudio.Update(stores.simulation.world.frame,formationTick,null,false,false);
            }
            model.Show(flight.solver);
            vision.Draw(Systems.pilot, crashed, blackout);
            contacts.Begin(chase, settings.Style);
            if (!crashed && formation == null) contacts.Capture(stores);
            else if (!crashed && formation.Connected && !wingman.crashed)
                contacts.Vehicle(vehicle, wingman.position, wingman.rotation * Vector3.forward);
            contacts.End();
            showNose = guidance.Assisted && Project(flight.body.transform.forward, out nosePoint);
            showCommand = guidance.Assisted && Project(guidance.Target, out commandPoint);
            cues.MarkDirtyRepaint();
            var rb = flight.body;
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + .08f;
            var style = settings.Style;
            float size = Mathf.Min(Mathf.Min(Screen.width / 1130f, Screen.height / 660f), Mathf.Max(.55f, style.Scale));
            void Format(Label label, int points, string id)
            {
                style.Item(id).Place(label,Screen.width,Screen.height,1);
                label.style.color = style.Ink;
                label.style.fontSize = points * size;
                label.style.backgroundColor = style.LightPanel ? new Color(.92f, .96f, 1, .8f) : new Color(.025f, .075f, .11f, .68f);
            }
            Format(title, 17, "title");
            Format(readout, 22, "readout");
            Format(attitude, 18, "attitude");
            Format(controls, 15, "controls");
            settings.Layout(true);
            controls.visible = help && !settings.Editing;
            controls.text = "W S  PITCH   A D  ROLL   Q E  YAW   SHIFT CTRL  POWER   L  AOA   I  MODE   G  GEAR   B  BRAKE   F  FLAPS   R  RESET   H  HELP\nN NEXT   K FIRE   Z FLARE   O RADAR   Y DRONE   U INBOUND   P REARM   ALT P LOAD   ALT R KIT";
            if (guidance.Direct) controls.text = controls.text.Replace("L  AOA   I  MODE   ", "");
            if (formation != null) controls.text = "FORMATION   W S PITCH   A D ROLL   Q E YAW   SHIFT CTRL POWER   I MODE   G GEAR   R RESET   ESC MENU";
            if (controls.visible) controls.text += "\nHOLD LMB  ORBIT   RMB  RECENTER   WHEEL  ZOOM";
            var sys = Systems;
            string gear = sys.gearBroken ? "LOST" : sys.Extended ? "DOWN" : sys.gear == 0 ? "UP" : $"{sys.gear:P0}";
            string flap = !sys.profile.highLift ? "N/A" : sys.flapMode == 0 ? "AUTO" : sys.flapMode == 1 ? "UP" : "DOWN";
            var scheme = guidance.Direct ? "DIRECT KEYBOARD" : FighterGuidance.Name(FighterGuidance.Mode) +
                $"   FBW {vehicle.fbw.assist:P0}   AOA {(guidance.Limit ? "ON" : "OFF")}";
            title.text = callsign + "   /   " + scheme + $"\nGEAR {gear}   FLAPS {flap}   FUEL {sys.FuelFraction:P0}" +
                (sys.off ? "   ENGINE OFF" : sys.feather ? "   FEATHER" : sys.burner ? "   AB" : "") +
                (formation == null && vehicle.cannon?.capacity > 0 ? $"   GUN {sys.rounds}" : "") +
                (pullUp ? "   PULL UP" : "") + (recorder != null ? "   REC" : "") + "\n" + (formation == null ? stores.Status : "FORMATION   /   " + formation.Status);
            var v = flight.Velocity;
            var a = flight.solver.state;
            float bank = Mathf.DeltaAngle(rb.rotation.eulerAngles.z, 0);
            string incidence = v.magnitude < 5 ? "--" : $"{a[flight.solver.left].alpha:F1}  /  {a[flight.solver.right].alpha:F1}";
            attitude.text = $"{sys.load:F1} G    BANK  {bank:+0;-0;0}    VS  {v.y:+0;-0;0} M/S\nWING AOA  {incidence}";
            int jet = flight.solver.engine;
            string spool = sys.profile.prop ? $"PROP {a[jet].rpm:F0} RPM"
                : $"THRUST {a[jet].spool * 100:F0} / {a[flight.solver.lastEngine].spool * 100:F0}%";
            readout.text = crashed ? "IMPACT   /   R TO RESTART" :
                $"{v.magnitude * 3.6f:F0} KM/H     {rb.position.y:F0} M     POWER {flight.command.power * 100:F0}%     {spool}";
        }


        void OnDestroy()
        {
            if (stores != null) stores.ops.airframe.damaged -= OnAirframeHit;
            stores?.Dispose();
            vision?.Dispose();
            formation?.Dispose();
            wingman?.solver.Dispose();
            recorder?.Dispose();
            explosions?.Dispose();
            combatAudio?.Dispose();
            flight?.solver.Dispose();
            if (panel) Destroy(panel);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
        }
    }
}
