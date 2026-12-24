using System;
using System.Collections.Generic;
using UnityEngine;

public enum SkylightSize { Small, Medium, Large }        // append only: saved as int

/// <summary>One skylight as saved: the lowest corner square of its footprint, its size and its quarter turns.</summary>
[Serializable]
public class SkylightRecord
{
    public int id, size, x, y, turns;
    public SkylightSize Size => (SkylightSize)size;
    public RectInt Footprint => SkylightRules.Footprint(Size, x, y, turns);
}

[Serializable]
public class SkylightState
{
    public List<SkylightRecord> units = new();
    public int nextId = 1;
}

/// <summary>Sizes, prices and item numbers of the skylights (Mr Savage, 2026-12-24). Pure, tested. Runtime: <see cref="SkylightService"/>.
/// Design: docs/superpowers/specs/2026-12-24-skylights-roof-light-design.md</summary>
public static class SkylightRules
{
    static readonly (int item, string name, int price, Vector2Int squares)[] Table =
    {
        (1002, "Small Skylight",  2500,  new Vector2Int(1, 1)),
        (1003, "Medium Skylight", 5000,  new Vector2Int(2, 2)),
        (1004, "Large Skylight",  12500, new Vector2Int(4, 3)),
    };

    public static readonly SkylightSize[] All = { SkylightSize.Small, SkylightSize.Medium, SkylightSize.Large };

    /// <summary>The frame takes this much off every side of the opening (metres).</summary>
    public const float FrameWidth = 0.14f;

    public static int ItemId(SkylightSize s) => Table[(int)s].item;
    public static string Name(SkylightSize s) => Table[(int)s].name;
    public static int Price(SkylightSize s) => Table[(int)s].price;
    public static Vector2Int Squares(SkylightSize s) => Table[(int)s].squares;

    public static SkylightSize? OfItem(int itemId)
    {
        for (int i = 0; i < Table.Length; i++) if (Table[i].item == itemId) return (SkylightSize)i;
        return null;
    }

    public static RectInt Footprint(SkylightSize s, int x, int y, int turns)
    {
        var q = Squares(s);
        return (turns & 1) == 0 ? new RectInt(x, y, q.x, q.y) : new RectInt(x, y, q.y, q.x);
    }

    /// <summary>Why it cannot go here, or null when it can.</summary>
    public static string Problem(RectInt rect, Func<Vector2Int, bool> roof, Func<Vector2Int, bool> wall, IEnumerable<RectInt> skylights, IEnumerable<RectInt> coolers)
    {
        bool onWall = false; int roofed = 0;
        foreach (var c in rect.allPositionsWithin) { if (roof(c)) roofed++; else if (wall(c)) onWall = true; }
        if (roofed < rect.width * rect.height) return roofed > 0 && onWall ? "Not on top of a wall" : "It goes on the roof";
        foreach (var r in skylights) if (r.Overlaps(rect)) return "Another skylight is in the way";
        foreach (var r in coolers) if (r.Overlaps(rect)) return "A cooling unit is in the way";
        return null;
    }
}
