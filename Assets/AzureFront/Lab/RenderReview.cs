#if AF_DIAGNOSTICS
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AzureFront.Lab
{
    public sealed partial class FighterLab
    {
        internal void ReviewHit(Vector3 point)
        {
            // The frozen review moves the display transform outside the physics step.
            var offset = flight.body.transform.InverseTransformPoint(point);
            stores.ops.airframe.damaged?.Invoke(1, flight.body.position + flight.body.rotation * offset);
            scar.Present();
        }

        internal void ReviewRetry()
        {
            Restart();
            if (stores.simulation.world.frame.traces.Count != 0 || crashed)
                Debug.LogError("Retry retained combat state");
        }

        internal void DisplayGear()
        {
            float gear = Systems.gear;
            Systems.gear = 1;
            model.Show(flight.solver);
            Systems.gear = gear;
        }
    }

    public sealed partial class FlightLab
    {
        internal IEnumerator ReviewLaunch(Camera cam, Vector3 center, Quaternion axis, System.Action<string> save)
        {
            var id = Combat.WeaponRegistry.Find("ASM-11");
            var spec = Combat.Armament.Get(id);
            var data = Combat.WeaponRegistry.Data(id);
            var origin = center + axis * (vehicle.hardpoints[0].position - Vector3.up * (data.length * .5f));
            int clearTick = Mathf.CeilToInt(data.length / (spec.store.flight.ejectionSpeed * Combat.FireRange.Dt)) + 6;
            var range = new Combat.FireRange(Physics.defaultPhysicsScene, null, null);
            var shot = range.LaunchFree(0, default, origin, Vector3.up, spec.store.flight, spec.Payload, spec.store.hp, id);
            var cue = new Sensors.Track { Position = origin + axis * Vector3.forward * 5000 };
            shot.guide = new Combat.Guidance(spec.store, 0, cue, null, null, null);
            shot.BeginDeparture(Vector3.up, cue.Position, Vector3.zero);
            var model = new GameObject("Launch review").transform;
            FighterModel.Load(model, shapes, data.model);
            var smoke = new RocketSmoke(1);
            var end = new WaitForEndOfFrame();
            for (int tick = 0; tick <= shot.departure.Duration; tick++)
            {
                if (tick > 0) shot.Move();
                model.SetPositionAndRotation(shot.Position, shot.pose);
                cam.transform.position = shot.Position + axis * new Vector3(-19,6,-13);
                cam.transform.LookAt(shot.Position);
                smoke.Sample(0, shot, model, data.length);
                bool capture = tick == clearTick || tick == shot.departure.Duration;
                smoke.Draw(capture ? cam : null, Combat.FireRange.Dt);
                if (!capture) continue;
                cam.Render();
                save(tick == clearTick ? "Ejection" : "Ignition");
                yield return end;
            }
            smoke.Dispose();
            model.gameObject.SetActive(false);
            Destroy(model.gameObject);
        }

        internal void ReviewEngine(bool reset)
        {
            var state = view[0];
            if (!reset)
            {
                state.enginePower = Vector4.one;
                state.engineHp[0] = 0;
                art[0].SyncRun(state.run);
                art[0].HullHit(new Vector3(-9, 1, -28));
                art[0].Hide();
            }
            else { state.run++; state.enginePower = Vector4.one; }
            art[0].Show(state, false);
            var plume = roots[0].Find("Engine 1/Thrust");
            if (!reset && plume.gameObject.activeSelf) Debug.LogError("Lost engine retained thrust");
        }
    }

    internal static class RenderReview
    {
        public static IEnumerator Route(FlightLab lab, MapView map, string label, bool aircraft)
        {
            if (!map || map.OpenWater || map.Definition.Tiled)
                throw new System.ArgumentException("Route review requires Fjord");
            while (!Camera.main) yield return null;
            var cam = Camera.main;
            Application.targetFrameRate = -1;
            var end = new WaitForEndOfFrame();
            var folder = Path.Combine(Application.dataPath, "..", "Frames");
            Directory.CreateDirectory(folder);
            Debug.Log($"Route {SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height} {cam.GetUniversalAdditionalCameraData().antialiasing} clouds {Atmosphere.Quality}");
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            cam.targetTexture = target;
            void Save(string name)
            {
                var old = RenderTexture.active;
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                RenderTexture.active = old;
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), pixels.EncodeToPNG());
            }
            var args = System.Environment.GetCommandLineArgs();
            bool effectsOnly = System.Array.IndexOf(args, "-afEffectsOnly") >= 0;
            bool modelOnly = effectsOnly || aircraft && System.Array.IndexOf(args, "-afModelOnly") >= 0;
            if (effectsOnly)
            {
                Atmosphere.PreviewLow();
                WorldRendering.Apply(cam.GetUniversalAdditionalCameraData(), 0);
                yield return end;
                cam.Render();
                Save("Spawn");
            }
            if (!modelOnly)
            {
                yield return Sample("Live", end, cam);
                Save("Live");
            }
            lab.enabled = false;
            Time.timeScale = 0;
            var site = System.Array.Find(map.Terrain.Sites, s => s.airfield);
            var axis = Quaternion.Euler(0, site.yaw, 0);
            cam.fieldOfView = 50;
            foreach (var (name, offset, pitch) in new (string, Vector3, float)[] {
                ("Threshold", new(0, 9, -1220), 3),
                ("Approach", new(0, 230, -2100), 8),
                ("High", new(0, 8200, -6900), 36) })
            {
                if (modelOnly) break;
                cam.transform.SetPositionAndRotation(site.Position + axis * offset, axis * Quaternion.Euler(pitch, 0, 0));
                yield return Sample(name, end, cam);
                Save(name);
            }
            // Frozen display fixture only. Do not feed this pose back to physics.
            var body = GameObject.Find(aircraft ? label : label + " 1").transform;
            var center = site.Position + axis * new Vector3(0, aircraft ? 3 : 24, -880);
            body.SetPositionAndRotation(center, axis);
            if (aircraft)
            {
                lab.GetComponent<FighterLab>().DisplayGear();
                var wheels = System.Array.FindAll(body.GetComponentsInChildren<MeshRenderer>(), r => r.name == "Wheel");
                if (wheels.Length != 3) throw new System.InvalidOperationException("Expected tricycle gear");
                float ground = site.Position.y + .14f;
                float bottom = Mathf.Min(wheels[0].bounds.min.y, wheels[1].bounds.min.y, wheels[2].bounds.min.y);
                body.position += Vector3.up * (ground - bottom);
                foreach (var wheel in wheels) Debug.Log($"Wheel clearance {wheel.bounds.min.y - ground:F4} m");
            }
            cam.transform.position = center + axis * (aircraft ? new Vector3(16, 5, 16) : new Vector3(86, 45, 80));
            cam.transform.LookAt(center);
            if (effectsOnly)
            {
                var fighter = lab.GetComponent<FighterLab>();
                var sample = new Combat.CombatFrame();
                using var shots = new GunneryView(null, cam, false);
                Vector3 focus = body.position;
                cam.transform.position = focus + axis * (aircraft ? new Vector3(12,5,12) : new Vector3(-62,38,-80));
                cam.transform.LookAt(focus);
                cam.Render();
                Save("Clean");
                var point = focus + axis * new Vector3(1.95f, 1, .2f);
                if (aircraft)
                {
                    var eye = cam.transform.position;
                    var aim = cam.transform.rotation;
                    body.SetPositionAndRotation(focus + Vector3.up*5, axis*Quaternion.Euler(-9,0,0));
                    cam.transform.position = body.position + axis * new Vector3(10,4,-17);
                    cam.transform.LookAt(body.position);
                    cam.Render();
                    Save("Rotation");
                    body.SetPositionAndRotation(focus, axis);
                    cam.transform.SetPositionAndRotation(eye, aim);
                }
                else
                {
                    yield return lab.ReviewLaunch(cam, focus, axis, Save);
                    cam.transform.position = focus + axis * new Vector3(-62,38,-80);
                    cam.transform.LookAt(focus);
                }
                if (aircraft) fighter.ReviewHit(point);
                else lab.ReviewEngine(false);
                var p = cam.transform.position + cam.transform.forward * 10;
                sample.traces.Add(new Combat.Trace { kind = Combat.TraceKind.Impact, size = 1, a = p });
                var side = cam.transform.right;
                sample.traces.Add(new Combat.Trace { kind = Combat.TraceKind.Water, size = .48f, a = p + side*5 });
                sample.traces.Add(new Combat.Trace { kind = Combat.TraceKind.CIWS, size = 1,
                    a = p-side*6, b = p-side*3 + cam.transform.up });
                shots.Scatter(p, Vector3.up, 1);
                shots.Draw(sample, 0, false, 1);
                cam.Render();
                Save("Contact");
                yield return end;
                sample.traces.Clear();
                shots.ClearFragments();
                shots.Draw(sample, 0, true, 2);
                shots.Draw(sample, 0, false, 3);
                cam.Render();
                Save("Damage");
                if (!System.Array.Exists(body.GetComponentsInChildren<Transform>(),
                    t => t.name == "Scorched plating")) Debug.LogError("Missing hit mark");
                if (aircraft)
                {
                    fighter.ReviewRetry();
                    cam.transform.position = body.position + axis * new Vector3(12,5,12);
                    cam.transform.LookAt(body.position);
                }
                else lab.ReviewEngine(true);
                if (System.Array.Exists(body.GetComponentsInChildren<Transform>(), t => t.name == "Scorched plating"))
                    Debug.LogError("Retained hit mark");
                cam.Render();
                Save("Retry");
                Debug.Log("Effects review finished");
                cam.targetTexture = null;
                Object.Destroy(pixels);
                RenderTexture.ReleaseTemporary(target);
                Application.Quit();
                yield break;
            }
            if (modelOnly)
            {
                center = body.position;
                foreach (var (name, offset) in new (string, Vector3)[] {
                    ("Front", new(13, 3, 13)), ("Tail", new(-13, 5, -12)), ("Side", new(14, .2f, 0)) })
                {
                    cam.transform.position = center + axis * offset;
                    cam.transform.LookAt(center);
                    cam.Render();
                    Save(name);
                }
                cam.targetTexture = null;
                Object.Destroy(pixels);
                RenderTexture.ReleaseTemporary(target);
                Application.Quit();
                yield break;
            }
            for (int i = 0; i < 50; i++) cam.Render();
            Save("Vehicle");
            // A fixed launch plume isolates billboard lighting from combat timing.
            using (var plume = new WorldBillboards("RocketSmoke", 32))
            {
                plume.Begin(cam);
                for (int i = 0; i < 24; i++)
                    plume.Add(center + axis * new Vector3(-5 + .4f * Mathf.Sin(i), i * .32f, 4),
                        2.4f - i * .07f, i, new Color(.88f, .86f, .81f, .55f));
                plume.Add(center + axis * new Vector3(-5, 8, 4), 1, 0, new Color(1, .6f, .15f), true);
                plume.Submit();
                cam.Render();
                Save("Launch");
            }
            var sun = RenderSettings.sun;
            var primary = sun.transform.rotation;
            var lighting = Shader.GetGlobalVector("_AFSun");
            var volume = cam.GetComponent<UnityEngine.Rendering.Volume>();
            volume.sharedProfile.TryGet<ColorAdjustments>(out var colors);
            MissionGrade.Apply(colors, "Absent");
            if (colors.contrast.value != 0 || colors.saturation.value != 0 || colors.postExposure.value != 0)
                Debug.LogError("Missing grade failed neutral fallback");
            MissionGrade.Apply(colors, "Neutral");
            cam.Render();
            Save("Neutral");
            if (sun.transform.rotation != primary || Shader.GetGlobalVector("_AFSun") != lighting)
                Debug.LogError("Grade changed lighting");
            sun.shadows = LightShadows.None;
            cam.Render();
            Save("Unshadowed");
            sun.shadows = LightShadows.Soft;
            var reversed = Object.Instantiate(Resources.Load<WeatherProfile>("Highlands"));
            reversed.heading += 130;
            Atmosphere.SetLighting(sun, reversed);
            cam.Render();
            Save("Turned");
            Object.Destroy(reversed);
            var hud = Object.FindFirstObjectByType<UnityEngine.UIElements.UIDocument>();
            if (hud && hud.panelSettings)
            {
                var panel = hud.panelSettings;
                panel.targetTexture = target;
                yield return null;
                yield return end;
                Save("Overlay");
                panel.targetTexture = null;
            }
            cam.targetTexture = null;
            Object.Destroy(pixels);
            RenderTexture.ReleaseTemporary(target);
            Application.Quit();
        }

        static IEnumerator Sample(string name, WaitForEndOfFrame end, Camera cam)
        {
            const int count = 360;
            var timings = new FrameTiming[1];
            double[][] values = { new double[count], new double[count], new double[count], new double[count] };
            int n = 0;
            for (int i = -60; i < count; i++)
            {
                yield return end;
                cam.Render();
                FrameTimingManager.CaptureFrameTimings();
                if (i < 0 || FrameTimingManager.GetLatestTimings(1, timings) == 0) continue;
                var t = timings[0];
                values[0][n] = t.cpuFrameTime;
                values[1][n] = t.cpuMainThreadFrameTime;
                values[2][n] = t.cpuRenderThreadFrameTime;
                values[3][n++] = t.gpuFrameTime;
            }
            string Stats(double[] data)
            {
                if (n == 0) return "missing";
                System.Array.Sort(data, 0, n);
                return $"{data[n/2]:F2}/{data[(n-1)*95/100]:F2}/{data[(n-1)*99/100]:F2}/{data[n-1]:F2}";
            }
            long mb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20;
            Debug.Log($"Route {name} n={n} CPU {Stats(values[0])} main {Stats(values[1])} render {Stats(values[2])} GPU {Stats(values[3])} allocatedMiB={mb} pose={cam.transform.position}");
        }

        public static IEnumerator Run(MapView map, Shapes shapes)
        {
            map.Bind(MapRegistry.Find("straits"));
            yield return map.Prepare(false,null);
            Camera cam = new TestRange(shapes,map).Camera;
            Application.targetFrameRate = -1;
            var folder = Path.Combine(Application.dataPath,"..","Frames");
            Directory.CreateDirectory(folder);
            Debug.Log($"Review {SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height} AA {cam.GetUniversalAdditionalCameraData().antialiasing}");
            WorldRendering.Apply(cam.GetUniversalAdditionalCameraData(),2);
            cam.enabled = false;
            var rt = RenderTexture.GetTemporary(1440,900,24,RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            var pixels = new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            void Read()
            {
                var old = RenderTexture.active;
                RenderTexture.active = rt;
                pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
                RenderTexture.active = old;
            }
            // A second game camera must not consume the first terrain refinement.
            var tiles = GameObject.Find(map.Definition.label + " relief").GetComponentsInChildren<MeshFilter>();
            long Vertices()
            {
                long total = 0;
                foreach (var tile in tiles) total += tile.sharedMesh.vertexCount;
                return total;
            }
            long coarse = Vertices();
            var auxiliary = new GameObject("Auxiliary view").AddComponent<Camera>();
            auxiliary.enabled = false;
            auxiliary.targetTexture = rt;
            auxiliary.transform.position = new Vector3(30805,32,14060);
            auxiliary.Render();
            if (Vertices() != coarse) Debug.LogError("Auxiliary view mutated terrain");
            auxiliary.targetTexture = null;
            Object.Destroy(auxiliary.gameObject);
            var works = GameObject.Find("Civil works").GetComponentsInChildren<MeshRenderer>();
            foreach (var (name, eye, target) in new (string,Vector3,Vector3)[] {
                ("Deck",new(30805,32,14060),new(30804,6,13900)),
                ("Junction",new(74020,150,-26700),new(74000,6,-27000)),
                ("Coast",new(72000,2100,-33000),new(74000,6,-27700)),
                ("Bridge",new(9760,140,-53200),new(9980,36,-52920)),
                ("Hills",new(155800,440,58840),new(156100,154,58944)),
                ("Port",new(28000,2700,8500),new(31000,6,14000))
            })
            {
                cam.transform.position = eye;
                cam.transform.LookAt(target);
                int hits=0;
                foreach(var renderer in works)
                {
                    if(renderer.bounds.SqrDistance(target)<40000) hits++;
                }
                if (hits==0) Debug.LogError($"No district bounds near {name}");
                for (int i=0;i<48;i++) { cam.Render(); if (i%10==0) yield return null; }
                if (name == "Deck")
                {
                    if (Vertices() <= coarse) Debug.LogError("World view did not refine terrain");
                    Debug.Log($"Review terrain {tiles.Length} tiles, coarse {coarse}, deck {Vertices()} vertices");
                }
                var data = cam.GetUniversalAdditionalCameraData();
                foreach (int mode in new[] { 0,1,2,3 })
                {
                    WorldRendering.Apply(data,mode);
                    for (int i=0;i<12;i++) cam.Render();
                    Read();
                    double begin = Time.realtimeSinceStartupAsDouble;
                    for (int i=0;i<30;i++) cam.Render();
                    Read();
                    Debug.Log($"Review {name} mode {mode} {(Time.realtimeSinceStartupAsDouble-begin)*1000/30:F2} ms/frame");
                    if (pixels.GetPixel(10,10) == pixels.GetPixel(720,450)) Debug.LogWarning("Check for flat image");
                    string suffix = mode == 2 ? "" : mode.ToString();
                    File.WriteAllBytes(Path.Combine(folder,name+suffix+".png"),pixels.EncodeToPNG());
                }
                WorldRendering.Apply(data,2);
                // Sweep the view while the target remains in the frame.
                for (int step=0;step<21;step++)
                {
                    cam.transform.position = eye + Vector3.right*((step-10)*5);
                    cam.transform.LookAt(target);
                    cam.Render();
                    if (step%10==0)
                    {
                        Read();
                        File.WriteAllBytes(Path.Combine(folder,$"{name}-pan{step}.png"),pixels.EncodeToPNG());
                    }
                    yield return null;
                }
                cam.transform.position = eye;
                cam.transform.LookAt(target);
                if (name == "Deck")
                {
                    using var shots = new GunneryView(shapes, cam, false);
                    var sample = new Combat.CombatFrame();
                    sample.traces.Add(new Combat.Trace { kind = Combat.TraceKind.Impact,
                        a = eye + cam.transform.forward * 50, size = 1 });
                    Color Center()
                    {
                        cam.Render();
                        Read();
                        return pixels.GetPixel(rt.width / 2, rt.height / 2);
                    }
                    Color before = Center();
                    shots.Draw(sample, 0, false, 1);
                    Color impact = Center();
                    yield return null;
                    sample.traces.Clear();
                    shots.Draw(sample, 0, false, 2);
                    Color after = Center();
                    Debug.Log($"Review impact red {before.r:F3} -> {impact.r:F3} -> {after.r:F3}");
                    if (impact.r < Mathf.Max(before.r, after.r) + .1f)
                        Debug.LogError("Impact missing or retained across frames");
                    using var smoke = new WorldBillboards("RocketSmoke",32);
                    smoke.Begin(cam);
                    if (smoke.Add(eye-cam.transform.forward*50,4,0,Color.white))
                        Debug.LogError("Smoke behind the camera was submitted");
                    for (int i=0;i<16;i++)
                        if (!smoke.Add(new Vector3(30800+i*.4f,7+i*.65f,13960-i*2),4+i*.28f,i*.8f,
                            new Color(.8f,.81f,.82f,.62f))) Debug.LogError("Visible smoke culled");
                    smoke.Submit();
                    cam.Render();
                    Read();
                    File.WriteAllBytes(Path.Combine(folder,"Smoke.png"),pixels.EncodeToPNG());
                    yield return null;
                }
            }
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(pixels);
            Application.Quit();
        }
    }
}
#endif
