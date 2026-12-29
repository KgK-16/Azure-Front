using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    public sealed partial class MainMenu : MonoBehaviour
    {
        const string Volume = "AzureFront.Volume", Limit = "AzureFront.FrameLimit";
        static readonly int[] Rates = { 60, 100, 120, 144, -1 };
        PanelSettings panel;
        internal VisualElement card;
        VisualElement page;
        Label section;
        HudSettings hud;
        HudPerformance performance;
        Action back;
        bool loading;
        int craft;
        bool fighter => craft != 0;
        string VehicleName => craft switch { 1 => FighterModel.Name, 2 => FighterModel.Recon, _ => "S-70 Spear" };

        public static void ApplyPreferences()
        {
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetInt(Volume, 100) / 100f);
            int cap = PlayerPrefs.GetInt(Limit, 100);
            Application.targetFrameRate = Array.IndexOf(Rates, cap) >= 0 ? cap : 100;
        }

        HudActions actions;
        void Start()
        {
            actions = GetComponent<HudActions>();
            ApplyPreferences();
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("HudTheme");
            var host = new GameObject("Main menu");
            host.SetActive(false);
            host.transform.SetParent(transform, false);
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = panel;
            host.SetActive(true);
            var root = document.rootVisualElement;
            root.style.unityFontDefinition = FontDefinition.FromFont(Resources.Load<Font>("Airborne"));
            root.styleSheets.Add(Resources.Load<StyleSheet>("MainMenu"));
            card = new VisualElement { name = "console" };
            root.Add(card);
            var crest = new VisualElement { name = "crest" };
            crest.generateVisualContent += Emblem;
            card.Add(crest);
            card.Add(new Label("AZURE FRONT") { name = "brand" });
            card.Add(section = new Label { name = "section" });
            card.Add(page = new VisualElement { name = "page" });
            card.Add(new Label("SUNRISE OCEAN    /    V " + Application.version) { name = "release" });
            performance = host.AddComponent<HudPerformance>();
            performance.Attach(root, true);
            hud = new HudSettings(root, false);
            root.RegisterCallback<GeometryChangedEvent>(_ => Layout());
            Layout();
            Home();
#if UNITY_EDITOR || AF_DIAGNOSTICS
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-afLobbyProbe") >= 0) StartCoroutine(ProbeHooks.Lobby(this));
#endif
        }

        void Layout()
        {
            float scale = Mathf.Min(Screen.width / 860f, Screen.height / 720f);
            scale = Mathf.Max(scale, Mathf.Min(Screen.width / 460f, Screen.height / 780f));
            card.style.left = Mathf.Max(0, (Screen.width - 424 * scale) * .12f);
            card.style.top = (Screen.height - 610 * scale) * .5f;
            card.style.scale = new Scale(new Vector3(scale, scale, 1));
            hud.Layout(false);
            LayoutLobby();
        }

        void Emblem(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.lineWidth = 2;
            p.strokeColor = hud.Style.SolidInk;
            p.BeginPath();
            for (int sign = -1; sign <= 1; sign += 2)
            {
                p.MoveTo(new Vector2(178, 4));
                p.LineTo(new Vector2(178 + sign * 24, 27));
                p.LineTo(new Vector2(178 + sign * 57, 27));
                p.LineTo(new Vector2(178 + sign * 70, 15));
                p.LineTo(new Vector2(178 + sign * 175, 15));
                p.MoveTo(new Vector2(178 + sign * 7, 20));
                p.LineTo(new Vector2(178, 34));
            }
            p.Stroke();
        }

        void Page(string title, Action previous)
        {
            page.Clear();
            page.RemoveFromClassList("settings");
            performance.ValueLabel = null;
            section.text = title;
            back = previous;
            card.schedule.Execute(TintMenu);
        }

        void TintMenu()
        {
            hud.Style.TintPanel(card);
            card.Q("crest").MarkDirtyRepaint();
        }

        Button Option(string id, string label, Action action, string info = "")
        {
            var button = new Button { name = id, text = label };
            if (action != null) button.clicked += action;
            if (info.Length > 0) button.Add(new Label(info) { pickingMode = PickingMode.Ignore });
            page.Add(button);
            return button;
        }

        void Home()
        {
            Page("MAIN MENU", null);
            Option("singleplayer", "Singleplayer", Singleplayer, ">");
            Option("multiplayer", "Multiplayer", null, "LOCKED").SetEnabled(false);
            Option("settingsPage", "Settings", Settings, ">");
            Option("exit", "Exit", () => Application.Quit());
        }

        void Sandbox()
        {
            Page("SANDBOX   /   SELECT ARENA", Singleplayer);
            var selection = FighterGuidance.Saved;
            Button vehicle = null, scheme = null;
            vehicle = Option("vehicle", VehicleName, () =>
            {
                craft = (craft + 1) % 3;
                vehicle.text = VehicleName;
                scheme.style.display = fighter ? DisplayStyle.Flex : DisplayStyle.None;
            }, "CHANGE");
            scheme = Option("flightControls", FighterGuidance.Name(selection), () =>
            {
                selection = FighterGuidance.Next(selection);
                PlayerPrefs.SetInt(FighterGuidance.ModeKey, (int)selection);
                scheme.text = FighterGuidance.Name(selection);
            }, "CONTROLS");
            scheme.style.display = fighter ? DisplayStyle.Flex : DisplayStyle.None;
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            page.Add(scroll);
            int maps = 0;
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                int index = i;
                string path = SceneUtility.GetScenePathByBuildIndex(i);
                string scene = Path.GetFileNameWithoutExtension(path);
                string caption = scene == "FlightLab" ? "Test Range" : scene;
                string category = scene == "Fjord" || scene == SunriseOcean.SceneName ? "MAP" : "RANGE";
                var entry = Option(scene, caption, () => Launch(index), category);
                if (category == "MAP") scroll.contentContainer.Insert(maps++, entry);
                else scroll.Add(entry);
            }
            Option("back", "Back", Singleplayer, "ESC");
        }

        void Launch(int index)
        {
            if (loading) return;
            new LaunchRequest(fighter ? Scenario.Fighter : Scenario.Range, recon: craft == 2).Queue();
            if (fighter) FighterGuidance.Mode = FighterGuidance.Saved;
            loading = true;
            section.text = "LOADING";
            page.SetEnabled(false);
            SceneManager.LoadSceneAsync(index);
        }

        void Settings()
        {
            Page("SETTINGS", Home);
            page.AddToClassList("settings");
            var volume = new SliderInt("Volume", 0, 100) { value = Mathf.RoundToInt(AudioListener.volume * 100) };
            var readout = new Label(volume.value + "%");
            volume.Add(readout);
            volume.RegisterValueChangedCallback(e =>
            {
                AudioListener.volume = e.newValue / 100f;
                PlayerPrefs.SetInt(Volume, e.newValue);
                readout.text = e.newValue + "%";
            });
            page.Add(volume);
            string Rate() => Application.targetFrameRate < 0 ? "UNLIMITED" : Application.targetFrameRate + " FPS";
            Option("limit", "Frame limit", () =>
            {
                int next = (Array.IndexOf(Rates, Application.targetFrameRate) + 1) % Rates.Length;
                Application.targetFrameRate = Rates[next];
                PlayerPrefs.SetInt(Limit, Rates[next]);
                page.Q<Button>("limit").Q<Label>().text = Rate();
            }, Rate());
            Option("bindings", "Controls", Bindings, ">");
            Option("display", "Display", DisplayPage, Video.Current().Size);
            string Clouds() => Atmosphere.Quality == 0 ? "LOW" : Atmosphere.Quality == 1 ? "MEDIUM" : "HIGH";
            Option("clouds", "Cloud quality", () =>
            {
                Atmosphere.SetQuality((Atmosphere.Quality + 1) % 3);
                page.Q<Button>("clouds").Q<Label>().text = Clouds();
            }, Clouds());
            performance.ValueLabel = Option("performance", "Performance", performance.Cycle, performance.Caption).Q<Label>();
            Option("hud", "Combat HUD", () =>
            {
                card.style.display = DisplayStyle.None;
                hud.Open();
            }, ">");
            Option("back", "Back", Home, "ESC");
        }

        void Bindings()
        {
            Page("CONTROLS", Settings);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            page.Add(scroll);
            foreach (var map in actions.Asset.actionMaps)
                foreach (var action in map.actions)
                    for (int i = 0; i < action.bindings.Count; i++)
                    {
                        int index = i;
                        string prefix = map.name + " / " + action.name;
                        var row = new Button { text = prefix + "    " + action.GetBindingDisplayString(index) };
                        row.clicked += () =>
                        {
                            if (actions.Listening) return;
                            scroll.SetEnabled(false);
                            row.text = "PRESS A CONTROL    /    ESC CANCEL";
                            actions.Change(action, index, () =>
                            {
                                row.text = prefix + "    " + action.GetBindingDisplayString(index);
                                scroll.SetEnabled(true);
                            });
                        };
                        scroll.Add(row);
                    }
            Option("resetControls", "Restore defaults", () => { if (!actions.Listening) { actions.Defaults(); Bindings(); } });
            Option("back", "Back", () => { if (!actions.Listening) Settings(); }, "ESC");
        }

        void Update()
        {
            if (loading || hud == null) return;
            bool escape = actions.Pressed("Back");
            if (hud.Editing)
            {
                if (hud.Closing || escape)
                {
                    hud.Close();
                    card.style.display = DisplayStyle.Flex;
                    TintMenu();
                }
                return;
            }
            if (escape) back?.Invoke();
            else CheckVideo();
        }

        void OnDestroy()
        {
            PlayerPrefs.Save();
            if (panel) Destroy(panel);
        }
    }
}
