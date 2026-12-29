using AzureFront.Flight;
using AzureFront.Combat;
using UnityEngine;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    public sealed partial class Instruments : System.IDisposable
    {
        public readonly HudSettings Settings;
        HudStyle Style => Settings.Style;
        readonly PanelSettings panel = ScriptableObject.CreateInstance<PanelSettings>();
        readonly UIDocument document;
        readonly VisualElement flight = new() { name = "flight" };
        readonly FjordMap fjord;
        readonly bool solo;
        readonly Label status, heading, course, speed, height, bank, vertical, throttle, timing;
        readonly Label assist, weapon, load, hull, report, hints, footer, waiting;
        readonly Label[,] turbines = new Label[4, 3];
        readonly Label[] marks = new Label[7];
        readonly Label thrust, loadFactor, altitudeSet;
        readonly VisualElement topLeft = new() { name = "topLeft" }, topRight = new() { name = "topRight" };
        readonly VisualElement bottomLeft = new() { name = "bottomLeft" }, bottomRight = new() { name = "bottomRight" };
        readonly VisualElement center = new(), bottom = new(), alt = new(), powerScale = new();
        float tapeAltitude, thrustFraction;
        bool tapesReady;
        int lastBand = int.MinValue;
        int previousStep = -1, previousRun;
        Vector3 previousVelocity;
        float? normalG;
        float nextUpdate;
        int previousWidth, previousHeight;
        float lastScale;

        static void Place(VisualElement element, float x, float y, float w, float h)
        {
            var a = element.style;
            a.position = Position.Absolute;
            a.left = x; a.top = y; a.width = w; a.height = h;
        }

        static Label Text(VisualElement parent, float x, float y, float w, int size, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            Place(l, x, y, w, size + 8);
            l.AddToClassList("instrument");
            l.style.unityTextAlign = align;
            if (size == 15) l.AddToClassList("instrument-small");
            else if (size == 25) l.AddToClassList("instrument-primary");
            else l.style.fontSize = size;
            parent.Add(l);
            return l;
        }

        public Instruments(GameObject owner, FjordMap terrain, bool single)
        {
            fjord = terrain;
            solo = single;
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("HudTheme");
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            var host = new GameObject("Flight display");
            host.SetActive(false);
            host.transform.SetParent(owner.transform, false);
            document = host.AddComponent<UIDocument>();
            document.panelSettings = panel;
            host.SetActive(true);
            var root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.style.unityFontDefinition = FontDefinition.FromFont(Resources.Load<Font>("Airborne"));
            root.styleSheets.Add(Resources.Load<StyleSheet>("HudFlight"));
            root.Add(flight);
            flight.generateVisualContent += Lines;
            foreach (var group in new[] { topLeft, topRight, bottomLeft, bottomRight, center, bottom, alt, powerScale })
                flight.Add(group);
            const TextAnchor left = TextAnchor.MiddleLeft, right = TextAnchor.MiddleRight;
            status = Text(topLeft, 0, 4, 430, 18, left);
            timing = Text(topLeft, 0, 31, 430, 16, left);
            assist = Text(topRight, 0, 4, 438, 18, right);
            hull = Text(topRight, 0, 31, 438, 17, right);
            heading = Text(center, 124, 3, 112, 25);
            course = Text(center, 40, 49, 280, 16);
            speed = Text(center, 0, 86, 360, 25);
            Text(alt, 0, 0, 140, 17).text = "ALT M";
            height = Text(alt, 4, 155, 116, 27);
            altitudeSet = Text(alt, 0, -23, 140, 15);
            vertical = Text(alt, 0, 310, 140, 19);
            loadFactor = Text(alt, 0, 337, 140, 19);
            for (int i = 0; i < marks.Length; i++) marks[i] = Text(alt, 28, 0, 80, 16, right);
            Text(powerScale, 100, -8, 140, 17).text = "THRUST";
            thrust = Text(powerScale, 122, 0, 114, 24);
            for (int i = 0; i <= 5; i++)
                Text(powerScale, 0, 291 - i * 52, 78, 16, right).text = (20 * i).ToString();
            bank = Text(powerScale, 100, 337, 140, 17);
            throttle = Text(bottomLeft, 0, 0, 350, 18, left);
            Text(bottomLeft, 0, 35, 46, 16, left).text = "ENG";
            string[] headings = { "POWER", "TILT", "YAW" };
            for (int i = 0; i < 4; i++)
            {
                Text(bottomLeft, 0, 60 + i * 23, 46, 16, left).text = $"{i + 1} {(i < 2 ? 'L' : 'R')}";
                for (int j = 0; j < 3; j++)
                {
                    if (i == 0) Text(bottomLeft, 50 + j * 76, 35, 72, 16, right).text = headings[j];
                    turbines[i, j] = Text(bottomLeft, 50 + j * 76, 60 + i * 23, 72, 16, right);
                }
            }
            weapon = Text(bottomRight, 0, 0, 442, 19, right);
            load = Text(bottomRight, 0, 39, 442, 17, right);
            report = Text(bottomRight, 0, 76, 442, 15, TextAnchor.UpperRight);
            report.AddToClassList("instrument-reports");
            report.style.height = StyleKeyword.Null;
            hints = Text(bottom, 170, 0, 560, 15);
            hints.AddToClassList("instrument-help");
            hints.style.height = StyleKeyword.Null;
            hints.text = "W/S ALT   A/D HDG   Q/E ROLL   SHIFT/CTRL THR\nARROWS NOZZLES   I ASSIST   1-4 FAILURE   R RESET\nLMB FIRE   F MOUNT   B AP/HE   RMB FREE LOOK\nC RING   V SIDE   H HELP   ESC " + (solo ? "MENU" : "QUIT");
            footer = Text(bottom, 0, 119, 900, 15);
            waiting = Text(root, 0, 48, Screen.width, 19);

            waiting.text = "CLIENT   /   WAITING FOR HOST";
            BuildChart(root);
            waiting.BringToFront();
            host.AddComponent<HudPerformance>().Attach(root, false);
            Settings = new HudSettings(root, true);
            Settings.Changed += _ => ApplyInk();
            ApplyInk();
        }

        void ApplyInk()
        {
            flight.style.color = Style.Ink;
            waiting.style.color = Style.Ink;
            LayoutChart();
            flight.MarkDirtyRepaint();
        }

        float w, h, margin, side, inset;
        void Layout(float fit)
        {
            float scale = fit * Style.Scale;
            w = Screen.width / scale;
            h = Screen.height / scale;
            margin = 30 / Style.Scale;
            inset = 24 / Style.Scale;
            side = w * .255f;
            Place(flight, (Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
            flight.style.scale = new Scale(new Vector3(scale, scale, 1));
            Place(topLeft, margin, inset, 430, 64);
            Place(topRight, w - margin - 438, inset, 438, 64);
            Place(bottomLeft, margin, h - inset - 159, 350, 159);
            Place(bottomRight, w - margin - 442, h - inset - 159, 442, 159);
            Place(center, w / 2 - 180, inset, 360, 128);
            Place(bottom, w / 2 - 450, h - inset - 142, 900, 142);
            Place(alt, side - 140, h / 2 - 173, 240, 380);
            Place(powerScale, w - side - 100, h / 2 - 173, 240, 380);
            flight.MarkDirtyRepaint();
        }

        public void ResetMotion()
        {
            previousStep = -1;
            normalG = null;
        }

        public void SampleMotion(FlightState state, int step)
        {
            if (step < 0) { ResetMotion(); return; }
            if (step == previousStep) return;
            int elapsed = step - previousStep;
            normalG = null;
            Vector3 gravity = Physics.gravity;
            if (previousStep >= 0 && elapsed > 0 && elapsed <= 10 && state.run == previousRun && gravity.sqrMagnitude > 0)
            {
                Vector3 acceleration = (state.velocity - previousVelocity) / (elapsed * Time.fixedDeltaTime);
                normalG = Vector3.Dot(acceleration - gravity, state.rotation * Vector3.up) / gravity.magnitude;
            }
            previousVelocity = state.velocity;
            previousStep = step;
            previousRun = state.run;
        }

        void UpdateTapes(FlightState state)
        {
            float thrustValue = Vector4.Dot(state.enginePower, Vector4.one) * .25f;
            if (tapesReady && tapeAltitude == state.position.y && thrustFraction == thrustValue) return;
            if (!tapesReady || Mathf.RoundToInt(tapeAltitude) != Mathf.RoundToInt(state.position.y))
                height.text = $"{state.position.y:F0}";
            if (!tapesReady || Mathf.RoundToInt(thrustValue * 100) != Mathf.RoundToInt(thrustFraction * 100))
                thrust.text = $"{thrustValue * 100:F0}%";
            tapesReady = true;
            flight.MarkDirtyRepaint();
            tapeAltitude = state.position.y;
            thrustFraction = thrustValue;
            int first = Mathf.FloorToInt(tapeAltitude / 50f) - 3;
            for (int i = 0; i < marks.Length; i++)
            {
                int value = (first + i) * 50;
                float offset = tapeAltitude - value;
                bool visible = Mathf.Abs(offset) <= 130 && Mathf.Abs(offset) > 32;
                marks[i].style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (first != lastBand) marks[i].text = value.ToString();
                if (!visible) continue;
                marks[i].style.top = 161 + offset;
            }
            lastBand = first;
            thrust.style.top = 287 - 260 * thrustFraction;

        }

        void Lines(MeshGenerationContext ctx)
        {
            var pen = ctx.painter2D;
            pen.lineWidth = 1.6f;
            pen.strokeColor = Style.Ink;
            pen.BeginPath();
            void Line(float x, float y, float a, float b)
            {
                pen.MoveTo(new Vector2(x, y));
                pen.LineTo(new Vector2(a, b));
            }
            void Pointer(float x, float y, float sign)
            {
                pen.MoveTo(new Vector2(x, y));
                pen.LineTo(new Vector2(x + sign * 16, y - 21));
                pen.LineTo(new Vector2(x + sign * 140, y - 21));
                pen.LineTo(new Vector2(x + sign * 140, y + 21));
                pen.LineTo(new Vector2(x + sign * 16, y + 21));
                pen.ClosePath();
            }
            float cx = w / 2, cy = h / 2;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float x = cx + sign * 52, edge = sign < 0 ? margin : w - margin;
                Line(edge, inset, edge - sign * 204, inset);
                Line(edge, h - inset - 128, edge - sign * 276, h - inset - 128);
                Line(x, inset, x, inset + 42);
                Line(x, inset + 21, x + sign * 122, inset + 21);
                Line(cx + sign * 8, cy, cx + sign * 22, cy);
                Line(cx, cy + sign * 8, cx, cy + sign * 17);
            }
            Line(cx - 52, inset, cx + 52, inset);
            Line(cx - 52, inset + 42, cx + 52, inset + 42);
            Line(side, cy - 130, side, cy + 130);
            Pointer(side, cy, -1);
            int start = Mathf.CeilToInt((tapeAltitude - 130) / 10f);
            for (int i = start; i * 10 <= tapeAltitude + 130; i++)
            {
                float dy = tapeAltitude - i * 10;
                if (Mathf.Abs(dy) > 22) Line(side, cy + dy, side - (i % 5 == 0 ? 22 : 9), cy + dy);
            }
            float axis = w - side, current = cy + 130 - thrustFraction * 260;
            Line(axis, cy - 130, axis, cy + 130);
            for (int i = 0; i <= 20; i++)
            {
                float y = cy + 130 - i * 13;
                Line(axis, y, axis - (i % 4 == 0 ? 18 : 8), y);
            }
            Pointer(axis, current, 1);
            pen.Stroke();
            if (thrustFraction > 0)
            {
                pen.lineWidth = 5;
                pen.BeginPath();
                Line(axis, cy + 130, axis, current);
                pen.Stroke();
            }
        }

        static string Reload(int ticks) => ticks == 0 ? "READY" : $"{ticks * SimulationTime.Step:F2}s";

        static string Hit(GunStatus gun)
        {
            if (gun.hits == null) return "";
            string text = "";
            foreach (var hit in gun.hits)
            {
                if (hit.ticks <= 0) break;
                if (text.Length > 0) text += "\n";
                text += HitLine(hit);
            }
            return text;
        }

        static string HitLine(HitReport gun)
        {
            string part = gun.target switch
            {
                (int)HitPart.Structure => "STRUCTURE",
                > (int)HitPart.Structure => "MODULE " + (gun.target - (int)HitPart.Structure),
                >= 0 and < 6 => "PLATE " + gun.target,
                (int)HitPart.Hull => "HULL",
                (int)HitPart.Missile => "MISSILE",
                (int)HitPart.Bomb => "BOMB",
                >= (int)HitPart.FirstEngine and <= (int)HitPart.LastEngine => "TURBINE " + (gun.target - (int)HitPart.FirstEngine + 1),
                _ => ""
            };
            string result = gun.result == Result.Penetrated ? (gun.damage == 0 ? "0 HP" : $"-{gun.damage} HP") : gun.result.ToString().ToUpperInvariant();
            string count = gun.count > 1 ? $" x{gun.count}" : "";
            return $"{gun.round}{count}  {part}  A{gun.armour}  {result}  {gun.remaining} HP LEFT";
        }

        internal void Draw(FlightState s, string mode, bool help, SpearSetup ship, PilotCommand pilot, GunStatus gun,
            bool world, bool map, bool live, bool hidden, IHudSource panel = null, string linkError = null)
        {
            float fit = Mathf.Max(.01f, Mathf.Min(Screen.width / 1360f, Screen.height / 760f));
            if (previousWidth != Screen.width || previousHeight != Screen.height || lastScale != Style.Scale)
            {
                previousWidth = Screen.width; previousHeight = Screen.height; lastScale = Style.Scale;
                Layout(fit);
                Settings.Layout(true);
                waiting.style.width = Screen.width;
                LayoutChart();
            }
            if (!live) waiting.text = linkError ?? "CLIENT   /   WAITING FOR HOST";
            waiting.style.display = live || hidden ? DisplayStyle.None : DisplayStyle.Flex;
            chart.style.display = map ? DisplayStyle.Flex : DisplayStyle.None;
            flight.style.display = live && !map && !hidden ? DisplayStyle.Flex : DisplayStyle.None;
            if (map) DrawChart(s.position, live);
            if (!live || map || hidden) { nextUpdate = 0; return; }
            hints.style.display = help ? DisplayStyle.Flex : DisplayStyle.None;
            UpdateTapes(s);
            if (Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + 0.05f;
            if (panel != null) Stores(panel);
            status.text = "SPEAR  /  " + mode;
            timing.text = $"{ship.mass.Tonnes:F0} T" + (s.accelerationTime > 0 ?
                $"    0-{ship.cruiseKmh:F0} KM/H  {s.accelerationTime:F2}s" : "");
            assist.text = (s.assist ? "ASSIST" : "MANUAL") + (pilot.freeLook && commandLabel == null ? "   MOUNTS LOCKED" : "");
            hull.text = s.hullHp <= 0 ? (commandLabel == null ? "HULL LOST   /   R RESET" : "HULL LOST   /   R RESTART MATCH") : $"HULL  {s.hullHp} HP";
            Vector3 angles = s.rotation.eulerAngles;
            heading.text = $"{Mathf.RoundToInt(angles.y) % 360:000}°";
            course.text = !s.assist ? "" : $"HDG SET  {Mathf.Repeat(Mathf.Round(s.heading), 360):000}°";
            float kmh = s.velocity.magnitude * 3.6f;
            speed.text = $"{kmh:F1} KM/H";
            bank.text = $"ROLL {Mathf.DeltaAngle(0, angles.z):+0.0;-0.0;0}°";
            vertical.text = $"{s.velocity.y:+0.0;-0.0;0.0} M/S";
            loadFactor.text = normalG.HasValue ? $"{normalG.Value:+0.00;-0.00;0.00} G" : "";
            altitudeSet.text = s.assist ? $"SET {s.altitude:F0} M" : "";
            throttle.text = $"LEVER {s.throttle * 100:F0}%    LIFT {s.lift * 100:F0}%";
            for (int i = 0; i < 4; i++)
            {
                string power = s.engineHp[i] <= 0 ? "OFF" : $"{s.enginePower[i] * 100:F0}%";
                turbines[i, 0].text = power;
                turbines[i, 1].text = $"{s.tilt[i]:F1}°";
                turbines[i, 2].text = $"{s.swivel[i]:F1}°";
            }
            weapon.text = pilot.gatling ? "CIWS  /  20 MM APDS" : "MAIN  /  2 x 203 MM  " + (pilot.highExplosive ? "HE" : "AP");
            load.text = s.hullHp <= 0 ? "" : pilot.gatling ? $"FIRED {gun.smallShots}" :
                $"L {Reload(gun.left)}   R {Reload(gun.right)}" + (gun.delay > 0 ? $"   WAIT {gun.delay * SimulationTime.Step:F2}s" : "");
            report.text = Hit(gun);
            string terrain = "";
            if (world)
            {
                var p = s.position;
                float agl = p.y - (fjord ? Mathf.Max(0, fjord.Height(p)) : 0);
                terrain = $"{agl:F0} M AGL    M MAP    ";
                if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > FjordMap.Radius) terrain += "OUTSIDE MAP    ";
            }
            footer.text = terrain + (solo && commandLabel == null ? "F2 RANGE/FJORD    F3 OCEAN/FJORD    " : "") + "F4 HUD    F5 FPS";
        }

        public void Dispose()
        {
            if (document) Object.Destroy(document.gameObject);
            Object.Destroy(panel);
        }
    }
}
