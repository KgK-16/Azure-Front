using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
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
        PilotCommand pilot, guest;
        FlightState[] view = new FlightState[2];
        SpearFlight[] ships = new SpearFlight[2];
        SpearModel[] art = new SpearModel[2];
        Transform[] roots = new Transform[2];
        Shapes shapes;
        TestRange range;
        HudArmament stores;
        FireRange weapons;
        CombatFrame combat = new();
        GunneryView effects;
        NavigationSphere navigation;
        bool showCompass = true;
        Instruments hud;
        int count, ticks, local;
        bool help = true;
        bool headless;
        LabProbe probe;
        FjordMap fjord;
        SunriseOcean ocean;
        bool World => fjord || ocean;
        internal static bool FighterSelected, ReconSelected;
        static bool startupHandled, menuRequested;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStartup() => requestedDuel=ReconSelected=FighterSelected=startupHandled=menuRequested=false;
        bool mapOpen;
        Match.FjordDuel duel;
        static bool requestedDuel;

        static Match.SkirmishRules nextRules;
        SpearSetup blueSetup,redSetup;
        static SpearSetup Configure(SpearSetup source,Match.FleetRules fleet)
        {
            var profile=Instantiate(source);
            profile.hullHp=fleet.hull;
            profile.engineHp=fleet.engine;
            profile.maximumKmh=fleet.speed;
            return profile;
        }

        internal static void LaunchDuel(Match.SkirmishRules rules)
        {
            nextRules=rules;
            requestedDuel=true;
            FighterSelected=ReconSelected=menuRequested=false;
            SceneManager.LoadScene(rules.arena==0?"Fjord":SunriseOcean.SceneName);
        }

        void Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 100;
            var args = Environment.GetCommandLineArgs();
            fjord=GetComponent<FjordMap>();
            ocean=GetComponent<SunriseOcean>();
            if(Application.isBatchMode && Array.Exists(args,a=>a.StartsWith("-af") && a.EndsWith("Probe")) &&
                !(Array.IndexOf(args,"-afProbe")>=0 && (Array.IndexOf(args,"-afHost")>=0 || Array.IndexOf(args,"-afClient")>=0)
                    && !Array.Exists(args,a=>a!="-afProbe" && a.StartsWith("-af") && a.EndsWith("Probe"))))
            {
                Debug.LogError("Visual probe requires a rendered player. Only paired -afProbe supports batch mode.");
                enabled=false;
                Application.Quit(2);
                return;
            }
            if(!startupHandled)
            {
                startupHandled=true;
                MainMenu.RestoreDisplay(args);
                bool lab=Array.IndexOf(args,"-afLab")>=0 || Array.IndexOf(args,"-afProbe")>=0 || Array.IndexOf(args,"-afBench")>=0;
                bool sea=Array.IndexOf(args,"-afOcean")>=0 || Array.IndexOf(args,"-afOceanProbe")>=0;
                requestedDuel=Array.IndexOf(args,"-afDuel")>=0 || Array.IndexOf(args,"-afDuelProbe")>=0;
                if(requestedDuel) nextRules=new Match.SkirmishRules();
                bool direct = requestedDuel || lab || sea || Application.isBatchMode || Array.IndexOf(args,"-afFjordProbe")>=0 ||
                    Array.IndexOf(args,"-afHost")>=0 || Array.IndexOf(args,"-afClient")>=0 || Array.IndexOf(args,"-afFjord")>=0;
                menuRequested = !direct;
                if((lab && World) || (!lab && (sea || menuRequested) && !ocean))
                {
                    enabled=false;
                    SceneManager.LoadScene(lab?"FlightLab":SunriseOcean.SceneName);
                    return;
                }
            }
            if (menuRequested)
            {
                ReconSelected = FighterSelected = menuRequested = false;
                enabled = false;
                ocean.Build();
                var camera = new TestRange(shapes=new Shapes(finish), ocean:ocean).Camera;
                camera.transform.SetPositionAndRotation(new Vector3(0,24,0), Quaternion.Euler(1,77,0));
                gameObject.AddComponent<MainMenu>();
                return;
            }
            if (!Application.isBatchMode && !Array.Exists(args, a => a.StartsWith("-af") && a.EndsWith("Probe")))
                MainMenu.ApplyPreferences();
            bool client = Array.IndexOf(args, "-afClient") >= 0;
            if (client || Array.IndexOf(args, "-afHost") >= 0) link = new LocalLink(client);
            local = client ? 1 : 0;
            count = link == null ? 1 : 2;
            headless = Application.isBatchMode;
            if (Array.IndexOf(args, "-afProbe") >= 0) probe = new LabProbe();
            shapes = new Shapes(finish);
            if(fjord) fjord.Build(shapes,headless);
            if(requestedDuel && World && link==null)
            {
                bool orderProbe=Array.IndexOf(args,"-afDuelProbe")>=0;
                var randomState=UnityEngine.Random.state;
                if(orderProbe)
                {
                    nextRules.arena=ocean?1:0;
                    UnityEngine.Random.InitState(851);
                }
                duel=new Match.FjordDuel(fjord,nextRules);
                if(orderProbe) UnityEngine.Random.state=randomState;
                blueSetup=Configure(setup,nextRules.blue);
                redSetup=Configure(setup,nextRules.red);
                count=duel.Count;
                view=new FlightState[count];
                ships=new SpearFlight[count];
                art=new SpearModel[count];
                roots=new Transform[count];
            }
            requestedDuel=false;
            if(ocean && !headless) ocean.Build();
            if (FighterSelected && !headless && link == null)
            {
                enabled = false;
                gameObject.AddComponent<FighterLab>().Initialize(shapes,fjord,ocean,ReconSelected);
                return;
            }
            for (int i = 0; i < count; i++)
            {
                var obj = new GameObject("Spear " + (i + 1));
                roots[i] = obj.transform;
                roots[i].position = duel!=null ? duel.spawn[i] : fjord ? FjordMap.StartPoint(i) : ocean ? SunriseOcean.StartPoint(i,setup.initialAltitude) :
                    new Vector3(i * 140, setup.initialAltitude, i * 75);
                view[i].position = roots[i].position;
                float heading=duel!=null ? duel.bearing+180*duel.Team(i) : World?FjordMap.Bearing(i):0;
                view[i].rotation = Quaternion.Euler(0,heading,0);
                roots[i].rotation=view[i].rotation;
                if (!client)
                {
                    setup.FitHull(obj.AddComponent<BoxCollider>());
                    var rb = obj.AddComponent<Rigidbody>();
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    ships[i] = new SpearFlight(rb, duel==null?setup:i<duel.Side?blueSetup:redSetup,heading);
                    view[i] = ships[i].Read();
                }
                if (!headless) art[i] = new SpearModel(roots[i], shapes, setup);
            }
            if (!client)
            {
                var ground = new GameObject("Sea level").AddComponent<BoxCollider>();
                ground.size = new Vector3(80000, 10, 80000);
                ground.center = Vector3.down * 5;
                weapons = new FireRange(Physics.defaultPhysicsScene,ships,setup);
                weapons.Rules=duel?.rules;
                weapons.RecordTraces=!headless || link!=null || probe!=null;
                link?.Track(weapons);
                if(fjord)
                {
                    weapons.Terrain=fjord.Ground;
                    weapons.NearGround=fjord.NearGround;
                }
                combat = weapons.frame;
                for(int i=0;i<count;i++) weapons.BindShip(i,roots[i]);
                for(int i=0;!World && i<6;i++)
                {
                    var box=new GameObject("Armour "+i).AddComponent<BoxCollider>();
                    box.transform.SetPositionAndRotation(Plates.Position(i),Plates.Rotation(i));
                    box.size=Plates.Size;
                    box.isTrigger=true;
                    weapons.BindPlate(i,box);
                }
                Physics.SyncTransforms();
                if(headless && Array.IndexOf(args,"-afBench")>=0)
                {
                    enabled=false;
                    try
                    {
                        if(Array.IndexOf(args,"-afSpheres")>=0) GridBench.Run(setup,true);
                        else if(Array.IndexOf(args,"-afHybrid")>=0) GridBench.Run(setup,hybrid:true);
                        else if(Array.IndexOf(args,"-afGrid")>=0) GridBench.Run(setup);
                        else ShootingBench.Run(setup,view);
                        Application.Quit(0);
                    }
                    catch(Exception ex) { Debug.LogException(ex); Application.Quit(1); }
                    return;
                }
            }
            if (!headless)
            {
                range = new TestRange(shapes,fjord,local,ocean);
                effects = new GunneryView(shapes,range.Camera,!World);
                hud = new Instruments(gameObject, fjord, link == null);
                if(link==null) stores=new HudArmament(shapes,fjord,view[0].position,weapons,duel);
                if(duel!=null)
                {
                    range.SetOrbit(duel.bearing+180,1,310);
                    hud.EnableDuel(duel);
                    if(Array.IndexOf(args,"-afLobbyProbe")>=0) StartCoroutine(CheckLobbyMatch());
                    if(Array.IndexOf(args,"-afDuelProbe")>=0) StartCoroutine(CheckDuel());
                    pilot.freeLook=guest.freeLook=true;
                }
                navigation = new NavigationSphere(setup.length, hud.Settings.Style);
                hud.Settings.Changed += navigation.Style;
                testFjord=fjord && link==null && Array.IndexOf(args,"-afFjordProbe")>=0;
                testOcean=ocean && link==null && Array.IndexOf(args,"-afOceanProbe")>=0;
                if(testOcean) StartCoroutine(CheckOcean());
                else if(testFjord) StartCoroutine(CheckFjord());
                else if (probe == null && Application.isFocused) GrabMouse();
            }
        }

        internal static void ReturnToMenu()
        {
            menuRequested = true;
            SceneManager.LoadScene(SunriseOcean.SceneName);
        }

        void Update()
        {
            if(testFjord || testOcean) return;
            var k = Keyboard.current;
            if (hud != null && probe == null && !mapOpen)
            {
                bool toggle = k != null && k.f4Key.wasPressedThisFrame;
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
                    if (hud.Settings.Closing || (k != null && (k.escapeKey.wasPressedThisFrame || toggle)))
                    {
                        hud.Settings.Close();
                        if (Application.isFocused) GrabMouse();
                    }
                    return;
                }
            }
            if(duel==null && probe==null && link==null && k!=null && (k.f2Key.wasPressedThisFrame || k.f3Key.wasPressedThisFrame))
            {
                SceneManager.LoadScene(k.f3Key.wasPressedThisFrame
                    ? (ocean?"Fjord":SunriseOcean.SceneName) : (World?"FlightLab":"Fjord"));
                return;
            }
            if(World && k!=null && (k.mKey.wasPressedThisFrame || (mapOpen && k.escapeKey.wasPressedThisFrame)))
            {
                if(duel!=null) duel.placing=false;
                mapOpen=!mapOpen;
                if(mapOpen) { Cursor.lockState=CursorLockMode.None; Cursor.visible=true; }
                else GrabMouse();
                pilot.ReleaseAxes();
                return;
            }
            if(duel!=null && Application.isFocused)
            {
                if(k!=null && k.rKey.wasPressedThisFrame) { LaunchDuel(duel.rules); return; }
                if(duel.Result==null) DuelInput(k);
            }
            if(mapOpen)
            {
                pilot.ReleaseAxes();
                pilot.freeLook=true;
                var mouse=Mouse.current;
                if(duel==null && link==null && mouse!=null && mouse.leftButton.wasPressedThisFrame)
                {
                    Vector2 p=mouse.position.ReadValue();
                    p.y=Screen.height-p.y;
                    if(FjordMap.Bounds.Contains(p))
                    {
                        hud?.ResetMotion();
                        ships[local].PlaceForSurvey(fjord ? fjord.Point(p) : FjordMap.SeaPoint(p));
                        mapOpen=false;
                        GrabMouse();
                    }
                }
                return;
            }
            if (k != null && k.escapeKey.wasPressedThisFrame)
            {
                if (link != null) Application.Quit();
                else ReturnToMenu();
                return;
            }
            if (k != null && k.hKey.wasPressedThisFrame) help = !help;
            if (k != null && k.cKey.wasPressedThisFrame) showCompass = !showCompass;
            // The paired probe supplies its own aim and ends before the solo camera tests.
            if (probe != null) probe.Update(ref pilot, view, local, link, link == null ? range : null,
                art[local],roots[local],setup.length,combat);
            else if (Application.isFocused)
            {
                PilotKeys.Read(ref pilot);
                stores?.Input(k,view[0].position,view[0].rotation);
                if(duel!=null)
                {
                    pilot.failures=pilot.trigger=pilot.reset=0;
                    pilot.firing=false;
                    pilot.freeLook=true;
                    pilot.gatling=duel.control[0].Selected==1;
                }
            }
            else { pilot.ReleaseAxes(); pilot.freeLook = false; }
        }

        void DuelInput(Keyboard k)
        {
            var control=duel.control[0];
            if(k!=null)
            {
                if(k.tabKey.wasPressedThisFrame)
                {
                    duel.commandMode=!duel.commandMode;
                    duel.placing=false;
                    return;
                }
                if(k.digit1Key.wasPressedThisFrame) control.Select(0);
                if(k.digit2Key.wasPressedThisFrame) control.Select(1);
                if(k.fKey.wasPressedThisFrame) control.Select(1-control.Selected);
                if(k.spaceKey.wasPressedThisFrame) control.Toggle();
                pilot.gatling=control.Selected==1;
            }
            var mouse=Mouse.current;
            if(mouse==null) return;
            Vector2 point=mouse.position.ReadValue();
            point.y=Screen.height-point.y;
            if(!mapOpen) point=new Vector2(Screen.width*.5f,Screen.height*.5f);
            if(!duel.commandMode)
            {
                if(mouse.rightButton.wasPressedThisFrame) control.Pop();
                if(mouse.leftButton.wasPressedThisFrame)
                {
                    int id=hud.PickShip(point,false);
                    if(id>=0) control.Lock(duel.Contact(id));
                }
                return;
            }
            if(!mapOpen) return;
            ChartOrder(point,mouse.leftButton.wasPressedThisFrame,mouse.rightButton.wasPressedThisFrame,
                mouse.rightButton.wasReleasedThisFrame,mouse.scroll.y.ReadValue());
        }

        void ChartOrder(Vector2 point,bool left,bool right,bool release,float scroll)
        {
            if(duel.placing && left) { duel.placing=false; return; }
            if(!duel.placing && (left || right) && FjordMap.Bounds.Contains(point))
            {
                int id=hud.PickShip(point,true);
                if(left && id>0 && id<duel.Side) duel.selected=id;
                else if(duel.selected>0)
                {
                    var pilotAI=duel.pilots[duel.selected];
                    if(left && id>=duel.Side)
                    {
                        if(duel.Contact(id).IsDetected) pilotAI.Attack(id);
                    }
                    else
                    {
                        duel.pending=FjordMap.SeaPoint(point);
                        duel.pending.y=OrderAltitude(view[duel.selected].position.y);
                        if(right) duel.placing=true;
                        else pilotAI.Move(duel.pending);
                    }
                }
            }
            if(!duel.placing || duel.selected<1) return;
            if(scroll!=0)
            {
                float steps=Mathf.Abs(scroll)>=120?Mathf.Round(scroll/120):Mathf.Sign(scroll);
                duel.pending.y=OrderAltitude(duel.pending.y+steps*100);
            }
            if(release)
            {
                duel.pending.y=OrderAltitude(duel.pending.y);
                duel.pilots[duel.selected].Move(duel.pending);
                duel.placing=false;
            }
        }

        float OrderAltitude(float y)
        {
            float floor=Mathf.Min(setup.ceiling,duel.Height(duel.pending)+100);
            return Mathf.Clamp(y,floor,setup.ceiling);
        }

        void FixedUpdate()
        {
            if(duel!=null && duel.Result!=null)
            {
                for(int i=0;i<count;i++) view[i]=ships[i].Read();
                return;
            }
            if(duel!=null)
            {
                duel.BeforeStep(ships,view,ticks);
                pilot.freeLook=guest.freeLook=true;
            }
            if(stores!=null && duel==null) view[0]=ships[0].Read();
            stores?.Tick(view,ticks);
            if(testFjord) tickStart=System.Diagnostics.Stopwatch.GetTimestamp();
            link?.Poll(ref guest, view, ref combat);
            if (local == 1)
            {
                if(!link.Connected) combat.traces.Clear();
                hud?.SampleMotion(view[local],link.Connected ? link.SnapshotStep : -1);
                link.SendInput(pilot);
                return;
            }
            for (int i = 0; i < count; i++)
            {
                ships[i].Step(i == 0 ? pilot : duel!=null ? duel.commands[i] : guest, Time.fixedDeltaTime);
                view[i] = ships[i].Read();
                if(duel!=null)
                {
                    weapons.Automatic(i,ships[i],duel.control[i],i==0 && pilot.highExplosive);
                }
                else weapons.Fire(i,i==0?pilot:guest,view[i]);
            }
            weapons.Step(syncScene:true);
            for(int i=0;i<count;i++) view[i]=ships[i].SampledState;
            duel?.Resolve(view,combat,ticks);
            if(duel!=null && duel.Result!=null)
            {
                combat.traces.Clear();
                for(int i=0;i<count;i++) roots[i].GetComponent<Rigidbody>().isKinematic=true;
            }
            hud?.SampleMotion(view[local],weapons.StepIndex);
            if (++ticks % 2 == 0) link?.SendState(view[0], view[1],weapons);
            if(testFjord) MeasureTick();
        }

        bool chartHidesCamera;
        void LateUpdate()
        {
            if (headless) return;
            if(mapOpen && range.Camera.enabled)
            {
                chartHidesCamera=true;
                range.Camera.enabled=false;
            }
            else if(!mapOpen && chartHidesCamera)
            {
                chartHidesCamera=false;
                range.Camera.enabled=true;
            }
            for (int i = 0; i < count; i++)
            {
                if (local == 1)
                {
                    float blend = 1 - Mathf.Exp(-25 * Time.deltaTime);
                    roots[i].SetPositionAndRotation(
                        Vector3.Lerp(roots[i].position, view[i].position, blend),
                        Quaternion.Slerp(roots[i].rotation, view[i].rotation, blend));
                }
                if(mapOpen) art[i].Hide(combat.guns[i].smallShots);
                else art[i].Show(view[i],combat.guns[i].smallShots);
            }
            range.Follow(roots[local], probe == null && !mapOpen && !hud.Settings.Editing && !testFjord && !testOcean);
            effects.Draw(combat,local,mapOpen,weapons?.StepIndex??0);
            if (probe == null || link == null) pilot.sight = range.Camera.transform.forward;
            bool live = local == 0 || link.Connected;
            navigation.Draw(roots[local],art[local],view[local],live && showCompass && !range.Profile && !mapOpen);
            string mode = duel!=null ? (ocean?"OCEAN SKIRMISH":"FJORD SKIRMISH") : link == null ? (ocean ? "SUNRISE OCEAN" : fjord ? "FJORD" : "TEST RANGE") :
                local == 1 ? "CLIENT" : link.Connected ? "HOST / LINKED" : "HOST / WAITING";
            hud.Draw(view[local], mode, help, blueSetup?blueSetup:setup, pilot, combat.guns[local], World, mapOpen, live,
                probe != null && probe.HideHud);
            if(stores!=null) hud.Stores(stores);
            if(duel!=null) hud.DrawDuel(duel,range.Camera,mapOpen,view,ticks);
        }

        void GrabMouse()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void OnApplicationFocus(bool focused)
        {
            if(!focused && duel!=null) duel.placing=false;
            if (range == null || probe != null || testFjord || testOcean) return;
            if (focused && !mapOpen && !hud.Settings.Editing) GrabMouse();
            else { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        void OnDestroy()
        {
            if(blueSetup) Destroy(blueSetup);
            if(redSetup) Destroy(redSetup);
            shapes?.Dispose();
            hud?.Dispose();
            navigation?.Dispose();
            effects?.Dispose();
            link?.Dispose();
            if (range != null && probe == null) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }
    }
}
