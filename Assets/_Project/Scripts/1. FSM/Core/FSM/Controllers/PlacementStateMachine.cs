using GameCore.Build;
using GameCore.Economy;
using GameCore.Inventory;
using GameCore.Services;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Central state machine controlling all placement-related states:
/// - IdleState (hover + inspect)
/// - RaycastPlacementState (grid hover only)
/// - BuildState (placing new objects)
/// - MoveState (moving existing objects)
/// - DeleteState (deleting objects)
///
/// IMPORTANT:
/// Only IdleState is allowed to drive the hover popup.
/// All other states force-hide it.
/// </summary>
public class PlacementStateMachine : MonoBehaviour
{
    // ---------------------------------------------------------
    // STATE FIELDS
    // ---------------------------------------------------------
    private IPlacementState _currentState;

    // Right-click cancel: a quick click cancels, a right-drag (camera orbit) does not.
    private const float RmbClickMaxSeconds = 0.3f;
    private const float RmbClickMaxMove = 6f;   // pixels
    private float _rmbDownAt = -10f;
    private Vector2 _rmbDownPos;
    private bool _rmbDragged;

    private IdleState _idleState;
    private RaycastPlacementState _raycastState;
    private BuildState _buildState;
    private DeleteState _deleteState;
    private MoveState _moveState;
    private DeckBuildState _deckState;
    private StairBuildState _stairState;
    private Tools _ground, _upper;

    /// <summary>Each floor has its own set of tools, bound to its own grid.</summary>
    private class Tools
    {
        public PlacementGrid grid;
        public RaycastPlacementState look;
        public BuildState build;
        public DeleteState delete;
        public MoveState move;
        public RoomBuildState room;
    }

    private readonly Stack<IPlacementState> _stateStack = new();

    public IPlacementState CurrentState => _currentState;

    // Shared with BuildService — both must reference the SAME CommandHistory instance,
    // otherwise BuildService.Undo()/Redo() operate on an empty stack nothing ever pushes to.
    public CommandHistory History { get; private set; }
    public System.Action OnHistoryChanged;

    // ---------------------------------------------------------
    // CORE SYSTEM REFERENCES
    // ---------------------------------------------------------
    private PlacementActions _actions;

    private PreviewController _preview;
    private CellIndicatorController _indicator;
    private RaycastController _raycast;
    // Reusable buffer for the hover-tooltip's supplementary multi-hit raycast (avoids a
    // per-frame array allocation from RaycastAll while hovering).
    private readonly RaycastHit[] _hoverHitsBuffer = new RaycastHit[128];
    private BuildMenuUI _buildMenuUI;
    private TopBarUI _topBar;

    // Hover popup (assigned by UIBootstrapper)
    private WorldHoverPopupUI _hoverUI;

    // Injected externally
    public GameContext Context { get; private set; }

    [SerializeField] private PreviewCostUI _costUI;
    
    [Header("Destruction Settings")]
    [SerializeField] private float destructionDuration = 1.0f;
    [SerializeField] private float destructionSinkAmount = 1.5f;
    [SerializeField] private float destructionVibrationAmount = 0.05f;
    [SerializeField] private float destructionVibrationSpeed = 50.0f;

    private RoomBuildState _roomState;
    private CoolingBuildState _coolingState;
    private RoofLadderBuildState _ladderState;
    private GameCore.Building.Roof.SkylightBuildState _skylightState;

    public int DebugStackDepth => _stateStack.Count;

    private int _cancelFrame = -1;
    /// <summary>A tool or item is in hand, or was dropped this very frame: Escape is about that, not about the pause menu.</summary>
    public bool OwnsEscape => _currentState != _idleState || _cancelFrame == Time.frameCount;

    /// <summary>Placing something new, or moving something: goes on without the build menu.</summary>
    /// <summary>Anything but plain looking around: an item, Move, Delete, an office being drawn.</summary>
    public bool HasToolInHand => _currentState != null && !(_currentState is IdleState) && !(_currentState is RaycastPlacementState);
    private bool IsPlacing => _currentState is BuildState || _currentState is MoveState;

    /// <summary>The build menu is closed with Escape: Delete and the like are put away, an item in hand stays.</summary>
    public void BuildMenuClosed() { if (!IsPlacing) CancelAll(); }

    // ---------------------------------------------------------
    // INITIALIZATION
    // ---------------------------------------------------------
    private void Awake()
    {
        _actions = new PlacementActions();
    }

