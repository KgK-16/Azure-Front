using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AzureFront.Lab
{
    public sealed partial class MainMenu
    {
        const string VideoKey = "AzureFront.Display.v1";
        static readonly FullScreenMode[] Modes = {
            FullScreenMode.ExclusiveFullScreen, FullScreenMode.FullScreenWindow, FullScreenMode.Windowed
        };
        static readonly string[] Names = { "Fullscreen", "Borderless", "Windowed" };

        [Serializable]
        struct Video
        {
            public FullScreenMode mode;
            public int width, height;
            public uint numerator, denominator;
            public RefreshRate Rate => new() { numerator = numerator, denominator = denominator };
            public string Size => $"{width} x {height}";
            public static Video Current()
            {
                var rate = Screen.currentResolution.refreshRateRatio;
                return new Video
                {
                    mode = Screen.fullScreenMode,
                    width = Screen.width,
                    height = Screen.height,
                    numerator = rate.numerator,
                    denominator = rate.denominator
                };
            }

            public void Set()
            {
                Screen.SetResolution(width, height, mode, mode == FullScreenMode.ExclusiveFullScreen ? Rate : default);
            }
        }

        Video proposed, previous;
        readonly List<Vector2Int> sizes = new();
        readonly List<RefreshRate> rates = new();
        Label confirmation;
        float deadline;

        public static void RestoreDisplay(string[] args)
        {
            if (Application.isEditor || Application.isBatchMode || !PlayerPrefs.HasKey(VideoKey) ||
                Array.Exists(args, a => a.StartsWith("-screen-") || a.StartsWith("-af") && a.EndsWith("Probe"))) return;
            try
            {
                var video = JsonUtility.FromJson<Video>(PlayerPrefs.GetString(VideoKey));
                if (Array.IndexOf(Modes, video.mode) < 0 || video.denominator == 0) return;
                foreach (var r in Screen.resolutions)
                {
                    if (r.width != video.width || r.height != video.height) continue;
                    if (video.mode == FullScreenMode.ExclusiveFullScreen &&
                        Math.Abs(r.refreshRateRatio.value - video.Rate.value) > .01) continue;
                    video.Set();
                    return;
                }
            }
            catch (ArgumentException) { }
        }

        void DisplayPage()
        {
            proposed = Video.Current();
            sizes.Clear();
            foreach (var r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (!sizes.Contains(size)) sizes.Add(size);
            }
            if (sizes.Count == 0) sizes.Add(new Vector2Int(Screen.width, Screen.height));
            sizes.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            if (!sizes.Contains(new Vector2Int(proposed.width, proposed.height)))
            {
                var desktop = Screen.currentResolution;
                proposed.width = desktop.width;
                proposed.height = desktop.height;
            }
            ShowVideo();
        }

        void Selector(string id, string label, string value, Action<int> change)
        {
            var row = new VisualElement();
            row.AddToClassList("choice");
            row.Add(new Label(label));
            row.Add(new Button(() => change(-1)) { text = "<", name = id + "Prev" });
            var current = new Label(value) { name = id };
            current.AddToClassList("value");
            row.Add(current);
            row.Add(new Button(() => change(1)) { text = ">", name = id + "Next" });
            page.Add(row);
        }

        static int Cycle(int index, int direction, int count) => (index + direction + count) % count;

        void ShowVideo()
        {
            Page("DISPLAY", Settings);
            Selector("mode", "Mode", Names[Math.Max(0, Array.IndexOf(Modes, proposed.mode))], d =>
            {
                proposed.mode = Modes[Cycle(Array.IndexOf(Modes, proposed.mode), d, Modes.Length)];
                ShowVideo();
            });
            Selector("resolution", "Resolution", proposed.Size, d =>
            {
                int i = sizes.IndexOf(new Vector2Int(proposed.width, proposed.height));
                var size = sizes[Cycle(i, d, sizes.Count)];
                proposed.width = size.x;
                proposed.height = size.y;
                ShowVideo();
            });
            rates.Clear();
            foreach (var r in Screen.resolutions)
            {
                if (r.width != proposed.width || r.height != proposed.height) continue;
                var rate = r.refreshRateRatio;
                if (rate.denominator != 0 && !rates.Exists(x => Math.Abs(x.value - rate.value) < .01)) rates.Add(rate);
            }
            rates.Sort((a, b) => a.value.CompareTo(b.value));
            if (proposed.mode == FullScreenMode.ExclusiveFullScreen && rates.Count > 0)
            {
                int index = rates.FindIndex(r => Math.Abs(r.value - proposed.Rate.value) < .01);
                if (index < 0) index = rates.Count - 1;
                void Rate(int i)
                {
                    proposed.numerator = rates[i].numerator;
                    proposed.denominator = rates[i].denominator;
                }
                Rate(index);
                Selector("refresh", "Refresh", $"{proposed.Rate.value:0.##} Hz", d =>
                {
                    Rate(Cycle(index, d, rates.Count));
                    ShowVideo();
                });
            }
            else
            {
                var note = new Label(proposed.mode == FullScreenMode.FullScreenWindow ?
                    "Desktop refresh   /   Scaled to fit" : "Desktop refresh");
                note.AddToClassList("videoNote");
                page.Add(note);
            }
            Selector("aa", "Anti-aliasing", WorldRendering.Label, direction =>
            {
                WorldRendering.Cycle(direction);
                ShowVideo();
            });
            Option("applyVideo", "Apply", ApplyVideo);
            Option("back", "Back", Settings, "ESC");
        }

        void ApplyVideo()
        {
            previous = Video.Current();
            proposed.Set();
            deadline = Time.realtimeSinceStartup + 15;
            Page("KEEP DISPLAY SETTINGS?", Revert);
            confirmation = new Label();
            confirmation.AddToClassList("videoNote");
            page.Add(confirmation);
            Option("keep", "Keep", () =>
            {
                var actual = Video.Current();
                PlayerPrefs.SetString(VideoKey, JsonUtility.ToJson(actual));
                PlayerPrefs.Save();
                confirmation = null;
                Settings();
            });
            Option("revert", "Revert", Revert, "ESC");
        }

        void Revert()
        {
            previous.Set();
            confirmation = null;
            Settings();
        }

        void CheckVideo()
        {
            if (confirmation == null) return;
            int seconds = Mathf.CeilToInt(deadline - Time.realtimeSinceStartup);
            if (seconds <= 0) { Revert(); return; }
            var current = Video.Current();
            int i = Array.IndexOf(Modes, current.mode);
            string mode = i < 0 ? current.mode.ToString() : Names[i];
            section.text = current.mode == proposed.mode ? "KEEP DISPLAY SETTINGS?" : "MODE UNAVAILABLE";
            confirmation.text = $"{mode}   {current.Size}\n{current.Rate.value:0.##} Hz   /   Revert in {seconds} s";
        }
    }
}
