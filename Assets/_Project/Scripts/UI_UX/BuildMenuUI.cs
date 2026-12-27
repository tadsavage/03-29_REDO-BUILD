using System.Linq;
using GameCore.Economy;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using SaveLoadSystem;

public class BuildMenuUI : MonoBehaviour
{
    [Header("Save/Load UI")]
    [SerializeField] private SaveLoadWindowController saveLoadWindowController;

    [Header("Category Config")]
    [SerializeField] private List<CategoryConfig> categories = new();

    [Header("UXML")]
    [SerializeField] private VisualTreeAsset buildMenuUxml;
    [SerializeField] private VisualTreeAsset categoryButtonUxml;
    [SerializeField] private VisualTreeAsset itemButtonUxml;
    [SerializeField] private VisualTreeAsset submenuContainerUxml;
    [SerializeField] private VisualTreeAsset utilityButtonUxml;
    [Header("Styles")]
    [SerializeField] private StyleSheet buildMenuStyle;
    [SerializeField] private Material stationaryViewMaterial;

    [Header("Save / Load")]
    [SerializeField] private PlacementSystem placementSystem;
    [SerializeField] public ObjDataRegistry registry;
    private MoneyService moneyService;

    public GameContext Context { get; private set; }

    [SerializeField] private PlacementGrid grid;

    // Last clicked category button (for submenu alignment)
    private VisualElement _lastClickedCategoryButton;

    [Serializable]
    public class UtilityButtonConfig
    {
        public string id;
        public Texture2D icon;
    }

    [SerializeField] private List<UtilityButtonConfig> utilityButtons = new();

    // Events for other systems
    public Action<ObjDataSO> OnBuildItemClicked;
    public Action OnDeleteClicked;
    public Action OnMoveClicked;
    public Action OnUndoClicked;
    public Action OnRedoClicked;
    public Action OnCancelClicked;
    public Action OnRotateClicked;

    // UI Toolkit references
    private UIDocument _uiDoc;
    private VisualElement _root;
    private VisualElement _buildBar;
    private VisualElement _categoryRow;
    private VisualElement _utilityRow;
    private VisualElement _submenuContainer;
    private ScrollView _submenuScroll;
    private MiniDockTimeline _miniTimeline;
    private ReportsPanelController _reportsController;

    private Button _btnRoof; // ROOF show/hide, added in code next to RAISE
    private StationaryMaterialView _stationaryMaterialView;
    private int _lastRoofMode = -1;   // RoofService.RoofMode, -1 = no roof service (or the button is new)

    // The bottom bar is a plain widget tray (log, mini dock schedule, the department dock, HAL score) - see WidgetTray.
    // The 2026-11-08 left "Tool Bars" rail and its seven tab groups were removed 2026-12-20 (department dock, GameCore.Hud).
    private VisualElement _tray;
    private DockableHudCard _timelineCard;
    private bool _timelinePlaced;
    private const string TimelinePrefKey = "HudCard_Timeline";
    private readonly VisualElement[] _trayZones = new VisualElement[3];

    // State
    private CategoryConfig _activeCategory;
    private bool _submenuOpen;

    /// <summary>Build = the placement tools are up (the dock's BUILD button); Play = running the warehouse.</summary>
    public enum HudMode { Build, Play }

    private HudMode _mode = HudMode.Play;
    private bool _hudSoundPrimed, _wasBuildMode;

    /// <summary>Fires after the visible bar has actually swapped, so listeners can read the new mode.</summary>
    public Action<HudMode> OnHudModeChanged;

    /// <summary>The bottom bar tab currently showing — for anything that needs to gate on Build vs.
    /// Play/Reports without subscribing to OnHudModeChanged (e.g. WorldHoverPopupUI, which only wants
    /// its item stats tooltip while idle-browsing under the Build tab).</summary>
    public HudMode CurrentMode => _mode;

    /// <summary>CacheElements runs again from Initialize() when the bootstrapper wires us up after
    /// OnEnable. Without this the pointer guards and tab handlers get registered twice, and a double
    /// tab handler toggles the mode straight back on every click.</summary>
    private bool _barCallbacksRegistered;

    [Serializable]
    public class CategoryConfig
    {
        public string id;
        public string displayName;
        public Texture2D icon;
        public List<ObjDataSO> items;
    }

    // Stop the jank in the submenu
    private bool _submenuClosePending = false;
    private float _submenuCloseDelay = .50f;
    private IVisualElementScheduledItem _submenuCloseTask;

    public bool IsPointerOverBuildMenu { get; private set; }

    /// <summary>Force-reconciles <see cref="IsPointerOverBuildMenu"/> against the pointer's ACTUAL
    /// current position, rather than trusting the enter/leave events <see cref="RegisterBarPointerGuards"/>
    /// relies on. Those events stop firing on the bar for the duration of a pointer CAPTURE held by some
    /// other element — and a docked card being dragged out (DevHudWindow/SystemsLogWindow's drag-to-
    /// undock) captures the pointer on itself for exactly that reason, right while the cursor sits over
    /// the bar. The bar never gets a chance to fire its own PointerLeaveEvent as the drag carries the
    /// cursor away, so the flag is left stuck true — camera orbit/pan/zoom then reads "over the build
    /// menu" forever, no matter where the cursor actually is. Callers that reparent something out from
    /// under an active capture should call this right after, using the current real pointer position.</summary>
    public void SyncPointerOverBuildMenu(Vector2 screenPos)
    {
        // Checking just ActiveBar.worldBound missed the mode tabs (Build/Play/Reports) perched above
        // it and the (much larger, non-bottom-strip) Reports panel, and stayed wrong in EITHER
        // direction whenever the PointerEnter/Leave events that normally drive IsPointerOverBuildMenu
        // failed to fire — e.g. a category/utility row rebuild swapping in new elements while the
        // cursor sat still over the same screen spot, with no boundary crossing to trigger a fresh
        // Enter/Leave. Reported live as Delete mode deleting objects with the cursor sitting right on
        // the bottom bar. Checking the ACTUAL worldBound of every element RegisterBarPointerGuards was
        // ever called on (see OnEnable) makes this a ground-truth bounds check covering exactly the
        // same surface, rather than another event-order-dependent flag.
        bool overWidgets = false;
        if (TryScreenToPanel(screenPos, out var panelPoint))
        {
            overWidgets = _sideDock != null && _sideDock.Covers(panelPoint);
            foreach (var c in DockableHudCard.All) if (c.FloatsOver(panelPoint)) { overWidgets = true; break; }
        }
        IsPointerOverBuildMenu = overWidgets ||
            ElementContainsScreenPos(_dock != null ? _dock.BuildTab : _buildBar, screenPos) ||   // the bar itself: see BuildSlot below, it may be tucked away
            ElementContainsScreenPos(_tray, screenPos) ||
            // The dock's card tray and build slot hang ABOVE the widget tray, outside its rect.
            (_dock != null && _dock.ActiveDepartment != null && _dock.ActiveDepartment != "build" &&
                ElementContainsScreenPos(_dock.Root.Q<VisualElement>("HudDockTray"), screenPos)) ||
            (_dock != null && ElementContainsScreenPos(_dock.BuildSlot, screenPos));
    }

    /// <summary>Screen position (Input System, bottom-left origin) to this document's panel space.</summary>
    private bool TryScreenToPanel(Vector2 screenPos, out Vector2 panelPos)
    {
        panelPos = default;
        if (_root == null || _root.panel == null) return false;
        panelPos = RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
        return true;
    }

