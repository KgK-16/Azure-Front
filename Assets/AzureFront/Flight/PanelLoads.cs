using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace AzureFront.Flight
{
    // Independent station writes, followed by ordered reduction on the main thread.
    [BurstCompile]
    internal struct PanelLoads : IJobParallelFor
    {
        public struct Panel
        {
            public Vector3 v, chord, normal;
            public float angle, area, strength, flap, brake, ground, spoiler, cruiseCl;
            public bool wing;
            public float induced;
            public int offset, count;
        }
        public struct Load
        {
            public Vector3 lift, drag;
            public float alpha;
        }
        [ReadOnly] public NativeArray<Panel> panels;
        [ReadOnly] public NativeArray<Vector2> table;
        [WriteOnly] public NativeArray<Load> loads;
        public float density;

        public void Execute(int i)
        {
            var p = panels[i];
            if (p.strength <= 0) { loads[i] = default; return; }
            float u = Vector3.Dot(p.v, p.chord), w = Vector3.Dot(p.v, p.normal);
            float speed = Mathf.Sqrt(u * u + w * w);
            float alpha = speed < 5 ? 0 : Mathf.Atan2(-w, u) * Mathf.Rad2Deg;
            float angle = alpha + p.angle;
            // Slats move the stall shoulder out. Fowler travel adds camber.
            if (p.wing) angle = (angle + 4 * p.flap) / (1 + .19f * p.flap);
            float x = Mathf.Repeat(angle + 180, 360) * (p.count / 360f);
            int a = Mathf.FloorToInt(x) % p.count;
            var c = Vector2.Lerp(table[p.offset + a], table[p.offset + (a + 1) % p.count], x - Mathf.Floor(x));
            float cl = c.x, cd = c.y;
            if (p.wing)
            {
                float mach = p.induced > 0 ? 0 : Mathf.Clamp01(speed / FlightSystems.Sound - 1);
                cl *= 1 + .17f * p.flap - .16f * mach - .45f * p.spoiler;
                // The original polar already includes induced drag at cruise.
                float reference = p.cruiseCl;
                cd += (p.induced > 0 ? p.induced : .041f) * (cl * cl * (1 - .65f * p.ground) - reference * reference)
                    + .065f * p.flap + .115f * p.brake + .11f * p.spoiler + .028f * mach;
                cd = Mathf.Max(p.induced > 0 ? 0 : .014f, cd);
            }
            float k = .5f * density * p.area * speed;
            loads[i] = new Load
            {
                alpha = alpha,
                lift = (u * p.normal - w * p.chord) * (k * cl * (.55f + .45f * p.strength)),
                drag = -(u * p.chord + w * p.normal) * (k * (cd + .022f * (1 - p.strength)))
            };
        }
    }
}
