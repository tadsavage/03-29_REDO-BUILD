using System.Collections.Generic;
using GameCore.Inventory;
using UnityEngine;

namespace GameCore.Gameplay.Cases
{
    public enum CasePack { Closed, OpenTop, Flat, Gaylord }
    public enum FreshShape { Ball, Long, Block }
    public enum FreshSkin { Plain, Speckle, Ribs, Stripes, Net, Leaves, Tips, Crown }

    /// <summary>The goods that show in an open case.</summary>
    public sealed class FreshLook
    {
        public FreshShape Shape; public FreshSkin Skin; public Color Main, Mark;
        /// <summary>Metres: half the width, how many times longer than wide, how tall for its width.</summary>
        public float Radius, Stretch = 1f, Squash = 1f;
    }

    /// <summary>One item of the new commodities. Sizes in inches, weight in pounds, money per case.</summary>
    public sealed class CatalogItem
    {
        public int Number, Hi; public string Name, Picture; public Commodity Kind; public CasePack Pack;
        public float L, W, H, Lb, Buy, Sell; public FreshLook Fresh;
        public const float Inch = .0254f;
        /// <summary>x = across the pallet (40 inches), z = along it (48).</summary>
        public Vector3 Size => new(W * Inch, H * Inch, L * Inch);
    }

    /// <summary>Every item that is not grocery (Mr Savage, 2026-12-28). Change a line here, then Tools > Commodities > Build Items.
    /// Item numbers: 40.... produce, 50.... frozen, 60.... meat, 70.... luxury. Never change a number: saves use it.</summary>
    public static class CommodityCatalog
    {
        public static readonly List<CatalogItem> Items = new();
        private static readonly Dictionary<int, CatalogItem> s_by = new();
        public static CatalogItem Get(int number) => s_by.TryGetValue(number, out var i) ? i : null;

