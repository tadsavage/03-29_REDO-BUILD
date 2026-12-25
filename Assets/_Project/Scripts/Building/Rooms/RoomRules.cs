using System;
using System.Collections.Generic;
using UnityEngine;

// Saved as a number: add new ones at the end.
public enum RoomType { BuyerOffice, HrOffice, BreakRoom, DingyBathroom, ModernBathroom, ExecutiveBathroom, MaintenanceShop }

/// <summary>Drag-out rooms (2026-12-23): the numbers and placement rules, no scene access. Sizes count the wall squares.</summary>
public static class RoomRules
{
    static (int w, int h) Smallest(RoomType t) => t switch { RoomType.HrOffice or RoomType.ModernBathroom => (6, 6), RoomType.BreakRoom => (7, 6), RoomType.ExecutiveBathroom => (7, 7), RoomType.MaintenanceShop => (8, 8), _ => (5, 5) };
    static (int basePrice, int perSquare) Cost(RoomType t) => t switch { RoomType.HrOffice => (25000, 500), RoomType.BreakRoom => (20000, 300),
        RoomType.DingyBathroom => (5500, 100), RoomType.ModernBathroom => (21200, 300), RoomType.ExecutiveBathroom => (98600, 600), RoomType.MaintenanceShop => (17200, 200), _ => (35000, 500) };
    public const int WallId = 965, CornerId = 966, DoorId = 967, ChairId = 968, DeskId = 969, PlantId = 970, CoolerId = 971, RugId = 972, TeeId = 973;
    public const int VisitorChairId = 974, CabinetId = 975, VendingId = 976, HrDoorId = 977, BreakDoorId = 978,
                     CounterId = 979, FridgeId = 980, TableId = 981, ClockId = 982, BoardId = 983, BinId = 984;
    /// <summary>Bathrooms: their own solid walls, then a door, stall and sink for each tier (the first is the dingy one), and the attendant's stand.</summary>
    public const int BathWallId = 986, BathCornerId = 987, BathTeeId = 988, BathDoorId = 989, StallId = 992, SinkId = 995, StandId = 998, BathItem = 999;
    /// <summary>Maintenance shop: a roll-up door three squares wide (its middle, and the piece on both sides of it), a 3 x 3 repair bay with a winch, and the tools.</summary>
    public const int ShopItem = 1005, ShopDoorId = 1006, ShopDoorSideId = 1007, BayId = 1008, WorkbenchId = 1009, ToolChestId = 1010,
                     PartsShelfId = 1011, WelderId = 1012, GreaseId = 1013, TireRackId = 1014, CalendarId = 1015;
    /// <summary>The build-bar item each room is drawn from (the old fixed rooms' ids, which still load in old saves).</summary>
    public const int BuyerItem = 942, HrItem = 943, BreakItem = 941;
    /// <summary>The 1x1 foundation laid under a room that is dragged out over bare ground.</summary>
    public const int FoundationId = 964;

    public static int ItemOf(RoomType t) => TierOf(t) is { } tier ? BathItem + (int)tier : t switch { RoomType.HrOffice => HrItem, RoomType.BreakRoom => BreakItem, RoomType.MaintenanceShop => ShopItem, _ => BuyerItem };
    public static RoomType? TypeOfItem(int id) => id switch { BuyerItem => RoomType.BuyerOffice, HrItem => RoomType.HrOffice, BreakItem => RoomType.BreakRoom, ShopItem => RoomType.MaintenanceShop,
        >= BathItem and < BathItem + 3 => RoomType.DingyBathroom + (id - BathItem), _ => null };
    public static BathroomTier? TierOf(RoomType t) => t >= RoomType.DingyBathroom && t <= RoomType.ExecutiveBathroom ? (BathroomTier)(t - RoomType.DingyBathroom) : null;
    /// <summary>Walls nobody looks through: never made into windows.</summary>
    public static bool SolidWalls(RoomType t) => t == RoomType.MaintenanceShop || TierOf(t) != null;
    public static bool GroundOnly(RoomType t) => t == RoomType.MaintenanceShop;
    public static bool IsStall(int id) => id >= StallId && id < StallId + 3;
    public static bool IsSink(int id) => id >= SinkId && id < SinkId + 3;
    public static string TitleOf(RoomType t) => t switch { RoomType.HrOffice => "HR Office", RoomType.BreakRoom => "Break Room",
        RoomType.DingyBathroom => "Dingy Bathroom", RoomType.ModernBathroom => "Modern Bathroom", RoomType.ExecutiveBathroom => "Executive Bathroom", RoomType.MaintenanceShop => "Maintenance Shop", _ => "Buyer's Office" };
    public static (int w, int h) SmallestSize(RoomType t) => Smallest(t);
    public static int StartingPrice(RoomType t) => Price(t, Smallest(t).w, Smallest(t).h);

