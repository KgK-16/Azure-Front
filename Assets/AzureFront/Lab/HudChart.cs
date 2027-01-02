using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    public sealed partial class Instruments
    {
        readonly VisualElement chart = new() { name = "chart" };
        readonly VisualElement viewport = new();
        float zoom = 1;
        Vector2 pan;
        readonly VisualElement surface = new();
        Label title, legend;

        static VisualElement Box(VisualElement parent, Color ink)
        {
            var box = new VisualElement();
            box.style.backgroundColor = ink;
            parent.Add(box);
            return box;
        }

        void BuildChart(VisualElement root)
        {
            root.Add(chart);
            chart.StretchToParentSize();

            title = Text(chart, 0, 8, Screen.width, 16);
            chart.Add(viewport);
            viewport.style.overflow = Overflow.Hidden;
            viewport.Add(surface);
            if (worldMap && worldMap.Chart) surface.style.backgroundImage = worldMap.Chart;
            legend = Text(chart, 0, 0, Screen.width, 16);
            legend.text = solo ? "Wheel zoom    MMB drag    LMB move ship    M close" : "M  Close      Flight continues";
        }

        void LayoutChart()
        {
            if (!worldMap) return;
            Color ink = Style.SolidInk;
            Color backing = Style.LightPanel ? Color.white : Color.black;
            chart.style.backgroundColor = backing;
            if (!worldMap.Chart) surface.style.backgroundColor = Style.LightPanel ? Color.gray : (Color)new Color32(23, 65, 88, 255);
            chart.style.color = ink;
            Rect r = MapView.Bounds;
            Place(viewport, r.x, r.y, r.width, r.height);
            PositionChart();
            title.style.width = legend.style.width = Screen.width;
            legend.style.top = r.yMax + 9;
            surface.Clear();
            for (int i = 1; i < 5; i++)
            {
                var grid = new Color(ink.r, ink.g, ink.b, .38f);
                var vertical = Box(surface, grid);
                Place(vertical, 0, 0, 1, 0);
                vertical.style.left = Length.Percent(i * 20);
                vertical.style.height = Length.Percent(100);
                var horizontal = Box(surface, grid);
                Place(horizontal, 0, 0, 0, 1);
                horizontal.style.top = Length.Percent(i * 20);
                horizontal.style.width = Length.Percent(100);
            }
            if (worldMap.Terrain == null) return;
            foreach (var site in worldMap.Terrain.Sites)
            {
                var anchor = new VisualElement();
                surface.Add(anchor);
                Place(anchor, 0, 0, 0, 0);
                anchor.style.left = Length.Percent(50 + site.Position.x * 100 / worldMap.Definition.span);
                anchor.style.top = Length.Percent(50 - site.Position.z * 100 / worldMap.Definition.span);
                var strip = Box(anchor, ink);
                int len = site.airfield ? 26 : 10;
                Place(strip, -4, -len / 2, 8, len);
                strip.style.rotate = new Rotate(new Angle(site.yaw, AngleUnit.Degree));
                var label = Text(anchor, 12, -12, 32, 16);
                label.style.backgroundColor = backing;
                label.text = site.id;
            }
        }

        // Pan is a fraction of the viewport, so resizing preserves the selected region.
        internal Vector2 Pixel(Vector3 p)
        {
            Rect r = MapView.Bounds;
            return r.center + r.width * (pan + zoom * new Vector2(p.x, -p.z) / worldMap.Definition.span);
        }

        internal Vector2 ChartPoint(Vector2 pixel)
        {
            Rect r = MapView.Bounds;
            return r.center + (pixel - r.center - r.width * pan) / zoom;
        }

        void PositionChart()
        {
            float limit = (zoom - 1) * .5f;
            pan = new Vector2(Mathf.Clamp(pan.x, -limit, limit), Mathf.Clamp(pan.y, -limit, limit));
            float side = MapView.Bounds.width;
            Place(surface, (pan.x - limit) * side, (pan.y - limit) * side, side * zoom, side * zoom);
            title.text = worldMap.Definition.label +
                $"    /    {worldMap.Definition.span / 1000 / zoom:0.##} KM    /    NORTH UP    /    {zoom:0.##}x";
        }

        internal void NavigateChart(Mouse mouse)
        {
            if (mouse == null) return;
            Rect r = MapView.Bounds;
            var point = mouse.position.ReadValue();
            point.y = Screen.height - point.y;
            if (!r.Contains(point)) return;
            float scroll = mouse.scroll.y.ReadValue();
            if (scroll != 0)
            {
                float old = zoom;
                float steps = Mathf.Abs(scroll) >= 120 ? scroll / 120 : Mathf.Sign(scroll);
                zoom = Mathf.Clamp(zoom * Mathf.Pow(1.25f, steps), 1, 32);
                Vector2 cursor = (point - r.center) / r.width;
                pan = cursor - (cursor - pan) * (zoom / old);
            }
            else if (mouse.middleButton.isPressed)
            {
                var delta = mouse.delta.ReadValue();
                pan += new Vector2(delta.x, -delta.y) / r.width;
            }
            else return;
            PositionChart();
        }
    }
}
