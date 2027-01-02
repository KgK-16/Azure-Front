using System.Collections.Generic;
using UnityEngine;
using AzureFront.Flight;

namespace AzureFront.Combat
{
    public sealed partial class FireRange
    {
        // One manager per physics world. Keep isolated editor scenes independent.
        sealed class BallisticProjectileManager
        {
            public readonly List<Shell> shells = new(1024);

            public void Advance(FireRange world)
            {
                for (int i = shells.Count - 1; i >= 0; i--)
                {
                    Shell s = shells[i];
                    Vector3 start = s.p;
                    ref readonly Ammunition ammo = ref Ammunition.For(s.type);
                    bool alive = world.Travel(ref s, in ammo);
                    s.ticks++;
                    // Only visual traces are capped. Every shell still advances.
                    if (world.RecordTraces && (s.ticks <= TracerTicks || s.type != GunSet.Current.Small))
                        world.frame.traces.Add(new Trace { a = start, b = s.p, kind = GunSet.Current.Trace(s.type), size = 1 });
                    if (!alive || s.ticks >= ammo.lifeTicks)
                        world.RemoveShell(i);
                    else shells[i] = s;
                }
            }
        }

        public void Automatic(int id, SpearFlight carrier, WeaponControlSystem control, bool he)
        {
            var battery = weapons[id];
            carrier.Track(control, battery.status.next, he, Dt);
            FlightState ship = carrier.SampledState;
            // The common path updates engine hitboxes and advances all reload clocks once.
            Fire(id, default, ship);
            if (ship.hullHp <= 0) return;
            if (control.Groups[0].Ready)
                Launch(id, ship, battery.Main(he ? GunSet.Current.Alternate : GunSet.Current.Main), he ? GunSet.Current.Alternate : GunSet.Current.Main);
            if (control.Groups[1].Ready)
                Launch(id, ship, battery.Defence(automatic: id != 0), GunSet.Current.Small);
        }
    }
}
