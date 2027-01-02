using AzureFront.Combat;
using AzureFront.Flight;
using AzureFront.Network;
using AzureFront.Sensors;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Globalization;
using System.IO;

namespace AzureFront.Editor
{
    public static class CombatChecks
    {
        static void Require(bool ok, string test)
        {
            if (!ok) throw new System.Exception("FAIL " + test);
        }

        // Interpolate the range-plane crossing between ticks for comparison with independent data.
        static void CheckTrajectories(bool reference)
        {
            string path = Path.Combine(Application.dataPath, reference ? "../Docs/Ballistics-reference.csv" : "../Docs/Ballistics.csv");
            string[] lines = File.ReadAllLines(path);
            Require(lines.Length == 16, "15 trajectory samples");
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int i = 1; i < lines.Length; i++)
            {
                string[] cells = lines[i].Split(';');
                float Value(int n) => float.Parse(cells[n], CultureInfo.InvariantCulture);
                var round = cells[0] switch
                {
                    "203_AP" => GunSet.Current.Main,
                    "203_HE" => GunSet.Current.Alternate,
                    "20_APDS" => GunSet.Current.Small,
                    _ => throw new System.Exception(lines[i])
                };
                var ammo = Ammunition.For(round);
                float distance = Value(1);
                Require(seen.Add(cells[0] + "/" + cells[1]), "unique sample");
                float speed = reference ? (round == GunSet.Current.Small ? 1113 : 900) : ammo.speed;
                Vector3 p = Vector3.zero, v = Vector3.forward * speed;
                float time = 0;
                for (int tick = 0; p.z < distance && tick < 1000; tick++)
                {
                    Vector3 from = p, previous = v;
                    if (reference) Ballistics.Advance(ref p, ref v, ammo.curve, true, Vector3.zero);
                    else Ballistics.Advance(ref p, ref v, round);
                    if (p.z < distance) continue;
                    float f = (distance - from.z) / (p.z - from.z);
                    time = (tick + f) * FireRange.Dt;
                    p = Vector3.Lerp(from, p, f);
                    v = Vector3.Lerp(previous, v, f);
                    break;
                }
                if (!reference) Debug.Log(System.FormattableString.Invariant($"[AF TRAJ] {cells[0]} {distance} {time:F4} {-p.y:F4} {v.magnitude:F4}"));
                Require(Mathf.Abs(p.z - distance) < 0.002f && Mathf.Abs(time - Value(2)) < 0.0051f &&
                    Mathf.Abs(-p.y - Value(3)) < 0.025f && Mathf.Abs(v.magnitude - Value(4)) < 0.55f,
                    "trajectory " + lines[i]);
            }
        }

        static void ReplayChecks(PhysicsScene scene, SpearSetup setup)
        {
            var range = new FireRange(scene, null, setup);
            var sender = new ShotReplay();
            var receiver = new ShotReplay();
            sender.Track(range);
            var ship = new FlightState
            {
                position = new Vector3(10, 800, 0),
                velocity = new Vector3(50, 5, 0),
                rotation = Quaternion.identity,
                hullHp = 1500
            };
            var frame = new CombatFrame();
            for (int i = 1; i <= 86; i++)
            {
                if (i == 1)
                {
                    range.Fire(0, new PilotCommand { firing = true, gatling = true }, ship);
                    range.Fire(1, new PilotCommand { firing = true }, ship);
                }
                if (i == 85)
                {
                    ship.run = 1;
                    range.Fire(1, default, ship);
                }
                range.Step();
                if (i % 2 != 0 || i == 2 || i == 4 || i == 36) continue;
                var batch = sender.Capture(range.StepIndex, i == 50);
                frame.traces.Clear();
                receiver.Draw(JsonUtility.FromJson<ShotBatch>(JsonUtility.ToJson(batch)), frame, i == 50);
                Require(frame.traces.Count == (i <= 80 ? 2 : i <= 84 ? 1 : 0), "network trace count " + i);
                foreach (var trace in frame.traces)
                    Require(range.frame.traces.Exists(t => t.kind == trace.kind &&
                        (t.a - trace.a).sqrMagnitude < 0.000025f && (t.b - trace.b).sqrMagnitude < 0.000025f), "network path " + i);
            }
            Debug.Log("[AF CHECK] Shot replay, skipped packets, keyframe, tracer cap and reset PASS");
        }

