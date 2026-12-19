using System;
using UnityEngine;

namespace AirFront.Flight
{
    // Одинаковая единица для корпуса, машины, груза и лёгкого физического объекта.
    [Serializable]
    public sealed class MassProperties
    {
        [Min(0.000001f)] public float kilograms;
        public float Tonnes => kilograms / 1000f;
        public MassProperties(float kg) => kilograms = kg;
        public void Apply(Rigidbody body) => body.mass = kilograms;
    }
}