    public void Initialize(GameContext context)
    {
        Context = context;

        // Adopt BuildService's CommandHistory so undo/redo state stays unified — BuildService
        // is registered by GameContext.Awake() before this runs. Fallback to a fresh instance
        // if it's somehow missing, so the FSM never ends up with a null History.
        History = ServiceLocator.TryGet<BuildService>(out var buildService) && buildService != null
            ? buildService.CommandHistory
            : new CommandHistory();
    }

    /// <summary>
    /// Called by UIBootstrapper to inject the hover popup reference.
    /// </summary>
    public void SetHoverUI(WorldHoverPopupUI ui)
    {
        _hoverUI = ui;
    }

    private void Start()
    {
        // Find shared systems
        _raycast = FindAnyObjectByType<RaycastController>();
        _indicator = FindAnyObjectByType<CellIndicatorController>();
        _preview = FindAnyObjectByType<PreviewController>();
        _buildMenuUI = FindAnyObjectByType<BuildMenuUI>();
        _topBar = FindAnyObjectByType<TopBarUI>();

        if (_raycast != null) _raycast.EnableRay();

        // ---------------------------------------------------------
        // SAFETY: Fallback initialization if Context wasn't set yet
        // ---------------------------------------------------------
        if (Context == null)
        {
            var ctx = FindAnyObjectByType<GameContext>();
            if (ctx != null) Initialize(ctx);
        }

        if (Context == null)
        {
            Debug.LogError("[PlacementStateMachine] FSM failed to find GameContext! Many states will fail.");
            return;
        }

        // Construct states
        _idleState = new IdleState();
        Take(_ground = MakeTools(0));

        // Start in Idle
        _currentState = _idleState;
        if (_currentState != null) _currentState.OnEnter();

        // Wire UI events to state transitions
        if (_buildMenuUI != null)
        {
            _buildMenuUI.OnBuildItemClicked += (data) =>
            {
                // Offices and the break room are drawn by dragging, not placed as one box.
                if (data != null && RoomRules.TypeOfItem(data.id) is { } room) EnterRoom(room);
                else if (data != null && RoomRules.ExtraPrice(data.id) > 0) EnterRoomExtra(data.id);
                else if (data != null && data.id == CoolingRules.ItemId) { FloorView.Set(0); EnterCooling(null); }
                else if (data != null && data.id == CoolingRules.LadderId) { FloorView.Set(0); EnterLadder(null); }
                else if (data != null && data.id == GameCore.Building.Roof.Skylights.ItemId) { FloorView.Set(0); EnterSkylight(null); }
                else if (data != null && data.id == SecondFloorRules.DeckId) EnterDeck();
                else if (data != null && SecondFloorRules.IsStair(data.id)) EnterStair(data);
                else EnterBuild(data);
            };
            _buildMenuUI.OnDeleteClicked += () => EnterDelete();
            _buildMenuUI.OnMoveClicked += () => EnterMove();
            _buildMenuUI.OnUndoClicked += () => Undo();
            _buildMenuUI.OnRedoClicked += () => Redo();
            _buildMenuUI.OnCancelClicked += () => ReturnToPrevious();
            // Rotation is handled via input actions (R key), not UI button
        }
    }

    private Tools MakeTools(int level)
    {
        var grid = SceneLookup.On(level);
        var validator = SceneLookup.Validator(level);
        var finalizer = SceneLookup.Finalizer(level);
        var money = Context.MoneyService;
        return new Tools
        {
            grid = grid,
            look = new RaycastPlacementState(_raycast, _indicator, grid),
            build = new BuildState(_actions, _preview, validator, finalizer, grid, this, _raycast, _indicator, money, _costUI, _buildMenuUI),
            delete = new DeleteState(_raycast, grid, finalizer, this, _indicator, _actions, money,
                destructionDuration, destructionSinkAmount, destructionVibrationAmount, destructionVibrationSpeed),
            move = new MoveState(_actions, _preview, validator, finalizer, grid, this, _raycast, _indicator, money),
        };
    }

    private void Take(Tools t)
    {
        _raycastState = t.look; _buildState = t.build; _deleteState = t.delete; _moveState = t.move; _roomState = t.room;
    }

    // ---------------------------------------------------------
    // UPDATE LOOP
    // ---------------------------------------------------------
    // TEMP-PROFILE (2026-10-23)
    private static readonly Unity.Profiling.ProfilerMarker _mPs1 = new("PSM.StateTick");
    private static readonly Unity.Profiling.ProfilerMarker _mPs2 = new("PSM.HandleIdleHover");
    private static readonly Unity.Profiling.ProfilerMarker _mPs3 = new("PSM.IsHoveringClickable");