    private static bool ElementContainsScreenPos(VisualElement el, Vector2 screenPos)
    {
        if (el == null || el.panel == null || el.resolvedStyle.display == DisplayStyle.None)
            return false;

        // screenPos comes from Mouse.current.position, which (like legacy Input.mousePosition) is
        // bottom-left origin, Y-up. ScreenToPanel expects top-left origin, Y-down, and does NOT flip
        // it internally (same gotcha already documented in ChevronTooltipUI.PositionAt) — skipping
        // this flip silently inverts the bar's hit region vertically, so a cursor genuinely near the
        // bottom bar (real screen Y near 0) got tested against panel Y near 0, which is the TOP of the
        // screen, making this check wrong exactly where it mattered most.
        float flippedY = Screen.height - screenPos.y;
        var panelPos = RuntimePanelUtils.ScreenToPanel(el.panel, new Vector2(screenPos.x, flippedY));
        return el.worldBound.Contains(panelPos);
    }

    /// <summary>The live bottom-HUD menu, so other HUD pieces can parent themselves into the same
    /// document instead of floating in one of their own (see DevHudWindow).</summary>
    public static BuildMenuUI Instance { get; private set; }

    /// <summary>The plain "warehouse material" view (Menu > Settings > WAREHOUSE VIEW, and the dev overlay).</summary>
    public static void ToggleWarehouseMaterial() => Instance?._stationaryMaterialView?.Toggle();
    public static bool WarehouseMaterialOn => Instance != null && Instance._stationaryMaterialView != null && Instance._stationaryMaterialView.IsEnabled;

    /// <summary>Root of the bottom HUD document. Null until OnEnable has run.</summary>
    public VisualElement Root => _root;

    /// <summary>The build bar itself. Adding here docks a widget INTO the bar's row layout — between
    /// the category buttons and the utility buttons, since the bar is space-between — rather than
    /// leaving it floating over the HUD.</summary>
    public VisualElement BuildBar => _buildBar;

    /// <summary>Opens one of the report windows (Item Listing etc.) - the Reports / Inventory departments and e.g. Purchasing's RUSH ORDERS button.</summary>
    public void OpenReport(ReportsPanelController.Tab tab) => _reportsController?.Open(tab);
    public bool IsReportOpen(ReportsPanelController.Tab tab) => _reportsController != null && _reportsController.IsOpen(tab);

    /// <summary>Where widgets dock: the bottom widget tray (older code asked for "the visible bar").</summary>
    public VisualElement ActiveBar => _tray ?? _buildBar;

    /// <summary>The bottom widget tray: the always-visible bottom bar that now only holds widgets (dev
    /// HUD, systems log, mini dock schedule, HAL score). <see cref="ActiveBar"/> returns this too, so
    /// everything that used to dock into "the visible bar" docks here without changes.</summary>
    public VisualElement WidgetTray => _tray;

    /// <summary>The mini dock schedule widget's root (wherever it currently sits: docked or floating), or null
    /// before it exists. OrderFlowWidget flies new purchase-order tiles into it.</summary>
    public VisualElement MiniTimelineRoot => _miniTimeline != null ? _miniTimeline.Root : null;

    /// <summary>One of the tray's three dock zones: <see cref="DockableHudCard.ZoneLeft"/> (packed left),
    /// <see cref="DockableHudCard.ZoneCenter"/> (centred) or <see cref="DockableHudCard.ZoneRight"/>
    /// (packed right). Widgets dock into these, never into the tray directly.</summary>
    public VisualElement TrayZone(int zone) =>
        zone >= 0 && zone < _trayZones.Length ? _trayZones[zone] : null;

    /// <summary>Height of the bottom bar in the USS (.buildmenu-bottom-bar) plus its 2px top border.
    /// Anything anchored just above the bar measures from here.</summary>
    public const float BottomBarHeight = 122f;

    /// <summary>Where the Build/Play tab strip is anchored (.buildmenu-mode-tabs bottom) and how tall
    /// the taller, active tab is (.buildmenu-mode-tab-active height). Must stay in step with the USS —
    /// nothing enforces that, so change both together.</summary>
    public const float ModeTabsBottom = 120f;
    public const float ModeTabHeight = 32f;

    /// <summary>The strip along the bottom of the screen the HUD owns: the bar, plus the Build/Play
    /// tabs perched on top of it. Full-screen modal scrims stop here instead of at 0, otherwise they
    /// swallow clicks on the bar and the tabs — reserving only the bar left the tabs covered, since
    /// they stick up past it.</summary>
    public const float BottomHudReservedHeight = ModeTabsBottom + ModeTabHeight;

    private void Awake()
    {
        _uiDoc = GetComponent<UIDocument>();

        // The bottom HUD is a taskbar, so it has to outrank the windows it opens. At the scene's
        // sortingOrder 0 it sat under every panel (HiringBoard 95, EmployeeRoster 99, HUD 20,
        // ToolsWindow 50...), and UI Toolkit picks top-down by sortingOrder — so an open panel ate
        // the clicks on the play buttons. Worst offender is WorkQueuePanel's overlay, which is
        // full-screen and pickable, and blanked the bar entirely.
        //
        // 120 clears every panel while staying under the things that legitimately cover the bar:
        // RackSetupUI (150), ChevronTooltip (200), LaneSetupUI (250), Toast (999999). Set here
        // rather than in the scene to match how those four do it, and so it can't drift.
        if (_uiDoc != null) _uiDoc.sortingOrder = 120;

        Instance = this;
        _stationaryMaterialView = new StationaryMaterialView(stationaryViewMaterial);
    }

    private void OnDestroy()
    {
        _stationaryMaterialView?.Dispose();
    }

    private void OnEnable()
    {
        if (_uiDoc == null) _uiDoc = GetComponent<UIDocument>();
        _root = _uiDoc.rootVisualElement;

        if (_root == null)
        {
            Debug.LogError("[BuildMenuUI] Root VisualElement is null in OnEnable!");
            return;
        }

        // Root fills the entire screen — must be Ignore so PanelRaycaster doesn't
        // block game-world physics raycasts when the cursor is over empty space.
        _root.pickingMode = PickingMode.Ignore;

        if (buildMenuStyle != null)
            _root.styleSheets.Add(buildMenuStyle);

        CacheElements();
        BuildCategoryButtons();
        BuildUtilityButtons();
        BuildSubmenuContainer();
        EnsureCatalogTray();

        // Automatically initialize your stationed item popup info card 
        VisualElement stationaryPopup = GetStationedPopup();

        WorldHoverPopupUI hoverSystem = FindAnyObjectByType<WorldHoverPopupUI>();
        if (hoverSystem != null && stationaryPopup != null)
        {
            hoverSystem.Init(stationaryPopup);
        }

        CloseSubmenu();
    }

    public void Initialize(MoneyService money)
    {
        moneyService = money;
        if (_uiDoc == null) _uiDoc = GetComponent<UIDocument>();
        if (_uiDoc != null) _root = _uiDoc.rootVisualElement;

        // Re-build if we were initialized after OnEnable or during Awake
        if (_root != null)
        {
            CacheElements();
            BuildCategoryButtons();
            BuildUtilityButtons();
            EnsureCatalogTray();
        }
    }

