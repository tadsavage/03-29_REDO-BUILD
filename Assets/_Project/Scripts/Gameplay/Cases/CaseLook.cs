using UnityEngine;

namespace GameCore.Gameplay.Cases
{
    /// <summary>What one item's case looks like: board, tape, ink and lay-out. Always the same for the same
    /// item number. About 6 in 10 are tan cardboard, the others soft greys, whites and yellows.</summary>
    public sealed class CaseLook
    {
        public enum TapeRun { Single, Wide, HShape }

        public int Seed; public string Name = ""; public int ItemNumber; public float Weight;
        public Color Board; public bool IsTan, IsWhite;
        public Color Tape; public float TapeShine = .6f; public string TapeText; public Color TapeInk; public TapeRun Run;
        public Color Ink, Accent;
        /// <summary>No lid, so no tape. Slogans: what this commodity's boxes say (null = the usual jokes).</summary>
        public bool Open; public string[] Slogans;
        public int SideLayout, EndLayout, TopLayout; public bool Flip;

        public const int SideLayouts = 5, EndLayouts = 5, TopLayouts = 4;

        private static readonly Color[] Tans =
        {
            new(.81f, .64f, .44f), new(.77f, .60f, .41f), new(.85f, .69f, .49f), new(.74f, .57f, .39f),
            new(.82f, .66f, .48f), new(.79f, .64f, .42f), new(.86f, .72f, .53f),
        };

        private static readonly Color[] Softs =
        {
            new(.74f, .74f, .72f),   // light grey
            new(.86f, .84f, .79f),   // warm white
            new(.80f, .74f, .56f),   // greyish yellow
            new(.65f, .67f, .68f),   // cool grey
            new(.84f, .85f, .84f),   // white
            new(.75f, .75f, .68f),   // grey green
            new(.71f, .735f, .75f),  // blue grey
            new(.83f, .76f, .66f),   // beige
            new(.77f, .73f, .62f),   // straw
        };

        private struct TapeKind { public Color C; public string Text; public Color Ink; public float Shine; }

        private static readonly TapeKind[] Tapes =
        {
            new() { C = new(.86f, .78f, .60f, .55f), Shine = .72f },                                             // clear, warm
            new() { C = new(.90f, .92f, .93f, .42f), Shine = .75f },                                             // clear, cool
            new() { C = new(.50f, .34f, .19f), Shine = .6f },                                                    // parcel brown
            new() { C = new(.84f, .83f, .79f), Shine = .58f },                                                   // white
            new() { C = new(.80f, .62f, .30f, .9f), Shine = .62f },                                              // amber
            new() { C = new(.36f, .52f, .66f), Shine = .6f },                                                    // blue
            new() { C = new(.42f, .57f, .42f), Shine = .6f },                                                    // green
            new() { C = new(.85f, .83f, .78f), Shine = .56f, Text = "FRAGILE", Ink = new(.72f, .18f, .15f) },     // red print
            new() { C = new(.83f, .72f, .34f), Shine = .58f },                                                   // yellow
            new() { C = new(.55f, .56f, .57f), Shine = .6f },                                                    // grey
            new() { C = new(.62f, .30f, .26f), Shine = .6f },                                                    // brick red
            new() { C = new(.78f, .66f, .45f), Shine = .5f, Text = "SAVAGE FOODS", Ink = new(.34f, .20f, .11f) }, // printed kraft
        };

        public static CaseLook For(int itemNumber, string name, float weight)
        {
            int seed = Hash(itemNumber, 0);
            var look = new CaseLook { Seed = seed, ItemNumber = itemNumber, Name = name ?? "", Weight = weight };
            look.IsTan = Hash(itemNumber, 41) % 100 < 60;
            look.Board = look.IsTan ? Tans[Hash(itemNumber, 2) % Tans.Length] : Softs[Hash(itemNumber, 3) % Softs.Length];
            var tape = Tapes[Hash(itemNumber, 4) % Tapes.Length];
            look.Tape = tape.C; look.TapeShine = tape.Shine; look.TapeText = tape.Text; look.TapeInk = tape.Ink;
            look.Run = (TapeRun)(Hash(itemNumber, 5) % 3);
            look.SideLayout = Hash(itemNumber, 6) % SideLayouts;
            look.EndLayout = Hash(itemNumber, 7) % EndLayouts;
            look.TopLayout = Hash(itemNumber, 8) % TopLayouts;
            look.Flip = Hash(itemNumber, 9) % 2 == 0;
            look.Finish(Hash(itemNumber, 10));
            return look;
        }

        /// <summary>An item made in the item creator: the player's own box and tape colour.</summary>
        public static CaseLook ForPlayer(int itemNumber, string name, float weight, Color box, Color tape)
        {
            var look = For(itemNumber, name, weight);
            look.Board = box; look.Tape = tape; look.TapeText = null; look.TapeShine = .65f;
            look.Finish(Hash(itemNumber, 10));
            return look;
        }

