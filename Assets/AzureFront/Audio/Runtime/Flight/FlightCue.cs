using System;
using UnityEngine;

namespace AzureFront.Audio.Flight
{
    // The presentation layer translates its canonical type IDs once per spawn.
    public enum FlightKind { None, Jet, Ship, Missile }

    [Serializable]
    public struct FlightPass
    {
        public AudioClip clip;
        public float anchorSeconds;
        public bool rightToLeft;
    }

    [CreateAssetMenu(menuName = "Azure Front/Audio/Flight cue")]
    public sealed class FlightCue : ScriptableObject
    {
        public string profileId;
        public FlightKind kind;
        public AudioClip start, loop, stop;
        public float riseFromSeconds, riseToSeconds, releaseSeconds;
        public FlightPass[] passes = Array.Empty<FlightPass>();

        // For each instance, pick one matching cue from the existing match bank.
        public static string ProfileIdFor(FlightKind kind)
        {
            switch (kind)
            {
                case FlightKind.Jet: return "flight.jet";
                case FlightKind.Ship: return "flight.ship";
                case FlightKind.Missile: return "flight.missile";
                default: return null;
            }
        }
    }
}
