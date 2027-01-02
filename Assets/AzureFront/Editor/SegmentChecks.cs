using AzureFront.Combat;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Editor
{
    public static class SegmentChecks
    {
        static void Check(bool ok, string name)
        {
            if (!ok) throw new System.Exception("FAIL segment " + name);
        }

        static void Lifetime(PhysicsScene scene, SpearSetup setup, Round type)
        {
            var profile = Ammunition.For(type);
            bool small = type == GunSet.Current.Small;
            // Only tests accumulate path length. See Docs/Decisions/Projectiles.md.
            double length = 0;
            Vector3 v = Vector3.forward * profile.speed;
            double target = small ? 3000 : 40000;
            for (int i = 1; i <= profile.lifeTicks; i++)
            {
                Vector3 step = Vector3.zero;
                Ballistics.Advance(ref step, ref v, type);
                length += step.magnitude;
                Check((length >= target) == (i == profile.lifeTicks), "calibration " + type);
            }

            // Inherited velocity and the old map boundary must not change expiry.
            var ship = new FlightState
            {
                position = new Vector3(38000, 30000, 0),
                rotation = Quaternion.identity,
                velocity = new Vector3(45, 0, 20),
                hullHp = 1500
            };
            var range = new FireRange(scene, null, setup);
            range.Fire(0, new PilotCommand { firing = true, gatling = small, highExplosive = type == GunSet.Current.Alternate }, ship);
            for (int i = 1; i < profile.lifeTicks; i++) range.Step();
            Check(range.ActiveShellCount == 1, "alive before deadline " + type);
            range.Step();
            Check(range.ActiveShellCount == 0 && range.frame.guns[0].result == Result.None &&
                  !range.frame.traces.Exists(t => t.kind >= TraceKind.Flash), "silent expiry " + type);
            Debug.Log($"[AF CHECK] {type} expired on tick {profile.lifeTicks}, reference path {length:F2} m");
        }

        static void HybridChecks(PhysicsScene scene, SpearSetup setup, System.Func<string, BoxCollider> shape)
        {
            var range = new FireRange(scene, null, setup);
            Check(range.Search == ContactSearch.Hybrid, "hybrid default");
            var ship = new FlightState
            {
                position = new Vector3(-128, 200, 64),
                rotation = Quaternion.identity,
                velocity = Vector3.forward * 5000,
                hullHp = 1500
            };
            var start = ship.position + GunMount.Main.Muzzle(Vector2.zero, 0);
            // Enough candidates for the four-wide path and hit array growth. Nearest is registered last.
            OrdnanceTarget front = null;
            for (int i = 29; i >= 0; i--)
            {
                var b = shape("Dense target");
                b.size = new Vector3(1, 1, 0.1f);
                b.transform.position = start + Vector3.forward * (78 + i);
                front = range.BindOrdnance(b, OrdnanceKind.Missile, 300);
            }
            Physics.SyncTransforms();
            range.Fire(0, new PilotCommand { firing = true }, ship);
            range.Step();
            Check(front.Hp == 0 && range.ActiveShellCount == 0, "long segment, dense cell and nearest contact");

            var volume = shape("Interceptable");
            var destination = shape("Destination");
            destination.transform.position = new Vector3(500, 500, 700);
            var payload = Ammunition.Warhead(80, 3);
            ship.position = new Vector3(0, 500, 0);
            ship.velocity = Vector3.forward * 100;
            ship.angularVelocity = Vector3.up;
            range = new FireRange(scene, null, setup);
            volume.transform.position = ship.position + Vector3.right * 3;
            var glide = range.LaunchOrdnance(0, ship, volume, OrdnanceProfile.Glide, payload, 5);
            Check(glide.Velocity == Vector3.forward * 97, "carrier spin and linear velocity");
            ship.angularVelocity = Vector3.zero;
            ship.velocity = Vector3.zero;
            range.Step();
            Check(glide.Velocity.z < 97 && glide.Velocity.z > 96 && glide.Velocity.y < 0 &&
                  glide.Velocity.y > -0.05f, "glide drag, lift and gravity");
            range.UnbindOrdnance(volume);
            Check(!glide.Active && range.ActiveOrdnanceCount == 0, "unregister in flight");

            volume.transform.SetPositionAndRotation(ship.position, Quaternion.identity);
            var cruise = range.LaunchOrdnance(0, ship, volume, OrdnanceProfile.Cruise, payload, 5, destination.transform);
            range.Step();
            Check(cruise.Velocity.x > 0 && cruise.Velocity.z > 40 && cruise.Velocity.x < 0.65f, "bounded steering and thrust");
            cruise.LoseGuidance();
            destination.transform.position = Vector3.left * 500;
            range.Step();
            Check(!cruise.Destination && cruise.Velocity.x > 0, "no retarget");
            range.UnbindOrdnance(volume);

            volume.transform.SetPositionAndRotation(ship.position, Quaternion.identity);
            var testProfile = new OrdnanceProfile(OrdnanceKind.Missile, DragCurve.None, 3, false, 10, 20, 1);
            var motor = range.LaunchOrdnance(0, ship, volume, testProfile, payload, 5);
            range.Step();
            range.Step();
            Check(Mathf.Abs(motor.Velocity.z - 10.4f) < 1e-5f && motor.Velocity.y == 0, "motor cutoff, no gravity");
            range.Step();
            Check(!motor.Active && !volume.enabled && range.ActiveOrdnanceCount == 0, "ordnance expiry");

            foreach (var spec in new[] { OrdnanceProfile.FreeFall, OrdnanceProfile.Cruise })
            {
                range = new FireRange(scene, null, setup);
                var muzzle = ship.position + GunMount.Defence.Muzzle(Vector2.zero, 2);
                volume.transform.SetPositionAndRotation(muzzle + Vector3.forward * 38, Quaternion.identity);
                var moving = range.LaunchOrdnance(1, ship, volume, spec, payload, 5);
                range.Fire(0, new PilotCommand { firing = true, gatling = true }, ship);
                range.Step();
                Check(moving.Active && moving.Position.y < muzzle.y, "moving volume " + spec.kind);
                range.Step();
                Check(!moving.Active && moving.target.Hp == 0 && range.ActiveShellCount == 0 &&
                      range.frame.guns[0].result == Result.Penetrated, "interception " + spec.kind);
            }
            volume.transform.SetPositionAndRotation(ship.position, Quaternion.identity);
            destination.transform.position = ship.position + Vector3.down * 2;
            destination.size = new Vector3(4, 0.1f, 4);
            range = new FireRange(scene, null, setup);
            range.BindPlate(0, destination);
            var falling = range.LaunchOrdnance(0, ship, volume, OrdnanceProfile.FreeFall, payload, 5);
            for (int i = 0; i < 50; i++) range.Step();
            Check(!falling.Active && range.frame.hp[0] == 920, "bomb surface hit exactly once");
            Debug.Log("[AF CHECK] Hybrid dense cells, long sweep, flight forces, interception and impact PASS");
        }

        public static void Run(PhysicsScene scene, SpearSetup setup)
        {
            foreach (var type in new[] { GunSet.Current.Main, GunSet.Current.Alternate, GunSet.Current.Small }) Lifetime(scene, setup, type);

            var group = new GameObject("Segment tests");
            BoxCollider Shape(string name)
            {
                var obj = new GameObject(name);
                obj.transform.SetParent(group.transform);
                var shape = obj.AddComponent<BoxCollider>();
                shape.isTrigger = true;
                return shape;
            }
            var box = Shape("Shield");
            var second = Shape("Behind");
            var ship = new FlightState { position = new Vector3(0, 200, 0), rotation = Quaternion.identity, hullHp = 1500 };
            try
            {
                foreach (ContactSearch mode in System.Enum.GetValues(typeof(ContactSearch)))
                {
                    FireRange NewRange() => new FireRange(scene, null, setup) { Search = mode };
                    foreach (bool small in new[] { false, true })
                    {
                        var mount = small ? GunMount.Defence : GunMount.Main;
                        var muzzle = ship.position + mount.Muzzle(Vector2.zero, small ? 2 : 0);
                        var profile = Ammunition.For(small ? GunSet.Current.Small : GunSet.Current.Main);
                        var shot = new PilotCommand { firing = true, gatling = small };
                        box.size = new Vector3(1, 2, 0.02f);
                        box.transform.SetPositionAndRotation(muzzle + new Vector3(0.502f, 0, 42), Quaternion.identity);
                        second.transform.SetPositionAndRotation(muzzle + Vector3.forward * 45, Quaternion.identity);
                        second.size = new Vector3(1, 2, 0.02f);
                        Physics.SyncTransforms();
                        var range = NewRange();
                        range.BindPlate(0, box);
                        range.BindPlate(1, second);
                        range.Fire(0, shot, ship);
                        for (int i = 0; i < 5; i++) range.Step();
                        Check(range.frame.hp[0] == 1000 && range.frame.hp[1] == 1000 - profile.damage,
                            $"zero width and thin target {mode} {small}");

                        foreach (var kind in new[] { OrdnanceKind.Missile, OrdnanceKind.Bomb })
                        {
                            range = NewRange();
                            box.transform.position = muzzle + new Vector3(500, 0, 42);
                            Physics.SyncTransforms();
                            var volume = range.BindOrdnance(box, kind, profile.damage);
                            range.BindPlate(1, second);
                            range.Fire(0, shot, ship);
                            range.Step();
                            range.Step();
                            box.transform.position = muzzle + Vector3.forward * 42;
                            Physics.SyncTransforms();
                            range.Step();
                            Check(volume.Hp == 0 && range.frame.hp[1] == 1000 && range.ActiveShellCount == 0,
                                $"nearest volume {kind} {mode} {small}");
                            range.UnbindOrdnance(box);
                        }
                    }

                    var origin = ship.position + GunMount.Main.Muzzle(Vector2.zero, 0);
                    box.size = new Vector3(10, 8, 0.1f);
                    box.transform.SetPositionAndRotation(origin + Vector3.forward * 40, Quaternion.Euler(0, 80, 0));
                    second.transform.position = origin + new Vector3(-11, 0, 70);
                    second.size = new Vector3(8, 8, 1);
                    Physics.SyncTransforms();
                    var bounce = NewRange();
                    bounce.BindPlate(0, box);
                    bounce.BindPlate(1, second);
                    bounce.Fire(0, new PilotCommand { firing = true, highExplosive = true }, ship);
                    for (int i = 0; i < 3; i++) bounce.Step();
                    Check(bounce.ActiveShellCount == 0 && bounce.frame.guns[0].result == Result.Ricochet,
                        "instant removal " + mode);
                    bool crossed = false;
                    for (int i = 0; i < 24; i++)
                    {
                        foreach (var fx in bounce.frame.traces)
                        {
                            Check(fx.kind != TraceKind.Blast, "no blast");
                            if (fx.kind == TraceKind.Ricochet && fx.a.z <= second.transform.position.z &&
                                fx.b.z >= second.transform.position.z && fx.b.x < fx.a.x) crossed = true;
                        }
                        bounce.Step();
                    }
                    Check(crossed && bounce.frame.hp[0] == 1000 && bounce.frame.hp[1] == 1000 &&
                          bounce.frame.traces.Count == 0, "reflected visual only " + mode);
                    Debug.Log($"[AF CHECK] {mode} segments, volumes, harmless reflected tracer PASS");
                }
                HybridChecks(scene, setup, Shape);
            }
            finally { Object.DestroyImmediate(group); }
        }
    }
}
