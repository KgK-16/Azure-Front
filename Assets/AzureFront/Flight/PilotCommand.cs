using System;

namespace AzureFront.Flight
{
    // Send intent only. The host owns motion and damage.
    [Serializable]
    public struct PilotCommand
    {
        public int throttle, yaw, climb, roll; // Signed axes in [-1, 1].
        public int tilt, swivel; // Manual turbine controls.
        public int reset, instructor, failures; // failures is a bit mask since the last reset.
        public UnityEngine.Vector3 sight; // World-space center ray.
        public bool freeLook;
        public bool firing, gatling, highExplosive;
        public int trigger;

        public void ReleaseAxes()
        {
            throttle = yaw = climb = roll = tilt = swivel = 0;
            firing = false;
        }
    }

    [Serializable]
    public struct FlightState
    {
        public UnityEngine.Vector3 position, velocity, angularVelocity;
        public int hullHp;
        public UnityEngine.Quaternion rotation;
        public float throttle, heading, altitude, lift;
        public UnityEngine.Vector4 enginePower, engineHp;
        public UnityEngine.Vector4 tilt, swivel;
        public UnityEngine.Vector2 mainGun, defenceGun;
        public int run;
        public float accelerationTime;
        public bool cruiseReached;
        public bool assist;
    }
}
