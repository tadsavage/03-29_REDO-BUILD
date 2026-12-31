using System.Collections.Generic;
using GameCore.Economy;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The drag-out rooms of this game: the records, their pieces on the grid, and one <see cref="BuyerOffice"/> per chair and desk so the buyer
/// can work there. The pieces are ordinary placed objects (saved, lowered and walked round like any other); this only ties them together.
/// </summary>
public static class RoomService
{
    static readonly List<RoomRecord> s_rooms = new();
    static readonly Dictionary<string, List<BuyerOffice>> s_desks = new();
    static readonly Dictionary<string, BreakRoom> s_breaks = new();
    static readonly Dictionary<string, Bathroom> s_baths = new();
    static readonly Dictionary<string, MaintenanceShop> s_shops = new();
    static readonly Dictionary<string, GameObject> s_steps = new();   // the climb to a door that opens onto the yard

    public static IReadOnlyList<RoomRecord> All => s_rooms;
    /// <summary>Paid extras taken out of a room or left over from a sold one: placed again for free.</summary>
    public static readonly List<int> Stored = new();
    /// <summary>Building walls now standing as window walls because an office leans on them: what each one was, to put it back.</summary>
    public static readonly List<RoomRecord.Piece> Windows = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        s_rooms.Clear(); s_desks.Clear(); s_breaks.Clear(); s_baths.Clear(); s_shops.Clear(); s_steps.Clear(); Stored.Clear(); Windows.Clear(); s_given.Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { if (mode == LoadSceneMode.Single) { s_rooms.Clear(); s_desks.Clear(); s_breaks.Clear(); s_baths.Clear(); s_shops.Clear(); s_steps.Clear(); Stored.Clear(); Windows.Clear(); } }

    // ── looking up ───────────────────────────────────────────────────
    public static RoomRecord Get(string id) => string.IsNullOrEmpty(id) ? null : s_rooms.Find(r => r.id == id);

    public static RoomRecord At(Vector2Int cell, int level = 0)
    {
        foreach (var r in s_rooms) if (r.level == level && r.Rect.Contains(cell)) return r;
        return null;
    }

    /// <summary>No idle machine is parked here: in any room, or in front of a maintenance shop.</summary>
    public static bool NoParking(Vector2Int cell)
    {
        foreach (var r in s_rooms)
        {
            if (r.level != 0) continue;
            var door = r.pieces.Find(p => RoomRules.IsDoor(p.id));
            if (door != null && RoomRules.NoParking((RoomType)r.type, r.Rect, door.Cell, cell)) return true;
        }
        return false;
    }

    public static RoomRecord RoomOf(BuyerOffice office)
    {
        foreach (var r in s_rooms) if (s_desks.TryGetValue(r.id, out var desks) && desks.Contains(office)) return r;
        return null;
    }

    /// <summary>The room piece a placed object is, or null. <paramref name="room"/> is its room.</summary>
    public static RoomRecord.Piece PieceOf(BuildingData bd, out RoomRecord room)
    {
        room = null;
        if (bd == null || bd.Data == null) return null;
        int level = LevelOf(bd);
        foreach (var r in s_rooms)
            foreach (var p in r.pieces)
                if (r.level == level && p.id == bd.Data.id && p.Cell == bd.RootCell) { room = r; return p; }
        return null;
    }

    static int LevelOf(BuildingData bd) => bd.TryGetComponent<PlacedObject>(out var po) ? po.level : 0;

    public static bool IsWallOfRoom(Vector2Int cell, int level = 0)
    {
        foreach (var r in s_rooms) if (r.level == level && RoomRules.IsWall(r.Rect, cell)) return true;
        return false;
    }

    /// <summary>Does this object hold up or border a room (a wall it shares, the slab under it)? Paving under the slab does not count.</summary>
    public static bool Touches(BuildingData bd)
    {
        if (s_rooms.Count == 0 || bd == null || bd.Data == null || bd.Offsets == null || bd.Data.canOverlapBufferCells) return false;
        if (bd.Data.category != "Walls" && bd.Data.category != "Foundation" && bd.Data.category != "Grounds" && !bd.Data.objName.StartsWith("Foundation")) return false;
        int level = LevelOf(bd);
        foreach (var o in bd.Offsets) if (At(bd.RootCell + o, level) != null) return true;
        return false;
    }

    public static int MoraleBonus(EmployeeRecord r)
    {
        var room = r != null && s_rooms.Count > 0 ? Get(r.officeRoom) : null;
        return room == null ? 0 : RoomRules.MoraleBonus((RoomType)room.type, room.w, room.h);
    }

    /// <summary>The placed object of a piece, or null.</summary>
    public static GameObject Find(PlacementGrid grid, RoomRecord.Piece p)
    {
        var list = grid.GetObjectsInCell(p.Cell);
        if (list == null) return null;
        foreach (var e in list)
            if (e.instance != null && e.instance.activeSelf && e.data != null && e.data.id == p.id
                && e.instance.GetComponent<BuildingData>() is { } bd && bd.RootCell == p.Cell) return e.instance;
        return null;
    }

