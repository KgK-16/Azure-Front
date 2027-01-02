using AzureFront.Combat;
using UnityEngine;

namespace AzureFront.Lab
{
    // One world-space pool for all launch clouds, side puffs and exhaust trails.
    internal sealed class RocketSmoke
    {
        const int Capacity = 4096;
        struct Puff
        {
            public Vector3 p, velocity;
            public float age, life, width, spread, phase;
            public Color color;
            public bool hot;
        }
        struct Source
        {
            public OrdnanceFlight flight;
            public Vector3 last;
            public int tick;
            public float carry;
        }
        readonly Puff[] pool = new Puff[Capacity];
        readonly Source[] sources;
        readonly System.Random random = new(813);
        readonly WorldBillboards batch = new("RocketSmoke",Capacity);
        int count, replace;
        float clock;
        static readonly Color Dust = new(.31f,.29f,.26f,.64f);
        static readonly Color Vapor = new(.88f,.86f,.81f,.5f);

        internal RocketSmoke(int slots)
        {
            sources = new Source[slots];
            flames = new Puff[Mathf.Min(Capacity, slots * 28)];
        }

        float Noise() => (float)random.NextDouble()*2-1;
        void Emit(Vector3 p, Vector3 velocity, float life, float width, float spread, Color color, bool hot = false)
        {
            int index = count < Capacity ? count++ : replace++ % Capacity;
            pool[index] = new Puff { p=p, hot=hot, velocity=velocity + new Vector3(Noise(),Noise(),Noise())*spread,
                life=life*(1+.2f*Noise()), width=width, spread=spread, phase=Noise()*12, color=color };
        }

        internal void Sample(int slot, OrdnanceFlight flight, Transform model, float length)
        {
            ref var s = ref sources[slot];
            var dir = model.forward;
            var tail = model.position - dir*(length*.5f);
            var d = flight.departure;
            if (s.flight != flight)
            {
                s = new Source { flight=flight, last=tail, tick=-1 };
                if (d != null && flight.Age <= d.ejectTicks)
                    for (int i=0;i<32;i++)
                        Emit(model.position + dir*length*.5f, new Vector3(Noise()*9,4+Noise()*3,Noise()*9),
                            4,.7f,2.4f,Dust);
            }
            if (d != null && flight.Age > d.ejectTicks && flight.Age < d.Duration)
            {
                Vector3 nose = model.position + dir * d.nose;
                Vector3 demand = -flight.JetDemand;
                for (int j = 0; j < 4; j++)
                {
                    Vector3 radial = (j < 2 ? model.right : model.up) * ((j & 1) == 0 ? 1 : -1);
                    float power = Mathf.Max(0, Vector3.Dot(demand, radial));
                    float pulse = .8f + .2f * Mathf.Sin(flight.Age * 2.7f + j);
                    float strength = pulse * (.14f + .86f * power);
                    Vector3 port = nose + radial * d.portRadius;
                    // Rebuild the hot cores on the interpolated model. Only smoke detaches.
                    if (s.tick < flight.Age && flight.Age % 2 == 0)
                        Emit(port, flight.Velocity + radial * (6 + 13 * strength),
                            .55f, .08f + strength * .14f, .65f, Vapor);
                    for (int n = 0; n < 7; n++)
                    {
                        float u = n / 6f;
                        Vector3 point = port + radial * (u * (.28f + 1.65f * strength));
                        Color tint = Color.Lerp(new Color(1,.98f,.8f,1), new Color(1,.28f,.04f,.25f), u);
                        Flame(point, (.1f + .18f * strength) * (1 - .6f * u), tint);
                    }
                }
            }
            if (flight.Exhaust)
            {
                // Start the hot trail at ignition, even on a stationary handoff frame.
                if (s.tick < (d?.Duration ?? 0))
                {
                    s.last = tail;
                    float core = Mathf.Clamp(length * .11f, .16f, .8f);
                    Emit(tail,-dir*24,.22f,core,1,new Color(1,.72f,.33f,1),true);
                }
                // Emit by distance so a slow frame cannot leave gaps or a dense clump.
                float distance = Vector3.Distance(s.last,tail);
                float gap = Mathf.Clamp(flight.Velocity.magnitude*.012f,.45f,3.8f);
                float offset = Mathf.Max(.001f,gap-s.carry);
                for (int i=0; i<48 && offset<=distance; i++,offset+=gap)
                {
                    var p = Vector3.Lerp(s.last,tail,offset/distance);
                    float scale = Mathf.Clamp(length / 6, .35f, 1.2f);
                    Emit(p, -dir*8,5.5f,(.65f+gap*.38f)*scale,1.85f*scale,Vapor);
                    if (flight.Age - (d?.Duration ?? 0) < 110) Emit(p,-dir*24,.16f,.48f,1,new Color(1,.72f,.33f,1),true);
                }
                s.carry = Mathf.Repeat(s.carry+distance,gap);
            }
            s.last = tail;
            s.tick = flight.Age;
        }

        int flameCount;
        readonly Puff[] flames;
        void Flame(Vector3 point, float radius, Color tint)
        {
            if (flameCount < flames.Length)
                flames[flameCount++] = new Puff { p = point, width = radius, color = tint };
        }

        public void Draw(Camera view, float dt)
        {
            if (count == 0 && flameCount == 0) return;
            clock += dt;
            bool render = view && view.isActiveAndEnabled;
            if (render) batch.Begin(view);
            float drag = 1-Mathf.Exp(-2.2f*dt);
            int visible = 0;
            for (int i=count-1;i>=0;i--)
            {
                ref var p = ref pool[i];
                p.age += dt;
                if (p.age>=p.life) { pool[i] = pool[--count]; continue; }
                float phase = p.phase + p.p.y*.034f;
                Vector3 drift = new(1.6f + Mathf.Sin(phase+clock),1.2f+.6f*Mathf.Cos(phase),Mathf.Cos(clock*.73f+phase));
                p.velocity = Vector3.Lerp(p.velocity,drift,drag);
                p.p += p.velocity*dt;
                if (!render || visible >= Capacity - flameCount) continue;
                float age = p.age/p.life;
                float radius = p.width+p.spread*p.age;
                var color = p.color;
                color.a *= (1-age)*(1-age);
                if (batch.Add(p.p,radius,p.phase+age,color,p.hot)) visible++;
            }
            if (!render) { flameCount = 0; return; }
            for (int i=0;i<flameCount;i++)
            {
                ref var f = ref flames[i];
                batch.Add(f.p,f.width,0,f.color,true);
            }
            flameCount = 0;
            batch.Submit();
        }

        internal void Clear()
        {
            count = replace = flameCount = 0;
            clock = 0;
            System.Array.Clear(sources, 0, sources.Length);
        }

        internal void Dispose() => batch.Dispose();
    }
}
