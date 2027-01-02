#if UNITY_EDITOR
using AzureFront.Flight;
using AzureFront.Match;
using UnityEngine;

namespace AzureFront.Combat
{
    public static class LocalCombatChecks
    {
        // Diagnose S-70 cell alignment and clearance against the runtime hull.
        public static void DiagnoseDeck()
        {
            CheckDeck(100);
            CheckDeck(1200);
        }

        // Exercise the real Sandbox launch and record motion without rendering.
        public static void TraceDeck()
        {
            var cells = VehicleRegistry.Find("s70").BuildRacks();
            if (cells.Length != 16 || System.Array.Exists(cells, h => h.Load != WeaponRegistry.Find("ASM-11")))
                throw new System.Exception("Unexpected S-70 loadout");
            using var log = new System.IO.StreamWriter("Logs/DeckTrace.csv");
            log.WriteLine("range,height,shipSpeed,drift,tick,x,y,z,vx,vy,vz,noseY,engine,tracking,lost,active,hp,targetX");
            CheckDeck(100, log);
            CheckDeck(1200, log);
            CheckDeck(100, log, 500);
            CheckDeck(100, log, 5000);
            CheckDeck(100, log, 1500, 70);
            CheckDeck(100, log, 1500, 0, 45);
            CheckDeck(100, log, 300, 70);
            CheckDeck(100, log, 1500, -70);
        }

        static void CheckDeck(int targetHeight, System.IO.StreamWriter log = null,
            int distance = 1500, int shipSpeed = 0, int drift = 0)
        {
            VehicleRegistry.Validate();
            var vehicle = VehicleRegistry.Find("s70");
            var setup = vehicle.Ship();
            var root = new GameObject("Deck diagnostic");
            root.transform.position = Vector3.up * 100;
            setup.FitHull(root.AddComponent<BoxCollider>());
            var ship = new SpearFlight(root.AddComponent<Rigidbody>(), setup);
            var range = new FireRange(Physics.defaultPhysicsScene, new[] { ship, null }, setup);
            range.BindShip(0, root.transform);
            var view = new[] { new FlightState { position = root.transform.position,
                rotation = Quaternion.identity, hullHp = 1000 } };
            var local = new LocalCombat(null, root.transform.position, range, vehicle: vehicle);
            var ops = local.ops;
            ops.Reset();
            local.ToggleTrainer(root.transform.position, Quaternion.identity);
            ops.beacon.y = targetHeight;
            ops.beacon.z = distance;
            local.trainer.position = ops.beacon;
            var cell = ops.Station;
            OrdnanceFlight last = null;
            Vector3 priorVelocity = default;
            int request = -1;
            for (int tick = 0; tick < 1600; tick++)
            {
                if (tick >= 100 && request < 0) ops.Request(true, false, false, log != null);
                view[0].velocity = Vector3.forward * shipSpeed;
                root.transform.position = view[0].position += view[0].velocity * FireRange.Dt;
                // Start crossing after release so the initial cue is stationary.
                if (last != null) ops.beacon.x += drift * FireRange.Dt;
                local.trainer.position = ops.beacon;
                local.Tick(view, tick);
                range.Step(true);
                if (cell.Opening && request < 0) request = tick;
                if (request < 0) continue;
                int age = tick - request;
                if (age < cell.doorTicks && range.ActiveOrdnanceCount != 0)
                    throw new System.Exception("Early cell release");
                if (age < cell.doorTicks) continue;
                var flight = ops.Flights[0];
                var sample = flight ?? last;
                if (log != null && sample != null)
                {
                    var p = sample.Position;
                    var v = sample.Velocity;
                    if (sample.Exhaust != (sample.Age >= 150) ||
                        sample.Age > 150 && !sample.guide.Tracking ||
                        sample.Age >= 149 && sample.Age <= 151 && (v - priorVelocity).magnitude > 2.2f)
                        throw new System.Exception("Bad ignition or tracking at " + sample.Age);
                    if (distance == 5000 && sample.Age >= 500 && Mathf.Abs(v.magnitude - 700) > .1f)
                        throw new System.Exception("Cruise speed mismatch " + v.magnitude);
                    priorVelocity = v;
                    log.WriteLine(System.FormattableString.Invariant($"{distance},{targetHeight},{shipSpeed},{drift},{sample.Age},{p.x},{p.y},{p.z},{v.x},{v.y},{v.z},{sample.target.signature.forward.y},{sample.Exhaust},{sample.guide.Tracking},{sample.guide.Lost},{sample.Active},{ops.trainer.hp},{ops.beacon.x}"));
                }
                if (flight == null || !flight.Active)
                {
                    Debug.Log($"[Deck] end {targetHeight} {last?.Position} {last?.guide.Tracking} outcome {range.frame.guns[0].result}");
                    if (log == null && age < cell.doorTicks + 80) throw new System.Exception("Deck clearance failed at " + age);
                    break;
                }
                last = flight;
                if (age == cell.doorTicks || flight.Age % 50 == 0 || Mathf.Abs(flight.Position.z - 1500) < 30)
                    Debug.Log($"[Deck] elapsed {age}, door {cell.Door(tick)}, flight {flight.Age}, p {flight.Position}");
                if (age == cell.doorTicks && (cell.Door(tick) < 1 || flight.Age != 1))
                    throw new System.Exception("Bad opening time");
            }
            if (request < 0) throw new System.Exception("No launch request accepted " + ops.Status());
            Debug.Log("[Deck] completed, trainer remaining " + ops.trainer.hp);
            if (ops.trainer.hp >= VehicleRegistry.Trainer.target.modules[0].hp)
                throw new System.Exception("Trainer received no impact");
            if (last != null && last.shape) Object.DestroyImmediate(last.shape.gameObject);
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(local.trainer.gameObject);
        }

