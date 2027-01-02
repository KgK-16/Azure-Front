#if UNITY_EDITOR || AF_DIAGNOSTICS
using System.Collections;
using UnityEngine;

namespace AzureFront.Lab
{
    internal sealed partial class FlightDiagnostics
    {

        IEnumerator CheckOcean()
        {
            var mesh = owner.ocean.Surface;
            bool valid = mesh.vertexCount == 4 && mesh.GetIndexCount(0) == 6 &&
                mesh.bounds.size == new Vector3(75000, 0, 75000) && !Terrain.activeTerrain &&
                owner.ocean.Water.sharedMaterial.shader.isSupported && RenderSettings.skybox.shader.isSupported;
            var center = owner.mapView.SeaPoint(MapView.Bounds.center);
            valid &= center == Vector3.up * 440 && owner.weapons.Terrain == null;
            Debug.Log($"[AF OCEAN] {Application.version} vertices {mesh.vertexCount} triangles {mesh.GetIndexCount(0) / 3} dimensions {mesh.bounds.size} terrain {Terrain.activeTerrain != null}");
            var cam = owner.range.Camera;
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32);
            for (int i = 0; i < 3; i++)
            {
                if (i == 1)
                {
                    owner.ships[0].PlaceForSurvey(new Vector3(0, 32, 0));
                    owner.range.SetOrbit(247, 23, 195);
                }
                if (i == 2)
                {
                    owner.ships[0].PlaceForSurvey(new Vector3(37400, 2990, 37400));
                    owner.range.SetOrbit(219, 14, 350);
                    owner.pilot.gatling = owner.pilot.firing = true;
                }
                cam.enabled = false;
                cam.targetTexture = target;
                double start = Time.realtimeSinceStartupAsDouble;
                while (Time.realtimeSinceStartupAsDouble - start < 1) { cam.Render(); yield return null; }
                int frame = Time.frameCount;
                start = Time.realtimeSinceStartupAsDouble;
                while (Time.realtimeSinceStartupAsDouble - start < 2) { cam.Render(); yield return null; }
                double fps = (Time.frameCount - frame) / (Time.realtimeSinceStartupAsDouble - start);
                cam.targetTexture = null;
                cam.enabled = true;
                Debug.Log($"[AF OCEAN] view {i} {fps:F1} fps, {owner.view[0].position}");
                LabProbe.Capture(i == 0 ? "dawn" : i == 1 ? "ripples" : "horizon");
            }
            var position = cam.transform.position;
            var rotation = cam.transform.rotation;
            cam.transform.SetPositionAndRotation(new Vector3(0, 24, 0), Quaternion.Euler(1, 77, 0));
            LabProbe.Capture("sky-menu");
            cam.transform.SetPositionAndRotation(new Vector3(0, 1720, 0), Quaternion.Euler(1, 90, 0));
            LabProbe.Capture("sky-layer");
            // The chase camera can move between frames, so pin the comparison owner.view for each render.
            var high = new Vector3(0, 10000, 0);
            var tilt = Quaternion.Euler(24, 78, 0);
            Atmosphere.ApplyQuality(1);
            cam.enabled = false;
            cam.targetTexture = target;
            double begin = Time.realtimeSinceStartupAsDouble;
            int firstFrame = Time.frameCount;
            while (Time.realtimeSinceStartupAsDouble - begin < 2)
            {
                cam.transform.SetPositionAndRotation(high, tilt);
                cam.Render();
                yield return null;
            }
            double rate = (Time.frameCount - firstFrame) / (Time.realtimeSinceStartupAsDouble - begin);
            Debug.Log($"[AF OCEAN] 10 km Medium {rate:F1} fps at {Screen.width} x {Screen.height}");
            cam.targetTexture = null;
            cam.enabled = true;
            RenderTexture.ReleaseTemporary(target);
            cam.transform.SetPositionAndRotation(high, tilt);
            for (int level = 0; level < 3; level++)
            {
                Atmosphere.ApplyQuality(level);
                LabProbe.Capture("sky-10km-" + level);
            }
            Atmosphere.ApplyQuality(1);
            cam.transform.position = high + Vector3.up * 3;
            LabProbe.Capture("sky-10km-shift");
            Atmosphere.ApplyQuality(Atmosphere.Quality);
            cam.transform.SetPositionAndRotation(position, rotation);
            valid &= owner.combat.guns[0].smallShots > 50;
            owner.pilot.reset++;
            owner.pilot.ReleaseAxes();
            yield return new WaitForSecondsRealtime(.4f);
            valid &= Vector3.Distance(owner.view[0].position, owner.mapView.Definition.Start(0, owner.setup.initialAltitude)) < 1;
            Debug.Log("[AF OCEAN] " + (valid ? "PASS" : "FAIL"));
            Application.Quit(valid ? 0 : 1);
        }
    }
}
#endif
