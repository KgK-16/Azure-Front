using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    [Serializable]
    internal sealed class HudSymbol
    {
        public string id, world, chart;
        public float radius, mapRadius, frame, expand;
        internal static bool Known(string shape) => shape is "box" or "diamond" or "triangle" or "cross";
    }

    [Serializable]
    internal struct HudPlacement
    {
        public string id, label;
        public int anchor, x, y, width, height, scale, pivotX, pivotY;
        public float inset;
        public bool hidden;

        // The pivot stays fixed when a user scales a tape or a text group.
        internal void Place(VisualElement element, float w, float h, float global)
        {
            var s = element.style;
            s.display = hidden ? DisplayStyle.None : DisplayStyle.Flex;
            s.position = Position.Absolute;
            float ax = anchor % 3 * .5f, ay = anchor / 3 * .5f;
            float px = pivotX > 0 ? pivotX : width * ax;
            float py = pivotY > 0 ? pivotY : height * ay;
            float k = scale * .01f;
            if (width > 0)
            {
                k = Mathf.Min(k, Mathf.Min(w/width, h/height));
                s.scale = new Scale(new Vector3(k,k,1));
                s.width = width;
                s.height = height;
                s.transformOrigin = new TransformOrigin(px, py);
                float left = w * Mathf.Lerp(inset / 100, 1 - inset / 100, ax) + x / global;
                float top = h * ay + y / global;
                s.left = Mathf.Clamp(left, px*k, Mathf.Max(px*k,w-(width-px)*k)) - px;
                s.top = Mathf.Clamp(top, py*k, Mathf.Max(py*k,h-(height-py)*k)) - py;
                return;
            }
            // Aircraft readouts have intrinsic text dimensions.
            float ew = element.resolvedStyle.width, eh = element.resolvedStyle.height;
            if (!float.IsFinite(ew) || !float.IsFinite(eh)) ew = eh = 0;
            if (ew > 0 && eh > 0) k = Mathf.Min(k, Mathf.Min(w/ew,h/eh));
            s.scale = new Scale(new Vector3(k,k,1));
            s.left = Mathf.Clamp(w * ax + x, ew*k*ax, w-ew*k*(1-ax));
            s.top = Mathf.Clamp(h * ay + y, eh*k*ay, h-eh*k*(1-ay));
            var u = Length.Percent(100 * ax);
            var v = Length.Percent(100 * ay);
            s.transformOrigin = new TransformOrigin(u,v);
            s.translate = new Translate(Length.Percent(-100*ax), Length.Percent(-100*ay));
        }
    }

    [Serializable]
    public sealed class HudLayout
    {
        [SerializeField] string[] palette;
        [SerializeField] HudPlacement[] instruments;
        [SerializeField] HudSymbol[] markers;
        Dictionary<string,HudSymbol> symbols;
        static HudLayout shared;
        internal static HudLayout Data => shared ??= Read();
        internal static void Mount(string resource, VisualElement host)
        {
            var template = Resources.Load<VisualTreeAsset>(resource);
            if (!template) throw new FormatException("Missing HUD template " + resource);
            template.CloneTree(host);
        }

        public static void Validate()
        {
            shared = Read();
            var ship = new VisualElement();
            var plane = new VisualElement();
            Mount("HudShip",ship);
            Mount("HudAircraft",plane);
            var ids = new HashSet<string>();
            foreach (var root in new[] {ship,plane})
                foreach (var child in root.Children())
                    if (!ids.Add(child.name)) throw new FormatException("Duplicate HUD element " + child.name);
            foreach (var item in shared.instruments)
            {
                if (!ids.Remove(item.id)) throw new FormatException("Unbound HUD placement " + item.id);
                if (item.width > 0 != (ship.Q(item.id) != null))
                    throw new FormatException("Unexpected HUD dimensions " + item.id);
            }
            if (ids.Count != 0) throw new FormatException("Missing HUD placements " + string.Join(", ",ids));
            void Require(VisualElement parent,string id)
            {
                if (parent.Q<Label>(id) == null) throw new FormatException("Missing HUD field " + id);
            }
            foreach (string key in "status timing assist hull heading course speed height altitudeSet vertical loadFactor thrust bank throttle weapon load report hints footer inventory ordnance".Split(' '))
                Require(ship,key);
            foreach (string key in "title readout attitude controls".Split(' ')) Require(plane,key);
            for (int i = 0; i < 7; i++) Require(ship,"mark" + i);
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 3; j++) Require(ship,$"turbine{i}_{j}");
        }

        static HudLayout Read()
        {
            var data = JsonUtility.FromJson<HudLayout>(Resources.Load<TextAsset>("HudLayout").text);
            data.symbols = new();
            if (data.palette.Length != 5) throw new FormatException("HUD palette requires five colors");
            foreach (var color in data.palette)
                if (!HudStyle.Parse(color, out _)) throw new FormatException("Invalid HUD color " + color);
            foreach (var m in data.markers)
            {
                if (!HudSymbol.Known(m.world) || !HudSymbol.Known(m.chart) || m.radius <= 0 ||
                    m.mapRadius <= 0 || m.expand < 1 || m.frame < 0)
                    throw new FormatException("Invalid HUD marker " + m.id);
                data.symbols.Add(m.id,m);
            }
            foreach (var vehicle in Flight.VehicleRegistry.All) data.Symbol(vehicle.kind, vehicle.id);
            data.Symbol("missile");
            data.Symbol("player");
            var ids = new HashSet<string>();
            foreach (var p in data.instruments)
                if (!ids.Add(p.id) || p.scale is < 50 or > 200 || p.anchor is < 0 or > 8 ||
                    p.width < 0 || p.height < 0 || (p.width == 0) != (p.height == 0) || p.inset < 0 || p.inset > 50)
                    throw new FormatException("Invalid HUD instrument " + p.id);
            foreach (string key in "status defense engines weapons heading help altitude power stores sight title readout attitude controls".Split(' '))
                if (!ids.Contains(key)) throw new FormatException("Missing HUD instrument " + key);
            return data;
        }

        internal HudSymbol Symbol(string kind, string id = null) =>
            id != null && symbols.TryGetValue(id, out var custom) ? custom : symbols[kind];
        internal HudPlacement[] Defaults() => (HudPlacement[])instruments.Clone();
        internal HudStyle Palette()
        {
            Color Get(int i) { ColorUtility.TryParseHtmlString("#" + palette[i],out var c); return c; }
            return new HudStyle { hex = palette[0], player = Get(1), enemy = Get(2), danger = Get(3),
                ally = Get(4), paletteVersion = 1, opacity = 90, size = 100, markerSize = 100 };
        }
    }
}
