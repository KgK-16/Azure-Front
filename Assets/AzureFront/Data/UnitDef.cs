using System;
using UnityEngine;

namespace AzureFront
{
    public enum UnitClass { Airship, Fighter, Tank, Building, Ordnance, Target }
    public enum ModuleKind { Hull, Engine, Turret, Sensor, Payload, Surface }
    public enum MotionKind { Hover, Wing, Ground, Static, Ballistic }

    [Serializable]
    public struct ModuleDef
    {
        public string id;
        public ModuleKind kind;
        public int hp, armour, parent;
        public float absorption;
        public Bounds box;
        public ModuleDef(string id, ModuleKind kind, int hp, int armour, Bounds box, int parent = -1)
        {
            absorption = kind == ModuleKind.Hull ? 1 : .35f;
            this.id = id; this.kind = kind; this.hp = hp; this.armour = armour;
            this.box = box; this.parent = parent;
        }
    }

    [Serializable]
    public struct MountDef
    {
        public Vector3 axis;
        public int barrels;
        public float yawRate, pitchRate, ceiling;
    }

    [Serializable]
    public sealed class UnitDef
    {
        public UnitClass kind;
        public MotionKind motion;
        [Tooltip("Loaded mass in kg")] public float massKg;
        public float signature = 1, visual = 1;
        public ModuleDef[] modules = Array.Empty<ModuleDef>();
        public MountDef[] mounts = Array.Empty<MountDef>();

        public static UnitDef Single(UnitClass kind, MotionKind motion, int hp, int armour, Bounds box) =>
            new UnitDef { kind = kind, motion = motion, modules = new[] { new ModuleDef(kind.ToString(), ModuleKind.Hull, hp, armour, box) } };
    }
}