    /// <summary>A chair and its desk are one thing to the player: both, whichever was picked. Anything else is on its own.</summary>
    public static List<RoomRecord.Piece> Group(RoomRecord room, RoomRecord.Piece piece)
    {
        var chair = piece.id == RoomRules.ChairId ? piece
            : piece.id == RoomRules.DeskId ? room.pieces.Find(p => p.id == RoomRules.ChairId && p.Cell + RoomRules.Front(p.rot) == piece.Cell)
            : piece.id == RoomRules.VisitorChairId ? room.pieces.Find(p => p.id == RoomRules.ChairId && p.Cell + RoomRules.Front(p.rot) * 2 == piece.Cell)
            : null;
        if (chair == null) return new() { piece };
        var group = new List<RoomRecord.Piece> { chair };
        var front = RoomRules.Front(chair.rot);
        if (room.pieces.Find(p => p.id == RoomRules.DeskId && p.Cell == chair.Cell + front) is { } desk) group.Add(desk);
        if (room.pieces.Find(p => p.id == RoomRules.VisitorChairId && p.Cell == chair.Cell + front * 2) is { } visitor) group.Add(visitor);
        return group;
    }

    // ── save and load ────────────────────────────────────────────────
    public static List<RoomRecord> Capture() => new(s_rooms);

    /// <summary>After a load, once the placed objects are back on the grid.</summary>
    public static void Restore(List<RoomRecord> saved, List<int> stored, List<RoomRecord.Piece> windows, PlacementGrid grid)
    {
        foreach (var r in new List<RoomRecord>(s_rooms)) Forget(r);
        Stored.Clear();
        if (stored != null) Stored.AddRange(stored);
        Windows.Clear();
        if (windows != null) Windows.AddRange(windows);
        if (saved == null) return;
        foreach (var r in saved) Add(r, r.level == 0 ? grid : SceneLookup.On(r.level));
        if (saved.Count > 0 && grid != null)
        {
            var finalizer = Object.FindAnyObjectByType<PlacementFinalizer>();
            var registry = Object.FindAnyObjectByType<BuildMenuUI>()?.registry;
            if (finalizer != null && registry != null)
                ReshapeShared(new RectInt(0, 0, grid.Width, grid.Height), grid, finalizer, null, registry);
        }
        SecondFloor.WallsChanged();
        FitHeights();
    }

    public static void Add(RoomRecord room, PlacementGrid grid)
    {
        s_rooms.Add(room);
        Bind(room, grid);
    }

    public static void Forget(RoomRecord room)
    {
        s_rooms.Remove(room);
        if (s_steps.Remove(room.id, out var step) && step != null) Object.Destroy(step);
        if (s_breaks.Remove(room.id, out var breaks) && breaks != null)
        {
            breaks.SendEveryoneOut();
            breaks.gameObject.SetActive(false);
            Object.Destroy(breaks.gameObject);
        }
        if (s_baths.Remove(room.id, out var bath) && bath != null) bath.Close();
        if (s_shops.Remove(room.id, out var shop) && shop != null) shop.Close();
        if (!s_desks.TryGetValue(room.id, out var desks)) return;
        foreach (var d in desks) Close(d);
        s_desks.Remove(room.id);
    }

    static void Close(BuyerOffice office)
    {
        if (office == null) return;
        if (office.Chair != null && office.Chair.Occupant != null) BreakActivity.Get(office.Chair.Occupant)?.LeaveDesk();
        if (office is HrOffice hr && hr.Visitor != null && hr.Visitor.Occupant != null) BreakActivity.Get(hr.Visitor.Occupant)?.LeaveDesk();
        office.gameObject.SetActive(false);
        Object.Destroy(office.gameObject);
    }

    // ── pieces on the grid ───────────────────────────────────────────
    public static List<GameObject> Place(IEnumerable<RoomRecord.Piece> pieces, PlacementGrid grid, PlacementFinalizer finalizer, MoneyService money, ObjDataRegistry registry)
    {
        var placed = new List<GameObject>();
        foreach (var p in pieces)
        {
            var data = registry.GetByID(p.id);
            var offsets = data.GetFootprintOffsets(p.rot * 90f);
            var go = finalizer.FinalizePlacement(p.Cell, offsets, data, p.rot * 90f, null, true);
            if (go == null) continue;
            go.SetActive(true);
            foreach (var o in offsets) grid.UpdateStackPositions(p.Cell + o);
            if (data.hourlyCost > 0) money.AddHourlyCost(data.hourlyCost, FinanceCategory.ForHourlyCost(data.category), data.category);
            placed.Add(go);
        }
        return placed;
    }

