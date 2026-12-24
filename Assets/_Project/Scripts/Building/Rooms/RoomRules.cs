using System;
using System.Collections.Generic;
using UnityEngine;

// Saved as a number: add new ones at the end.
public enum RoomType { BuyerOffice, HrOffice, BreakRoom, DingyBathroom, ModernBathroom, ExecutiveBathroom }

/// <summary>Drag-out rooms (2026-12-23): the numbers and placement rules, no scene access. Sizes count the wall squares.</summary>
public static class RoomRules
{
    static (int w, int h) Smallest(RoomType t) => t switch { RoomType.HrOffice or RoomType.ModernBathroom => (6, 6), RoomType.BreakRoom => (7, 6), RoomType.ExecutiveBathroom => (7, 7), _ => (5, 5) };
    static (int basePrice, int perSquare) Cost(RoomType t) => t switch { RoomType.HrOffice => (25000, 500), RoomType.BreakRoom => (20000, 300),
        RoomType.DingyBathroom => (5500, 100), RoomType.ModernBathroom => (21200, 300), RoomType.ExecutiveBathroom => (98600, 600), _ => (35000, 500) };
    public const int WallId = 965, CornerId = 966, DoorId = 967, ChairId = 968, DeskId = 969, PlantId = 970, CoolerId = 971, RugId = 972, TeeId = 973;
    public const int VisitorChairId = 974, CabinetId = 975, VendingId = 976, HrDoorId = 977, BreakDoorId = 978,
                     CounterId = 979, FridgeId = 980, TableId = 981, ClockId = 982, BoardId = 983, BinId = 984;
    /// <summary>Bathrooms: their own solid walls, then a door, stall and sink for each tier (the first is the dingy one), and the attendant's stand.</summary>
    public const int BathWallId = 986, BathCornerId = 987, BathTeeId = 988, BathDoorId = 989, StallId = 992, SinkId = 995, StandId = 998, BathItem = 999;
    /// <summary>The build-bar item each room is drawn from (the old fixed rooms' ids, which still load in old saves).</summary>
    public const int BuyerItem = 942, HrItem = 943, BreakItem = 941;

    public static int ItemOf(RoomType t) => TierOf(t) is { } tier ? BathItem + (int)tier : t switch { RoomType.HrOffice => HrItem, RoomType.BreakRoom => BreakItem, _ => BuyerItem };
    public static RoomType? TypeOfItem(int id) => id switch { BuyerItem => RoomType.BuyerOffice, HrItem => RoomType.HrOffice, BreakItem => RoomType.BreakRoom,
        >= BathItem and < BathItem + 3 => RoomType.DingyBathroom + (id - BathItem), _ => null };
    public static BathroomTier? TierOf(RoomType t) => t >= RoomType.DingyBathroom && t <= RoomType.ExecutiveBathroom ? (BathroomTier)(t - RoomType.DingyBathroom) : null;
    public static bool IsStall(int id) => id >= StallId && id < StallId + 3;
    public static bool IsSink(int id) => id >= SinkId && id < SinkId + 3;
    public static string TitleOf(RoomType t) => t switch { RoomType.HrOffice => "HR Office", RoomType.BreakRoom => "Break Room",
        RoomType.DingyBathroom => "Dingy Bathroom", RoomType.ModernBathroom => "Modern Bathroom", RoomType.ExecutiveBathroom => "Executive Bathroom", _ => "Buyer's Office" };
    public static (int w, int h) SmallestSize(RoomType t) => Smallest(t);
    public static int StartingPrice(RoomType t) => Price(t, Smallest(t).w, Smallest(t).h);

    /// <summary>One door per room type: it carries that room's hourly cost.</summary>
    public static int DoorFor(RoomType t) => TierOf(t) is { } tier ? BathDoorId + (int)tier : t switch { RoomType.HrOffice => HrDoorId, RoomType.BreakRoom => BreakDoorId, _ => DoorId };
    public static bool IsDoor(int id) => id == DoorId || id == HrDoorId || id == BreakDoorId || (id >= BathDoorId && id < BathDoorId + 3);
    public static bool IsStructure(int id) => id == WallId || id == CornerId || id == TeeId || (id >= BathWallId && id <= BathTeeId) || IsDoor(id);
    /// <summary>The wall piece this room type is built of, for an office's wall, corner or T.</summary>
    public static int StructureFor(RoomType t, int officePiece) => TierOf(t) == null ? officePiece
        : officePiece switch { WallId => BathWallId, CornerId => BathCornerId, TeeId => BathTeeId, _ => officePiece };

    /// <summary>What a room of this size comes with: a bigger bathroom has more stalls.</summary>
    public static int[] Comes(RoomType t, int w, int h)
    {
        if (TierOf(t) is not { } tier) return Comes(t);
        var (mw, mh) = Smallest(t);
        int stalls = Mathf.Clamp((tier == BathroomTier.Dingy ? 2 : 3) + (w * h - mw * mh) / 10, 1, 8);
        var list = new List<int>();
        for (int i = 0; i < stalls; i++) list.Add(StallId + (int)tier);
        for (int i = 0; i < (stalls + 1) / 2; i++) list.Add(SinkId + (int)tier);
        if (tier == BathroomTier.Executive) { list.Add(StandId); list.Add(PlantId); }
        return list.ToArray();
    }

    /// <summary>What a room comes with, in the order it is put in.</summary>
    public static int[] Comes(RoomType t) => t switch
    {
        RoomType.DingyBathroom or RoomType.ModernBathroom or RoomType.ExecutiveBathroom => Comes(t, Smallest(t).w, Smallest(t).h),
        RoomType.HrOffice => new[] { ChairId, DeskId, VisitorChairId, CabinetId, CoolerId, PlantId, PlantId, VendingId },
        RoomType.BreakRoom => new[] { CounterId, FridgeId, TableId, BinId, ClockId, BoardId },
        _ => new[] { ChairId, DeskId, PlantId, PlantId }
    };