    /// <summary>One door per room type: it carries that room's hourly cost.</summary>
    public static int DoorFor(RoomType t) => TierOf(t) is { } tier ? BathDoorId + (int)tier : t switch { RoomType.HrOffice => HrDoorId, RoomType.BreakRoom => BreakDoorId, RoomType.MaintenanceShop => ShopDoorId, _ => DoorId };
    /// <summary>The one piece per room that is its door (the middle of a wide one).</summary>
    public static bool IsDoor(int id) => id == ShopDoorId || id == DoorId || id == HrDoorId || id == BreakDoorId || (id >= BathDoorId && id < BathDoorId + 3);
    public static bool IsStructure(int id) => id == WallId || id == CornerId || id == TeeId || (id >= BathWallId && id <= BathTeeId) || id == ShopDoorSideId || IsDoor(id);
    /// <summary>The wall piece this room type is built of, for an office's wall, corner or T.</summary>
    public static int StructureFor(RoomType t, int officePiece) => !SolidWalls(t) ? officePiece
        : officePiece switch { WallId => BathWallId, CornerId => BathCornerId, TeeId => BathTeeId, _ => officePiece };

    /// <summary>What a room of this size comes with: a bigger bathroom has more stalls.</summary>
    public static int[] Comes(RoomType t, int w, int h)
    {
        var (mw, mh) = Smallest(t);
        if (t == RoomType.MaintenanceShop)
        {
            var tools = new List<int>();
            for (int i = 0; i < Mathf.Clamp(1 + (w * h - mw * mh) / 40, 1, 3); i++) tools.Add(BayId);
            tools.AddRange(new[] { WorkbenchId, ToolChestId, ToolChestId, PartsShelfId, WelderId, GreaseId, TireRackId, CalendarId });
            return tools.ToArray();
        }
        if (TierOf(t) is not { } tier) return Comes(t);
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
        RoomType.DingyBathroom or RoomType.ModernBathroom or RoomType.ExecutiveBathroom or RoomType.MaintenanceShop => Comes(t, Smallest(t).w, Smallest(t).h),
        RoomType.HrOffice => new[] { ChairId, DeskId, VisitorChairId, CabinetId, CoolerId, PlantId, PlantId, VendingId },
        RoomType.BreakRoom => new[] { CounterId, FridgeId, TableId, BinId, ClockId, BoardId },
        _ => new[] { ChairId, DeskId, PlantId, PlantId }
    };

    /// <summary>Stands with its back to a wall, facing into the room.</summary>
    public static bool IsWallPiece(int id) => id == CabinetId || id == VendingId || id == CounterId || id == FridgeId || id == ClockId || id == BoardId || IsStall(id) || IsSink(id) || id == StandId
        || (id >= WorkbenchId && id <= CalendarId);
    static bool IsWalkThrough(int id) => id == ClockId || id == BoardId || id == CalendarId || id == BayId;

