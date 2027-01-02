using AzureFront.Flight;
using AzureFront.Combat;
using UnityEngine;
using AzureFront.Match;
using AzureFront.Network;

namespace AzureFront.Server
{
    internal sealed class HostSession
    {
        readonly BattleWorld world;
        readonly LocalLink link;
        readonly FleetHost fleet;
        readonly PilotCommand[] commands = new PilotCommand[2];
        internal HostSession(BattleWorld world, LocalLink link, FleetHost fleet = null)
        {
            this.world = world;
            this.link = link;
            this.fleet = fleet;
            link?.Replay.Track(world.weapons);
        }

        internal static string Rules(SpearSetup setup)
        {
            string rules = JsonUtility.ToJson(setup) + JsonUtility.ToJson(BattleTuning.Current) + JsonUtility.ToJson(Physics.gravity) +
                SimulationTime.Step.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + Battery.Reload + WeaponRegistry.Manifest + JsonUtility.ToJson(GunSet.Current) + JsonUtility.ToJson(VehicleRegistry.Default(false));
            for (int i = 0; i < Armament.Count; i++)
            {
                ref readonly var ammo = ref Ammunition.For((Round)i);
                rules += System.FormattableString.Invariant($"|{ammo.damage}/{ammo.penetration}/{ammo.speed}/{ammo.lifeTicks}/{ammo.drag}/{ammo.blastRadius}/{ammo.gravity}");
            }
            return rules;
        }

        internal BattleSnapshot Step(PilotCommand pilot)
        {
            var before = world.Snapshot;
            var combat = before.combat;
            link?.Poll(ref commands[1], before.bodies, ref combat);
            commands[0] = pilot;
            world.weapons.BeginStep();
            fleet?.Read(world);
            world.Step(commands);
            var snapshot = world.Snapshot;
            link?.SendState(snapshot);
            fleet?.Send(snapshot);
            return snapshot;
        }
    }
}