    private void Update()
    {
        // -----------------------------------------------------
        // STATE TICK
        // -----------------------------------------------------
        using (_mPs1.Auto()) _currentState?.Tick();

        // -----------------------------------------------------
        // IDLE HOVER LOGIC
        // -----------------------------------------------------
        if (_currentState == _idleState)
        {
            if (_raycast != null && _hoverUI != null)
            {
                // We don't call raycast.Tick() again here because IdleState already did it.
                using (_mPs2.Auto()) HandleIdleHover(tickRaycast: false);

                // Select cursor whenever the thing under the mouse right now is something a click
                // (or Shift+click, for lights) actually does something to — per Tad's explicit call,
                // reusing this same hover raycast rather than adding a second one. Mirrors exactly
                // the components/gates the click handlers below (and EmployeeClickHandler,
                // MHEOperatorSlot in their own Update()s) already check.
                //
                // Skipped entirely (not just told "false") whenever the pointer is over UI: this runs
                // every single frame, while GlobalButtonUX's hover-cursor only fires ONCE on the
                // MouseOverEvent that enters a button. Calling SetHoveringInteractable(false) here
                // unconditionally clobbered that "true" back off the very next frame — the select
                // cursor would flash on for an instant over a button and immediately vanish. Over UI,
                // this system has nothing useful to say either way, so it just stays out of it.
                if (!_raycast.IsPointerOverUI)
                    using (_mPs3.Auto()) CustomCursorService.SetHoveringInteractable(IsHoveringClickableWorldObject());

                // Ctrl + Left Click on a pallet opens PalletBuilder UI. Shift+Click is reserved for
                // Slot Assignment — this used to be bound to Shift and directly duplicated
                // PalletBuilder.OnMouseDown's own click handling (which is Ctrl-gated), so the two
                // disagreed about which modifier opened the panel. This IS the actual reason
                // Shift+Click kept opening Pallet Builder even after OnMouseDown was fixed.
                bool _ctrlHeld = Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.rightCtrlKey.isPressed;
                if (WorldClickPick.LeftClick && _ctrlHeld && !_raycast.IsPointerOverUI)
                {
                    if (_raycast.HitObject != null)
                    {
                        var pb = _raycast.HitObject.GetComponentInParent<PalletBuilder>();
                        if (pb != null)
                        {
                            _hoverUI.HideImmediate();
                            pb.ToggleUI();
                        }
                    }
                }

                // Shift + Left Click: toggle lights OR open Rack Setup on racks
                bool _shiftHeld = Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed;
                if (WorldClickPick.LeftClick && _shiftHeld && !_raycast.IsPointerOverUI)
                {
                    if (_raycast.HitObject != null)
                    {
                        // Check if it's a light fixture — toggle all lights to match the clicked light's new state
                        var light = _raycast.HitObject.GetComponentInParent<Light>();
                        if (light != null)
                        {
                            bool newState = !light.enabled;
                            var allLights = FindObjectsByType<Light_Adjustments>();
                            foreach (var lightAdj in allLights)
                            {
                                lightAdj.SetState(newState);
                            }
                            _hoverUI.HideImmediate();
                            return;
                        }

                        // Otherwise, check if it's a live rack — open Rack Setup in edit mode (same as double-click)
                        var rackPo = _raycast.HitObject.GetComponentInParent<PlacedObject>();
                        if (rackPo != null && rackPo.isRackLive && rackPo.data != null
                            && rackPo.data.category == "Racking" && rackPo.rackAisle >= 0)
                        {
                            var rackSetup = FindAnyObjectByType<RackSetupUI>(FindObjectsInactive.Include);
                            if (rackSetup != null && !rackSetup.IsOpen)
                            {
                                _hoverUI.HideImmediate();
                                rackSetup.OpenForEdit(rackPo.rackAisle);
                                AudioManager.Play("ValidPlace");
                            }
                        }
                    }
                }
            }
        }
        else if (_raycast == null || !_raycast.IsPointerOverUI)
        {
            // Not idle (Build/Move/Delete/etc.) -- nothing here reads as a click-to-select target the
            // same way, so don't leave the select cursor stuck on from whatever was last hovered. Same
            // "stay out of it over UI" guard as the idle branch above -- this also runs every frame.
            CustomCursorService.SetHoveringInteractable(false);
        }
        // Removed forced hide here as it conflicts with states that want to show hover info (like Delete/Move)


        // -----------------------------------------------------
        // KEYBOARD SHORTCUTS — suppressed while a modal owns input
        // -----------------------------------------------------
        // A text-entry modal (Save/Load, Rack Setup, Lane Setup) has the keyboard. Undo/Redo, Esc and
        // Tab must not fire underneath it — typing a save name containing Z or Y would otherwise
        // rewrite the build history behind the dialog. Mouse-driven state ticking above is unaffected.
        if (UIModalGuard.IsCapturing) return;

        // -----------------------------------------------------
        // UNDO / REDO (Global Shortcuts)
        // -----------------------------------------------------
        if (Keyboard.current.ctrlKey.isPressed)
        {
            if (Keyboard.current.zKey.wasPressedThisFrame)
            {
                Undo();
            }
            else if (Keyboard.current.yKey.wasPressedThisFrame)
            {
                Redo();
            }
        }

        // -----------------------------------------------------
        // UNIVERSAL CANCEL (ESC or a quick RMB click)
        // -----------------------------------------------------
        // Holding RMB and dragging turns the camera (FreeLookCamera), so the cancel must not fire on the press:
        // only a short click (released quickly, mouse barely moved) cancels; a drag keeps the item (Mr Savage, 2026-12-17).
        bool rmbClick = false;
        var rmbMouse = Mouse.current;
        if (rmbMouse != null)
        {
            if (rmbMouse.rightButton.wasPressedThisFrame)
            {
                _rmbDownAt = Time.unscaledTime;
                _rmbDownPos = rmbMouse.position.ReadValue();
                _rmbDragged = false;
            }
            if (rmbMouse.rightButton.isPressed &&
                (rmbMouse.position.ReadValue() - _rmbDownPos).sqrMagnitude > RmbClickMaxMove * RmbClickMaxMove)
                _rmbDragged = true;
            if (rmbMouse.rightButton.wasReleasedThisFrame)
                rmbClick = !_rmbDragged && Time.unscaledTime - _rmbDownAt <= RmbClickMaxSeconds;
        }
        if (_currentState != _idleState)
        {
            // Build menu open: this Escape only closes the menu and the item stays on the mouse, so the player can go on placing
            // with a clear screen. The next Escape, or a right click at any time, drops it (Mr Savage, 2026-12-22).
            bool esc = Keyboard.current.escapeKey.wasPressedThisFrame
                && (_buildMenuUI == null || (!_buildMenuUI.IsBuildOpen && _buildMenuUI.ClosedByEscapeFrame != Time.frameCount));
            if (esc || rmbClick)
            {
                CancelAll();
                _cancelFrame = Time.frameCount;
            }
        }

        // -----------------------------------------------------
        // CLOSE ALL UI PANELS (TAB)
        // -----------------------------------------------------
        if (KeyBindings.Pressed(GameAction.CloseAllPanels))
        {
            // ShiftManagerPanel (key 6) needs special handling: TryClose saves changes if dirty
            var shiftManager = _topBar != null ? _topBar.ShiftManagerPanel : null;
            if (shiftManager != null && shiftManager.IsOpen)
            {
                shiftManager.TryClose();
                return; // Exit early since ShiftManager's TryClose handles hiding
            }

            // Close all other keybinding UIs (1-4, 7-9) — 5 and 6 are handled above/below with their
            // own extra logic (NewItemPanel, ShiftManagerPanel) rather than left to CloseAll alone.
            var uiManager = UIKeyBindingManager.Instance;
            if (uiManager != null)
                uiManager.CloseAll();

            PalletCard.Close();

            // Close EmployeeInfoUI if open (opens when clicking an employee)
            var employeeInfoUI = FindAnyObjectByType<EmployeeInfoUI>();
            if (employeeInfoUI != null && employeeInfoUI.IsVisible)
                employeeInfoUI.Hide();

            // Close SlotAssignmentPanel if open
            var slotAssignmentPanel = _topBar != null ? _topBar.SlotAssignmentPanel : null;
            if (slotAssignmentPanel != null && slotAssignmentPanel.IsVisible)
                slotAssignmentPanel.Hide();

            // The retained WorkQueuePanel is owned by TopBarUI and closed by the CloseAll() above —
            // true only since it was actually registered (key 7) and made to implement IUIPanel.
            // Before that this comment described an intention, not behaviour: CloseAll() iterates the
            // registry, the panel wasn't in it, and Tab left the modal open.

            // Close NewItemPanel (key 5) if open
            var newItemPanel = _topBar != null ? _topBar.NewItemPanel : null;
            if (newItemPanel != null && newItemPanel.IsVisible)
                newItemPanel.Hide();
        }
    }

