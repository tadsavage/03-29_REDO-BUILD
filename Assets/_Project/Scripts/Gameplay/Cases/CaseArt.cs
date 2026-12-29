using System;
using UnityEngine;

namespace GameCore.Gameplay.Cases
{
    /// <summary>Paints the cardboard cases: board, print, the item's picture, stickers and tape. Opposite sides
    /// carry the same print, as on real boxes, so a case has three panels: X side (seen from +X / -X, runs along
    /// the length), Z side and top.</summary>
    public static class CaseArt
    {
        private static readonly string[] Slogans =
        {
            "FRAGILE", "FRAGILE", "THIS SIDE UP", "HANDLE WITH CARE", "KEEP DRY", "KEEP COOL",
            "NOT A STEP", "NOT A CHAIR", "LIFT WITH YOUR LEGS", "DO NOT DROP. AGAIN.", "OPEN OTHER END",
            "THIS END UP-ISH", "KEEP AWAY FROM RATS", "IF DROPPED, SAY SORRY", "DO NOT LICK", "CORGI APPROVED",
            "TOP LOAD ONLY", "STILL GOOD", "ROTATE STOCK", "HANDLE LIKE EGGS",
        };

        /// <summary>The side the tape hangs down: the box is taped along its longer way.</summary>
        public static bool TapeRunsAlongZ(Vector3 size) => size.z >= size.x;
        public static float TapeDrop(float h) => Mathf.Clamp(h * .19f, .022f, .05f);
        private static float TapeWidth(CaseLook look, Vector3 size) =>
            Mathf.Min((look.Run == CaseLook.TapeRun.Wide ? .066f : .048f), Mathf.Min(size.x, size.z) * .3f);

        public static CaseCanvas PaintXSide(CaseLook look, CaseRaster icon, CaseStamps kit, Vector3 size, float ppm) =>
            PaintSide(look, icon, kit, size.z, size.y, size, !look.Open && !TapeRunsAlongZ(size), ppm, 1);
        public static CaseCanvas PaintZSide(CaseLook look, CaseRaster icon, CaseStamps kit, Vector3 size, float ppm) =>
            PaintSide(look, icon, kit, size.x, size.y, size, !look.Open && TapeRunsAlongZ(size), ppm, 2);

        private static CaseCanvas PaintSide(CaseLook look, CaseRaster icon, CaseStamps kit, float w, float h, Vector3 size, bool taped, float ppm, int panel)
        {
            var c = new CaseCanvas(w, h, ppm, kit, look.Seed + panel);
            var rnd = new System.Random(look.Seed + panel * 77);
            c.Board(look.Board, look.IsWhite, look.Seed + panel);

            float drop = taped ? TapeDrop(h) : 0f;
            if (!taped && w / h >= 1.3f) Long(c, look, icon, rnd); else End(c, look, icon, rnd, drop);

            if (taped)
            {
                float tw = TapeWidth(look, size);
                if (look.Run == CaseLook.TapeRun.HShape) c.Tape(0f, w, h, .044f, look.Tape, look.TapeShine, false);
                c.Push(w / 2f, h, -90f);
                c.Tape(0f, drop, 0f, tw, look.Tape, look.TapeShine, true);
                c.Pop();
            }
            c.Age(look.Board, look.Seed + panel);
            return c;
        }

