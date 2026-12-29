using System;
using System.IO;
using UnityEngine;

namespace AzureFront.Flight
{
    // Opt-in diagnostics only. Local loads and controller rates use SI units.
    public sealed class FlightRecorder : IDisposable
    {
        readonly StreamWriter file;
        float elapsed;

        public FlightRecorder(string name)
        {
            string path = Path.Combine(Application.persistentDataPath, name + "-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".csv");
            file = new StreamWriter(path);
            file.WriteLine("time,station,speed,altitude,mass,g,slip_deg,pitch,roll,yaw,targetPitch,targetRoll,targetYaw,cmdPitch,cmdRoll,cmdYaw,alpha,deflection,fx,fy,fz,fuel,gear,flap,brake");
            Debug.Log("Flight log " + path);
        }
        public void Write(FighterFlight plane, Vector3 target, float dt)
        {
            elapsed += dt;
            var body = plane.body;
            var inverse = Quaternion.Inverse(body.rotation);
            var rate = inverse * body.angularVelocity;
            var air = inverse * body.linearVelocity;
            float slip = Mathf.Atan2(air.x, air.z) * Mathf.Rad2Deg;
            var input = plane.command.axes;
            var solver = plane.solver;
            var sys = solver.systems;
            for (int i = 0; i < solver.state.Length; i++)
            {
                var a = solver.state[i];
                file.WriteLine(FormattableString.Invariant($"{elapsed:F3},{solver.data.stations[i].id},{air.magnitude},{body.position.y},{body.mass},{sys.load},{slip},{-rate.x},{-rate.z},{rate.y},{target.x},{target.y},{target.z},{input.x},{input.y},{input.z},{a.alpha},{a.deflection},{a.force.x},{a.force.y},{a.force.z},{sys.fuel},{sys.gear},{sys.flap},{sys.brake}"));
            }
        }
        public void Dispose() => file.Dispose();
    }
}
