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
        VehicleSpec vehicle;
        PilotState crew;
        PilotVision crewView;
        UI.VisualElement crewShade;
        Vector3 lastVelocity;
        int previousRun = -1;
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
            LaunchFailure(message);
        }

        void LaunchFailure(string message)
        {
            Debug.LogError(message);
            if (Application.isBatchMode) { enabled = false; Application.Quit(1); return; }
            errorPanel = ScriptableObject.CreateInstance<UI.PanelSettings>();
            errorPanel.themeStyleSheet = Resources.Load<UI.ThemeStyleSheet>("HudTheme");
            var host = new GameObject("Launch error");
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
        CombatAudioBridge combatAudio;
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
        internal MapView mapView;
        string skirmishLabel;
        ITerrain terrain => mapView ? mapView.Terrain : null;
        bool oceanView => mapView && mapView.OpenWater;
#if UNITY_EDITOR || AF_DIAGNOSTICS
        internal FjordMap fjord => mapView as FjordMap;
        internal SunriseOcean ocean => mapView as SunriseOcean;
#endif
        bool clientView => playback || link != null;
        bool World => mapView;
        string SessionKey => World ? mapView.Definition.SessionKey : gameObject.scene.name;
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
            SceneManager.LoadSceneAsync(rules.Map.Scene);
        }

        HudActions actions;
        void Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 100;
            var args = Environment.GetCommandLineArgs();
            mapView = GetComponent<MapView>();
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
#if AF_DIAGNOSTICS
            if (Array.IndexOf(args, "-afRenderReview") >= 0)
            {
                enabled = false;
                StartCoroutine(RenderReview.Run(mapView, shapes = new Shapes(finish)));
                return;
            }
#endif
            var launch = LaunchRequest.Take(args, World, oceanView, out string redirect);
            if (redirect != null)
            {
                enabled = false;
                SceneManager.LoadScene(redirect);
                return;
            }
            if (World) mapView.Bind(MapRegistry.Find(launch.mapId ?? (oceanView ? MapRegistry.SeaId : MapRegistry.LandId)), launch.grade);
            vehicle = launch.vehicle;
            GunSet.Select(vehicle.battery);
            if (!vehicle.Aircraft) setup = vehicle.Ship();
            headless = Application.isBatchMode;
            if (!headless || Array.IndexOf(args, "-afProbe") >= 0)
            {
                actions = gameObject.AddComponent<HudActions>();
                actions.Select(launch.IsMenu ? "Menu" : launch.mode == Scenario.Fighter ? "Fighter" : "Ship");
            }
            if (launch.IsMenu)
            {
                enabled = false;
                StartCoroutine(mapView.Prepare(false,null));
                var camera = new TestRange(shapes = new Shapes(finish), map: mapView).Camera;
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
                try { tape = new BattleTape(SessionKey, feed, true); }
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
                try { link = new LocalLink(client, SessionKey, Server.HostSession.Rules(setup), feed); }
                catch (System.Net.Sockets.SocketException ex)
                {
                    LinkFailure(ex.SocketErrorCode);
                    return;
                }
            }
            count = feed?.visible.Length ?? (link == null ? 1 : 2);
            // BattleWorld steps every slot. Solo must not inherit a vacant network seat.
            if (feed != null || count != ships.Length)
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
#if AF_DIAGNOSTICS
            if (Array.IndexOf(args, "-afRouteReview") >= 0)
                StartCoroutine(RenderReview.Route(this, mapView, vehicle.label, vehicle.Aircraft));