    private void CacheElements()
    {
        _buildBar = _root.Q<VisualElement>("BottomBarBuildUI");
        _categoryRow = _root.Q<VisualElement>("CategoryRow");
        _utilityRow = _root.Q<VisualElement>("UtilityRow");
        _submenuContainer = _root.Q<VisualElement>("SubmenuContainer");
        IconSkin.ApplyBuildMenu(_root);   // new chunky icon set (2026-12-20)

        BuildTray();
        BuildDock();
        BuildSideDock();

        // The build bar is Ignore in UXML (legacy reason) — override to Position so any click inside it is caught and doesn't
        // pass through to the game world. The full-screen root stays Ignore so it doesn't block clicks in open space.
        if (_buildBar != null)         _buildBar.pickingMode         = PickingMode.Position;
        if (_submenuContainer != null) _submenuContainer.pickingMode = PickingMode.Position;

        if (!_barCallbacksRegistered)
        {
            RegisterBarPointerGuards(_buildBar);
            _barCallbacksRegistered = true;
        }

        // Today's dock schedule (declared in BuildMenu.uxml). CacheElements runs on every enable, so only wrap the element
        // once per instance of it.
        var miniTimelineRoot = _root.Q<VisualElement>(MiniDockTimeline.ElementName);
        if (miniTimelineRoot != null && (_miniTimeline == null || _miniTimeline.Root != miniTimelineRoot))
            _miniTimeline = new MiniDockTimeline(miniTimelineRoot);

        // Rebuilt every CacheElements call — idempotent because ReportsPanelController clears its tab row before repopulating
        // it. Needs to run again from Initialize() because the first OnEnable pass has no MoneyService yet.
        _reportsController = new ReportsPanelController(_root, moneyService);

        ApplyHudMode();
    }

    /// <summary>Tints both ROOF buttons by mode: green = regular, light blue = always on, red = always off.</summary>
    private void SyncRoofButton()
    {
        var roof = GameCore.Building.Roof.RoofService.Instance;
        int mode = roof != null ? (int)roof.Mode : -1;
        if (mode == _lastRoofMode) return;
        _lastRoofMode = mode;
        if (_btnRoof == null) return;
        GameCore.Hud.DepartmentDockLayout.TintRoof(_btnRoof, mode);
        _btnRoof.tooltip = GameCore.Hud.DepartmentDockLayout.RoofTip(mode);
    }

    private void Update()
    {
        _stationaryMaterialView?.Update();
        SyncRoofButton();

        // Self-heal IsPointerOverBuildMenu every frame instead of only at specific chokepoints
        // (UIKeyBindingManager opening/closing a panel, DevHudWindow/SystemsLogWindow detaching mid-
        // drag). The flag is normally driven by PointerEnter/PointerLeave events on the bar, which is
        // fragile: ANY new element that ends up covering the bar without the cursor genuinely crossing
        // its boundary (a panel opened some other way, a modal, pointer capture held by something
        // else) leaves it stuck true forever with no Leave event ever coming to clear it. Every reader
        // of this flag (RaycastController's tooltip/hover gate, FreeLookCamera's orbit/pan/zoom gate,
        // DeleteState's click-belongs-to-world gate) then reads the WRONG state no matter where the
        // cursor actually is. Originally this only corrected the stuck-TRUE direction, but the
        // opposite (stuck-FALSE while genuinely still over the bar — e.g. a category/utility row
        // rebuild swaps in new elements under a cursor that never crosses the bar's outer boundary, so
        // no fresh Enter ever fires) is exactly what let Delete mode delete objects with the cursor
        // sitting right on the bottom bar. Running the bounds check unconditionally, every frame,
        // makes it self-correcting in both directions.
        if (Mouse.current != null)
        {
            Vector2 mouse = Mouse.current.position.ReadValue();
            SyncPointerOverBuildMenu(mouse);

        }

        UpdateDock();
        SyncRecentBuilds();
        SyncDockTools();
        TickBuildPanel();
        if (_mode == HudMode.Build && _catalogTray != null)
        {
            _catalogTray.DevVisible = DevOverlayOn;
            _catalogTray.Tick();
        }
    }

    // ── Department dock (HUD phase 1, 2026-12-20) ────────────────────

    private GameCore.Hud.DepartmentDockLayout _dock;
    private float _nextDockTick;

    /// <summary>True while the dev overlay (` key) is on: the Dev department, test speeds and dev readouts show.</summary>
    public static bool DevOverlayOn { get; private set; }
    public static event Action<bool> DevOverlayChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDockStatics() { DevOverlayOn = false; DevOverlayChanged = null; }

    /// <summary>The department dock, or null before the HUD is built.</summary>
    public GameCore.Hud.DepartmentDockLayout Dock => _dock;

    /// <summary>Puts layout A (the department dock) in the centre of the widget tray, hides the old Tool Bars rail and moves the
    /// build bar into the dock's build slot. Idempotent: CacheElements runs on every enable.</summary>
    private void BuildDock()
    {
        if (_root == null || _tray == null) return;

        var center = TrayZone(DockableHudCard.ZoneCenter);
        if (center == null) return;
        if (_dock == null || _dock.Root.parent != center)
        {
            _dock?.Root.RemoveFromHierarchy();
            var actions = new GameCore.Hud.HudActionsRuntime(this,
                () => _stationaryMaterialView?.Toggle(),
                () => _stationaryMaterialView != null && _stationaryMaterialView.IsEnabled);
            _dock = new GameCore.Hud.DepartmentDockLayout(center, actions);
            _dock.Root.SendToBack();
            _dock.DepartmentChanged += OnDockDepartmentChanged;
            _dock.RecentPicked += PickRecent;
            _dock.ToolPicked += RunTool;
            _dock.BuildRaised += () => { _panelTuck.Raise(); _dock.TuckBuild(false); GameCore.Hud.HudFx.Sound("UI_Open"); };
            _recentVersion = -1;   // a new dock starts with an empty quad
            _dock.DevVisible = DevOverlayOn;
        }
        if (_buildBar != null && _buildBar.parent != _dock.BuildSlot)
        {
            _buildBar.RemoveFromHierarchy();
            _dock.BuildSlot.Add(_buildBar);
        }
    }

    // ── Build panel gets out of the way (2026-12-23) ────────────────

    private readonly GameCore.Hud.BuildPanelTuck _panelTuck = new();

    private void TickBuildPanel()
    {
        if (_dock == null) return;
        if (_mode != HudMode.Build || _dock.ActiveDepartment != "build") { _panelTuck.Raise(); return; }
        if (Mouse.current == null) return;
        Vector2 mouse = Mouse.current.position.ReadValue();
        bool was = _panelTuck.Tucked;
        _panelTuck.Tick(_placement != null && _placement.HasToolInHand,
            ElementContainsScreenPos(_dock.BuildSlot, mouse) || ElementContainsScreenPos(_dock.Root, mouse),
            ElementContainsScreenPos(_dock.BuildTab, mouse), Mouse.current.leftButton.isPressed || Mouse.current.rightButton.isPressed, Time.unscaledDeltaTime);
        _dock.TuckBuild(_panelTuck.Tucked);
        if (was && !_panelTuck.Tucked) GameCore.Hud.HudFx.Sound("UIClick");
    }

    // ── Recent builds quad (2026-12-23) ─────────────────────────────

    private int _recentVersion = -1;

    /// <summary>Redraws the dock's quad when the list of recently placed items has changed.</summary>
    private void SyncRecentBuilds()
    {
        if (_dock == null || _recentVersion == GameCore.Hud.RecentBuilds.Version) return;
        _recentVersion = GameCore.Hud.RecentBuilds.Version;

        var items = new List<ObjDataSO>();
        foreach (var id in GameCore.Hud.RecentBuilds.Ids)
        {
            ObjDataSO found = null;
            foreach (var cat in categories)
            {
                if (cat?.items == null) continue;
                foreach (var item in cat.items) if (item != null && item.id == id) { found = item; break; }
                if (found != null) break;
            }
            if (found != null) items.Add(found);   // an item no longer in the build lists is left out
        }
        _dock.SetRecent(items);
    }

