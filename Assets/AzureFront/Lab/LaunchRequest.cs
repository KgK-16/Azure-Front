using System;
using AzureFront.Match;
using UnityEngine;

namespace AzureFront.Lab
{
    internal enum Scenario { Menu, Range, Skirmish, Fighter, Network }

    internal sealed class LaunchRequest
    {
#if UNITY_EDITOR || AF_DIAGNOSTICS
        internal static bool FighterProbeActive => ProbeHooks.FighterActive?.Invoke() == true;
#else
        internal static bool FighterProbeActive => false;
#endif
        static LaunchRequest pending;
        static bool initialized;
        public readonly Scenario mode;
        public readonly bool recon, client, formationFlight;
        public readonly SkirmishRules rules;
        public readonly int? seed;
        public bool IsMenu => mode == Scenario.Menu;

        public LaunchRequest(Scenario mode, bool recon = false, bool client = false, SkirmishRules rules = null, int? seed = null, bool formationFlight = false)
        {
            this.formationFlight = formationFlight;
            this.mode = mode; this.recon = recon; this.client = client; this.rules = rules; this.seed = seed;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { initialized = false; pending = null; }
        public void Queue() => pending = this;
        public static LaunchRequest Take(string[] args, bool world, bool ocean, out string redirect)
        {
            redirect = null;
            if (pending != null)
            {
                var launch = pending;
                pending = null;
                return launch;
            }
            if (initialized) return new LaunchRequest(Scenario.Range);
            initialized = true;
            MainMenu.RestoreDisplay(args);
            bool Has(string key) => Array.IndexOf(args, key) >= 0;
            bool pair = Has("-afFighterHost") || Has("-afFighterClient");
            bool lab = !pair && (Has("-afLab") || Has("-afProbe") || Has("-afBench"));
            bool sea = pair || Has("-afDetached") || Has("-afOcean") || Has("-afOceanProbe");
            bool net = Has("-afHost") || Has("-afClient") || Has("-afSeat") || Has("-afReplay");
            bool duel = Has("-afDetached") || Has("-afDuel") || Has("-afDuelProbe") || Has("-afFleetHost") || Has("-afRecord");
            var mode = pair ? Scenario.Fighter : net ? Scenario.Network : duel && !lab ? Scenario.Skirmish :
                lab || sea || Application.isBatchMode || Has("-afFjordProbe") || Has("-afFjord") ? Scenario.Range : Scenario.Menu;
            int index = Array.IndexOf(args, "-afSeed");
            int? seed = index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out int value) ? value : null;
            var request = new LaunchRequest(mode, formationFlight: pair, recon: pair && Has("-afRecon"), client: pair ? Has("-afFighterClient") : Has("-afClient") || Has("-afSeat") || Has("-afReplay"),
                rules: mode == Scenario.Skirmish ? new SkirmishRules { arena = sea ? Arena.SunriseOcean : Arena.Fjord } : null, seed: seed);
            if (lab && world) redirect = "FlightLab";
            else if (!lab && (sea || request.IsMenu) && !ocean) redirect = SunriseOcean.SceneName;
            if (redirect != null) request.Queue();
            return request;
        }
    }
}
