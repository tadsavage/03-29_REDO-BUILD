using System.Collections.Generic;
using GameCore.Build;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Drawing a room (2026-12-23): press, drag and release a rectangle, click the door onto a wall, then put the furniture in one piece at a
/// time. Nothing is built or charged until the last piece; leaving the state any way at all drops everything.
/// The same tool carries furniture into or around an office that is already there (<see cref="SetExtra"/>, <see cref="SetMove"/>).
/// </summary>
public class RoomBuildState : PlacementStateBase
{
    enum Stage { Pick, Dragging, Door, Furniture, Carry }

    readonly PlacementGrid _map;
    readonly PlacementFinalizer _finalizer;
    readonly PlacementStateMachine _fsm;
    readonly RaycastController _raycast;
    readonly CellIndicatorController _indicator;
    readonly PreviewController _preview;
    readonly PlacementActions _actions;
    readonly MoneyService _money;
    readonly ObjDataRegistry _registry;

    int[] Furniture => RoomRules.Comes(_type, _rect.width, _rect.height);

    string NameOf(int index)
    {
        int id = Furniture[index];
        bool second = System.Array.IndexOf(Furniture, id) < index;
        if (RoomRules.IsStall(id) || RoomRules.IsSink(id))
        {
            int n = 0, of = 0;
            for (int i = 0; i < Furniture.Length; i++) if (Furniture[i] == id) { of++; if (i <= index) n++; }
            return (RoomRules.IsStall(id) ? "toilet " : "sink ") + (of > 1 ? n + " of " + of + " " : "") + "(against a wall)";
        }
        return id switch
        {
            RoomRules.BayId => (System.Array.LastIndexOf(Furniture, id) > 0 ? "repair bay " + (index + 1) : "the repair bay") + " (needs a 3 square wide way in)",
            RoomRules.WorkbenchId => "the workbench (against a wall)", RoomRules.ToolChestId => (second ? "the second" : "the first") + " tool chest (against a wall)",
            RoomRules.PartsShelfId => "the parts shelf (against a wall)", RoomRules.WelderId => "the welder (against a wall)", RoomRules.GreaseId => "the grease drum (against a wall)",
            RoomRules.TireRackId => "the tire rack (against a wall)", RoomRules.CalendarId => "the calendar (on a wall)",
            RoomRules.StandId => "the attendant's stand (against a wall)",
            RoomRules.ChairId => "the chair", RoomRules.DeskId => "the desk (in front of the chair)",
            RoomRules.VisitorChairId => "the visitor's chair (across the desk)", RoomRules.CabinetId => "the filing cabinet (against a wall)",
            RoomRules.CoolerId => "the water cooler", RoomRules.PlantId => second ? "a second plant" : "a plant",
            RoomRules.VendingId => "the vending machine (against a wall)", RoomRules.CounterId => "the kitchen counter (against a wall)",
            RoomRules.FridgeId => "the fridge (against a wall)", RoomRules.TableId => "the table and chairs", RoomRules.BinId => "the trash bin",
            RoomRules.ClockId => "the time clock (on a wall)", RoomRules.BoardId => "the bulletin board (on a wall)", _ => "it"
        };
    }

    RoomType _type;
    Stage _stage;
    RectInt _rect, _drawn;                // _rect is the drawn one after it has moved onto walls beside it
    Vector2Int _start, _door;
    readonly List<Vector2Int> _ground = new();   // squares that need a foundation laid under them
    readonly HashSet<Vector2Int> _newGround = new();
    readonly List<Renderer> _hidden = new();     // the real wall the door in hand stands in for
    string _problem;
    bool _ghostsDirty, _apart;
    int _turns;
    float _scrollWait;
    readonly List<RoomRecord.Piece> _placed = new();
    readonly HashSet<Vector2Int> _blocked = new();
    readonly List<Vector2Int> _fill = new();
    readonly Dictionary<int, List<GameObject>> _pool = new();
    readonly Dictionary<int, int> _used = new();
    readonly List<GameObject> _fixed = new();
    GameObject _cursor;
    int _cursorId;
    RoomBuildUI _ui;

