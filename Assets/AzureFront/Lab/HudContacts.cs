using AzureFront.Combat;
using AzureFront.Flight;
using AzureFront.Sensors;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    internal struct HudContact
    {
        public HudSymbol symbol;
        public string label;
        public Track track;
        public Vector3 position, velocity, forward;
        public bool ally, own, locked, inbound, visible;
        public float quality;
        // Only fleet contacts carry order annotations.
        public bool hasRoute;
        public Vector3 goal, steering;
        public int target, hp;
    }

    internal sealed class HudContacts
    {
        struct Mark
        {
            public Vector2 pixel, heading;
            public Color color;
            public HudContact source;
            public bool edge;
        }

        Camera camera;
        Instruments map;
        HudStyle style;
        Color pulse;
        Vector2 cursor;
        float nearest;
        int hover;
        readonly VisualElement layer = new() { pickingMode = PickingMode.Ignore };
        readonly Label name, data;
        Mark[] marks = System.Array.Empty<Mark>();
        int count, speed, height;
        bool chart;
        float scale;
        Color selection;

        public HudContacts(VisualElement parent)
        {
            parent.Add(layer);
            layer.StretchToParentSize();
            layer.generateVisualContent += Paint;
            name = Caption();
            data = Caption();
        }

        Label Caption()
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.style.position = Position.Absolute;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.fontSize = 14;
            label.style.backgroundColor = new Color(.015f,.03f,.055f,.92f);
            label.style.display = DisplayStyle.None;
            layer.Add(label);
            return label;
        }

        // The middle button is free in flight, where LMB may fire or orbit.
        internal void SandboxInput(CombatOperations ops)
        {
            if (Mouse.current?.middleButton.wasPressedThisFrame != true) return;
            float best = 12 * 12;
            var hit = Pick(new Vector2(Screen.width * .5f, Screen.height * .5f), false, ref best);
            ops.SelectRange(hit == ops.rangeMissile ? null : hit);
        }

        internal Track Pick(Vector2 at, bool map, ref float best)
        {
            if (chart != map) return null;
            Track found = null;
            for (int i = 0; i < count; i++)
            {
                ref var m = ref marks[i];
                if (m.edge || m.source.track == null || !m.source.track.IsAlive || !m.source.track.IsDetected) continue;
                float sq = (at - m.pixel).sqrMagnitude;
                if (sq < best) { best = sq; found = m.source.track; }
            }
            return found;
        }

        internal void Begin(Camera view, HudStyle ink, Instruments projection = null)
        {
            style = ink;
            camera = view;
            map = projection;
            chart = map != null;
            count = 0;
            scale = style.markerSize * .01f;
            selection = style.player;
            pulse = Color.Lerp(style.enemy, style.danger, Mathf.PingPong(Time.unscaledTime * 6, 1));
            cursor = new Vector2(-100,-100);
            if (chart && Mouse.current != null)
            {
                cursor = Mouse.current.position.ReadValue();
                cursor.y = Screen.height - cursor.y;
            }
            nearest = 12 * 12;
            hover = -1;
        }

        internal void Player(VehicleSpec type, FlightState state)
        {
            Project(new HudContact { symbol = HudLayout.Data.Symbol("player"), label = type.label,
                own = true, ally = true, position = state.position, velocity = state.velocity,
                forward = state.rotation * Vector3.forward });
        }

        internal void Vehicle(VehicleSpec type, Vector3 position, Vector3 forward)
        {
            Project(new HudContact { symbol = HudLayout.Data.Symbol(type.kind,type.id), label = type.label,
                ally = true, position = position, forward = forward });
        }

        void Range(CombatOperations ops, VehicleSpec type, int slot)
        {
            var track = ops.radar.Contact(0,slot);
            if (!track.IsDetected || !track.IsAlive) return;
            Project(new HudContact { symbol = HudLayout.Data.Symbol(type.kind,type.id), label = type.label,
                position = track.Position, velocity = track.Velocity, track = track, quality = track.Quality,
                locked = track == ops.RangeTarget });
        }

        internal void Capture(HudArmament stores)
        {
            var ops = stores.ops;
            if (ops.Sandbox)
            {
                if (ops.Training) Range(ops,VehicleRegistry.Trainer,1);
                if (ops.groundTargets != null)
                    for (int i = 0; i < ops.groundTargets.Length; i++)
                        Range(ops,VehicleRegistry.Ground[i],ops.groundTargets[i].slot);
            }
            var control = stores.simulation.duel?.control[0];
            var flights = ops.Flights;
            for (int i = 0; i < flights.Length; i++)
            {
                var flight = flights[i];
                if (flight == null || !flight.Active || flight.profile.kind != OrdnanceKind.Missile) continue;
                bool hostile = flight.target.signature.team != ops.radar.units[0].team;
                Track track = hostile ? ops.FlightTrack(i) : null;
                if (hostile && (!track.IsDetected || !track.IsAlive)) continue;
                var type = WeaponRegistry.Data(flight.load);
                Project(new HudContact
                {
                    symbol = HudLayout.Data.Symbol("missile",type.id), label = type.label, track = track,
                    own = flight.owner == 0, ally = !hostile, quality = 1,
                    position = hostile ? track.Position : flight.Position,
                    velocity = hostile ? track.Velocity : flight.Velocity,
                    forward = flight.target.signature.forward,
                    locked = hostile && (control != null ? control.Contains(track) ||
                        control.Active.Target == track : ops.rangeMissile == track),
                    inbound = hostile && flight.guide != null && flight.guide.Target == 0 &&
                        !flight.guide.Lost && !flight.guide.Decoyed
                });
            }
        }

        void Project(HudContact contact)
        {
            if (chart)
            {
                Vector2 pixel = map.Pixel(contact.position);
                if (MapView.Bounds.Contains(pixel)) Add(contact,pixel,false);
                return;
            }
            Vector3 p = camera.WorldToScreenPoint(contact.position);
            if (p.z > 0 && p.x >= 0 && p.x <= Screen.width && p.y >= 0 && p.y <= Screen.height)
                Add(contact,new Vector2(p.x,Screen.height-p.y),false);
        }

        // Fleet labels and orders use the same projected position as their symbol.
        internal Color Add(HudContact contact, Vector2 pixel, bool edge)
        {
            if (count == marks.Length) System.Array.Resize(ref marks, Mathf.Max(32,count * 2));
            Color tone = contact.inbound ? pulse : contact.locked || contact.own ? selection :
                contact.ally ? style.ally : style.enemy;
            if (!contact.ally) tone.a = Mathf.Lerp(.2f,1,contact.quality);
            Vector2 d = new(contact.velocity.x,-contact.velocity.z);
            if (d.sqrMagnitude < .01f) d = new Vector2(contact.forward.x,-contact.forward.z);
            marks[count] = new Mark { source = contact, color = tone, pixel = pixel, edge = edge,
                heading = d.sqrMagnitude < .001f ? Vector2.down : d.normalized };
            if (chart)
            {
                float sq = (pixel-cursor).sqrMagnitude;
                if (sq < nearest) { nearest = sq; hover = count; }
            }
            count++;
            return tone;
        }

        internal void End()
        {
            layer.MarkDirtyRepaint();
            name.style.display = data.style.display = hover < 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (hover < 0) return;
            name.style.color = data.style.color = style.SolidInk;
            name.style.backgroundColor = data.style.backgroundColor = style.LightPanel ?
                new Color(.96f,.98f,1,.94f) : new Color(.015f,.03f,.055f,.92f);
            ref var mark = ref marks[hover];
            var tip = mark.pixel;
            var motion = mark.source.velocity;
            var observed = mark.source.position;
            name.text = mark.source.label;
            int kmh = Mathf.RoundToInt(motion.magnitude * 3.6f), alt = Mathf.RoundToInt(observed.y);
            if (kmh != speed || alt != height || string.IsNullOrEmpty(data.text))
            {
                speed = kmh; height = alt;
                data.text = $"{speed} KM/H\n{height} M";
            }
            PlaceCaption(name, tip.x - 60, tip.y + 13, 120, 22);
            PlaceCaption(data, tip.x + 121 < Screen.width ? tip.x + 14 : tip.x - 120, tip.y - 24, 106, 36);
        }

        static void PlaceCaption(Label label, float x, float y, float width, float height)
        {
            label.style.left = Mathf.Clamp(x, 0, Screen.width - width);
            label.style.top = Mathf.Clamp(y, 0, Screen.height - height);
            label.style.width = width;
            label.style.height = height;
        }

        internal static void Box(Painter2D pen, Vector2 c, float h)
        {
            pen.MoveTo(c + new Vector2(-h,-h));
            pen.LineTo(c + new Vector2(h,-h));
            pen.LineTo(c + new Vector2(h,h));
            pen.LineTo(c + new Vector2(-h,h));
            pen.ClosePath();
        }

        void Paint(MeshGenerationContext ctx)
        {
            var pen = ctx.painter2D;
            pen.lineWidth = Mathf.Max(1,1.65f * scale);
            for (int i = 0; i < count; i++)
            {
                ref var m = ref marks[i];
                var profile = m.source.symbol;
                string shape = chart ? profile.chart : profile.world;
                float r = scale * (chart ? profile.mapRadius : profile.radius);
                if (!chart && (m.source.locked || m.source.inbound)) r *= profile.expand;
                Vector2 c = m.pixel;
                pen.fillColor = pen.strokeColor = m.color;
                pen.BeginPath();
                if (shape == "cross")
                {
                    pen.MoveTo(c - Vector2.right*r);
                    pen.LineTo(c + Vector2.right*r);
                    pen.MoveTo(c - Vector2.up*r);
                    pen.LineTo(c + Vector2.up*r);
                    pen.Stroke();
                }
                else if (shape == "box")
                {
                    Box(pen,c,r);
                    pen.Stroke();
                }
                else
                {
                    if (shape == "triangle")
                    {
                        Vector2 d = (chart ? m.heading : Vector2.down) * r;
                        Vector2 across = new(-d.y,d.x);
                        pen.MoveTo(c+d);
                        pen.LineTo(c-d*.56f+across*.44f);
                        pen.LineTo(c-d*.56f-across*.44f);
                    }
                    else
                    {
                        pen.MoveTo(c + Vector2.up * r);
                        pen.LineTo(c + Vector2.right * r);
                        pen.LineTo(c + Vector2.down * r);
                        pen.LineTo(c + Vector2.left * r);
                    }
                    pen.ClosePath();
                    pen.Fill();
                }
                if (!m.source.locked || profile.frame <= 0) continue;
                pen.strokeColor = selection;
                pen.BeginPath();
                Box(pen,c,Mathf.Max(profile.frame*scale,r+2*scale));
                pen.Stroke();
            }
        }
    }
}