    /// <summary>
    /// Handles hover popup behavior ONLY in IdleState.
    /// </summary>
private void HandleIdleHover(bool tickRaycast = true)
    {
        // World-hover tooltips (build cost cards, pallet/location readouts) must never bleed through
        // a full-screen UI panel (Outbound/Inbound/Scheduler/etc.) sitting on top of the 3D view —
        // the raycast has no idea the screen is covered, so without this it happily hits whatever's
        // under the cursor in world space and shows a tooltip that reads as floating behind the UI.
        if (UIKeyBindingManager.Instance != null && UIKeyBindingManager.Instance.CurrentOpenKey != -1)
        {
            _hoverUI.HideImmediate();
            return;
        }

        // Same for the pause menu, its settings and Save/Load (world-blocking modals): no world tooltip or order-pallet card while one is up.
        if (UIModalGuard.IsBlockingWorld)
        {
            _hoverUI.HideImmediate();
            return;
        }

        // On foot, while the mouse turns the camera it points at nothing.
        if (JumpInPlayer.IsTurning)
        {
            _hoverUI.HideImmediate();
            return;
        }

        if (tickRaycast) _raycast.Tick();

        if (_raycast.HitObject != null)
        {
            // Walk EVERY collider along the ray (closest first), not just the single closest
            // hit -- a rack's own big trigger BoxCollider spans its whole footprint, so from
            // most camera angles it sits in front of (closer to camera than) a pallet resting
            // on one of its shelves or a label mounted on its face. A single-hit raycast would
            // only ever find the rack shell and block anything behind it; this lets a more
            // specific hit (pallet, rack slot/label) further along the same ray win instead.
            WorldClickPick.SyncPhysicsIfPaused();
            int count = Physics.RaycastNonAlloc(_raycast.CurrentRay, _hoverHitsBuffer, 500f, _raycast.CurrentObjectMask, QueryTriggerInteraction.Collide);
            count = FloorView.KeepVisible(_raycast.CurrentRay, _hoverHitsBuffer, count);
            System.Array.Sort(_hoverHitsBuffer, 0, count, Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance)));