    public static void Remove(IEnumerable<RoomRecord.Piece> pieces, PlacementGrid grid, MoneyService money)
    {
        foreach (var p in pieces)
        {
            var go = Find(grid, p);
            if (go == null) continue;
            var data = go.GetComponent<BuildingData>().Data;
            var offsets = data.GetFootprintOffsets(p.rot * 90f);
            foreach (var o in offsets) grid.RemoveStackObject(p.Cell + o, go, data);
            go.SetActive(false);
            Object.Destroy(go);
            foreach (var o in offsets) grid.UpdateStackPositions(p.Cell + o);
            if (data.hourlyCost > 0) money.RemoveHourlyCost(data.hourlyCost, FinanceCategory.ForHourlyCost(data.category), data.category);
        }
    }

    /// <summary>Splits a 2-cell window wall (103/105) occupying <paramref name="c"/> into a 1-cell window wall (102/104) on the other cell
    /// and a plain 1-cell Wall (82) on <paramref name="c"/> so <see cref="WallConnectivityManager.Reshape"/> can turn it into a T-junction.</summary>
    public static bool SplitTwoCellWindowWall(PlacementGrid grid, PlacementFinalizer finalizer, ObjDataRegistry registry, Vector2Int c)
    {
        if (grid == null || finalizer == null || registry == null) return false;
        var list = grid.GetObjectsInCell(c);
        if (list == null) return false;
        GameObject oldGo = null;
        ObjDataSO oldData = null;
        foreach (var e in list)
        {
            if (e.instance != null && e.instance.activeSelf && e.data != null && (e.data.id == 103 || e.data.id == 105))
            {
                oldGo = e.instance;
                oldData = e.data;
                break;
            }
        }
        if (oldGo == null) return false;
        var bd = oldGo.GetComponent<BuildingData>();
        var po = oldGo.GetComponent<PlacedObject>();
        if (bd == null || po == null) return false;

        int singleId = oldData.id == 103 ? 102 : 104;
        var singleData = registry.GetByID(singleId);
        var wallData = registry.GetByID(TugWarehousePlan.Wall);
        if (singleData == null || wallData == null) return false;

        var root = bd.RootCell;
        int rot = po.rotation;
        float deg = rot * 90f;
        var offsets = oldData.GetFootprintOffsets(deg);
        Vector2Int? other = null;
        foreach (var o in offsets)
        {
            var cell = root + o;
            if (cell != c) other = cell;
        }
        if (other == null) return false;

        foreach (var o in offsets) grid.RemoveStackObject(root + o, oldGo, oldData);
        oldGo.SetActive(false);
        Object.Destroy(oldGo);

        var singleGo = finalizer.FinalizePlacement(other.Value, new[] { Vector2Int.zero }, singleData, deg, null, true);
        if (singleGo != null) { TugLook.Inherit(po, singleGo); singleGo.SetActive(true); grid.UpdateStackPositions(other.Value); }

        var wallGo = finalizer.FinalizePlacement(c, new[] { Vector2Int.zero }, wallData, deg, null, true);
        if (wallGo != null) { TugLook.Inherit(po, wallGo); wallGo.SetActive(true); grid.UpdateStackPositions(c); }

        return true;
    }

    /// <summary>Building walls the room leans on get a T or cross where its walls meet them. Never charged: the room is why they change.</summary>
    public static void JoinSharedWalls(RoomRecord room, PlacementGrid grid, PlacementFinalizer finalizer, ObjDataRegistry registry)
    {
        var walls = WallConnectivityManager.Instance;
        room.joined.Clear();
        if (walls == null) return;
        var own = new HashSet<Vector2Int>();
        foreach (var p in room.pieces) if (RoomRules.IsStructure(p.id)) own.Add(p.Cell);
        for (int x = room.x; x < room.x + room.w; x++)
            for (int y = room.y; y < room.y + room.h; y++)
            {
                var c = new Vector2Int(x, y);
                if (!RoomRules.IsWall(room.Rect, c) || own.Contains(c)) continue;
                // Another office's window where this one's corner lands: solid wall again first, so it can become a T.
                if (RoomRules.IsCorner(room.Rect, c)) CloseWindow(c, grid, finalizer, registry);
                // Split any 2-cell window wall at this room corner so it can become a proper T-junction.
                if (RoomRules.IsCorner(room.Rect, c)) SplitTwoCellWindowWall(grid, finalizer, registry, c);
                // A corner or T the player put there is theirs: only a straight wall, or one another room already turned, may change.
                if (!walls.IsStraight(grid, c) && !s_rooms.Exists(r => r != room && r.level == room.level && r.joined.Contains(c))) continue;
                walls.Reshape(grid, finalizer, c);
                if (!walls.IsStraight(grid, c)) room.joined.Add(c);
            }
    }

    /// <summary>After the room's pieces are gone.</summary>
    public static void StraightenSharedWalls(RoomRecord room, PlacementGrid grid, PlacementFinalizer finalizer)
    {
        foreach (var c in room.joined) WallConnectivityManager.Instance?.Reshape(grid, finalizer, c);
        room.joined.Clear();
    }

