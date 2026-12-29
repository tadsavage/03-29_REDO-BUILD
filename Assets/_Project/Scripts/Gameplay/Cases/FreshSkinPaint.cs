using UnityEngine;

namespace GameCore.Gameplay.Cases
{
    /// <summary>Paints the skin of the goods in an open case, and the inside of the box beside it (see CaseOpenModel).
    /// Across = once round the fruit, up = from its middle to its top.</summary>
    public static class FreshSkinPaint
    {
        public const float PanelW = .15f, PanelH = .085f;

        public static CaseCanvas Paint(CaseLook look, FreshLook f, CaseStamps kit, float ppm)
        {
            var c = new CaseCanvas(PanelW, PanelH, ppm, kit, look.Seed + 3);
            c.Fill((u, v) =>
            {
                if (u >= CaseOpenModel.SkinShare)
                {
                    var board = v > .85f ? look.Board : v > .45f ? look.Board * .8f : Color.Lerp(f.Main, Color.black, .6f);
                    board.a = .1f; return board;
                }
                var k = Skin(f, u / CaseOpenModel.SkinShare, v, look.Seed);
                k.a = f.Skin == FreshSkin.Leaves || f.Skin == FreshSkin.Net ? .22f : .52f;
                return k;
            });
            return c;
        }

        public static Color Skin(FreshLook f, float u, float v, int seed)
        {
            float a = u * Mathf.PI * 2f, light = Mathf.Lerp(.62f, 1.06f, Mathf.Pow(v, .6f));
            float blotch = Loop(a, v, 1.6f, seed) - .5f, fine = Loop(a, v, 9f, seed + 5) - .5f;
            var c = f.Main * (light + blotch * .14f + fine * .05f);
            switch (f.Skin)
            {
                case FreshSkin.Speckle: c = Color.Lerp(c, f.Mark * light, Step(Loop(a, v * 1.4f, 13f, seed + 9), .68f, .06f) * .8f); break;
                case FreshSkin.Ribs:
                    c = Color.Lerp(c, f.Mark * light, Mathf.Pow(.5f + .5f * Mathf.Cos(a * 8f), 5f) * .85f * Mathf.Clamp01((1f - v) * 6f));
                    c = Color.Lerp(c, new Color(.33f, .38f, .14f), Step(v, .95f, .02f)); break;
                case FreshSkin.Stripes: c = Color.Lerp(c, f.Mark * light, Step(Mathf.Cos(a * 7f + (Loop(a, v, 5f, seed) - .5f) * 3.2f), .18f, .25f)); break;
                case FreshSkin.Net: c = Color.Lerp(c, f.Mark * light, Step(1f - Mathf.Abs(Loop(a, v, 6f, seed + 2) - .5f) * 9f, .35f, .3f) * .9f); break;
                case FreshSkin.Leaves:
                    float vein = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2.5f + v * 2.2f + blotch * 2f)), 14f), edge = Mathf.PingPong(v * 3f + blotch * 1.6f + Mathf.Sin(a * 3f) * .35f, 1f);
                    c = Color.Lerp(c * Mathf.Lerp(.72f, 1.1f, edge), f.Mark, vein * .75f); break;
                case FreshSkin.Tips:            // long goods: the two ends lie at a quarter and three quarters round
                    float end = Mathf.Abs(Mathf.Sin(a)) * (1f - v);
                    c = Color.Lerp(c, f.Mark, Step(end, .84f, .05f)); c = Color.Lerp(c, f.Mark, Step(Loop(a, v, 15f, seed), .8f, .04f) * .6f); break;
                case FreshSkin.Crown: c = Color.Lerp(c, f.Mark, Step(v + .035f * Mathf.Cos(a * 5f), .93f, .015f)); break;
            }
            return new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
        }

        private static float Step(float x, float at, float soft) => Mathf.Clamp01((x - at) / soft + .5f);
        /// <summary>Noise that meets itself after one time round.</summary>
        private static float Loop(float a, float v, float often, int seed) =>
            Mathf.PerlinNoise(50f + seed % 91 + (Mathf.Cos(a) + v * .6f) * often * .5f, 50f + seed % 53 + (Mathf.Sin(a) + v * 1.3f) * often * .5f);
    }
}