        public static void Run(PhysicsScene scene, SpearSetup setup)
        {
            Require(Mathf.Abs(Time.fixedDeltaTime - FireRange.Dt) < 1e-6f, "50 Hz");
            CheckTrajectories(true);
            CheckTrajectories(false);
            foreach (var type in new[] { GunSet.Current.Main, GunSet.Current.Alternate, GunSet.Current.Small })
            {
                var profile = Ammunition.For(type);
                float worst = 0, speedError = 0;
                foreach (float pitch in new[] { -10f, 0f, 30f, 45f, 89f })
                    foreach (float carrier in new[] { -55f, 0f, 55f })
                    {
                        var v = Quaternion.Euler(-pitch, 23, 0) * Vector3.forward * profile.speed + new Vector3(carrier, 0, carrier);
                        Vector3 oldV = v, point = Vector3.zero, oldP = Vector3.zero;
                        for (int i = 0; i < profile.lifeTicks; i++)
                        {
                            Ballistics.Reference(ref oldP, ref oldV, FireRange.Dt, profile.gravity ? Physics.gravity : Vector3.zero, profile.drag);
                            Ballistics.Advance(ref point, ref v, type);
                            worst = Mathf.Max(worst, (point - oldP).magnitude);
                            speedError = Mathf.Max(speedError, (v - oldV).magnitude);
                        }
                    }
                Debug.Log($"[AF TABLE] {type} max position {worst:F6} m, velocity {speedError:F6} m/s");
                Require(worst < 0.25f && speedError < 0.01f, "lookup drift " + type);
            }
            SegmentChecks.Run(scene, setup);
            ReplayChecks(scene, setup);
            var rounds = new[] { GunSet.Current.Main, GunSet.Current.Alternate, GunSet.Current.Small, WeaponRegistry.Find("ReferenceAP120") };
            int[] damage = { 300, 500, 5, 80 }, grade = { 4, 2, 1, 3 }, speed = { 800, 800, 1000, 0 };
            for (int i = 0; i < rounds.Length; i++)
            {
                var ammo = Ammunition.For(rounds[i]);
                Require(ammo.damage == damage[i] && ammo.penetration == grade[i] && ammo.speed == speed[i], "round " + i);
                for (int armour = 0; armour <= 5; armour++)
                    foreach (float angle in new[] { 0f, 69.9f, 70f, 80f })
                    {
                        Vector3 v = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                        var expected = angle >= 70 ? Result.Ricochet : armour <= grade[i] ? Result.Penetrated : Result.Blocked;
                        Require(ammo.Resolve(armour, v, Vector3.back) == expected, "armour " + armour + " at " + angle);
                    }
            }
            var gun = new Battery();
            PilotCommand input = new() { firing = true };
            for (int tick = 0; tick <= 1300; tick++)
            {
                int barrel = gun.Step(input, true, out _);
                Require(barrel == (tick % 325 == 0 ? tick / 325 % 2 : -1), "barrel at " + tick);
            }
            input.gatling = true;
            for (int i = 0; i < 50; i++) gun.Step(input, true, out _);
            Require(gun.status.smallShots == 50, "20 mm cadence");
            gun.Reset(0);
            Require(gun.Step(new PilotCommand { trigger = 1 }, true, out _) == 0, "short click");
            Vector3 p = Vector3.zero, velocity = Vector3.forward * 900;
            for (int i = 0; i < 50; i++) Ballistics.Reference(ref p, ref velocity, FireRange.Dt, Physics.gravity, 0);
            Require(Mathf.Abs(p.z - 900) < 0.001f && Mathf.Abs(p.y - Physics.gravity.y / 2) < 0.001f, "gravity");
            Debug.Log("[AF CHECK] ammo, 96 armour cases, alternating barrels, 50 Hz, gravity");

            var group = new GameObject("Combat test");
            try
            {
                var range = new FireRange(scene, new SpearFlight[2], setup);
                void Plate(int id, float x, float z)
                {
                    var box = new GameObject("Test").AddComponent<BoxCollider>();
                    box.transform.SetParent(group.transform);
                    box.transform.position = new Vector3(x, 210 + GunMount.Main.Axis.y, z);
                    box.size = new Vector3(2, 5, 0.125f);
                    box.isTrigger = true;
                    range.BindPlate(id, box);
                }
                Plate(4, -GunMount.HalfSpacing, 80);
                Plate(2, 30, 80);
                Plate(1, 49, 80);   // Nearest surface exactly 18 m away.
                Plate(0, 20, 80);   // Half of the blast radius.
                Plate(3, 30, 88);
                Physics.SyncTransforms();
                var ship = new FlightState { position = Vector3.up * 210, rotation = Quaternion.identity, hullHp = 1500 };
                range.Fire(0, new PilotCommand { firing = true }, ship);
                ship.position.x = 30 + GunMount.HalfSpacing;
                range.Fire(1, new PilotCommand { firing = true, highExplosive = true }, ship);
                for (int i = 0; i < 5; i++) range.Step();
                var hp = range.frame.hp;
                Require(hp[4] == 700, "thin plate sweep");
                Require(hp[2] == 500 && hp[1] == 1000 && hp[0] == 625 && hp[3] == 1000,
                    $"blast HP {hp[2]}/{hp[1]}/{hp[0]}/{hp[3]}");
                Debug.Log("[AF CHECK] thin plate, single direct hit, 9 m at 75 percent, 18 m clear, armour 3 blocked");
            }
            finally { Object.DestroyImmediate(group); }

            ReviewFailures(scene, setup);
        }

