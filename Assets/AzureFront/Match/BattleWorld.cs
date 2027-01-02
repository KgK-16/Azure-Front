using System;
using AzureFront.Combat;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Match
{
    internal readonly struct BattleSnapshot
    {
        public readonly int tick;
        public readonly FlightState[] bodies;
        public readonly CombatFrame combat;
        public BattleSnapshot(int tick, FlightState[] bodies, CombatFrame combat)
        { this.tick = tick; this.bodies = bodies; this.combat = combat; }
    }

    // The local player and the authoritative server share this order.
    // Unity integrates rigidbodies after Step. See Docs/Decisions/Architecture.md.
    internal sealed class BattleWorld
    {
        internal readonly SpearFlight[] ships;
        internal LocalCombat Operations => local;
        readonly OpenWaterContacts contacts;
        readonly FlightState[] view;
        readonly FjordDuel duel;
        readonly LocalCombat local;
        internal readonly FireRange weapons;
        internal readonly PilotCommand[] seats = new PilotCommand[5];
        internal readonly bool[] occupied = new bool[5];
        internal UnitStore Units => weapons.units;
        internal int Tick => weapons.StepIndex;
        internal BattleSnapshot Snapshot => new(Tick, view, weapons.frame);

        internal BattleWorld(SpearFlight[] ships, FlightState[] view, FireRange weapons, LocalCombat local)
        {
            this.ships = ships; this.view = view; this.weapons = weapons; this.local = local;
            duel = local?.duel;
            if (weapons.Detached) contacts = new OpenWaterContacts(ships);
        }

        // Requires loaded profiles and ballistic tables, but no scene objects or PhysicsScene.
        internal static BattleWorld OpenWater(FjordDuel duel, SpearSetup blue, SpearSetup red)
        {
            if (!duel.rules.Map.Ocean) throw new ArgumentException("Expected open water");
            var ships = new SpearFlight[duel.Count];
            var view = new FlightState[duel.Count];
            for (int i = 0; i < ships.Length; i++)
            {
                var profile = i < duel.Side ? blue : red;
                var fleet = duel.rules.Fleet(i);
                ships[i] = new SpearFlight(duel.spawn[i], profile, duel.bearing + 180 * duel.Team(i),
                    profile.Definition(fleet.armor, fleet.signature * .01f));
                view[i] = ships[i].Read();
            }
            var weapons = new FireRange(default, ships, blue) { Rules = duel.rules };
            weapons.BindFree();
            return new BattleWorld(ships, view, weapons, new LocalCombat(null, duel.spawn[0], weapons, duel));
        }

        public void Step(ReadOnlySpan<PilotCommand> commands)
        {
            int tick = Tick;
            if (duel?.Result != null) return;
            weapons.BeginStep();
            if (duel != null)
            {
                duel.operations.manual = occupied;
                duel.BeforeStep(ships, view, tick);
            }
            else for (int i = 0; i < ships.Length; i++) view[i] = ships[i].Read();
            local?.Tick(view, tick);
            for (int i = 0; i < ships.Length; i++)
            {
                var command = duel != null && i > 0 ? duel.commands[i] : commands[i];
                bool human = i > 0 && i < occupied.Length && occupied[i];
                if (human)
                {
                    command = seats[i];
                    command.failures = command.reset = 0;
                    if (!float.IsFinite(command.sight.sqrMagnitude)) command.sight = Vector3.zero;
                }
                else if (duel != null) command.freeLook = true;
                var ship = ships[i];
                ship.Step(command, SimulationTime.Step);
                view[i] = ship.Read();
                if (duel != null && !human)
                {
                    bool he = i == 0 ? command.highExplosive :
                        weapons.Stock(i)[GunSet.Current.Alternate] > 0 && (weapons.Stock(i)[GunSet.Current.Main] == 0 ||
                        (i < duel.Side ? duel.rules.red : duel.rules.blue).armor < 4);
                    weapons.Automatic(i, ship, duel.control[i], he);
                }
                else weapons.Fire(i, command, view[i]);
            }
            weapons.Step(syncScene: !weapons.Detached);
            contacts?.Advance();
            for (int i = 0; i < ships.Length; i++) view[i] = ships[i].SampledState;
            duel?.Resolve(view, weapons.frame, tick);
            if (duel?.Result == null) return;
            weapons.frame.traces.Clear();
            foreach (var ship in ships) if (ship.body) ship.body.isKinematic = true;
        }
    }
}