        static CommodityCatalog()
        {
            const CasePack O = CasePack.OpenTop, F = CasePack.Flat, G = CasePack.Gaylord;
            const FreshShape Ball = FreshShape.Ball, Long = FreshShape.Long, Block = FreshShape.Block;
            //      number  name           pack  L     W     H     lb    buy  sell  hi  shape  skin                colour    marks     radius long  tall
            Produce(400118, "Pumpkins",      G, 47.9f, 39.2f, 30f,  800f, 190, 285, 1, Ball,  FreshSkin.Ribs,    0xF07E1A, 0xB9540C, 5.6f, 1f,   .86f);
            Produce(400231, "Watermelons",   G, 47.9f, 39.2f, 32f, 1100f, 240, 360, 1, Ball,  FreshSkin.Stripes, 0x5FA83C, 0x1F5A24, 5.4f, 1.2f, 1f);
            Produce(400344, "Lettuce",       O, 18.7f, 14.6f, 10.5f, 40f,  26,  40, 4, Ball,  FreshSkin.Leaves,  0x9CD65C, 0xD9F2A6, 2.9f, 1f,   .95f);
            Produce(400457, "Tomatoes",      F, 14.6f, 11.8f, 6f,    20f,  22,  34, 7, Ball,  FreshSkin.Crown,   0xDB2A1C, 0x3F8A2E, 1.4f, 1f,   .9f);
            Produce(400569, "Strawberries",  F, 18.7f, 14.6f, 4.5f,   9f,  24,  38, 9, Block, FreshSkin.Speckle, 0xDD1F2D, 0xF6C45A, 1.0f, 1f,   1f);
            Produce(400672, "Oranges",       O, 18.7f, 14.6f, 10.5f, 40f,  30,  45, 4, Ball,  FreshSkin.Speckle, 0xFB9420, 0xDE7410, 1.75f, 1f,  1f);
            Produce(400785, "Red Apples",    O, 18.7f, 14.6f, 10.5f, 40f,  34,  51, 4, Ball,  FreshSkin.Crown,   0xC8232B, 0x6A4A1E, 1.7f, 1f,   .92f);
            Produce(400898, "Lemons",        O, 14.6f, 11.8f, 10f,   38f,  32,  48, 4, Ball,  FreshSkin.Speckle, 0xF9DE35, 0xDDB81C, 1.4f, 1.3f, 1f);
            Produce(401013, "Limes",         O, 14.6f, 11.8f, 9f,    36f,  30,  46, 4, Ball,  FreshSkin.Speckle, 0x6DB52F, 0x4B8E1F, 1.35f, 1.2f, 1f);
            Produce(401126, "Potatoes",      O, 18.7f, 14.6f, 9f,    50f,  20,  32, 4, Ball,  FreshSkin.Speckle, 0xBF935A, 0x8B6538, 1.8f, 1.45f, .8f);
            Produce(401239, "Onions",        O, 18.7f, 14.6f, 9f,    50f,  18,  29, 4, Ball,  FreshSkin.Ribs,    0xDDA14A, 0xB87428, 1.7f, 1f,   .9f);
            Produce(401342, "Carrots",       O, 18.7f, 14.6f, 8f,    48f,  24,  37, 5, Long,  FreshSkin.Speckle, 0xF5811E, 0xD0620E, .8f,  5.4f, 1f);
            Produce(401455, "Bananas",       O, 18.7f, 14.6f, 9.5f,  40f,  18,  28, 4, Long,  FreshSkin.Tips,    0xFADB3C, 0x6E4E1C, .9f,  4.8f, 1.1f);
            Produce(401568, "Cabbage",       O, 18.7f, 14.6f, 10.5f, 45f,  17,  27, 4, Ball,  FreshSkin.Leaves,  0x6FAE5E, 0xBFE0A8, 3.0f, 1f,   .9f);
            Produce(401671, "Blueberries",   F, 14.6f, 11.8f, 4f,     9f,  28,  44, 9, Ball,  FreshSkin.Crown,   0x3B4C94, 0x242E5E, .95f, 1f,   .95f);
            Produce(401784, "Peaches",       F, 18.7f, 14.6f, 6f,    25f,  30,  46, 7, Ball,  FreshSkin.Speckle, 0xFBA765, 0xE8663F, 1.7f, 1f,   .95f);
            Produce(401897, "Bell Peppers",  O, 18.7f, 14.6f, 10f,   25f,  28,  43, 4, Ball,  FreshSkin.Ribs,    0x3F9E35, 0x276E22, 1.9f, 1f,   1.05f);
            Produce(402012, "Cantaloupes",   O, 18.7f, 14.6f, 9f,    40f,  20,  32, 4, Ball,  FreshSkin.Net,     0xD9BE84, 0xF1E4BF, 2.9f, 1f,   .95f);

            Closed(Commodity.Frozen, 500127, "Frozen Pizza",    11.8f, 11.8f, 9f,  16f,  42,  65, 5);
            Closed(Commodity.Frozen, 500239, "Ice Cream",       14.6f, 11.8f, 10f, 26f,  48,  74, 4);
            Closed(Commodity.Frozen, 500341, "French Fries",    14.6f, 11.8f, 9f,  30f,  28,  43, 5);
            Closed(Commodity.Frozen, 500453, "Green Peas",      14.6f, 11.2f, 8f,  24f,  22,  34, 5);
            Closed(Commodity.Frozen, 500566, "Waffles",         14.6f, 11.8f, 9f,  14f,  30,  46, 5);
            Closed(Commodity.Frozen, 500678, "Fish Sticks",     14.6f, 11.2f, 8f,  20f,  44,  68, 5);
            Closed(Commodity.Frozen, 500781, "Chicken Nuggets", 14.6f, 11.8f, 10f, 25f,  46,  70, 4);
            Closed(Commodity.Frozen, 500893, "Popsicles",       11.8f, 11.2f, 8f,  14f,  24,  38, 5);
            Closed(Commodity.Frozen, 501006, "Burritos",        14.6f, 11.2f, 7f,  18f,  33,  51, 6);
            Closed(Commodity.Frozen, 501118, "Frozen Berries",  14.6f, 11.2f, 7f,  20f,  36,  56, 6);

            Closed(Commodity.Meat, 600125, "Ground Beef",       18.7f, 14.6f, 7f,  40f, 150, 215, 5);
            Closed(Commodity.Meat, 600238, "Ribeye Steaks",     18.7f, 14.6f, 7f,  45f, 320, 450, 4);
            Closed(Commodity.Meat, 600341, "Bacon",             14.6f, 11.8f, 9f,  30f, 105, 155, 4);
            Closed(Commodity.Meat, 600454, "Whole Chickens",    18.7f, 14.6f, 9f,  45f,  62,  94, 4);
            Closed(Commodity.Meat, 600567, "Pork Chops",        18.7f, 14.6f, 7f,  40f,  98, 145, 5);
            Closed(Commodity.Meat, 600679, "Hot Dogs",          14.6f, 11.8f, 7f,  24f,  52,  80, 5);
            Closed(Commodity.Meat, 600782, "Sausage Links",     14.6f, 11.8f, 7f,  25f,  66,  99, 5);
            Closed(Commodity.Meat, 600895, "Smoked Ham",        18.7f, 14.6f, 8f,  44f,  92, 138, 4);
            Closed(Commodity.Meat, 601008, "Baby Back Ribs",    18.7f, 14.6f, 8f,  42f, 135, 198, 4);

            // low pallets on purpose: a pallet of caviar is worth a forklift
            Closed(Commodity.Luxury, 700119, "Caviar",           11.2f, 8.8f, 5f,   8f, 480, 690, 2);
            Closed(Commodity.Luxury, 700232, "Black Truffles",    9.2f, 8.8f, 6f,   6f, 560, 800, 1);
            Closed(Commodity.Luxury, 700345, "Champagne",        14.6f, 11.2f, 13f, 38f, 240, 350, 2);
            Closed(Commodity.Luxury, 700458, "Saffron",           9.2f, 8.8f, 5f,   4f, 620, 890, 1);
            Closed(Commodity.Luxury, 700561, "Aged Parmesan",    14.6f, 11.8f, 9f, 40f, 210, 305, 2);
            Closed(Commodity.Luxury, 700674, "Dark Chocolate",   11.2f, 8.8f, 6f,  14f, 130, 195, 3);
            Closed(Commodity.Luxury, 700787, "Truffle Oil",      11.8f, 8.8f, 11f, 20f, 165, 240, 2);
            Closed(Commodity.Luxury, 700891, "Vintage Balsamic", 11.8f, 8.8f, 11f, 26f, 190, 275, 2);
        }

