using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameCore.Gameplay.Cases
{
    /// <summary>Pixels of a picture, bottom row first (as Unity stores them).</summary>
    public sealed class CaseRaster
    {
        public readonly Color32[] Px; public readonly int W, H;
        public CaseRaster(Color32[] px, int w, int h) { Px = px; W = w; H = h; }

        /// <summary>The same picture without the empty air around it.</summary>
        public CaseRaster Trim()
        {
            int x0 = W, y0 = H, x1 = -1, y1 = -1;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (Px[y * W + x].a > 40) { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); }
            if (x1 < x0) return this;
            int w = x1 - x0 + 1, h = y1 - y0 + 1; var px = new Color32[w * h];
            for (int y = 0; y < h; y++) Array.Copy(Px, (y0 + y) * W + x0, px, y * w, w);
            return new CaseRaster(px, w, h);
        }

        /// <summary>Reads any texture, also one that is not marked readable. Main thread only.</summary>
        public static CaseRaster Read(Texture tex)
        {
            if (tex == null) return null;
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0, false);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            var raster = new CaseRaster(copy.GetPixels32(), tex.width, tex.height);
            if (Application.isPlaying) UnityEngine.Object.Destroy(copy); else UnityEngine.Object.DestroyImmediate(copy);
            return raster;
        }
    }

    /// <summary>The print kit made by Art/Tools/case_stamps.py: handling marks, stickers, lettering.</summary>
    public sealed class CaseStamps
    {
#pragma warning disable 0649
        [Serializable] private class File { public int size; public Stamp[] stamps; public Font[] fonts; }
        [Serializable] public class Stamp { public string name; public int x, y, w, h; public int[] text; }
        [Serializable] public class Glyph { public string c; public int x, y, w, h, ox, oy; public float adv; }
        [Serializable] public class Font
        {
            public string name; public float cap, space; public Glyph[] glyphs;
            [NonSerialized] public Dictionary<char, Glyph> Map;
        }
#pragma warning restore 0649

        public CaseRaster Sheet { get; private set; }
        private readonly Dictionary<string, Stamp> _stamps = new();
        private readonly Dictionary<string, Font> _fonts = new();

        public Stamp Get(string name) => _stamps[name];
        public Font GetFont(string name) => _fonts[name];

        public static CaseStamps Load()
        {
            var json = Resources.Load<TextAsset>("Cases/CaseStamps");
            var tex = Resources.Load<Texture2D>("Cases/CaseStamps");
            if (json == null || tex == null) return null;
            var file = JsonUtility.FromJson<File>(json.text);
            var kit = new CaseStamps { Sheet = CaseRaster.Read(tex) };
            // The list counts rows from the top, Unity counts them from the bottom.
            foreach (var s in file.stamps) { s.y = file.size - s.y - s.h; kit._stamps[s.name] = s; }
            foreach (var f in file.fonts)
            {
                f.Map = new Dictionary<char, Glyph>();
                foreach (var g in f.glyphs) { g.y = file.size - g.y - g.h; f.Map[g.c[0]] = g; }
                kit._fonts[f.name] = f;
            }
            return kit;
        }
    }

    /// <summary>One side of a case being painted. All sizes are in metres, origin bottom left. The fourth
    /// channel is how shiny the spot is (tape and stickers shine, cardboard does not). No Unity objects are
    /// touched, so sides can be painted on several threads.</summary>
    public sealed class CaseCanvas
    {
        private struct Px { public float R, G, B, S; }

        public readonly int W, H;
        public readonly float Ppm, Wm, Hm;
        private readonly Px[] _p;
        private readonly CaseStamps _kit;
        private readonly float _seed;
        private float _ox, _oy, _cos = 1f, _sin;
        private readonly Stack<(float, float, float, float)> _stack = new();

        public CaseCanvas(float wm, float hm, float ppm, CaseStamps kit, int seed)
        {
            Wm = wm; Hm = hm; _kit = kit;
            W = Mathf.Max(8, Mathf.RoundToInt(wm * ppm)); H = Mathf.Max(8, Mathf.RoundToInt(hm * ppm));
            Ppm = W / wm; _p = new Px[W * H]; _seed = (seed % 997) * 3.17f + 11f;
        }

        public void CopyTo(Color32[] dst, int dstW, int x0, int y0, int pad)
        {
            for (int y = -pad; y < H + pad; y++)
                for (int x = -pad; x < W + pad; x++)
                {
                    var p = _p[Mathf.Clamp(y, 0, H - 1) * W + Mathf.Clamp(x, 0, W - 1)];
                    dst[(y0 + y) * dstW + x0 + x] = new Color32(B(p.R), B(p.G), B(p.B), B(p.S));
                }
            static byte B(float v) => (byte)(Mathf.Clamp01(v) * 255f + .5f);
        }

        // ── where the brush is ───────────────────────────────────────────────────────────────────────────
        public void Push(float x, float y, float degrees)
        {
            _stack.Push((_ox, _oy, _cos, _sin));
            float c = Mathf.Cos(degrees * Mathf.Deg2Rad), s = Mathf.Sin(degrees * Mathf.Deg2Rad);
            (float nx, float ny) = (_ox + x * _cos - y * _sin, _oy + x * _sin + y * _cos);
            (_cos, _sin) = (_cos * c - _sin * s, _sin * c + _cos * s);
            _ox = nx; _oy = ny;
        }

        public void Pop() => (_ox, _oy, _cos, _sin) = _stack.Pop();

        private delegate float Cover(float lx, float ly, ref Color c);

        private void Each(float x0, float y0, float x1, float y1, float smooth, Cover f)
        {
            float px = 1f / Ppm; x0 -= px; y0 -= px; x1 += px; y1 += px;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int k = 0; k < 4; k++)
            {
                float lx = (k & 1) == 0 ? x0 : x1, ly = k < 2 ? y0 : y1;
                float cx = _ox + lx * _cos - ly * _sin, cy = _oy + lx * _sin + ly * _cos;
                minX = Mathf.Min(minX, cx); maxX = Mathf.Max(maxX, cx); minY = Mathf.Min(minY, cy); maxY = Mathf.Max(maxY, cy);
            }
            int ix0 = Mathf.Max(0, (int)(minX * Ppm)), ix1 = Mathf.Min(W - 1, (int)(maxX * Ppm) + 1);
            int iy0 = Mathf.Max(0, (int)(minY * Ppm)), iy1 = Mathf.Min(H - 1, (int)(maxY * Ppm) + 1);
            for (int y = iy0; y <= iy1; y++)
                for (int x = ix0; x <= ix1; x++)
                {
                    float dx = (x + .5f) * px - _ox, dy = (y + .5f) * px - _oy;
                    float lx = dx * _cos + dy * _sin, ly = -dx * _sin + dy * _cos;
                    if (lx < x0 || lx > x1 || ly < y0 || ly > y1) continue;
                    Color c = Color.white;
                    float a = f(lx, ly, ref c);
                    if (a <= 0f) continue;
                    if (a > 1f) a = 1f;
                    ref var p = ref _p[y * W + x];
                    p.R += (c.r - p.R) * a; p.G += (c.g - p.G) * a; p.B += (c.b - p.B) * a;
                    if (smooth >= 0f) p.S += (smooth - p.S) * a;
                }
        }

        // ── cardboard ────────────────────────────────────────────────────────────────────────────────────
        public float Noise(float x, float y, float perMetre) =>
            Mathf.PerlinNoise(_seed + x * perMetre + 50f, _seed * .7f + y * perMetre + 50f) - .5f;

        /// <summary>Plain board: blotches, paper fibres, the ribs showing through, a few flecks.</summary>
        public void Board(Color board, bool white, int seed)
        {
            var rnd = new System.Random(seed);
            float amount = white ? .55f : 1f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float mx = (x + .5f) / Ppm, my = (y + .5f) / Ppm;
                    float v = Noise(mx, my, 9f) * .13f + Noise(mx + 3f, my, 34f) * .07f;
                    v += (Mathf.PerlinNoise(_seed + mx * 60f, _seed + my * 700f) - .5f) * .07f;
                    v += Mathf.Sin(mx * 2f * Mathf.PI / .0075f) * .011f;
                    v += ((float)rnd.NextDouble() - .5f) * .035f;
                    v = 1f + v * amount;
                    float warm = Noise(mx + 9f, my + 4f, 6f) * .05f * amount;
                    _p[y * W + x] = new Px { R = board.r * v * (1f + warm), G = board.g * v, B = board.b * v * (1f - warm), S = .1f };
                }
            for (int k = (int)(Wm * Hm * 1500f); k > 0; k--)
                Disc((float)rnd.NextDouble() * Wm, (float)rnd.NextDouble() * Hm, .0004f + (float)rnd.NextDouble() * .0006f, board * .62f, .35f, -1f);
        }

        /// <summary>Last pass: rubbed corners, a darker rim where cases touch, one or two scuffs.</summary>
        public void Age(Color board, int seed)
        {
            var rnd = new System.Random(seed ^ 0x5a5a);
            for (int k = rnd.Next(1, 4); k > 0; k--)
            {
                float x = (float)rnd.NextDouble() * Wm, y = (float)rnd.NextDouble() * Hm, len = .02f + (float)rnd.NextDouble() * .05f;
                bool light = rnd.Next(2) == 0;
                Push(x, y, rnd.Next(-35, 36));
                Each(-len, -.004f, len, .004f, -1f, (float lx, float ly, ref Color c) =>
                {
                    c = light ? Color.Lerp(board, Color.white, .35f) : board * .6f;
                    float t = 1f - Mathf.Abs(lx) / len;
                    return t * Mathf.Clamp01(1f - Mathf.Abs(ly) / .004f) * Mathf.Clamp01(Noise(lx + x, ly * 6f + y, 160f) * 3f + .3f) * .22f;
                });
                Pop();
            }
            Color worn = Color.Lerp(board, new Color(.93f, .88f, .78f), .45f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float mx = (x + .5f) / Ppm, my = (y + .5f) / Ppm;
                    float ex = Mathf.Min(mx, Wm - mx), ey = Mathf.Min(my, Hm - my), e = Mathf.Min(ex, ey);
                    if (e > .02f) continue;
                    ref var p = ref _p[y * W + x];
                    float dark = 1f - .17f * Mathf.Pow(1f - e / .02f, 2f);
                    p.R *= dark; p.G *= dark; p.B *= dark;
                    float corner = Mathf.Clamp01(1f - (ex + ey) / .022f);
                    float rub = Mathf.Clamp01(1f - e / (.0028f + corner * .005f)) * Mathf.Clamp01(.45f + Noise(mx, my, 70f) * 2.2f + corner);
                    rub *= .6f;
                    p.R += (worn.r - p.R) * rub; p.G += (worn.g - p.G) * rub; p.B += (worn.b - p.B) * rub; p.S += (.1f - p.S) * rub;
                }
        }

        /// <summary>Every pixel from a rule: 0..1 across, 0..1 up; the colour's alpha is how shiny it is.</summary>
        public void Fill(Func<float, float, Color> rule)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++) { var c = rule((x + .5f) / W, (y + .5f) / H); _p[y * W + x] = new Px { R = c.r, G = c.g, B = c.b, S = c.a }; }
        }

        // ── shapes ───────────────────────────────────────────────────────────────────────────────────────
        /// <param name="ink">0 = solid, up to 1 = thin, patchy print.</param>
        public void Box(float cx, float cy, float w, float h, float r, Color col, float alpha, float smooth, float ink = 0f, float soft = 0f)
        {
            float hx = w / 2f, hy = h / 2f; r = Mathf.Min(r, Mathf.Min(hx, hy));
            float edge = Mathf.Max(soft * Ppm, 1f);
            Each(cx - hx - soft, cy - hy - soft, cx + hx + soft, cy + hy + soft, smooth, (float x, float y, ref Color c) =>
            {
                c = col;
                float qx = Mathf.Abs(x - cx) - hx + r, qy = Mathf.Abs(y - cy) - hy + r;
                float d = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f)) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                return Mathf.Clamp01(.5f - d * Ppm / edge) * alpha * Patchy(x, y, ink);
            });
        }

        public void Disc(float cx, float cy, float r, Color col, float alpha, float smooth, float ink = 0f, float hole = 0f) =>
            Each(cx - r, cy - r, cx + r, cy + r, smooth, (float x, float y, ref Color c) =>
            {
                c = col;
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                return Mathf.Clamp01(.5f - (d - r) * Ppm) * Mathf.Clamp01(.5f + (d - hole) * Ppm) * alpha * Patchy(x, y, ink);
            });

        private float Patchy(float x, float y, float ink)
        {
            if (ink <= 0f) return 1f;
            float n = Noise(x + _ox, y + _oy, 28f) + Noise(x, y + 7f, 420f) * .7f;
            return 1f - ink * Mathf.Clamp01(.22f - n * 1.3f);
        }

        /// <summary>A strip of tape along local X: see-through if its colour is, with creases and a torn end.</summary>
        public void Tape(float x0, float x1, float cy, float width, Color col, float shine, bool torn)
        {
            float hw = width / 2f;
            // the strip lifts the light a little: thin shadow around it
            Box((x0 + x1) / 2f, cy, x1 - x0, width + .002f, 0f, Color.black, .13f, -1f, 0f, .0015f);
            Each(x0, cy - hw, x1, cy + hw, shine, (float x, float y, ref Color c) =>
            {
                float t = Mathf.Abs(y - cy) / hw;
                float end = torn ? x1 - .0025f - Mathf.PingPong(y * .9f, .0022f) : x1;
                float a = Mathf.Clamp01(.5f + (end - x) * Ppm) * Mathf.Clamp01(.5f + (hw - Mathf.Abs(y - cy)) * Ppm);
                float v = 1f + Noise(x * .15f, y * 5f, 90f) * .16f + Noise(x, y, 45f) * .06f;
                float bubble = Mathf.Clamp01(Noise(x, y + 2f, 55f) * 4f - .9f) * .12f;
                if (t > .9f) v *= .94f;
                c = new Color(col.r * v + bubble, col.g * v + bubble, col.b * v + bubble);
                return a * col.a;
            });
        }

        // ── pictures, marks and lettering ────────────────────────────────────────────────────────────────
        public void Picture(CaseRaster src, float cx, float cy, float w, float h, float alpha, float smooth) =>
            Image(src, 0, 0, src.W, src.H, cx, cy, w, h, null, alpha, smooth, 0f);

        /// <summary>The outline of a picture in one colour (its shadow on the board).</summary>
        public void Silhouette(CaseRaster src, float cx, float cy, float w, float h, Color col, float alpha) =>
            Image(src, 0, 0, src.W, src.H, cx, cy, w, h, col, alpha, -1f, 0f);

        public void Mark(string name, float cx, float cy, float size, Color ink, float alpha = .9f)
        {
            var s = _kit.Get(name);
            Image(_kit.Sheet, s.x, s.y, s.w, s.h, cx, cy, size, size, ink, alpha, .16f, .5f);
        }

        public static float Aspect(CaseStamps.Stamp s) => (float)s.w / s.h;
        public CaseStamps.Stamp Stamp(string name) => _kit.Get(name);

        public void Sticker(string name, float cx, float cy, float w, string text)
        {
            var s = _kit.Get(name); float h = w / Aspect(s);
            if (name != "L_qc") Box(cx + .0008f, cy - .0012f, w, h, .003f, Color.black, .25f, -1f, 0f, .003f);
            Image(_kit.Sheet, s.x, s.y, s.w, s.h, cx, cy, w, h, null, 1f, .34f, 0f);
            if (s.text == null || s.text.Length < 4 || string.IsNullOrEmpty(text)) return;
            float k = w / s.w;
            Block("block", text, cx - w / 2f + (s.text[0] + s.text[2] / 2f) * k, cy + h / 2f - (s.text[1] + s.text[3] / 2f) * k,
                s.text[2] * k, s.text[3] * k * .86f, new Color(.15f, .14f, .14f), 1f, 0f);
        }

        private void Image(CaseRaster src, int sx, int sy, int sw, int sh, float cx, float cy, float w, float h, Color? tint, float alpha, float smooth, float ink)
        {
            float x0 = cx - w / 2f, y0 = cy - h / 2f, kx = sw / w, ky = sh / h;
            int n = Mathf.Clamp(Mathf.CeilToInt(kx / Ppm), 1, 8);
            float step = 1f / (Ppm * n);
            Each(x0, y0, x0 + w, y0 + h, smooth, (float x, float y, ref Color c) =>
            {
                float r = 0, g = 0, b = 0, a = 0;
                for (int j = 0; j < n; j++)
                    for (int i = 0; i < n; i++)
                    {
                        float u = (x + (i - (n - 1) / 2f) * step - x0) * kx - .5f, v = (y + (j - (n - 1) / 2f) * step - y0) * ky - .5f;
                        int iu = Mathf.FloorToInt(u), iv = Mathf.FloorToInt(v); float fu = u - iu, fv = v - iv;
                        Add(iu, iv, (1 - fu) * (1 - fv)); Add(iu + 1, iv, fu * (1 - fv)); Add(iu, iv + 1, (1 - fu) * fv); Add(iu + 1, iv + 1, fu * fv);
                    }
                if (a <= .001f) return 0f;
                c = tint ?? new Color(r / a, g / a, b / a);
                return a / (n * n) * alpha * Patchy(x, y, ink);

                void Add(int iu, int iv, float wgt)
                {
                    if (iu < 0 || iv < 0 || iu >= sw || iv >= sh) return;
                    var q = src.Px[(sy + iv) * src.W + sx + iu];
                    float qa = q.a / 255f * wgt; a += qa; r += q.r / 255f * qa; g += q.g / 255f * qa; b += q.b / 255f * qa;
                }
            });
        }

        public float Width(string font, string text, float cap)
        {
            var f = _kit.GetFont(font); float w = 0f;
            foreach (char ch in text) w += f.Map.TryGetValue(ch, out var g) ? g.adv : f.space;
            return w * cap / f.cap;
        }

        /// <summary>One line, centred on cx, letters <paramref name="cap"/> metres tall, base line at y.</summary>
        public void Line(string font, string text, float cx, float y, float cap, Color ink, float alpha = .92f, float worn = .5f)
        {
            var f = _kit.GetFont(font); float k = cap / f.cap, x = cx - Width(font, text, cap) / 2f;
            foreach (char ch in text)
            {
                if (!f.Map.TryGetValue(ch, out var g)) { x += f.space * k; continue; }
                Image(_kit.Sheet, g.x, g.y, g.w, g.h, x + (g.ox + g.w / 2f) * k, y + (g.oy + g.h / 2f) * k, g.w * k, g.h * k, ink, alpha, .16f, worn);
                x += g.adv * k;
            }
        }

        /// <summary>Text as big as it goes inside w x h, on as many lines as makes it biggest. Centred.</summary>
        public void Block(string font, string text, float cx, float cy, float w, float h, Color ink, float alpha = .92f, float worn = .5f, float maxCap = 1f)
        {
            var words = Clean(text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return;
            const float lead = 1.32f;
            List<string> best = null; float bestCap = 0f;
            for (int lines = 1; lines <= Mathf.Min(words.Length, 4); lines++)
            {
                var split = Split(font, words, lines); float widest = 0f;
                foreach (var s in split) widest = Mathf.Max(widest, Width(font, s, 1f));
                float cap = Mathf.Min(w / widest, h / (1f + (split.Count - 1) * lead), maxCap);
                if (cap > bestCap * 1.05f) { bestCap = cap; best = split; }
            }
            float y = cy + (bestCap * (1f + (best.Count - 1) * lead)) / 2f - bestCap;
            foreach (var s in best) { Line(font, s, cx, y, bestCap, ink, alpha, worn); y -= bestCap * lead; }
        }

        private List<string> Split(string font, string[] words, int lines)
        {
            // the narrowest width at which the words still fit on that many lines
            float lo = 0f, hi = Width(font, string.Join(" ", words), 1f) + .01f;
            foreach (var s in words) lo = Mathf.Max(lo, Width(font, s, 1f));
            for (int k = 0; k < 12; k++) { float mid = (lo + hi) / 2f; if (Wrap(mid).Count <= lines) hi = mid; else lo = mid; }
            return Wrap(hi + .001f);

            List<string> Wrap(float max)
            {
                var list = new List<string>(); string cur = words[0];
                for (int i = 1; i < words.Length; i++)
                {
                    string next = cur + " " + words[i];
                    if (Width(font, next, 1f) <= max) cur = next; else { list.Add(cur); cur = words[i]; }
                }
                list.Add(cur); return list;
            }
        }

        private static string Clean(string s) => (s ?? "").Trim().ToUpperInvariant();
    }
}
