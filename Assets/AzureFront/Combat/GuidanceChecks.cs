#if UNITY_EDITOR
using System;
using AzureFront.Sensors;
using UnityEngine;

namespace AzureFront.Combat
{
    // Focused reproduction for allied SAR leakage and AR tracking outside the cone.
    public static class GuidanceChecks
    {
        public static void SensorIsolation()
        {
            var radar = new DetectionManager(null, 3, 2);
            for (int i = 0; i < 3; i++)
            {
                radar.units[i] = DetectableComponent.Create(ContactType.Airship, i == 2 ? 1 : 0);
                radar.units[i].radiating = true;
                radar.units[i].heat = 1;
                radar.units[i].forward = Vector3.forward;
                radar.units[i].position = Vector3.up * 100;
                if (i < 2) radar.sensors[i] = SensorComponent.Create(ContactType.Airship);
            }
            radar.units[2].position += Vector3.forward * 1000;
            radar.sensors[0].radar = 100;
            radar.Step(133);
            var track = radar.Contact(0, 2);
            var world = new FireRange(Physics.defaultPhysicsScene, null, null);
            var obj = new GameObject("Sensor isolation");
            int checks = 0;
            void Require(bool pass, string label)
            {
                if (!pass) throw new InvalidOperationException(label);
                checks++;
            }
            try
            {
                obj.transform.position = radar.units[0].position;
                var shape = obj.AddComponent<SphereCollider>();
                var shot = world.LaunchOrdnance(0, new Flight.FlightState { rotation = Quaternion.identity },
                    shape, OrdnanceProfile.Cruise, Ammunition.Warhead(1, 1), 1);
                Guidance Make(Round id) => new(Armament.Get(id).store, 0, track, radar, Array.Empty<Flare>(), null);
                bool Lock(Guidance seeker)
                {
                    seeker.Sample(shot, out _);
                    return seeker.Tracking;
                }
                var semi = Make(WeaponRegistry.Find("SemiActive"));
                var active = Make(WeaponRegistry.Find("Active"));
                Require(track.IsDetected && radar.Paints(1, 2) && !radar.Paints(0, 2) && !Lock(semi), "ally only");
                radar.sensors[0].radar = 5000;
                radar.Step(333);
                Require(Lock(semi), "own ping");
                radar.units[0].radiating = false;
                radar.sensors[0].radar = 0;
                radar.Step(334);
                Require(track.IsDetected && !Lock(semi), "source silent");
                radar.units[0].radiating = true;
                radar.sensors[0].radar = 5000;
                radar.Step(335);
                Require(!Lock(semi), "no stale paint on restart");
                radar.Step(533);
                Require(Lock(semi), "fresh source ping");
                var kinds = new[] { WeaponRegistry.Find("Heat"), WeaponRegistry.Find("Active"), WeaponRegistry.Find("SemiActive"), WeaponRegistry.Find("Emitter"), WeaponRegistry.Find("Camera"), WeaponRegistry.Find("Glide") };
                foreach (var kind in kinds)
                {
                    obj.transform.forward = Vector3.forward;
                    var seeker = Make(kind);
                    Require(Lock(seeker), kind + " front");
                    obj.transform.forward = Vector3.back;
                    Require(!Lock(seeker), kind + " rear at launch");
                }
                obj.transform.forward = Vector3.forward;
                track.Velocity = Vector3.right * 10;
                foreach (var kind in new[] { WeaponRegistry.Find("Heat"), WeaponRegistry.Find("Active"), WeaponRegistry.Find("SemiActive"), WeaponRegistry.Find("Emitter"), WeaponRegistry.Find("Camera") })
                {
                    var launched = Make(kind);
                    Require(launched.Sample(shot, out var lead) && lead.x > track.Position.x &&
                        lead.y == track.Position.y, kind + " predicts at release without altitude offset");
                }
                track.Velocity = Vector3.zero;
                radar.units[0].alive = radar.units[1].alive = false;
                radar.Step(733);
                Require(!track.IsDetected && Lock(active), "independent active radar");
                radar.units[2].velocity = Vector3.right * 500;
                Require(Lock(active) && active.AimPoint == radar.units[2].position, "stationary observation");
                radar.units[2].position += Vector3.right;
                Require(Lock(active) && active.AimPoint.x > radar.units[2].position.x, "predicted point ahead");
                var held = active.AimPoint;
                radar.units[2].baseline = 0;
                Require(!Lock(active) && active.AimPoint == held, "frozen prediction");
                radar.units[2].baseline = 1;
                radar.units[2].position += Vector3.right * 20;
                Require(!active.Sample(shot, out _) && active.Tracking, "wait for fresh motion");
                radar.units[2].baseline = 0;
                Require(!active.Sample(shot, out _), "interrupted recovery cannot reuse old prediction");
                radar.units[2].baseline = 1;
                Require(!active.Sample(shot, out _) && active.Tracking, "restart observation pair");
                Require(Lock(active) && active.AimPoint == radar.units[2].position, "history cleared");
                var flare = new Flare { owner = 2, heat = 3 };
                flare.point.position = radar.units[2].position;
                var ir = new Guidance(Armament.Get(WeaponRegistry.Find("Heat")).store, 0, track, radar, new[] { flare }, null);
                Require(Lock(ir) && !ir.Decoyed, "one frame is insufficient");
                for (int i = 0; i < 18; i++) Lock(ir);
                flare.serial++;
                for (int i = 0; i < 15; i++) Lock(ir);
                Require(ir.Tracking, "new flare cannot inherit progress");
                for (int i = 0; i < 15; i++) Lock(ir);
                Require(ir.Decoyed && !ir.Tracking && !ir.Lost, "temporary diversion");
                flare.point.velocity = Vector3.left * 10;
                Require(ir.Sample(shot, out var decoyAim) && decoyAim.x < flare.point.position.x, "moving decoy");
                flare.heat = 0;
                Require(Lock(ir) && !ir.Decoyed && Lock(ir) && ir.AimPoint == radar.units[2].position, "recovery without stale drift");
                for (int i = 0; i < 60; i++) Lock(ir);
                flare.heat = 3;
                for (int i = 0; i < 30; i++) Lock(ir);
                Require(ir.Tracking, "settled track resists brief competition");
                radar.BeginFlight(2, 734);
                Require(!Lock(active) && active.Lost, "slot replacement");
                Debug.Log($"[Guidance] {checks} sensor isolation assertions passed");
            }
            finally { UnityEngine.Object.DestroyImmediate(obj); }
        }
    }
}
#endif
