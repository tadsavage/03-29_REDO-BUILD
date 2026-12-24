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

    public static IReadOnlyList<RoomRecord> All => s_rooms;
    /// <summary>Paid extras taken out of a room or left over from a sold one: placed again for free.</summary>
    public static readonly List<int> Stored = new();
    /// <summary>Building walls now standing as window walls because an office leans on them: what each one was, to put it back.</summary>
    public static readonly List<RoomRecord.Piece> Windows = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        s_rooms.Clear(); s_desks.Clear(); Stored.Clear(); Windows.Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { if (mode == LoadSceneMode.Single) { s_rooms.Clear(); s_desks.Clear(); Stored.Clear(); Windows.Clear(); } }

    // ── looking up ───────────────────────────────────────────────────
    public static RoomRecord Get(string id) => string.IsNullOrEmpty(id) ? null : s_rooms.Find(r => r.id == id);

    public static RoomRecord At(Vector2Int cell)
    {
        foreach (var r in s_rooms) if (r.Rect.Contains(cell)) return r;
        return null;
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
        foreach (var r in s_rooms)
            foreach (var p in r.pieces)
                if (p.id == bd.Data.id && p.Cell == bd.RootCell) { room = r; return p; }
        return null;
    }

    public static bool IsWallOfRoom(Vector2Int cell)
    {
        foreach (var r in s_rooms) if (RoomRules.IsWall(r.Rect, cell)) return true;
        return false;
    }

    /// <summary>Does this object hold up or border a room (a wall it shares, the slab under it)? Paving under the slab does not count.</summary>
    public static bool Touches(BuildingData bd)
    {
        if (s_rooms.Count == 0 || bd == null || bd.Data == null || bd.Offsets == null || bd.Data.canOverlapBufferCells) return false;
        if (bd.Data.category != "Walls" && bd.Data.category != "Foundation" && bd.Data.category != "Grounds" && !bd.Data.objName.StartsWith("Foundation")) return false;
        foreach (var o in bd.Offsets) if (At(bd.RootCell + o) != null) return true;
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
        if (piece.id == RoomRules.ChairId)
        {
            var desk = room.pieces.Find(p => p.id == RoomRules.DeskId && p.Cell == piece.Cell + RoomRules.Front(piece.rot));
            return desk != null ? new() { piece, desk } : new() { piece };
        }
        if (piece.id == RoomRules.DeskId)
        {
            var chair = room.pieces.Find(p => p.id == RoomRules.ChairId && p.Cell + RoomRules.Front(p.rot) == piece.Cell);
            return chair != null ? new() { chair, piece } : new() { piece };
        }
        return new() { piece };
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
        foreach (var r in saved) Add(r, grid);
    }

    public static void Add(RoomRecord room, PlacementGrid grid)
    {
        s_rooms.Add(room);
        Bind(room, grid);
    }

    public static void Forget(RoomRecord room)
    {
        s_rooms.Remove(room);
        if (!s_desks.TryGetValue(room.id, out var desks)) return;
        foreach (var d in desks) Close(d);
        s_desks.Remove(room.id);
    }

    static void Close(BuyerOffice office)
    {
        if (office == null) return;
        if (office.Chair != null && office.Chair.Occupant != null) BreakActivity.Get(office.Chair.Occupant)?.LeaveDesk();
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
                // A corner or T the player put there is theirs: only a straight wall, or one another room already turned, may change.
                if (!walls.IsStraight(grid, c) && !s_rooms.Exists(r => r != room && r.joined.Contains(c))) continue;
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

    // ── window walls ─────────────────────────────────────────────────
    const int OfficeWindowId = RoomRules.WallId;   // the office's own wall is glass below, solid above: the same on a building wall

    /// <summary>Makes the building walls match the offices: windows where an office side faces outdoors, solid where none does now.
    /// Call after any office comes or goes, and after a load.</summary>
    public static void SyncWindows(PlacementGrid grid, PlacementFinalizer finalizer, ObjDataRegistry registry)
    {
        var walls = WallConnectivityManager.Instance;
        if (walls == null || finalizer == null) return;
        var rects = s_rooms.ConvertAll(r => r.Rect);
        var want = rects.Count > 0 ? RoomRules.WindowSquares(rects, Outdoors(grid)) : new HashSet<Vector2Int>();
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
        var inside = GameCore.Building.Roof.RoofLayout.Compute(walls, found);
        return c => c.x < 0 || c.y < 0 || c.x >= grid.Width || c.y >= grid.Height || (!walls[c.x, c.y] && !inside[c.x, c.y]);
    }

    /// <summary>Does another office use this one's walls? Then it cannot go first.</summary>
    public static bool HoldsUpAnother(RoomRecord room)
    {
        foreach (var r in s_rooms)
            if (r != room && room.pieces.Exists(p => RoomRules.IsStructure(p.id) && RoomRules.IsWall(r.Rect, p.Cell))) return true;
        return false;
    }

    public static void Changed(bool walls = false)
    {
        NavMeshManager.Instance?.MarkDirty();
        GameCore.Building.Roof.RoofService.Instance?.MarkDirty();
        if (walls && WallVisibilityManager.Instance != null) WallVisibilityManager.Instance.FitNewWalls();
    }

    /// <summary>One working place per chair that has its desk in front of it. A place whose chair and desk did not change is kept, so whoever
    /// sits there stays seated.</summary>
    public static void Bind(RoomRecord room, PlacementGrid grid)
    {
        s_desks.TryGetValue(room.id, out var old);
        old ??= new List<BuyerOffice>();
        var made = new List<BuyerOffice>();
        s_desks[room.id] = made;
        var door = room.pieces.Find(p => p.id == RoomRules.DoorId);
        if (door != null)
        {
            var rect = room.Rect;
            var taken = new HashSet<Vector2Int>();
            foreach (var p in room.pieces) if (p.id != RoomRules.RugId) taken.Add(p.Cell);

            foreach (var chair in room.pieces)
            {
                if (chair.id != RoomRules.ChairId) continue;
                var group = Group(room, chair);
                var chairObject = Find(grid, chair);
                var deskObject = group.Count == 2 ? Find(grid, group[1]) : null;
                if (chairObject == null || deskObject == null) continue;

                // Stand beside the chair, else behind it, where the door can be reached.
                var stand = chair.Cell;
                foreach (var c in RoomRules.BesideChair(chair.Cell, chair.rot))
                    if (RoomRules.CanReach(rect, RoomRules.Inside(rect, door.Cell), c, taken)) { stand = c; break; }

                var seat = chairObject.GetComponentInChildren<Seat>();
                var office = old.Find(o => o != null && o.Chair == seat && o.IsBoundTo(deskObject.transform));
                if (office != null) old.Remove(office); else office = NewOffice(chairObject, deskObject, seat);
                var front = RoomRules.Front(chair.rot);
                float floor = grid.GetCellCenter(chair.Cell).y + PlacementFinalizer.GetFloorTopY(grid, chair.Cell);
                Vector3 World(Vector2Int c) { var w = grid.GetCellCenter(c); w.y = floor; return w; }
                office.SetPoints(World(stand), Quaternion.LookRotation(new Vector3(front.x, 0f, front.y), Vector3.up), World(RoomRules.Outside(rect, door.Cell)));
                made.Add(office);
            }
        }
        foreach (var o in old) Close(o);
    }

    static BuyerOffice NewOffice(GameObject chair, GameObject desk, Seat seat)
    {
        var go = new GameObject("RoomDesk");
        go.SetActive(false);
        go.transform.position = chair.transform.position;
        new GameObject("BuyerSeat").transform.SetParent(go.transform, false);
        new GameObject("BuyerDoor").transform.SetParent(go.transform, false);
        var office = go.AddComponent<BuyerOffice>();
        go.SetActive(true);
        Renderer Part(string name) { var t = desk.transform.Find(name); return t != null ? t.GetComponentInChildren<Renderer>() : null; }
        office.Bind(desk.transform, seat, Part("Keyboard"), Part("Mouse"), Part("Monitor"));
        return office;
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
            UIToast.Show("The office next to it uses its wall. Sell that one first");
            return;
        }
        ConfirmationModal.Show($"Sell the whole {RoomBuildState.TitleOf((RoomType)room.type)} for ${SellValue(room, money):N0}?", () =>
        {
            if (Get(room.id) == null) return;
            history.Push(new SellRoomCommand(grid, finalizer, money, registry, room));
            AudioManager.Play("Delete");
        });
    }
}