    /// <summary>A click on a quarter: the same as opening BUILD and pressing that item's card.</summary>
    private void PickRecent(ObjDataSO item)
    {
        // The quarters only put the item on the mouse: the build menu stays as it is (closed stays closed).
        if (_mode != HudMode.Build)
        {
            if (_dock.ActiveDepartment != null) _dock.CloseTray();
            UIKeyBindingManager.Instance?.CloseAll();
        }
        GameCore.Hud.HudFx.Sound(moneyService != null && item.cost > moneyService.CurrentCapital ? "InvalidPlace" : "UIClick");
        _catalogTray?.ShowPicked(item);
        _panelTuck.Chosen();
        OnBuildItemClicked?.Invoke(item);
    }

    // ── Tool quads (2026-12-23) ─────────────────────────────────────

    private PlacementStateMachine _placement;

    /// <summary>Lights MOVE / DELETE while that tool is armed (outside build mode nothing else shows it) and ROOF like the build bar's.</summary>
    private void SyncDockTools()
    {
        if (_dock == null) return;
        if (_placement == null) _placement = FindAnyObjectByType<PlacementStateMachine>();
        var state = _placement != null ? _placement.CurrentState : null;
        _dock.SetToolLit("move", state is MoveState);
        _dock.SetToolLit("delete", state is DeleteState);
        _dock.SetRoofMode(_lastRoofMode);
        int floor = SecondFloor.Exists && !GameCore.Building.Roof.RoofService.ForceHidden ? FloorView.Level : -1;
        if (floor == _lastFloor && _floorDock == _dock) return;
        _lastFloor = floor; _floorDock = _dock;
        _dock.SetFloor(floor);
        if (_btnFloor == null) return;
        _btnFloor.style.display = floor < 0 ? DisplayStyle.None : DisplayStyle.Flex;
        _btnFloor.EnableInClassList("selected", floor == 1);
    }

    /// <summary>Every placement tool, pressed from the build bar's tool row or from the dock's quads.</summary>
    private void RunTool(string id)
    {
        switch (id.ToLower())
        {
            case "lower": if (WallVisibilityManager.Instance != null) WallVisibilityManager.Instance.StepDown(); break;
            case "raise": if (WallVisibilityManager.Instance != null) WallVisibilityManager.Instance.StepUp(); break;
            case "roof":
                var roof = GameCore.Building.Roof.RoofService.Instance;
                if (roof == null) return;
                roof.Mode = GameCore.Building.Roof.RoofService.Next(roof.Mode);
                AudioManager.Play("NewCell");
                break;
            case "floor": FloorView.Toggle(); break;
            case "corgi": _dock?.PressCorgi(); break;
            default: HandleGenericUtilityClick(id); break;
        }
    }

    // ── Left side dock (2026-12-22) ──────────────────────────────────

    private GameCore.Hud.SideDock _sideDock;
    private GameCore.Hud.HudWidget[] _widgets;

    /// <summary>The strip of slide-out widgets on the left edge, or null before the HUD is built.</summary>
    public GameCore.Hud.SideDock SideDock => _sideDock;

    /// <summary>Builds the side strip and its own widgets (doors, shifts, morale) once per document. The schedule and the message log dock
    /// themselves there (EnsureTimelineCard, SystemsLogWindow).</summary>
    private void BuildSideDock()
    {
        if (_root == null || (_sideDock != null && _sideDock.Root.parent == _root)) return;
        _sideDock = new GameCore.Hud.SideDock(_root);
        new GameCore.Hud.DockMood(_sideDock, _root);   // heat, smoke, coins and rainbows on it
        _widgets = new GameCore.Hud.HudWidget[]
        {
            new GameCore.Hud.DoorsWidget(() => _root), new GameCore.Hud.ShiftWidget(() => _root), new GameCore.Hud.MoraleWidget(() => _root),
            new GameCore.Hud.CoolingWidget(() => _root),
        };
        foreach (var w in _widgets) w.Restore();
    }

    private void OnDockDepartmentChanged(string id)
    {
        if (id == "build") { SetHudMode(HudMode.Build); return; }
        if (_mode == HudMode.Build)
        {
            // Leaving build for a department: switch the bars WITHOUT SetHudMode's CloseAll, which would shut the window
            // the department key just opened.
            if (_submenuContainer != null && _categoryRow != null) CloseSubmenu();
            _mode = HudMode.Play;
            ApplyHudMode();
            OnHudModeChanged?.Invoke(_mode);
        }
    }

    private void UpdateDock()
    {
        if (_dock == null) return;

        if (!UIModalGuard.IsCapturing && !TextFieldHasFocus())
        {
            foreach (var d in GameCore.Hud.HudCatalog.Departments)
            {
                if (d.DevOnly) continue;
                if (KeyBindings.Pressed(GameCore.Hud.DepartmentDockLayout.ActionFor(d.Id))) { _dock.PressDepartment(d.Id); break; }
            }
            if (KeyBindings.Pressed(GameAction.DevOverlay)) SetDevOverlay(!DevOverlayOn);
            if (KeyBindings.Pressed(GameAction.SideWidgets)) _sideDock?.ToggleAll();
        }

        if (Time.unscaledTime < _nextDockTick) return;
        _nextDockTick = Time.unscaledTime + 0.25f;
        // Build mode ended some other way (Esc out of a tool does not change the HUD mode, but a mode switch elsewhere can).
        if (_dock.ActiveDepartment == "build" && _mode != HudMode.Build) _dock.CloseTray();
        _dock.Tick();
        FitTray();
        // Report windows live in this same document and would cover the card tray: keep the tray on top while a
        // department is open (never while a world-blocking menu is up).
        if (_dock.ActiveDepartment != null && !UIModalGuard.IsBlockingWorld && _tray?.parent != null &&
            _tray.parent.IndexOf(_tray) != _tray.parent.childCount - 1)
            _tray.BringToFront();
    }

    public void SetDevOverlay(bool on)
    {
        if (DevOverlayOn == on) return;
        DevOverlayOn = on;
        if (_dock != null) { _dock.DevVisible = on; FitTray(); }
        DevOverlayChanged?.Invoke(on);
    }

    /// <summary>Picks the roomiest dock that still leaves the cards docked beside it on screen (a 4:3 screen or the DEV button
    /// takes the smaller sizes); if even the smallest dock is too wide the message log gives up the rest.</summary>
    private void FitTray()
    {
        if (_dock == null || _tray == null) return;
        float room = _tray.contentRect.width;
        if (float.IsNaN(room) || room < 100f) return;

        float sides = 0f;
        bool logDocked = false;
        for (int z = 0; z < _trayZones.Length; z++)
        {
            if (_trayZones[z] == null) continue;
            foreach (var card in _trayZones[z].Children())
            {
                if (card == _dock.Root || card.resolvedStyle.display == DisplayStyle.None ||
                    card.resolvedStyle.position == Position.Absolute) continue;
                // The log is counted at its full width, not its current one, so the answer cannot flip back and forth.
                bool isLog = SystemsLogWindow.IsPanel(card);
                logDocked |= isLog;
                sides += (isLog ? SystemsLogWindow.DockedCardWidth : card.resolvedStyle.width)
                         + card.resolvedStyle.marginLeft + card.resolvedStyle.marginRight;
            }
        }

        int density = 0;
        while (density < GameCore.Hud.DepartmentDockLayout.Densities - 1 &&
               GameCore.Hud.DepartmentDockLayout.WidthAt(density, DevOverlayOn) + sides > room) density++;
        _dock.SetDensity(density);

        float over = GameCore.Hud.DepartmentDockLayout.WidthAt(density, DevOverlayOn) + sides - room;
        if (logDocked) SystemsLogWindow.SetDockedWidth(SystemsLogWindow.DockedCardWidth - Mathf.Max(0f, over));

        // Still too wide (4:3 with the developer cards up): the side cards are cut off at the dock, never the dock at the screen edge.
        bool cut = over > (logDocked ? SystemsLogWindow.DockedCardWidth - SystemsLogWindow.DockedCardMinWidth : 0f) + 0.5f;
        for (int z = 0; z < _trayZones.Length; z++)
        {
            if (z == DockableHudCard.ZoneCenter || _trayZones[z] == null) continue;
            _trayZones[z].style.flexShrink = cut ? 1f : StyleKeyword.Null;
            _trayZones[z].style.minWidth = cut ? 0f : StyleKeyword.Null;
            _trayZones[z].style.overflow = cut ? Overflow.Hidden : StyleKeyword.Null;
        }
    }

