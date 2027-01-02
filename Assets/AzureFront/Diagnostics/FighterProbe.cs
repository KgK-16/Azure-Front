#if UNITY_EDITOR || AF_DIAGNOSTICS
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    // Explicit development run only. Never adds a station or modifies aircraft state.
    public sealed class FighterProbe : MonoBehaviour
    {
        public static bool Active { get; private set; }
        Keyboard keyboard;
        FighterLab lab;
        string view;
        const string Dir = "Logs/FighterShots/";
        float deadline;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            Active = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afFighterProbe") >= 0;
            if (!Active) return;
            var host = new GameObject("Fighter checks");
            DontDestroyOnLoad(host);
            host.AddComponent<FighterProbe>();
        }

        void Update()
        {
            if (Time.realtimeSinceStartup > deadline)
            {
                Debug.LogError("FAIL fighter timeout");
                Application.Quit(1);
            }
        }

        static void Check(bool ok, string detail)
        {
            if (!ok)
            {
                Application.Quit(1);
                throw new System.Exception("FAIL fighter " + detail);
            }
            Debug.Log("[FIGHTER PLAYER] " + detail);
        }

        Button Button(string id)
        {
            foreach (var doc in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                var b = doc.rootVisualElement?.Q<Button>(id);
                if (b != null) return b;
            }
            return null;
        }

        IEnumerator Submit(string id)
        {
            while (Button(id) == null) yield return null;
            yield return null;
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = Button(id);
                Button(id).SendEvent(submit);
            }
            yield return null;
            yield return null;
            Debug.Log("[FIGHTER PLAYER] submit " + id);
        }

        IEnumerator KeyPress(Key key, int frames = 1)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            for (int i = 0; i < frames; i++) yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        IEnumerator Shot(string name)
        {
            var doc = FindFirstObjectByType<UIDocument>();
            var panel = doc.panelSettings;
            var target = new RenderTexture(Screen.width, Screen.height, 24);
            var ui = new RenderTexture(Screen.width, Screen.height, 24);
            var cam = Camera.main;
            cam.targetTexture = target;
            panel.targetTexture = ui;
            var root = doc.rootVisualElement;
            for (int i = 0; i < 4; i++) yield return null;
            if (view != null)
            {
                foreach (var e in root.Children()) e.style.display = DisplayStyle.None;
                PositionCamera();
                if (cam.orthographic) DrawStations(root);
            }
            for (int i = 0; i < 5; i++) yield return null;
            // Project markers and render against the same aircraft pose.
            if (view != null) PositionCamera();
            else if (lab) lab.Follow();
            cam.Render();
            var old = RenderTexture.active;
            var tex = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            Color[] Read(RenderTexture rt)
            {
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                return tex.GetPixels();
            }
            var scene = Read(target);
            var ink = view == null || cam.orthographic ? Read(ui) : new Color[scene.Length];
            for (int i = 0; i < scene.Length; i++)
            {
                float a = ink[i].a;
                var c = ink[i].linear + scene[i].linear * (1 - a);
                scene[i] = c.gamma;
                scene[i].a = 1;
            }
            tex.SetPixels(scene);
            tex.Apply();
            RenderTexture.active = old;
            File.WriteAllBytes(Dir + name + ".png", tex.EncodeToPNG());
            panel.targetTexture = cam.targetTexture = null;
            Destroy(ui);
            Destroy(target);
            Destroy(tex);
            root.Q("probe")?.RemoveFromHierarchy();
        }

        IEnumerator Arena(string scene)
        {
            do { yield return null; lab = FindFirstObjectByType<FighterLab>(); }
            while (SceneManager.GetActiveScene().name != scene || !lab || lab.flight == null);
            yield return Shot(scene);
            Check(lab.flight.body.position.y > 2900 && lab.readout.text.Contains("KM/H") &&
                !FindFirstObjectByType<MainMenu>() && lab.chase, scene + " " + lab.readout.text);
        }

        IEnumerator Start()
        {
            deadline = Time.realtimeSinceStartup + 240;
            Time.captureDeltaTime = .02f;
            Directory.CreateDirectory(Dir);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.EnableDevice(keyboard);
            yield return Submit("singleplayer");
            yield return Submit("sandbox");
            Check(Button("vehicle").text == "S-70 Spear", "Spear default");
            yield return Submit("vehicle");
            Check(Button("vehicle").text == AzureFront.Flight.VehicleRegistry.Default(true).label, "fighter selected");
            yield return Shot("Sandbox");
            yield return Submit("Fjord");
            yield return Arena("Fjord");
            var f = lab.flight;
            yield return KeyPress(Key.F4);
            Check(lab.overlay.Q("settings").resolvedStyle.display == DisplayStyle.Flex, "HUD settings");
            yield return KeyPress(Key.Escape);
            Check(lab.overlay.Q("settings").resolvedStyle.display == DisplayStyle.None, "close settings");
            yield return KeyPress(Key.LeftShift, 12);
            Check(f.command.power > f.solver.data.throttle, "throttle");
            for (int i = 0; i < 2 && FighterGuidance.Mode != FighterGuidance.Scheme.Manual; i++)
                yield return KeyPress(Key.I);
            Check(FighterGuidance.Mode == FighterGuidance.Scheme.Manual, "full manual");
            yield return KeyPress(Key.D, 7);
            Check(f.body.angularVelocity.z < 0, "right roll");
            yield return KeyPress(Key.R);
            yield return KeyPress(Key.E, 7);
            Check(f.body.angularVelocity.y > 0, "right yaw");
            yield return KeyPress(Key.R);
            yield return KeyPress(Key.S, 50);
            float peak = f.solver.state[0].alpha;
            yield return KeyPress(Key.W, 18);
            for (int i = 0; i < 220; i++) yield return null;
            float final = f.solver.state[0].alpha;
            Check(peak > 20 && Mathf.Abs(final) < 9 && f.body.position.y > 2500, $"stall {peak:F2} recovered {final:F2} at {f.body.position.y:F1}");
            yield return KeyPress(Key.R);
            Check(Mathf.Abs(f.body.position.y - 3000) < 1 && f.body.angularVelocity.magnitude < .01f, "restart");
            lab.review = true;

            foreach (string name in new[] { "Oblique", "Aft", "Top", "Side", "Rear" })
            {
                view = name;
                yield return Shot(name);
            }
            view = null;
            lab.review = false;
            // A scene change creates a fresh display.
            yield return KeyPress(Key.F3);
            yield return Arena(SunriseOcean.SceneName);
            yield return KeyPress(Key.F3);
            yield return Arena("Fjord");
            yield return KeyPress(Key.Escape);
            yield return Submit("singleplayer");
            yield return Submit("sandbox");
            Check(Button("vehicle").text == "S-70 Spear", "return to menu");
            yield return Submit("Fjord");
            while (!GameObject.Find(AzureFront.Flight.VehicleRegistry.Default(false).label + " 1")) yield return null;
            yield return Shot("Spear");
            Check(!FindFirstObjectByType<FighterLab>(), "Spear launch PASS");
            Application.Quit(0);
        }

        void PositionCamera()
        {
            if (view == null) return;
            var t = lab.flight.body.transform;
            var cam = lab.chase;
            cam.orthographic = view != "Oblique" && view != "Aft";
            cam.orthographicSize = view == "Top" ? 12 : view == "Side" ? 7 : 6;
            var q = view switch
            {
                "Top" => Quaternion.Euler(90, 0, 0),
                "Side" => Quaternion.Euler(0, -90, 0),
                "Rear" => Quaternion.identity,
                "Aft" => Quaternion.Euler(28, -34, 0),
                _ => Quaternion.Euler(47, -128, 0)
            };
            cam.transform.SetPositionAndRotation(t.position + t.forward - q * Vector3.forward * 28, q);
        }

        void DrawStations(VisualElement parent)
        {
            var layer = new VisualElement { name = "probe" };
            layer.style.position = Position.Absolute;
            layer.style.width = Screen.width;
            layer.style.height = Screen.height;
            parent.Add(layer);
            var lines = new System.Collections.Generic.List<(Vector2 a, Vector2 b, Color ink)>();
            layer.generateVisualContent += ctx =>
            {
                var pen = ctx.painter2D;
                pen.lineWidth = 2;
                foreach (var line in lines)
                {
                    pen.strokeColor = line.ink;
                    pen.BeginPath();
                    pen.MoveTo(line.a);
                    pen.LineTo(line.b);
                    pen.Stroke();
                }
            };
            var s = lab.flight.solver;
            var root = lab.flight.body.transform;
            Vector2 ScreenPoint(Vector3 p)
            {
                var v = lab.chase.WorldToScreenPoint(root.TransformPoint(p));
                return new(v.x, Screen.height - v.y);
            }
            void Line(Vector2 a, Vector2 b, Color color)
            {
                lines.Add((a, b, color));
            }
            void Caption(Vector2 at, string text, Color color, int width = 106)
            {
                var tag = new Label(text);
                tag.style.position = Position.Absolute;
                tag.style.backgroundColor = new Color(.01f, .045f, .09f, .91f);
                tag.style.color = color;
                tag.style.left = at.x - width / 2;
                tag.style.top = at.y - 13;
                tag.style.width = width;
                tag.style.height = 26;
                tag.style.fontSize = 15;
                tag.style.unityTextAlign = TextAnchor.MiddleCenter;
                layer.Add(tag);
            }
            void Mark(Vector2 p, Vector2 end, string label, Color color)
            {
                Line(p, end, color);
                Line(p - Vector2.one * 4, p + Vector2.one * 4, color);
                Line(p + new Vector2(4, -4), p + new Vector2(-4, 4), color);
                Caption(end, label, color);
            }
            for (int i = 0; i < 9; i++)
            {
                var station = s.data.stations[i];
                var p = ScreenPoint(station.position);
                var d = ScreenPoint(station.position + s.state[i].force.normalized * 1.35f) - p;
                if (d.magnitude > 1)
                {
                    Line(p, p + d, Color.yellow);
                    for (int sign = -1; sign <= 1; sign += 2)
                        Line(p + d, p + d + (Vector2)(Quaternion.Euler(0, 0, sign * 25) * (-d.normalized * 10)), Color.yellow);
                }
                float side = i % 2 == 0 ? -1 : 1;
                float w = Screen.width, h = Screen.height;
                float row = i switch { 0 or 1 => .34f, 2 or 3 => .72f, 4 or 5 => .19f, 6 or 7 => .85f, _ => .63f };
                if (view == "Top") row = i switch { 0 or 1 => .4f, 2 or 3 => .81f, 4 or 5 => .67f, 6 or 7 => .94f, _ => .22f };
                var end = new Vector2(w * (.5f + .41f * side), h * row);
                if (view == "Side")
                    end = new Vector2(w * (i switch { 0 or 1 => .54f, 2 or 3 => .28f, 4 or 5 => .4f, 6 or 7 => .16f, _ => .7f }), h * (side < 0 ? .16f : .83f));
                Mark(p, end, station.id, Color.cyan);
            }
            var center = ScreenPoint(s.data.com);
            Mark(center, center + new Vector2(200, -135), "CoM", Color.white);
            foreach (var axis in new[] { Vector3.right, Vector3.up, Vector3.forward })
            {
                var delta = ScreenPoint(s.data.com + axis) - center;
                if (delta.magnitude < 1) continue;
                var ink = axis == Vector3.right ? new Color(1, .4f, .3f) : axis == Vector3.up ? Color.green : new Color(.4f, .7f, 1);
                Line(center, center + delta.normalized * 95, ink);
                Caption(center + delta.normalized * 108, axis == Vector3.right ? "+X" : axis == Vector3.up ? "+Y" : "+Z", ink, 44);
            }
            Caption(new(226, 26), view.ToUpperInvariant() + "    /    STATIONS     YELLOW = FORCE DIRECTION", Color.yellow, 420);
        }
    }
}
#endif
