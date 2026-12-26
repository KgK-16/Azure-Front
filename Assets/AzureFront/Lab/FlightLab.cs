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
        readonly FlightState[] view = new FlightState[2];
        readonly SpearFlight[] ships = new SpearFlight[2];
        readonly SpearModel[] art = new SpearModel[2];
        readonly Transform[] roots = new Transform[2];
        TestRange range;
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
        internal static bool FighterSelected;
        static bool startupHandled, menuRequested;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStartup() => FighterSelected=startupHandled=menuRequested=false;
        bool mapOpen;

        void Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 100;
            var args = Environment.GetCommandLineArgs();
            fjord=GetComponent<FjordMap>();
            ocean=GetComponent<SunriseOcean>();
            if(!startupHandled)
            {
                startupHandled=true;
                MainMenu.RestoreDisplay(args);
                bool lab=Array.IndexOf(args,"-afLab")>=0 || Array.IndexOf(args,"-afProbe")>=0 || Array.IndexOf(args,"-afBench")>=0;
                bool sea=Array.IndexOf(args,"-afOcean")>=0 || Array.IndexOf(args,"-afOceanProbe")>=0;
                bool direct = lab || sea || Application.isBatchMode || Array.IndexOf(args,"-afFjordProbe")>=0 ||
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
                FighterSelected = menuRequested = false;
                enabled = false;
                ocean.Build();
                var camera = new TestRange(new Shapes(finish), ocean:ocean).Camera;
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
            var shapes = new Shapes(finish);
            if(fjord) fjord.Build(shapes,headless);
            if(ocean && !headless) ocean.Build();
            if (FighterSelected && !headless && link == null)
            {
                enabled = false;
                gameObject.AddComponent<FighterLab>().Initialize(shapes,fjord,ocean);
                return;
            }
            for (int i = 0; i < count; i++)
            {
                var obj = new GameObject("Spear " + (i + 1));
                roots[i] = obj.transform;
                roots[i].position = fjord ? FjordMap.StartPoint(i) : ocean ? SunriseOcean.StartPoint(i,setup.initialAltitude) :
                    new Vector3(i * 140, setup.initialAltitude, i * 75);
                view[i].position = roots[i].position;
                view[i].rotation = Quaternion.Euler(0,World?FjordMap.Bearing(i):0,0);
                roots[i].rotation=view[i].rotation;
                if (!client)
                {
                    obj.AddComponent<BoxCollider>().size = new Vector3(15, 10, setup.length);
                    var rb = obj.AddComponent<Rigidbody>();
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    ships[i] = new SpearFlight(rb, setup,World?FjordMap.Bearing(i):0);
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
            if(probe==null && link==null && k!=null && (k.f2Key.wasPressedThisFrame || k.f3Key.wasPressedThisFrame))
            {
                SceneManager.LoadScene(k.f3Key.wasPressedThisFrame
                    ? (ocean?"Fjord":SunriseOcean.SceneName) : (World?"FlightLab":"Fjord"));
                return;
            }
            if(World && k!=null && (k.mKey.wasPressedThisFrame || (mapOpen && k.escapeKey.wasPressedThisFrame)))
            {
                mapOpen=!mapOpen;
                if(mapOpen) { Cursor.lockState=CursorLockMode.None; Cursor.visible=true; }
                else GrabMouse();
                pilot.ReleaseAxes();
                return;
            }
            if(mapOpen)
            {
                pilot.ReleaseAxes();
                pilot.freeLook=true;
                var mouse=Mouse.current;
                if(link==null && mouse!=null && mouse.leftButton.wasPressedThisFrame)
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
            else if (Application.isFocused) PilotKeys.Read(ref pilot);
            else { pilot.ReleaseAxes(); pilot.freeLook = false; }
        }

        void FixedUpdate()
        {
            if(testFjord) tickStart=System.Diagnostics.Stopwatch.GetTimestamp();
            link?.Poll(ref guest, view, ref combat);
            if (local == 1)
            {
                hud?.SampleMotion(view[local],link.Connected ? link.SnapshotStep : -1);
                link.SendInput(pilot);
                return;
            }
            for (int i = 0; i < count; i++)
            {
                ships[i].Step(i == 0 ? pilot : guest, Time.fixedDeltaTime);
                view[i] = ships[i].Read();
                weapons.Fire(i,i==0?pilot:guest,view[i]);
            }
            Physics.SyncTransforms();
            weapons.Step();
            for(int i=0;i<count;i++) view[i]=ships[i].Read();
            hud?.SampleMotion(view[local],weapons.StepIndex);
            if (++ticks % 2 == 0) link?.SendState(view[0], view[1],weapons);
            if(testFjord) MeasureTick();
        }

        void LateUpdate()
        {
            if (headless) return;
            for (int i = 0; i < count; i++)
            {
                if (local == 1)
                {
                    float blend = 1 - Mathf.Exp(-25 * Time.deltaTime);
                    roots[i].SetPositionAndRotation(
                        Vector3.Lerp(roots[i].position, view[i].position, blend),
                        Quaternion.Slerp(roots[i].rotation, view[i].rotation, blend));
                }
                art[i].Show(view[i],combat.guns[i].smallShots);
            }
            range.Follow(roots[local], probe == null && !mapOpen && !hud.Settings.Editing && !testFjord && !testOcean);
            effects.Draw(combat,local);
            if (probe == null || link == null) pilot.sight = range.Camera.transform.forward;
            bool live = local == 0 || link.Connected;
            navigation.Draw(roots[local],art[local],view[local],live && showCompass && !range.Profile && !mapOpen);
            string mode = link == null ? (ocean ? "SUNRISE OCEAN" : fjord ? "FJORD" : "TEST RANGE") :
                local == 1 ? "CLIENT" : link.Connected ? "HOST / LINKED" : "HOST / WAITING";
            hud.Draw(view[local], mode, help, setup, pilot, combat.guns[local], World, mapOpen, live,
                probe != null && probe.HideHud);
        }

        void GrabMouse()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void OnApplicationFocus(bool focused)
        {
            if (range == null || probe != null || testFjord || testOcean) return;
            if (focused && !mapOpen && !hud.Settings.Editing) GrabMouse();
            else { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        void OnDestroy()
        {
            hud?.Dispose();
            navigation?.Dispose();
            effects?.Dispose();
            link?.Dispose();
            if (range != null && probe == null) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }
    }
}