    /// <summary>Where the door goes into a wall of the building, that wall square is taken out and remembered. Free.</summary>
    public static void OpenDoorways(RoomRecord room, PlacementGrid grid, PlacementFinalizer finalizer, MoneyService money, ObjDataRegistry registry)
    {
        room.replaced.Clear();
        foreach (var p in room.pieces)
        {
            if (!RoomRules.IsDoor(p.id) && p.id != RoomRules.ShopDoorSideId) continue;
            if (grid.Level == 0) CloseWindow(p.Cell, grid, finalizer, registry);
            if (grid.GetObjectsInCell(p.Cell) is not { } list) continue;
            foreach (var e in list)
                if (e.instance != null && e.instance.activeSelf && e.data != null && SecondFloor.IsBuildingWall(e.data))
                {
                    room.replaced.Add(new RoomRecord.Piece(e.data.id, p.x, p.y, e.instance.GetComponent<PlacedObject>().rotation));
                    break;
                }
        }
        Remove(room.replaced, grid, money);
    }

    /// <summary>After the room's door is gone.</summary>
    public static void CloseDoorways(RoomRecord room, PlacementGrid grid, PlacementFinalizer finalizer, MoneyService money, ObjDataRegistry registry)
    {
        Place(room.replaced, grid, finalizer, money, registry);
    }

    /// <summary>Room walls other rooms put up, where this rectangle meets them: a T where the two come together, plain again when one has
    /// gone. Call after the room is added or forgotten.</summary>
    public static void ReshapeShared(RectInt area, PlacementGrid grid, PlacementFinalizer finalizer, MoneyService money, ObjDataRegistry registry)
    {
        bool Wall(Vector2Int c)
        {
            if (grid.GetObjectsInCell(c) is not { } list) return false;
            foreach (var e in list) if (e.instance != null && e.instance.activeSelf && e.data != null && e.data.category == "Walls") return true;
            return false;
        }
        var rects = s_rooms.FindAll(r => r.level == grid.Level).ConvertAll(r => r.Rect);
        foreach (var r in s_rooms)
        {
            if (r.level != grid.Level) continue;
            foreach (var p in r.pieces)
            {
                if (!RoomRules.IsStructure(p.id) || RoomRules.IsDoor(p.id) || p.id == RoomRules.ShopDoorSideId || !area.Contains(p.Cell)) continue;
                var (n, e, s, w) = RoomRules.Arms(p.Cell, rects, Wall);
                var (id, turns) = RoomRules.WallPiece(n, e, s, w);
                id = RoomRules.StructureFor((RoomType)r.type, id);
                if (id == p.id && turns == p.rot) continue;
                var one = new[] { p };
                Remove(one, grid, money);
                p.id = id;
                p.rot = turns;
                Place(one, grid, finalizer, money, registry);
            }
        }
    }

    // ── window walls ─────────────────────────────────────────────────
    const int OfficeWindowId = RoomRules.WallId;   // the office's own wall is glass below, solid above: the same on a building wall

    /// <summary>Makes the building walls match the offices: windows where an office side faces outdoors, solid where none does now.
    /// Call after any office comes or goes, and after a load.</summary>
    public static void SyncWindows(PlacementGrid grid, PlacementFinalizer finalizer, ObjDataRegistry registry)
    {
        var walls = WallConnectivityManager.Instance;
        if (walls == null || finalizer == null || grid.Level != 0) return;   // upstairs has no building walls
        List<RectInt> Rects(bool solid) => s_rooms.FindAll(r => r.level == 0 && RoomRules.SolidWalls((RoomType)r.type) == solid).ConvertAll(r => r.Rect);
        var rects = Rects(false);
        var want = rects.Count > 0 ? RoomRules.WindowSquares(rects, Outdoors(grid), Rects(true)) : new HashSet<Vector2Int>();
        foreach (var w in new List<RoomRecord.Piece>(Windows)) if (!want.Contains(w.Cell)) CloseWindow(w.Cell, grid, finalizer, registry);
        foreach (var c in want)
        {
            if (!walls.IsStraight(grid, c)) continue;   // only a plain wall: doors, windows and junctions stay as built
            var (go, data) = WallAt(grid, c, "Wall");
            int turns = go.GetComponent<PlacedObject>().rotation;
            Windows.RemoveAll(w => w.Cell == c);
            Windows.Add(new RoomRecord.Piece(data.id, c.x, c.y, turns));
            walls.Swap(grid, finalizer, c, go, data, registry.GetByID(OfficeWindowId), turns * 90f);
        }
    }

