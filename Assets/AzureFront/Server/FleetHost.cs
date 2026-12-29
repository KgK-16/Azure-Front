using System;
using AzureFront.Match;
using AzureFront.Network;
using AzureFront.Flight;
using AzureFront.Combat;

namespace AzureFront.Server
{
    internal sealed class FleetHost : IDisposable
    {
        readonly LocalLink[] links = new LocalLink[5];
        readonly FjordDuel battle;
        int previous = -1, heartbeat;
        public FleetHost(FjordDuel duel, string scene, SpearSetup setup)
        {
            battle = duel;
            try
            {
                for (int seat = 1; seat < links.Length; seat++)
                    links[seat] = new LocalLink(false, scene, HostSession.Rules(setup), new FleetCodec(seat, duel.Count, duel));
            }
            catch { Dispose(); throw; }
        }

        public void Read(BattleWorld world)
        {
            var frame = world.Snapshot;
            var combat = frame.combat;
            for (int i = 1; i < links.Length; i++)
            {
                bool occupied = world.occupied[i];
                var old = world.seats[i];
                links[i].Poll(ref world.seats[i], frame.bodies, ref combat);
                world.occupied[i] = links[i].Connected;
                if (!occupied || !world.occupied[i] || battle.Result != null) continue;
                var next = world.seats[i];
                battle.operations.Crew(i, frame.bodies[i], world.Tick, next.failures != old.failures, next.reset != old.reset);
            }
        }

        public void Send(in BattleSnapshot frame)
        {
            bool repeat = frame.tick == previous;
            if (repeat && ++heartbeat % 10 != 0) return;
            previous = frame.tick;
            for (int i = 1; i < links.Length; i++) links[i]?.SendState(frame, repeat);
        }

        public void Dispose()
        {
            foreach (var link in links) link?.Dispose();
        }
    }
}