    private bool TextFieldHasFocus()
    {
        var fe = _root?.panel?.focusController?.focusedElement as VisualElement;
        return fe != null && (fe is TextField || fe.GetFirstAncestorOfType<TextField>() != null);
    }

    // ── Bottom widget tray ───────────────────────────────────────────

    /// <summary>Builds (once per document) the bottom widget tray and its three dock zones (left, centre = the department
    /// dock, right).</summary>
    private void BuildTray()
    {
        if (_root == null) return;

        _tray = _root.Q<VisualElement>("BottomWidgetTray");
        if (_tray == null)
        {
            _tray = new VisualElement { name = "BottomWidgetTray", pickingMode = PickingMode.Position };
            _tray.AddToClassList("buildmenu-bottom-bar");
            _tray.AddToClassList("hud-widget-tray");
            _root.Insert(0, _tray);
            RegisterBarPointerGuards(_tray);

            // Left and right zones share the leftover width equally, so the centre zone stays centred
            // and the outer zones pack against their own edge (see .hud-tray-zone-* in the USS).
            string[] names = { "TrayZoneLeft", "TrayZoneCenter", "TrayZoneRight" };
            string[] classes = { "hud-tray-zone-left", "hud-tray-zone-center", "hud-tray-zone-right" };
            for (int i = 0; i < 3; i++)
            {
                var zone = new VisualElement { name = names[i], pickingMode = PickingMode.Ignore };
                zone.AddToClassList("hud-tray-zone");
                zone.AddToClassList(classes[i]);
                _tray.Add(zone);
            }
        }
        _trayZones[0] = _tray.Q<VisualElement>("TrayZoneLeft");
        _trayZones[1] = _tray.Q<VisualElement>("TrayZoneCenter");
        _trayZones[2] = _tray.Q<VisualElement>("TrayZoneRight");
    }

    /// <summary>Wraps the mini dock schedule in drag-in/drag-out behaviour (once per element) and puts it
    /// back where the player left it: docked in one of the tray's zones, or floating.</summary>
    private void EnsureTimelineCard()
    {
        var el = _miniTimeline != null ? _miniTimeline.Root : null;
        if (el == null || _tray == null) return;
        if (_timelineCard != null && _timelineCard.Card == el)
        {
            // First Restore can run before BuildMenuUI.Instance is set (OnEnable): retry until it lands.
            if (!_timelinePlaced) _timelinePlaced = _timelineCard.Restore();
            else _timelineCard.EnsureInTray();
            return;
        }

        // Grab it anywhere EXCEPT the timeline grid itself: dragging the grid still scrubs through time
        // (and double-clicking it still opens the Scheduler). Header, door column and border all drag.
        var grid = el.Q<VisualElement>("MiniTimelineGrid");
        var info = new GameCore.Hud.HudSideInfo
            {
                Title = "Schedule", IconFile = "bar_order_scheduler", Order = 1, DefaultSide = true, Tip = "today's trucks, door by door",
                MinHeight = 142f, PrefHeight = () => 32f + 22f + 28f * Mathf.Clamp(_miniTimeline != null ? _miniTimeline.RowCount : 3, 3, 5) + 6f,
                OpenFull = () => UIKeyBindingManager.Instance?.ToggleUI(0), OpenFullTip = "Open the dock appointments",
                Status = () => _miniTimeline != null ? _miniTimeline.Status() : default,
            };
        var header = new GameCore.Hud.HudCardHeader(info, () => _timelineCard);
        el.Insert(0, header);
        var sideSheet = Resources.Load<StyleSheet>("UI/SideDock");
        if (sideSheet != null) el.styleSheets.Add(sideSheet);
        var excluded = new List<VisualElement>(header.Buttons) { grid };
        _timelineCard = new DockableHudCard(el, el, () => _root, TimelinePrefKey,
            DockableHudCard.ZoneLeft, defaultDocked: true, defaultFloatPos: new Vector2(480f, 200f),
            applyLayout: null, pickableWhenFloating: true, excluded.ToArray())
        {
            Side = info,
            ApplyPlace = place =>
            {
                bool roomy = place != HudPlace.Tray, floating = place == HudPlace.Floating;
                el.EnableInClassList("mini-timeline--side", roomy);
                el.EnableInClassList("mini-timeline--float", floating);
                header.Shown = floating;
                _miniTimeline?.SetRoomy(roomy);
                if (floating) { el.style.width = GameCore.Hud.SideDock.FrameWidth; el.style.height = info.Wanted; }
                else if (place == HudPlace.Tray) el.style.width = el.style.height = StyleKeyword.Null;
                // The USS gives it margin-left:auto (it used to push itself to the right of the old bar).
                el.style.marginLeft = el.style.marginRight = place == HudPlace.Tray ? 8 : 0;
            },
        };
        _timelinePlaced = _timelineCard.Restore();
        if (!_timelinePlaced)
            el.schedule.Execute(() => { if (!_timelinePlaced) _timelinePlaced = _timelineCard.Restore(); })
              .Every(200).Until(() => _timelinePlaced);
    }

    /// <summary>
    /// Keeps the cursor-is-over-HUD flag and the submenu close timer honest for anything that sits in
    /// the bottom HUD. Placement reads IsPointerOverBuildMenu to decide whether a click belongs to the
    /// world, so every clickable strip down here has to report itself — the tabs included, otherwise
    /// switching modes also drops a building on the floor behind them.
    /// </summary>
    private void RegisterBarPointerGuards(VisualElement el)
    {
        if (el == null) return;

        el.RegisterCallback<PointerEnterEvent>(_ =>
        {
            IsPointerOverBuildMenu = true;
            _submenuClosePending = false;
            _submenuCloseTask?.Pause();
        });

        el.RegisterCallback<PointerLeaveEvent>(_ =>
        {
            IsPointerOverBuildMenu = false;
            StartDelayedSubmenuClose();
        });

        // Prevent wheel events from zooming the camera when over the UI
        el.RegisterCallback<WheelEvent>(evt => evt.StopPropagation());
    }

    /// <summary>True while any report window is on screen — read by TopBarUI's Escape chain so Esc closes it like every
    /// other open HUD panel.</summary>
    public bool IsReportsOpen
    {
        get
        {
            if (_reportsController == null) return false;
            foreach (ReportsPanelController.Tab t in Enum.GetValues(typeof(ReportsPanelController.Tab)))
                if (_reportsController.IsOpen(t)) return true;
            return false;
        }
    }

