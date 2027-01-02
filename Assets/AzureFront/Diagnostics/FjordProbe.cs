#if UNITY_EDITOR || AF_DIAGNOSTICS
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureFront.Lab
{
    // Opt-in check in the Windows player. Uses the same scene, camera and terrain as a regular flight.
    internal sealed partial class FlightDiagnostics
    {
        long tickStart;
        readonly List<float> tickMs = new();
        void Measure(bool start)
        {
            if (start) tickStart = System.Diagnostics.Stopwatch.GetTimestamp();
            else MeasureTick();
        }
        void MeasureTick()
        {
            tickMs.Add((float)((System.Diagnostics.Stopwatch.GetTimestamp() - tickStart) * 1000.0 /
                System.Diagnostics.Stopwatch.Frequency));
        }

        static IEnumerator SampleTerrainView(Camera camera, RenderTexture target, string label, Vector3 velocity)
        {
            int cap = Application.targetFrameRate;
            var origin = camera.transform.position;
            var rotation = camera.transform.rotation;
            Application.targetFrameRate = -1;
            camera.enabled = false;
            camera.targetTexture = target;
            int frames = 0;
            double begin = Time.realtimeSinceStartupAsDouble + .75;
            while (Time.realtimeSinceStartupAsDouble - begin < 3)
            {
                float t = (float)(Time.realtimeSinceStartupAsDouble - begin);
                camera.transform.SetPositionAndRotation(origin + velocity * t, rotation);
                if (t >= 0) frames++;
                camera.Render();
                yield return null;
            }
            Debug.Log($"[AF MAP] {label} {frames / (Time.realtimeSinceStartupAsDouble - begin):F1} fps, cap removed, vsync {QualitySettings.vSyncCount}");
            camera.targetTexture = null;
            camera.enabled = true;
            Application.targetFrameRate = cap;
        }

        IEnumerator CheckFjord()
        {
            bool valid = owner.fjord.Terrain.Sites.Length == 8;
            foreach (var site in owner.fjord.Terrain.Sites)
            {
                var ray = new Ray(site.Position + Vector3.up * 100, Vector3.down);
                bool hit = owner.fjord.Terrain.Raycast(ray, out var point, 200);
                valid &= hit && Mathf.Abs(point.point.y - site.y) < .25f
                    && Mathf.Abs(owner.fjord.Terrain.Height(site.Position) - site.y) < .25f
                    && owner.fjord.Terrain.NearGround(ray.origin, ray.GetPoint(110))
                    && !owner.fjord.Terrain.NearGround(ray.origin, ray.GetPoint(20));
                Debug.Log($"[AF MAP] {site.id} sample {owner.fjord.Terrain.Height(site.Position):F2} collider {point.point.y:F2}");
            }
            Debug.Log($"[AF MAP] {Screen.width} x {Screen.height} {SystemInfo.graphicsDeviceName}, cap {Application.targetFrameRate}");
            // Hidden windows can skip presentation. Render each measured frame explicitly.
            var camera = owner.range.Camera;
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32);
            camera.enabled = false;
            for (int pass = 0; pass < 3; pass++)
            {
                string name = pass == 0 ? "entry" : pass == 1 ? "fjord" : "airfield";
                if (pass == 1)
                {
                    owner.mapOpen = true;
                    yield return new WaitForSecondsRealtime(.4f);
                    yield return new WaitForSecondsRealtime(.3f);
                    owner.mapOpen = false;
                    var r = MapView.Bounds;
                    owner.ships[0].PlaceForSurvey(owner.fjord.Point(r.center + new Vector2(-.21f, .01f) * r.width) + Vector3.up * 450);
                    owner.range.SetOrbit(237, 15, 335);
                }
                if (pass == 2)
                {
                    var r = MapView.Bounds;
                    var a = owner.fjord.Terrain.Sites[3];
                    var p = owner.fjord.Point(r.center + new Vector2(a.x, -a.z) * (r.width / owner.mapView.Definition.span));
                    valid &= Mathf.Abs(p.y - a.y - 440) < .25f;
                    owner.ships[0].PlaceForSurvey(p - Quaternion.Euler(0, a.yaw, 0) * Vector3.forward * 720);
                    owner.range.SetOrbit(328, 26, 330);
                }
                owner.pilot.throttle = pass == 0 ? 1 : 0;
                owner.pilot.gatling = owner.pilot.firing = pass == 1;
                camera.targetTexture = target;
                double warm = Time.realtimeSinceStartupAsDouble;
                while (Time.realtimeSinceStartupAsDouble - warm < 1.5) { camera.Render(); yield return null; }
                int startFrame = Time.frameCount;
                double start = Time.realtimeSinceStartupAsDouble;
                tickMs.Clear();
                while (Time.realtimeSinceStartupAsDouble - start < 3) { camera.Render(); yield return null; }
                double fps = (Time.frameCount - startFrame) / (Time.realtimeSinceStartupAsDouble - start);
                tickMs.Sort();
                valid &= tickMs.Count > 0;
                if (tickMs.Count > 0)
                    Debug.Log($"[AF MAP] {name} {fps:F1} fps, {tickMs.Count} script ticks, median {(tickMs[(tickMs.Count - 1) / 2] + tickMs[tickMs.Count / 2]) * .5:F3} ms p95 {tickMs[(tickMs.Count * 95 - 1) / 100]:F3} ms, CIWS shots {owner.combat.guns[0].smallShots}");
                if (pass == 0) valid &= owner.view[0].velocity.magnitude > .5f;
                if (pass == 1) valid &= owner.combat.guns[0].smallShots > 50;
                camera.targetTexture = null;
                camera.enabled = true;
                LabProbe.Capture(name);
                camera.enabled = false;
            }
            camera.enabled = true;
            // Grazing owner.view across the cloud base, followed by a small lateral motion.
            var origin = owner.mapView.Definition.Start(0,0);
            camera.transform.SetPositionAndRotation(origin, Quaternion.Euler(-6, 45, 0));
            for (int level = 0; level < 3; level++)
            {
                Atmosphere.ApplyQuality(level);
                LabProbe.Capture("ridge-" + level);
            }
            Atmosphere.ApplyQuality(1);
            camera.transform.position = origin + Vector3.right * 3;
            LabProbe.Capture("ridge-shift");
            camera.transform.SetPositionAndRotation(new Vector3(0, 10000, 0), Quaternion.Euler(25, 210, 0));
            LabProbe.Capture("highlands");
            camera.transform.SetPositionAndRotation(new Vector3(1100, 1770, -3870), Quaternion.Euler(23, 37, 0));
            LabProbe.Capture("valley");
            var cliff = new Vector3(3540, 885, -2280);
            camera.transform.SetPositionAndRotation(cliff, Quaternion.Euler(19, 0, 0));
            LabProbe.Capture("cliff");
            yield return SampleTerrainView(camera, target, "cliff", Vector3.zero);
            camera.transform.SetPositionAndRotation(cliff, Quaternion.Euler(19, 0, 0));
            camera.transform.position = cliff + Vector3.right * 3;
            LabProbe.Capture("cliff-shift");
            camera.transform.SetPositionAndRotation(new Vector3(4100, 1710, -3800), Quaternion.Euler(27, 345, 0));
            LabProbe.Capture("cirque");
            camera.transform.SetPositionAndRotation(new Vector3(880, 1820, 400), Quaternion.Euler(22, 110, 0));
            LabProbe.Capture("summit");
            camera.transform.SetPositionAndRotation(new Vector3(15700, 1820, -24300), Quaternion.Euler(9, 12, 0));
            LabProbe.Capture("pass");
            camera.transform.SetPositionAndRotation(new Vector3(0, 1770, 0), Quaternion.Euler(6, 140, 0));
            LabProbe.Capture("ranges");
            camera.transform.position += Vector3.right * 3;
            LabProbe.Capture("ranges-shift");
            camera.transform.SetPositionAndRotation(new Vector3(-12200, 1630, -6100), Quaternion.Euler(8, 78, 0));
            LabProbe.Capture("across");
            camera.transform.SetPositionAndRotation(new Vector3(-1150, 265, 280), Quaternion.Euler(8, 117, 0));
            LabProbe.Capture("low");
            camera.transform.SetPositionAndRotation(new Vector3(-440, 105, 1540), Quaternion.Euler(5, 54, 0));
            LabProbe.Capture("grove");
            yield return SampleTerrainView(camera, target, "low flight", new Vector3(130, 0, 90));
            camera.transform.SetPositionAndRotation(new Vector3(-32080, 355, -15480), Quaternion.Euler(43, 15, 0));
            LabProbe.Capture("woodland");
            camera.transform.SetPositionAndRotation(new Vector3(-32080, 230, -15480), Quaternion.Euler(9, 65, 0));
            LabProbe.Capture("treeline");
            for (int step = 0; step < 4; step++)
            {
                camera.transform.SetPositionAndRotation(new Vector3(-32080, 480 + step * 280, -15480), Quaternion.Euler(65, 15, 0));
                LabProbe.Capture("canopy-" + step);
            }
            camera.transform.SetPositionAndRotation(new Vector3(-32080, 330, -15480), Quaternion.Euler(16, 65, 0));
            LabProbe.Capture("edge");
            camera.transform.position += Vector3.right * 3;
            LabProbe.Capture("edge-shift");
            yield return SampleTerrainView(camera, target, "forest edge", new Vector3(110, 0, 45));
            camera.transform.SetPositionAndRotation(new Vector3(-1380, 585, 980), Quaternion.Euler(23, 123, 0));
            LabProbe.Capture("meadow");
            RenderTexture.ReleaseTemporary(target);
            Atmosphere.ApplyQuality(Atmosphere.Quality);
            owner.pilot.reset++;
            owner.pilot.ReleaseAxes();
            yield return new WaitForSecondsRealtime(.5f);
            valid &= Vector3.Distance(owner.view[0].position, owner.mapView.Definition.Start(0,0)) < 1;
            Debug.Log("[AF MAP] " + (valid ? "PASS" : "FAIL"));
            Application.Quit(valid ? 0 : 1);
        }
    }
}
#endif
