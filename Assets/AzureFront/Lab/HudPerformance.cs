using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    // One instance per UI document. Shares no state with flight or simulated time.
    internal sealed class HudPerformance : MonoBehaviour
    {
        const string Preference = "AzureFront.Performance";
        const int Width = 394;
        static readonly string[] Names = { "OFF", "FPS", "DETAILED" };
        readonly float[] peaks = new float[50];
        VisualElement box, graph;
        Label fps, frame, maximum, gameCpu, gameGpu, gameRam, pcCpu, pcGpu, pcRam;
        public Label ValueLabel;
        public string Caption => Names[mode];
        HudSystemLoad system;
        int firstFrame, mode, frames, width, height;
        long bucket;
        double start, previous;
        bool menu, probe;

        Label Field(int x, int y, int w, int size, Color color)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            var s = label.style;
            s.position = Position.Absolute;
            s.left = x; s.top = y; s.width = w; s.height = size + 5;
            s.marginTop = s.marginBottom = s.marginLeft = s.marginRight = 0;
            s.paddingTop = s.paddingBottom = s.paddingLeft = s.paddingRight = 0;
            s.unityTextAlign = TextAnchor.MiddleLeft;
            s.fontSize = size;
            s.color = color;
            box.Add(label);
            return label;
        }

        HudActions actions;
        public void Attach(VisualElement root, bool inMenu)
        {
            // UI Toolkit requires a live Unity context during element creation.
            box = new VisualElement { name = "performancePanel" };
            graph = new VisualElement();
            actions = GetComponentInParent<HudActions>();
            menu = inMenu;
            probe = Array.Exists(Environment.GetCommandLineArgs(), a => a.StartsWith("-af") && a.EndsWith("Probe"));
            box.pickingMode = graph.pickingMode = PickingMode.Ignore;
            box.style.position = Position.Absolute;
            box.style.backgroundColor = new Color(.018f, .06f, .085f, .88f);
            box.style.transformOrigin = new TransformOrigin(0, 0);
            root.Add(box);
            var green = new Color(.62f, 1, .48f);
            var soft = new Color(.75f, .86f, .91f);
            fps = Field(11, 4, 110, 18, green);
            frame = Field(116, 6, 120, 15, Color.white);
            maximum = Field(228, 6, 164, 15, soft);
            graph.style.position = Position.Absolute;
            graph.style.left = 12; graph.style.top = 31;
            graph.style.width = 370; graph.style.height = 24;
            graph.generateVisualContent += Plot;
            box.Add(graph);
            Field(11, 59, 64, 14, green).text = "GAME";
            Field(11, 78, 64, 14, soft).text = "PC";
            gameCpu = Field(69, 59, 82, 14, Color.white);
            pcCpu = Field(69, 78, 82, 14, Color.white);
            gameGpu = Field(151, 59, 110, 14, Color.white);
            pcGpu = Field(151, 78, 110, 14, Color.white);
            gameRam = Field(261, 59, 132, 14, Color.white);
            pcRam = Field(261, 78, 132, 14, Color.white);
            Show(probe ? 0 : Mathf.Clamp(PlayerPrefs.GetInt(Preference), 0, 2));
#if UNITY_EDITOR || AF_DIAGNOSTICS
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-afPerformanceProbe") >= 0)
                ProbeHooks.Performance(gameObject);
#endif
        }

        public void Cycle()
        {
            Show((mode + 1) % 3);
            if (!probe) PlayerPrefs.SetInt(Preference, mode);
        }

        void Show(int value)
        {
            mode = value;
            firstFrame = Time.frameCount;
            if (ValueLabel != null) ValueLabel.text = Caption;
            system?.Dispose();
            system = null;
            box.style.display = mode == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (mode == 0) return;
            foreach (var child in box.Children())
                child.style.display = child == fps || mode == 2 ? DisplayStyle.Flex : DisplayStyle.None;
            fps.text = "-- FPS";
            box.style.width = mode == 2 ? Width : 119;
            box.style.height = mode == 2 ? 103 : 32;
            Layout();
            if (mode == 2)
            {
                system = new HudSystemLoad();
                frame.text = maximum.text = "";
                gameCpu.text = gameGpu.text = gameRam.text = pcCpu.text = pcGpu.text = pcRam.text = "--";
                Array.Clear(peaks, 0, peaks.Length);
                graph.MarkDirtyRepaint();
            }
            start = previous = Time.realtimeSinceStartupAsDouble;
            bucket = (long)(start * 10);
            frames = 0;
        }

        void Layout()
        {
            width = Screen.width;
            height = Screen.height;
            float scale = Mathf.Min(width / 1360f, height / 760f);
            box.style.scale = new Scale(new Vector3(scale, scale, 1));
            box.style.left = menu ? width - ((mode == 2 ? Width : 119) + 24) * scale : 30 * scale;
            box.style.top = (menu ? 22 : 78) * scale;
        }

        void Update()
        {
            if (actions.Pressed("Performance")) Cycle();
            if (mode == 0) return;
            if (Screen.width != width || Screen.height != height) Layout();
            double now = Time.realtimeSinceStartupAsDouble;
            if (Time.frameCount == firstFrame) { start = previous = now; return; }
            frames++;
            if (mode == 2)
            {
                long next = (long)(now * 10);
                bucket = Math.Max(bucket, next - peaks.Length);
                while (bucket < next) peaks[++bucket % peaks.Length] = 0;
                int index = (int)(bucket % peaks.Length);
                peaks[index] = Math.Max(peaks[index], (float)((now - previous) * 1000));
            }
            previous = now;
            double seconds = now - start;
            if (seconds < .5) return;
            fps.text = $"{frames / seconds:F0} FPS";
            if (mode == 2)
            {
                float peak = 0;
                foreach (float v in peaks) peak = Math.Max(peak, v);
                frame.text = $"{seconds * 1000 / frames:F1} MS";
                maximum.text = $"MAX 5S   {peak:F1} MS";
                graph.MarkDirtyRepaint();
                system.Sample();
                gameCpu.text = "CPU " + system.GameCpu;
                pcCpu.text = "CPU " + system.SystemCpu;
                gameGpu.text = "GPU 3D " + system.GameGraphics;
                pcGpu.text = "GPU 3D " + system.Graphics;
                gameRam.text = "RAM " + system.GameRam + " GiB";
                pcRam.text = "RAM " + system.SystemRam + " GiB";
            }
            frames = 0;
            start = now;
        }

        void Plot(MeshGenerationContext ctx)
        {
            var pen = ctx.painter2D;
            pen.lineWidth = 5.8f;
            for (int i = 0; i < peaks.Length; i++)
            {
                float ms = peaks[(bucket + 1 + i) % peaks.Length];
                if (ms <= 0) continue;
                float x = 3.7f + i * 7.4f;
                pen.strokeColor = ms > 33.34f ? new Color(1, .46f, .28f) : ms > 16.67f ?
                    new Color(1, .8f, .39f) : new Color(.49f, .93f, .77f);
                pen.BeginPath();
                pen.MoveTo(new Vector2(x, 24));
                pen.LineTo(new Vector2(x, 24 - Mathf.Clamp(ms * .65f, 1, 24)));
                pen.Stroke();
            }
        }

        void OnDestroy() => system?.Dispose();
    }
}