    /// <summary>Closes every report window (Escape).</summary>
    public void CloseReports() => _reportsController?.CloseAll();

    public bool IsBuildOpen => _mode == HudMode.Build;

    /// <summary>The frame Escape closed the build menu, so the same press does not also drop the item in hand.</summary>
    public int ClosedByEscapeFrame { get; private set; } = -1;

    /// <summary>Escape: closes the build menu. An item in hand stays on the mouse, so the player can go on placing.</summary>
    public void CloseBuildMenu()
    {
        var tools = FindAnyObjectByType<PlacementStateMachine>();
        if (tools != null) tools.BuildMenuClosed();
        ClosedByEscapeFrame = Time.frameCount;
        if (_dock != null && _dock.ActiveDepartment == "build") _dock.CloseTray();   // also leaves build mode
        SetHudMode(HudMode.Play);
    }

    /// <summary>Switches between Build and Play. No-ops if already in that mode.</summary>
    public void SetHudMode(HudMode mode)
    {
        if (_mode == mode) return;
        _mode = mode;

        // A submenu left open would be a build affordance outside build mode, and its item clicks still fire.
        if (_submenuContainer != null && _categoryRow != null) CloseSubmenu();

        // Switching modes is a context switch, so nothing from the old one should survive it — otherwise you land in Build
        // with the Work Queue still up. Same call Tab makes.
        UIKeyBindingManager.Instance?.CloseAll();

        ApplyHudMode();
        OnHudModeChanged?.Invoke(_mode);
    }

    /// <summary>Fired after the HUD mode changes, so widgets docked in the tray can re-dock (DevHudWindow, SystemsLog).</summary>
    public static event System.Action<VisualElement> OnActiveBarChanged;

    private void ApplyHudMode()
    {
        SetHidden(_buildBar, _mode != HudMode.Build);
        bool nowBuild = _mode == HudMode.Build;
        if (_hudSoundPrimed && nowBuild != _wasBuildMode) GameCore.Hud.HudFx.Sound(nowBuild ? "UI_Open" : "UI_Close");
        // Leaving build mode goes back to the ground floor, so build never reopens upstairs. Something still on the mouse waits
        // until it is put down; reopening build before then drops the wait.
        if (nowBuild != _wasBuildMode) FloorView.ShowSoon(nowBuild ? -1 : 0);
        _hudSoundPrimed = true; _wasBuildMode = nowBuild;
        if (!nowBuild) _catalogTray?.ResetHighlights();
        if (_tint == null && _mode == HudMode.Build && _uiDoc != null) _tint = GameCore.Hud.BuildModeTint.Create(_uiDoc.panelSettings);
        _tint?.Show(_mode == HudMode.Build);
        DockMiniTimeline();
        OnActiveBarChanged?.Invoke(ActiveBar);
    }

    /// <summary>Puts the small dock schedule (and HAL's running score) back in the widget tray, or floating where the
    /// player dragged it.</summary>
    private void DockMiniTimeline()
    {
        var el = _miniTimeline != null ? _miniTimeline.Root : null;
        if (el == null || _tray == null) return;

        EnsureTimelineCard();
        HalScoreModal.DockInto(TrayZone(DockableHudCard.ZoneRight));   // HAL 9000's running score: right side of the tray
    }

    // EnableInClassList rather than Add/RemoveFromClassList: the class is also set in the UXML, and
    // CacheElements runs twice, so the add/remove pair can leave a duplicate entry behind.
    private static void SetHidden(VisualElement el, bool hidden)
    {
        el?.EnableInClassList("buildmenu-bar-hidden", hidden);
    }


    // ── Build catalogue (HUD phase 3, 2026-12-21) ────────────────────

    private GameCore.Hud.BuildCatalogTray _catalogTray;
    private VisualElement _catalogTrayBar;
    private GameCore.Hud.BuildModeTint _tint;

    /// <summary>Builds the catalogue (tool row + category chips + item grid) into the build bar once per bar element, and
    /// refills it from the scene's category lists. The old category cards and their pop-up list are hidden by the
    /// catalogue's USS and never opened.</summary>
    private void EnsureCatalogTray()
    {
        if (_buildBar == null) return;
        if (_catalogTray == null || _catalogTrayBar != _buildBar)
        {
            _catalogTray = new GameCore.Hud.BuildCatalogTray(_buildBar, _utilityRow,
                item => { _panelTuck.Chosen(); OnBuildItemClicked?.Invoke(item); },
                () => moneyService != null ? moneyService.CurrentCapital : int.MaxValue);
            _catalogTrayBar = _buildBar;
        }
        var lists = new List<(string, IEnumerable<ObjDataSO>)>();
        foreach (var cat in categories) if (cat != null) lists.Add((cat.displayName, cat.items));
        // Furniture for the drag-out offices.
        if (registry != null)
            lists.Add(("Offices", new[] { RoomRules.ChairId, RoomRules.CoolerId, RoomRules.RugId, RoomRules.PlantId }.Select(id => registry.GetByID(id)).ToArray()));
        _catalogTray.DevVisible = DevOverlayOn;
        _catalogTray.SetItems(lists);
    }

    private void BuildCategoryButtons()
    {
        if (_categoryRow == null)
        {
            Debug.LogError("[BuildMenuUI] CategoryRow is null!");
            return;
        }

        //Debug.Log($"[BuildMenuUI] Building {categories.Count} category buttons into {_categoryRow.name}. Attached to panel: {_categoryRow.panel != null}");
        _categoryRow.Clear();
        foreach (var cat in categories)
        {
            if (cat == null) continue;

            if (categoryButtonUxml == null)
            {
                Debug.LogError("[BuildMenuUI] categoryButtonUxml is NULL!");
                continue;
            }

            var ve = categoryButtonUxml.Instantiate();
            var button = ve.Q<Button>("CategoryButton");
            var icon = ve.Q<VisualElement>("Icon");
            var label = ve.Q<Label>("Label");

            if (button == null)
            {
                Debug.LogError("[BuildMenuUI] CategoryButton not found in template!");
                continue;
            }

            label.text = cat.displayName;
            // "Loss Prevention" is the one category name too wide for the 90px card at nowrap —
            // let it wrap to two lines instead of overrunning its neighbour.
            if (cat.displayName == "Loss Prevention") label.AddToClassList("buildmenu-category-label-wrap");
            var catIcon = IconSkin.Category(cat.displayName);
            if (catIcon != null) { icon.style.backgroundImage = new StyleBackground(catIcon); icon.style.unityBackgroundImageTintColor = Color.white; }
            else if (cat.icon != null) icon.style.backgroundImage = new StyleBackground(cat.icon);

            var capturedCat = cat;
            // See the matching comment in WirePlayBarButtons — a runtime Button keeps focus after a
            // click and Unity's default theme paints the focused element with an inline color that
            // beats the entire USS cascade, which is what made a selected category card look like a
            // solid blue box instead of the intended dark card style.
            button.clicked += () => { OnCategoryClicked(capturedCat); button.Blur(); };
            _categoryRow.Add(ve);
        }
    }

    /// <summary>
    /// Fills the BUILD bar's utility row from the config list.
    ///
    /// The play bar had its own duplicate copy of this row for a while (Delete/Move/Undo/Redo/Lower/
    /// Raise aren't build-only actions, and Undo especially is handy right after a mistake) — but Tad
    /// asked for it back OUT of Outbound/Play: these are placement-editing actions, they don't apply
    /// once you're managing orders, and hiding them frees up real space on that bar. Reversed here by
    /// simply not populating the play row and hiding it outright — Ctrl+Z/Ctrl+Y still work everywhere
    /// via PlacementStateMachine's global shortcut handling, so Undo/Redo aren't actually lost, just
    /// not a button on this bar anymore.
    /// </summary>
    private void BuildUtilityButtons()
    {
        if (_utilityRow == null)
        {
            Debug.LogError("[BuildMenuUI] UtilityRow is null!");
            return;
        }

        PopulateUtilityRow(_utilityRow);
    }

