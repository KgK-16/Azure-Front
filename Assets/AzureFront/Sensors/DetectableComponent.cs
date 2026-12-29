using UnityEngine;

namespace AzureFront.Sensors
{
    public enum ContactType { Spear, Seablade, Recon, Missile, Bomb }

    public struct DetectableComponent
    {
        public Vector3 position, velocity, forward;
        public int team;
        public bool alive;
        public bool radiating;
        public float heat, radius;
        public float baseline, stores, activity, visual, camouflage, emissions, ecm, jammerRadius, jammerFactor;
        public float Signature => Mathf.Max(0, baseline + stores + activity);
        public float Optical => Mathf.Max(0, visual * camouflage + emissions);

        public static DetectableComponent Create(ContactType type, int team) => new()
        {
            team = team,
            alive = true,
            radius = type == ContactType.Spear ? 16 : type == ContactType.Missile || type == ContactType.Bomb ? 1 : 5,
            camouflage = 1,
            ecm = 1,
            jammerFactor = 1,
            baseline = type switch
            {
                ContactType.Spear => 1,
                ContactType.Seablade => .8f,
                ContactType.Recon => .4f,
                ContactType.Missile => .1f,
                _ => .05f
            },
            visual = type switch
            {
                ContactType.Spear => 1,
                ContactType.Seablade => .5f,
                ContactType.Recon => .35f,
                _ => .1f
            }
        };
    }
}
