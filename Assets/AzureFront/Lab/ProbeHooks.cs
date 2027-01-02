#if UNITY_EDITOR || AF_DIAGNOSTICS
using System;
using System.Collections;
using UnityEngine;
using AzureFront.Flight;
using AzureFront.Network;
using AzureFront.Combat;

namespace AzureFront.Lab
{
    internal interface IRangeProbe
    {
        bool HideHud { get; }
        void Update(ref PilotCommand input, FlightState[] view, int local, LocalLink link, ChaseCamera range,
            SpearModel model, Transform ship, float length, CombatFrame combat);
    }
    internal static class ProbeHooks
    {
        internal static Func<HudActions, IRangeProbe> Range;
        internal static Func<MainMenu, IEnumerator> Lobby;
        internal static Func<FlightLab, string, IEnumerator> Scenario;
        internal static Action<GameObject> Performance;
        internal static Func<bool> FighterActive;
    }
}
#endif
