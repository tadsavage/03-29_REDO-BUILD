using GameCore.Build;
using GameCore.Economy;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameCore.Building.Roof
{
    /// <summary>Buying, moving and selling a skylight, each with undo.</summary>
    public class PlaceSkylightCommand : ICommand
    {
        readonly MoneyService _money;
        SkylightRecord _rec;
        public PlaceSkylightCommand(MoneyService money, SkylightRecord rec) { _money = money; _rec = rec; }

        public void Execute()
        {
            if (Skylights.Problem(Skylights.Footprint(_rec)) != null) return;   // redo after the building changed
            Skylights.Add(_rec);
            _money.Deduct(Skylights.Price, Skylights.MoneyLine);
        }

        public void Undo()
        {
            if (Skylights.Get(_rec.id) is not { } s) return;
            _rec = s;
            Skylights.Remove(s);
            _money.Refund(Skylights.Price, Skylights.MoneyLine);
        }

        public void Redo() => Execute();
    }

    public class SellSkylightCommand : ICommand
    {
        readonly MoneyService _money;
        readonly int _id;
        SkylightRecord _sold;
        int _paid;
        public SellSkylightCommand(MoneyService money, SkylightRecord rec) { _money = money; _id = rec.id; }

        public void Execute()
        {
            _sold = Skylights.Get(_id);
            if (_sold == null) return;
            _paid = Skylights.SellValue(_money);
            Skylights.Remove(_sold);
            if (_paid > 0) _money.Refund(_paid, Skylights.MoneyLine);
        }

        public void Undo()
        {
            if (_sold == null || Skylights.Get(_id) != null || Skylights.Problem(Skylights.Footprint(_sold)) != null) return;
            Skylights.Add(_sold);
            if (_paid > 0) _money.Deduct(_paid, Skylights.MoneyLine);
        }

        public void Redo() => Execute();
    }

    public class MoveSkylightCommand : ICommand
    {
        readonly int _id, _x, _y, _turns;
        int _oldX, _oldY, _oldTurns;
        bool _done;
        public MoveSkylightCommand(SkylightRecord rec, int x, int y, int turns) { _id = rec.id; _x = x; _y = y; _turns = turns; }

        public void Execute()
        {
            var s = Skylights.Get(_id);
            _done = s != null;
            if (!_done) return;
            (_oldX, _oldY, _oldTurns) = (s.x, s.y, s.turns);
            _done = Put(s, _x, _y, _turns);
        }

        public void Undo() { if (_done && Skylights.Get(_id) is { } s) Put(s, _oldX, _oldY, _oldTurns); }
        public void Redo() => Execute();

        static bool Put(SkylightRecord s, int x, int y, int turns)
        {
            if (Skylights.Problem(Skylights.Footprint(x, y), s.id) != null) return false;
            (s.x, s.y, s.turns) = (x, y, turns & 3);
            Skylights.Moved();
            return true;
        }
    }

    /// <summary>A skylight on the mouse, new or being moved. It slides over the roof; the roof is shown and the walls raised while it is in hand.</summary>
    public class SkylightBuildState : PlacementStateBase
    {
        readonly PlacementStateMachine _fsm;
        readonly RaycastController _raycast;
        readonly PlacementActions _actions;
        readonly MoneyService _money;
        readonly ObjDataRegistry _registry;

        static readonly Color InHand = new(0.45f, 0.88f, 1f, 0.75f), Wrong = new(1f, 0.25f, 0.2f, 0.7f);
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        Skylight _moving;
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

        public void Set(Skylight moving) => _moving = moving;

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
            if (_moving != null) { _moving.Carried = true; _turns = _moving.Record.turns; }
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
            _moving = null;
            if (_ghost != null) Object.Destroy(_ghost);
            if (_look != null) Object.Destroy(_look);
            if (_ui != null) Object.Destroy(_ui.gameObject);
            _ghost = null; _ui = null; _look = null;
            base.OnExit();
        }

        // The glass, and a flat patch that shows where the light will land.
        void MakeGhost()
        {
            if (Skylight.Prefab == null) return;
            _ghost = new GameObject("SkylightGhost");
            CoolingUnit.NotFloor(_ghost);
            Object.Instantiate(Skylight.Prefab, _ghost.transform).name = "Glass";
            var mark = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(mark.GetComponent<Collider>());
            mark.name = "Mark";
            mark.transform.SetParent(_ghost.transform, false);
            mark.transform.localScale = new Vector3(Skylights.OpenWide, 0.04f, Skylights.OpenDeep);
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

            _ui.Hint(_moving != null ? "Put the skylight down on the roof. R turns it" : "Click on the roof to place the skylight. R turns it");

            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            bool overUI = _raycast.IsPointerOverUI || UIInputGuard.IsPointerOverUIToolkit();
            if (overUI || !new Plane(Vector3.up, new Vector3(0f, roof.DeckWorldY, 0f)).Raycast(ray, out float d)) { _ghost.SetActive(false); _ui.HideFlag(); return; }

            var p = (ray.GetPoint(d) - roof.Grid.Origin) / roof.Grid.CellSize;
            var rect = Skylights.Footprint(Mathf.RoundToInt(p.x - Skylights.Length * 0.5f), Mathf.RoundToInt(p.z - Skylights.Depth * 0.5f));

            string problem = Skylights.Problem(rect, _moving != null ? _moving.Record.id : 0);
            if (problem == null && _moving == null && !_money.CanAfford(Skylights.Price)) problem = "Not enough money";

            var at = Skylights.Top(rect);
            var turned = Quaternion.Euler(0f, _turns * 90f, 0f);
            _ghost.SetActive(true);
            _ghost.transform.SetPositionAndRotation(at, turned);
            // The patch is shown on the roof, straight above where the light will fall.
            var lands = Skylights.Landing(rect);
            _ghost.transform.Find("Mark").position = new Vector3(lands.x, at.y + 0.08f, lands.z);
            _look.SetColor(BaseColor, problem == null ? InHand : Wrong);
            if (_moving == null) _ui.Flag("Skylight", Skylights.Price, problem, at + Vector3.up * 2f);
            else { _ui.HideFlag(); if (problem != null) _ui.Hint(problem); }

            if (_moving == null)
            {
                if (!mouse.leftButton.wasPressedThisFrame) return;
                if (problem != null) { AudioManager.Play("InvalidPlace"); return; }
                var rec = Skylights.NewRecord(rect, _turns);
                _fsm.History.Push(new PlaceSkylightCommand(_money, rec));
                AudioManager.Play("ValidPlace");
                GameCore.Hud.RecentBuilds.Record(_registry.GetByID(Skylights.ItemId));
                return;
            }

            // Moving is press, drag, release; a plain click keeps it in hand until the next one.
            if (!mouse.leftButton.wasReleasedThisFrame) return;
            var r0 = _moving.Record;
            if (r0.x == rect.x && r0.y == rect.y && r0.turns == _turns) return;
            if (problem != null) { AudioManager.Play("InvalidPlace"); return; }
            _fsm.History.Push(new MoveSkylightCommand(r0, rect.x, rect.y, _turns));
            AudioManager.Play("ValidPlace");
            _fsm.BackToMove();
        }
    }
}