    static void CloseWindow(Vector2Int c, PlacementGrid grid, PlacementFinalizer finalizer, ObjDataRegistry registry)
    {
        var was = Windows.Find(w => w.Cell == c);
        if (was == null) return;
        Windows.Remove(was);
        var list = grid.GetObjectsInCell(c);
        if (list == null) return;
        foreach (var e in list)
            if (e.instance != null && e.data != null && e.data.id == OfficeWindowId)
            {
                WallConnectivityManager.Instance?.Swap(grid, finalizer, c, e.instance, e.data, registry.GetByID(was.id), was.rot * 90f);
                return;
            }
    }

    static (GameObject, ObjDataSO) WallAt(PlacementGrid grid, Vector2Int c, string name)
    {
        foreach (var e in grid.GetObjectsInCell(c))
            if (e.instance != null && e.data != null && e.data.objName == name) return (e.instance, e.data);
        return (null, null);
    }

    // Outdoors = no wall there and no roof over it (the roof's own rule for what is inside the building).
    static System.Func<Vector2Int, bool> Outdoors(PlacementGrid grid)
    {
        var (walls, _, inside) = Building(grid);
        return c => !grid.IsInsideGrid(c) || (!walls[c.x, c.y] && !inside[c.x, c.y]);
    }

    /// <summary>Outside the building: outdoors, and either off the foundation or the building is closed. While it is still open, all of its
    /// floor counts as inside.</summary>
    public static System.Func<Vector2Int, bool> OutsideBuilding(PlacementGrid grid)
    {
        var (walls, found, inside) = Building(grid);
        bool closed = false;
        for (int x = 0; x < grid.Width && !closed; x++)
            for (int y = 0; y < grid.Height && !closed; y++) closed = inside[x, y] && At(new Vector2Int(x, y)) == null;
        return c => !grid.IsInsideGrid(c) || (!walls[c.x, c.y] && !inside[c.x, c.y] && (closed || !found[c.x, c.y]));
    }

    static (bool[,] walls, bool[,] found, bool[,] inside) Building(PlacementGrid grid)
    {
        var walls = new bool[grid.Width, grid.Height];
        var found = new bool[grid.Width, grid.Height];
        for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
            {
                var list = grid.GetObjectsInCell(new Vector2Int(x, y));
                if (list == null) continue;
                foreach (var e in list)
                {
                    if (e.isBuffer || e.data == null) continue;
                    if (e.data.category == "Walls") walls[x, y] = true;
                    else if (e.data.objName != null && e.data.objName.StartsWith("Foundation", System.StringComparison.Ordinal)) found[x, y] = true;
                }
            }
        return (walls, found, GameCore.Building.Roof.RoofLayout.Compute(walls, found));
    }

    /// <summary>Does another office use this one's walls? Then it cannot go first.</summary>
    public static bool HoldsUpAnother(RoomRecord room)
    {
        foreach (var r in s_rooms)
            if (r != room && r.level == room.level && room.pieces.Exists(p => RoomRules.IsStructure(p.id) && RoomRules.IsWall(r.Rect, p.Cell))) return true;
        return false;
    }

    public static void Changed(bool walls = false)
    {
        NavMeshManager.Instance?.MarkDirty();
        GameCore.Building.Roof.RoofService.Instance?.MarkDirty();
        if (walls) { SecondFloor.WallsChanged(); FitHeights(); }
        if (walls && WallVisibilityManager.Instance != null) WallVisibilityManager.Instance.FitNewWalls();
    }

    // ── lower walls ──────────────────────────────────────────────────
    /// <summary>Upstairs the walls end under the roof, and a room with a deck over any of its floor ends under the deck. A deck that only
    /// reaches a wall (one shared with the room next door) lowers just the squares under it.</summary>
    public static float WallHeightFor(RoomRecord room)
    {
        if (room.level == 1) return SecondFloorRules.UpperWall;
        if (SecondFloor.Exists) foreach (var c in room.Rect.allPositionsWithin) if (!RoomRules.IsWall(room.Rect, c) && SecondFloor.IsUnderDeck(c)) return SecondFloorRules.UnderWall;
        return RoomWallHeight.Full;
    }

    /// <summary>Does a ground floor room that ends under a deck have a wall here?</summary>
    public static bool IsLowered(Vector2Int c)
    {
        foreach (var r in s_rooms) if (r.level == 0 && RoomRules.IsWall(r.Rect, c) && (WallHeightFor(r) < RoomWallHeight.Full || SecondFloor.IsUnderDeck(c))) return true;
        return false;
    }