        // Reproduce missing local operations and stock exhaustion without a rendered player.
        public static void DiagnoseSupply()
        {
            var rules = new SkirmishRules { allies = 0, opponents = 1, gap = 2 };
            rules.red.hull = 30000;
            var battle = new FjordDuel(null, rules, 851);
            var range = new FireRange(Physics.defaultPhysicsScene, null, null) { RecordTraces = false, Rules = rules };
            var local = new LocalCombat(null, battle.spawn[0], range, battle);
            var ops = battle.operations;
            var view = new FlightState[2];
            for (int i = 0; i < 2; i++)
                view[i] = new FlightState
                {
                    position = battle.spawn[i],
                    rotation = Quaternion.identity,
                    hullHp = rules.Fleet(i).hull
                };
            ops.Observe(view, 0);
            battle.detection.Step(0);
            battle.detection.Step(100);
            battle.control[0].Lock(battle.Contact(1));
            ops.Request(true, true, false, false);
            int delay = ops.Station.doorTicks;
            for (int i = 0; i <= delay; i++)
            {
                local.Tick(view, 100 + i);
                range.Step(true);
                if (i < delay && range.ActiveOrdnanceCount != 0)
                    throw new System.Exception("Early launch through closed lid");
            }
            if (range.ActiveOrdnanceCount != 1 || ops.Charges(0) != 15 || !ops.Power(0).Radar)
                throw new System.Exception("Missing headless combat");
            Debug.Log("[AF CHECK] Local launch, flare and radar without HUD");
            var pilot = battle.pilots[1];
            while (range.Stock(1).Take(GunSet.Current.Main)) { }
            pilot.UpdateService(view[1], battle, 100);
            pilot.UpdateService(view[1], battle, 2599);
            if (ops.MainFraction(1) > 0) throw new System.Exception("Early rearm");
            pilot.UpdateService(view[1], battle, 2600);
            if (ops.MainFraction(1) != 1) throw new System.Exception("AI rearm failed");
            Debug.Log("[AF CHECK] AI service at spawn after 2500 ticks");
            for (int i = 0; i < 2; i++)
            {
                while (range.Stock(i).Take(GunSet.Current.Main)) { }
                foreach (var cell in ops.Loadout(i))
                {
                    cell.Release();
                    while (cell.ReloadTicks > 0) cell.Tick();
                    cell.Release();
                }
            }
            view[1].hullHp = 15000;
            battle.Resolve(view, range.frame, 2650);
            if (battle.Result != null) throw new System.Exception("Active weapon ignored");
            var shot = ops.Flights[0];
            range.Cancel(shot);
            Object.DestroyImmediate(shot.shape.gameObject);
            battle.Resolve(view, range.frame, 2700);
            if (battle.Result != "VICTORY") throw new System.Exception("Fleet fraction scoring");
            Debug.Log("[AF CHECK] Exhaustion waited for ordnance and compared 9000/9000 vs 15000/30000");
        }
    }
}
#endif
