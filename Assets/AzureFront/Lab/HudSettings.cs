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

        public static HudStyle Default => new() { hex = "97FF72", opacity = 90, size = 100, markerSize = 100 };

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

    public sealed class HudSettings
    {
        public HudStyle Style { get; private set; } = HudStyle.Load();
        public event Action<HudStyle> Changed;
        public bool Editing { get; private set; }
        public bool Closing { get; private set; }
        HudStyle original;
        readonly VisualElement menu = new() { name = "settings" };
        readonly TextField hex = new() { name = "hex" };
        readonly SliderInt opacity = new(1, 100) { name = "opacity" };
        readonly Label percent = new();
        readonly Label error = new("Use six HEX digits, e.g. #97FF72");
        readonly Button save = new() { text = "Apply", name = "apply" };
        readonly Button[] size = new Button[4], markers = new Button[4];
        readonly VisualElement swatch = new();

        public HudSettings(VisualElement root, bool inFlight)
        {
            root.Add(menu);
            menu.styleSheets.Add(Resources.Load<StyleSheet>("HudSettings"));
            menu.style.display = DisplayStyle.None;
            menu.Add(new Label("FLIGHT  /  HUD") { name = "title" });
            menu.Add(new Label(inFlight ? "Live preview   /   Flight continues" : "Combat display   /   Color and scale"));
            VisualElement Row(string label)
            {
                var row = new VisualElement();
                row.AddToClassList("row");
                var caption = new Label(label); caption.AddToClassList("caption"); row.Add(caption);
                menu.Add(row);
                return row;
            }
            var tint = Row("HEX color");
            tint.Add(hex);
            swatch.name = "swatch";
            tint.Add(swatch);
            menu.Add(error);
            error.name = "error";
            var alpha = Row("Opacity");
            alpha.Add(opacity);
            alpha.Add(percent);
            hex.RegisterValueChangedCallback(e =>
            {
                bool valid = HudStyle.Parse(e.newValue, out var rgb);
                save.SetEnabled(valid);
                error.style.visibility = valid ? Visibility.Hidden : Visibility.Visible;
                if (valid) { var s = Style; s.hex = rgb; Preview(s); }
            });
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
            actions.Add(new Button(() => ResetFields(HudStyle.Default)) { text = "Defaults" });
            actions.Add(new Button(() => Closing = true) { text = "Cancel" });
            save.clicked += () => { Style.Save(); original = Style; Closing = true; };
            actions.Add(save);
        }

        void Preview(HudStyle s)
        {
            if (s.hex != Style.hex || !Editing) s.TintPanel(menu);
            Style = s;
            percent.text = s.opacity + "%";
            swatch.style.backgroundColor = s.Ink;
            for (int i = 0; i < 4; i++)
            {
                markers[i].EnableInClassList("selected", (i + 1) * 25 == s.markerSize);
                size[i].EnableInClassList("selected", (i + 1) * 25 == s.size);
            }
            Changed?.Invoke(s);
        }

        void ResetFields(HudStyle s)
        {
            hex.SetValueWithoutNotify("#" + s.hex);
            opacity.SetValueWithoutNotify(s.opacity);
            save.SetEnabled(true);
            error.style.visibility = Visibility.Hidden;
            Preview(s);
        }

        public void Layout(bool inFlight)
        {
            float m = Mathf.Min(1, Mathf.Min(Screen.width / 440f, Screen.height / 480f));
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
