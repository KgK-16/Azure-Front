using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Sensors
{
    public enum ContactType { Airship, Missile, Bomb }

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

        public static DetectableComponent Create(ContactType type, int team) =>
            type == ContactType.Airship ? Create(VehicleRegistry.Default(false), team) :
            new DetectableComponent { team = team, alive = true, radius = 1, camouflage = 1, ecm = 1,
                jammerFactor = 1, baseline = type == ContactType.Missile ? .1f : .05f, visual = .1f };

        public static DetectableComponent Create(VehicleSpec vehicle, int team) => new()
        {
            team = team, alive = true, radius = vehicle.Aircraft ? 5 : 16,
            camouflage = 1, ecm = 1, jammerFactor = 1,
            baseline = vehicle.signature, visual = vehicle.visual
        };
    }
}
