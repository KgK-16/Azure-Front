using UnityEngine;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    public sealed partial class Instruments
    {
        VisualElement overlay, paths, arrow;
        Label commandLabel, crosshair, selectedLabel;
        int lastDetails = -1;
        readonly string[] locks = new string[1101];
        readonly string[] distances = new string[1101];
        Tag[] tags;
        Vector2[] bends;
        int[] links;
        string[] allyNames, selectedNames;
        int fleetSize, blueCount, lastSecond = -1;
        Label battleClock;
        Color Friendly => Style.ally;
        float markerScale;
        int selectedShip;
        bool showOrders;
        readonly int[] captions = new int[16];
        int captionCount;

        sealed class Tag
        {
            public Label text;
            public Vector2 point;
            public Rect bounds;
            public Color color;
            public bool visible, edge, captioned;
            public int hp = -1, speed = -1, altitude = -1;
            public string details;
        }

        Color Amber => Style.danger;
        static readonly Color Backing = new(.025f, .055f, .085f, .86f);
        static readonly string[] Orders ={
            "MAIN HOLD    /    CIWS HOLD", "MAIN AUTO    /    CIWS HOLD",
            "MAIN HOLD    /    CIWS AUTO", "MAIN AUTO    /    CIWS AUTO"
        };

        bool remotePicture;
        internal void EnableDuel(int side, int count, bool remote = false, bool replay = false)
        {
            remotePicture = remote;
            blueCount = side;
            fleetSize = count;
            tags = new Tag[fleetSize + blueCount];
            bends = new Vector2[blueCount];
            links = new int[blueCount];
            allyNames = new string[blueCount];
            selectedNames = new string[blueCount];
            for (int i = 1; i < blueCount; i++)
            {
                allyNames[i] = "ALLY " + i;
                selectedNames[i] = "COMMAND    /    ALLY " + i;
            }
            var root = document.rootVisualElement;
            overlay = new VisualElement { pickingMode = PickingMode.Ignore };
            root.Insert(root.IndexOf(chart) + 1, overlay);
            overlay.StretchToParentSize();
            paths = new VisualElement { pickingMode = PickingMode.Ignore };
            overlay.Add(paths);
            paths.StretchToParentSize();
            paths.generateVisualContent += DrawPaths;
            for (int i = 1; i < tags.Length; i++)
            {
                var label = Text(overlay, 0, 0, 140, 14);
                label.style.backgroundColor = Backing;
                label.style.whiteSpace = WhiteSpace.NoWrap;
                tags[i] = new Tag { text = label };
            }
            hints.text = "W/S ALT   A/D HDG   Q/E ROLL   SHIFT/CTRL THR\nF MAIN / CIWS / MISSILES   TAB COMMAND   B AMMO\nLMB LOCK   RMB POP   SPACE AUTO / SALVO\nM MAP   H HELP   R RESTART   ESC MENU";
            if (remote) hints.text = replay ? "REPLAY    M MAP    H HELP    ESC QUIT" :
                "W/S ALT   A/D HDG   Q/E ROLL   SHIFT/CTRL THR\nLMB FIRE   F MOUNT   B AMMO   RMB FREE LOOK\nK LAUNCH   Z DECOY   M MAP   ESC QUIT";
            legend.text = "LMB  Lock contact      RMB  Pop      F  Weapon      Space  Auto / Salvo      M  Close";
            arrow = Box(chart, Color.white);
            for (int i = -1; i <= 1; i += 2)
            {
                var wing = Box(arrow, Color.white);
                Place(wing, 55, i * 3, 11, 2);
                wing.style.rotate = new Rotate(new Angle(-i * 35, AngleUnit.Degree));
            }
            battleClock = Text(overlay, 0, 0, 150, 15);
            battleClock.style.backgroundColor = Backing;
            battleClock.style.color = Color.white;
            crosshair = Text(overlay, 0, 0, 24, 20);
            crosshair.text = "+";
            crosshair.style.color = Color.white;
            for (int i = 0; i < distances.Length; i++) distances[i] = (i * .1f).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " KM";
            for (int i = 0; i < distances.Length; i++)
            {
                locks[i] = "LOCK " + distances[i];
                distances[i] = "TGT " + distances[i];
            }
            selectedLabel = Text(overlay, 0, 0, 340, 14);
            selectedLabel.style.color = Color.white;
            selectedLabel.style.backgroundColor = Backing;
            commandLabel = Text(overlay, 0, 0, 340, 16);
            commandLabel.style.backgroundColor = Backing;
            ApplyDuelInk();
        }

        void ApplyDuelInk()
        {
            if (commandLabel == null) return;
            battleClock.style.color = crosshair.style.color = selectedLabel.style.color =
                commandLabel.style.color = Style.SolidInk;
        }

        internal AzureFront.Sensors.Track PickContact(Vector2 point, bool map, Match.FjordDuel duel)
        {
            int ship = PickShip(point, false);
            float best = 12 * 12;
            if (ship >= 0) best = Mathf.Min(best, (tags[ship].point - point).sqrMagnitude);
            return Contacts.Pick(point, map, ref best) ?? (ship >= 0 ? duel.Contact(ship) : null);
        }

        internal int PickShip(Vector2 point, bool allies)
        {
            int best = -1;
            float limit = Mathf.Max(11, 17 * markerScale);
            float closest = limit * limit;
            for (int i = allies ? 1 : blueCount; i < fleetSize; i++)
            {
                var tag = tags[i];
                if (!tag.visible || tag.edge) continue;
                float sq = (tag.point - point).sqrMagnitude;
                if (sq < closest) { closest = sq; best = i; }
            }
            if (best >= 0) return best;
            for (int i = allies ? 1 : blueCount; i < fleetSize; i++)
                if (tags[i].visible && tags[i].captioned && !tags[i].edge && tags[i].bounds.Contains(point)) return i;
            return -1;
        }

        Vector2 Project(Camera cam, bool map, Vector3 world, out bool edge)
        {
            if (map) { edge = false; return Pixel(world); }
            Vector3 p = cam.WorldToScreenPoint(world);
            Vector2 center = new(Screen.width * .5f, Screen.height * .5f);
            Vector2 delta = new Vector2(p.x, Screen.height - p.y) - center;
            if (p.z <= 0 && !cam.orthographic) delta = -delta;
            float extent = Mathf.Max(Mathf.Abs(delta.x) / (center.x - 22), Mathf.Abs(delta.y) / (center.y - 22));
            edge = p.z <= 0 || extent > 1;
            if (edge && extent < .001f) return new Vector2(center.x, Screen.height - 22);
            return center + (edge ? delta / extent : delta);
        }

        void ShowTag(int i, Vector2 point, Color color, string caption, bool detailed, bool map)
        {
            var tag = tags[i];
            tag.visible = true;
            tag.point = point;
            tag.color = color;
            tag.text.style.opacity = color.a;
            tag.captioned = captionCount < captions.Length;
            if (!tag.captioned) { tag.bounds = default; return; }
            float w = (detailed ? 156 : 112) * markerScale, h = (detailed ? 41 : 22) * markerScale;
            float side = point.x + w + 20 > Screen.width || (map && point.x > Screen.width * .5f) ? -1 : 1;
            float left = point.x + (side > 0 ? 15 * markerScale : -15 * markerScale - w);
            float top = point.y - h * .5f;
            Rect box = new(Mathf.Clamp(left, 1, Screen.width - w - 1), Mathf.Clamp(top, 2, Screen.height - h - 2), w, h);
            for (int attempt = 0; attempt < 10; attempt++)
            {
                bool blocked = false;
                for (int k = 0; k < captionCount; k++)
                {
                    int j = captions[k];
                    if (box.Overlaps(tags[j].bounds) || box.Contains(tags[j].point)) { blocked = true; break; }
                }
                if (!blocked) break;
                box.y = Mathf.Clamp(top + (attempt % 2 == 0 ? 1 : -1) * (1 + attempt / 2) * (h + 3), 2, Screen.height - h - 2);
            }
            captions[captionCount++] = i;
            tag.bounds = box;
            var label = tag.text;
            label.text = caption;
            label.style.color = color;
            label.style.fontSize = 14 * markerScale;
            Place(label, box.x, box.y, w, h);
        }

        void DrawPaths(MeshGenerationContext ctx)
        {
            var pen = ctx.painter2D;
            float size = 10 * markerScale;
            pen.lineWidth = Mathf.Max(1, 1.65f * markerScale);
            for (int i = 1; i < tags.Length; i++)
            {
                var tag = tags[i];
                if (!tag.visible) continue;
                Vector2 c = tag.point;
                pen.strokeColor = tag.color;
                pen.BeginPath();
                if (i >= fleetSize) HudContacts.Box(pen,c,size);
                if (i == selectedShip || i >= fleetSize)
                {
                    pen.MoveTo(c - Vector2.right * size * 1.5f);
                    pen.LineTo(c + Vector2.right * size * 1.5f);
                    pen.MoveTo(c - Vector2.up * size * 1.5f);
                    pen.LineTo(c + Vector2.up * size * 1.5f);
                }
                var anchor = new Vector2(Mathf.Clamp(c.x, tag.bounds.xMin, tag.bounds.xMax), tag.bounds.center.y);
                bool leader = tag.captioned && (anchor - c).sqrMagnitude > 500;
                if (leader)
                {
                    pen.MoveTo(c);
                    pen.LineTo(anchor);
                }
                if (leader || i == selectedShip || i >= fleetSize) pen.Stroke();
                if (!showOrders || i >= blueCount) continue;
                var waypoint = tags[fleetSize + i];
                if (waypoint.visible)
                {
                    pen.strokeColor = Style.player;
                    pen.BeginPath();
                    pen.MoveTo(c);
                    pen.QuadraticCurveTo(bends[i], waypoint.point);
                    pen.Stroke();
                }
                int target = links[i];
                if (target <= 0 || target >= fleetSize || !tags[target].visible) continue;
                Vector2 delta = tags[target].point - c;
                int steps = Mathf.Clamp(Mathf.CeilToInt(delta.magnitude / 12), 1, 96);
                pen.strokeColor = Friendly;
                pen.BeginPath();
                for (int k = 0; k < steps; k++)
                {
                    pen.MoveTo(c + delta * (k / (float)steps));
                    pen.LineTo(c + delta * ((k + .46f) / steps));
                }
                pen.Stroke();
            }
        }

        internal void DrawDuel(HudBattle duel, Camera camera, bool map, int tick)
        {

            var warning = duel.warning;
            float fade = warning.duration == 0 ? 0 : 1 - (tick - warning.tick) / (float)warning.duration;
            arrow.style.display = map && fade > 0 && duel.Result == null ? DisplayStyle.Flex : DisplayStyle.None;
            if (map && fade > 0 && !MapView.Bounds.Contains(Pixel(duel.own))) arrow.style.display = DisplayStyle.None;
            if (map && fade > 0)
            {
                Vector2 dir = new Vector2(warning.bearing.x, -warning.bearing.z).normalized;
                Vector2 mid = Pixel(duel.own) + dir * 42;
                Place(arrow, mid.x - 32, mid.y - 1, 64, 2);
                arrow.style.rotate = new Rotate(new Angle(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, AngleUnit.Degree));
                Color tint = warning.painted ? Amber : Style.SolidInk;
                arrow.style.backgroundColor = tint;
                arrow[0].style.backgroundColor = arrow[1].style.backgroundColor = tint;
                arrow.style.opacity = fade;
            }
            float x = Screen.width * .5f, y = Screen.height * .5f;
            Place(crosshair, x - 12, y - 14, 24, 28);
            crosshair.style.display = !map && duel.Result == null ? DisplayStyle.Flex : DisplayStyle.None;
            battleClock.style.display = duel.minutes > 0 && duel.Result == null ? DisplayStyle.Flex : DisplayStyle.None;
            if (duel.minutes > 0)
            {
                Place(battleClock, x - 75, map ? 46 : 158, 150, 23);
                int left = Mathf.Max(0, duel.minutes * 60 - tick / 50);
                if (lastSecond != left) battleClock.text = $"TIME   {left / 60:00}:{left % 60:00}";
                lastSecond = left;
            }
            markerScale = Style.markerSize * .01f;
            selectedShip = duel.commandMode ? duel.selected : -1;
            showOrders = duel.commandMode && duel.Result == null;
            captionCount = 0;
            for (int i = 1; i < tags.Length; i++) tags[i].visible = false;
            for (int priority = 0; priority < 3; priority++)
                for (int i = 1; i < fleetSize && duel.Result == null; i++)
                {
                    bool ally = i < blueCount;
                    ref var marker = ref duel.markers[i];
                    if (priority != (marker.locked || selectedShip == i ? 0 : ally ? 2 : 1)) continue;
                    if (!marker.visible) continue;
                    var tag = tags[i];
                    Vector3 world = marker.position;
                    Vector2 pixel = Project(camera, map, world, out tag.edge);
                    if (map && !MapView.Bounds.Contains(pixel)) continue;
                    marker.symbol = HudLayout.Data.Symbol(shipType.kind,shipType.id);
                    marker.label = shipType.label;
                    marker.ally = ally;
                    marker.locked |= selectedShip == i;
                    var tone = Contacts.Add(marker,pixel,tag.edge);
                    if (!ally)
                    {
                        bool locked = marker.locked;
                        int bin = Mathf.Min(distances.Length - 1, Mathf.RoundToInt((world - duel.own).magnitude * .01f));
                        ShowTag(i, pixel, tone, locked ? locks[bin] : distances[bin], false, map);
                        continue;
                    }
                    if (showOrders && (tag.details == null || tick / 10 != lastDetails))
                    {
                        int speed = Mathf.RoundToInt(marker.velocity.magnitude * 3.6f);
                        int altitude = Mathf.RoundToInt(world.y);
                        if (tag.hp != marker.hp || tag.speed != speed || tag.altitude != altitude)
                        {
                            tag.hp = marker.hp;
                            tag.speed = speed;
                            tag.altitude = altitude;
                            tag.details = $"A{i}   {tag.hp} HP\n{speed} KM/H   {altitude} M";
                        }
                    }
                    ShowTag(i, pixel, tone, showOrders ? tag.details : allyNames[i], showOrders, map);
                    var ai = duel.markers[i];
                    links[i] = ai.target;
                }
            if (showOrders)
            {
                lastDetails = tick / 10;
                for (int i = 1; i < blueCount; i++)
                {
                    if (!tags[i].visible) continue;
                    bool preview = duel.placing && selectedShip == i;
                    var ai = duel.markers[i];
                    if (!preview && !ai.hasRoute) continue;
                    int id = fleetSize + i;
                    var waypoint = tags[id];
                    Vector3 goal = preview ? duel.pending : ai.goal;
                    Vector2 end = Project(camera, map, goal, out waypoint.edge);
                    if (map && !MapView.Bounds.Contains(end)) continue;
                    Vector3 bend = preview ? Vector3.Lerp(ai.position, goal, .5f) : ai.steering;
                    bends[i] = Project(camera, map, bend, out _);
                    int height = Mathf.RoundToInt(goal.y);
                    if (waypoint.altitude != height || waypoint.details == null)
                    {
                        waypoint.altitude = height;
                        waypoint.details = $"WP{i}   {height} M";
                    }
                    ShowTag(id, end, Style.player, waypoint.details, false, map);
                }
            }
            for (int i = 1; i < tags.Length; i++)
                tags[i].text.style.display = tags[i].visible && tags[i].captioned ? DisplayStyle.Flex : DisplayStyle.None;
            paths.MarkDirtyRepaint();
            if (remotePicture)
            {
                legend.text = "TEAM CONTACTS    /    WHEEL ZOOM    /    MMB DRAG    /    M CLOSE";
                selectedLabel.style.display = DisplayStyle.None;
                commandLabel.style.display = DisplayStyle.None;
                crosshair.style.display = DisplayStyle.None;
                return;
            }
            legend.text = duel.Result != null ? "M Close    R New match    Alt+R Same seed" : duel.commandMode ? "TAB Targeting    LMB Ally > Move / Enemy    RMB + Wheel Altitude" :
                "Wheel Zoom    MMB Drag    TAB Command    LMB Lock    RMB Pop    F Weapon    Space Fire";
            float width = duel.Result == null ? 340 : 590;
            Place(commandLabel, map ? 8 : x - width * .5f, map ? 8 : y + 78, width, 25);
            Place(selectedLabel, map ? Screen.width - 348 : x - 170, map ? 8 : y + 103, 340, 22);
            selectedLabel.style.display = duel.Result == null ? DisplayStyle.Flex : DisplayStyle.None;
            if (duel.commandMode && duel.Result == null)
            {
                commandLabel.text = selectedShip > 0 ? selectedNames[selectedShip] : blueCount == 1 ? "COMMAND    /    NO ALLIES" : "COMMAND    /    SELECT ALLY";
                selectedLabel.text = map ? (duel.placing ? "RELEASE RMB SEND   /   LMB CANCEL" : "TAB   /   RETURN TO TARGETING") : "M   /   GIVE ORDERS ON MAP";
                return;
            }
            bool assigned = duel.assigned;
            selectedLabel.text = duel.group == 2 ? $"MISSILES   /   {duel.locks} TARGETS   SPACE SALVO" :
                duel.group == 0 ? (assigned ? "1 MAIN   /   TRACK" : "1 MAIN   /   NO TARGET") :
                (assigned ? "2 CIWS   /   TRACK" : "2 CIWS   /   NO TARGET");
            if (duel.Result != null) commandLabel.text = duel.Summary + "  /  R RESTART";
            else if (duel.lost && duel.group != 2) commandLabel.text = "CONTACT LOST    /    FIRE HELD";
            else commandLabel.text = Orders[duel.orders];
        }
    }
}