    static readonly Vector2Int[] Around = { new(-1, -1), new(0, -1), new(1, -1), new(-1, 0), new(1, 0), new(-1, 1), new(0, 1), new(1, 1) };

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
        if (id == BayId) { foreach (var o in Around) yield return at + o; yield break; }
        if (id != CounterId && id != WorkbenchId) yield break;
        var front = Front(turns);
        var side = new Vector2Int(front.y, -front.x);
        yield return at + side;
        yield return at - side;
    }

    /// <summary>Which way to turn a wall piece standing here so its back is on a wall, or -1. <paramref name="prefer"/> wins when it works.</summary>
    public static int WallTurns(RectInt room, Vector2Int door, int id, Vector2Int at, int prefer, RoomType type = RoomType.BuyerOffice)
    {
        for (int i = 0; i < 4; i++)
        {
            int turns = (prefer + i) & 3;
            bool ok = true;
            foreach (var c in Cells(id, at, turns)) ok &= IsInside(room, c) && BacksOnWall(room, DoorCells(type, room, door), c, turns);
            if (ok) return turns;
        }
        return -1;
    }

    static bool BacksOnWall(RectInt room, Vector2Int[] door, Vector2Int cell, int turns)
    {
        var back = cell - Front(turns);
        return Array.IndexOf(door, back) < 0 && IsWall(room, back);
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
        if (t == RoomType.BreakRoom || SolidWalls(t)) return 0;   // nobody has their desk there
        var (mw, mh) = Smallest(t);
        return Mathf.Clamp((w * h - mw * mh) / 3, 0, MaxMorale);
    }

    static bool IsInside(RectInt r, Vector2Int c) => c.x > r.xMin && c.x < r.xMax - 1 && c.y > r.yMin && c.y < r.yMax - 1;

    /// <summary>Would a new room get in the way of one that is there? Sharing a wall is fine; its inside and the square outside its door are not.</summary>
    public static bool Clash(RectInt rect, RectInt other, Vector2Int otherDoor, RoomType otherType = RoomType.BuyerOffice)
    {
        foreach (var c in rect.allPositionsWithin) if (IsInside(other, c)) return true;
        foreach (var c in DoorCells(otherType, other, otherDoor)) if (rect.Contains(Outside(other, c))) return true;
        return false;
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

    /// <summary>The wall squares a room's door takes up, the middle one first: three for the maintenance shop, one for any other room.</summary>
    public static Vector2Int[] DoorCells(RoomType t, RectInt room, Vector2Int door)
    {
        if (t != RoomType.MaintenanceShop) return new[] { door };
        var step = InStep(room, door);
        var side = new Vector2Int(step.y, -step.x);
        return new[] { door, door + side, door - side };
    }

    public static bool DoorAllowed(RoomType t, RectInt room, Vector2Int c, Func<Vector2Int, bool> openFloor)
    {
        if (!IsWall(room, c) || IsCorner(room, c)) return false;
        foreach (var d in DoorCells(t, room, c)) if (!DoorAllowed(room, d, openFloor)) return false;
        return true;
    }

    static readonly Vector2Int[] Sides = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    /// <summary>A side that runs right beside a wall moves onto it, so the two rooms have one wall, not two.</summary>
    public static RectInt Snap(RectInt r, Func<Vector2Int, bool> wall)
    {
        if (r.width < 3 || r.height < 3) return r;
        bool Side(Vector2Int out_)
        {
            bool flat = out_.x == 0;
            var start = out_ == Vector2Int.up ? new Vector2Int(r.xMin, r.yMax - 1) : out_ == Vector2Int.right ? new Vector2Int(r.xMax - 1, r.yMin) : new Vector2Int(r.xMin, r.yMin);
            var step = flat ? Vector2Int.right : Vector2Int.up;
            int length = flat ? r.width : r.height, run = 0, best = 0;
            for (int i = 0; i < length; i++)
            {
                if (i > 0 && i < length - 1 && wall(start + step * i)) return false;   // already on a wall
                run = wall(start + step * i + out_) ? run + 1 : 0;
                best = Mathf.Max(best, run);
            }
            return best >= 2;   // one square alone is a wall that only butts in here
        }
        int left = Side(Vector2Int.left) ? 1 : 0, right = Side(Vector2Int.right) ? 1 : 0, down = Side(Vector2Int.down) ? 1 : 0, up = Side(Vector2Int.up) ? 1 : 0;
        return new RectInt(r.x - left, r.y - down, r.width + left + right, r.height + down + up);
    }

    /// <summary>Which ways the wall on this square goes (north, east, south, west): round every room that uses it, and out along any wall
    /// that runs on from it.</summary>
    public static (bool n, bool e, bool s, bool w) Arms(Vector2Int c, IEnumerable<RectInt> rooms, Func<Vector2Int, bool> wall)
    {
        var arm = new bool[4];
        foreach (var room in rooms)
        {
            if (!IsWall(room, c)) continue;
            for (int i = 0; i < 4; i++)
            {
                var next = c + Sides[i];
                arm[i] |= IsWall(room, next) || (!room.Contains(next) && wall(next) && wall(next + Sides[i]));
            }
        }
        return (arm[0], arm[1], arm[2], arm[3]);
    }

    /// <summary>Does the rectangle take in, or lie against, a square the test accepts?</summary>
    public static bool Touching(RectInt r, Func<Vector2Int, bool> test)
    {
        foreach (var c in r.allPositionsWithin)
        {
            if (test(c)) return true;
            if (!IsWall(r, c)) continue;
            foreach (var way in Sides) if (!r.Contains(c + way) && test(c + way)) return true;
        }
        return false;
    }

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

    /// <summary>The way a machine drives from the door to a bay (its middle square), three squares wide all along and in through the bay's open side:
    /// the middle squares where it starts and turns, then the bay. As few turns as possible. Null when there is no such way.</summary>
    public static List<Vector2Int> DriveRoute(RectInt room, Vector2Int door, Vector2Int bay, int turns, ICollection<Vector2Int> solid)
    {
        bool Fits(Vector2Int c)
        {
            if (!IsInside(room, c) || solid.Contains(c)) return false;
            foreach (var o in Around) if (!IsInside(room, c + o) || solid.Contains(c + o)) return false;
            return true;
        }
        var into = InStep(room, door);
        var start = door + into * 2;
        var last = Vector2Int.zero - Front(turns);
        if (!Fits(start) || !Fits(bay)) return null;
        const int perTurn = 100;
        var cost = new Dictionary<(Vector2Int at, Vector2Int way), int> { [(start, into)] = 0 };
        var from = new Dictionary<(Vector2Int, Vector2Int), (Vector2Int at, Vector2Int way)>();
        var open = new Queue<(Vector2Int at, Vector2Int way)>();
        open.Enqueue((start, into));
        while (open.Count > 0)
        {
            var now = open.Dequeue();
            for (int t = 0; t < 4; t++)
            {
                var way = Front(t);
                var next = (at: now.at + way, way);
                if (way == Vector2Int.zero - now.way || !Fits(next.at)) continue;
                int sum = cost[now] + 1 + (way == now.way ? 0 : perTurn);
                if (cost.TryGetValue(next, out int old) && old <= sum) continue;
                cost[next] = sum; from[next] = now;
                open.Enqueue(next);
            }
        }
        var end = (at: bay, way: last);
        if (!from.ContainsKey(end)) return null;
        var route = new List<Vector2Int> { bay };
        while (from.TryGetValue(end, out var before))
        {
            if (before.way != end.way) route.Add(before.at);
            end = before;
        }
        if (route[^1] != start) route.Add(start);
        route.Reverse();
        return route;
    }

    /// <summary>Which way to turn a bay: open to the way in with the fewest turns, or -1 when no machine gets there.</summary>
    public static int BayTurns(RectInt room, Vector2Int door, Vector2Int bay, ICollection<Vector2Int> solid)
    {
        int best = -1, least = int.MaxValue;
        for (int t = 0; t < 4; t++)
            if (DriveRoute(room, door, bay, t, solid) is { } route && route.Count < least) { best = t; least = route.Count; }
        return best;
    }

    /// <summary>Where no machine waits: in a room, and on the way to a shop's door.</summary>
    public static bool NoParking(RoomType t, RectInt room, Vector2Int door, Vector2Int cell)
    {
        if (room.Contains(cell)) return true;
        if (t != RoomType.MaintenanceShop) return false;
        Vector2Int outward = door - Inside(room, door), d = cell - door;
        int along = d.x * outward.x + d.y * outward.y, aside = Mathf.Abs(d.x * outward.y - d.y * outward.x);
        return along >= 1 && along <= 5 && aside <= 2;
    }

    public static bool CanDriveIn(RectInt room, Vector2Int door, Vector2Int bay, ICollection<Vector2Int> solid) => BayTurns(room, door, bay, solid) >= 0;

    /// <summary>What a machine on its way to bay <paramref name="bay"/> of <paramref name="pieces"/> has to keep off: the tools, and the other bays.</summary>
    public static HashSet<Vector2Int> InTheWayOf(int bay, IReadOnlyList<(int id, Vector2Int at, int turns)> pieces)
    {
        var solid = new HashSet<Vector2Int>();
        for (int i = 0; i < pieces.Count; i++)
            if (i != bay && pieces[i].id != RugId && pieces[i].id != CalendarId) solid.UnionWith(Cells(pieces[i].id, pieces[i].at, pieces[i].turns));
        return solid;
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
        var doors = DoorCells(type, room, door);
        var doorway = Array.ConvertAll(doors, d => Inside(room, d));
        var taken = new HashSet<Vector2Int>();
        var solid = new HashSet<Vector2Int>();
        var rugs = new HashSet<Vector2Int>();
        foreach (var (id, at, turns) in pieces)
            foreach (var c in Cells(id, at, turns))
            {
                if (!IsInside(room, c)) return false;
                if (id == RugId) { if (!rugs.Add(c)) return false; continue; }
                if (Array.IndexOf(doorway, c) >= 0 || !taken.Add(c) || (IsWallPiece(id) && !BacksOnWall(room, doors, c, turns))) return false;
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
            if ((id == CounterId || id == FridgeId || id == VendingId || id == CabinetId || id == WorkbenchId || IsStall(id) || IsSink(id) || id == StandId) && !Reach(System.Array.ConvertAll(cells, c => c + Front(turns)))) return false;
            if (id == TableId && !Reach(Around(cells))) return false;
            if (id == ClockId && !Reach(cells)) return false;
        }
        for (int i = 0; i < pieces.Count; i++)
            if (pieces[i].id == BayId && DriveRoute(room, door, pieces[i].at, pieces[i].turns, InTheWayOf(i, pieces)) == null) return false;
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
