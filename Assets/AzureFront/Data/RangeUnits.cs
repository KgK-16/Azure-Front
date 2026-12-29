using UnityEngine;

namespace AzureFront
{
    public static class RangeUnits
    {
        public static UnitDef Tank() => new()
        {
            kind = UnitClass.Tank,
            motion = MotionKind.Ground,
            massKg = 46000,
            signature = .45f,
            visual = .7f,
            modules = new[] {
                new ModuleDef("Hull",ModuleKind.Hull,850,3,new Bounds(new Vector3(0,1.2f,0),new Vector3(4,2,8))),
                new ModuleDef("Turret",ModuleKind.Turret,350,2,new Bounds(new Vector3(0,2.7f,0),new Vector3(3,1.3f,4)),0),
                new ModuleDef("Power unit",ModuleKind.Engine,160,1,new Bounds(new Vector3(0,2.2f,-3),new Vector3(3,.7f,2)),0)
            },
            mounts = new[] { new MountDef { axis = new Vector3(0, 2.8f, 1.9f), barrels = 1, yawRate = 30, pitchRate = 15, ceiling = 22 } }
        };
        public static UnitDef Depot() => new()
        {
            kind = UnitClass.Building,
            motion = MotionKind.Static,
            signature = 1,
            visual = 1,
            modules = new[] {
                new ModuleDef("Depot",ModuleKind.Hull,2200,1,new Bounds(Vector3.up*5,new Vector3(30,10,18))),
                new ModuleDef("Relay",ModuleKind.Sensor,180,0,new Bounds(new Vector3(9,13,0),new Vector3(3,6,3)),0)
            }
        };
    }
}
