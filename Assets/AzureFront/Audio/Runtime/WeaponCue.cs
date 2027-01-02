using System;
using UnityEngine;

namespace AzureFront.Audio
{
    public enum FireMode { Shot, Burst }
    public enum LayerRole { Main, Mechanism, Reflections, Attack, Body, Drive, Brake, Tail }

    [Serializable]
    public struct CueLayer
    {
        public LayerRole role;
        public AudioClip clip;
        [Range(0, 1)] public float gain;
        public bool Loop => role == LayerRole.Body || role == LayerRole.Drive;
    }

    // One profile per weapon sound. Resolve layer references before the match.
    [CreateAssetMenu(menuName = "Azure Front/Audio/Weapon cue")]
    public sealed class WeaponCue : ScriptableObject
    {
        public string eventId;
        public FireMode mode;
        public CueLayer[] layers = Array.Empty<CueLayer>();
    }
}
