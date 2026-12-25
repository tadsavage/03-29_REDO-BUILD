using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The second floor's numbers and rules (2026-12-24, design docs/superpowers/specs/2026-12-24-second-floor-design.md). No scene access.
/// Squares are grid squares; turns are quarter turns clockwise seen from above, as placed objects turn.
/// </summary>
public static class SecondFloorRules
{
    public const int DeckId = 1002, IndustrialId = 1003, SpiralId = 1004;
    public const int DeckPrice = 250, IndustrialPrice = 12000, SpiralPrice = 7500;

    /// <summary>The deck's surface above the ground floor's: the industrial stair, bottom to landing.</summary>
    public const float Rise = 4.64f;
    public const float Thickness = 0.25f;
    /// <summary>Nothing taller may stand under a deck.</summary>
    public const float TallestUnder = 4.2f;
    public const float UpperWall = 3.3f, UnderWall = 4.3f;

    static readonly Vector2Int[] Sides = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    // Industrial: climb straight up (+y), then a landing left on the left side. Root = the flight's near left square.
    static readonly Vector2Int[] IndustrialSquares = Squares((0, 0, 2, 5), (-2, 5, 4, 2));
    static readonly Vector2Int[] IndustrialExits = { new(-3, 5), new(-3, 6) };
    static readonly Vector2Int[] IndustrialFoot = { new(0, -1), new(1, -1) };

    // Spiral: one turn to the left round the middle square; its landing plate is the far right quarter.
    static readonly Vector2Int[] SpiralSquares = Squares((-1, -1, 3, 3));
    static readonly Vector2Int[] SpiralExits = { new(2, 1), new(1, 2) };
    static readonly Vector2Int[] SpiralFoot = { new(2, -1), new(2, 0), new(1, -2) };

    static Vector2Int[] Squares(params (int x, int y, int w, int h)[] blocks)
    {
        var all = new List<Vector2Int>();
        foreach (var b in blocks)
            for (int x = 0; x < b.w; x++)
                for (int y = 0; y < b.h; y++) all.Add(new Vector2Int(b.x + x, b.y + y));
        return all.ToArray();
    }

    public static bool IsStair(int id) => id == IndustrialId || id == SpiralId;
    public static int StairPrice(int id) => id == IndustrialId ? IndustrialPrice : id == SpiralId ? SpiralPrice : 0;

    public static Vector2Int Turn(Vector2Int o, int turns)
    {
        for (int i = turns & 3; i > 0; i--) o = new Vector2Int(o.y, -o.x);
        return o;
    }

    static Vector2Int[] Placed(Vector2Int[] offsets, Vector2Int root, int turns) => System.Array.ConvertAll(offsets, o => root + Turn(o, turns));

    /// <summary>The ground floor squares a stair stands on.</summary>
    public static Vector2Int[] StairSquares(int id, Vector2Int root, int turns) => Placed(id == SpiralId ? SpiralSquares : IndustrialSquares, root, turns);
    /// <summary>Where people step off at the top: one of these has to be deck.</summary>
    public static Vector2Int[] StairExits(int id, Vector2Int root, int turns) => Placed(id == SpiralId ? SpiralExits : IndustrialExits, root, turns);
    /// <summary>Where people come from at the bottom: one of these has to be free floor.</summary>
    public static Vector2Int[] StairFoot(int id, Vector2Int root, int turns) => Placed(id == SpiralId ? SpiralFoot : IndustrialFoot, root, turns);

    /// <summary>Every open side of the deck, except where a stair arrives.</summary>
    public static HashSet<(Vector2Int cell, Vector2Int side)> Railings(ISet<Vector2Int> deck, ISet<Vector2Int> exits, ISet<Vector2Int> stairSquares)
    {
        var rails = new HashSet<(Vector2Int, Vector2Int)>();
        foreach (var c in deck)
            foreach (var side in Sides)
                if (!deck.Contains(c + side) && !(exits.Contains(c) && stairSquares.Contains(c + side))) rails.Add((c, side));
        return rails;
    }

    /// <summary>The deck squares people can walk to from the stairs without crossing a room.</summary>
    public static HashSet<Vector2Int> Reachable(ISet<Vector2Int> deck, IEnumerable<Vector2Int> exits, IReadOnlyList<RectInt> rooms)
    {
        bool Open(Vector2Int c)
        {
            if (!deck.Contains(c)) return false;
            foreach (var r in rooms) if (r.Contains(c)) return false;
            return true;
        }
        var seen = new HashSet<Vector2Int>();
        var next = new Queue<Vector2Int>();
        foreach (var e in exits) if (Open(e) && seen.Add(e)) next.Enqueue(e);
        while (next.Count > 0)
        {
            var c = next.Dequeue();
            foreach (var side in Sides) if (Open(c + side) && seen.Add(c + side)) next.Enqueue(c + side);
        }
        return seen;
    }

    /// <summary>Does every room stand wholly on the deck, with a way from a stair to its door?</summary>
    public static bool AllServed(ISet<Vector2Int> deck, IEnumerable<Vector2Int> exits, IReadOnlyList<(RectInt rect, Vector2Int door)> rooms)
    {
        if (rooms.Count == 0) return true;
        var rects = new RectInt[rooms.Count];
        for (int i = 0; i < rects.Length; i++) rects[i] = rooms[i].rect;
        var reach = Reachable(deck, exits, rects);
        foreach (var (rect, door) in rooms)
        {
            foreach (var c in rect.allPositionsWithin) if (!deck.Contains(c)) return false;
            if (!reach.Contains(RoomRules.Outside(rect, door))) return false;
        }
        return true;
    }
}