    /// <summary>Every room's walls at the height they should have now. A wall two rooms share goes by the lower one, and a wall that is the
    /// outside of the building always goes up to the roof: by itself, or up to the deck and from there as the wall of the room upstairs.</summary>
    public static void FitHeights()
    {
        if (s_rooms.Count == 0 && s_given.Count == 0) return;
        var want = new Dictionary<GameObject, float>();
        var given = new HashSet<Vector2Int>();
        foreach (var r in s_rooms)
            if (r.level == 1) foreach (var c in r.Rect.allPositionsWithin) if (RoomRules.IsWall(r.Rect, c) && SecondFloor.RunsUp(c)) given.Add(c);
        foreach (var r in s_rooms)
        {
            var grid = SceneLookup.On(r.level);
            if (grid == null) continue;
            float usual = WallHeightFor(r);
            foreach (var c in r.Rect.allPositionsWithin)
            {
                if (!RoomRules.IsWall(r.Rect, c) || grid.GetObjectsInCell(c) is not { } list) continue;
                float height = !SecondFloor.RunsUp(c) ? (r.level == 0 && SecondFloor.IsUnderDeck(c) ? SecondFloorRules.UnderWall : usual) : r.level == 1 ? SecondFloorRules.OuterUpper
                             : given.Contains(c) ? SecondFloorRules.OuterLower : RoomWallHeight.Full;
                foreach (var e in list)
                    if (e.instance != null && e.data != null && RoomRules.IsStructure(e.data.id))
                        want[e.instance] = want.TryGetValue(e.instance, out float other) ? Mathf.Min(other, height) : height;
            }
        }
        // Building walls that end at the deck, and the ones that got their upper half back.
        var ground = SceneLookup.Grid;
        foreach (var piece in s_given) if (piece != null && !want.ContainsKey(piece)) want[piece] = RoomWallHeight.Full;
        s_given.Clear();
        var above = new Dictionary<GameObject, Mesh>();
        bool standing = WallVisibilityManager.Instance == null || WallVisibilityManager.Instance.CurrentMode == WallVisibilityManager.WallVisibilityMode.Full;
        if (ground != null)
            foreach (var c in given)
                foreach (var e in ground.GetObjectsInCell(c))
                {
                    if (e.instance == null || e.data == null) continue;
                    if (SecondFloor.IsBuildingWall(e.data)) { want[e.instance] = SecondFloorRules.OuterLower; s_given.Add(e.instance); }
                    else if (!RoomRules.IsStructure(e.data.id)) continue;
                    // Lowered walls sink as a whole: nothing may stand on top of them then.
                    if (standing && Above(ground, c, e.instance.transform, given) is { } rest) above[e.instance] = rest;
                }
        foreach (var (piece, height) in want)
            if (RoomWallHeight.Fit(piece, height, above.GetValueOrDefault(piece)) && WallVisibilityManager.Instance != null) WallVisibilityManager.Instance.Remeasure(piece.transform);
    }

    // Building walls that end at the deck now, because an upstairs room's wall stands on them.
    static readonly HashSet<GameObject> s_given = new();

    // Where the outside wall goes on past the room upstairs, half a square of it still stands above the deck.
    static Mesh Above(PlacementGrid ground, Vector2Int c, Transform piece, HashSet<Vector2Int> given)
    {
        Mesh all = null;
        foreach (var way in SecondFloorRules.GoesOn(c, given, SecondFloor.RunsUp))
        {
            var (mesh, turns) = StraightWall(ground, c + way);
            if (mesh == null) continue;
            var along = Quaternion.Euler(0f, turns * 90f, 0f) * Vector3.right;
            float same = along.x * way.x + along.z * way.y;
            if (Mathf.Abs(same) < 0.5f) { turns++; along = Quaternion.Euler(0f, turns * 90f, 0f) * Vector3.right; same = along.x * way.x + along.z * way.y; }
            all = RoomWallHeight.Join(all, RoomWallHeight.Arm(mesh, turns - Mathf.RoundToInt(piece.eulerAngles.y / 90f), same < 0f, SecondFloorRules.OuterLower));
        }
        return all;
    }

    // The picture of a plain wall of the same kind as the one here, and how that one is turned.
    static (Mesh, int) StraightWall(PlacementGrid ground, Vector2Int c)
    {
        foreach (var e in ground.GetObjectsInCell(c))
        {
            if (e.instance == null || e.data == null) continue;
            bool room = RoomRules.IsStructure(e.data.id);
            if (!room && !SecondFloor.IsBuildingWall(e.data)) continue;
            bool Plain(ObjDataSO d) => room ? d.id == RoomRules.WallId : d.objName == "Wall";
            var data = Plain(e.data) ? e.data : null;
            if (data == null) foreach (var p in PlacedObjectRegistry.All) if (p != null && p.data != null && Plain(p.data)) { data = p.data; break; }
            if (data != null && data.prefab.TryGetComponent<MeshFilter>(out var filter)) return (filter.sharedMesh, Mathf.RoundToInt(e.instance.transform.eulerAngles.y / 90f));
        }
        return (null, 0);
    }

    /// <summary>What the bathrooms upstairs draw besides their placed pieces (FloorView hides it with the rest).</summary>
    public static IEnumerable<GameObject> DrawnUpstairs()
    {
        foreach (var r in s_rooms) if (r.level == 1 && s_baths.TryGetValue(r.id, out var bath) && bath != null) yield return bath.gameObject;
    }

