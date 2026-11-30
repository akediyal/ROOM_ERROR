using System;
using UnityEngine;

namespace RoomError
{
    /// <summary>Procedurally drawn UI sprites and textures (no image assets).</summary>
    public static class Sprites
    {
        static Sprite crosshair, grid, room, eye, ring;

        static Texture2D Tex(int size, Func<float, float, float> alpha)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2 - 1, v = (y + 0.5f) / size * 2 - 1;
                    byte a = (byte)(Mathf.Clamp01(alpha(u, v)) * 255);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        static Sprite S(Texture2D t) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100);

        static float Line(float d, float w) => Mathf.Clamp01((w - Mathf.Abs(d)) * 40f);

        /// <summary>Measurement-style crosshair: open ring with four ticks and a centre dot.</summary>
        public static Sprite Crosshair => crosshair ??= S(Tex(128, (u, v) =>
        {
            float r = Mathf.Sqrt(u * u + v * v);
            float ringA = Line(r - 0.62f, 0.035f) * ((Mathf.Abs(u) > 0.2f && Mathf.Abs(v) > 0.2f) ? 1 : 0);
            float ticks = (Line(u, 0.03f) * (Mathf.Abs(v) > 0.72f && Mathf.Abs(v) < 0.98f ? 1 : 0)) + (Line(v, 0.03f) * (Mathf.Abs(u) > 0.72f && Mathf.Abs(u) < 0.98f ? 1 : 0));
            float dot = Line(r, 0.07f);
            return ringA + ticks + dot;
        }));

        public static Sprite Ring => ring ??= S(Tex(128, (u, v) => Line(Mathf.Sqrt(u * u + v * v) - 0.85f, 0.08f)));

        public static Sprite GridIcon => grid ??= S(Tex(96, (u, v) =>
        {
            float a = 0;
            for (int i = -2; i <= 2; i++) { a += Line(u - i * 0.42f, 0.04f) * (Mathf.Abs(v) < 0.86f ? 1 : 0); a += Line(v - i * 0.42f, 0.04f) * (Mathf.Abs(u) < 0.86f ? 1 : 0); }
            bool piece = u > -0.84f && u < 0.0f && v > 0.0f && v < 0.84f;
            return a * 0.7f + (piece ? 1 : 0);
        }));

        public static Sprite RoomIcon => room ??= S(Tex(96, (u, v) =>
        {
            float walls = Line(u + 0.85f, 0.06f) * (v > -0.85f ? 1 : 0) + Line(v + 0.85f, 0.06f) * (u > -0.85f ? 1 : 0) + Line(u - v - 0.0f, 0.05f) * (u > -0.1f && u < 0.85f ? 0.6f : 0);
            bool sofa = u > -0.6f && u < 0.3f && v > -0.6f && v < -0.25f;
            bool chair = u > 0.2f && u < 0.55f && v > 0.25f && v < 0.6f;
            return walls + (sofa || chair ? 1 : 0);
        }));

        public static Sprite EyeIcon => eye ??= S(Tex(96, (u, v) =>
        {
            float lid = Mathf.Abs(v) - (0.55f - u * u * 0.55f);
            float outline = Line(lid, 0.05f) * (Mathf.Abs(u) < 0.98f ? 1 : 0);
            float pupil = Mathf.Sqrt(u * u + v * v) < 0.25f ? 1 : 0;
            return outline + pupil;
        }));

        /// <summary>Showroom canvas surface: carpet-tile noise, cell grid, heavier line every 5 cells.</summary>
        public static Texture2D BoardTexture(int w, int d, int ppc = 48)
        {
            int tw = w * ppc, th = d * ppc;
            var t = new Texture2D(tw, th, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color32[tw * th];
            var baseA = Palette.Hex("CFC8BA");
            var baseB = Palette.Hex("C7C0B1");
            var lineC = Palette.Hex("8E9AAB");
            var line5 = Palette.Hex("5E6C82");
            var rng = new System.Random(w * 31 + d);
            for (int y = 0; y < th; y++)
                for (int x = 0; x < tw; x++)
                {
                    int cx = x / ppc, cy = y / ppc;
                    var c = ((cx + cy) & 1) == 0 ? baseA : baseB;
                    float n = (float)rng.NextDouble() * 0.05f - 0.025f;
                    c = new Color(c.r + n, c.g + n, c.b + n);
                    int lx = x % ppc, ly = y % ppc;
                    bool edge = lx == 0 || ly == 0 || lx == ppc - 1 || ly == ppc - 1;
                    bool five = (lx < 2 && cx % 5 == 0) || (ly < 2 && cy % 5 == 0);
                    if (five) c = Color.Lerp(c, line5, 0.75f);
                    else if (edge) c = Color.Lerp(c, lineC, 0.55f);
                    // tiny cross at each cell centre: drafting registration marks
                    if ((Mathf.Abs(lx - ppc / 2) < 1 && Mathf.Abs(ly - ppc / 2) < 4) || (Mathf.Abs(ly - ppc / 2) < 1 && Mathf.Abs(lx - ppc / 2) < 4)) c = Color.Lerp(c, lineC, 0.5f);
                    px[y * tw + x] = c;
                }
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        /// <summary>Diagonal hazard stripes for fixtures and floor markings.</summary>
        public static Texture2D Stripes(Color a, Color b, int size = 64)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = ((x + y) / (size / 4)) % 2 == 0 ? a : b;
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        /// <summary>Soft radial glow for fake light halos and particles.</summary>
        public static Texture2D Glow(int size = 64)
        {
            var t = Tex(size, (u, v) => { float r = Mathf.Sqrt(u * u + v * v); return Mathf.Pow(Mathf.Clamp01(1 - r), 2.2f); });
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }
    }
}
