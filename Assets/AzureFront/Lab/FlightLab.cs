using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UI = UnityEngine.UIElements;
using AzureFront.Flight;
using AzureFront.Network;
using AzureFront.Combat;

namespace AzureFront.Lab
{
    public sealed partial class FlightLab : MonoBehaviour
    {
        public SpearSetup setup;
        public Material finish;

        LocalLink link;
        Server.FleetHost fleetHost;
        FleetCodec feed;
        HudBattle remotePicture;
        BattleTape tape;
        bool playback;
        int missileRequests, decoyRequests;
        readonly System.Collections.Generic.List<Transform> remoteStores = new();

        void DrawStores()
        {
            int n = mapOpen || (!playback && !link.Connected) ? 0 : feed.storeCount;
            while (remoteStores.Count < n)
                remoteStores.Add(shapes.Part(null, "Remote store", default, Vector3.one, "FFE898", PrimitiveType.Sphere));
            for (int i = 0; i < remoteStores.Count; i++)
            {
                var item = remoteStores[i];
                item.gameObject.SetActive(i < n);
                if (i >= n) continue;
                item.position = feed.stores[i];
                item.localScale = Vector3.one * (i < feed.missileCount ? .85f : 1.4f);
            }
        }

        void TapeError(Exception error)
        {
            Debug.LogError("Recording: " + error.Message);
            tape?.Dispose();
            tape = null;
            if (playback) { enabled = false; Application.Quit(1); }
        }
        UI.PanelSettings errorPanel;

        void LinkFailure(System.Net.Sockets.SocketError code, string port = null)
        {
            string ports = port ?? (duel != null ? "39128-39131" : (39127 + (feed?.seat ?? 0)).ToString());
            string message = $"LOCAL LINK  /  UDP {ports}  /  {code}\nESC TO QUIT";
            Debug.LogError(message);
            if (Application.isBatchMode) { enabled = false; Application.Quit(1); return; }
            errorPanel = ScriptableObject.CreateInstance<UI.PanelSettings>();
            errorPanel.themeStyleSheet = Resources.Load<UI.ThemeStyleSheet>("HudTheme");
            var host = new GameObject("Local link error");
            host.transform.SetParent(transform, false);
            host.SetActive(false);
            var document = host.AddComponent<UI.UIDocument>();
            document.panelSettings = errorPanel;
            host.SetActive(true);
            var label = new UI.Label(message);
            label.style.flexGrow = 1;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.fontSize = 20;
            label.style.color = Color.white;
            label.style.backgroundColor = new Color(.025f, .075f, .11f);
            document.rootVisualElement.Add(label);
        }
        internal PilotCommand pilot;
        internal FlightState[] view = new FlightState[2];
        internal SpearFlight[] ships = new SpearFlight[2];
        SpearModel[] art = new SpearModel[2];
        Transform[] roots = new Transform[2];
        Shapes shapes;
        internal TestRange range;
        Match.LocalCombat simulation;
        HudArmament stores;
        internal FireRange weapons;
        internal CombatFrame combat = new();
        GunneryView effects;
        NavigationSphere navigation;
        bool showCompass = true;
        internal Instruments hud;
        internal int count, ticks, local;
        bool help = true;
        bool headless;
#if UNITY_EDITOR || AF_DIAGNOSTICS
        internal static Action<string[], SpearSetup, FlightState[]> RunBenchmark;
        IRangeProbe probe;
        bool testFjord, testOcean;
        internal Action<bool> Measure;
        bool Probing => probe != null;
        bool HideHud => probe != null && probe.HideHud;
#else
        bool Probing => false;
        bool HideHud => false;
        bool testFjord => false;
        bool testOcean => false;
#endif
        internal FjordMap fjord;
        internal SunriseOcean ocean;
        bool clientView => playback || link != null;
        bool World => fjord || ocean;
        internal bool mapOpen, loading;
        internal Match.FjordDuel duel;
        ISession session;
        SpearSetup blueSetup, redSetup;
        static SpearSetup Configure(SpearSetup source, Match.FleetRules fleet)
        {
            var profile = Instantiate(source);
            profile.hullHp = fleet.hull;
            profile.engineHp = fleet.engine;
            profile.maximumKmh = fleet.speed;
            return profile;
        }