        /// <summary>A plain box without an item (the loose cases of the build menu): "Brn", "Wht" or "DkBrn".</summary>
        public static CaseLook ForLoose(int number, string name, string colour)
        {
            var look = For(number, name, 0f);
            look.IsTan = colour != "Wht";
            look.Board = colour == "Wht" ? Softs[1] : colour == "DkBrn" ? new Color(.52f, .37f, .24f) : Tans[Hash(number, 2) % Tans.Length];
            look.Finish(1);
            return look;
        }

        private static readonly string[]
            FreshWords = { "FRESH", "PRODUCE OF SOMEWHERE", "KEEP COOL", "THIS SIDE UP", "HANDLE LIKE EGGS", "PICKED BY HAND", "DO NOT SQUEEZE", "EAT YOUR GREENS" },
            FrozenWords = { "KEEP FROZEN", "KEEP FROZEN", "PERISHABLE", "STORE AT -10 F", "DO NOT LICK", "STAY COLD", "THIS SIDE UP" },
            MeatWords = { "KEEP REFRIGERATED", "PERISHABLE", "KEEP COLD 34 F", "KEEP AWAY FROM RATS", "KEEP AWAY FROM CORGI", "THIS SIDE UP" },
            LuxuryWords = { "FRAGILE", "HANDLE WITH CARE", "VERY EXPENSIVE", "DO NOT TASTE", "NOT FOR THE BREAK ROOM", "RESERVE" };

        /// <summary>The boxes of the other commodities: frozen pale and blue, meat pale and red, luxury black with gold print.</summary>
        public CaseLook Dress(GameCore.Inventory.Commodity kind, bool open)
        {
            Open = open;
            switch (kind)
            {
                case GameCore.Inventory.Commodity.Produce: Slogans = FreshWords; break;
                case GameCore.Inventory.Commodity.Frozen: Paint(new[] { new Color(.86f, .90f, .93f), new Color(.77f, .85f, .90f), new Color(.88f, .89f, .88f) }, new Color(.36f, .58f, .76f), new Color(.10f, .24f, .42f), FrozenWords); break;
                case GameCore.Inventory.Commodity.Meat: Paint(new[] { new Color(.89f, .87f, .83f), new Color(.82f, .67f, .47f), new Color(.84f, .80f, .74f) }, new Color(.68f, .20f, .17f), new Color(.42f, .09f, .08f), MeatWords); break;
                case GameCore.Inventory.Commodity.Luxury: Paint(new[] { new Color(.13f, .12f, .14f), new Color(.12f, .15f, .24f), new Color(.25f, .10f, .13f) }, new Color(.74f, .58f, .26f), new Color(.86f, .70f, .36f), LuxuryWords); break;
            }
            return this;
        }

        private void Paint(Color[] boards, Color tape, Color ink, string[] words)
        {
            Board = boards[Hash(ItemNumber, 3) % boards.Length]; IsTan = false; IsWhite = Board.grayscale > .78f;
            Tape = tape; TapeText = null; TapeShine = .62f; Ink = Accent = ink; Slogans = words;
        }

        private void Finish(int pick)
        {
            float lum = Board.grayscale;
            IsWhite = lum > .78f;
            // brown print on nearly everything; dark boxes get pale print
            Ink = lum < .36f ? new Color(.86f, .80f, .68f)
                : IsTan || pick % 3 != 0 ? new Color(.30f, .18f, .10f) : new Color(.22f, .22f, .24f);
            Accent = Ink;
        }

        /// <summary>The picture's main colour, toned down, for bands and circles.</summary>
        public void TakeAccent(CaseRaster icon)
        {
            if (icon == null) return;
            var weight = new float[12]; var hue = new Vector3[12];
            for (int i = 0; i < icon.Px.Length; i += 3)
            {
                Color c = icon.Px[i]; if (c.a < .9f) continue;
                Color.RGBToHSV(c, out float h, out float s, out float v);
                if (s < .3f || v < .25f) continue;
                int b = Mathf.Min(11, (int)(h * 12f)); float w = s * v; weight[b] += w; hue[b] += new Vector3(c.r, c.g, c.b) * w;
            }
            int best = 0; for (int i = 1; i < 12; i++) if (weight[i] > weight[best]) best = i;
            if (weight[best] <= 0f) return;
            var m = hue[best] / weight[best];
            Color.RGBToHSV(new Color(m.x, m.y, m.z), out float hh, out float ss, out float vv);
            Accent = Color.HSVToRGB(hh, Mathf.Clamp(ss * .75f, .35f, .62f), Mathf.Clamp(vv * .8f, .42f, .62f));
        }

        public static int Hash(int item, int salt)
        {
            unchecked
            {
                uint h = (uint)item * 2654435761u + (uint)salt * 40503u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
                return (int)(h & 0x7fffffff);
            }
        }
    }
}
