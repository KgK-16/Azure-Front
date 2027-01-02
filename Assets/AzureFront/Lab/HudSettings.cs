using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    [Serializable]
    public struct HudStyle
    {
        const string Key = "AzureFront.Hud.v1";
        public string hex;
        public Color player, enemy, danger, ally;
        public int paletteVersion;
        public int opacity, size, markerSize;
        public float Scale => size / 100f;
        public Color Ink
        {
            get
            {
                ColorUtility.TryParseHtmlString("#" + hex, out Color c);
                c.a = opacity / 100f;
                return c;
            }
        }

        public Color SolidInk { get { Color ink = Ink; ink.a = 1; return ink; } }
        public bool LightPanel => SolidInk.linear.grayscale < .18f;

        public void TintPanel(VisualElement panel)
        {
            Color ink = SolidInk;
            panel.EnableInClassList("light", LightPanel);
            panel.style.color = panel.style.borderTopColor = panel.style.borderBottomColor = ink;
            panel.Query<TextElement>().ForEach(text =>
            {
                text.style.color = ink;
                if (text is Button) text.style.borderLeftColor = ink;
                if (text.name == "release") text.style.borderTopColor = ink;
            });
            panel.Query<SliderInt>().ForEach(slider =>
            {
                slider.Q(className: "unity-base-slider__dragger").style.backgroundColor = ink;
                slider.Q(className: "unity-base-slider__tracker").style.backgroundColor = new Color(ink.r, ink.g, ink.b, .4f);
            });
        }

        public static HudStyle Default => HudLayout.Data.Palette();
        [SerializeField] internal HudPlacement[] layout;

        internal HudPlacement Item(string id)
        {
            foreach (var item in layout) if (item.id == id) return item;
            throw new ArgumentException("Missing HUD placement " + id);
        }

        // Merge by stable ID so new defaults survive upgrades and reordering.
        internal HudStyle WithLayout()
        {
            var merged = HudLayout.Data.Defaults();
            if (layout != null)
                for (int i = 0; i < merged.Length; i++)
                    foreach (var saved in layout)
                        if (saved.id == merged[i].id && saved.anchor is >= 0 and <= 8 && saved.scale is >= 50 and <= 200)
                        {
                            merged[i].x = saved.x;
                            merged[i].y = saved.y;
                            merged[i].hidden = saved.hidden;
                            merged[i].scale = saved.scale;
                            merged[i].anchor = saved.anchor;
                            break;
                        }
            layout = merged;
            return this;
        }

        public static bool Parse(string input, out string rgb)
        {
            rgb = input.Trim();
            if (rgb.StartsWith("#")) rgb = rgb.Substring(1);
            rgb = rgb.ToUpperInvariant();
            return rgb.Length == 6 && ColorUtility.TryParseHtmlString("#" + rgb, out _);
        }

        public static HudStyle Load()
        {
            if (!PlayerPrefs.HasKey(Key)) return Default;
            try
            {
                var s = JsonUtility.FromJson<HudStyle>(PlayerPrefs.GetString(Key));
                if (s.hex != null && Parse(s.hex, out var rgb) && s.opacity >= 0 && s.opacity <= 100 &&
                    s.size >= 25 && s.size <= 100 && s.size % 25 == 0)
                {
                    if (s.markerSize < 25 || s.markerSize > 100 || s.markerSize % 25 != 0) s.markerSize = 100;
                    if (s.paletteVersion == 0)
                    {
                        var defaults = Default;
                        if (rgb == "97FF72") rgb = defaults.hex;
                        s.player = defaults.player;
                        s.enemy = defaults.enemy;
                        s.danger = defaults.danger;
                        s.ally = defaults.ally;
                        s.paletteVersion = 1;
                    }
                    s.hex = rgb;
                    if (s.opacity == 0) s.opacity = Default.opacity;
                    return s;
                }
            }
            catch (ArgumentException) { }
            return Default;
        }

        public void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }
    }

    public sealed partial class HudSettings
    {
        public HudStyle Style { get; private set; } = HudStyle.Load().WithLayout();
        public event Action<HudStyle> Changed;
        public bool Editing { get; private set; }
        public bool Closing { get; private set; }
        HudStyle original;
        readonly VisualElement menu = new() { name = "settings" };
        readonly TextField[] fields = new TextField[5];
        readonly SliderInt opacity = new(1, 100) { name = "opacity" };
        readonly Label percent = new();
        readonly Label error = new("Use six HEX digits, e.g. #FFFFFF");
        readonly Button save = new() { text = "Apply", name = "apply" };
        readonly Button[] size = new Button[4], markers = new Button[4];
        readonly VisualElement[] chips = new VisualElement[5];

        public HudSettings(VisualElement root, bool inFlight)
        {
            root.Add(menu);
            menu.styleSheets.Add(Resources.Load<StyleSheet>("HudSettings"));
            menu.style.display = DisplayStyle.None;
            menu.Add(new Label("FLIGHT  /  HUD") { name = "title" });
            menu.Add(new Label(inFlight ? "Live preview   /   Flight continues" : "Combat display   /   Color and scale"));
            var colors = new VisualElement();
            var instruments = new VisualElement();
            var tabs = new VisualElement();
            tabs.AddToClassList("row");
            menu.Add(tabs);
            menu.Add(colors);
            menu.Add(instruments);
            var paletteTab = new Button() { text = "Palette and scale" };
            var layoutTab = new Button() { text = "Instruments" };
            void Tab(bool edit)
            {
                paletteTab.EnableInClassList("selected",!edit);
                layoutTab.EnableInClassList("selected",edit);
                colors.style.display = edit ? DisplayStyle.None : DisplayStyle.Flex;
                instruments.style.display = edit ? DisplayStyle.Flex : DisplayStyle.None;
            }
            paletteTab.clicked += () => Tab(false);
            layoutTab.clicked += () => Tab(true);
            tabs.Add(paletteTab);
            tabs.Add(layoutTab);
            Tab(false);
            BuildEditor(instruments);
            VisualElement Row(string label)
            {
                var row = new VisualElement();
                row.AddToClassList("row");
                var caption = new Label(label); caption.AddToClassList("caption"); row.Add(caption);
                colors.Add(row);
                return row;
            }
            string[] names = { "Interface", "Player / lock", "Enemy", "Danger", "Ally" };
            for (int i = 0; i < fields.Length; i++)
            {
                var row = Row(names[i]);
                fields[i] = new TextField { maxLength = 7 };
                fields[i].AddToClassList("hex");
                fields[i].RegisterValueChangedCallback(_ => ReadColors());
                row.Add(fields[i]);
                chips[i] = new VisualElement();
                chips[i].AddToClassList("swatch");
                row.Add(chips[i]);
            }
            menu.Add(error);
            error.name = "error";
            var alpha = Row("Opacity");
            alpha.Add(opacity);
            alpha.Add(percent);
            opacity.RegisterValueChangedCallback(e =>
            {
                var s = Style; s.opacity = e.newValue; Preview(s);
            });
            var scale = Row("Size");
            var markerRow = Row("Markers");
            for (int i = 0; i < 4; i++)
            {
                int z = (i + 1) * 25;
                markerRow.Add(markers[i] = new Button(() => { var s = Style; s.markerSize = z; Preview(s); }) { text = z + "%" });
                scale.Add(size[i] = new Button(() => { var s = Style; s.size = z; Preview(s); }) { text = z + "%" });
            }
            var actions = new VisualElement();
            actions.AddToClassList("row");
            menu.Add(actions);
            actions.Add(new Button(() => ResetFields(HudStyle.Default.WithLayout())) { text = "Defaults" });
            actions.Add(new Button(() => Closing = true) { text = "Cancel" });
            save.clicked += () => { Style.Save(); original = Style; Closing = true; };
            actions.Add(save);
        }

        void ReadColors()
        {
            var s = Style;
            bool valid = true;
            for (int i = 0; i < fields.Length; i++)
            {
                if (!HudStyle.Parse(fields[i].value, out var rgb)) { valid = false; continue; }
                ColorUtility.TryParseHtmlString("#" + rgb, out Color c);
                switch (i)
                {
                    case 0: s.hex = rgb; break;
                    case 1: s.player = c; break;
                    case 2: s.enemy = c; break;
                    case 3: s.danger = c; break;
                    case 4: s.ally = c; break;
                }
            }
            save.SetEnabled(valid);
            error.style.visibility = valid ? Visibility.Hidden : Visibility.Visible;
            Preview(s);
        }

        void Preview(HudStyle s)
        {
            if (s.hex != Style.hex || !Editing) s.TintPanel(menu);
            Style = s;
            percent.text = s.opacity + "%";
            chips[0].style.backgroundColor = s.Ink;
            chips[1].style.backgroundColor = s.player;
            chips[2].style.backgroundColor = s.enemy;
            chips[3].style.backgroundColor = s.danger;
            chips[4].style.backgroundColor = s.ally;
            for (int i = 0; i < 4; i++)
            {
                markers[i].EnableInClassList("selected", (i + 1) * 25 == s.markerSize);
                size[i].EnableInClassList("selected", (i + 1) * 25 == s.size);
            }
            Changed?.Invoke(s);
        }

        void ResetFields(HudStyle s)
        {
            RefreshEditor(s);
            fields[0].SetValueWithoutNotify("#" + s.hex);
            fields[1].SetValueWithoutNotify("#" + ColorUtility.ToHtmlStringRGB(s.player));
            fields[2].SetValueWithoutNotify("#" + ColorUtility.ToHtmlStringRGB(s.enemy));
            fields[3].SetValueWithoutNotify("#" + ColorUtility.ToHtmlStringRGB(s.danger));
            fields[4].SetValueWithoutNotify("#" + ColorUtility.ToHtmlStringRGB(s.ally));
            opacity.SetValueWithoutNotify(s.opacity);
            save.SetEnabled(true);
            error.style.visibility = Visibility.Hidden;
            Preview(s);
        }

        public void Layout(bool inFlight)
        {
            float m = Mathf.Min(1, Mathf.Min(Screen.width / 440f, Screen.height / 660f));
            menu.style.left = inFlight && Screen.width >= 1000 ? Screen.width - 232 : Screen.width / 2f;
            menu.style.scale = new Scale(new Vector3(m, m, 1));
        }

        public void Open()
        {
            original = Style;
            ResetFields(Style);
            menu.style.display = DisplayStyle.Flex;
            Editing = true;
        }

        public void Close()
        {
            Preview(original);
            menu.style.display = DisplayStyle.None;
            Editing = Closing = false;
        }
    }
}