        internal static void LaunchDuel(Match.SkirmishRules rules, int? seed = null)
        {
            new LaunchRequest(Scenario.Skirmish, rules: rules, seed: seed).Queue();
            SceneManager.LoadSceneAsync(rules.arena == Match.Arena.Fjord ? "Fjord" : SunriseOcean.SceneName);
        }

        HudActions actions;
        void Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 100;
            var args = Environment.GetCommandLineArgs();
            fjord = GetComponent<FjordMap>();
            ocean = GetComponent<SunriseOcean>();
#if UNITY_EDITOR || AF_DIAGNOSTICS
            if (Application.isBatchMode && Array.Exists(args, a => a.StartsWith("-af") && a.EndsWith("Probe")) &&
                !(Array.IndexOf(args, "-afProbe") >= 0 && (Array.IndexOf(args, "-afHost") >= 0 || Array.IndexOf(args, "-afClient") >= 0)
                    && !Array.Exists(args, a => a != "-afProbe" && a.StartsWith("-af") && a.EndsWith("Probe"))))
            {
                Debug.LogError("Visual probe requires a rendered player. Only paired -afProbe supports batch mode.");
                enabled = false;
                Application.Quit(2);
                return;
            }
#else
            if (Array.Exists(args, a => a == "-afBench" || a.StartsWith("-af") && a.EndsWith("Probe")))
            {
                Debug.LogError("Diagnostics require AF_DIAGNOSTICS.");
                enabled = false;
                Application.Quit(2);
                return;
            }
#endif
            var launch = LaunchRequest.Take(args, World, ocean, out string redirect);
            if (redirect != null)
            {
                enabled = false;
                SceneManager.LoadScene(redirect);
                return;
            }
            headless = Application.isBatchMode;
            if (!headless || Array.IndexOf(args, "-afProbe") >= 0)
            {
                actions = gameObject.AddComponent<HudActions>();
                actions.Select(launch.IsMenu ? "Menu" : launch.mode == Scenario.Fighter ? "Fighter" : "Ship");
            }
            if (launch.IsMenu)
            {
                enabled = false;
                ocean.Build();
                var camera = new TestRange(shapes = new Shapes(finish), ocean: ocean).Camera;
                camera.transform.SetPositionAndRotation(new Vector3(0, 24, 0), Quaternion.Euler(1, 77, 0));
                gameObject.AddComponent<MainMenu>();
                return;
            }
            if (!Application.isBatchMode && !Array.Exists(args, a => a.StartsWith("-af") && a.EndsWith("Probe")))
                MainMenu.ApplyPreferences();
            bool client = launch.client;
            local = client ? 1 : 0;
            playback = launch.mode == Scenario.Network && Array.IndexOf(args, "-afReplay") >= 0;
            if (playback)
            {
                local = 0;
                feed = new FleetCodec(0, 6);
                try { tape = new BattleTape(gameObject.scene.name, feed, true); }
                catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException || e is System.IO.InvalidDataException)
                { TapeError(e); return; }
            }
            else if (launch.mode == Scenario.Network)
            {
                int index = Array.IndexOf(args, "-afSeat");
                if (index >= 0)
                {
                    if (index + 1 >= args.Length || !int.TryParse(args[index + 1], out local) || local < 1 || local > 4)
                    { Debug.LogError("Expected -afSeat 1..4"); enabled = false; Application.Quit(1); return; }
                    feed = new FleetCodec(local, 6);
                }
                try { link = new LocalLink(client, gameObject.scene.name, Server.HostSession.Rules(setup), feed); }
                catch (System.Net.Sockets.SocketException ex)
                {
                    LinkFailure(ex.SocketErrorCode);
                    return;
                }
            }
            count = feed?.visible.Length ?? (link == null ? 1 : 2);
            if (feed != null)
            {
                combat.guns = new GunStatus[count];
                view = new FlightState[count];
                ships = new SpearFlight[count];
                art = new SpearModel[count];
                roots = new Transform[count];
            }
#if UNITY_EDITOR || AF_DIAGNOSTICS
            if (Array.IndexOf(args, "-afProbe") >= 0) probe = ProbeHooks.Range(actions);
#endif
            shapes = new Shapes(finish);
            if (fjord) StartCoroutine(PrepareFjord(launch, args));
            else StartSession(launch, args);
        }

        System.Collections.IEnumerator PrepareFjord(LaunchRequest launch, string[] args)
        {
            UI.Label label = null;
            GameObject host = null;
            UI.PanelSettings panel = null;
            if (!headless)
            {
                panel = ScriptableObject.CreateInstance<UI.PanelSettings>();
                panel.themeStyleSheet = Resources.Load<UI.ThemeStyleSheet>("HudTheme");
                host = new GameObject("Loading Fjord");
                host.SetActive(false);
                var document = host.AddComponent<UI.UIDocument>();
                document.panelSettings = panel;
                host.SetActive(true);
                label = new UI.Label("LOADING FJORD");
                label.style.flexGrow = 1;
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                label.style.color = Color.white;
                label.style.backgroundColor = new Color(.025f, .075f, .11f);
                document.rootVisualElement.Add(label);
                yield return null;
            }
            var prepare = fjord.Build(headless, p => label.text = $"LOADING FJORD   {p:P0}");
            while (prepare.MoveNext()) yield return prepare.Current;
            if (host) Destroy(host);
            if (panel) Destroy(panel);
            StartSession(launch, args);
        }

        void StartSession(LaunchRequest launch, string[] args)
        {
            bool client = launch.client;
            if (launch.mode == Scenario.Skirmish)
            {
                var nextRules = launch.rules;
                bool orderProbe = Array.IndexOf(args, "-afDuelProbe") >= 0;
                nextRules.arena = ocean ? Match.Arena.SunriseOcean : Match.Arena.Fjord;
                duel = new Match.FjordDuel(fjord, nextRules, orderProbe ? 851 : launch.seed);
                blueSetup = Configure(setup, nextRules.blue);
                redSetup = Configure(setup, nextRules.red);
                count = duel.Count;
                if (Array.IndexOf(args, "-afFleetHost") >= 0)
                {
                    try { fleetHost = new Server.FleetHost(duel, gameObject.scene.name, setup); }
                    catch (System.Net.Sockets.SocketException ex) { LinkFailure(ex.SocketErrorCode); return; }
                }
                if (Array.IndexOf(args, "-afRecord") >= 0)
                {
                    try { tape = new BattleTape(gameObject.scene.name, new FleetCodec(0, count, duel), false); }
                    catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException) { TapeError(e); }
                }
                view = new FlightState[count];
                ships = new SpearFlight[count];
                art = new SpearModel[count];
                roots = new Transform[count];
            }
            if (ocean && !headless) ocean.Build();
            if (launch.formationFlight && headless)
            {
                Debug.LogError("Formation flight requires two rendered players.");
                Application.Quit(2);
                return;
            }
            if (launch.mode == Scenario.Fighter && !headless)
            {
                var aircraft = gameObject.AddComponent<FighterLab>();
                session = new FighterSession(aircraft, shapes, fjord, ocean, launch.recon);
                session.Start();
                if (launch.formationFlight)
                {
                    try { aircraft.JoinFormation(shapes, launch.client, launch.recon); }
                    catch (System.Net.Sockets.SocketException ex)
                    {
                        session = null;
                        LinkFailure(ex.SocketErrorCode, "39132");
                    }
                }
                return;
            }
            if (duel != null && ocean && Array.IndexOf(args, "-afDetached") >= 0)
            {
                var free = Match.BattleWorld.OpenWater(duel, blueSetup, redSetup);
                ships = free.ships;
                view = free.Snapshot.bodies;
                weapons = free.weapons;
                combat = weapons.frame;
                simulation = free.Operations;
                weapons.RecordTraces = !headless;
                if (!headless)
                    for (int i = 0; i < count; i++)
                    {
                        roots[i] = new GameObject("Spear " + (i + 1)).transform;
                        roots[i].SetPositionAndRotation(view[i].position, view[i].rotation);
                        art[i] = new SpearModel(roots[i], shapes, setup);
                    }
                session = new SkirmishSession(this, free);
                session.Start();
                return;
            }
            for (int i = 0; i < count; i++)
            {
                var obj = new GameObject("Spear " + (i + 1));
                roots[i] = obj.transform;
                roots[i].position = duel != null ? duel.spawn[i] : fjord ? FjordMap.StartPoint(i) : ocean ? SunriseOcean.StartPoint(i, setup.initialAltitude) :
                    new Vector3(i * 140, setup.initialAltitude, i * 75);
                view[i].position = roots[i].position;
                float heading = duel != null ? duel.bearing + 180 * duel.Team(i) : World ? FjordMap.Bearing(i) : 0;
                view[i].rotation = Quaternion.Euler(0, heading, 0);
                roots[i].rotation = view[i].rotation;
                if (!client)
                {
                    setup.FitHull(obj.AddComponent<BoxCollider>());
                    var rb = obj.AddComponent<Rigidbody>();
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    var profile = duel == null ? setup : i < duel.Side ? blueSetup : redSetup;
                    var fleet = duel?.rules.Fleet(i);
                    var definition = profile.Definition(fleet?.armor ?? 4, (fleet?.signature ?? 100) * .01f);
                    ships[i] = new SpearFlight(rb, profile, heading, definition);
                    ships[i].terrain = fjord;
                    obj.AddComponent<HullImpact>().ship = ships[i];
                    view[i] = ships[i].Read();
                }
                if (!headless) art[i] = new SpearModel(roots[i], shapes, setup);
            }
            if (!client)
            {
                var ground = new GameObject("Sea level").AddComponent<BoxCollider>();
                ground.size = new Vector3(80000, 10, 80000);
                ground.center = Vector3.down * 5;
                weapons = new FireRange(Physics.defaultPhysicsScene, ships, setup, extraUnits: !World && link == null ? 2 : 0);
                weapons.Rules = duel?.rules;
                weapons.RecordTraces = !headless || link != null || Probing;
                if (fjord)
                {
                    weapons.Terrain = fjord.Ground;
                    weapons.NearGround = fjord.NearGround;
                }
                combat = weapons.frame;
                for (int i = 0; i < count; i++) weapons.BindShip(i, roots[i]);
                for (int i = 0; !World && i < 6; i++)
                {
                    var box = new GameObject("Armour " + i).AddComponent<BoxCollider>();
                    box.transform.SetPositionAndRotation(Plates.Position(i), Plates.Rotation(i));
                    box.size = Plates.Size;
                    box.isTrigger = true;
                    weapons.BindPlate(i, box);
                }
                Physics.SyncTransforms();
#if UNITY_EDITOR || AF_DIAGNOSTICS
                if (headless && Array.IndexOf(args, "-afBench") >= 0)
                {
                    enabled = false;
                    try
                    {
                        if (RunBenchmark == null) throw new InvalidOperationException("Missing diagnostics assembly");
                        RunBenchmark(args, setup, view);
                        Application.Quit(0);
                    }
                    catch (Exception ex) { Debug.LogException(ex); Application.Quit(1); }
                    return;
                }
#endif
            }
            if (!client && link == null) simulation = new Match.LocalCombat(fjord, view[0].position, weapons, duel, groundRange: !World && duel == null);
            var world = client ? null : new Match.BattleWorld(ships, view, weapons, simulation);
            session = launch.mode switch
            {
                Scenario.Network => new NetSession(this, world, link),
                Scenario.Skirmish => new SkirmishSession(this, world),
                _ => new RangeSession(this, world)
            };
            session.Start();
        }

        void StartPresentation()
        {
            var args = Environment.GetCommandLineArgs();
            if (!headless)
            {
                range = new TestRange(shapes, fjord, local, ocean);
                effects = new GunneryView(shapes, range.Camera, !World);
                hud = new Instruments(gameObject, fjord, !clientView);
                if (feed != null)
                {
                    remotePicture = new HudBattle(count);
                    hud.EnableDuel(count / 2, count, true, playback);
                }
                if (simulation != null) stores = new HudArmament(shapes, simulation);
                if (duel != null)
                {
                    range.SetOrbit(duel.bearing + 180, 1, 310);
                    hud.EnableDuel(duel.Side, duel.Count);
#if UNITY_EDITOR || AF_DIAGNOSTICS
                    if (Array.IndexOf(args, "-afLobbyProbe") >= 0) StartCoroutine(ProbeHooks.Scenario(this, "LobbyMatch"));
                    if (Array.IndexOf(args, "-afDuelProbe") >= 0) StartCoroutine(ProbeHooks.Scenario(this, "Duel"));
#endif
                    pilot.freeLook = true;
                }
                navigation = new NavigationSphere(setup.length, hud.Settings.Style);
                hud.Settings.Changed += navigation.Style;
#if UNITY_EDITOR || AF_DIAGNOSTICS
                testFjord = fjord && link == null && Array.IndexOf(args, "-afFjordProbe") >= 0;
                testOcean = ocean && link == null && Array.IndexOf(args, "-afOceanProbe") >= 0;
                if (testOcean) StartCoroutine(ProbeHooks.Scenario(this, "Ocean"));
                else if (testFjord) StartCoroutine(ProbeHooks.Scenario(this, "Fjord"));
                else
#endif
                if (!Probing && Application.isFocused) GrabMouse();
            }
        }

        internal static void ReturnToMenu()
        {
            new LaunchRequest(Scenario.Menu).Queue();
            SceneManager.LoadScene(SunriseOcean.SceneName);
        }

        void Update()
        {
            if (errorPanel)
            {
                if (actions.Pressed("Back")) Application.Quit();
                return;
            }
            if (!loading && (!headless || Probing)) session?.Input();
        }

        void ReadInput()
        {
            if (testFjord || testOcean) return;
            var k = actions;
            if (hud != null && !Probing && !mapOpen)
            {
                bool toggle = k != null && k.Pressed("Settings");
                if (toggle && !hud.Settings.Editing)
                {
                    hud.Settings.Open();
                    toggle = false;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                if (hud.Settings.Editing || hud.Settings.Closing)
                {
                    pilot.ReleaseAxes();
                    pilot.freeLook = true;
                    if (hud.Settings.Closing || (k != null && (k.Pressed("Back") || toggle)))
                    {
                        hud.Settings.Close();
                        if (Application.isFocused) GrabMouse();
                    }
                    return;
                }
            }
            if (duel == null && !Probing && !clientView && k != null && (k.Pressed("ChangeRange") || k.Pressed("ChangeWorld")))
            {
                SceneManager.LoadScene(k.Pressed("ChangeWorld")
                    ? (ocean ? "Fjord" : SunriseOcean.SceneName) : (World ? "FlightLab" : "Fjord"));
                return;
            }
            if (!Probing && Application.isFocused && duel?.Result == null)
                stores?.Input(k, view[0].position, view[0].rotation);
            if (World && k != null && (k.Pressed("Chart") || (mapOpen && k.Pressed("Back"))))
            {
                if (duel != null) duel.placing = false;
                mapOpen = !mapOpen;
                actions.Select(mapOpen ? "Chart" : "Ship");
                if (mapOpen) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
                else GrabMouse();
                pilot.ReleaseAxes();
                return;
            }
            if (duel != null && Application.isFocused)
            {
                if (k != null && k.Pressed("Restart")) { loading = true; LaunchDuel(duel.rules, k.Held("Alternate") ? duel.seed : null); return; }
                if (duel.Result == null) DuelInput(k);
            }
            if (mapOpen)
            {
                pilot.ReleaseAxes();
                pilot.freeLook = true;
                var mouse = Mouse.current;
                if (duel == null && !clientView && mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    Vector2 p = mouse.position.ReadValue();
                    p.y = Screen.height - p.y;
                    if (FjordMap.Bounds.Contains(p))
                    {
                        hud?.ResetMotion();
                        ships[local].PlaceForSurvey(fjord ? fjord.Point(p) : FjordMap.SeaPoint(p));
                        mapOpen = false;
                        actions.Select("Ship");
                        GrabMouse();
                    }
                }
                return;
            }
            if (k != null && k.Pressed("Back"))
            {
                if (clientView) Application.Quit();
                else ReturnToMenu();
                return;
            }
            if (k != null && k.Pressed("Help")) help = !help;
            if (k != null && k.Pressed("Compass")) showCompass = !showCompass;
#if UNITY_EDITOR || AF_DIAGNOSTICS
            // The paired probe supplies its own aim and ends before the solo camera tests.
            if (probe != null) probe.Update(ref pilot, view, local, link, link == null ? range : null,
                art[local], roots[local], setup.length, combat);
            else
#endif
            if (Application.isFocused)
            {
                if (playback) return;
                PilotKeys.Read(ref pilot, k);
                if (feed != null && k != null)
                {
                    if (k.Pressed("Launch")) missileRequests++;
                    if (k.Pressed("Decoy")) decoyRequests++;
                    pilot.reset = missileRequests;
                    pilot.failures = decoyRequests;
                }
                if (duel != null)
                {
                    pilot.failures = pilot.trigger = pilot.reset = 0;
                    pilot.firing = false;
                    pilot.freeLook = true;
                    pilot.gatling = duel.control[0].Selected == 1;
                }
            }
            else { pilot.ReleaseAxes(); pilot.freeLook = false; }
        }

        void DuelInput(HudActions k)
        {
            var control = duel.control[0];
            if (k != null)
            {
                if (k.Pressed("Command"))
                {
                    duel.commandMode = !duel.commandMode;
                    duel.placing = false;
                    return;
                }
                if (k.Pressed("Slot1")) control.Select(0);
                if (k.Pressed("Slot2")) control.Select(1);
                if (k.Pressed("Mount")) control.Select(1 - control.Selected);
                if (k.Pressed("Authorize")) control.Toggle();
                pilot.gatling = control.Selected == 1;
            }
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 point = mouse.position.ReadValue();
            point.y = Screen.height - point.y;
            if (!mapOpen) point = new Vector2(Screen.width * .5f, Screen.height * .5f);
            if (!duel.commandMode)
            {
                if (mouse.rightButton.wasPressedThisFrame) control.Pop();
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    int id = hud.PickShip(point, false);
                    if (id >= 0) control.Lock(duel.Contact(id));
                }
                return;
            }
            if (!mapOpen) return;
            ChartOrder(point, mouse.leftButton.wasPressedThisFrame, mouse.rightButton.wasPressedThisFrame,
                mouse.rightButton.wasReleasedThisFrame, mouse.scroll.y.ReadValue());
        }

        internal void ChartOrder(Vector2 point, bool left, bool right, bool release, float scroll)
        {
            if (duel.placing && left) { duel.placing = false; return; }
            if (!duel.placing && (left || right) && FjordMap.Bounds.Contains(point))
            {
                int id = hud.PickShip(point, true);
                if (left && id > 0 && id < duel.Side) duel.selected = id;
                else if (duel.selected > 0)
                {
                    var pilotAI = duel.pilots[duel.selected];
                    if (left && id >= duel.Side)
                    {
                        if (duel.Contact(id).IsDetected) pilotAI.Attack(id);
                    }
                    else
                    {
                        duel.pending = FjordMap.SeaPoint(point);
                        duel.pending.y = OrderAltitude(view[duel.selected].position.y);
                        if (right) duel.placing = true;
                        else pilotAI.Move(duel.pending);
                    }
                }
            }
            if (!duel.placing || duel.selected < 1) return;
            if (scroll != 0)
            {
                float steps = Mathf.Abs(scroll) >= 120 ? Mathf.Round(scroll / 120) : Mathf.Sign(scroll);
                duel.pending.y = OrderAltitude(duel.pending.y + steps * 100);
            }
            if (release)
            {
                duel.pending.y = OrderAltitude(duel.pending.y);
                duel.pilots[duel.selected].Move(duel.pending);
                duel.placing = false;
            }
        }

        internal float OrderAltitude(float y)
        {
            float floor = Mathf.Min(setup.ceiling, duel.Height(duel.pending) + 100);
            return Mathf.Clamp(y, floor, setup.ceiling);
        }

        void FixedUpdate() => session?.Step();
        void LateUpdate() => session?.Present();

        void Step(ShipSession active)
        {
#if UNITY_EDITOR || AF_DIAGNOSTICS
            if (testFjord) Measure?.Invoke(true);
#endif
            int step;
            if (playback)
            {
                try { step = tape.Next(view, combat); }
                catch (Exception e) when (e is System.IO.IOException || e is System.IO.InvalidDataException)
                { TapeError(e); return; }
            }
            else
            {
                step = active.Advance(pilot, view, ref combat);
                try { tape?.Capture(new Match.BattleSnapshot(step, view, combat)); }
                catch (System.IO.IOException e) { TapeError(e); }
            }
            if (local == 0) ticks = step;
            for (int i = 0; i < combat.events.Count; i++)
            {
                var e = combat.events[i];
                if (e.kind == BattleEventKind.Fired && e.round == Round.APDS20 && (uint)e.source < spinning.Length)
                    spinning[e.source] = true;
            }
            hud?.SampleMotion(view[local], step);
#if UNITY_EDITOR || AF_DIAGNOSTICS
            if (testFjord) Measure?.Invoke(false);
#endif
        }

        readonly bool[] spinning = new bool[16];
        bool chartHidesCamera;
        void Present()
        {
            if (headless || errorPanel) return;
            if (mapOpen && range.Camera.enabled)
            {
                chartHidesCamera = true;
                range.Camera.enabled = false;
            }
            else if (!mapOpen && chartHidesCamera)
            {
                chartHidesCamera = false;
                range.Camera.enabled = true;
            }
            for (int i = 0; i < count; i++)
            {
                if (feed != null)
                {
                    bool show = feed.visible[i] && (playback || link.Connected);
                    roots[i].gameObject.SetActive(show);
                    if (!show) { spinning[i] = false; continue; }
                }
                var pose = local > 0 ? link.Present(i, view[i]) : view[i];
                if (local > 0 || playback || weapons?.Detached == true) roots[i].SetPositionAndRotation(pose.position, pose.rotation);
                if (mapOpen) art[i].Hide();
                else art[i].Show(pose, spinning[i]);
                spinning[i] = false;
            }
            if (feed != null) DrawStores();
            range.Follow(roots[local], !Probing && !mapOpen && !hud.Settings.Editing && !testFjord && !testOcean, actions.Pressed("SideView"));
            stores?.DrawModels(duel?.Result != null);
            effects.Draw(combat, local, mapOpen, weapons?.StepIndex ?? link?.SnapshotStep ?? ticks);
            if (!Probing || link == null) pilot.sight = range.Camera.transform.forward;
            bool live = local == 0 || link.Connected;
            navigation.Draw(roots[local], art[local], view[local], live && showCompass && !range.Profile && !mapOpen);
            string mode = duel != null ? (ocean ? "OCEAN SKIRMISH" : "FJORD SKIRMISH") : link == null ? (ocean ? "SUNRISE OCEAN" : fjord ? "FJORD" : "TEST RANGE") :
                local > 0 ? "CLIENT" : link.Connected ? "HOST / LINKED" : "HOST / WAITING";
            if (playback) mode = tape.Finished ? "REPLAY ENDED" : "REPLAY";
            if (feed?.result != null) mode = feed.result;
            if (link?.Error != null) mode = "LINK / " + link.Error;
            hud.Draw(view[local], mode, help, blueSetup ? blueSetup : setup, pilot, combat.guns[local], World, mapOpen, live,
                HideHud, stores, link?.Error);
            if (duel != null) hud.DrawDuel(stores.Chart(view), range.Camera, mapOpen, ticks);
            else if (feed != null) hud.DrawDuel(remotePicture.Capture(feed, view, live), range.Camera, mapOpen, link?.SnapshotStep ?? ticks);
        }

        void GrabMouse()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && duel != null) duel.placing = false;
            if (range == null || Probing || testFjord || testOcean) return;
            if (focused && !mapOpen && !hud.Settings.Editing) GrabMouse();
            else { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        void OnDestroy()
        {
            if (errorPanel) Destroy(errorPanel);
            if (blueSetup) Destroy(blueSetup);
            if (redSetup) Destroy(redSetup);
            shapes?.Dispose();
            hud?.Dispose();
            navigation?.Dispose();
            effects?.Dispose();
            fleetHost?.Dispose();
            link?.Dispose();
            tape?.Dispose();
            if (range != null && !Probing) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }
    }
}
