using System.Collections.Generic;
using GameCore.Build;
using GameCore.Economy;
using GameCore.Events;
using UnityEngine;

/// <summary>Builds a whole drag-out room at once: its pieces, the price, the record. Undo takes it all back and refunds in full.</summary>
public class BuildRoomCommand : PlacementCommandBase
{
    readonly PlacementGrid _grid;
    readonly PlacementFinalizer _finalizer;
    readonly MoneyService _money;
    readonly ObjDataRegistry _registry;
    readonly RoomRecord _room;
    bool _done;
    /// <summary>The foundation and floor laid first, under the squares that had none.</summary>
    readonly DragPlaceCommand _ground;
    bool _groundLaid;

    /// <summary>The placed pieces, walls first, in the order they were given.</summary>
    public readonly List<GameObject> Placed = new();
    public RoomRecord Room => _room;

    public BuildRoomCommand(PlacementGrid grid, PlacementFinalizer finalizer, MoneyService money, ObjDataRegistry registry,
                            RoomRecord room, List<Vector2Int> newGround = null)
        : base("Build room")
    {
        _grid = grid; _finalizer = finalizer; _money = money; _registry = registry; _room = room;
        if (newGround == null || newGround.Count == 0) return;
        var found = registry.GetByID(RoomRules.FoundationId);
        _ground = new DragPlaceCommand(grid, finalizer, new List<Vector2Int>(newGround), found.GetFootprintOffsets(0f), found, 0f, money);
    }

    /// <summary>The whole room from a rectangle, its door and its furniture. Ring squares that already hold a wall are shared, not built.</summary>
    public static RoomRecord Plan(PlacementGrid grid, RoomType type, RectInt rect, Vector2Int door, IEnumerable<RoomRecord.Piece> furniture)
    {
        var sides = RoomRules.DoorCells(type, rect, door);
        var room = new RoomRecord { id = System.Guid.NewGuid().ToString("N"), type = (int)type, x = rect.x, y = rect.y, w = rect.width, h = rect.height, level = grid.Level };
        bool Wall(Vector2Int c)
        {
            var list = grid.GetObjectsInCell(c);
            if (list == null) return false;
            foreach (var e in list) if (e.instance != null && e.instance.activeSelf && e.data != null && e.data.category == "Walls") return true;
            return false;
        }
        bool Joins(Vector2Int c, Vector2Int d)
        {
            // Along the room's own ring, or an outside wall running toward us (not one that only runs alongside).
            var n = c + d;
            if (RoomRules.IsWall(rect, n)) return true;
            return !rect.Contains(n) && Wall(n) && Wall(n + d);
        }
        for (int x = rect.xMin; x < rect.xMax; x++)
            for (int y = rect.yMin; y < rect.yMax; y++)
            {
                var c = new Vector2Int(x, y);
                if (!RoomRules.IsWall(rect, c)) continue;
                if (Wall(c) && System.Array.IndexOf(sides, c) < 0) continue;   // the door may take a wall's place
                if (c == door) { room.pieces.Add(new RoomRecord.Piece(RoomRules.DoorFor(type), x, y, RoomRules.DoorTurns(rect, c))); continue; }
                int side = System.Array.IndexOf(sides, c);
                if (side > 0)   // the two sides are one piece, turned round for the other one
                {
                    room.pieces.Add(new RoomRecord.Piece(RoomRules.ShopDoorSideId, x, y, (RoomRules.DoorTurns(rect, c) + (side == 1 ? 0 : 2)) & 3));
                    continue;
                }
                var (id, turns) = RoomRules.WallPiece(Joins(c, Vector2Int.up), Joins(c, Vector2Int.right), Joins(c, Vector2Int.down), Joins(c, Vector2Int.left));
                room.pieces.Add(new RoomRecord.Piece(RoomRules.StructureFor(type, id), x, y, turns));
            }
        room.pieces.AddRange(furniture);
        return room;
    }

    public override void Execute()
    {
        _done = RoomService.Get(_room.id) == null;
        if (!_done) return;
        Placed.Clear();
        if (_ground != null)
        {
            if (_groundLaid) _ground.Redo(); else _ground.Execute();
            _groundLaid = true;
        }
        RoomService.OpenDoorways(_room, _grid, _finalizer, _money, _registry);
        Placed.AddRange(RoomService.Place(_room.pieces, _grid, _finalizer, _money, _registry));
        _room.paid = RoomRules.Price((RoomType)_room.type, _room.w, _room.h);
        _money.Deduct(_room.paid, "Walls");
        RoomService.JoinSharedWalls(_room, _grid, _finalizer, _registry);
        RoomService.Add(_room, _grid);
        RoomService.ReshapeShared(_room.Rect, _grid, _finalizer, _money, _registry);
        RoomService.SyncWindows(_grid, _finalizer, _registry);
        RoomService.Changed(walls: true);
        PublishBuildEvent(GameEvents.Build.OnObjectPlaced);
    }

    public override void Undo()
    {
        // A load in between swaps the record, or takes the room away: then there is nothing of this command left to undo.
        var room = RoomService.Get(_room.id);
        _done = room != null && !RoomService.HoldsUpAnother(room);
        if (!_done) return;
        foreach (var p in room.pieces) if (p.extra && p.id != RoomRules.DeskId) RoomService.Stored.Add(p.id);
        RoomService.Forget(room);
        RoomService.Remove(room.pieces, _grid, _money);
        RoomService.CloseDoorways(room, _grid, _finalizer, _money, _registry);
        RoomService.StraightenSharedWalls(room, _grid, _finalizer);
        RoomService.ReshapeShared(room.Rect, _grid, _finalizer, _money, _registry);
        RoomService.SyncWindows(_grid, _finalizer, _registry);
        _money.Refund(room.paid, "Walls");
        _ground?.Undo();
        RoomService.Changed(walls: true);
        Placed.Clear();
    }

