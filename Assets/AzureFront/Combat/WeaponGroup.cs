using AzureFront.Sensors;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Combat
{
    public sealed class WeaponGroup
    {
        public IDetectableTarget Target { get; private set; }
        public bool IsFiringEnabled { get; set; }
        public bool Aligned { get; private set; }
        public bool Authorized => IsFiringEnabled && Target != null && Target.IsAlive && Target.IsDetected && (Target is not Track track || track.CanShoot);
        public bool Ready { get; private set; }
        readonly BallisticTurret turret;
        public WeaponGroup(bool defence) => turret = new BallisticTurret(defence);
        internal void Assign(IDetectableTarget target)
        {
            if (Target != target) turret.Reset();
            Target = target;
            Aligned = Ready = false;
        }

        public Vector2 Step(in FlightState ship, Vector2 angles, int barrel, bool he, float dt)
        {
            Aligned = Ready = false;
            if (Target == null || !Target.IsAlive) return angles;
            angles = turret.Aim(ship, angles, barrel, he, Target, dt, out bool aligned);
            Aligned = aligned;
            Ready = Aligned && Authorized && ship.hullHp > 0;
            return angles;
        }
    }
}
