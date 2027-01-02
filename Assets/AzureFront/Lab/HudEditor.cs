using UnityEngine;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    public sealed partial class HudSettings
    {
        int index;
        Button instrument, visibility, anchor;
        readonly SliderInt[] sliders = new SliderInt[3];
        readonly Label[] values = new Label[3];
        static readonly string[] Anchors = { "Top left", "Top", "Top right", "Left", "Center", "Right",
            "Bottom left", "Bottom", "Bottom right" };

        void BuildEditor(VisualElement panel)
        {
            VisualElement Row(string text)
            {
                var row = new VisualElement();
                row.AddToClassList("row");
                var label = new Label(text);
                label.AddToClassList("caption");
                row.Add(label);
                panel.Add(row);
                return row;
            }
            var choice = Row("Instrument");
            void Step(int delta)
            {
                index = (index + delta + Style.layout.Length) % Style.layout.Length;
                RefreshEditor(Style);
            }
            choice.Add(new Button(() => Step(-1)) { text = "<" });
            choice.Add(instrument = new Button(() => Step(1)));
            choice.Add(new Button(() => Step(1)) { text = ">" });
            Row("Display").Add(visibility = new Button(() =>
            {
                var p = Style.layout[index];
                p.hidden = !p.hidden;
                Edit(p);
            }));
            Row("Anchor").Add(anchor = new Button(() =>
            {
                var p = Style.layout[index];
                p.anchor = (p.anchor + 1) % Anchors.Length;
                p.x = p.y = 0;
                Edit(p);
            }));
            string[] names = { "Size", "Horizontal", "Vertical" };
            for (int i = 0; i < sliders.Length; i++)
            {
                int slot = i;
                var row = Row(names[i]);
                var slider = sliders[i] = i == 0 ? new SliderInt(50,200) : new SliderInt(-1000,1000);
                slider.style.flexGrow = 1;
                slider.RegisterValueChangedCallback(e =>
                {
                    var p = Style.layout[index];
                    if (slot == 0) p.scale = e.newValue;
                    else if (slot == 1) p.x = e.newValue;
                    else p.y = e.newValue;
                    Edit(p);
                });
                row.Add(slider);
                row.Add(values[i] = new Label());
                values[i].style.width = 52;
            }
            Row("Reset").Add(new Button(() => Edit(HudLayout.Data.Defaults()[index])) { text = "This instrument" });
        }

        void Edit(HudPlacement item)
        {
            // Copy on edit so Cancel restores the original array.
            var s = Style;
            s.layout = (HudPlacement[])s.layout.Clone();
            s.layout[index] = item;
            RefreshEditor(s);
            Preview(s);
        }

        void RefreshEditor(HudStyle s)
        {
            var item = s.layout[index];
            instrument.text = item.label;
            visibility.text = item.hidden ? "Hidden" : "Visible";
            anchor.text = Anchors[item.anchor];
            sliders[0].SetValueWithoutNotify(item.scale);
            sliders[1].SetValueWithoutNotify(item.x);
            sliders[2].SetValueWithoutNotify(item.y);
            values[0].text = item.scale + "%";
            values[1].text = item.x.ToString();
            values[2].text = item.y.ToString();
        }
    }
}
