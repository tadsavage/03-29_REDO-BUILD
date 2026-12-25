using GameCore.Build;
using GameCore.Economy;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Placing a stair: it follows the mouse, R turns it, and two marks at the top show where people step off (green on deck).</summary>
public class StairBuildState : PlacementStateBase
{
    readonly PlacementStateMachine _fsm;
    readonly RaycastController _raycast;
    readonly CellIndicatorController _indicator;
    readonly PreviewController _preview;
    readonly PlacementActions _actions;
    readonly MoneyService _money;
    readonly ObjDataRegistry _registry;
    readonly GameObject[] _marks = new GameObject[2];
    RoomBuildUI _ui;
    GameObject _ghost;
    ObjDataSO _data;
    int _turns, _lookedTurns;
    Vector2Int _lookedAt;
    float _lookAgain;
    bool _inUse;

    public override bool IsPlacementState => true;

    public StairBuildState(PlacementStateMachine fsm, RaycastController raycast, CellIndicatorController indicator, PreviewController preview,
        PlacementActions actions, MoneyService money, ObjDataRegistry registry)
    {
        _fsm = fsm; _raycast = raycast; _indicator = indicator; _preview = preview; _actions = actions; _money = money; _registry = registry;
    }

    public void Pick(ObjDataSO data) => _data = data;

    public override void OnEnter()
    {
        base.OnEnter();
        BuildModeOverride.Instance?.Activate();
        _actions.BuildPlacement.Rotate.performed += OnRotate;
        _indicator.UseBuildMode();
        _raycast.EnableRay();
        _ui = RoomBuildUI.Create();
        _ghost = _preview.CreateGhost(_data.prefab);
        for (int i = 0; i < _marks.Length; i++)
        {
            _marks[i] = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(_marks[i].GetComponent<Collider>());
            _marks[i].GetComponent<Renderer>().sharedMaterial = _preview.GhostMaterial;
            _marks[i].transform.localScale = Vector3.one * (SceneLookup.Grid.CellSize * 0.9f);
        }
        FloorView.Peek = true;
    }

    public override void OnExit()
    {
        BuildModeOverride.Instance?.Deactivate();
        _actions.BuildPlacement.Rotate.performed -= OnRotate;
        _raycast.DisableRay();
        _indicator.ClearAll();
        if (_ghost != null) Object.Destroy(_ghost);
        foreach (var m in _marks) if (m != null) Object.Destroy(m);
        if (_ui != null) Object.Destroy(_ui.gameObject);
        _ui = null;
        FloorView.Peek = false;
        base.OnExit();
    }

    void OnRotate(InputAction.CallbackContext _) => _turns = (_turns + 1) & 3;

    public override void Update()
    {
        if (_ui == null || Mouse.current == null) return;
        _raycast.Tick();
        _ui.Hint(SecondFloor.Exists ? "R to turn  ·  The marks at the top must touch the second floor  ·  Right-click to cancel" : "Draw a second floor first, then its stair");
        bool over = _raycast.HasHit && !_raycast.IsPointerOverUI;
        _ghost.SetActive(over);
        foreach (var m in _marks) m.SetActive(over);
        _indicator.ClearAll();
        if (!over) { _ui.HideFlag(); return; }

        var root = _raycast.HitCell;
        var grid = SceneLookup.Grid;
        string problem = SecondFloor.StairProblem(_data.id, root, _turns);
        if (_lookedAt != root || _lookedTurns != _turns || Time.unscaledTime > _lookAgain || Mouse.current.leftButton.wasPressedThisFrame)
        {
            _lookedAt = root; _lookedTurns = _turns; _lookAgain = Time.unscaledTime + 0.5f;
            _inUse = SecondFloor.InUse(SecondFloorRules.StairSquares(_data.id, root, _turns));
        }
        if (problem == null && _inUse) problem = "Something is in the way";
        if (problem == null && _money.CurrentCapital < _data.cost) problem = "Not enough money";

        var at = grid.GetCellCenter(root);
        at.y = SecondFloor.GroundTop;
        _ghost.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, _turns * 90f, 0f));
        _preview.ApplyFlatHighlight(_ghost, problem == null ? PreviewController.HighlightGreen : PreviewController.HighlightRed);
        var exits = SecondFloorRules.StairExits(_data.id, root, _turns);
        for (int i = 0; i < _marks.Length; i++)
        {
            var p = grid.GetCellCenter(exits[i]);
            p.y = SecondFloor.Top + 0.04f;
            _marks[i].transform.SetPositionAndRotation(p, Quaternion.Euler(90f, 0f, 0f));
            _preview.ApplyFlatHighlight(_marks[i], SecondFloor.Deck.Contains(exits[i]) ? PreviewController.HighlightGreen : PreviewController.HighlightRed);
        }
        at.y = SecondFloor.Top + 1.4f;
        _ui.Flag(_data.objName, _data.cost, problem, at);

        if (!Mouse.current.leftButton.wasPressedThisFrame) return;
        if (problem != null) { AudioManager.Play("InvalidPlace"); UIToast.Show(problem); return; }
        _fsm.History.Push(new StairCommand(_money, _registry, _data.id, root, _turns));
        GameCore.Hud.RecentBuilds.Record(_data);
        AudioManager.Play("ValidPlace");
    }
}