        // ── the long side: picture + name + something else ───────────────────────────────────────────────
        private static void Long(CaseCanvas c, CaseLook k, CaseRaster icon, System.Random rnd)
        {
            float W = c.Wm, H = c.Hm, m = Mathf.Min(W, H) * .07f + .004f;
            float s = H - m * 1.1f, most = k.SideLayout == 2 ? .47f : .54f, tall = k.SideLayout == 2 ? .9f : k.SideLayout == 3 ? .88f : 1f;
            var pic = Fit(icon, W * most, s * tall);
            float wide = k.SideLayout == 3 ? Mathf.Min(s, Mathf.Max(pic.x, pic.y) * 1.1f) : pic.x;      // room it takes
            float dir = k.Flip ? -1f : 1f, ix = W / 2f - dir * (W / 2f - m * (k.SideLayout == 2 ? 1.5f : .9f) - wide / 2f);   // picture's centre
            float free = W - wide - m * (k.SideLayout == 2 ? 3.4f : 2.6f), tx = W / 2f + dir * (W / 2f - m * (k.SideLayout == 2 ? 1.3f : 1f) - free / 2f);       // the space beside it
            switch (k.SideLayout)
            {
                case 0:     // name in big letters, marks or a sticker under it
                    Picture(c, k, icon, ix, H / 2f, pic);
                    c.Block("round", k.Name, tx, H * .69f, free, H * .36f, k.Ink, .92f, .45f, .05f);
                    Filler(c, k, rnd, tx, H * .29f, free, H * .34f);
                    break;
                case 1:     // coloured band right across, name in the band
                    c.Box(W / 2f, H * .37f, W, H * .36f, 0f, k.Accent, .88f, .17f, .55f);
                    c.Box(W / 2f, H * .575f, W, H * .016f, 0f, k.Accent, .8f, .17f, .6f);
                    Picture(c, k, icon, ix, H / 2f, pic);
                    c.Block("block", k.Name, tx, H * .37f, free, H * .25f, new Color(.93f, .91f, .85f), .95f, .3f, .05f);
                    Filler(c, k, rnd, tx, H * .78f, free, H * .27f);
                    c.Block("block", Facts(k), tx, H * .105f, free, H * .06f, k.Ink, .8f, .5f, .0085f);
                    break;
                case 2:     // big white pasted label
                {
                    float lw = W - m * 1.6f, lh = H - m * 1.6f;
                    c.Box(W / 2f, H / 2f - .001f, lw, lh, .005f, Color.black, .25f, -1f, 0f, .003f);
                    c.Box(W / 2f, H / 2f, lw, lh, .005f, new Color(.89f, .88f, .84f), 1f, .33f);
                    c.Box(W / 2f, H / 2f - lh / 2f + lh * .09f, lw, lh * .18f, .005f, k.Accent, .95f, .33f);
                    c.Box(W / 2f, H / 2f + lh / 2f - lh * .025f, lw, lh * .05f, .005f, k.Accent, .95f, .33f);
                    Picture(c, k, icon, ix, H * .52f, pic);
                    c.Block("round", k.Name, tx, H * .72f, free * .94f, H * .27f, Dark(k.Accent), 1f, .1f, .05f);
                    var upc = c.Stamp("L_upc"); float uw = Mathf.Min(free * .7f, H * .3f * CaseCanvas.Aspect(upc));
                    c.Sticker("L_upc", tx, H * .39f, uw, k.ItemNumber.ToString());
                    c.Block("block", Facts(k), tx, H / 2f - lh / 2f + lh * .09f, free, lh * .06f, new Color(.93f, .91f, .85f), .95f, .2f, .0085f);
                    break;
                }
                case 3:     // picture on a coloured disc, brown stencil beside it
                    c.Disc(ix, H / 2f, wide * .46f, k.Accent, .72f, .17f, .5f);
                    c.Disc(ix, H / 2f, wide * .5f, k.Accent, .72f, .17f, .5f, wide * .48f);
                    Picture(c, k, icon, ix, H / 2f, pic);
                    c.Block("stencil", k.Name, tx, H * .7f, free, H * .34f, k.Ink, .92f, .55f, .045f);
                    Filler(c, k, rnd, tx, H * .3f, free, H * .34f);
                    break;
                default:    // stripes above and below, stencilled words
                    foreach (float y in new[] { .05f, .1f, .9f, .95f }) c.Box(W / 2f, H * y, W, H * .026f, 0f, k.Accent, .85f, .17f, .6f);
                    Picture(c, k, icon, ix, H / 2f, pic);
                    c.Block("block", k.Name, tx, H * .69f, free, H * .27f, k.Ink, .92f, .5f, .045f);
                    Filler(c, k, rnd, tx, H * .33f, free, H * .29f);
                    break;
            }
        }

