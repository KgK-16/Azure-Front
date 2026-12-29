using UnityEngine;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    public sealed partial class Instruments
    {
        readonly VisualElement chart = new() { name = "chart" };
        readonly VisualElement surface = new();
        readonly VisualElement marker = new();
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
            title.text = (fjord ? "FJORD" : "SUNRISE OCEAN") + "    /    75 x 75 KM    /    NORTH UP    /    15 KM GRID";
            chart.Add(surface);
            if (fjord) surface.style.backgroundImage = fjord.relief;
            chart.Add(marker);
            Place(Box(marker, Color.clear), 0, 5, 12, 2);
            Place(Box(marker, Color.clear), 5, 0, 2, 12);
            legend = Text(chart, 0, 0, Screen.width, 16);
            legend.text = solo ? "LMB  Move ship      M  Close      R  Reset after closing" : "M  Close      Flight continues";
        }

        void LayoutChart()
        {
            Color ink = Style.SolidInk;
            Color backing = Style.LightPanel ? Color.white : Color.black;
            chart.style.backgroundColor = backing;
            if (!fjord) surface.style.backgroundColor = Style.LightPanel ? Color.gray : (Color)new Color32(23, 65, 88, 255);
            chart.style.color = ink;
            foreach (var arm in marker.Children()) arm.style.backgroundColor = ink;
            Rect r = FjordMap.Bounds;
            Place(surface, r.x, r.y, r.width, r.height);
            title.style.width = legend.style.width = Screen.width;
            legend.style.top = r.yMax + 9;
            surface.Clear();
            for (int i = 1; i < 5; i++)
            {
                var grid = new Color(ink.r, ink.g, ink.b, .38f);
                Place(Box(surface, grid), i * r.width / 5, 0, 1, r.height);
                Place(Box(surface, grid), 0, i * r.height / 5, r.width, 1);
            }
            if (!fjord) return;
            foreach (var site in fjord.Sites)
            {
                Vector2 c = Pixel(site.Position) - r.position;
                var strip = Box(surface, ink);
                int len = site.airfield ? 26 : 10;
                Place(strip, c.x - 4, c.y - len / 2, 8, len);
                strip.style.rotate = new Rotate(new Angle(site.yaw, AngleUnit.Degree));
                var label = Text(surface, c.x + 12, c.y - 12, 32, 16);
                label.style.backgroundColor = backing;
                label.text = site.id;
            }
        }

        static Vector2 Pixel(Vector3 p) => FjordMap.Bounds.center + new Vector2(p.x, -p.z) * (FjordMap.Bounds.width / 75000);

        void DrawChart(Vector3 position, bool live)
        {
            marker.style.display = live ? DisplayStyle.Flex : DisplayStyle.None;
            var point = Pixel(position);
            Place(marker, point.x - 6, point.y - 6, 12, 12);
        }
    }
}

