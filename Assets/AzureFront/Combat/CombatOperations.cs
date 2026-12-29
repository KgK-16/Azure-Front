using System;
using AzureFront.Flight;
using AzureFront.Sensors;
using UnityEngine;

namespace AzureFront.Combat
{
    // One world, one set of sensor identities. No projectile slots for gun rounds.
    internal sealed class CombatOperations
    {
        internal readonly DetectionManager radar;
        readonly FireRange world;
        readonly int carriers, first;
        readonly float[] ranges;
        readonly PowerBus[] buses;
        readonly Hardpoint[][] racks;
        readonly FlightSystems plane;
        readonly Flare[] flares;
        internal Flare[] Flares => flares;
        readonly int[] charges, cooldown, runs;
        readonly OrdnanceFlight[] active;
        readonly Func<int, Collider> volume;
        internal Action<int, Vector3, bool> showFlare;
        internal OrdnanceFlight[] Flights => active;
        internal int Charges(int id) => charges[id];
        internal ReadOnlySpan<Hardpoint> Loadout(int id) => racks[id];
        internal bool Loaded(int index) => racks[0][index].Loaded;
        internal readonly Vitality trainer = new(), airframe;
        internal Vector3 beacon, planeCenter;
        internal Match.RangeTarget[] groundTargets;
        int rangeSelection;
        internal void CycleGround()
        {
            if (groundTargets != null) rangeSelection = (rangeSelection + 1) % (groundTargets.Length + 1);
        }
        internal bool[] manual;
        internal void Crew(int id, FlightState state, int tick, bool decoy, bool launch)
        {
            if (state.hullHp <= 0) return;
            if (decoy) Decoy(id);
            if (!launch) return;
            Track target = null;
            float best = float.MaxValue;
            for (int i = 0; i < carriers; i++)
            {
                if (radar.units[i].team == radar.units[id].team) continue;
                var t = radar.Contact(radar.units[id].team, i);
                float distance = (t.Position - state.position).sqrMagnitude;
                if (t.CanShoot && t.IsAlive && distance < best)
                { target = t; best = distance; }
            }
            if (target == null) return;
            foreach (var cell in racks[id])
                if (Release(id, cell, state, target, tick)) break;
        }
        internal int selected;
        internal int LastThreat = -1;
        internal bool CanService;
        internal string notice = "";
        int until;
        readonly int[] sequence, assigned;
        readonly Track[] threats;
        readonly int[] activeSlots, nextCarrier;
        int flightCount;
        readonly System.Collections.Generic.Dictionary<Vector2Int, int> carrierCells = new();
        const int ThreatRadius = 3000;
        static Vector2Int Cell(Vector3 point) => new(Mathf.FloorToInt(point.x / ThreatRadius), Mathf.FloorToInt(point.z / ThreatRadius));
        readonly float[] distances;
        bool launch, flare, incoming, salvo;
        internal PowerBus Power(int id) => buses[id];

        // EW equipment can supply passive attenuation and an allied coverage volume.
        internal void SetCountermeasures(int id, float signatureFactor, float radius, float coverageFactor)
        {
            ref var u = ref radar.units[id];
            u.ecm = Mathf.Clamp01(signatureFactor);
            u.jammerRadius = Mathf.Max(0, radius);
            u.jammerFactor = Mathf.Clamp01(coverageFactor);
        }
        internal bool Sandbox => first == 2 && carriers == 1;
        internal bool Training => trainer.hp > 0;
        internal Hardpoint Station => racks[0][selected];
        internal int Stock(Round type) => world.Stock(0)[type];