            GameObject fallbackBuildingHit = null;

            // CLICKING A TRUCK: anything that is part of the truck - its body, a bumper, or a pallet riding in its trailer - is
            // the truck. The loop below returns at the FIRST pallet it meets (hover readout), and a loaded trailer's cargo
            // pallets sit in front of the body collider from most angles, so a click on a loaded truck showed a pallet card
            // and never reached the pin. Resolve the truck first: walk the hits nearest-first and, if the first thing that is
            // not part of one truck is farther than that truck's first hit, the click was on the truck.
            if (!_raycast.IsPointerOverUI && WorldClickPick.LeftClick)
            {
                TruckController clickedTruck = null;
                for (int i = 0; i < count; i++)
                {
                    var hc = _hoverHitsBuffer[i].collider;
                    var tc = hc.GetComponentInParent<TruckController>();
                    if (tc == null)
                    {
                        // a solid thing in front, or a person / machine standing in front (their click colliders are triggers): not a truck click
                        if (!hc.isTrigger || hc.GetComponentInParent<EmployeeClickHandler>() != null || hc.GetComponentInParent<MHEOperatorSlot>() != null) break;
                        continue;
                    }
                    clickedTruck = tc;
                    break;
                }
                if (clickedTruck != null)
                {
                    _hoverUI.ToggleTruckPin(clickedTruck);
                    _hoverUI.TickHoverTruckSummary(true, clickedTruck, _hoverHitsBuffer[0].point, Camera.main);
                    return;
                }
            }

            // A click on a vending machine or the maintenance shop's workbench opens its window (nobody standing in front of it).
            if (!_raycast.IsPointerOverUI && WorldClickPick.LeftClick)
                for (int i = 0; i < count; i++)
                {
                    var hc = _hoverHitsBuffer[i].collider;
                    var vending = hc.GetComponentInParent<VendingMachine>();
                    if (vending != null) { VendingUI.Open(vending); break; }
                    var bench = hc.GetComponentInParent<PlacedObject>();
                    if (bench != null && bench.data != null && bench.data.id == RoomRules.WorkbenchId) { MaintenanceUI.Open(); break; }
                    if (!hc.isTrigger || hc.GetComponentInParent<EmployeeIdentity>() != null || hc.GetComponentInParent<MHEOperatorSlot>() != null) break;
                }

            // A click on a puddle, or on the toilet it comes from, opens its card.
            if (!_raycast.IsPointerOverUI && WorldClickPick.LeftClick && MessService.Under(_raycast.CurrentRay, _hoverHitsBuffer, count) is { } mess)
            {
                _hoverUI.HideImmediate();
                MessUI.Open(mess.id);
                return;
            }

