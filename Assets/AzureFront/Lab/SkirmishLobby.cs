using System;
using UnityEngine;
using UnityEngine.UIElements;
using AzureFront.Match;

namespace AzureFront.Lab
{
    public sealed partial class MainMenu
    {
        SkirmishRules draft;
        VisualElement lobby, fields, diagram;
        Label summary, brief;
        Button[] tabs;
        int tab;
        readonly string[] pages = { "Deployment", "Your fleet", "Enemy fleet" };
        static readonly string[] Formations = { "Line", "Wedge", "Column" };
        static readonly string[] Bearings = { "Random", "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        void Singleplayer()
        {
            lobby?.RemoveFromHierarchy();
            lobby = null;
            card.style.display = DisplayStyle.Flex;
            Page("SINGLEPLAYER", Home);
            Option("skirmish", "PvE Skirmish", OpenLobby, "CUSTOM");
            Option("quick", "Quick battle", () => Deploy(new SkirmishRules(), false), "3 VS 3");
            Option("sandbox", "Sandbox", Sandbox, ">");
            Option("back", "Back", Home, "ESC");
        }

        void Deploy(SkirmishRules rules, bool save)
        {
            if (loading) return;
            loading = true;
            rules.Validate();
            if (save && Array.IndexOf(Environment.GetCommandLineArgs(), "-afLobbyProbe") < 0) rules.Save();
            page.SetEnabled(false);
            lobby?.SetEnabled(false);
            section.text = "LOADING";
            FlightLab.LaunchDuel(rules);
        }

        static T Child<T>(VisualElement host, T item, string css) where T : VisualElement
        {
            item.AddToClassList(css);
            host.Add(item);
            return item;
        }

        static Button ActionButton(VisualElement host, string id, string title, Action click, string css = "action")
            => Child(host, new Button(click) { name = id, text = title }, css);

        void LayoutLobby()
        {
            if (lobby == null) return;
            float scale = Mathf.Min(Screen.width / 1110f, Screen.height / 710f);
            lobby.style.left = (Screen.width - 1060 * scale) / 2;
            lobby.style.top = (Screen.height - 672 * scale) / 2;
            lobby.style.scale = new Scale(new Vector3(scale, scale, 1));
        }

        void OpenLobby()
        {
            draft ??= SkirmishRules.Load();
            card.style.display = DisplayStyle.None;
            back = Singleplayer;
            lobby = new VisualElement { name = "lobby" };
            card.parent.Insert(card.parent.IndexOf(card) + 1, lobby);
            var head = Child(lobby, new VisualElement(), "head");
            Child(head, new Label("SINGLEPLAYER   /   PVE SKIRMISH"), "title");
            Child(head, new Label(AzureFront.Flight.VehicleRegistry.Default(false).label.ToUpperInvariant() + "     /     LOCAL"), "kicker");
            var body = Child(lobby, new VisualElement(), "body");
            var left = Child(body, new VisualElement(), "controls");
            var bar = Child(left, new VisualElement(), "bar");
            tabs = new Button[pages.Length];
            for (int i = 0; i < pages.Length; i++)
            {
                int index = i;
                tabs[i] = ActionButton(bar, "tab" + i, pages[i], () => Panel(index), "tab");
            }
            fields = Child(left, new VisualElement(), "columns");
            var right = Child(body, new VisualElement(), "preview");
            summary = Child(right, new Label(), "summary");
            diagram = Child(right, new VisualElement(), "diagram");
            diagram.generateVisualContent += DrawDeployment;
            brief = Child(right, new Label(), "brief");
            var footer = Child(lobby, new VisualElement(), "footer");
            ActionButton(footer, "leaveLobby", "Back", Singleplayer);
            ActionButton(footer, "resetLobby", "Defaults", () => Preset(0));
            ActionButton(footer, "soloLobby", "1 vs 1", () => Preset(1));
            ActionButton(footer, "fleetLobby", "5 vs 5", () => Preset(5));
            ActionButton(footer, "deploy", "START BATTLE", () => Deploy(draft, true), "deploy");
            LayoutLobby();
            Panel(0);
        }

        void Preset(int count)
        {
            draft = new SkirmishRules();
            if (count > 0) { draft.allies = count - 1; draft.opponents = count; }
            Panel(0);
        }

        void Panel(int index)
        {
            tab = index;
            for (int i = 0; i < tabs.Length; i++) tabs[i].EnableInClassList("current", i == index);
            fields.Clear();
            var a = Child(fields, new VisualElement(), "column");
            var b = Child(fields, new VisualElement(), "column");
            var r = draft;
            if (index == 0)
            {
                var maps = MapRegistry.All;
                var labels = new string[maps.Count];
                for (int i = 0; i < labels.Length; i++) labels[i] = maps[i].label;
                Choice(a, "arena", "Map", () => MapRegistry.Index(r.Map.id), v => r.mapId = maps[v].id, labels);
                Number(a, "allies", "Allied AI", () => r.allies, v => r.allies = v, 0, 7, 1);
                Number(a, "opponents", "Enemy AI", () => r.opponents, v => r.opponents = v, 1, 8, 1);
                Choice(a, "formation", "Formation", () => (int)r.formation, v => r.formation = (Formation)v, Formations);
                Number(a, "spacing", "Ship spacing", () => r.spacing, v => r.spacing = v, 600, 4000, 200, " m");
                Number(a, "gap", "Front separation", () => r.gap, v => r.gap = v, 2, 40, 1, " km");
                Choice(a, "bearing", "Your heading", () => r.heading, v => r.heading = v, Bearings);
                Number(b, "clearance", "Start clearance", () => r.clearance, v => r.clearance = v, 150, 3000, 50, " m");
                Number(b, "time", "Time limit", () => r.minutes, v => r.minutes = v, 0, 60, 5, " min", "None");
                Choice(b, "friendly", "Friendly damage", () => r.friendlyFire, v => r.friendlyFire = v, new[] { "Off", "On" });
                Number(b, "proximity", "Guaranteed contact", () => r.proximity, v => r.proximity = v, 1, 10, 1, " km");
                var cadence = Child(b, new VisualElement(), "field");
                Child(cadence, new Label("All sensors"), "caption");
                Child(cadence, new Label("Adaptive scans"), "caption");
                Number(b, "clutter", "Low flight range", () => r.clutter, v => r.clutter = v, 10, 100, 5, "%");
            }
            else
            {
                var f = index == 1 ? r.blue : r.red;
                Number(a, "hull", "Hull", () => f.hull, v => f.hull = v, 1500, 30000, 500, " HP");
                Number(a, "engine", "Each engine", () => f.engine, v => f.engine = v, 50, 1000, 50, " HP");
                Number(a, "armor", "Hull armor", () => f.armor, v => f.armor = v, 1, 4, 1);
                Number(a, "speed", "Top speed", () => f.speed, v => f.speed = v, 150, 400, 25, " km/h");
                Number(a, "damage", "Weapon damage", () => f.damage, v => f.damage = v, 25, 300, 25, "%");
                Number(a, "reload", "Main reload time", () => f.reload, v => f.reload = v, 25, 200, 25, "%");
                Number(a, "signature", "Radar signature", () => f.signature, v => f.signature = v, 10, 100, 10, "%");
                Number(b, "radar", "Radar range", () => f.radar, v => f.radar = v, 0, 150, 5, " km", "Off");
                Number(b, "optics", "Optical range", () => f.optics, v => f.optics = v, 0, 30, 1, " km", "Off");
                Number(b, "standoff", "AI engagement range", () => f.standoff, v => f.standoff = v, 1000, 15000, 500, " m");
                Number(b, "reaction", "AI decision interval", () => f.reaction, v => f.reaction = v, 5, 50, 5, " ms", null, 20);
                Number(b, "evasion", "AI evasion", () => f.evasion, v => f.evasion = v, 0, 150, 25, "%", "Off");
                Choice(b, "priority", "AI priority", () => (int)f.priority, v => f.priority = (TargetPriority)v, new[] { "Attacker", "Nearest" });
                ActionButton(b, "copyFleet", "Copy from other fleet", () =>
                {
                    if (index == 1) r.blue = JsonUtility.FromJson<FleetRules>(JsonUtility.ToJson(r.red));
                    else r.red = JsonUtility.FromJson<FleetRules>(JsonUtility.ToJson(r.blue));
                    Panel(index);
                }, "copy");
            }
            RefreshLobby();
        }

        void Choice(VisualElement root, string id, string title, Func<int> get, Action<int> put, string[] values)
            => Stepper(root, id, title, () => values[get()], dir => put((get() + dir + values.Length) % values.Length));

        void Number(VisualElement root, string id, string title, Func<int> get, Action<int> put,
            int low, int high, int stride, string unit = "", string off = null, int factor = 1)
        {
            Stepper(root, id, title, () => get() == 0 && off != null ? off : (get() * factor) + unit,
                dir => put(Mathf.Clamp(get() + dir * stride, low, high)));
        }

        void Stepper(VisualElement root, string id, string title, Func<string> read, Action<int> step)
        {
            var row = Child(root, new VisualElement(), "field");
            Child(row, new Label(title), "caption");
            var buttons = Child(row, new VisualElement(), "stepper");
            var label = new Label(read());
            void Change(int dir)
            {
                step(dir);
                draft.Validate();
                if (id == "gap" || id == "formation" || id == "allies" || id == "opponents") { Panel(0); return; }
                label.text = read();
                RefreshLobby();
            }
            ActionButton(buttons, id + "Down", "<", () => Change(-1), "arrow");
            Child(buttons, label, "value");
            ActionButton(buttons, id + "Up", ">", () => Change(1), "arrow");
        }

        void RefreshLobby()
        {
            var r = draft;
            summary.text = r.Map.label.ToUpperInvariant() + $"     {r.Side}  VS  {r.opponents}";
            brief.text = $"YOU + {r.allies} ALLIES     /     {r.opponents} HOSTILE\n{r.gap} KM   /   {Formations[(int)r.formation].ToUpperInvariant()}\n\n" +
                (tab == 0 ? (r.minutes == 0 ? "Eliminate the opposing fleet." : $"{r.minutes} min. Most survivors win. Equal counts draw.") +
                    " Start height clears the terrain up to the flight ceiling. Low flight applies below 50 m." :
                (tab == 1 ? "Ship settings include your ship. " : "Settings apply to all enemies. ") +
                "Shorter intervals mean faster AI responses. A lower signature reduces detection range.");
            diagram.MarkDirtyRepaint();
        }

        void DrawDeployment(MeshGenerationContext ctx)
        {
            var pen = ctx.painter2D;
            var center = diagram.contentRect.center;
            pen.lineWidth = 1;
            pen.strokeColor = new Color(.37f, .72f, .81f, .2f);
            pen.BeginPath();
            for (int i = -4; i <= 4; i++)
            {
                pen.MoveTo(center + new Vector2(i * 24, -96));
                pen.LineTo(center + new Vector2(i * 24, 96));
                pen.MoveTo(center + new Vector2(-96, i * 24));
                pen.LineTo(center + new Vector2(96, i * 24));
            }
            pen.Stroke();
            float span = 1;
            for (int i = 0; i < draft.Count; i++)
            {
                var p = draft.Offset(i);
                span = Mathf.Max(span, Mathf.Max(Mathf.Abs(p.z), Mathf.Abs(p.x)));
            }
            for (int i = 0; i < draft.Count; i++)
            {
                Vector3 p = draft.Offset(i);
                Vector2 c = center + new Vector2(p.x, -p.z) * (88 / span);
                float sign = i < draft.Side ? 1 : -1;
                pen.strokeColor = i == 0 ? hud.Style.player : sign > 0 ? hud.Style.ally : hud.Style.enemy;
                pen.lineWidth = i == 0 ? 3 : 2;
                pen.BeginPath();
                pen.MoveTo(c + new Vector2(-5, sign * 4));
                pen.LineTo(c - new Vector2(0, sign * 5));
                pen.LineTo(c + new Vector2(5, sign * 4));
                pen.Stroke();
            }
        }
    }
}