        // ── the short side: the picture as big as it goes ────────────────────────────────────────────────
        private static void End(CaseCanvas c, CaseLook k, CaseRaster icon, System.Random rnd, float drop)
        {
            float W = c.Wm, H = c.Hm, m = Mathf.Min(W, H) * .05f + .003f;
            float top = H - drop - m * .3f, room = top - m * .7f, mid = m * .7f + room / 2f;
            if (W / H > 1.75f && k.EndLayout != 4)          // flat, wide end: picture left, something right
            {
                var p0 = Fit(icon, W * .52f, room); float x0 = m + p0.x / 2f, free = W - p0.x - m * 2.6f;
                Picture(c, k, icon, x0, mid, p0);
                Filler(c, k, rnd, W - m - free / 2f, mid, free, room * .72f);
                return;
            }
            bool grip = drop > 0f && H >= .27f;             // tall boxes have hand holes
            if (grip)
            {
                float gy = H - drop - .024f;
                c.Box(W / 2f, gy, .092f, .03f, .015f, k.Board * .7f, .9f, .08f);
                c.Box(W / 2f, gy - .0015f, .086f, .025f, .0125f, new Color(.07f, .055f, .045f), 1f, .03f);
                top = gy - .02f; room = top - m * .7f; mid = m * .7f + room / 2f;
            }
            var pic = Fit(icon, W * .86f, room);
            switch (k.EndLayout)
            {
                case 1:
                    c.Disc(W / 2f, mid, Mathf.Min(room, W * .9f) * .5f, k.Accent, .7f, .17f, .5f);
                    Picture(c, k, icon, W / 2f, mid, Fit(icon, W * .8f, room * .93f));
                    break;
                case 2 when room > .13f:
                    c.Block("round", k.Name, W / 2f, m * .7f + room * .075f, W - m * 2f, room * .15f, k.Ink, .92f, .45f, .03f);
                    pic = Fit(icon, W * .86f, room * .82f);
                    Picture(c, k, icon, W / 2f, m * .7f + room * .585f, pic);
                    break;
                case 3:
                    c.Box(W / 2f, m * .7f + room * .3f, W, room * .34f, 0f, k.Accent, .85f, .17f, .55f);
                    Picture(c, k, icon, W / 2f, mid, pic);
                    break;
                default:
                    Picture(c, k, icon, W / 2f, mid, pic);
                    break;
            }
            float side = (W - (k.EndLayout == 1 ? Mathf.Max(pic.x, Mathf.Min(room, W * .9f)) : pic.x)) / 2f - m;
            if (side > .028f)                                // room beside the picture: marks up and down
            {
                float q = Mathf.Min(side, .04f);
                string a = Pick(rnd, "up", "glass", "umbrella"), b = Pick(rnd, "nostep", "recycle", "heart", "corgi", "sun");
                c.Mark(a, m * .6f + side / 2f, mid + q * .62f, q, k.Ink); c.Mark(b, m * .6f + side / 2f, mid - q * .62f, q, k.Ink);
                c.Mark(a, W - m * .6f - side / 2f, mid + q * .62f, q, k.Ink); c.Mark(b, W - m * .6f - side / 2f, mid - q * .62f, q, k.Ink);
            }
        }

