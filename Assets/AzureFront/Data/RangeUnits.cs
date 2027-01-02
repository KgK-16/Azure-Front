using System;
using UnityEngine;

namespace AzureFront
{
    [Serializable]
    public sealed class RangeUnits
    {
        [Serializable]
        public struct Part
        {
            public string id, color;
            public ModuleKind kind;
            public int hp, armour;
            public Vector3 center, size;
        }

        public Part[] modules, details;
        public MountDef[] mounts;
        public Vector3 home, path;
        public float mass;
        public string color;

        public UnitDef Create(UnitClass kind, float signature, float visual)
        {
            var result = new UnitDef
            {
                kind = kind, motion = path.y > 0 ? MotionKind.Ground : MotionKind.Static,
                massKg = mass, signature = signature, visual = visual,
                modules = new ModuleDef[modules.Length], mounts = mounts
            };
            for (int i = 0; i < modules.Length; i++)
            {
                var part = modules[i];
                result.modules[i] = new ModuleDef(part.id, part.kind, part.hp, part.armour,
                    new Bounds(part.center, part.size), i == 0 ? -1 : 0);
            }
            return result;
        }
    }
}
