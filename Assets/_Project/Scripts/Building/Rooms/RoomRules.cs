using System;
using System.Collections.Generic;
using UnityEngine;

public enum RoomType { BuyerOffice }

/// <summary>Drag-out rooms (2026-12-23): the numbers and placement rules, no scene access. Sizes count the wall squares.</summary>
public static class RoomRules
{
    static (int w, int h) Smallest(RoomType t) => (5, 5);
    static (int basePrice, int perSquare) Cost(RoomType t) => (35000, 500);
    public const int WallId = 965, CornerId = 966, DoorId = 967, ChairId = 968, DeskId = 969, PlantId = 970, CoolerId = 971, RugId = 972, TeeId = 973;
    public static bool IsStructure(int id) => id == WallId || id == CornerId || id == DoorId || id == TeeId;
    /// <summary>A paid extra. The chair stands for the chair and desk together.</summary>
    public static int ExtraPrice(int id) => id switch { PlantId => 150, CoolerId => 500, RugId => 300, ChairId => 2500, _ => 0 };
    public const int MaxMorale = 10;

    public static bool Fits(RoomType t, int w, int h)
    {
        var (mw, mh) = Smallest(t);
        return (w >= mw && h >= mh) || (w >= mh && h >= mw);
    }

    public static int Price(RoomType t, int w, int h) => Cost(t).basePrice + Cost(t).perSquare * w * h;

    public static int MoraleBonus(RoomType t, int w, int h)
    {
        var (mw, mh) = Smallest(t);
        return Mathf.Clamp((w * h - mw * mh) / 3, 0, MaxMorale);
    }

    static bool IsInside(RectInt r, Vector2Int c) => c.x > r.xMin && c.x < r.xMax - 1 && c.y > r.yMin && c.y < r.yMax - 1;

    /// <summary>Would a new room get in the way of one that is there? Sharing a wall is fine; its inside and the square outside its door are not.</summary>
    public static bool Clash(RectInt rect, RectInt other, Vector2Int otherDoor)
    {
        foreach (var c in rect.allPositionsWithin) if (IsInside(other, c)) return true;
        return rect.Contains(Outside(other, otherDoor));
    }

    public static bool IsWall(RectInt room, Vector2Int c) => room.Contains(c) && !IsInside(room, c);

    /// <summary>Squares where a building wall an office leans on should be a window wall: a side of some office that faces outdoors.
    /// Never a corner of any office, where walls butt into each other.</summary>
    public static HashSet<Vector2Int> WindowSquares(IEnumerable<RectInt> rooms, Func<Vector2Int, bool> outdoors)
    {
        var want = new HashSet<Vector2Int>();
        var corners = new HashSet<Vector2Int>();
        foreach (var r in rooms)
            foreach (var c in r.allPositionsWithin)
            {
                if (!IsWall(r, c)) continue;
                if (IsCorner(r, c)) { corners.Add(c); continue; }
                var outward = c.x == r.xMin ? Vector2Int.left : c.x == r.xMax - 1 ? Vector2Int.right
                            : c.y == r.yMin ? Vector2Int.down : Vector2Int.up;
                if (outdoors(c + outward)) want.Add(c);
            }
        want.ExceptWith(corners);
        return want;
    }

    public static bool IsCorner(RectInt room, Vector2Int c) =>
        (c.x == room.xMin || c.x == room.xMax - 1) && (c.y == room.yMin || c.y == room.yMax - 1);

    static Vector2Int InStep(RectInt room, Vector2Int door) =>
        door.x == room.xMin ? Vector2Int.right : door.x == room.xMax - 1 ? Vector2Int.left
        : door.y == room.yMin ? Vector2Int.up : Vector2Int.down;

    public static Vector2Int Inside(RectInt room, Vector2Int door) => door + InStep(room, door);
    public static Vector2Int Outside(RectInt room, Vector2Int door) => door - InStep(room, door);

    public static bool DoorAllowed(RectInt room, Vector2Int c, Func<Vector2Int, bool> openFloor) =>
        IsWall(room, c) && !IsCorner(room, c) && openFloor(Inside(room, c)) && openFloor(Outside(room, c));

    /// <summary>Quarter turns that put a door's inside (+Z) into the room.</summary>
    public static int DoorTurns(RectInt room, Vector2Int door)
    {
        var step = InStep(room, door);
        return step == Vector2Int.up ? 0 : step == Vector2Int.right ? 1 : step == Vector2Int.down ? 2 : 3;
    }