        public CombatOperations(FireRange world, DetectionManager radar, int carriers,
            Func<int, Collider> volume, Action<int, Vector3, bool> showFlare, FlightSystems plane = null, int reserved = 0)
        {
            this.world = world; this.radar = radar; this.volume = volume; this.showFlare = showFlare;
            this.carriers = carriers; this.plane = plane;
            first = carriers == 1 ? 2 : carriers;
            active = new OrdnanceFlight[radar.units.Length - first - reserved];
            buses = new PowerBus[first]; ranges = new float[first];
            assigned = new int[radar.units.Length];
            threats = new Track[carriers];
            nextCarrier = new int[carriers];
            activeSlots = new int[active.Length];
            for (int i = 0; i < activeSlots.Length; i++) activeSlots[i] = i;
            distances = new float[carriers];
            sequence = new int[first]; charges = new int[first]; cooldown = new int[first]; runs = new int[first];
            racks = new Hardpoint[first][];
            flares = new Flare[first * 8];
            for (int i = 0; i < flares.Length; i++) flares[i] = new Flare();
            for (int i = 0; i < first; i++)
            {
                buses[i] = new PowerBus();
                ranges[i] = radar.sensors[i].radar;
                charges[i] = 16;
                if (i == 0 && plane != null) racks[i] = plane.racks;
                else
                {
                    racks[i] = new Hardpoint[16];
                    for (int j = 0; j < 16; j++)
                        racks[i][j] = new Hardpoint(new Vector3((j % 4 - 1.5f) * 2, 6.6f, -14 - 3 * (j / 4)),
                            MountType.Silo, (Round)((int)Round.Heat + j % 5), Round.Heat, Round.Active,
                            Round.SemiActive, Round.Emitter, Round.Camera);
                }
            }
            airframe = new Vitality(plane?.unit);
            airframe.hp = 500; airframe.owner = 0; trainer.owner = 1;
        }

        public void Reset()
        {
            foreach (var f in active) if (f != null) { world.Cancel(f); if (f.shape) f.shape.gameObject.SetActive(false); }
            Array.Clear(active, 0, active.Length);
            flightCount = 0;
            for (int i = 0; i < flares.Length; i++) { flares[i].heat = 0; showFlare?.Invoke(i, default, false); }
            for (int i = 0; i < first; i++) { buses[i] = new PowerBus(); cooldown[i] = 0; charges[i] = 16; }
            if (plane == null) foreach (var h in racks[0]) h.Service(h.Load);
            trainer.hp = 0; airframe.hp = 500; selected = 0;
            for (int j = first; j < radar.units.Length; j++) radar.units[j].alive = false;
            launch = flare = incoming = CanService = false;
            if (groundTargets != null) foreach (var target in groundTargets) target.Reset(world.StepIndex);
            Array.Clear(assigned, 0, assigned.Length);
            Array.Clear(threats, 0, threats.Length);
            LastThreat = -1; until = 0;
        }

        void Report(string message) { notice = message; until = world.StepIndex + 125; }
        public void SelectNext() => selected = (selected + 1) % racks[0].Length;
        public void ToggleRadar() => buses[0].requested = !buses[0].requested;
        public void Request(bool fire, bool decoy, bool test, bool all)
        { salvo |= fire && all; launch |= fire; flare |= decoy; incoming |= test && Sandbox; }

        public void Service(bool change)
        {
            if (!CanService) { Report("LAND AT SERVICE AREA"); return; }
            var h = Station;
            if (change)
            {
                Round next = h.Load;
                do next = next == Round.Bomb ? Round.Heat : (Round)((int)next + 1); while (!h.Allows(next));
                h.Service(next);
            }
            Rearm(0);
            Report("REARMED");
        }

        internal void Rearm(int id)
        {
            if (id == 0 && plane != null) plane.Restock();
            else foreach (var cell in racks[id]) cell.Service(cell.Load);
            charges[id] = 16;
            world.Stock(id).Fill();
            world.frame.events.Add(BattleEventKind.Rearmed, id, radar.units[id].position);
        }

        internal float MainFraction(int id) =>
            world.Stock(id)[Round.AP203] / (float)Armament.Get(Round.AP203).capacity;

        internal bool InFlight => world.ActiveShellCount > 0 || world.ActiveOrdnanceCount > 0;

        internal bool CanHurtShips(int id, int armour)
        {
            var stock = world.Stock(id);
            for (Round round = Round.AP203; round <= Round.APDS20; round++)
                if (stock[round] > 0 && Ammunition.For(round).penetration >= armour) return true;
            foreach (var cell in racks[id])
                if ((cell.Loaded || cell.Reserve > 0 || cell.ReloadTicks > 0) &&
                    Armament.Get(cell.Load).Payload.penetration >= armour) return true;
            return false;
        }