    private void PopulateUtilityRow(VisualElement row)
    {
        row.Clear();

        foreach (var util in utilityButtons)
        {
            if (util == null) continue;

            var ve = utilityButtonUxml.Instantiate();
            var button = ve.Q<Button>("UtilityButton");
            var icon = ve.Q<VisualElement>("Icon");
            var label = ve.Q<Label>("Label");

            if (button == null)
            {
                Debug.LogError("[BuildMenuUI] UtilityButton not found in template!");
                continue;
            }

            // Set the displays and text labels
            if (util.id.ToLower() == "lower") label.text = "LOWER";
            else if (util.id.ToLower() == "raise") label.text = "RAISE";
            else if (util.id.ToLower() == "save") label.text = "Save";
            else if (util.id.ToLower() == "load") label.text = "Load";
            else label.text = util.id.ToUpper();

            var toolIcon = IconSkin.Tool(util.id);
            if (toolIcon != null) { icon.style.backgroundImage = new StyleBackground(toolIcon); icon.style.unityBackgroundImageTintColor = Color.white; }
            else if (util.icon != null) icon.style.backgroundImage = new StyleBackground(util.icon);

            // Dynamically assign names and classes so your USS styles still work!
            if (util.id.ToLower() == "lower")
            {
                button.name = "BtnLowerWall";
                icon.AddToClassList("wall-lower-icon");
                button.clicked += () => RunTool("lower");
            }
            else if (util.id.ToLower() == "raise")
            {
                button.name = "BtnRaiseWall";
                icon.AddToClassList("wall-raise-icon");
                button.clicked += () => RunTool("raise");
            }
            else
            {
                // General click mapping logic for standard buttons (Delete, Undo, etc.)
                string btnId = util.id;
                button.clicked += () => RunTool(btnId);
            }
            row.Add(ve);

            if (util.id.ToLower() == "raise") { AddRoofButton(row, util); AddFloorButton(row); }
        }
    }

    /// <summary>ROOF: regular / always on / always off (saved, default regular), tinted by mode.</summary>
    private void AddRoofButton(VisualElement row, UtilityButtonConfig like)
    {
        var ve = utilityButtonUxml.Instantiate();
        var button = ve.Q<Button>("UtilityButton");
        if (button == null) return;
        var label = ve.Q<Label>("Label");
        if (label != null) label.text = "ROOF";
        var icon = ve.Q<VisualElement>("Icon");
        if (icon != null) { var tex = IconSkin.Tool("roof"); if (tex != null) { icon.style.backgroundImage = new StyleBackground(tex); icon.style.unityBackgroundImageTintColor = Color.white; } else if (like?.icon != null) icon.style.backgroundImage = new StyleBackground(like.icon); }
        button.name = "BtnRoof";
        button.clicked += () => RunTool("roof");
        _btnRoof = button;
        _lastRoofMode = -1;   // tint the new button
        row.Add(ve);
    }

    private Button _btnFloor;
    private int _lastFloor = -2;
    private object _floorDock;

    private void AddFloorButton(VisualElement row)
    {
        var ve = utilityButtonUxml.Instantiate();
        var button = ve.Q<Button>("UtilityButton");
        if (button == null) return;
        if (ve.Q<Label>("Label") is { } label) label.text = "FLOOR";
        if (ve.Q<VisualElement>("Icon") is { } icon && IconSkin.Tool("floor") is { } tex)
        {
            icon.style.backgroundImage = new StyleBackground(tex);
            icon.style.unityBackgroundImageTintColor = Color.white;
        }
        button.name = "BtnFloor";
        button.tooltip = "Ground floor / 2nd floor";
        button.style.display = DisplayStyle.None;
        button.clicked += () => RunTool("floor");
        _btnFloor = button;
        _lastFloor = -2;
        row.Add(ve);
    }

    private void HandleGenericUtilityClick(string id)
    {
        CloseSubmenu();
        switch (id.ToLower())
        {
            case "delete": OnDeleteClicked?.Invoke(); break;
            case "move": OnMoveClicked?.Invoke(); break;
            case "undo": OnUndoClicked?.Invoke(); break;
            case "redo": OnRedoClicked?.Invoke(); break;
            case "save": saveLoadWindowController.Open(SaveLoadMode.Save); break;
            case "load": saveLoadWindowController.Open(SaveLoadMode.Load); break;
        }
    }

