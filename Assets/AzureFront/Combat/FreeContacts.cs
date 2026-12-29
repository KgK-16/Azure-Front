using System;
using System.Collections.Generic;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Combat
{
    // Open-water contact backend. The swept ray, damage rules and ordnance timing
    // are shared with the collider backend. See Docs/Decisions/Architecture.md.
    public sealed partial class FireRange
    {
        internal bool Detached { get; private set; }
        readonly List<Volume> volumes = new();
        int moduleCount;
        int[] firstModule;

        struct Volume
        {
            public Part part;
            public Vector3 center, half;
            public Quaternion rotation;
            public float radius;
            public Vector3 Closest(Vector3 point)
            {
                if (part.ordnance != null) return center + Vector3.ClampMagnitude(point - center, radius);
                var local = Quaternion.Inverse(rotation) * (point - center);
                return center + rotation * Vector3.Min(half, Vector3.Max(-half, local));
            }

            public bool Cast(Vector3 origin, Vector3 direction, float limit, out RaycastHit hit)
            {
                hit = default;
                Vector3 delta = center - origin;
                float proj = Vector3.Dot(delta, direction);
                if (proj + radius < 0 || proj - radius > limit) return false;
                Vector3 miss = delta - direction * proj;
                if (miss.sqrMagnitude > radius * radius) return false;
                if (part.ordnance != null)
                {
                    float d = proj - Mathf.Sqrt(Mathf.Max(0, radius * radius - miss.sqrMagnitude));
                    if (d < 0 || d > limit) return false;
                    hit.distance = d; hit.point = origin + direction * d;
                    hit.normal = (hit.point - center).normalized;
                    return true;
                }
                var inverse = Quaternion.Inverse(rotation);
                var p = inverse * (-delta);
                var v = inverse * direction;
                float near = 0, far = limit;
                int axis = -1;
                for (int k = 0; k < 3; k++)
                {
                    if (Mathf.Abs(v[k]) < 1e-7f)
                    {
                        if (Mathf.Abs(p[k]) > half[k]) return false;
                        continue;
                    }
                    float a = (-half[k] - p[k]) / v[k], b = (half[k] - p[k]) / v[k];
                    if (a > b) (a, b) = (b, a);
                    if (a >= near) { near = a; axis = k; }
                    far = Mathf.Min(far, b);
                    if (near > far) return false;
                }
                if (axis < 0) return false;
                var normal = Vector3.zero;
                normal[axis] = -Mathf.Sign(v[axis]);
                hit.normal = rotation * normal;
                hit.distance = near;
                hit.point = origin + direction * near;
                return true;
            }
        }

        internal void BindFree()
        {
            Detached = true;
            firstModule = new int[ships.Length + 1];
            for (int i = 0; i < ships.Length; i++)
            {
                var state = ships[i].unit;
                var id = units.Bind(i, state);
                var modules = state.definition.modules;
                firstModule[i] = volumes.Count;
                hullArmour[i] = modules[0].armour;
                weapons[i].reloadTicks = Battery.Reload * Rules.Fleet(i).reload / 100;
                for (int j = 0; j < modules.Length; j++)
                    volumes.Add(new Volume
                    {
                        part = new Part(i, j - 1, modules[j].armour, unit: id),
                        half = modules[j].box.extents,
                        radius = modules[j].box.extents.magnitude
                    });
            }
            firstModule[ships.Length] = moduleCount = volumes.Count;
        }

        void RefreshContacts()
        {
            if (volumes.Count > moduleCount) volumes.RemoveRange(moduleCount, volumes.Count - moduleCount);
            for (int i = 0; i < ships.Length; i++)
            {
                var body = ships[i].SampledState;
                var modules = ships[i].unit.definition.modules;
                for (int n = firstModule[i]; n < firstModule[i + 1]; n++)
                {
                    var v = volumes[n];
                    var module = modules[v.part.engine + 1];
                    var center = module.box.center;
                    v.rotation = body.rotation;
                    if (module.kind == ModuleKind.Engine && (uint)v.part.engine < 4)
                    {
                        int k = v.part.engine;
                        var pivot = setup.Mount(k);
                        var tilt = Turbine.Rotation(body.tilt[k], body.swivel[k]);
                        center = pivot + tilt * (center - pivot);
                        v.rotation *= tilt;
                    }
                    v.center = body.position + body.rotation * center;
                    volumes[n] = v;
                }
            }
            foreach (var f in flights)
                volumes.Add(new Volume { center = f.Position, radius = 1, part = new Part(-1, -1, 0, f.target) });
        }

        bool Intersect(Vector3 p, Vector3 direction, float limit, Shell shell, OrdnanceTarget self,
            out Part part, out RaycastHit hit)
        {
            bool found = false;
            part = default; hit = default;
            foreach (var v in volumes)
            {
                if ((self != null && v.part.ordnance == self) || (shell.ticks < 4 && v.part.ship == shell.owner)) continue;
                if (!v.Cast(p, direction, limit, out var next) || Inactive(v.part)) continue;
                found = true; hit = next; part = v.part; limit = next.distance;
            }
            return found;
        }

        void CollectChain(Part entry, Ray ray)
        {
            for (int i = firstModule[entry.ship]; i < firstModule[entry.ship + 1]; i++)
            {
                var v = volumes[i];
                if (v.part.engine == entry.engine || Inactive(v.part) ||
                    !v.Cast(ray.origin, ray.direction, 500, out var h) || h.distance < .05f) continue;
                int at = chain.Count;
                while (at > 1 && chain[at - 1].hit.distance > h.distance) at--;
                chain.Insert(at, (v.part, h));
            }
        }

        void Splash(Shell shell, Ammunition ammo, OrdnanceTarget self, Part? direct)
        {
            Array.Fill(nearest, float.PositiveInfinity);
            for (int i = 0; i < moduleCount; i++)
            {
                var v = volumes[i];
                int id = v.part.ship;
                if (Inactive(v.part)) continue;
                float d = (v.Closest(shell.p) - shell.p).sqrMagnitude;
                if (d >= nearest[id]) continue;
                nearest[id] = d;
                shield[id] = v.part.armour;
            }
            foreach (var v in volumes)
            {
                var part = v.part;
                if (self != null && part.ordnance == self || Inactive(part)) continue;
                if (direct is Part first && part.ship == first.ship && part.engine == first.engine && part.ordnance == first.ordnance) continue;
                var point = v.Closest(shell.p);
                var path = point - shell.p;
                float weight = 1 - path.sqrMagnitude / (ammo.blastRadius * ammo.blastRadius);
                if (weight <= 0) continue;
                int armor = part.ship < 0 ? part.armour : Math.Max(part.armour, shield[part.ship]);
                if (part.engine >= 0 && path.sqrMagnitude > .0001f &&
                    volumes[firstModule[part.ship]].Cast(shell.p, path.normalized, path.magnitude, out _))
                    armor = Math.Max(armor, hullArmour[part.ship]);
                Apply(shell.owner, part, ammo, ammo.penetration >= armor ? Result.Penetrated : Result.Blocked, point, shell.type, weight);
            }
        }
    }
}