        // Called before the existing staggered scans. Preserve the fleet's configured ranges.
        internal void Observe(FlightState[] states, int tick)
        {
            if (Sandbox && runs[0] != states[0].run) { runs[0] = states[0].run; Reset(); }
            for (int i = 0; i < first; i++)
            {
                ref var u = ref radar.units[i];
                if (Sandbox && i == 1)
                {
                    u.position = beacon; u.alive = Training; u.forward = Vector3.back;
                    u.velocity = Vector3.zero;
                }
                else
                {
                    var s = states[i];
                    u.position = s.position; u.velocity = s.velocity; u.forward = s.rotation * Vector3.forward;
                    u.alive = s.hullHp > 0;
                }
                if (cooldown[i] > 0) cooldown[i]--;
                var bus = buses[i];
                bus.Tick(u.alive && ranges[i] > 0);
                u.radiating = bus.Radar;
                radar.sensors[i].radar = bus.Radar ? ranges[i] : 0;
                u.heat = i >= carriers ? 1 : plane != null ? (plane.off ? .25f : plane.burner ? 1.6f : 1)
                    : .8f + states[i].throttle * .4f;
                u.stores = 0;
                float change = 0;
                foreach (var h in racks[i])
                {
                    h.Tick();
                    u.stores += h.Signature;
                    if (h.mount == MountType.Silo) change += h.Mass - 85;
                }
                if (plane == null && i < carriers) world.CellLoad(i, change);
            }
            for (int p = 0; p < flightCount; p++)
            {
                int j = activeSlots[p];
                var f = active[j];
                if (f == null) continue;
                if (f.guide.Decoyed && f.owner != 0 && f.guide.Target == 0 && !f.reported)
                {
                    Report("IR DIVERTED");
                    f.reported = true;
                }
                if (!f.Active)
                {
                    if (f.shape) f.shape.gameObject.SetActive(false);
                    active[j] = null;
                    activeSlots[p--] = activeSlots[--flightCount];
                    activeSlots[flightCount] = j;
                    radar.units[first + j].alive = false;
                }
                else radar.units[first + j] = f.target.signature;
            }
            for (int i = 0; i < flares.Length; i++)
            {
                var decoy = flares[i];
                if (decoy.heat <= 0) continue;
                decoy.Step();
                showFlare?.Invoke(i, decoy.point.position, decoy.heat > 0);
            }
        }

        internal int Assigned(int slot) => assigned[slot];

        // One active-slot walk after detection. Match the closest visible threat of each carrier.
        internal void UpdateContacts()
        {
            Array.Clear(assigned, 0, assigned.Length);
            Array.Clear(threats, 0, threats.Length);
            if (flightCount == 0) return;
            Array.Fill(distances, (float)ThreatRadius * ThreatRadius);
            carrierCells.Clear();
            for (int id = 0; id < carriers; id++)
            {
                ref var own = ref radar.units[id];
                if (!own.alive) continue;
                var cell = Cell(own.position);
                nextCarrier[id] = carrierCells.TryGetValue(cell, out int head) ? head : -1;
                carrierCells[cell] = id;
            }
            for (int p = 0; p < flightCount; p++)
            {
                int i = activeSlots[p];
                var f = active[i];
                if (f == null || !f.Active) continue;
                if (!f.guide.Lost && !f.guide.Decoyed && f.guide.Target >= 0) assigned[f.guide.Target]++;
                int team = 1 - f.target.signature.team;
                var track = radar.Contact(team, first + i);
                if (!track.IsDetected || !track.IsAlive) continue;
                int closest = -1, second = -1;
                float near = ThreatRadius * ThreatRadius, next = near;
                var center = Cell(track.Position);
                for (int z = center.y - 1; z <= center.y + 1; z++)
                    for (int x = center.x - 1; x <= center.x + 1; x++)
                    {
                        if (!carrierCells.TryGetValue(new Vector2Int(x, z), out int head)) continue;
                        for (int id = head; id >= 0; id = nextCarrier[id])
                        {
                            ref var own = ref radar.units[id];
                            if (own.team != team || (manual != null && id < manual.Length && manual[id])) continue;
                            float sq = (track.Position - own.position).sqrMagnitude;
                            if (sq >= distances[id]) continue;
                            if (sq < near) { second = closest; next = near; closest = id; near = sq; }
                            else if (sq < next) { second = id; next = sq; }
                        }
                    }
                if (closest >= 0) { threats[closest] = track; distances[closest] = near; }
                if (second >= 0) { threats[second] = track; distances[second] = next; }
            }
        }