    /// <summary>The office wall piece and quarter turns for a square whose neighbours to the north, east, south and west hold walls.
    /// At 0 turns the wall runs east-west, the corner joins south and east, the T all but north. Four ways uses the T.</summary>
    public static (int id, int turns) WallPiece(bool n, bool e, bool s, bool w)
    {
        int count = (n ? 1 : 0) + (e ? 1 : 0) + (s ? 1 : 0) + (w ? 1 : 0);
        if (count >= 3) return (TeeId, !n ? 0 : !e ? 1 : !s ? 2 : !w ? 3 : 0);
        if (count == 2 && n != s) return (CornerId, s && e ? 0 : s ? 1 : w ? 2 : 3);
        return (WallId, (n || s) && !(e || w) ? 1 : 0);
    }

    /// <summary>Can someone walk from one inside square to another without crossing a blocked one?</summary>
    public static bool CanReach(RectInt room, Vector2Int from, Vector2Int to, ICollection<Vector2Int> blocked)
    {
        if (!IsInside(room, from) || !IsInside(room, to) || blocked.Contains(from) || blocked.Contains(to)) return false;
        var seen = new HashSet<Vector2Int> { from };
        var open = new Queue<Vector2Int>();
        open.Enqueue(from);
        while (open.Count > 0)
        {
            var c = open.Dequeue();
            if (c == to) return true;
            foreach (var n in new[] { c + Vector2Int.up, c + Vector2Int.down, c + Vector2Int.left, c + Vector2Int.right })
                if (IsInside(room, n) && !blocked.Contains(n) && seen.Add(n)) open.Enqueue(n);
        }
        return false;
    }

    public static Vector2Int Front(int turns) => (turns & 3) switch
    {
        0 => Vector2Int.up, 1 => Vector2Int.right, 2 => Vector2Int.down, _ => Vector2Int.left
    };

    /// <summary>The squares someone can stand on to get into a chair: either side of it, or behind.</summary>
    public static Vector2Int[] BesideChair(Vector2Int chair, int turns)
    {
        var front = Front(turns);
        var side = new Vector2Int(front.y, -front.x);
        return new[] { chair + side, chair - side, chair - front };
    }

    /// <summary>Does this furniture leave the room usable? Everything inside and off the door's square, one thing per square (a rug may lie
    /// under them), every desk in front of a chair, and a way from the door to every chair. A chair keeps the square for its desk free.</summary>
    public static bool LayoutAllowed(RectInt room, Vector2Int door, IReadOnlyList<(int id, Vector2Int at, int turns)> pieces)
    {
        var inside = Inside(room, door);
        var solid = new HashSet<Vector2Int>();
        var rugs = new HashSet<Vector2Int>();
        foreach (var (id, at, _) in pieces)
        {
            if (id == RugId)
            {
                for (int x = 0; x < 2; x++)
                    for (int y = 0; y < 2; y++)
                        if (!IsInside(room, at + new Vector2Int(x, y)) || !rugs.Add(at + new Vector2Int(x, y))) return false;
            }
            else if (!IsInside(room, at) || at == inside || !solid.Add(at)) return false;
        }

        var deskPlaces = new HashSet<Vector2Int>();
        foreach (var (id, at, turns) in pieces) if (id == ChairId && (!IsInside(room, at + Front(turns)) || !deskPlaces.Add(at + Front(turns)))) return false;
        foreach (var (id, at, _) in pieces)
        {
            if (id == RugId) continue;
            if (deskPlaces.Contains(at) != (id == DeskId)) return false;
        }
        solid.UnionWith(deskPlaces);
        if (solid.Contains(inside)) return false;
        foreach (var (id, at, turns) in pieces)
        {
            if (id != ChairId) continue;
            bool reach = false;
            foreach (var c in BesideChair(at, turns)) reach |= CanReach(room, inside, c, solid);
            if (!reach) return false;
        }
        return true;
    }

    /// <summary>Chair front at 0 turns is +y, then clockwise. The desk lies across the chair: one of its squares is the
    /// square in front, and none reaches further out or back.</summary>
    public static bool DeskAllowed(Vector2Int chair, int chairTurns, IReadOnlyList<Vector2Int> deskCells)
    {
        var front = Front(chairTurns);
        bool touches = false;
        foreach (var c in deskCells)
        {
            var d = c - chair;
            if (d.x * front.x + d.y * front.y != 1) return false;
            if (c == chair + front) touches = true;
        }
        return touches;
    }
}