        // ── the top: two flaps with the tape over the gap ────────────────────────────────────────────────
        public static CaseCanvas PaintTop(CaseLook look, CaseRaster icon, CaseStamps kit, Vector3 size, float ppm)
        {
            var c = new CaseCanvas(size.x, size.z, ppm, kit, look.Seed + 3);
            var rnd = new System.Random(look.Seed + 3 * 77);
            c.Board(look.Board, look.IsWhite, look.Seed + 3);
            bool alongZ = TapeRunsAlongZ(size);
            float L = alongZ ? size.z : size.x, S = alongZ ? size.x : size.z, tw = TapeWidth(look, size);
            c.Push(size.x / 2f, size.z / 2f, alongZ ? 90f : 0f);      // now X runs along the tape, (0,0) in the middle

            float flap = (S - tw) / 2f, y = tw / 2f + flap / 2f, m = .008f;
            float d = flap - m * .7f, run = L - m * 4f - (look.Run == CaseLook.TapeRun.HShape ? .04f : 0f);
            var pic = Fit(icon, run * .45f, d);
            float iconX = (look.Flip ? -1f : 1f) * (run - pic.x) / 2f, textX = (look.Flip ? 1f : -1f) * pic.x / 2f;
            switch (look.TopLayout)
            {
                case 0:
                    Picture(c, look, icon, iconX, y, pic);
                    c.Block("round", look.Name, textX, y, run - pic.x - m * 2f, d * .5f, look.Ink, .92f, .45f, .035f);
                    Filler(c, look, rnd, 0f, -y, run * .8f, d * .72f);
                    break;
                case 1:
                    c.Block("stencil", Pick(rnd, look.Slogans ?? Slogans), 0f, y, run * .8f, d * .42f, look.Ink, .92f, .55f, .034f);
                    Picture(c, look, icon, iconX, -y, pic);
                    c.Block("block", look.Name, textX, -y, run - pic.x - m * 2f, d * .42f, look.Ink, .92f, .5f, .03f);
                    break;
                case 2:
                    Filler(c, look, rnd, -run * .24f, y, run * .44f, d * .84f);
                    Filler(c, look, rnd, run * .24f, y, run * .44f, d * .84f);
                    Picture(c, look, icon, iconX, -y, pic);
                    c.Block("round", look.Name, textX, -y, run - pic.x - m * 2f, d * .5f, look.Ink, .92f, .45f, .04f);
                    break;
                default:
                    Picture(c, look, icon, -(run - pic.x) / 2f, y, pic);
                    Picture(c, look, icon, (run - pic.x) / 2f, -y, pic);
                    c.Block("hand", look.Name, pic.x / 2f, y, run - pic.x - m * 2f, d * .42f, look.Ink, .9f, .3f, .032f);
                    Filler(c, look, rnd, -pic.x / 2f, -y, run - pic.x - m * 2f, d * .7f);
                    break;
            }

            c.Box(0f, 0f, L, .0022f, 0f, new Color(.08f, .06f, .05f), .85f, .05f, 0f, .0006f);
            if (look.Run == CaseLook.TapeRun.HShape)
                foreach (float e in new[] { -L / 2f, L / 2f })
                {
                    c.Push(e, 0f, 90f); c.Tape(-S / 2f, S / 2f, 0f, .044f, look.Tape, look.TapeShine, false); c.Pop();
                }
            c.Tape(-L / 2f, L / 2f, 0f, tw, look.Tape, look.TapeShine, false);
            if (!string.IsNullOrEmpty(look.TapeText))
            {
                float cap = tw * .36f, step = c.Width("block", look.TapeText, cap) + cap * 2f; int n = Mathf.Max(1, (int)(L / step));
                for (int i = 0; i < n; i++) c.Line("block", look.TapeText, (i - (n - 1) / 2f) * (L / n), -cap / 2f, cap, look.TapeInk, .9f, .35f);
            }
            c.Pop();
            c.Age(look.Board, look.Seed + 3);
            return c;
        }

        // ── bits ─────────────────────────────────────────────────────────────────────────────────────────
        /// <summary>The biggest size of the picture inside w x h.</summary>
        private static Vector2 Fit(CaseRaster icon, float w, float h)
        {
            if (icon == null) return Vector2.one * Mathf.Min(w, h) * .72f;
            float k = Mathf.Min(w / icon.W, h / icon.H);
            return new Vector2(icon.W * k, icon.H * k);
        }

