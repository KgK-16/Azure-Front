using UnityEngine;

namespace AzureFront.Lab
{
    // Rows 0-11 cover 30 degrees each. Remaining rows hold markers.
    static class CompassInk
    {
        public const int Nose = 12, Course = 13, Speed = 14, Main = 15, Defence = 16, Total = 17;
        const int W = 768, H = 128;
        public static Vector2 UV(int tile, float u, float v)
        {
            float x = tile < 12 ? u : (0.5f + (u - 0.5f) * H / W);
            return new Vector2(x, (tile + v) / Total);
        }

        public static Texture2D Make()
        {
            var pixels = new byte[W * H * Total];
            int tile = 0;
            void Line(float ax, float ay, float bx, float by, float width)
            {
                var a = new Vector2(ax + W / 2, ay + H / 2);
                var b = new Vector2(bx + W / 2, by + H / 2);
                Vector2 line = b - a;
                float r = width * 0.36f;
                int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - r - 1));
                int right = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + r + 1));
                int bottom = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - r - 1));
                int top = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + r + 1));
                for (int y = bottom; y <= top; y++)
                    for (int x = left; x <= right; x++)
                    {
                        Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - a;
                        float t = Mathf.Clamp01(Vector2.Dot(p, line) / Mathf.Max(0.01f, line.sqrMagnitude));
                        float d = (p - line * t).magnitude - r;
                        if (d > .5f) continue;
                        int i = (tile * H + y) * W + x;
                        byte fill = (byte)(255 * Mathf.Clamp01(0.5f - d));
                        if (fill > pixels[i]) pixels[i] = fill;
                    }
            }

            int[] mask = { 119, 36, 93, 109, 46, 107, 123, 37, 127, 111 };
            void Digit(int n, int x)
            {
                int m = mask[n];
                if ((m & 1) != 0) Line(x - 13, 27, x + 13, 27, 8);
                if ((m & 2) != 0) Line(x - 13, 27, x - 13, 0, 8);
                if ((m & 4) != 0) Line(x + 13, 27, x + 13, 0, 8);
                if ((m & 8) != 0) Line(x - 13, 0, x + 13, 0, 8);
                if ((m & 16) != 0) Line(x - 13, 0, x - 13, -27, 8);
                if ((m & 32) != 0) Line(x + 13, 0, x + 13, -27, 8);
                if ((m & 64) != 0) Line(x - 13, -27, x + 13, -27, 8);
            }
            for (; tile < 12; tile++)
            {
                Line(-388, 0, -80, 0, 8); Line(80, 0, 388, 0, 8);
                for (int k = -3; k <= 3; k++)
                    if (k != 0) Line(128 * k, 0, 128 * k, k % 2 == 0 ? 40 : 19, 8);
                Digit(tile * 30 / 100, -46); Digit(tile * 3 % 10, 0); Digit(0, 46);
            }
            tile = Nose;
            Line(-26, -52, 0, -26, 8); Line(0, -26, 26, -52, 8);
            tile = Course;
            Line(-15, 39, 0, 54, 7); Line(0, 54, 15, 39, 7); Line(15, 39, 0, 24, 7); Line(0, 24, -15, 39, 7);
            tile = Speed;
            for (int i = 0; i < 32; i++)
            {
                float t = i * Mathf.PI / 16, t2 = (i + 1) * Mathf.PI / 16;
                Line(20 * Mathf.Cos(t), 20 * Mathf.Sin(t), 20 * Mathf.Cos(t2), 20 * Mathf.Sin(t2), 7);
            }
            Line(-49, 0, -20, 0, 7); Line(20, 0, 49, 0, 7); Line(0, 20, 0, 45, 7);
            tile = Main;
            Line(-26, 0, -8, 0, 6); Line(8, 0, 26, 0, 6); Line(0, 8, 0, 26, 6); Line(0, -26, 0, -8, 6);
            tile = Defence;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                {
                    Line(41 * x, 14 * y, 41 * x, 32 * y, 6); Line(41 * x, 32 * y, 24 * x, 32 * y, 6);
                }
            var tex = new Texture2D(W, H * Total, TextureFormat.R8, true, true)
            { name = "Spherical HUD", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            tex.SetPixelData(pixels, 0);
            tex.Apply(true, true);
            return tex;
        }
    }
}
