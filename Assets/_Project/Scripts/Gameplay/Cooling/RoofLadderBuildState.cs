using GameCore.Build;
using GameCore.Building.Roof;
using GameCore.Economy;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>A roof ladder on the mouse, new or being moved (2026-12-25): point at an outside wall and it finds the ground and the roof by itself.</summary>
public class RoofLadderBuildState : PlacementStateBase
{
    readonly PlacementStateMachine _fsm; readonly RaycastController _raycast; readonly MoneyService _money; readonly ObjDataRegistry _registry;
    static readonly Color InHand = new(0.45f, 0.88f, 1f, 0.75f), Wrong = new(1f, 0.25f, 0.2f, 0.7f);
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    RoofLadder _moving;
    RoomBuildUI _ui; GameObject _ghost; Material _look;
    WallVisibilityManager.WallVisibilityMode _wallsBefore;

    public override bool IsPlacementState => true;
    public RoofLadderBuildState(PlacementActions actions, PlacementStateMachine fsm, RaycastController raycast, MoneyService money, ObjDataRegistry registry) { _fsm = fsm; _raycast = raycast; _money = money; _registry = registry; }
    public void Set(RoofLadder move) => _moving = move;

    public override void OnEnter()
    {
        base.OnEnter();
        BuildModeOverride.Instance?.Activate();
        _raycast.EnableRay();
        var walls = WallVisibilityManager.Instance;
        if (walls != null) { _wallsBefore = walls.CurrentMode; walls.SetVisibilityMode(WallVisibilityManager.WallVisibilityMode.Full); }
        _ui = RoomBuildUI.Create();
        if (_moving != null) _moving.Carried = true;
        if (RoofLadder.Prefab == null) return;
        _ghost = Object.Instantiate(RoofLadder.Prefab); _ghost.name = "LadderGhost"; CoolingUnit.NotFloor(_ghost);
        _look = new Material(Resources.Load<Material>("Materials/Roof/RoofPreview"));
        foreach (var r in _ghost.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = _look; r.gameObject.layer = 2; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        _ghost.SetActive(false);
    }

    public override void OnExit()
    {
        BuildModeOverride.Instance?.Deactivate();
        _raycast.DisableRay();
        var walls = WallVisibilityManager.Instance;
        if (walls != null) walls.SetVisibilityMode(_wallsBefore);
        if (_moving != null) _moving.Carried = false;
        _moving = null;
        if (_ghost != null) Object.Destroy(_ghost);
        if (_look != null) Object.Destroy(_look);
        if (_ui != null) Object.Destroy(_ui.gameObject);
        _ghost = null; _ui = null; _look = null;
        base.OnExit();
    }

    public override void Update()
    {
        var mouse = Mouse.current; var cam = Camera.main; var roof = RoofService.Instance;
        if (_ui == null || _ghost == null || mouse == null || cam == null || roof == null || roof.Grid == null) return;
        _raycast.Tick();
        _ui.Hint(_moving != null ? "Put the ladder down on an outside wall" : "Click on an outside wall. The ladder goes from the ground to the roof");
        bool overUI = _raycast.IsPointerOverUI || UIInputGuard.IsPointerOverUIToolkit();
        if (overUI || !RoofLadders.Aim(cam.ScreenPointToRay(mouse.position.ReadValue()), _moving != null ? _moving.Record.id : 0, out var wall, out int side, out string problem))
        { _ghost.SetActive(false); _ui.HideFlag(); return; }
        if (problem == null && _moving == null && !_money.CanAfford(CoolingRules.LadderPrice)) problem = "Not enough money";

        var (at, turned, scale) = RoofLadders.Pose(wall, side);
        _ghost.transform.SetPositionAndRotation(at, turned); _ghost.transform.localScale = new Vector3(1f, scale, 1f);
        _ghost.SetActive(true);
        _look.SetColor(BaseColor, problem == null ? InHand : Wrong);
        if (_moving == null) _ui.Flag("Roof Ladder", CoolingRules.LadderPrice, problem, at + Vector3.up * 5f);
        else { _ui.HideFlag(); if (problem != null) _ui.Hint(problem); }

        if (_moving == null)
        {
            if (!mouse.leftButton.wasPressedThisFrame) return;
            if (problem != null) { AudioManager.Play("InvalidPlace"); return; }
            var l = RoofLadders.New(wall, side);
            _fsm.History.Push(new PlaceLadderCommand(_money, l));
            AudioManager.Play("ValidPlace");
            GameCore.Hud.RecentBuilds.Record(_registry.GetByID(CoolingRules.LadderId));
            if (RoofLadders.ViewOf(l.id) is { } view) RoomDropIn.Play(new() { view.gameObject });
            return;
        }
        if (!mouse.leftButton.wasReleasedThisFrame) return;
        var r0 = _moving.Record;
        if (r0.x == wall.x && r0.y == wall.y && r0.side == side) return;
        if (problem != null) { AudioManager.Play("InvalidPlace"); return; }
        _fsm.History.Push(new MoveLadderCommand(r0, wall, side));
        AudioManager.Play("ValidPlace");
        _fsm.BackToMove();
    }
}
