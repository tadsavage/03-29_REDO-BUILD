using System.Collections.Generic;
using UnityEngine;

/// <summary>Colours for the manager. Every avatar part is painted from one atlas of 8 x 8 flat squares, so a part is recoloured by giving it its own tiny
/// copy of that atlas with some squares repainted. The shared material and meshes are never changed: the crew keeps its colours.</summary>
public static class ManagerPalette
{
    public const int Size = 8, SkinRow = 7;

    public static readonly Color32[] Skin =
    {
        Hex(0xF6D9C2), Hex(0xEFBE9C), Hex(0xE3A67F), Hex(0xD19168), Hex(0xBB7A52), Hex(0xA2653F), Hex(0x845031), Hex(0x693D27), Hex(0x4E2D1F), Hex(0x3A221A),
    };
    public static readonly Color32[] Hair =
    {
        Hex(0x1C1917), Hex(0x3B2A20), Hex(0x5C3D28), Hex(0x8A5A34), Hex(0xB9844A), Hex(0xE0BE7C), Hex(0xA8452A), Hex(0x8D8A87), Hex(0xE9E6E0), Hex(0xD66B9C), Hex(0x3F6FB5),
    };
    public static readonly Color32[] Cloth =
    {
        Hex(0x26262A), Hex(0xE8E4DA), Hex(0x8B8F96), Hex(0xB3392F), Hex(0xEB7A23), Hex(0xF0C23A), Hex(0xC9DE3A), Hex(0x3F7A45), Hex(0x2E8C93), Hex(0x2F5C9E), Hex(0x24324F), Hex(0x6B4A8A), Hex(0x7A5236), Hex(0xB99B6E),
    };

    private static Color32 Hex(int rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

    // the atlas itself, bottom row first (measured 2026-12-26: every square is one flat colour)
    private static readonly int[] Atlas =
    {
        0x000000, 0xFFFFFF, 0xFFFFFF, 0xCB3039, 0xFAA62E, 0xFDD723, 0xB8D34A, 0x16252E,
        0x39304A, 0x584163, 0x8C498C, 0xCB6194, 0xFDAFB5, 0x37CCDE, 0x5A3FA2, 0xFFFFFF,
        0x21293F, 0x394979, 0x3C79A7, 0x37CCDE, 0x8FEBEF, 0xB8F0F2, 0xE4FFFF, 0x37CCDE,
        0x132518, 0x23462E, 0x317137, 0x4F8E34, 0x73AA3C, 0xB8D34A, 0xE1F642, 0x4F8E34,
        0x842929, 0xCB3039, 0xE44937, 0xFD7D21, 0xFAA62E, 0xFDCF23, 0xFFE770, 0xFD7D21,
        0x292929, 0x3F3C3C, 0x5D5A5A, 0x868281, 0xA7A29F, 0xC0BDBB, 0xDCDBDC, 0x868281,
        0x4D3B2C, 0x68492E, 0x895C39, 0xA7783F, 0xCE9B60, 0xDCC09A, 0xF2E0CE, 0x895C39,
        0x472C3C, 0x5D373F, 0x7B454A, 0x9F5D55, 0xBD7A5A, 0xEFA770, 0xF2CCA7, 0xCB3039,
    };

    public static Color32[] Original()
    {
        var c = new Color32[Atlas.Length];
        for (int i = 0; i < c.Length; i++) c[i] = Hex(Atlas[i]);
        return c;
    }

    public static int Square(Vector2 uv) =>
        Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(uv.y, 1f) * Size), 0, Size - 1) * Size + Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(uv.x, 1f) * Size), 0, Size - 1);

    /// <summary>The skin squares: the lightest three keep their distance from the main one, so noses and cheeks stay readable.</summary>
    public static void PaintSkin(Color32[] squares, int skin)
    {
        if (skin < 0 || skin >= Skin.Length) return;
        for (int col = 3; col <= 6; col++) Repaint(squares, SkinRow * Size + col, SkinRow * Size + 5, Skin[skin], 1f);
    }

    /// <summary>One square in the new colour, as much lighter or darker as it was next to <paramref name="main"/>.</summary>
    public static void Repaint(Color32[] squares, int square, int main, Color32 to, float keepShade)
    {
        float was = Light(Hex(Atlas[main])), now = Light(Hex(Atlas[square]));
        float k = Mathf.Lerp(1f, Mathf.Clamp(now / Mathf.Max(was, 0.02f), 0.45f, 1.6f), keepShade);
        Color c = to;
        squares[square] = k <= 1f ? new Color(c.r * k, c.g * k, c.b * k, 1f) : Color.Lerp(c, Color.white, Mathf.Clamp01((k - 1f) * 0.5f));
    }

    private static float Light(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;

    /// <summary>The squares that make up a garment's cloth: its biggest square, and others of the same kind of colour. Reflective strips, soles and skin stay.</summary>
    public static List<int> ClothSquares(IReadOnlyDictionary<int, int> uses)
    {
        int main = -1, total = 0;
        foreach (var kv in uses)
        {
            if (IsSkin(kv.Key)) continue;
            total += kv.Value;
            if (main < 0 || kv.Value > uses[main]) main = kv.Key;
        }
        var list = new List<int>();
        if (main < 0) return list;
        list.Add(main);
        foreach (var kv in uses)
            if (kv.Key != main && !IsSkin(kv.Key) && kv.Key / Size == main / Size && kv.Value * 20 > total) list.Add(kv.Key);
        return list;
    }

    public static bool IsSkin(int square) => square / Size == SkinRow && square % Size >= 3 && square % Size <= 6;

    public static Texture2D Bake(Color32[] squares)
    {
        var t = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "ManagerPalette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        t.SetPixels32(squares);
        t.Apply(false, true);
        return t;
    }
}
