using System.Collections.Generic;
using AzureFront.Match;
using UnityEngine;

namespace AzureFront.AI
{
    // One workspace per Fjord match, shared by successive orders. See Docs/Decisions/Architecture.md.
    internal sealed class RoutePlanner
    {
        readonly int Side, Count;
        readonly float Width;
        readonly ITerrain terrain;
        readonly int[] heap, index, parent;
        readonly float[] cost, priority, exposure;
        int size;

        internal RoutePlanner(ITerrain terrain)
        {
            this.terrain = terrain;
            Side = terrain.GridSide;
            Count = checked(Side * Side);
            Width = terrain.CellSize;
            heap = new int[Count];
            index = new int[Count];
            parent = new int[Count];
            cost = new float[Count];
            priority = new float[Count];
            exposure = new float[Count];
        }

        int Cell(float p) => Mathf.Clamp(Mathf.FloorToInt(p / Width) + Side / 2, 0, Side - 1);
        int Block(Vector3 p) => Cell(p.x) + Cell(p.z) * Side;
        Vector3 Center(int n) => new((n % Side - (Side - 1) * .5f) * Width, 0, (n / Side - (Side - 1) * .5f) * Width);

        void Place(int i, int n) { heap[i] = n; index[n] = i; }

        void Offer(int n, float score)
        {
            priority[n] = score;
            int i = index[n] < 0 ? size++ : index[n];
            while (i > 0)
            {
                int above = (i - 1) / 2;
                if (priority[heap[above]] <= score) break;
                Place(i, heap[above]);
                i = above;
            }
            Place(i, n);
        }

        int Pop()
        {
            int best = heap[0], last = heap[--size], i = 0;
            while (2 * i + 1 < size)
            {
                int child = 2 * i + 1;
                if (child + 1 < size && priority[heap[child + 1]] < priority[heap[child]]) child++;
                if (priority[heap[child]] >= priority[last]) break;
                Place(i, heap[child]);
                i = child;
            }
            if (size > 0) Place(i, last);
            index[best] = -2;
            return best;
        }

        internal void Plan(FjordDuel battle, int team, Vector3 start, Vector3 end, List<Vector3> turns)
        {
            turns.Clear();
            int origin = Block(start), goal = Block(end);
            if (origin == goal) return;
            System.Array.Fill(index, -1);
            System.Array.Clear(exposure, 0, Count);
            // Proximity to known enemies approximates exposure. Never inspect hidden transforms.
            for (int i = 0; i < battle.Count; i++)
            {
                var contact = battle.detection.Contact(team, i);
                if (team == battle.Team(i) || !contact.IsDetected) continue;
                int cx = Cell(contact.Position.x), cz = Cell(contact.Position.z);
                for (int z = Mathf.Max(0, cz - 10); z <= Mathf.Min(Side - 1, cz + 10); z++)
                    for (int x = Mathf.Max(0, cx - 10); x <= Mathf.Min(Side - 1, cx + 10); x++)
                    {
                        int n = z * Side + x, distance = (cx - x) * (cx - x) + (cz - z) * (cz - z);
                        if (distance >= 100) continue;
                        Vector3 point = Center(n);
                        point.y = Mathf.Max(start.y, terrain.BlockPeak(x, z) + 100);
                        Vector3 ray = contact.Position - point;
                        if (terrain.Raycast(new Ray(point, ray), out _, ray.magnitude)) continue;
                        exposure[n] = Mathf.Max(exposure[n], 100 - distance);
                    }
            }
            size = 0;
            cost[origin] = 0;
            Offer(origin, 0);
            float floor = Mathf.Max(0, Mathf.Min(start.y, end.y) - 100);
            while (size > 0)
            {
                int here = Pop();
                if (here == goal) break;
                int x = here % Side, z = here / Side;
                float high = Mathf.Max(floor, terrain.BlockPeak(x, z));
                for (int v = Mathf.Max(z - 1, 0); v <= Mathf.Min(z + 1, Side - 1); v++)
                    for (int u = Mathf.Max(x - 1, 0); u <= Mathf.Min(x + 1, Side - 1); u++)
                    {
                        int next = v * Side + u;
                        if (index[next] == -2) continue;
                        float climb = Mathf.Max(0, terrain.BlockPeak(u, v) - high);
                        float g = cost[here] + Width * (u == x || v == z ? 1 : 1.414214f) + climb * 2 + exposure[next];
                        if (index[next] >= 0 && g >= cost[next]) continue;
                        parent[next] = here;
                        cost[next] = g;
                        Offer(next, g + Vector3.Distance(Center(next), Center(goal)));
                    }
            }
            // Store only bends, in reverse order. The exact destination remains the final leg.
            for (int n = goal; parent[n] != origin; n = parent[n])
            {
                int p = parent[n];
                if (n - p != p - parent[p]) turns.Add(Center(p));
            }
        }
    }
}