    public override void Redo() { if (_done) Execute(); }
}

/// <summary>Sells a whole room. Its paid extras go to the store. Undo puts it back as it was.</summary>
public class SellRoomCommand : PlacementCommandBase
{
    readonly PlacementGrid _grid;
    readonly PlacementFinalizer _finalizer;
    readonly MoneyService _money;
    readonly ObjDataRegistry _registry;
    readonly string _id;
    RoomRecord _sold;
    int _refund;

    public SellRoomCommand(PlacementGrid grid, PlacementFinalizer finalizer, MoneyService money, ObjDataRegistry registry, RoomRecord room) : base("Sell office")
    {
        _grid = grid; _finalizer = finalizer; _money = money; _registry = registry; _id = room.id;
    }

    public override void Execute()
    {
        _sold = RoomService.Get(_id);
        if (_sold != null && RoomService.HoldsUpAnother(_sold)) _sold = null;
        if (_sold == null) return;
        _refund = RoomService.SellValue(_sold, _money);
        RoomService.Forget(_sold);
        RoomService.Remove(_sold.pieces, _grid, _money);
        RoomService.CloseDoorways(_sold, _grid, _finalizer, _money, _registry);
        RoomService.StraightenSharedWalls(_sold, _grid, _finalizer);
        RoomService.ReshapeShared(_sold.Rect, _grid, _finalizer, _money, _registry);
        RoomService.SyncWindows(_grid, _finalizer, _registry);
        foreach (var p in _sold.pieces) if (p.extra && p.id != RoomRules.DeskId) RoomService.Stored.Add(p.id);
        _money.Refund(_refund, "Walls");
        RoomService.Changed(walls: true);
    }

    public override void Undo()
    {
        if (_sold == null || RoomService.Get(_id) != null) return;
        // An extra that has been placed elsewhere since does not come back twice.
        _sold.pieces.RemoveAll(p => p.extra && p.id != RoomRules.DeskId && !RoomService.Stored.Remove(p.id));
        _sold.pieces.RemoveAll(p => p.extra && p.id == RoomRules.DeskId && RoomService.Group(_sold, p).Count < 2);
        RoomService.OpenDoorways(_sold, _grid, _finalizer, _money, _registry);
        RoomService.Place(_sold.pieces, _grid, _finalizer, _money, _registry);
        _money.Deduct(_refund, "Walls");
        RoomService.JoinSharedWalls(_sold, _grid, _finalizer, _registry);
        RoomService.Add(_sold, _grid);
        RoomService.ReshapeShared(_sold.Rect, _grid, _finalizer, _money, _registry);
        RoomService.SyncWindows(_grid, _finalizer, _registry);
        RoomService.Changed(walls: true);
    }

    public override void Redo() { if (_sold != null) Execute(); }
}

/// <summary>Takes furniture out of a room, puts some in, or both (a move). An extra that comes in is taken from the store if there is one,
/// else paid for; one that only goes out is stored.</summary>
public class RoomEditCommand : PlacementCommandBase
{
    static readonly List<RoomRecord.Piece> Nothing = new();
    readonly PlacementGrid _grid;
    readonly PlacementFinalizer _finalizer;
    readonly MoneyService _money;
    readonly ObjDataRegistry _registry;
    readonly string _id;
    readonly List<RoomRecord.Piece> _out, _in;
    readonly int _price;
    int _paid, _storeChange;
    bool _done;

    int Item => (_in.Count > 0 ? _in : _out)[0].id;   // a chair and desk go by the chair
    bool IsMove => _in.Count > 0 && _out.Count > 0;

    public RoomEditCommand(PlacementGrid grid, PlacementFinalizer finalizer, MoneyService money, ObjDataRegistry registry,
                           RoomRecord room, List<RoomRecord.Piece> takeOut, List<RoomRecord.Piece> putIn, int price) : base("Change office")
    {
        _grid = grid; _finalizer = finalizer; _money = money; _registry = registry; _id = room.id;
        _out = takeOut ?? Nothing; _in = putIn ?? Nothing; _price = price;
    }

    public override void Execute()
    {
        _paid = _storeChange = 0;
        if (!Swap(_out, _in)) return;
        if (IsMove) return;
        if (_out.Count > 0) { RoomService.Stored.Add(Item); _storeChange = 1; }
        else if (RoomService.Stored.Remove(Item)) _storeChange = -1;
        else { _paid = _price; _money.Deduct(_paid, "Office Furniture"); }
    }

    public override void Undo()
    {
        if (!_done || !Swap(_in, _out)) return;
        if (_storeChange > 0) RoomService.Stored.Remove(Item);
        else if (_storeChange < 0) RoomService.Stored.Add(Item);
        else if (_paid > 0) _money.Refund(_paid, "Office Furniture");
    }

    public override void Redo() { if (_done) Execute(); }

    bool Swap(List<RoomRecord.Piece> takeOut, List<RoomRecord.Piece> putIn)
    {
        var room = RoomService.Get(_id);
        _done = room != null && takeOut.TrueForAll(p => room.pieces.Exists(q => q.id == p.id && q.Cell == p.Cell));
        if (!_done) return false;
        RoomService.Remove(takeOut, _grid, _money);
        foreach (var p in takeOut) room.pieces.RemoveAll(q => q.id == p.id && q.Cell == p.Cell);
        RoomService.Place(putIn, _grid, _finalizer, _money, _registry);
        room.pieces.AddRange(putIn);
        RoomService.Bind(room, _grid);
        RoomService.Changed();
        return true;
    }
}