        bool Eligible(int id, StoreSpec spec, Track target)
        {
            if (spec.seeker == Seeker.None) return true;
            if (target == null || !target.IsAlive || !target.CanShoot || target.Slot == id) return false;
            ref var u = ref radar.units[target.Slot];
            if (u.team == radar.units[id].team || !u.alive) return false;
            float sq = (target.Position - radar.units[id].position).sqrMagnitude;
            if (sq > spec.range * spec.range || sq < 80 * 80) return false;
            return spec.seeker switch
            {
                Seeker.SAR => radar.Paints(id, target.Slot),
                Seeker.AAR => u.radiating,
                Seeker.IR => u.heat > 0,
                Seeker.Optical => u.Optical > 0,
                _ => true
            };
        }

        bool Release(int id, Hardpoint h, FlightState state, Track t, int tick, bool test = false)
        {
            if (!test && (!h.Loaded || cooldown[id] > 0 || !Eligible(id, h.Spec, t))) return false;
            if (flightCount == activeSlots.Length) return false;
            int slot = activeSlots[flightCount];
            var spec = h.Spec;
            var shape = world.Detached ? null : volume(slot);
            Vector3 axis = state.rotation * Vector3.forward;
            Vector3 origin = state.position + state.rotation * (h.position - (id == 0 ? planeCenter : Vector3.zero));
            if (h.mount == MountType.Silo)
            {
                axis = Vector3.up;
                if (test) { origin = state.position; axis = (t.Position - origin).normalized; }
            }
            if (shape) shape.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(axis,
                Mathf.Abs(axis.y) > .99f ? Vector3.forward : Vector3.up));
            if (shape) shape.gameObject.SetActive(true);
            if (spec.seeker == Seeker.None) t = null;
            var payload = Armament.Get(h.Load).Payload;
            var shot = world.Detached ? world.LaunchFree(id, state, origin, axis, spec.flight, payload, spec.hp, h.Load) :
                world.LaunchOrdnance(id, state, shape, spec.flight, payload, spec.hp, load: h.Load);
            shot.guide = new Guidance(spec, id, t, radar, flares, world.Terrain);
            shot.target.signature.team = radar.units[id].team;
            shot.target.signature.radiating = spec.seeker == Seeker.AR;
            shot.target.signature.baseline = spec.signature;
            shot.target.signature.heat = spec.flight.motorTicks > 0 ? 1 : .12f;
            active[slot] = shot;
            flightCount++;
            if (shot.guide.Target >= 0) assigned[shot.guide.Target]++;
            radar.BeginFlight(first + slot, tick + 1);
            if (!test)
            {
                if (plane != null && id == 0) plane.Drop(Array.IndexOf(racks[0], h));
                else h.Release();
                cooldown[id] = id == 0 ? 12 : 350;
            }
            return true;
        }

        void Decoy(int id)
        {
            if (charges[id] <= 0) return;
            int n = 8 * id + sequence[id]++ % 8;
            var f = flares[n];
            ref var u = ref radar.units[id];
            charges[id]--;
            f.serial++; f.owner = id; f.heat = 3;
            f.point.position = u.position - u.forward * 7;
            var lateral = Vector3.Cross(Vector3.up, u.forward).normalized;
            f.point.velocity = u.velocity - u.forward * 25 + Vector3.down * 18 + lateral * (n % 2 == 0 ? 55 : -55);
            world.frame.events.Add(BattleEventKind.Flare, id, f.point.position);
            showFlare?.Invoke(n, f.point.position, true);
        }

        internal Track Threat(int id)
        {
            var threat = threats[id];
            return threat != null && active[threat.Slot - first]?.Active == true ? threat : null;
        }