    private void BuildSubmenuContainer()
    {
        _submenuScroll = _submenuContainer.Q<ScrollView>("SubmenuScroll");
        var targetRoot = _submenuContainer.Q<VisualElement>("SubmenuRoot") ?? _submenuContainer;

        targetRoot.RegisterCallback<PointerEnterEvent>(_ =>
        {
            IsPointerOverBuildMenu = true;
            _submenuClosePending = false;
            _submenuCloseTask?.Pause();
        });

        targetRoot.RegisterCallback<PointerLeaveEvent>(_ =>
        {
            IsPointerOverBuildMenu = false;
            StartDelayedSubmenuClose();
        });

        // Prevent wheel events from zooming the camera when over the submenu
        targetRoot.RegisterCallback<WheelEvent>(evt => evt.StopPropagation());

        if (_submenuScroll != null)
        {
            _submenuScroll.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                if (!_submenuOpen) return;
                if (evt.newRect.height <= 20f) return;
                PositionSubmenuNow();
            });
        }
    }

    private void StartDelayedSubmenuClose()
    {
        if (_submenuClosePending) return;
        _submenuClosePending = true;
        float timer = 0f;

        _submenuCloseTask = _submenuContainer.schedule.Execute(() =>
        {
            if (IsPointerOverBuildMenu)
            {
                _submenuClosePending = false;
                _submenuCloseTask.Pause();
                return;
            }
            timer += 0.016f;
            if (timer >= _submenuCloseDelay)
            {
                if (_submenuClosePending) CloseSubmenu();
                _submenuClosePending = false;
                _submenuCloseTask.Pause();
            }
        }).Every(16);
    }

    private void OnCategoryClicked(CategoryConfig cat)
    {
        if (_activeCategory == cat && _submenuOpen)
        {
            CloseSubmenu();
            foreach (var child in _categoryRow.Children())
                child.Q<Button>("CategoryButton")?.RemoveFromClassList("selected");
            return;
        }

        _activeCategory = cat;
        _lastClickedCategoryButton = null;

        foreach (var child in _categoryRow.Children())
        {
            var btn = child.Q<Button>("CategoryButton");
            var label = child.Q<Label>("Label");

            if (btn != null) btn.RemoveFromClassList("selected");
            if (btn != null && label != null && label.text == cat.displayName)
            {
                btn.AddToClassList("selected");
                _lastClickedCategoryButton = btn;
            }
        }
        OpenSubmenu(cat);
    }

    private void OpenSubmenu(CategoryConfig cat)
    {
        if (_submenuScroll == null) return;
        _submenuScroll.Clear();

        if (cat.items != null)
        {
            foreach (var item in cat.items)
            {
                if (item == null) continue;
                var ve = itemButtonUxml.Instantiate();
                var button = ve.Q<Button>("ItemButton");
                var icon = ve.Q<VisualElement>("Icon");
                var nameLabel = ve.Q<Label>("ItemName");
                var costLabel = ve.Q<Label>("ItemCost");

                if (item.icon != null) icon.style.backgroundImage = new StyleBackground(item.icon);
                nameLabel.text = item.objName;
                costLabel.text = $"${item.cost}";

                var capturedItem = item;
                button.clicked += () =>
                {
                    CloseSubmenu();
                    OnBuildItemClicked?.Invoke(capturedItem);
                };
                _submenuScroll.Add(ve);
            }
        }

        // Every list opens at its top (Mr Savage, 2026-12-18): the ScrollView kept the last offset, so a list reopened
        // scrolled to wherever it was left and the first items were out of view. Reset now and once more after layout
        // (the offset is clamped against the old content height until the new items are measured).
        _submenuScroll.scrollOffset = Vector2.zero;
        _submenuScroll.schedule.Execute(() => _submenuScroll.scrollOffset = Vector2.zero);

        _submenuContainer.RemoveFromClassList("buildmenu-submenu-closed");
        _submenuContainer.AddToClassList("buildmenu-submenu-open");
        _submenuOpen = true;

        PositionSubmenuAfterLayout();
    }

    private void CloseSubmenu()
    {
        _submenuContainer.RemoveFromClassList("buildmenu-submenu-open");
        _submenuContainer.AddToClassList("buildmenu-submenu-closed");
        _submenuOpen = false;

        foreach (var child in _categoryRow.Children())
            child.Q<Button>("CategoryButton")?.RemoveFromClassList("selected");
    }

    private void PositionSubmenuAfterLayout()
    {
        _submenuContainer.schedule.Execute(() =>
        {
            PositionSubmenuNow();
        }).ExecuteLater(10);
    }

    private void PositionSubmenuNow()
    {
        if (_lastClickedCategoryButton == null) return;
        if (_buildBar == null || _root == null || _submenuContainer == null) return;

        Vector2 rootPos = _root.worldBound.position;
        Rect buttonRect = _lastClickedCategoryButton.worldBound;

        // HUD phase 1 (2026-12-20): with the department dock the build bar floats above the dock, so the item list opens
        // ABOVE the clicked category, kept on screen.
        if (_dock != null)
        {
            float rootW = _root.resolvedStyle.width, rootH = _root.resolvedStyle.height;
            float listW = _submenuContainer.resolvedStyle.width;
            if (float.IsNaN(listW)) listW = 0f;
            float barTop = _buildBar.worldBound.yMin - rootPos.y;
            float x = Mathf.Clamp(buttonRect.x - rootPos.x, 8f, Mathf.Max(8f, rootW - listW - 8f));
            _submenuContainer.style.left = x;
            _submenuContainer.style.bottom = Mathf.Max(0f, rootH - barTop + 8f);
            _submenuContainer.style.top = StyleKeyword.Auto;
            return;
        }

        float localX = buttonRect.x - rootPos.x;
        _submenuContainer.style.left = localX;
        _submenuContainer.style.bottom = 128f;
        _submenuContainer.style.top = StyleKeyword.Auto;
    }

    public VisualElement GetStationedPopup()
    {
        if (_root == null) _root = _uiDoc.rootVisualElement;
        if (_buildBar == null) _buildBar = _root.Q<VisualElement>("BottomBarBuildUI");

        VisualElement foundPopup = _root.Q<VisualElement>("WorldHoverPopup");
        if (foundPopup != null) return foundPopup;

        // Build the floating popup — lives in the full-screen root so it doesn't
        // take space in the BottomBar's flex layout.
        var fallbackPopup = new VisualElement { name = "WorldHoverPopup" };
        fallbackPopup.AddToClassList("world-hover-popup");
        fallbackPopup.pickingMode = PickingMode.Ignore;
        // 30% bigger overall
        fallbackPopup.style.paddingLeft = 20;
        fallbackPopup.style.paddingRight = 20;
        fallbackPopup.style.paddingTop = 16;
        fallbackPopup.style.paddingBottom = 16;

        // Main content container (flex row: text on left, icon on right)
        var contentContainer = new VisualElement();
        contentContainer.style.flexDirection = FlexDirection.Row;
        contentContainer.style.justifyContent = Justify.SpaceBetween;
        contentContainer.style.alignItems = Align.FlexStart;
        contentContainer.style.marginBottom = 8;

        // Left side: text content
        var textContainer = new VisualElement();
        textContainer.style.flexDirection = FlexDirection.Column;
        textContainer.style.flexGrow = 1;

        var titleLabel = new Label { name = "HoverTitle", text = "" };
        titleLabel.AddToClassList("world-hover-title");
        titleLabel.style.fontSize = 18; // 30% bigger
        titleLabel.pickingMode = PickingMode.Ignore;

        var costLabel = new Label { name = "HoverCost", text = "" };
        costLabel.AddToClassList("world-hover-cost");
        costLabel.style.fontSize = 14;
        costLabel.pickingMode = PickingMode.Ignore;

        var hourlyLabel = new Label { name = "HoverHourlyCost", text = "" };
        hourlyLabel.AddToClassList("world-hover-hourlyCost");
        hourlyLabel.style.fontSize = 14;
        hourlyLabel.pickingMode = PickingMode.Ignore;

        textContainer.Add(titleLabel);
        textContainer.Add(costLabel);
        textContainer.Add(hourlyLabel);

        // Right side: icon (postage stamp style, upper-right corner)
        var iconImage = new Image { name = "HoverIcon" };
        iconImage.style.width = 80;
        iconImage.style.height = 80;
        iconImage.style.marginLeft = 12;
        iconImage.style.borderTopWidth = 2;
        iconImage.style.borderRightWidth = 2;
        iconImage.style.borderBottomWidth = 2;
        iconImage.style.borderLeftWidth = 2;
        iconImage.style.borderTopColor = new Color(0.5f, 0.7f, 0.9f, 1f);
        iconImage.style.borderRightColor = new Color(0.5f, 0.7f, 0.9f, 1f);
        iconImage.style.borderBottomColor = new Color(0.5f, 0.7f, 0.9f, 1f);
        iconImage.style.borderLeftColor = new Color(0.5f, 0.7f, 0.9f, 1f);
        iconImage.style.borderTopLeftRadius = new Length(6, LengthUnit.Pixel);
        iconImage.style.borderTopRightRadius = new Length(6, LengthUnit.Pixel);
        iconImage.style.borderBottomLeftRadius = new Length(6, LengthUnit.Pixel);
        iconImage.style.borderBottomRightRadius = new Length(6, LengthUnit.Pixel);
        iconImage.style.backgroundColor = new Color(0.1f, 0.15f, 0.2f, 0.8f);
        iconImage.scaleMode = ScaleMode.ScaleToFit;
        iconImage.pickingMode = PickingMode.Ignore;
        iconImage.style.display = DisplayStyle.None;
        iconImage.style.flexShrink = 0;

        contentContainer.Add(textContainer);
        contentContainer.Add(iconImage);

        fallbackPopup.Add(contentContainer);

        // Pallet info panel (hidden by default, shown for pallets)
        var palletInfoPanel = new VisualElement { name = "PalletInfoPanel" };
        palletInfoPanel.style.flexDirection = FlexDirection.Column;
        palletInfoPanel.style.display = DisplayStyle.None;
        palletInfoPanel.pickingMode = PickingMode.Ignore;

        fallbackPopup.Add(palletInfoPanel);

        // Add to the root (full-screen overlay) so it floats freely over everything
        _root.Add(fallbackPopup);

        return fallbackPopup;
    }

    }