            OutboundPalletBuilder handledOutboundPallet = null;   // a click passes through SEVERAL colliders of one pallet (deck, cases, click box): act once
            for (int i = 0; i < count; i++)
            {
                var go = _hoverHitsBuffer[i].collider.gameObject;
                Vector3 hitPoint = _hoverHitsBuffer[i].point;

                // Click an outbound pallet (or a case on it) to open the order-progress card that follows it.
                var outboundPallet = go.GetComponentInParent<OutboundPalletBuilder>();
                // The spare empty pallet riding the jack's tip (not started yet) opens the same card as the pallet being picked.
                if (outboundPallet == null)
                {
                    var spare = go.GetComponentInParent<GameCore.Actors.SpareChepClick>();
                    if (spare != null) outboundPallet = spare.OrderPallet;
                }
                // A person nearer the camera than this pallet (a rider standing behind it on a jack) gets the click, not the pallet.
                bool personInFront = false;
                for (int j = 0; j < i; j++)
                    if (_hoverHitsBuffer[j].collider != null && _hoverHitsBuffer[j].collider.GetComponentInParent<EmployeeIdentity>() != null) { personInFront = true; break; }
                if (outboundPallet != null && outboundPallet != handledOutboundPallet && !string.IsNullOrEmpty(outboundPallet.OrderId) && !_raycast.IsPointerOverUI && !personInFront)
                {
                    handledOutboundPallet = outboundPallet;
                    if (WorldClickPick.LeftClick) OrderPalletCard.Toggle(outboundPallet);   // pin
                    else if (TooltipSettings.Enabled && _hoverUI.IsEnabled) OrderPalletCard.Hover(outboundPallet);   // F1 tooltips
                }

                var palletData = go.GetComponentInParent<GameCore.Inventory.PalletData>();
                var palletBuilder = go.GetComponentInParent<PalletBuilder>();
                if (palletData != null || palletBuilder != null)
                {
                    var stockPallet = palletData != null ? palletData.gameObject : palletBuilder.gameObject;
                    if (StockPalletClicked(stockPallet, outboundPallet, personInFront, i)) PalletCard.Click(stockPallet);
                    if (PalletCard.IsOpen) { _hoverUI.HideImmediate(); return; }   // the card says it all: no second box beside it
                }
                if (palletData != null)
                {
                    _hoverUI.TickHoverPallet(true, palletData, hitPoint, Camera.main);
                    return;
                }

                if (palletBuilder != null)
                {
                    _hoverUI.TickHoverPalletBuilder(true, palletBuilder, hitPoint, Camera.main);
                    return;
                }

                var locationData = go.GetComponentInParent<LocationData>();
                if (locationData != null)
                {
                    _hoverUI.TickHoverLocation(true, locationData, hitPoint, Camera.main);
                    return;
                }

                var truckHit = go.GetComponentInParent<TruckController>();
                if (truckHit != null)
                {
                    // Left click pins/unpins this exact truck — outline + persistent detailed
                    // tooltip that survives the cursor moving away, closed by left-clicking it
                    // again. Per Tad's ask, mousing over a truck shows only the regular Name/Cost
                    // hover card (TickHoverTruckSummary) — the detailed card is click-only.
                    if (!_raycast.IsPointerOverUI && WorldClickPick.LeftClick)
                    {
                        _hoverUI.ToggleTruckPin(truckHit);
                    }

                    _hoverUI.TickHoverTruckSummary(true, truckHit, hitPoint, Camera.main);
                    return;
                }

                // Rack label hit -- resolve LocationData via the label's own address text. Must
                // be the label's OWN direct child, not a deep GetComponentInChildren -- that
                // would match ANY TMP label anywhere under a hit object (e.g. the rack's own big
                // BoxCollider hits the rack root, which has every label on it as a descendant).
                TMPro.TextMeshPro labelText = null;
                foreach (Transform childT in go.transform)
                {
                    labelText = childT.GetComponent<TMPro.TextMeshPro>();
                    if (labelText != null) break;
                }
                if (labelText != null && !string.IsNullOrWhiteSpace(labelText.text)
                    && LocationRegistry.TryGet(labelText.text, out var labelLocationData))
                {
                    _hoverUI.TickHoverLocation(true, labelLocationData, hitPoint, Camera.main);
                    return;
                }

                // Generic building fallback -- remember the FIRST (closest) one, but keep
                // looking further down the ray in case a more specific hit is behind it.
                // Racks are excluded: they only ever show their location/label tooltip (or
                // nothing, when no label/pallet is under the cursor), never the generic one.
                if (fallbackBuildingHit == null)
                {
                    var bd = go.GetComponentInParent<BuildingData>();
                    if (bd != null && bd.Data != null && bd.Data.category != "Racking") fallbackBuildingHit = go;
                }
            }

