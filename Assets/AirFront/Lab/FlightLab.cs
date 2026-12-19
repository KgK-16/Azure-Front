using System;
using UnityEngine;
using UnityEngine.InputSystem;
using AirFront.Flight;
using AirFront.Network;
using AirFront.Combat;

namespace AirFront.Lab
{
    public sealed class FlightLab : MonoBehaviour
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

        void Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 100;
            var args = Environment.GetCommandLineArgs();
            bool client = Array.IndexOf(args, "-afClient") >= 0;
            if (client || Array.IndexOf(args, "-afHost") >= 0) link = new LocalLink(client);
            local = client ? 1 : 0;
            count = link == null ? 1 : 2;
            headless = Application.isBatchMode;
            if (Array.IndexOf(args, "-afProbe") >= 0) probe = new LabProbe();
            var shapes = new Shapes(finish);
            for (int i = 0; i < count; i++)
            {
                var obj = new GameObject("Spear " + (i + 1));
                roots[i] = obj.transform;
                roots[i].position = new Vector3(i * 140, setup.initialAltitude, i * 75);
                view[i].position = roots[i].position;
                view[i].rotation = Quaternion.identity;
                if (!client)
                {
                    obj.AddComponent<BoxCollider>().size = new Vector3(15, 10, setup.length);
                    var rb = obj.AddComponent<Rigidbody>();
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    ships[i] = new SpearFlight(rb, setup);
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
                combat = weapons.frame;
                for(int i=0;i<count;i++) weapons.BindShip(i,roots[i]);
                for(int i=0;i<6;i++)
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
                    try { ShootingBench.Run(setup,view); Application.Quit(0); }
                    catch(Exception ex) { Debug.LogException(ex); Application.Quit(1); }
                    return;
                }
            }
            if (!headless)
            {
                range = new TestRange(shapes);
                effects = new GunneryView(shapes,range.Camera);
                navigation = new NavigationSphere(setup.length);
                hud = new Instruments();
                if (probe == null && Application.isFocused) GrabMouse();
            }
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k != null && k.escapeKey.wasPressedThisFrame) Application.Quit();
            if (k != null && k.hKey.wasPressedThisFrame) help = !help;
            if (k != null && k.cKey.wasPressedThisFrame) showCompass = !showCompass;
            if (probe != null) probe.Update(ref pilot, view, local, link, range, art[local],roots[local],setup.length,combat);
            else if (Application.isFocused) PilotKeys.Read(ref pilot);
            else { pilot.ReleaseAxes(); pilot.freeLook = false; }
        }

        void FixedUpdate()
        {
            link?.Poll(ref guest, view, ref combat);
            if (local == 1) { link.SendInput(pilot); return; }
            for (int i = 0; i < count; i++)
            {
                ships[i].Step(i == 0 ? pilot : guest, Time.fixedDeltaTime);
                view[i] = ships[i].Read();
                weapons.Fire(i,i==0?pilot:guest,view[i]);
            }
            Physics.SyncTransforms();
            weapons.Step();
            for(int i=0;i<count;i++) view[i]=ships[i].Read();
            if (++ticks % 2 == 0) link?.SendState(view[0], view[1],combat);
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
            range.Follow(roots[local], probe == null);
            effects.Draw(combat,local);
            pilot.sight = range.Camera.transform.forward;
            navigation.Draw(roots[local],art[local],view[local],showCompass && !range.Profile);
        }

        void OnGUI()
        {
            if (hud == null) return;
            string mode = link == null ? "ЛОКАЛЬНЫЙ ПОЛЁТ" :
                (local == 1 ? "КЛИЕНТ" : "ХОСТ") + (link.Connected ? "   /   2 ПИЛОТА" : "   /   ОЖИДАНИЕ");
            if (probe == null || !probe.HideHud) hud.Draw(view[local], mode, help, setup, pilot,combat.guns[local]);
        }

        void GrabMouse()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void OnApplicationFocus(bool focused)
        {
            if (range == null || probe != null) return;
            if (focused) GrabMouse();
            else { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        void OnDestroy()
        {
            navigation?.Dispose();
            effects?.Dispose();
            link?.Dispose();
            if (range != null && probe == null) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }
    }
}
