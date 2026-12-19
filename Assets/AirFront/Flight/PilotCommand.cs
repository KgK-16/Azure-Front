using System;

namespace AirFront.Flight
{
    // Сообщение о намерениях. Пилот не присылает положение, скорость или урон.
    [Serializable]
    public struct PilotCommand
    {
        public int throttle, yaw, climb, roll; // оси от -1 до +1
        public int tilt, swivel; // ручная проверка подвески
        public int reset, instructor, failures; // маска отказов с последнего сброса
        public UnityEngine.Vector3 sight; // мировой луч из центра кадра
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
