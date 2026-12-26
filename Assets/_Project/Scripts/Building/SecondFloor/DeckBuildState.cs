using System.Collections.Generic;
using GameCore.Build;
using GameCore.Economy;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Drawing the second floor: press, drag and release a rectangle over the ground floor. Good squares are blue, the others red and
/// not paid for. The tool stays in hand for the next piece; putting it down shows the second floor.</summary>
public class DeckBuildState : PlacementStateBase
{
    readonly PlacementStateMachine _fsm;
    readonly RaycastController _raycast;
    readonly CellIndicatorController _indicator;
    readonly MoneyService _money;
    readonly ObjDataRegistry _registry;
    readonly List<Vector2Int> _cells = new(), _good = new();
    readonly HashSet<Vector2Int> _goodSet = new();
    RoomBuildUI _ui;
    Vector2Int _start, _end;
    string _why;
    bool _dragging, _bought;

    public override bool IsPlacementState => true;

    public DeckBuildState(PlacementStateMachine fsm, RaycastController raycast, CellIndicatorController indicator, MoneyService money, ObjDataRegistry registry)
    {
        _fsm = fsm; _raycast = raycast; _indicator = indicator; _money = money; _registry = registry;
    }

    public override void OnEnter()
    {
        base.OnEnter();
        BuildModeOverride.Instance?.Activate();
        _indicator.UseBuildMode();
        _raycast.EnableRay();
        _ui = RoomBuildUI.Create();
        _dragging = _bought = false;
        FloorView.Peek = true;
    }

    public override void OnExit()
    {
        BuildModeOverride.Instance?.Deactivate();
        _raycast.DisableRay();
        _indicator.ClearAll();
        if (_ui != null) Object.Destroy(_ui.gameObject);
        _ui = null;
        FloorView.Peek = false;
        // Not after build mode was closed with the deck still in hand: leaving build means the ground floor.
        if (_bought && BuildMenuUI.Instance != null && BuildMenuUI.Instance.IsBuildOpen) FloorView.ShowSoon(1);
        base.OnExit();
    }

    public override void Update()
    {
        if (_ui == null || Mouse.current == null) return;
        _raycast.Tick();
        bool overUI = _raycast.IsPointerOverUI || !_raycast.HasHit;
        var cell = _raycast.HitCell;

        if (!_dragging)
        {
            _ui.Hint("Press on one corner and drag to draw the second floor");
            _ui.HideFlag();
            _indicator.ClearAll();
            if (overUI) return;
            _indicator.ShowCell(cell, SecondFloor.DeckProblem(cell) == null);
            if (!Mouse.current.leftButton.wasPressedThisFrame) return;
            _dragging = true;
            _start = _end = cell;
            Measure();
            GameCore.Hud.HudFx.Sound("UIClick");
        }

        _ui.Hint("Let go to buy the blue squares  ·  Right-click to cancel");
        if (!overUI && cell != _end && Mathf.Abs(cell.x - _start.x) < 60 && Mathf.Abs(cell.y - _start.y) < 60) { _end = cell; Measure(); }
        int price = _good.Count * SecondFloorRules.DeckPrice;
        string problem = _good.Count == 0 ? _why : price > _money.CurrentCapital ? "Not enough money" : null;
        var at = SceneLookup.Grid.GetCellCenter(_end);
        at.y = SecondFloor.GroundTop;
        _ui.Flag("2nd floor, " + _good.Count + (_good.Count == 1 ? " square" : " squares"), price, problem, at);

        if (!Mouse.current.leftButton.wasReleasedThisFrame) return;
        _dragging = false;
        if (problem != null) { AudioManager.Play("InvalidPlace"); UIToast.Show(problem); return; }
        _fsm.History.Push(new DeckCommand(_money, _registry, new List<Vector2Int>(_good)));
        GameCore.Hud.RecentBuilds.Record(_registry.GetByID(SecondFloorRules.DeckId));
        AudioManager.Play("ValidPlace");
        _bought = true;
    }

    void Measure()
    {
        _cells.Clear(); _good.Clear(); _goodSet.Clear();
        _why = "Already there";
        for (int x = Mathf.Min(_start.x, _end.x); x <= Mathf.Max(_start.x, _end.x); x++)
            for (int y = Mathf.Min(_start.y, _end.y); y <= Mathf.Max(_start.y, _end.y); y++)
            {
                var c = new Vector2Int(x, y);
                var why = SecondFloor.DeckProblem(c);
                _cells.Add(c);
                if (why == null) { _good.Add(c); _goodSet.Add(c); }
                else if (why != "Already there") _why = why;
            }
        _indicator.ShowCells(_cells, c => _goodSet.Contains(c));
    }
}
