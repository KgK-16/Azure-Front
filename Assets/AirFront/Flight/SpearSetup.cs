using UnityEngine;

namespace AirFront.Flight
{
    [CreateAssetMenu(menuName = "Air Front/Spear setup")]
    public sealed class SpearSetup : ScriptableObject
    {
        [Header("Габариты и полёт   /   м, км/ч")]
        public float length = 110;
        public float cruiseKmh = 200;
        public float ceiling = 3000;
        public MassProperties mass = new(4000000);

        [Header("Параметры стенда   /   предварительные")]
        [Min(1)] public float thrustNewton = 2516363; // на один двигатель
        [Min(1)] public float chamberNewton = 42000000; // предел одной камеры
        [Min(0)] public float axialDrag = 2771.91f; // Н / (м/с)²
        [Min(1)] public int engineHp = 100;
        [Min(1)] public int hullHp = 1500; // временная прочность для стенда
        public float initialAltitude = 210;
        public Vector3 rightAft = new(13.5f, -1.0f, -22.5f);
        public Vector3 rightMid = new(12.9f, -6, -0.5f);
        public float pivotRate = 2f;
        public float hullClearance = 8.8f;
        public float chamberArm = 34; // две камеры на продольной оси

        [Header("Инструктор   /   предварительные")]
        public float throttleRate = 0.30f; // доля полной тяги в секунду
        public float climbRate = 15;        // м/с изменения задания
        public float turnRate = 9;          // градусов/с изменения курса
        public float bankAngle = 18;        // градусов
        public float gyroAcceleration = 1.1f; // градусов/с²

        public Vector3 Mount(int i)
        {
            Vector3 p = (i % 2 == 0) ? rightAft : rightMid;
            if (i < 2) p.x = -p.x;
            return p;
        }

        public float YawLimit(int i) => Turbine.SideLimit(Mathf.Abs(Mount(i).x) - hullClearance);
    }
}