    /// <summary>What makes the room work: one working place per chair that has its desk in front of it, or the break room. A place whose
    /// chair and desk did not change is kept, so whoever sits there stays seated.</summary>
    public static void Bind(RoomRecord room, PlacementGrid grid)
    {
        DoorStep(room, grid);
        if ((RoomType)room.type == RoomType.BreakRoom) { BindBreakRoom(room, grid); return; }
        if ((RoomType)room.type == RoomType.MaintenanceShop)
        {
            if (!s_shops.TryGetValue(room.id, out var shop) || shop == null) s_shops[room.id] = shop = new GameObject("RoomShop").AddComponent<MaintenanceShop>();
            shop.Bind(room, grid);
            return;
        }
        if (RoomRules.TierOf((RoomType)room.type) is { } tier)
        {
            if (!s_baths.TryGetValue(room.id, out var bath) || bath == null) s_baths[room.id] = bath = new GameObject("RoomBath").AddComponent<Bathroom>();
            bath.Bind(room, tier, grid);
            return;
        }
        bool hr = (RoomType)room.type == RoomType.HrOffice;
        s_desks.TryGetValue(room.id, out var old);
        old ??= new List<BuyerOffice>();
        var made = new List<BuyerOffice>();
        s_desks[room.id] = made;
        var door = room.pieces.Find(p => RoomRules.IsDoor(p.id));
        if (door != null)
        {
            var rect = room.Rect;
            var taken = Taken(room);

            foreach (var chair in room.pieces)
            {
                if (chair.id != RoomRules.ChairId) continue;
                var group = Group(room, chair);
                var desk = group.Find(p => p.id == RoomRules.DeskId);
                var chairObject = Find(grid, chair);
                var deskObject = desk != null ? Find(grid, desk) : null;
                if (chairObject == null || deskObject == null) continue;

                var seat = chairObject.GetComponentInChildren<Seat>();
                var office = old.Find(o => o != null && o.Chair == seat && o.IsBoundTo(deskObject.transform));
                if (office != null) old.Remove(office); else office = NewOffice(chairObject, deskObject, seat, hr);
                var front = RoomRules.Front(chair.rot);
                office.SetPoints(Point(grid, chair.Cell, StandBy(rect, door.Cell, chair, taken)), Quaternion.LookRotation(new Vector3(front.x, 0f, front.y), Vector3.up),
                                 Point(grid, chair.Cell, RoomRules.Outside(rect, door.Cell)));

                if (office is HrOffice hrOffice && group.Find(p => p.id == RoomRules.VisitorChairId) is { } visitor && Find(grid, visitor) is { } visitorObject)
                    hrOffice.BindVisitor(visitorObject.GetComponentInChildren<Seat>(), Point(grid, chair.Cell, StandBy(rect, door.Cell, visitor, taken)));
                made.Add(office);
            }
        }
        foreach (var o in old) Close(o);
    }

    // A door with no foundation outside it: people climb the edge of the slab.
    static void DoorStep(RoomRecord room, PlacementGrid grid)
    {
        if (s_steps.Remove(room.id, out var old) && old != null) Object.Destroy(old);
        var door = room.pieces.Find(p => RoomRules.IsDoor(p.id));
        if (door == null || room.level != 0) return;
        var outside = RoomRules.Outside(room.Rect, door.Cell);
        var there = grid.GetObjectsInCell(outside);
        if (there != null)
            foreach (var e in there)
                if (e.instance != null && e.instance.activeSelf && e.data != null && e.data.objName.StartsWith("Foundation")) return;
        Vector3 at = grid.GetCellCenter(door.Cell), outward = grid.GetCellCenter(outside) - at;
        var edge = at + outward * 0.5f;
        edge.y = grid.BaseY;
        s_steps[room.id] = DockLedgeSetup.DoorLink(edge, outward.normalized);
    }

    static HashSet<Vector2Int> Taken(RoomRecord room)
    {
        var taken = new HashSet<Vector2Int>();
        foreach (var p in room.pieces)
            if (p.id != RoomRules.RugId && p.id != RoomRules.ClockId && p.id != RoomRules.BoardId)
                foreach (var c in RoomRules.Cells(p.id, p.Cell, p.rot)) taken.Add(c);
        return taken;
    }

    // Beside the chair, else behind it, where the door can be reached.
    static Vector2Int StandBy(RectInt rect, Vector2Int door, RoomRecord.Piece chair, HashSet<Vector2Int> taken)
    {
        foreach (var c in RoomRules.BesideChair(chair.Cell, chair.rot))
            if (RoomRules.CanReach(rect, RoomRules.Inside(rect, door), c, taken)) return c;
        return chair.Cell;
    }