    /// <summary>Stands with its back to a wall, facing into the room.</summary>
    public static bool IsWallPiece(int id) => id == CabinetId || id == VendingId || id == CounterId || id == FridgeId || id == ClockId || id == BoardId || IsStall(id) || IsSink(id) || id == StandId;
    static bool IsWalkThrough(int id) => id == ClockId || id == BoardId;

    /// <summary>The squares a piece takes up.</summary>
    public static IEnumerable<Vector2Int> Cells(int id, Vector2Int at, int turns)
    {
        if (id == RugId || id == TableId)
        {
            for (int x = 0; x < 2; x++)
                for (int y = 0; y < 2; y++) yield return at + new Vector2Int(x, y);
            yield break;
        }
        yield return at;
        if (id != CounterId) yield break;
        var front = Front(turns);
        var side = new Vector2Int(front.y, -front.x);
        yield return at + side;
        yield return at - side;
    }

    /// <summary>Which way to turn a wall piece standing here so its back is on a wall, or -1. <paramref name="prefer"/> wins when it works.</summary>
    public static int WallTurns(RectInt room, Vector2Int door, int id, Vector2Int at, int prefer)
    {
        for (int i = 0; i < 4; i++)
        {
            int turns = (prefer + i) & 3;
            bool ok = true;
            foreach (var c in Cells(id, at, turns)) ok &= IsInside(room, c) && BacksOnWall(room, door, c, turns);
            if (ok) return turns;
        }
        return -1;
    }

    static bool BacksOnWall(RectInt room, Vector2Int door, Vector2Int cell, int turns)
    {
        var back = cell - Front(turns);
        return back != door && IsWall(room, back);
    }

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
        if (t == RoomType.BreakRoom || TierOf(t) != null) return 0;   // nobody has their desk there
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
    public static HashSet<Vector2Int> WindowSquares(IEnumerable<RectInt> rooms, Func<Vector2Int, bool> outdoors, IEnumerable<RectInt> solid = null)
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
        if (solid != null) foreach (var r in solid) want.RemoveWhere(c => IsWall(r, c));   // a bathroom keeps its walls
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
    /// under them), wall pieces with their back to a wall, every desk in front of a chair, and a way from the door to every chair and to
    /// whatever people use. A chair keeps the square for its desk free; in the HR office also the square across the desk, for a visitor.</summary>
    public static bool LayoutAllowed(RectInt room, Vector2Int door, IReadOnlyList<(int id, Vector2Int at, int turns)> pieces, RoomType type = RoomType.BuyerOffice)
    {
        var inside = Inside(room, door);
        var taken = new HashSet<Vector2Int>();
        var solid = new HashSet<Vector2Int>();
        var rugs = new HashSet<Vector2Int>();
        foreach (var (id, at, turns) in pieces)
            foreach (var c in Cells(id, at, turns))
            {
                if (!IsInside(room, c)) return false;
                if (id == RugId) { if (!rugs.Add(c)) return false; continue; }
                if (c == inside || !taken.Add(c) || (IsWallPiece(id) && !BacksOnWall(room, door, c, turns))) return false;
                if (!IsWalkThrough(id)) solid.Add(c);
            }

        var deskPlaces = new HashSet<Vector2Int>();
        var visitorPlaces = new Dictionary<Vector2Int, int>();   // square -> the way the visitor faces
        foreach (var (id, at, turns) in pieces)
        {
            if (id != ChairId) continue;
            var front = Front(turns);
            if (!IsInside(room, at + front) || !deskPlaces.Add(at + front)) return false;
            if (type != RoomType.HrOffice) continue;
            var across = at + front * 2;
            if (!IsInside(room, across) || across == inside || visitorPlaces.ContainsKey(across)) return false;
            visitorPlaces[across] = (turns + 2) & 3;
        }
        foreach (var (id, at, turns) in pieces)
        {
            if (id == RugId) continue;
            foreach (var c in Cells(id, at, turns))
            {
                if (deskPlaces.Contains(c) != (id == DeskId)) return false;
                if (id == VisitorChairId) { if (!visitorPlaces.TryGetValue(c, out int want) || want != (turns & 3)) return false; }
                else if (visitorPlaces.ContainsKey(c)) return false;
            }
        }
        solid.UnionWith(deskPlaces);
        solid.UnionWith(visitorPlaces.Keys);
        if (solid.Contains(inside)) return false;

        bool Reach(IEnumerable<Vector2Int> squares)
        {
            foreach (var c in squares) if (CanReach(room, inside, c, solid)) return true;
            return false;
        }
        IEnumerable<Vector2Int> Around(Vector2Int[] cells)
        {
            foreach (var c in cells) { yield return c + Vector2Int.up; yield return c + Vector2Int.down; yield return c + Vector2Int.left; yield return c + Vector2Int.right; }
        }
        foreach (var (id, at, turns) in pieces)
        {
            var cells = new List<Vector2Int>(Cells(id, at, turns)).ToArray();
            if ((id == ChairId || id == VisitorChairId) && !Reach(BesideChair(at, turns))) return false;
            if ((id == CounterId || id == FridgeId || id == VendingId || id == CabinetId || IsStall(id) || IsSink(id) || id == StandId) && !Reach(System.Array.ConvertAll(cells, c => c + Front(turns)))) return false;
            if (id == TableId && !Reach(Around(cells))) return false;
            if (id == ClockId && !Reach(cells)) return false;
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