    // carrying furniture
    int _carryId;                         // 0 = drawing a room; the chair stands for chair + desk
    RoomRecord _home;                     // where a moved piece belongs, null for a new extra
    List<RoomRecord.Piece> _lifted;       // the moved pieces as they stand now
    Vector2Int _liftedFrom;
    bool _held;
    float _nextCheck;
    GameObject _deskGhost;

    // What is on the mouse is baby blue; what already has its place steps back, so the two never blend together.
    static readonly Color InHand = new(0.45f, 0.88f, 1f, 1f), Settled = new(0.2f, 1f, 0.2f, 0.12f), SettledDoor = new(0.45f, 0.88f, 1f, 0.45f);
    readonly Dictionary<Vector2Int, GameObject> _shellAt = new();
    readonly List<GameObject> _opened = new();   // the walls the door in hand is standing in for

    public override bool IsPlacementState => true;

    public RoomBuildState(PlacementActions actions, PreviewController preview, PlacementFinalizer finalizer, PlacementGrid grid,
                          PlacementStateMachine fsm, RaycastController raycast, CellIndicatorController indicator, MoneyService money, ObjDataRegistry registry)
    {
        _actions = actions; _preview = preview; _finalizer = finalizer; _map = grid; _fsm = fsm;
        _raycast = raycast; _indicator = indicator; _money = money; _registry = registry;
    }

    public void SetRoom(RoomType type) { _type = type; _carryId = 0; _home = null; }

    public void SetExtra(int id) { _carryId = id; _home = null; _lifted = null; _held = false; }

    public void SetMove(RoomRecord room, RoomRecord.Piece piece)
    {
        _home = room;
        _lifted = RoomService.Group(room, piece);
        _carryId = _lifted[0].id;
        _liftedFrom = piece.Cell;
        _held = true;
    }

    public override void OnEnter()
    {
        base.OnEnter();
        BuildModeOverride.Instance?.Activate();
        _actions.BuildPlacement.Rotate.performed += OnRotate;
        _indicator.UseBuildMode();
        _raycast.EnableRay();
        _ui = RoomBuildUI.Create();
        Begin();
        if (_carryId == 0) return;
        _stage = Stage.Carry;
        if (_home != null) _turns = _lifted[0].rot;
    }

    public override void OnExit()
    {
        BuildModeOverride.Instance?.Deactivate();
        _actions.BuildPlacement.Rotate.performed -= OnRotate;
        _raycast.DisableRay();
        Begin();
        foreach (var list in _pool.Values) foreach (var g in list) if (g != null) Object.Destroy(g);
        _pool.Clear();
        if (_ui != null) Object.Destroy(_ui.gameObject);
        _ui = null;
        base.OnExit();
    }

    void Begin()
    {
        _stage = Stage.Pick;
        _placed.Clear();
        _ground.Clear();
        _newGround.Clear();
        _turns = 0;
        _indicator.ClearAll();
        HideGhosts();
        foreach (var g in _fixed) if (g != null) Object.Destroy(g);
        _fixed.Clear();
        DropCursor();
    }

    void OnRotate(InputAction.CallbackContext _) => _turns = (_turns + 1) & 3;

    public override void Update()
    {
        if (_ui == null || Mouse.current == null) return;
        _raycast.Tick();
        _scrollWait -= Time.unscaledDeltaTime;
        float scroll = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.1f && _scrollWait <= 0f) { _turns = (_turns + (scroll > 0 ? 1 : 3)) & 3; _scrollWait = 0.2f; }

        bool overUI = _raycast.IsPointerOverUI || !_raycast.HasHit;
        var cell = _raycast.HitCell;
        bool press = Mouse.current.leftButton.wasPressedThisFrame && !overUI;
        bool release = Mouse.current.leftButton.wasReleasedThisFrame;

