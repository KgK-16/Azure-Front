using AzureFront.Sensors;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Combat
{
    public sealed class WeaponGroup
    {
        public IDetectableTarget Target { get; private set; }
        public bool IsFiringEnabled { get; set; }
        public bool Ready { get; private set; }
        readonly BallisticTurret turret;
        public WeaponGroup(bool defence) => turret=new BallisticTurret(defence);
        internal void Assign(IDetectableTarget target)
        {
            if(Target!=target) turret.Reset();
            Target=target;
            Ready=false;
        }

        public Vector2 Step(in FlightState ship,Vector2 angles,int barrel,bool he,float dt)
        {
            Ready=false;
            if(Target==null || !Target.IsAlive) return angles;
            angles=turret.Aim(ship,angles,barrel,he,Target,dt,out bool aligned);
            Ready=aligned && IsFiringEnabled && Target.IsDetected && ship.hullHp>0;
            return angles;
        }
    }
}