        public static void DiagnoseReview()
        {
            if (!Application.isBatchMode) throw new System.Exception("Batch mode only.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ReviewFailures(Physics.defaultPhysicsScene,
                AssetDatabase.LoadAssetAtPath<SpearSetup>("Assets/AzureFront/Lab/Resources/Spear.asset"));
        }

        static void ReviewFailures(PhysicsScene scene, SpearSetup setup)
        {
            EngineDamage(scene, setup);
            RadarAndLead();
        }

        public static void EngineDamage(PhysicsScene scene, SpearSetup setup)
        {
            var target = new GameObject("Engine test");
            try
            {
                target.transform.position = new Vector3(setup.rightAft.x - GunMount.HalfSpacing, 210 + GunMount.Main.Axis.y - setup.rightAft.y, 120);
                setup.FitHull(target.AddComponent<BoxCollider>());
                var victim = new SpearFlight(target.AddComponent<Rigidbody>(), setup);
                var range = new FireRange(scene, new SpearFlight[] { null, victim }, setup);
                range.BindShip(1, target.transform);
                Physics.SyncTransforms();
                var ship = new FlightState { position = Vector3.up * 210, rotation = Quaternion.identity, hullHp = 1500 };
                range.Fire(0, new PilotCommand { firing = true, highExplosive = true }, ship);
                for (int i = 0; i < 6; i++) range.Step();
                victim.Step(new PilotCommand { throttle = 1 }, FireRange.Dt);
                var state = victim.Read();
                Require(state.engineHp.x == 0 && state.enginePower.x == 0 && state.enginePower.z > 0 &&
                    state.hullHp == setup.hullHp, "blast engine and armoured hull");
                Require(state.engineHp.z == setup.engineHp, "far turbine shielded");
                Debug.Log("[AF CHECK] 203 HE disabled port engine, hull and far turbine intact");

                var side = new FlightState { rotation = Quaternion.Euler(0, 90, 0), hullHp = 1500 };
                side.position = target.transform.position + setup.Mount(0) + Turbine.Center -
                    side.rotation * GunMount.Main.Muzzle(Vector2.zero, 0) - Vector3.right * 50;
                side.run = 1;
                range.Fire(0, default, side);
                range.Fire(0, new PilotCommand { firing = true }, side);
                for (int i = 0; i < 5; i++) range.Step();
                Require(victim.Read().hullHp == setup.hullHp - 300, "AP through destroyed turbine");
                Debug.Log("[AF CHECK] AP reached hull through failed engine");
            }
            finally { Object.DestroyImmediate(target); }

        }

        public static void RadarAndLead()
        {
            var radar = new DetectionManager(null, 2, 1, split: 1) { CloseRange = 0 };
            radar.units[0] = DetectableComponent.Create(ContactType.Airship, 0);
            radar.units[1] = DetectableComponent.Create(ContactType.Missile, 1);
            radar.sensors[0] = SensorComponent.Create(ContactType.Airship);
            radar.sensors[0].optics = 0;
            radar.units[0].position = Vector3.up * 400;
            var track = radar.Contact(0, 1);
            for (int i = 0; i < 360; i++)
            {
                var axis = Quaternion.Euler(0, i, 0) * Vector3.forward;
                radar.units[0].forward = axis;
                radar.units[1].position = radar.units[0].position - axis * 7000;
                radar.Step(100 + i * 200);
                Require(track.IsDetected, "aft radar at " + i);
            }
            Debug.Log("[AF CHECK] 360 aft bearings outside proximity");
            var gun = new BallisticTurret(true);
            var angles = new Vector2(90, 0);
            var carrier = new FlightState { rotation = Quaternion.identity, position = radar.units[0].position };
            radar.units[1].velocity = Vector3.left * 480;
            int ready = 0;
            for (int i = 0; i < 40; i++)
            {
                radar.units[1].position = carrier.position + GunMount.Defence.Axis + Vector3.right * (1500 - i * 480 * FireRange.Dt);
                radar.Step(72100 + i);
                angles = gun.Aim(carrier, angles, 2, false, track, FireRange.Dt, out bool aligned);
                if (aligned) ready++;
            }
            Debug.Log($"[AF CHECK] CIWS aligned {ready}/40 against 480 m/s inbound");
            Require(ready >= 30, "CIWS readiness");
        }
    }
}