        /// <summary>The two pallets of the game and the gap they leave between cases: the dock's (ChepEmpty) and the build menu's (ChepStack).</summary>
        public static readonly (float across, float along, float gap)[] Pallets = { (1f, 1.25f, .02f), (1f, 1.22f, .05f) };

        /// <summary>Cases on one layer, whichever of the two pallets it is.</summary>
        public static int Ti(Vector3 size)
        {
            int least = int.MaxValue;
            foreach (var (across, along, gap) in Pallets) least = Mathf.Min(least, PalletOptimizer.PackLayer(across, along, size.x, size.z, gap).Count);
            return least;
        }

        private static CatalogItem Add(Commodity kind, int number, string name, CasePack pack, float l, float w, float h, float lb, float buy, float sell, int hi)
        {
            var i = new CatalogItem { Kind = kind, Number = number, Name = name, Pack = pack, L = l, W = w, H = h, Lb = lb, Buy = buy, Sell = sell, Hi = hi, Picture = "sku_" + name.ToLowerInvariant().Replace(' ', '_') };
            Items.Add(i); s_by[number] = i;
            return i;
        }

        private static void Closed(Commodity kind, int number, string name, float l, float w, float h, float lb, float buy, float sell, int hi) =>
            Add(kind, number, name, CasePack.Closed, l, w, h, lb, buy, sell, hi);

        private static void Produce(int number, string name, CasePack pack, float l, float w, float h, float lb, float buy, float sell, int hi,
            FreshShape shape, FreshSkin skin, int main, int mark, float radius, float stretch, float squash) =>
            Add(Commodity.Produce, number, name, pack, l, w, h, lb, buy, sell, hi).Fresh = new FreshLook
            { Shape = shape, Skin = skin, Main = Rgb(main), Mark = Rgb(mark), Radius = radius * CatalogItem.Inch, Stretch = stretch, Squash = squash };

        private static Color Rgb(int v) => new(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);
    }
}
