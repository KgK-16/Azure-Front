using System.Collections;
using UnityEngine;

namespace AzureFront.Lab
{
    internal sealed partial class FlightDiagnostics
    {
        readonly FlightLab owner;
        FlightDiagnostics(FlightLab owner) { this.owner = owner; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            ProbeHooks.Range = actions => new LabProbe(actions);
            ProbeHooks.Lobby = MenuDiagnostics.CheckLobby;
            ProbeHooks.Performance = host => host.AddComponent<PerformanceProbe>();
            ProbeHooks.FighterActive = () => FighterProbe.Active;
            ProbeHooks.Scenario = (lab, name) => new FlightDiagnostics(lab).Open(name);
        }

        IEnumerator Open(string name)
        {
            if (name == "Fjord") owner.Measure = Measure;
            return name switch
            {
                "Fjord" => CheckFjord(),
                "Ocean" => CheckOcean(),
                "LobbyMatch" => CheckLobbyMatch(),
                "Duel" => CheckDuel(),
                _ => throw new System.ArgumentException(name)
            };
        }
    }
}