    /// <summary>The middle of a square, at the floor height of <paramref name="floorOf"/>.</summary>
    static Vector3 Point(PlacementGrid grid, Vector2Int floorOf, Vector2Int cell)
    {
        var w = grid.GetCellCenter(cell);
        w.y = grid.GetCellCenter(floorOf).y + PlacementFinalizer.GetFloorTopY(grid, floorOf);
        return w;
    }

    static BuyerOffice NewOffice(GameObject chair, GameObject desk, Seat seat, bool hr)
    {
        var go = new GameObject(hr ? "RoomDeskHr" : "RoomDesk");
        go.SetActive(false);
        go.transform.position = chair.transform.position;
        new GameObject("BuyerSeat").transform.SetParent(go.transform, false);
        new GameObject("BuyerDoor").transform.SetParent(go.transform, false);
        if (hr) new GameObject("VisitorSpot").transform.SetParent(go.transform, false);
        var office = hr ? go.AddComponent<HrOffice>() : go.AddComponent<BuyerOffice>();
        go.SetActive(true);
        Renderer Part(string name) { var t = desk.transform.Find(name); return t != null ? t.GetComponentInChildren<Renderer>() : null; }
        office.Bind(desk.transform, seat, Part("Keyboard"), Part("Mouse"), Part("Monitor"));
        if (seat != null) seat.buyerOnly = !hr;
        return office;
    }

    /// <summary>A drag-out break room: places to stand on the free floor, the table's chairs, the mugs and the time clock.</summary>
    static void BindBreakRoom(RoomRecord room, PlacementGrid grid)
    {
        var rect = room.Rect;
        var door = room.pieces.Find(p => RoomRules.IsDoor(p.id));
        if (door == null) return;
        var taken = Taken(room);
        var from = RoomRules.Inside(rect, door.Cell);
        float floor = grid.GetCellCenter(from).y + PlacementFinalizer.GetFloorTopY(grid, from);
        var middle = (grid.GetCellCenter(new Vector2Int(rect.xMin, rect.yMin)) + grid.GetCellCenter(new Vector2Int(rect.xMax - 1, rect.yMax - 1))) * 0.5f;
        middle.y = floor;

        var spots = new List<(Vector3, Quaternion)>();
        foreach (var c in rect.allPositionsWithin)
        {
            if (!RoomRules.CanReach(rect, from, c, taken)) continue;
            var at = grid.GetCellCenter(c);
            at.y = floor;
            foreach (float side in new[] { -0.3f, 0.3f })
            {
                var p = at + new Vector3(side, 0f, 0f);
                var look = middle - p; look.y = 0f;
                spots.Add((p, look.sqrMagnitude > 0.04f ? Quaternion.LookRotation(look) : Quaternion.identity));
            }
        }

        var seats = new List<Seat>();
        var mugs = new List<Renderer>();
        TimeClock clock = null;
        foreach (var p in room.pieces)
        {
            if (RoomRules.IsStructure(p.id) || Find(grid, p) is not { } go) continue;
            seats.AddRange(go.GetComponentsInChildren<Seat>(true));
            mugs.AddRange(go.GetComponentsInChildren<MeshRenderer>(true));
            clock = go.GetComponentInChildren<TimeClock>(true) ?? clock;
        }

        if (!s_breaks.TryGetValue(room.id, out var breaks) || breaks == null)
        {
            var go = new GameObject("RoomBreak");
            go.transform.position = middle;
            s_breaks[room.id] = breaks = go.AddComponent<BreakRoom>();
        }
        breaks.Bind(spots, seats, mugs);
        if (clock != null) clock.room = breaks;
    }

    // ── selling and clearing ─────────────────────────────────────────
    public static int SellValue(RoomRecord room, MoneyService money) =>
        Mathf.RoundToInt(RoomRules.Price((RoomType)room.type, room.w, room.h) * money.SellBackRate);

    /// <summary>The Delete tool on a room's piece: an extra goes to the store, anything else offers to sell the whole room.</summary>
    public static void Delete(RoomRecord room, RoomRecord.Piece piece, PlacementGrid grid, PlacementFinalizer finalizer, MoneyService money, CommandHistory history)
    {
        var registry = Object.FindAnyObjectByType<BuildMenuUI>().registry;
        if (piece.extra)
        {
            history.Push(new RoomEditCommand(grid, finalizer, money, registry, room, Group(room, piece), null, 0));
            AudioManager.Play("Delete");
            UIToast.Show("Stored. Place it again for free from Build > Break room & offices");
            return;
        }
        if (HoldsUpAnother(room))
        {
            AudioManager.Play("InvalidPlace");
            UIToast.Show("The room next to it uses its wall. Sell that one first");
            return;
        }
        ConfirmationModal.Show($"Sell the whole {RoomRules.TitleOf((RoomType)room.type)} for ${SellValue(room, money):N0}?", () =>
        {
            if (Get(room.id) == null) return;
            history.Push(new SellRoomCommand(grid, finalizer, money, registry, room));
            AudioManager.Play("Delete");
        });
    }
}