        switch (_stage)
        {
            case Stage.Pick: Pick(cell, overUI, press); break;
            case Stage.Dragging: Drag(cell, overUI, release); break;
            case Stage.Door: Recheck(); PlaceDoor(cell, overUI, press); break;
            case Stage.Furniture: Recheck(); PlacePiece(cell, overUI, press); break;
            case Stage.Carry: Carry(cell, overUI, press, release); return;
        }
        if (_ui != null && _stage != Stage.Pick) _ui.Flag(RoomRules.TitleOf(_type), Price(), _problem, Floor(_start));
    }

    // People and machines keep walking while the player decides.
    void Recheck()
    {
        if (Time.unscaledTime < _nextCheck) return;
        _nextCheck = Time.unscaledTime + 0.5f;
        FindBlockers();
        _problem = Problem();
    }

    // ── drawing the room ─────────────────────────────────────────────
    void Pick(Vector2Int cell, bool overUI, bool press)
    {
        _ui.Hint("Press on one corner and drag to draw the " + RoomRules.TitleOf(_type));
        _ui.HideFlag();
        _indicator.ClearAll();
        if (overUI) return;
        _indicator.ShowCell(cell, OpenFloor(cell) || (!Up && CanFound(cell)));
        if (!press) return;
        _start = cell;
        _rect = _drawn = new RectInt(cell.x, cell.y, 1, 1);
        _stage = Stage.Dragging;
        _ghostsDirty = true;
        FindBlockers();
        GameCore.Hud.HudFx.Sound("UIClick");
    }

    void Drag(Vector2Int cell, bool overUI, bool release)
    {
        _ui.Hint("Drag to size the room, let go to keep it");
        if (!overUI)
        {
            var rect = new RectInt(Mathf.Min(_start.x, cell.x), Mathf.Min(_start.y, cell.y), Mathf.Abs(cell.x - _start.x) + 1, Mathf.Abs(cell.y - _start.y) + 1);
            if (!rect.Equals(_drawn) && rect.width <= 30 && rect.height <= 30) { _drawn = rect; _rect = RoomRules.Snap(rect, SharedWall); _ghostsDirty = true; }
        }
        if (_ghostsDirty) { _ghostsDirty = false; _problem = Problem(); DrawShell(); }
        if (!release) return;
        FindBlockers();
        _problem = Problem();
        if (_problem == null && !overUI) { _stage = Stage.Door; DrawShell(); GameCore.Hud.HudFx.Sound("UIClick"); return; }
        GameCore.Hud.HudFx.Sound("InvalidPlace");
        Begin();
    }

    /// <summary>What stops this rectangle from being that room, or null.</summary>
    string Problem()
    {
        FindGround();
        if (!RoomRules.Fits(_type, _rect.width, _rect.height)) return $"Too small: {RoomRules.SmallestSize(_type).w} x {RoomRules.SmallestSize(_type).h} at least";
        foreach (var r in RoomService.All)
            if (r.level == _map.Level && r.pieces.Find(p => RoomRules.IsDoor(p.id)) is { } door && RoomRules.Clash(_rect, r.Rect, door.Cell, (RoomType)r.type)) return "Too close to another room";
        if (Up && RoomRules.GroundOnly(_type)) return "Only on the ground floor";
        for (int x = _rect.xMin; x < _rect.xMax; x++)
            for (int y = _rect.yMin; y < _rect.yMax; y++)
            {
                var c = new Vector2Int(x, y);
                if (RoomRules.IsWall(_rect, c) && SharedWall(c)) continue;
                if (_newGround.Contains(c))
                {
                    if (!CanFound(c)) return "Something is in the way";
                    continue;
                }
                if (!HasFloor(c)) return Up ? "Must stand on the second floor" : "No floor there";
                if (RoomRules.SolidWalls(_type) && IsLane(c)) return "That is a staging lane";   // trucks would unload into it
                bool wall = Up && SecondFloor.Walled.Contains(c);
                if (wall && !RoomRules.IsWall(_rect, c)) return "A wall runs through here";
                if (!(wall ? Unused(c) : OpenFloor(c))) return "Something is in the way";
            }
        _apart = _ground.Count > 0 && !RoomRules.Touching(_rect, Founded);   // on its own out in the yard
        if (Up && SecondFloor.Exits.Count == 0) return "Build a stair up here first";
        if (_stage == Stage.Furniture && !Served(_door)) return "No stairs lead to that door";
        return _money.CurrentCapital < Price() ? "Not enough money" : null;
    }

    int Price()
    {
        int price = RoomRules.Price(_type, _rect.width, _rect.height);
        if (_ground.Count == 0) return price;
        var found = _registry.GetByID(RoomRules.FoundationId);
        return price + _ground.Count * (found.cost + (found.defaultFloorTile != null ? found.defaultFloorTile.cost : 0));
    }

    bool Founded(Vector2Int c)
    {
        foreach (var e in Active(c)) if (e.data.objName.StartsWith("Foundation")) return true;
        return false;
    }

    void FindGround()
    {
        _ground.Clear();
        _newGround.Clear();
        if (Up) return;
        foreach (var c in _rect.allPositionsWithin)
            if (!Founded(c) && !SharedWall(c)) { _ground.Add(c); _newGround.Add(c); }
    }

    // Bare ground or paving a foundation may be laid on, with nothing driving or parked there.
    bool CanFound(Vector2Int c)
    {
        var validator = SceneLookup.Validator(0);
        return !_blocked.Contains(c) && validator != null
            && validator.IsValidPlacement(c, new[] { Vector2Int.zero }, _registry.GetByID(RoomRules.FoundationId));
    }

    // Vehicles are not on the grid at all.
    void BlockUnder(GameObject vehicle)
    {
        if (vehicle == null) return;
        foreach (var r in vehicle.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            var b = r.bounds;
            var from = _map.WorldToCell(b.min);
            var to = _map.WorldToCell(b.max);
            for (int x = from.x; x <= to.x; x++)
                for (int y = from.y; y <= to.y; y++) _blocked.Add(new Vector2Int(x, y));
        }
    }

    bool Up => _map.Level == 1;

    /// <summary>Upstairs: with this room here, can people still walk from a stair to its door and to every other room's?</summary>
    bool Served(Vector2Int door)
    {
        if (!Up) return true;
        var rooms = SecondFloor.RoomsUpstairs();
        rooms.Add((_rect, door));
        return SecondFloorRules.AllServed(SecondFloor.Deck, SecondFloor.Exits, rooms, SecondFloor.Walled);
    }

    IEnumerable<PlacementGrid.PlacedObject> Active(Vector2Int c)
    {
        var list = _map.GetObjectsInCell(c);
        if (list == null) yield break;
        foreach (var e in list) if (e.instance != null && e.instance.activeSelf && e.data != null) yield return e;
    }

    static bool IsBase(ObjDataSO d) => d.isFloor || d.objName.StartsWith("Foundation");

    bool HasFloor(Vector2Int c) { foreach (var e in Active(c)) if (IsBase(e.data)) return true; return false; }

    bool IsLane(Vector2Int c) { foreach (var e in Active(c)) if (e.data.objName == "Ship Lane") return true; return false; }

    bool SharedWall(Vector2Int c)
    {
        foreach (var e in Active(c)) if (e.data.category == "Walls" && !e.data.objName.Contains("Door")) return true;
        return false;
    }

    bool OpenFloor(Vector2Int c) => Unused(c) && !(Up && SecondFloor.Walled.Contains(c));

    bool Unused(Vector2Int c)
    {
        if (_blocked.Contains(c) || !HasFloor(c)) return false;
        foreach (var e in Active(c)) if (!IsBase(e.data) && !e.data.canOverlapBufferCells) return false;
        return true;
    }

    // Things that are not on the grid where they stand now: machines, pallets, people.
    void FindBlockers()
    {
        _blocked.Clear();
        foreach (var p in PlacedObjectRegistry.All)
        {
            if (p == null || !p.isActiveAndEnabled || p.data == null || p.level != _map.Level) continue;
            var d = p.data;
            if (IsBase(d) || d.canOverlapBufferCells || d.category == "Walls" || d.category == "Foundation" || d.category == "Grounds" || d.wallMounted) continue;
            _blocked.Add(_map.WorldToCell(p.transform.position));
        }
        if (!Up) foreach (var p in SceneRegistry<GameCore.Inventory.PalletData>.Active()) _blocked.Add(_map.WorldToCell(p.transform.position));
        if (!Up)
        {
            foreach (var car in EmployeeCar.All) if (car != null) BlockUnder(car.gameObject);
            foreach (var truck in TruckController.ActiveTrucks()) if (truck != null) BlockUnder(truck.gameObject);
        }
        foreach (var e in Object.FindObjectsByType<EmployeeIdentity>(FindObjectsSortMode.None)) if (FloorView.IsUpstairs(e.transform.position) == Up) _blocked.Add(_map.WorldToCell(e.transform.position));
    }

    // ── door ─────────────────────────────────────────────────────────
    void PlaceDoor(Vector2Int cell, bool overUI, bool press)
    {
        bool ok = !overUI && RoomRules.DoorAllowed(_type, _rect, cell, DoorFloor) && System.Array.TrueForAll(RoomRules.DoorCells(_type, _rect, cell), DoorWall), cutOff = ok && !Served(cell);
        _ui.Hint(cutOff ? "No stairs lead to that door" : "Click a wall to place the door  ·  Right-click to cancel");
        ok &= !cutOff;
        bool onWall = !overUI && RoomRules.IsWall(_rect, cell);
        foreach (var w in _opened) if (w != null) w.SetActive(true);
        _opened.Clear();
        ShowHidden();
        if (onWall)
            foreach (var c in RoomRules.DoorCells(_type, _rect, cell))
            {
                if (_shellAt.TryGetValue(c, out var w)) { w.SetActive(false); _opened.Add(w); }
                else if (ok) Hide(c);
            }
        if (!onWall) { DropCursor(); return; }
        Cursor(RoomRules.DoorFor(_type), cell, RoomRules.DoorTurns(_rect, cell), ok);
        if (!press) return;
        if (!ok) { GameCore.Hud.HudFx.Sound("InvalidPlace"); return; }
        _door = cell;
        _stage = Stage.Furniture;
        _turns = 0;
        DropCursor();
        DrawShell();
        GameCore.Hud.HudFx.Sound("UIClick");
    }

    // Both sides of a door: floor to stand on, and on the warehouse's level when the room brings its own foundation.
    // A room on its own has bare ground outside: people climb the edge of its slab.
    bool DoorFloor(Vector2Int c) => _newGround.Contains(c) || (_apart ? CanFound(c) : OpenFloor(c) && (_ground.Count == 0 || Founded(c)));

    // A door goes where there is no wall yet, or into a plain wall of the building.
    bool DoorWall(Vector2Int c)
    {
        if (RoomService.IsWallOfRoom(c, _map.Level)) return false;
        foreach (var e in Active(c))
            if (e.data.category == "Walls" && !SecondFloor.IsBuildingWall(e.data) && !RoomService.Windows.Exists(w => w.Cell == c)) return false;
        return true;
    }

    void Hide(Vector2Int c)
    {
        foreach (var e in Active(c))
            if (e.data.category == "Walls")
                foreach (var r in e.instance.GetComponentsInChildren<Renderer>())
                    if (!r.forceRenderingOff) { r.forceRenderingOff = true; _hidden.Add(r); }
    }

    void ShowHidden()
    {
        foreach (var r in _hidden) if (r != null) r.forceRenderingOff = false;
        _hidden.Clear();
    }

    // ── furniture ────────────────────────────────────────────────────
    void PlacePiece(Vector2Int cell, bool overUI, bool press)
    {
        int next = _placed.Count;
        int id = Furniture[next];
        _ui.Hint("Place " + NameOf(next) + (id == RoomRules.ChairId ? "  ·  R or scroll turns it" : "") + "  ·  Right-click to cancel");
        if (overUI || !_rect.Contains(cell)) { DropCursor(); return; }
        int turns = id == RoomRules.TableId ? 0 : id == RoomRules.DeskId ? _placed[0].rot : id == RoomRules.VisitorChairId ? (_placed[0].rot + 2) & 3 : _turns;
        if (RoomRules.IsWallPiece(id)) turns = Against(_rect, _door, id, cell, turns, _type);
        if (id == RoomRules.BayId) turns = OpenSide(_rect, _door, cell, _placed);
        bool ok = PieceFits(id, cell, turns);
        Cursor(id, cell, turns, ok);
        if (!press) return;
        if (!ok) { GameCore.Hud.HudFx.Sound("InvalidPlace"); return; }
        _placed.Add(new RoomRecord.Piece(id, cell.x, cell.y, turns));
        _preview.ApplyFlatHighlight(_cursor, Settled);
        _fixed.Add(_cursor);
        _cursor = null;
        GameCore.Hud.HudFx.Sound("UIClick");
        if (_placed.Count == Furniture.Length) Commit();
    }

    bool PieceFits(int id, Vector2Int cell, int turns)
    {
        var all = new List<(int, Vector2Int, int)>();
        foreach (var p in _placed) all.Add((p.id, p.Cell, p.rot));
        all.Add((id, cell, turns));
        return RoomRules.LayoutAllowed(_rect, _door, all, _type);
    }

    // A wall piece turns its back to whichever wall it is beside; R picks between two in a corner.
    static int Against(RectInt room, Vector2Int door, int id, Vector2Int cell, int prefer, RoomType type)
    {
        int turns = RoomRules.WallTurns(room, door, id, cell, prefer, type);
        return turns < 0 ? prefer : turns;
    }

    // A bay turns its open side to where a machine can come from.
    static int OpenSide(RectInt room, Vector2Int door, Vector2Int bay, List<RoomRecord.Piece> others)
    {
        var tools = new List<(int, Vector2Int, int)>();
        foreach (var p in others) if (!RoomRules.IsStructure(p.id)) tools.Add((p.id, p.Cell, p.rot));
        return Mathf.Max(0, RoomRules.BayTurns(room, door, bay, RoomRules.InTheWayOf(-1, tools)));
    }

    // ── furniture for a finished office ──────────────────────────────
    void Carry(Vector2Int cell, bool overUI, bool press, bool release)
    {
        bool set = _carryId == RoomRules.ChairId, free = _home != null || RoomService.Stored.Contains(_carryId);
        string what = set ? "chair and desk" : _registry.GetByID(_carryId).objName.ToLower();
        int price = free ? 0 : RoomRules.ExtraPrice(_carryId);
        // Sold, loaded away or undone while it was on the mouse.
        if (_home != null && (RoomService.Get(_home.id) != _home || _lifted.Exists(p => !_home.pieces.Contains(p)))) { _fsm.CancelAll(); return; }
        _ui.Hint((_home != null ? "Move the " : "Place the ") + what + " inside " + (_home != null ? "this room" : set ? "a Buyer's Office" : "a room")
                 + (_carryId == RoomRules.RugId ? "" : "  ·  R or scroll turns it") + "  ·  Right-click to stop");
        if (overUI) { DropCursor(); _ui.HideFlag(); if (release) _held = false; return; }

        int turns = _carryId == RoomRules.RugId || _carryId == RoomRules.TableId ? 0 : _turns;
        // Picked up by its desk or visitor's chair: that stays under the mouse.
        int steps = 0;
        if (_home != null && set)
        {
            var off = _liftedFrom - _lifted[0].Cell;
            steps = Mathf.Abs(off.x) + Mathf.Abs(off.y);
        }
        var at = cell - RoomRules.Front(turns) * steps;
        if (RoomRules.IsWallPiece(_carryId) && RoomService.At(at, _map.Level) is { } around && around.pieces.Find(p => RoomRules.IsDoor(p.id)) is { } way)
            turns = Against(around.Rect, way.Cell, _carryId, at, turns, (RoomType)around.type);
        if (_carryId == RoomRules.BayId && _home != null && _home.pieces.Find(p => RoomRules.IsDoor(p.id)) is { } gate)
            turns = OpenSide(_home.Rect, gate.Cell, at, _home.pieces.FindAll(p => !_lifted.Contains(p)));
        var pieces = new List<RoomRecord.Piece> { new(_carryId, at.x, at.y, turns, _home == null || _lifted[0].extra) };
        if (set)
        {
            var desk = at + RoomRules.Front(turns);
            pieces.Add(new RoomRecord.Piece(RoomRules.DeskId, desk.x, desk.y, turns, pieces[0].extra));
            if (_lifted != null && _lifted.Exists(p => p.id == RoomRules.VisitorChairId))
            {
                var across = desk + RoomRules.Front(turns);
                pieces.Add(new RoomRecord.Piece(RoomRules.VisitorChairId, across.x, across.y, (turns + 2) & 3, pieces[0].extra));
            }
        }

        var room = RoomService.At(at, _map.Level);
        string problem = room == null || (_home != null && room != _home) ? (_home != null ? "Stays in its room" : "Goes inside a room")
            : set && _home == null && (RoomType)room.type != RoomType.BuyerOffice ? "Goes in a Buyer's Office"
            : !Fits(room, pieces) ? "Does not fit there" : price > _money.CurrentCapital ? "Not enough money" : null;
        Cursor(_carryId, at, turns, problem == null);
        if (set)
        {
            if (_deskGhost == null) _deskGhost = _preview.CreateGhost(_registry.GetByID(RoomRules.DeskId).prefab);
            Pose(_deskGhost, RoomRules.DeskId, pieces[1].Cell, turns, problem == null, InHand);
        }
        if (_home == null) _ui.Flag(char.ToUpper(what[0]) + what.Substring(1), price, problem, Floor(at));

        // A move ends where the button is let go; a click without a drag picks it up and the next click puts it down.
        bool drop = _held ? release && cell != _liftedFrom : press;
        if (release) _held = false;
        if (!drop) return;
        if (problem != null) { AudioManager.Play("InvalidPlace"); return; }
        _fsm.History.Push(new RoomEditCommand(_map, _finalizer, _money, _registry, room, _lifted, pieces, price));
        AudioManager.Play("ValidPlace");
        if (_home != null) _fsm.BackToMove();
    }

    bool Fits(RoomRecord room, List<RoomRecord.Piece> pieces)
    {
        var door = room.pieces.Find(p => RoomRules.IsDoor(p.id));
        if (door == null) return false;
        var all = new List<(int, Vector2Int, int)>();
        foreach (var p in room.pieces)
            if (!RoomRules.IsStructure(p.id) && (_lifted == null || !_lifted.Contains(p))) all.Add((p.id, p.Cell, p.rot));
        foreach (var p in pieces)
        {
            all.Add((p.id, p.Cell, p.rot));
            // Something that is not the office's own stands there (a vending machine, say).
            if (p.id != RoomRules.RugId)
                foreach (var cell in RoomRules.Cells(p.id, p.Cell, p.rot))
                foreach (var e in Active(cell))
                    if (!IsBase(e.data) && !e.data.canOverlapBufferCells && !(e.instance.GetComponent<BuildingData>() is { } bd && RoomService.PieceOf(bd, out _) != null)) return false;
        }
        return RoomRules.LayoutAllowed(room.Rect, door.Cell, all, (RoomType)room.type);
    }

    void Commit()
    {
        FindBlockers();
        _problem = Problem();
        if (_problem != null)
        {
            // Only the last piece comes back off, so one more click does it once the way is clear.
            UIToast.Show(_problem + ". Click again when that is solved");
            GameCore.Hud.HudFx.Sound("InvalidPlace");
            _placed.RemoveAt(_placed.Count - 1);
            Object.Destroy(_fixed[^1]);
            _fixed.RemoveAt(_fixed.Count - 1);
            return;
        }
        var room = BuildRoomCommand.Plan(_map, _type, _rect, _door, _placed);
        var cmd = new BuildRoomCommand(_map, _finalizer, _money, _registry, room, _ground);
        HideGhosts();
        foreach (var g in _fixed) if (g != null) g.SetActive(false);
        _fsm.History.Push(cmd);
        GameCore.Hud.RecentBuilds.Record(_registry.GetByID(RoomRules.ItemOf(_type)));
        // Round the room, wall by wall, then the furniture.
        var mid = _rect.center - new Vector2(0.5f, 0.5f);
        var order = new List<GameObject>(cmd.Placed);
        float Turn(GameObject g)
        {
            var c = _map.WorldToCell(g.transform.position);
            return RoomRules.IsWall(_rect, c) ? Mathf.Atan2(c.y - mid.y, c.x - mid.x) : 10f;
        }
        var turn = order.ConvertAll(Turn);
        var index = new List<int>();
        for (int i = 0; i < order.Count; i++) index.Add(i);
        index.Sort((a, b) => turn[a] != turn[b] ? turn[a].CompareTo(turn[b]) : a.CompareTo(b));
        RoomDropIn.Play(index.ConvertAll(i => order[i]));
        _fsm.CancelAll();
    }

    // ── ghosts ───────────────────────────────────────────────────────
    Vector3 Floor(Vector2Int c)
    {
        var p = _map.GetCellCenter(c);
        p.y = _newGround.Contains(c) ? SecondFloor.GroundTop : p.y + PlacementFinalizer.GetFloorTopY(_map, c);
        return p;
    }

    void Pose(GameObject g, int id, Vector2Int c, int turns, bool ok, Color good)
    {
        g.transform.SetPositionAndRotation(Floor(c), Quaternion.Euler(0f, turns * 90f, 0f));
        // Once the size is set the walls shrink, so the floor inside is easy to see and click.
        bool low = _stage != Stage.Dragging && RoomRules.IsStructure(id);
        float tall = RoomWallHeight.Full;
        if (RoomRules.IsStructure(id))
        {
            tall = RoomService.WallHeightFor(new RoomRecord { x = _rect.x, y = _rect.y, w = _rect.width, h = _rect.height, level = _map.Level });
            RoomWallHeight.Fit(g, tall);
        }
        g.transform.localScale = new Vector3(1f, low ? 2f / tall : 1f, 1f);
        _preview.ApplyFlatHighlight(g, ok ? good : PreviewController.HighlightRed);
    }

    void HideGhosts()
    {
        foreach (var list in _pool.Values) foreach (var g in list) if (g != null) g.SetActive(false);
        _used.Clear();
        _shellAt.Clear();
        _opened.Clear();
        ShowHidden();
    }

    GameObject Ghost(int id)
    {
        if (!_pool.TryGetValue(id, out var list)) _pool[id] = list = new List<GameObject>();
        _used.TryGetValue(id, out int n);
        if (n == list.Count) list.Add(_preview.CreateGhost(_registry.GetByID(id).prefab));
        _used[id] = n + 1;
        list[n].SetActive(true);
        return list[n];
    }

    // The foundation the room will bring with it.
    void Slab(Vector2Int c, bool ok)
    {
        var g = Ghost(RoomRules.FoundationId);
        var at = _map.GetCellCenter(c);
        at.y = _map.BaseY;
        g.transform.SetPositionAndRotation(at, Quaternion.identity);
        _preview.ApplyFlatHighlight(g, ok ? Settled : PreviewController.HighlightRed);
    }

    void Shell(int id, Vector2Int c, int turns, bool ok)
    {
        var list = new[] { Ghost(id) };
        const int n = 0;
        _shellAt[c] = list[n];
        Pose(list[n], id, c, turns, ok, _stage == Stage.Dragging ? PreviewController.HighlightGreen : RoomRules.IsDoor(id) ? SettledDoor : Settled);
    }

    // The walls as they would be built, plus the floor inside.
    void DrawShell()
    {
        HideGhosts();
        _fill.Clear();
        bool ok = _problem == null;
        for (int x = _rect.xMin; x < _rect.xMax; x++)
            for (int y = _rect.yMin; y < _rect.yMax; y++)
                if (!RoomRules.IsWall(_rect, new Vector2Int(x, y))) _fill.Add(new Vector2Int(x, y));
        bool hasDoor = _stage == Stage.Furniture;
        var room = BuildRoomCommand.Plan(_map, _type, _rect, hasDoor ? _door : new Vector2Int(int.MinValue, 0), System.Array.Empty<RoomRecord.Piece>());
        foreach (var p in room.pieces) Shell(p.id, new Vector2Int(p.x, p.y), p.rot, ok);
        foreach (var c in _ground) Slab(c, ok);
        if (_stage == Stage.Dragging) _indicator.ShowCells(_fill, c => ok); else _indicator.ClearAll();   // a plain floor from here on
    }

    void DropCursor()
    {
        if (_cursor != null) Object.Destroy(_cursor);
        _cursor = null;
        _cursorId = 0;
        if (_deskGhost != null) Object.Destroy(_deskGhost);
        _deskGhost = null;
    }

    void Cursor(int id, Vector2Int cell, int turns, bool ok)
    {
        if (_cursor == null || _cursorId != id)
        {
            DropCursor();
            _cursor = _preview.CreateGhost(_registry.GetByID(id).prefab);
            _cursorId = id;
        }
        Pose(_cursor, id, cell, turns, ok, InHand);
    }
}
