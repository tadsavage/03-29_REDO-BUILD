using System.Collections.Generic;
using GameCore.Build;
using GameCore.Building.Roof;
using GameCore.Economy;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>A skylight on the mouse, new or being moved (2026-12-24). It slides over the roof like a cooling unit; the roof is shown and the walls
/// are raised as long as it is in hand.</summary>
public class SkylightBuildState : PlacementStateBase
{
    readonly PlacementStateMachine _fsm;
    readonly RaycastController _raycast;
    readonly PlacementActions _actions;
    readonly MoneyService _money;
    readonly ObjDataRegistry _registry;

    static readonly Color InHand = new(0.45f, 0.88f, 1f, 0.75f), Wrong = new(1f, 0.25f, 0.2f, 0.7f);
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    Skylight _moving;                                    // null = a new one
    SkylightSize _size;
    RoomBuildUI _ui;
    GameObject _ghost;
    Material _look;
    int _turns;
    float _scrollWait;
    WallVisibilityManager.WallVisibilityMode _wallsBefore;

    public override bool IsPlacementState => true;

    public SkylightBuildState(PlacementActions actions, PlacementStateMachine fsm, RaycastController raycast, MoneyService money, ObjDataRegistry registry)
    {
        _actions = actions; _fsm = fsm; _raycast = raycast; _money = money; _registry = registry;
    }

    public void SetNew(SkylightSize size) { _moving = null; _size = size; }
    public void SetMove(Skylight unit) { _moving = unit; _size = unit.Record.Size; }

    public override void OnEnter()
    {
        base.OnEnter();
        BuildModeOverride.Instance?.Activate();
        _actions.BuildPlacement.Rotate.performed += OnRotate;
        _raycast.EnableRay();
        RoofService.ForceShown = true;
        var walls = WallVisibilityManager.Instance;
        if (walls != null) { _wallsBefore = walls.CurrentMode; walls.SetVisibilityMode(WallVisibilityManager.WallVisibilityMode.Full); }
        _ui = RoomBuildUI.Create();
        if (_moving != null) { _moving.Carried = true; SkylightService.Carry(_moving.Record.id); _turns = _moving.Record.turns; }
        MakeGhost();
    }

    public override void OnExit()
    {
        BuildModeOverride.Instance?.Deactivate();
        _actions.BuildPlacement.Rotate.performed -= OnRotate;
        _raycast.DisableRay();
        RoofService.ForceShown = false;
        var walls = WallVisibilityManager.Instance;
        if (walls != null) walls.SetVisibilityMode(_wallsBefore);
        if (_moving != null) _moving.Carried = false;
        SkylightService.Carry(0);
        _moving = null;
        if (_ghost != null) Object.Destroy(_ghost);
        if (_look != null) Object.Destroy(_look);
        if (_ui != null) Object.Destroy(_ui.gameObject);
        _ghost = null; _ui = null; _look = null;
        base.OnExit();
    }

    void MakeGhost()
    {
        var prefab = Skylight.Prefab(_size);
        if (prefab == null) return;
        _ghost = Object.Instantiate(prefab);
        _ghost.name = "SkylightGhost";
        _look = new Material(Resources.Load<Material>("Materials/Roof/RoofPreview"));
        foreach (var r in _ghost.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = _look; r.gameObject.layer = 2; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        _ghost.SetActive(false);
    }

    void OnRotate(InputAction.CallbackContext _) => _turns = (_turns + 1) & 3;

    public override void Update()
    {
        var mouse = Mouse.current; var cam = Camera.main; var roof = RoofService.Instance;
        if (_ui == null || _ghost == null || mouse == null || cam == null || roof == null || roof.Grid == null) return;
        _raycast.Tick();
        _scrollWait -= Time.unscaledDeltaTime;
        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.1f && _scrollWait <= 0f) { _turns = (_turns + (scroll > 0 ? 1 : 3)) & 3; _scrollWait = 0.2f; }

        string name = SkylightRules.Name(_size), turn = _size == SkylightSize.Large ? ". R turns it" : "";
        _ui.Hint(!SkylightService.AnyRoof ? "A skylight goes in a roof. Put walls round a floor first"
            : _moving != null ? "Put the skylight down on the roof" + turn : $"Click on the roof to place the {name.ToLowerInvariant()}{turn}");

        var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
        bool overUI = _raycast.IsPointerOverUI || UIInputGuard.IsPointerOverUIToolkit();
        if (overUI || !new Plane(Vector3.up, new Vector3(0f, roof.DeckWorldY, 0f)).Raycast(ray, out float d)) { _ghost.SetActive(false); _ui.HideFlag(); return; }

        // The middle of it sits on the mouse.
        var size = SkylightRules.Footprint(_size, 0, 0, _turns).size;
        var p = (ray.GetPoint(d) - roof.Grid.Origin) / roof.Grid.CellSize;
        var rect = new RectInt(Mathf.RoundToInt(p.x - size.x * 0.5f), Mathf.RoundToInt(p.z - size.y * 0.5f), size.x, size.y);

        string problem = SkylightService.Problem(rect, _moving != null ? _moving.Record.id : 0);
        if (problem == null && _moving == null && !_money.CanAfford(SkylightRules.Price(_size))) problem = "Not enough money";

        var (at, turned) = Skylight.Pose(rect, _turns);
        _ghost.transform.SetPositionAndRotation(at, turned);
        _ghost.SetActive(true);
        _look.SetColor(BaseColor, problem == null ? InHand : Wrong);
        if (_moving == null) _ui.Flag(name, SkylightRules.Price(_size), problem, at + Vector3.up * 1.6f);
        else { _ui.HideFlag(); if (problem != null) _ui.Hint(problem); }

        if (_moving == null) { if (mouse.leftButton.wasPressedThisFrame) Place(rect, problem); return; }

        // Moving is press, drag, release; a plain click keeps it in hand until the next one.
        if (!mouse.leftButton.wasReleasedThisFrame) return;
        var r0 = _moving.Record;
        if (r0.x == rect.x && r0.y == rect.y && r0.turns == _turns) return;
        if (problem != null) { AudioManager.Play("InvalidPlace"); return; }
        _fsm.History.Push(new MoveSkylightCommand(_money, r0, rect.x, rect.y, _turns));
        AudioManager.Play("ValidPlace");
        _fsm.BackToMove();
    }

    void Place(RectInt rect, string problem)
    {
        if (problem != null) { AudioManager.Play("InvalidPlace"); return; }
        var unit = SkylightService.NewRecord(_size, rect, _turns);
        _fsm.History.Push(new PlaceSkylightCommand(_money, unit));
        AudioManager.Play("ValidPlace");
        GameCore.Hud.RecentBuilds.Record(_registry.GetByID(SkylightRules.ItemId(_size)));
        var view = SkylightService.ViewOf(unit.id);
        if (view != null) RoomDropIn.Play(new List<GameObject> { view.gameObject });
    }
}