        public void Act(FlightState[] states, WeaponControlSystem[] control, int tick)
        {
            var threat = Threat(0);
            LastThreat = threat?.Slot ?? -1;
            if (states[0].hullHp > 0)
            {
                if (flare) Decoy(0);
                if (incoming && Training)
                {
                    var t = radar.Contact(1, 0);
                    if (!t.IsDetected || !Release(1, racks[1][0], new FlightState { position = beacon, rotation = Quaternion.identity }, t, tick, true))
                        Report("WAIT FOR TRAINER PING");
                    else Report("INBOUND IR");
                }
                if (launch)
                {
                    var t = Sandbox ? radar.Contact(0, rangeSelection == 0 ? 1 : groundTargets[rangeSelection - 1].slot) : control[0].Top as Track;
                    if (salvo && control != null)
                    {
                        int fired = 0;
                        if (cooldown[0] == 0)
                            for (int j = 0; j < control[0].Count; j++)
                            {
                                if (control[0].Recent(j) is not Track designated) continue;
                                for (int n = 0; n < racks[0].Length; n++)
                                {
                                    var cell = racks[0][(selected + n) % racks[0].Length];
                                    if (!cell.Loaded || !Eligible(0, cell.Spec, designated)) continue;
                                    cooldown[0] = 0;
                                    if (Release(0, cell, states[0], designated, tick)) fired++;
                                    break;
                                }
                            }
                        Report($"SALVO {fired}");
                    }
                    else if (!Station.Loaded) Report(Station.ReloadTicks > 0 ? "RELOADING" : "EMPTY");
                    else if (Release(0, Station, states[0], t, tick))
                    {
                        Report("RELEASED");
                        for (int j = 0; j < racks[0].Length; j++) { SelectNext(); if (Station.Loaded) break; }
                    }
                    else Report("CHECK TRACK / RANGE / SENSOR");
                }
            }
            flare = launch = incoming = salvo = false;
            if (Sandbox) return;
            for (int id = 1; id < carriers; id++)
            {
                if (!radar.units[id].alive || (manual != null && id < manual.Length && manual[id])) continue;
                var intercept = Threat(id);
                var group = control[id].Groups[1];
                if (intercept == null && group.Target is Track old && old.Slot >= first) group.Assign(null);
                if (intercept != null)
                {
                    if (group.Target != intercept) group.Assign(intercept);
                    group.IsFiringEnabled = true;
                    var approach = intercept.Position - states[id].position;
                    float closing = Vector3.Dot(states[id].velocity - intercept.Velocity, approach.normalized);
                    if (active[intercept.Slot - first].guide.spec.seeker == Seeker.IR && closing > 0 &&
                       approach.magnitude < 4 * closing && (tick + id * 11) % 75 == 0) Decoy(id);
                }
                if (cooldown[id] > 0 || tick % 25 != id % 25) continue;
                var main = control[id].Groups[0];
                if (!main.Authorized || main.Target is not Track t || Assigned(t.Slot) >= 2) continue;
                foreach (var cell in racks[id])
                    if (Release(id, cell, states[id], t, tick)) break;
            }
        }

        public string Status()
        {
            var h = Station;
            string state = h.Loaded ? "RDY" : h.ReloadTicks > 0 ? $"{h.ReloadTicks / 50f:F1}s" : "EMPTY";
            var b = buses[0];
            string name = h.Spec.seeker == Seeker.None ? "BOMB" : h.Spec.path == PathMode.Glide ? "GLIDE" : h.Spec.seeker.ToString();
            string text = $"{selected + 1:00}  {name}  {state}   FLR {charges[0]}   RDR {(b.Radar ? "ON" : "OFF")}  {b.Charge:F0}%";
            if (LastThreat >= 0) text += "   INBOUND";
            if (h.Reserve > 0) text += "   +1";
            if (plane != null) text += $"   HP {airframe.hp}";
            if (groundTargets != null)
            {
                if (rangeSelection == 0) text += "   G DRONE";
                else
                {
                    var ground = groundTargets[rangeSelection - 1];
                    text += $"   G {ground.state.definition.kind} {ground.state.Health(0)} HP";
                }
            }
            if (CanService) text += "   BASE";
            if (world.StepIndex < until) text += "   " + notice;
            else if (Sandbox && Training) text += $"   {(radar.Contact(0, 1).IsDetected ? "LOCK" : "SCAN")} {trainer.hp}";

            return text;
        }
    }
}