            if (fallbackBuildingHit != null)
            {
                var bd = fallbackBuildingHit.GetComponentInParent<BuildingData>();
                _hoverUI.TickHover(
                    true,
                    bd.Data.objName + TrashBin.HoverLine(bd),
                    bd.Data.cost,
                    bd.Data.hourlyCost,
                    _raycast.RawHitPoint,
                    Camera.main
                );
                return;
            }
        }

        // No hit or no building/pallet → hide popup
        _hoverUI.TickHover(false, null, 0, 0, Vector3.zero, null);
    }

    /// <summary>A plain left click that lands on this stock pallet: not order freight (OrderPalletCard), not Ctrl (Pallet Builder) or Shift, and nobody
    /// and no other machine in front of it.</summary>
    private bool StockPalletClicked(GameObject pallet, OutboundPalletBuilder outbound, bool personInFront, int hitIndex)
    {
        if (!WorldClickPick.LeftClick || _raycast.IsPointerOverUI || personInFront) return false;
        if (outbound != null && !string.IsNullOrEmpty(outbound.OrderId)) return false;
        var kb = Keyboard.current;
        if (kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)) return false;
        for (int j = 0; j < hitIndex; j++)
        {
            var c = _hoverHitsBuffer[j].collider;
            var machine = c != null ? c.GetComponentInParent<MHEOperatorSlot>() : null;
            if (machine != null && !pallet.transform.IsChildOf(machine.transform)) return false;
        }
        return true;
    }

    /// <summary>True when the object directly under the cursor right now is something a click (or a
    /// Shift+click, for lights) actually acts on — the same set of components the click handlers just
    /// below this check (and EmployeeClickHandler/MHEOperatorSlot in their own Update()s) look for.
    /// Reuses _raycast.HitObject/IsPointerOverUI rather than raycasting again — HandleIdleHover
    /// already resolved both this frame.</summary>
    private bool IsHoveringClickableWorldObject()
    {
        // Same guard HandleIdleHover uses: a full-screen UI panel covers the 3D view without the
        // raycast knowing it's there, and HandleIdleHover skips re-ticking the raycast in that case —
        // so _raycast.HitObject would otherwise be stale, left over from before the panel opened.
        if (UIKeyBindingManager.Instance != null && UIKeyBindingManager.Instance.CurrentOpenKey != -1) return false;
        if (_raycast == null || _raycast.IsPointerOverUI || _raycast.HitObject == null) return false;

        var hit = _raycast.HitObject;

        if (hit.GetComponentInParent<EmployeeClickHandler>() != null) return true;
        if (hit.GetComponentInParent<PalletBuilder>() != null) return true;   // opens the pallet card

        var mheSlot = hit.GetComponentInParent<MHEOperatorSlot>();
        if (mheSlot != null && mheSlot.IsOccupied) return true;

        // Lights only act on Shift+click (see the block below) -- showing the select cursor on a
        // plain hover would promise a click does something it doesn't.
        bool shiftHeld = Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed;
        if (shiftHeld && hit.GetComponentInParent<Light>() != null) return true;

        return false;
    }

    private void OnEnable() => _actions?.Enable();
    private void OnDisable() => _actions?.Disable();

    private void OnDestroy()
    {
        _actions?.Dispose();
    }

    // ---------------------------------------------------------
    // STATE SWITCHING
    // ---------------------------------------------------------
    private void SetState(IPlacementState newState, bool push = true)
    {
        if (newState == null || newState == _currentState)
            return;

        // Leaving Idle → hide popup immediately
        if (_currentState == _idleState)
            _hoverUI?.HideImmediate();

        if (push && _currentState != null)
            _stateStack.Push(_currentState);

        _currentState?.OnExit();
        _currentState = newState;
        _currentState?.OnEnter();
    }

    public void ReturnToPrevious()
    {
        if (_stateStack.Count > 0)
        {
            var previous = _stateStack.Pop();
            SetState(previous, push: false);
        }
        else
        {
            EnterRaycast(); // fallback
        }
    }

    // ---------------------------------------------------------
    // PUBLIC TRANSITION API
    // ---------------------------------------------------------
    /// <summary>Puts everything down: whatever is held or armed is dropped, and so is the trail of tools behind it.</summary>
    public void CancelAll()
    {
        EnterIdle();
        _stateStack.Clear();
    }

    public void EnterIdle() => SetState(_idleState, push: false);
    public void EnterRaycast() => SetState(_raycastState, push: false);

    /// <summary>Puts down whatever is held and picks up the tools of the other floor.</summary>
    public void UseFloor(int level)
    {
        CancelAll();
        var grid = SceneLookup.On(level);
        if (level == 1 && (_upper == null || _upper.grid != grid)) _upper = MakeTools(1);
        Take(level == 1 ? _upper : _ground);
        _preview?.Use(grid);
        _indicator?.Use(grid);
        if (_currentState == null || _currentState == _idleState) _raycast?.EnableRay();
    }

    // Stairs stand on the ground floor; the deck they lead to is shown while one is in hand.
    private void EnterStair(ObjDataSO data)
    {
        FloorView.Set(0);
        if (_currentState == _stairState) CancelAll();
        _stairState ??= new StairBuildState(this, _raycast, _indicator, _preview, _actions, Context.MoneyService, _buildMenuUI.registry);
        _stairState.Pick(data);
        SetState(_stairState);
    }

    private void EnterDeck()
    {
        FloorView.Set(0);
        if (_currentState == _deckState) CancelAll();
        _deckState ??= new DeckBuildState(this, _raycast, _indicator, Context.MoneyService, _buildMenuUI.registry);
        SetState(_deckState);
    }

    public void EnterBuild(ObjDataSO data)
    {
        if (FloorView.Level == 1 && !SecondFloor.MayStandUpstairs(data))
        {
            AudioManager.Play("InvalidPlace");
            UIToast.Show("That stays on the ground floor");
            return;
        }
        _buildState.SetBuildData(data);
        SetState(_buildState);
    }

    private RoomBuildState RoomTool()
    {
        if (_currentState == _roomState) CancelAll();
        var tools = FloorView.Level == 1 ? _upper : _ground;
        return _roomState = tools.room ??= new RoomBuildState(_actions, _preview, SceneLookup.Finalizer(tools.grid.Level), tools.grid, this, _raycast, _indicator,
            Context.MoneyService, _buildMenuUI.registry);
    }

    public void EnterRoom(RoomType type)
    {
        RoomTool().SetRoom(type);
        SetState(_roomState);
    }

    /// <summary>Buying furniture for an office that is already there.</summary>
    public void EnterRoomExtra(int id)
    {
        if (RoomService.All.Count == 0)
        {
            AudioManager.Play("InvalidPlace");
            UIToast.Show("This goes in a room. Build one first");
            return;
        }
        RoomTool().SetExtra(id);
        SetState(_roomState);
    }

    public void EnterRoomMove(RoomRecord room, RoomRecord.Piece piece)
    {
        RoomTool().SetMove(room, piece);
        SetState(_roomState, push: false);
    }

    /// <summary>A cooling unit goes on the roof: a new one, or <paramref name="move"/> picked up again.</summary>
    public void EnterCooling(CoolingUnit move)
    {
        if (_currentState == _coolingState) CancelAll();
        _coolingState ??= new CoolingBuildState(_actions, this, _raycast, Context.MoneyService, _buildMenuUI.registry);
        if (move != null) _coolingState.SetMove(move); else _coolingState.SetNew();
        SetState(_coolingState, push: move == null);
    }

    /// <summary>A roof ladder on an outside wall: a new one, or <paramref name="move"/> picked up again.</summary>
    public void EnterLadder(RoofLadder move)
    {
        if (_currentState == _ladderState) CancelAll();
        _ladderState ??= new RoofLadderBuildState(_actions, this, _raycast, Context.MoneyService, _buildMenuUI.registry);
        _ladderState.Set(move);
        SetState(_ladderState, push: move == null);
    }

    /// <summary>A skylight on the roof: a new one, or <paramref name="move"/> picked up again.</summary>
    public void EnterSkylight(GameCore.Building.Roof.Skylight move)
    {
        if (_currentState == _skylightState) CancelAll();
        _skylightState ??= new GameCore.Building.Roof.SkylightBuildState(_actions, this, _raycast, Context.MoneyService, _buildMenuUI.registry);
        _skylightState.Set(move);
        SetState(_skylightState, push: move == null);
    }

    public void EnterDelete() => SetState(_deleteState);
    public void EnterMove() => SetState(_moveState);
    public void BackToMove() => SetState(_moveState, push: false);

    // ---------------------------------------------------------
    // HISTORY + VISUAL RESET
    // ---------------------------------------------------------
    public void Undo()
    {
        History.Undo();
        ResetVisualsAfterHistoryChange();
        OnHistoryChanged?.Invoke();
    }

    public void Redo()
    {
        History.Redo();
        ResetVisualsAfterHistoryChange();
        OnHistoryChanged?.Invoke();
    }

    private void ResetVisualsAfterHistoryChange()
    {
        _preview?.ResetAllVisuals();
        _indicator?.ClearAll();
        FloorView.Refresh();
    }
}
