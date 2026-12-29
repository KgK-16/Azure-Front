using System;
using AzureFront.Flight;
using UnityEngine;

namespace AzureFront.Lab
{
    internal static class BenchEntry
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => FlightLab.RunBenchmark = Run;

        static void Run(string[] args, SpearSetup setup, FlightState[] view)
        {
            if (Array.IndexOf(args, "-afSpheres") >= 0) GridBench.Run(setup, true);
            else if (Array.IndexOf(args, "-afHybrid") >= 0) GridBench.Run(setup, hybrid: true);
            else if (Array.IndexOf(args, "-afGrid") >= 0) GridBench.Run(setup);
            else ShootingBench.Run(setup, view);
        }
    }
}
