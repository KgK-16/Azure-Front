using AzureFront.Combat;
using AzureFront.Flight;
using AzureFront.Match;
using AzureFront.Network;
using AzureFront.Server;

namespace AzureFront.Lab
{
    internal interface ISession
    {
        void Start();
        void Input();
        void Step();
        void Present();
    }

    internal sealed class FighterSession : ISession
    {
        readonly FighterLab lab;
        readonly Shapes art;
        readonly FjordMap map;
        readonly SunriseOcean ocean;
        readonly bool recon;
        public FighterSession(FighterLab lab, Shapes art, FjordMap map, SunriseOcean ocean, bool recon)
        { this.lab = lab; this.art = art; this.map = map; this.ocean = ocean; this.recon = recon; }
        public void Start() => lab.Initialize(art, map, ocean, recon);
        public void Input() => lab.ReadInput();
        public void Step() => lab.Step();
        public void Present() => lab.Present();
    }

    public sealed partial class FlightLab
    {
        abstract class ShipSession : ISession
        {
            protected readonly FlightLab owner;
            readonly HostSession host;
            protected ShipSession(FlightLab owner, BattleWorld world, LocalLink link = null)
            {
                this.owner = owner;
                if (world != null) host = new HostSession(world, link, owner.fleetHost);
            }
            public virtual void Start() => owner.StartPresentation();
            public void Input() => owner.ReadInput();
            public void Step() => owner.Step(this);
            public void Present() => owner.Present();
            public virtual int Advance(PilotCommand input, FlightState[] view, ref CombatFrame frame)
            {
                var snapshot = host.Step(input);
                frame = snapshot.combat;
                return snapshot.tick;
            }
        }

        sealed class RangeSession : ShipSession
        {
            public RangeSession(FlightLab owner, BattleWorld world) : base(owner, world) { }
        }
        sealed class SkirmishSession : ShipSession
        {
            public SkirmishSession(FlightLab owner, BattleWorld world) : base(owner, world) { }
            public override void Start()
            {
                owner.pilot.freeLook = true;
                base.Start();
            }
        }
        sealed class NetSession : ShipSession
        {
            readonly LocalLink link;
            PilotCommand unused;
            public NetSession(FlightLab owner, BattleWorld world, LocalLink link) : base(owner, world, link)
            { this.link = link; }
            public override int Advance(PilotCommand input, FlightState[] view, ref CombatFrame frame)
            {
                if (!link.IsClient) return base.Advance(input, view, ref frame);
                link.Poll(ref unused, view, ref frame);
                if (!link.Connected) frame.traces.Clear();
                link.SendInput(input);
                return link.Connected ? link.SnapshotStep : -1;
            }
        }
    }
}
