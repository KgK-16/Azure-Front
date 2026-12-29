using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Match
{
    // Frictionless hull response for the optional open-water integrator.
    internal sealed class OpenWaterContacts
    {
        readonly SpearFlight[] ships;
        readonly bool[] water;
        readonly bool[,] touching;
        readonly Box[] boxes;
        struct Box
        {
            internal Vector3 center, half, velocity;
            internal Quaternion rotation;
            internal float Radius(Vector3 axis)
            {
                var n = Quaternion.Inverse(rotation) * axis;
                return Mathf.Abs(n.x) * half.x + Mathf.Abs(n.y) * half.y + Mathf.Abs(n.z) * half.z;
            }
            internal Vector3 Axis(int i) => rotation * (i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward);
        }
        internal OpenWaterContacts(SpearFlight[] ships)
        {
            this.ships = ships;
            int n = ships.Length;
            boxes = new Box[n];
            water = new bool[n];
            touching = new bool[n, n];
        }
        Box Read(int i)
        {
            var state = ships[i].Read();
            var box = ships[i].unit.definition.modules[0].box;
            return new Box
            {
                center = state.position + state.rotation * box.center,
                half = box.extents,
                rotation = state.rotation,
                velocity = state.velocity
            };
        }
        internal void Advance()
        {
            for (int i = 0; i < ships.Length; i++)
            {
                ships[i].Integrate();
                var a = Read(i);
                float depth = a.Radius(Vector3.up) - a.center.y;
                if (depth > 0)
                {
                    float speed = Mathf.Max(0, -a.velocity.y);
                    ships[i].ResolveContact(Vector3.up, depth, speed, water[i] ? 0 : speed);
                    a = Read(i);
                }
                water[i] = depth > 0;
                boxes[i] = a;
                for (int j = 0; j < i; j++) Resolve(i, j);
            }
        }
        void Resolve(int i, int j)
        {
            var a = boxes[i]; var b = boxes[j];
            bool previous = touching[i, j];
            touching[i, j] = false;
            var gap = a.center - b.center;
            float radius = a.half.magnitude + b.half.magnitude;
            if (gap.sqrMagnitude > radius * radius) return;
            Vector3 normal = default;
            float depth = float.MaxValue;
            for (int k = 0; k < 15; k++)
            {
                Vector3 n = k < 3 ? a.Axis(k) : k < 6 ? b.Axis(k - 3) : Vector3.Cross(a.Axis((k - 6) / 3), b.Axis(k % 3));
                if (n.sqrMagnitude < 1e-8f) continue;
                n.Normalize();
                float d = Vector3.Dot(gap, n);
                float overlap = a.Radius(n) + b.Radius(n) - Mathf.Abs(d);
                if (overlap < 0) return;
                if (overlap >= depth) continue;
                depth = overlap;
                normal = d >= 0 ? n : -n;
            }
            touching[i, j] = true;
            float speed = Mathf.Max(0, -Vector3.Dot(a.velocity - b.velocity, normal));
            float ma = ships[i].unit.definition.massKg, mb = ships[j].unit.definition.massKg;
            float share = mb / (ma + mb);
            ships[i].ResolveContact(normal, depth * share, speed * share, previous ? 0 : speed);
            ships[j].ResolveContact(-normal, depth * (1 - share), speed * (1 - share), previous ? 0 : speed);
            boxes[i] = Read(i);
            boxes[j] = Read(j);
        }
    }
}
