#if UNITY_EDITOR || AF_DIAGNOSTICS
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    // Render UI Toolkit separately because a hidden player can skip presentation.
    internal sealed class PerformanceProbe : MonoBehaviour
    {
        static void Submit(Button button)
        {
            using var e = NavigationSubmitEvent.GetPooled();
            e.target = button;
            button.SendEvent(e);
        }

        IEnumerator Start()
        {
            var doc = GetComponent<UIDocument>();
            var root = doc.rootVisualElement;
            var panel = root.Q("performancePanel");
            var monitor = GetComponent<HudPerformance>();
            Application.targetFrameRate = 100;
            var camera = Camera.main;
            var scene = new RenderTexture(Screen.width, Screen.height, 24);
            camera.targetTexture = scene;
            camera.enabled = false;
            var target = new RenderTexture(Screen.width, Screen.height, 24);
            doc.panelSettings.targetTexture = target;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keys = InputSystem.AddDevice<Keyboard>();
            InputSystem.EnableDevice(keys);
            yield return new WaitForSecondsRealtime(.5f);
            var menu = root.Q<Button>("settingsPage");
            bool ok = monitor.Caption == "OFF";
            if (menu != null) Submit(menu);
            yield return null;
            if (menu != null) Submit(root.Q<Button>("performance"));
            else monitor.Cycle();
            yield return new WaitForSecondsRealtime(.8f);
            ok &= monitor.Caption == "FPS" && panel.Q<Label>().text != "-- FPS";
            Debug.Log("[AF PERFORMANCE] compact " + panel.Q<Label>().text);
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.F5));
            yield return new WaitForSecondsRealtime(.15f);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            double start = Time.realtimeSinceStartupAsDouble;
            while (Time.realtimeSinceStartupAsDouble - start < 5.5)
            {
                camera.Render();
                yield return null;
            }
            camera.targetTexture = null;
            camera.enabled = true;
            Destroy(scene);
            ok &= monitor.Caption == "DETAILED" && panel.resolvedStyle.display == DisplayStyle.Flex;
            if (menu != null)
                ok &= monitor.ValueLabel.text == monitor.Caption &&
                    root.Q<Button>("back").worldBound.yMax < root.Q("release").worldBound.yMin;
            panel.Query<Label>().ForEach(label => Debug.Log($"[AF PERFORMANCE] {label.text} at {label.worldBound}"));
            string shot = Path.Combine(Application.temporaryCachePath, "LabProbe");
            Directory.CreateDirectory(shot);
            var prev = RenderTexture.active;
            RenderTexture.active = target;
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(shot, menu == null ? "monitor-flight.png" : "monitor-menu.png"), pixels.EncodeToPNG());
            RenderTexture.active = prev;
            Destroy(pixels);
            doc.panelSettings.targetTexture = null;
            Destroy(target);
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.F5));
            yield return new WaitForSecondsRealtime(.15f);
            ok &= monitor.Caption == "OFF" && panel.resolvedStyle.display == DisplayStyle.None;
            InputSystem.RemoveDevice(keys);
            Debug.Log("[AF PERFORMANCE] " + (ok ? "PASS" : "FAIL"));
            Application.Quit(ok ? 0 : 1);
        }
    }
}
#endif
