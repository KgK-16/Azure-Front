using AirFront.Network;
using AirFront.Flight;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace AirFront.Lab
{
    // Только при запуске с -afProbe. Тестовые нажатия проходят через PilotKeys.
    public sealed class LabProbe
    {
        readonly Keyboard keyboard;
        readonly Mouse mouse;
        FlightState held;
        readonly string shots = System.IO.Path.Combine(Application.temporaryCachePath, "LabProbe");
        float start = -1;
        float resetSeen = -1;
        int stage;
        bool passed;
        Vector3 initialView;
        bool cameraPassed = true;
        public bool HideHud { get; private set; }

        public LabProbe()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.EnableDevice(keyboard);
            mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.EnableDevice(mouse);
            Debug.Log($"[AF PROBE] {Screen.width} x {Screen.height}, keyboard {keyboard.enabled}");
        }

        void Capture(string name)
        {
            System.IO.Directory.CreateDirectory(shots);
            Camera camera = Camera.main;
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            string path = System.IO.Path.Combine(shots, name + "-camera.png");
            RenderTexture.active = target;
            var pixels = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
            pixels.Apply();
            System.IO.File.WriteAllBytes(path,pixels.EncodeToPNG());
            Debug.Log("[AF PROBE] saved " + path);
            Object.Destroy(pixels);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
        }

        public void Update(ref PilotCommand input, FlightState[] view, int local, LocalLink link, TestRange range,
            SpearModel model,Transform ship,float length)
        {
            if (Time.realtimeSinceStartup > 50) { Debug.LogError("[AF PROBE] timeout"); Application.Quit(2); return; }
            if (link != null && !link.Connected && stage == 0 && resetSeen < 0) return;
            if (start < 0) start = Time.time;
            float t = Time.time - start;
            if (link != null && local == 0)
            {
                if (view[1].engineHp.y == 0 && view[1].velocity.z > 1 && view[0].engineHp.y > 0 &&
                    view[1].mainGun.x>15 && view[1].defenceGun.x<130) passed = true;
                if (passed && view[1].run > 0 && view[1].engineHp.y > 0 && resetSeen < 0) resetSeen = t;
                if (resetSeen >= 0 && t - resetSeen > 2.2f) Finish(true);
                return;
            }

            PilotKeys.Read(ref input, keyboard, mouse);
            if (local == 1) input.sight = new Vector3(0.8f,0.6f,0);
            if (stage == 0 && t > 0.3f)
            {
                if (range != null)
                {
                    initialView = range.Camera.transform.forward;
                    Capture("oblique");
                }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W,Key.D,Key.LeftShift));
                stage++;
            }
            else if (stage == 1 && t > 2.8f)
            {
                if(local == 1) InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Right));
                if (range != null)
                {
                    float drift = Vector3.Angle(initialView, range.Camera.transform.forward);
                    float rotation = Quaternion.Angle(Quaternion.identity,view[local].rotation);
                    cameraPassed = drift < 0.05f && rotation > 0.1f && view[local].velocity.y > 0.1f;
                    Debug.Log($"[AF PROBE] camera drift {drift:F3}, hull turn {rotation:F2}, climb {view[local].velocity.y:F2}");
                    Capture("climb"); HideHud = true; range.Profile = true;
                }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Digit2));
                stage++;
            }
            else if (stage == 2 && t > 3.3f)
            {
                if(local == 1) held = view[local];
                if (range != null) Capture("profile");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                stage++;
            }
            else if (stage == 3 && t > 3.9f)
            {
                if (range != null) { HideHud = false; range.Profile = false; }
                var s = view[local];
                passed = s.engineHp.y == 0 && s.engineHp.x > 0 && s.velocity.z > 1 && s.enginePower.y == 0;
                if (local == 1)
                {
                    Debug.Log($"[AF PROBE] replicated mounts {s.mainGun} {s.defenceGun}");
                    passed &= s.mainGun.x>15 && s.defenceGun.x<130;
                    passed &= input.freeLook && held.mainGun==s.mainGun && held.defenceGun==s.defenceGun;
                    InputSystem.QueueStateEvent(mouse,new MouseState());
                }
                Debug.Log($"[AF PROBE] speed {s.velocity.z:F2} m/s, HP {s.engineHp}");
                stage++;
            }
            else if (stage == 4 && t > 4.5f)
            {
                if (range != null) Capture("failure");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
                stage++;
            }
            else if (stage == 5 && t > 4.8f)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                stage++;
            }
            else if (stage == 6 && t > 5.7f)
            {
                var s = view[local];
                Debug.Log($"[AF PROBE] run {s.run} speed {s.velocity.magnitude:F3} HP {s.engineHp}");
                passed &= cameraPassed && s.run == 1 && s.velocity.magnitude < 0.1f && s.engineHp.y > 0;
                if (range == null) { Finish(passed); return; }
                range.SetOrbit(237,-24,248);
                stage++;
            }
            else if (stage == 7 && t > 11)
            {
                float radius=GunMount.SightRadius(length);
                Vector3 centerRay=range.Camera.transform.forward*radius;
                float Miss(Transform tube) => Vector3.Distance(centerRay,
                    NavigationSphere.Exit(tube.position-ship.position,tube.up,radius));
                float main=Miss(model.MainBarrel), defence=Miss(model.DefenceBarrel);
                Debug.Log($"[AF PROBE] aim errors {main:F5}, {defence:F5} m");
                Capture("aligned");
                range.SetOrbit(118,23,232);
                passed &= main<0.005f && defence<0.005f;
                stage++;
            }
            else if (stage == 8 && t > 12.35f)
            {
                Capture("tracking");
                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Right));
                stage++;
            }
            else if (stage == 9 && t > 12.65f)
            {
                held=view[local];
                passed &= input.freeLook;
                range.SetOrbit(118,-90,336);
                stage++;
            }
            else if (stage == 10 && t > 13.25f)
            {
                Capture("under");
                passed &= range.Camera.transform.forward.y>0.999f;
                range.SetOrbit(118,90,336);
                stage++;
            }
            else if (stage == 11 && t > 13.85f)
            {
                Capture("over");
                var s=view[local];
                bool fixedGuns = held.mainGun==s.mainGun && held.defenceGun==s.defenceGun;
                Debug.Log($"[AF PROBE] free look at both poles, mounts held {fixedGuns}");
                passed &= fixedGuns && range.Camera.transform.forward.y< -0.999f;
                range.SetOrbit(237,-24,248);
                InputSystem.QueueStateEvent(mouse,new MouseState());
                stage++;
            }
            else if (stage == 12 && t > 14.5f)
            {
                var s=view[local];
                passed &= !input.freeLook && held.mainGun!=s.mainGun && held.defenceGun!=s.defenceGun;
                Finish(passed);
            }
        }

        void Finish(bool ok)
        {
            Debug.Log("[AF PROBE] " + (ok ? "PASS" : "FAIL"));
            Application.Quit(ok ? 0 : 1);
        }
    }
}