        private static void Picture(CaseCanvas c, CaseLook k, CaseRaster icon, float cx, float cy, Vector2 s)
        {
            if (icon == null) { c.Mark("corgi", cx, cy, s.x, k.Ink); return; }
            c.Silhouette(icon, cx + .0012f, cy - .002f, s.x, s.y, Color.black, .16f);
            c.Silhouette(icon, cx + .0006f, cy - .001f, s.x, s.y, Color.black, .16f);
            c.Picture(icon, cx, cy, s.x, s.y, 1f, .3f);
        }

        /// <summary>Something for an empty spot: a sticker, brown lettering or a row of handling marks.</summary>
        private static void Filler(CaseCanvas c, CaseLook k, System.Random rnd, float cx, float cy, float w, float h)
        {
            if (w < .03f || h < .012f) return;
            int roll = rnd.Next(100);
            string sticker = null;
            if (k.Weight >= 14f && roll < 24) sticker = "L_heavy";
            else if (roll < 14) sticker = "L_ship";
            else if (roll < 26) sticker = "L_lot";
            else if (roll < 33) sticker = "L_fragile";
            else if (roll < 40) sticker = "L_list";
            else if (roll < 44) sticker = "L_qc";
            if (sticker != null && h > .034f)
            {
                float a = CaseCanvas.Aspect(c.Stamp(sticker)), sw = Mathf.Min(Mathf.Min(w, h * a), .15f);
                c.Push(cx, cy, sticker == "L_qc" ? rnd.Next(-18, 19) : (float)(rnd.NextDouble() * 5.0 - 2.5));
                c.Sticker(sticker, 0f, 0f, sw, sticker == "L_lot" || sticker == "L_ship" ? k.Name : null);
                c.Pop();
                return;
            }
            if (roll < 72)
            {
                string words = k.Weight >= 16f && rnd.Next(2) == 0 ? "HEAVY" : Pick(rnd, k.Slogans ?? Slogans);
                string font = Pick(rnd, "stencil", "stencil", "block", "hand");
                if (font != "hand" && words.Length < 9 && w > .09f)       // short word in a printed frame
                {
                    float cap = Mathf.Min(h * .5f, .03f), tw = Mathf.Min(c.Width(font, words, cap), w * .84f); cap = Mathf.Min(cap, cap * tw / c.Width(font, words, cap));
                    float fw = tw + cap * .9f, fh = cap * 1.9f, t = Mathf.Max(.0014f, cap * .1f);
                    foreach (float sy in new[] { -1f, 1f }) c.Box(cx, cy + sy * fh / 2f, fw + t, t, 0f, k.Ink, .9f, .16f, .5f);
                    foreach (float sx in new[] { -1f, 1f }) c.Box(cx + sx * fw / 2f, cy, t, fh, 0f, k.Ink, .9f, .16f, .5f);
                    c.Line(font, words, cx, cy - cap / 2f, cap, k.Ink);
                }
                else c.Block(font, words, cx, cy, w, h * .8f, k.Ink, .9f, .5f, .024f);
                return;
            }
            string[] marks = { "up", "umbrella", "glass", "nostep", "recycle", "lift", "heart", "sun", "stack", "corgi" };
            for (int i = marks.Length - 1; i > 0; i--) { int j = rnd.Next(i + 1); (marks[i], marks[j]) = (marks[j], marks[i]); }
            float q = Mathf.Min(h * .84f, .045f); int n = Mathf.Clamp((int)(w / (q * 1.22f)), 1, 4);
            q = Mathf.Min(q, w / (n * 1.1f));
            for (int i = 0; i < n; i++) c.Mark(marks[i], cx + (i - (n - 1) / 2f) * q * 1.22f, cy, q, k.Ink);
        }

        private static string Facts(CaseLook k) => k.Weight > 0f ? $"NO. {k.ItemNumber}  {k.Weight.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} LB" : $"NO. {k.ItemNumber}";
        private static Color Dark(Color c) { Color.RGBToHSV(c, out float h, out float s, out float v); return Color.HSVToRGB(h, Mathf.Min(1f, s * 1.15f), v * .62f); }
        private static T Pick<T>(System.Random r, params T[] list) => list[r.Next(list.Length)];
    }
}
