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
    /// <summary>Where an upstairs room stands in the outside wall: the wall below ends just under the deck's surface, the room's own wall goes
    /// on from there to the top of the walls beside it.</summary>
    public const float OuterLower = Rise - 0.01f, OuterUpper = 9f - Rise;

    static readonly Vector2Int[] s_ways = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    /// <summary>The ways a wall that gave its upper half to an upstairs room still goes on at full height: towards a neighbour that runs up
    /// and did not give its own.</summary>
    public static List<Vector2Int> GoesOn(Vector2Int c, ICollection<Vector2Int> given, System.Func<Vector2Int, bool> runsUp)
    {
        var ways = new List<Vector2Int>();
        foreach (var way in s_ways) if (!given.Contains(c + way) && runsUp(c + way)) ways.Add(way);
        return ways;
    }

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

    // The deck comes in two kinds (Mr Savage, 2026-12-24). In the open it ends in a beam and a railing. Against a wall that runs up past it
    // it is floor only, up to the middle of that wall. "Walled" = deck squares with such a wall on them, "beside" = such walls next to the deck.

    /// <summary>The sides where the deck ends in the open.</summary>
    public static HashSet<(Vector2Int cell, Vector2Int side)> OpenSides(ISet<Vector2Int> deck, ISet<Vector2Int> walled = null, ISet<Vector2Int> beside = null)
    {
        var open = new HashSet<(Vector2Int, Vector2Int)>();
        foreach (var c in deck)
            if (walled == null || !walled.Contains(c))
                foreach (var side in Sides)
                    if (!deck.Contains(c + side) && (beside == null || !beside.Contains(c + side))) open.Add((c, side));
        return open;
    }

    /// <summary>Every open side of the deck, except where a stair arrives.</summary>
    public static HashSet<(Vector2Int cell, Vector2Int side)> Railings(ISet<Vector2Int> deck, ISet<Vector2Int> exits, ISet<Vector2Int> stairSquares,
        ISet<Vector2Int> walled = null, ISet<Vector2Int> beside = null)
    {
        var rails = OpenSides(deck, walled, beside);
        rails.RemoveWhere(r => exits.Contains(r.cell) && stairSquares.Contains(r.cell + r.side));
        return rails;
    }

    /// <summary>One quarter of a square, as a bit: x and y run from -1 to 2, where 0 and 1 are the square's own halves.</summary>
    public static int Quarter(int x, int y) => 1 << ((y + 1) * 4 + x + 1);
    public static readonly int WholeSquare = Quarter(0, 0) | Quarter(1, 0) | Quarter(0, 1) | Quarter(1, 1);

    /// <summary>Which quarters of floor a deck square draws: its own, without what would stick out behind a wall, and what is missing up to
    /// the middle of a wall next to it.</summary>
    public static int FloorQuarters(Vector2Int c, ISet<Vector2Int> deck, ISet<Vector2Int> walled, ISet<Vector2Int> beside, ISet<Vector2Int> outdoors)
    {
        int all = 0;
        if (walled.Contains(c))
        {
            bool Goes(Vector2Int o) => deck.Contains(o) || beside.Contains(o);
            for (int x = 0; x < 2; x++)
                for (int y = 0; y < 2; y++)
                {
                    Vector2Int a = c + new Vector2Int(x * 2 - 1, 0), b = c + new Vector2Int(0, y * 2 - 1), far = new(a.x, b.y);
                    if (Goes(a) && Goes(b) && (Goes(far) || (!outdoors.Contains(far) && (beside.Contains(a) || beside.Contains(b))))) all |= Quarter(x, y);
                }
            return all;
        }

        all = WholeSquare;
        foreach (var side in Sides)
        {
            var w = c + side;
            if (deck.Contains(w) || !beside.Contains(w)) continue;
            var along = new Vector2Int(Mathf.Abs(side.y), Mathf.Abs(side.x));
            for (int half = 0; half < 2; half++)
            {
                // Where the deck goes round the end of a wall, two squares meet in one quarter: the first one draws it.
                var other = w + along * (half * 2 - 1);
                if (deck.Contains(other) && !walled.Contains(other) && (other.x < c.x || (other.x == c.x && other.y < c.y))) continue;
                all |= side.x != 0 ? Quarter(side.x > 0 ? 2 : -1, half) : Quarter(half, side.y > 0 ? 2 : -1);
            }
        }
        for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            {
                Vector2Int a = c + new Vector2Int(x, 0), b = c + new Vector2Int(0, y), far = c + new Vector2Int(x, y);
                if (!deck.Contains(a) && !deck.Contains(b) && !deck.Contains(far) && beside.Contains(a) && beside.Contains(b) && beside.Contains(far))
                    all |= Quarter(x > 0 ? 2 : -1, y > 0 ? 2 : -1);
            }
        return all;
    }

    /// <summary>The deck squares people can walk to from the stairs without crossing a room or a wall.</summary>
    public static HashSet<Vector2Int> Reachable(ISet<Vector2Int> deck, IEnumerable<Vector2Int> exits, IReadOnlyList<RectInt> rooms, ISet<Vector2Int> walled = null)
    {
        bool Open(Vector2Int c)
        {
            if (!deck.Contains(c) || (walled != null && walled.Contains(c))) return false;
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
    public static bool AllServed(ISet<Vector2Int> deck, IEnumerable<Vector2Int> exits, IReadOnlyList<(RectInt rect, Vector2Int door)> rooms, ISet<Vector2Int> walled = null)
    {
        if (rooms.Count == 0) return true;
        var rects = new RectInt[rooms.Count];
        for (int i = 0; i < rects.Length; i++) rects[i] = rooms[i].rect;
        var reach = Reachable(deck, exits, rects, walled);
        foreach (var (rect, door) in rooms)
        {
            foreach (var c in rect.allPositionsWithin) if (!deck.Contains(c)) return false;
            if (!reach.Contains(RoomRules.Outside(rect, door))) return false;
        }
        return true;
    }
}