#endif
            if (World) StartCoroutine(PrepareMap(launch, args));
            else StartSession(launch, args);
        }

        System.Collections.IEnumerator PrepareMap(LaunchRequest launch, string[] args)
        {
            UI.Label label = null;
            GameObject host = null;
            UI.PanelSettings panel = null;
            if (!headless && !oceanView)
            {
                panel = ScriptableObject.CreateInstance<UI.PanelSettings>();
                panel.themeStyleSheet = Resources.Load<UI.ThemeStyleSheet>("HudTheme");
                host = new GameObject("Loading map");
                host.SetActive(false);
                var document = host.AddComponent<UI.UIDocument>();
                document.panelSettings = panel;
                host.SetActive(true);
                label = new UI.Label("LOADING " + mapView.Definition.label);
                label.style.flexGrow = 1;
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                label.style.color = Color.white;
                label.style.backgroundColor = new Color(.025f, .075f, .11f);
                document.rootVisualElement.Add(label);
                yield return null;
            }
            var prepare = mapView.Prepare(headless, p => { if (label != null) label.text = $"LOADING {mapView.Definition.label}   {p:P0}"; });
            while (true)
            {
                try { if (!prepare.MoveNext()) break; }
                catch (Exception error)
                {
                    if (host) Destroy(host);
                    if (panel) Destroy(panel);
                    Debug.LogException(error);
                    LaunchFailure($"MAP  /  {mapView.Definition.id}  /  {error.Message}\nESC TO QUIT");
                    yield break;
                }
                yield return prepare.Current;
            }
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
                skirmishLabel = mapView.Definition.label + " SKIRMISH";
                nextRules.mapId = mapView.Definition.id;
                duel = new Match.FjordDuel(terrain, nextRules, orderProbe ? 851 : launch.seed);
                blueSetup = Configure(setup, nextRules.blue);
                redSetup = Configure(setup, nextRules.red);
                count = duel.Count;
                if (Array.IndexOf(args, "-afFleetHost") >= 0)
                {
                    try { fleetHost = new Server.FleetHost(duel, SessionKey, setup); }
                    catch (System.Net.Sockets.SocketException ex) { LinkFailure(ex.SocketErrorCode); return; }
                }
                if (Array.IndexOf(args, "-afRecord") >= 0)
                {
                    try { tape = new BattleTape(SessionKey, new FleetCodec(0, count, duel), false); }
                    catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException) { TapeError(e); }
                }
                view = new FlightState[count];
                ships = new SpearFlight[count];
                art = new SpearModel[count];
                roots = new Transform[count];
            }
            if (launch.formationFlight && headless)
            {
                Debug.LogError("Formation flight requires two rendered players.");
                Application.Quit(2);
                return;
            }
            if (launch.mode == Scenario.Fighter && !headless)
            {
                var aircraft = gameObject.AddComponent<FighterLab>();
                session = new FighterSession(aircraft, shapes, mapView, vehicle);
                session.Start();
                if (launch.formationFlight)
                {
                    try { aircraft.JoinFormation(shapes, launch.client); }
                    catch (System.Net.Sockets.SocketException ex)
                    {
                        session = null;
                        LinkFailure(ex.SocketErrorCode, "39132");
                    }
                }
                return;
            }
            if (duel != null && oceanView && Array.IndexOf(args, "-afDetached") >= 0)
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
                        roots[i] = new GameObject(vehicle.label + " " + (i + 1)).transform;
                        roots[i].SetPositionAndRotation(view[i].position, view[i].rotation);
                        art[i] = new SpearModel(roots[i], shapes, setup, vehicle);
                    }
                session = new SkirmishSession(this, free);
                session.Start();
                return;
            }
            for (int i = 0; i < count; i++)
            {
                var obj = new GameObject(vehicle.label + " " + (i + 1));
                roots[i] = obj.transform;
                roots[i].position = duel != null ? duel.spawn[i] : World ? mapView.Definition.Start(i, setup.initialAltitude) :
                    new Vector3(i * 140, setup.initialAltitude, i * 75);
                view[i].position = roots[i].position;
                float heading = duel != null ? duel.bearing + 180 * duel.Team(i) : World ? mapView.Definition.entries[i].yaw : 0;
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
                    ships[i].terrain = terrain;
                    obj.AddComponent<HullImpact>().ship = ships[i];
                    view[i] = ships[i].Read();
                }
                if (!headless) art[i] = new SpearModel(roots[i], shapes, setup, vehicle);
            }
            if (!client)
            {
                var ground = new GameObject("Sea level").AddComponent<BoxCollider>();
                float extent = World ? mapView.Definition.span + 5000 : 80000;
                ground.size = new Vector3(extent, 10, extent);
                ground.center = Vector3.down * 5;
                weapons = new FireRange(Physics.defaultPhysicsScene, ships, setup, extraUnits: !World && link == null ? VehicleRegistry.Ground.Count : 0);
                weapons.Rules = duel?.rules;
                weapons.RecordTraces = !headless || link != null || Probing;
                weapons.Terrain = terrain;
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
            if (!client && link == null) simulation = new Match.LocalCombat(terrain, view[0].position, weapons, duel, groundRange: !World && duel == null, vehicle: vehicle);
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
                range = new TestRange(shapes, mapView, local);
                if (weapons != null) weapons.RecordSounds = true;
                effects = new GunneryView(shapes, range.Camera, !World);
                combatAudio = new CombatAudioBridge(range.Camera, false);
                combatAudio.Configure(vehicle,null);
                hud = new Instruments(gameObject, mapView, !clientView, vehicle);
                if (vehicle.pilot.enabled && !playback)
                {
                    crew = new PilotState(vehicle.pilot);
                    crewView = new PilotVision(range.Camera);
                    crewShade = new UI.VisualElement { pickingMode = UI.PickingMode.Ignore };
                    crewShade.style.position = UI.Position.Absolute;
                    crewShade.style.left = crewShade.style.right = crewShade.style.top = crewShade.style.bottom = 0;
                    hud.PilotOverlay.Add(crewShade);
                }
                if (feed != null)
                {
                    remotePicture = new HudBattle(count);
                    hud.EnableDuel(count / 2, count, true, playback);
                }
                if (simulation != null) stores = new HudArmament(shapes, range.Camera, simulation);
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
            SceneManager.LoadScene(MapRegistry.Find(MapRegistry.SeaId).Scene);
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
                LaunchRequest.Switch(Scenario.Range, vehicle, mapView, k.Pressed("ChangeWorld"));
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
            if (mapOpen && Application.isFocused && duel?.placing != true &&
                !(duel?.commandMode == true && Mouse.current?.rightButton.isPressed == true))
                hud?.NavigateChart(Mouse.current);
            if (!mapOpen && duel == null && stores != null && Application.isFocused)
                hud?.Contacts.SandboxInput(stores.ops);
            if (duel == null && stores != null && Application.isFocused && Mouse.current is Mouse pointer &&
                (mapOpen || stores.sandboxMissiles))
            {
                if (pointer.rightButton.wasPressedThisFrame) stores.ops.rangeMissile = null;
                if (pointer.leftButton.wasPressedThisFrame)
                {
                    Vector2 click = mapOpen ? pointer.position.ReadValue() :
                        new Vector2(Screen.width * .5f, Screen.height * .5f);
                    click.y = Screen.height - click.y;
                    float best = 12 * 12;
                    var contact = hud.Contacts.Pick(click, mapOpen, ref best);
                    if (contact != null)
                    {
                        stores.ops.SelectRange(contact);
                        if (mapOpen) return;
                    }
                }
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
                    if (MapView.Bounds.Contains(p))
                    {
                        hud?.ResetMotion();
                        p = hud.ChartPoint(p);
                        ships[local].PlaceForSurvey(mapView.Point(p));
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
                bool mountHandled = false;
                if (duel == null && stores != null && k != null)
                {
                    if (k.Pressed("Ammunition")) stores.sandboxMissiles = false;
                    else if (k.Pressed("Mount") && (stores.sandboxMissiles || pilot.gatling))
                    {
                        stores.sandboxMissiles = !stores.sandboxMissiles;
                        mountHandled = true;
                    }
                    if (stores.sandboxMissiles && k.Pressed("Authorize"))
                        stores.ops.Request(true, false, false, true);
                }
                PilotKeys.Read(ref pilot, k, missiles: mountHandled || stores?.Missiles == true);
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
                    pilot.gatling = !duel.control[0].Missiles && duel.control[0].Selected == 1;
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
                if (k.Pressed("Mount")) control.Cycle();
                if (k.Pressed("Authorize"))
                {
                    if (control.Missiles) stores?.ops.Request(true, false, false, true);
                    else control.Toggle();
                }
                pilot.gatling = !control.Missiles && control.Selected == 1;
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
                    control.Lock(hud.PickContact(point, mapOpen, duel));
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
            if (!duel.placing && (left || right) && MapView.Bounds.Contains(point))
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
                        duel.pending = mapView.SeaPoint(hud.ChartPoint(point));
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
                var command = pilot;
#if AF_AUDIO_CAPTURE
                command.firing = ticks < 50 || ticks >= 100 && ticks < 600;
                command.gatling = ticks >= 100;
#endif
                if (crew != null && crew.Locked)
                {
                    command.ReleaseAxes();
                    command.freeLook = true;
                }
                step = active.Advance(command, view, ref combat);
                if (crew != null)
                {
                    var body = view[local];
                    if (body.run != previousRun) crew.Reset();
                    else
                    {
                        var specific = (body.velocity - lastVelocity) / SimulationTime.Step - Physics.gravity;
                        crew.Step(Vector3.Dot(specific, body.rotation * Vector3.up) / 9.81f, SimulationTime.Step);
                    }
                    previousRun = body.run;
                    lastVelocity = body.velocity;
                }
                try { tape?.Capture(new Match.BattleSnapshot(step, view, combat)); }
                catch (System.IO.IOException e) { TapeError(e); }
            }
            if (local == 0) ticks = step;
            if (effects != null && (step < lastEffectStep || view[local].run != effectRun))
            {
                effects.ClearFragments();
                stores?.ClearEffects();
                effectRun = view[local].run;
            }
            bool fresh = effects != null && step > lastEffectStep;
            lastEffectStep = step;
            for (int i = 0; i < combat.events.Count; i++)
            {
                var e = combat.events[i];
                // Consume each borrowed event before another physics step can replace it.
                if (fresh && e.kind == BattleEventKind.Damage && e.value > 0 && (uint)e.target < count &&
                    (feed == null || feed.visible[e.target]))
                {
                    var pose = view[e.target];
                    var model = art[e.target];
                    model.SyncRun(pose.run);
                    if (e.module == (int)HitPart.Hull)
                        model.HullHit(Quaternion.Inverse(pose.rotation) * (e.point - pose.position));
                    if (!mapOpen && !playback) effects.Scatter(e.point, pose.velocity, 2);
                }
                if (e.kind == BattleEventKind.Fired && e.round == GunSet.Current.Small && (uint)e.source < spinning.Length)
                    spinning[e.source] = true;
            }
            hud?.SampleMotion(view[local], step);
#if UNITY_EDITOR || AF_DIAGNOSTICS
            if (testFjord) Measure?.Invoke(false);
#endif
        }

        readonly bool[] spinning = new bool[16];
        int lastEffectStep = int.MinValue, effectRun;
        bool chartHidesCamera;
        void Present()
        {
            if (headless || errorPanel) return;
            crewView?.Draw(crew, mapOpen, crewShade);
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
                else
                {
                    art[i].Show(pose, spinning[i]);
                    if (simulation != null && i < simulation.ops.CarrierCount)
                        art[i].hatches.Draw(simulation.ops.Loadout(i), simulation.ops.DoorTick);
                }
                spinning[i] = false;
            }
            if (feed != null) DrawStores();
            range.Follow(roots[local], !Probing && !mapOpen && !hud.Settings.Editing && !testFjord && !testOcean, actions.Pressed("SideView"));
            stores?.DrawModels(duel?.Result != null);
            combatAudio.Fleet(roots, count, simulation?.ops, feed?.stores, feed?.missileCount ?? 0);
            int presentationStep = weapons?.StepIndex ?? link?.SnapshotStep ?? ticks;
#if AF_AUDIO_CAPTURE
            combatAudio.Measure(combat,presentationStep,view,playback);
#else
            combatAudio.Update(combat, presentationStep, view, local > 0, playback ? tape.Finished : duel?.Result != null);
#endif
            effects.Draw(combat, local, mapOpen, presentationStep);
            if (!Probing || link == null) pilot.sight = range.Camera.transform.forward;
            bool live = local == 0 || link.Connected;
            navigation.Draw(roots[local], art[local], view[local], live && showCompass && !range.Profile && !mapOpen);
            string mode = duel != null ? skirmishLabel :
                link == null ? (World ? mapView.Definition.label : "TEST RANGE") :
                local > 0 ? "CLIENT" : link.Connected ? "HOST / LINKED" : "HOST / WAITING";
            if (playback) mode = tape.Finished ? "REPLAY ENDED" : "REPLAY";
            if (feed?.result != null) mode = feed.result;
            if (link?.Error != null) mode = "LINK / " + link.Error;
            hud.Draw(view[local], mode, help, blueSetup ? blueSetup : setup, pilot, combat.guns[local], World, mapOpen, live,
                HideHud, stores, link?.Error);
            hud.Contacts.Begin(range.Camera, hud.Settings.Style, mapOpen ? hud : null);
            if (duel != null) hud.DrawDuel(stores.Chart(view), range.Camera, mapOpen, ticks);
            else if (feed != null) hud.DrawDuel(remotePicture.Capture(feed, view, live), range.Camera, mapOpen, link?.SnapshotStep ?? ticks);
            if (stores != null && live && !HideHud && duel?.Result == null) hud.Contacts.Capture(stores);
            if (mapOpen && live) hud.Contacts.Player(vehicle,view[local]);
            hud.Contacts.End();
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
            crewView?.Dispose();
            if (errorPanel) Destroy(errorPanel);
            if (blueSetup) Destroy(blueSetup);
            if (redSetup) Destroy(redSetup);
            stores?.Dispose();
            shapes?.Dispose();
            hud?.Dispose();
            navigation?.Dispose();
            effects?.Dispose();
            combatAudio?.Dispose();
            fleetHost?.Dispose();
            link?.Dispose();
            tape?.Dispose();
            if (range != null && !Probing) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }
    }
}
