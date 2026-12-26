using GameCore.Economy;
using GameCore.Inventory;
using GameCore.Services;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using SaveLoadSystem;
using GameCore.Events;
using GameCore.Events.Payloads;

public class TopBarUI : MonoBehaviour
{
    private Label _money;
    private Label _hourly;
    private Label _spent;
    private Label _time;
    private Label _reputation;
    private Label _fps;
    private int _fpsFrames;
    private float _fpsSince;

    private Button _saveButton;
    private Button _loadButton;
    private Button _mainMenuButton;

    private VisualElement _menuOverlay;
    private Button _menuMainMenuButton;
    private Button _menuSettingsButton;
    private Button _menuSaveButton;
    private Button _menuLoadButton;
    private Button _menuResumeButton;
    private Button _menuExitButton;

    // Settings panel (delegated)
    private TopBarSettingsPanel _settingsPanel;

    // Game-speed (time advancer) buttons.
    private Button _spdPause, _spdQuarter, _spdHalf, _spd1x, _spd2x, _spd3x, _spd5x, _spd8x;

    private MoneyService _moneyService;
    private SimulationTimeService _timeService;
    private EconomyService _economyService;
    private EventManager _eventManager;
    private FinancialBreakdownPanel _breakdownPanel;   // "Hourly" — full per-category expense drill-down
    private CapitalSummaryPanel _capitalPanel;          // "Capital" — revenue + single expense total + net
    private SpentTodayPanel _spentTodayPanel;           // "Spent Today" — today's spend by GL line
    private ShiftStatusPanel _shiftStatusPanel;         // "Time" — hours left in shift + overtime count
    private ReputationPanel _reputationPanel;           // "Reputation" — score, standing, next-band gap
    private ShiftManagerPanel _shiftManagerPanel;       // "6" key — define named shifts (first draft, UI only)
    public ShiftManagerPanel ShiftManagerPanel => _shiftManagerPanel;
    private SlotAssignmentPanel _slotAssignmentPanel;   // "6" key — assign SKUs to rack Pick slots
    public SlotAssignmentPanel SlotAssignmentPanel => _slotAssignmentPanel;
    private WorkQueuePanel _workQueuePanel;             // "7" key — release orders to a staging lane / door
    public WorkQueuePanel WorkQueuePanel => _workQueuePanel;
    private ContractsPanel _contractsPanel;             // "8" key — sign customer contracts (where demand comes from); relabeled "Orders" on the play bar
    public ContractsPanel ContractsPanel => _contractsPanel;
    private SchedulerPanel _schedulerPanel;             // "0" key — standalone Scheduler (dock appointment grid)
    public SchedulerPanel SchedulerPanel => _schedulerPanel;
    private NewItemPanel _newItemPanel;                 // "5" key — assign pick slots to received items
    public NewItemPanel NewItemPanel => _newItemPanel;
    private PurchasingPanel _purchasingPanel;           // "9" key — raise POs to bring stock in
    public PurchasingPanel PurchasingPanel => _purchasingPanel;
    private ItemCreatorPanel _itemCreatorPanel;         // no number key (0/5-9 all taken) — opened via the "Items" button
    public ItemCreatorPanel ItemCreatorPanel => _itemCreatorPanel;
    private AODPanel _aodPanel;                         // no number key either — opened via the "AOD" button. Avatar Object Database: browse/edit modular avatar parts
    public AODPanel AODPanel => _aodPanel;
    private SaveLoadWindowController _saveLoadController;
    private EmployeeInfoUI _employeeInfoUI;   // cached for Escape priority (close card before pause)

    private bool _menuOpen = false;
    private bool _pendingGoToMenu = false;
    private bool _pendingCloseAfterSave = false;
    private bool _saveWindowWasOpen = false;

    public void Init(UIDocument doc, MoneyService money, SimulationTimeService time, SaveLoadWindowController saveLoad)
    {
        _moneyService = money;
        _timeService = time;
        _saveLoadController = saveLoad;

        var root = doc.rootVisualElement;
        root.pickingMode = PickingMode.Ignore;

        var hudRoot = root.Q<VisualElement>("Root");
        var topBar = hudRoot?.Q<VisualElement>("TopBar");

        if (hudRoot == null) { Debug.LogError("HUD Root not found!"); return; }
        if (topBar == null)  { Debug.LogError("TopBar not found inside HUD Root."); return; }

        _money      = topBar.Q<Label>("MoneyLabel");
        _hourly     = topBar.Q<Label>("HourlyLabel");
        _spent      = topBar.Q<Label>("SpentLabel");
        _time       = topBar.Q<Label>("TimeLabel");
        _reputation = topBar.Q<Label>("CellLabel");  // Reuse the CellLabel position — was Headcount

        if (_money == null || _hourly == null || _spent == null ||
            _time  == null || _reputation  == null)
        {
            Debug.LogError("One or more TopBar labels are missing.");
            return;
        }

        _deltaFx = new TopBarDeltaFx(root);
        GameCore.Hud.DockMood.MoneyBox = _money.parent;

        _breakdownPanel   = new FinancialBreakdownPanel(root, _moneyService, _hourly.parent);
        _capitalPanel     = new CapitalSummaryPanel(root, _moneyService, _money.parent);
        _spentTodayPanel  = new SpentTodayPanel(root, _moneyService, _spent.parent);
        _shiftStatusPanel = new ShiftStatusPanel(root, _timeService, _time.parent);
        _reputationPanel  = new ReputationPanel(root, _reputation.parent);
        _shiftManagerPanel = new ShiftManagerPanel(root, _timeService);
        _slotAssignmentPanel = new SlotAssignmentPanel(root);
        _workQueuePanel = new WorkQueuePanel(root);
        _contractsPanel = new ContractsPanel(root);
        _schedulerPanel = new SchedulerPanel(root);
        _newItemPanel = new NewItemPanel(root);
        _purchasingPanel = new PurchasingPanel(root);
        _itemCreatorPanel = new ItemCreatorPanel(root);
        _aodPanel = new AODPanel(root);

        // Register shift manager with UIKeyBindingManager for keybinding support (key 6)
        if (UIKeyBindingManager.Instance != null)
        {
            UIKeyBindingManager.Instance.RegisterUI(5, _newItemPanel);
            UIKeyBindingManager.Instance.RegisterUI(6, _shiftManagerPanel);
            // Key 7 — registration is also what makes Tab close it: PlacementStateMachine's Tab handler
            // closes panels through UIKeyBindingManager.CloseAll(), which only iterates the registry.
            // Contracts used to register floating: true so it could be read next to the Work Queue.
            // It's exclusive now by request — opening it clears the screen like any other panel.
            UIKeyBindingManager.Instance.RegisterUI(7, _workQueuePanel);
            UIKeyBindingManager.Instance.RegisterUI(8, _contractsPanel);
            UIKeyBindingManager.Instance.RegisterUI(9, _purchasingPanel);
            UIKeyBindingManager.Instance.RegisterUI(0, _schedulerPanel);
            // Note: SlotAssignmentPanel doesn't implement IUIPanel yet, can be accessed via UI button
        }

        _money.RegisterCallback<ClickEvent>(_ => ToggleExclusive(_capitalPanel));
        _hourly.RegisterCallback<ClickEvent>(_ => ToggleExclusive(_breakdownPanel));
        _spent.RegisterCallback<ClickEvent>(_ => ToggleExclusive(_spentTodayPanel));
        _time.RegisterCallback<ClickEvent>(_ => ToggleExclusive(_shiftStatusPanel));
        _reputation.RegisterCallback<ClickEvent>(_ => ToggleExclusive(_reputationPanel));

        RegisterPanelHoverTracking(_money, _capitalPanel);
        RegisterPanelHoverTracking(_hourly, _breakdownPanel);
        RegisterPanelHoverTracking(_spent, _spentTodayPanel);
        RegisterPanelHoverTracking(_time, _shiftStatusPanel);
        RegisterPanelHoverTracking(_reputation, _reputationPanel);
        root.schedule.Execute(PollPanelAutoClose).Every(100);

        WireSpeedControl(topBar);
        BuildFps(topBar);

        // HUD phase 1 (2026-12-20): one money plate (capital + today's profit). The "Today | Yesterday" spend box goes;
        // its breakdown is still in the capital and expense panels.
        if (_spent.parent != null) _spent.parent.style.display = DisplayStyle.None;
        ApplyDevSpeeds(BuildMenuUI.DevOverlayOn);

        _saveButton      = topBar.Q<Button>("SaveButton");
        _loadButton      = topBar.Q<Button>("LoadButton");
        _mainMenuButton  = topBar.Q<Button>("MainMenuButton");

        _menuOverlay        = hudRoot.Q<VisualElement>("menu-overlay");
        _menuMainMenuButton = hudRoot.Q<Button>("MenuMainMenuButton");
        _menuSettingsButton = hudRoot.Q<Button>("MenuSettingsButton");
        _menuSaveButton     = hudRoot.Q<Button>("MenuSaveButton");
        _menuLoadButton     = hudRoot.Q<Button>("MenuLoadButton");
        _menuResumeButton   = hudRoot.Q<Button>("MenuResumeButton");
        _menuExitButton     = hudRoot.Q<Button>("MenuExitButton");

        if (_saveButton           != null) _saveButton.clicked           += () => _saveLoadController?.Open(SaveLoadMode.Save);
        if (_loadButton           != null) _loadButton.clicked           += () => _saveLoadController?.Open(SaveLoadMode.Load);
        if (_mainMenuButton       != null) _mainMenuButton.clicked       += ToggleMenuPopup;

        // The ITEMS (Item Creator) and AOD buttons that used to be inserted here moved to the left rail's UTILITIES group on
        // 2026-11-08 (BuildMenuUI.WireToolButtons). The panels are still built above and reached through ItemCreatorPanel / AODPanel.
        if (_menuMainMenuButton   != null) _menuMainMenuButton.clicked   += OnMenuDirectToMainMenu;
        if (_menuSettingsButton   != null) _menuSettingsButton.clicked   += OnMenuSettings;
        if (_menuSaveButton       != null) _menuSaveButton.clicked       += OnMenuSave;
        if (_menuLoadButton       != null) _menuLoadButton.clicked       += OnMenuLoad;
        if (_menuResumeButton     != null) _menuResumeButton.clicked     += CloseMenuPopup;
        if (_menuExitButton       != null) _menuExitButton.clicked       += OnExitGame;

        // Initialize settings panel
        _settingsPanel = gameObject.AddComponent<TopBarSettingsPanel>();
        _settingsPanel.Init(hudRoot);

        if (SaveManager.Instance != null)
            SaveManager.Instance.OnSaveCompleted += OnSaveCompleted;

        // Subscribe to new GameEvents-based economy/time updates
        _eventManager = EventManager.Instance;
        if (_eventManager != null)
        {
            _eventManager.Subscribe<int>(GameEvents.Economy.OnMoneyChanged, OnMoneyChangedEvent);
            _eventManager.Subscribe<SimulationTimeData>(GameEvents.Time.OnMinutePassed, OnTimePassedEvent);
        }
        else
        {
            // Fallback: subscribe to legacy events if EventManager is not available
            _moneyService.OnMoneyChanged += Refresh;
            _timeService.OnTimeChanged   += Refresh;
        }

        Refresh();
    }

    public void OpenNewItemPanelWithSku(string skuId)
    {
        _newItemPanel?.ShowWithSku(skuId);
    }

    /// <summary>The frame rate, last box on the right of the top bar. Fixed width: the number changes all the time and must not push its neighbours.</summary>
    private void BuildFps(VisualElement topBar)
    {
        var box = new VisualElement { name = "FpsBox", pickingMode = PickingMode.Ignore };
        box.AddToClassList("topbar-box");
        box.style.flexGrow = 0; box.style.flexShrink = 0; box.style.width = 104;
        _fps = new Label("-- FPS") { name = "FpsLabel", pickingMode = PickingMode.Ignore };
        _fps.AddToClassList("topbar-fps");
        ReadableFont.Apply(_fps, true, 18);
        box.Add(_fps);
        topBar.Add(box);
        _fpsFrames = 0; _fpsSince = Time.unscaledTime;
    }

    /// <summary>Average over half a second of real time, so it also works while the game is paused.</summary>
    private void TickFps()
    {
        if (_fps == null) return;
        _fpsFrames++;
        float span = Time.unscaledTime - _fpsSince;
        if (span < 0.5f) return;
        int fps = Mathf.RoundToInt(_fpsFrames / span);
        _fpsFrames = 0; _fpsSince = Time.unscaledTime;
        _fps.text = $"{fps} FPS";
        _fps.style.color = fps >= 60 ? new Color(0.45f, 0.90f, 0.50f) : fps >= 30 ? new Color(0.95f, 0.85f, 0.35f) : new Color(0.95f, 0.40f, 0.40f);
    }

    private void Update()
    {
        TickFps();
        // Update panels that need periodic refresh
        _newItemPanel?.Update();
        if (_devSpeedsShown != BuildMenuUI.DevOverlayOn) ApplyDevSpeeds(BuildMenuUI.DevOverlayOn);

        // All routed through UIKeyBindingManager rather than toggled directly. Toggling a panel
        // straight left every other panel open — the manager is what closes the incumbent first, and
        // what gives the Shift Manager its chance to confirm before losing unsaved edits.
        var keys = UIKeyBindingManager.Instance;

        // Space: pause / resume (Tad, 2026-12-10). Fixed key, like Esc (KeyBindings reserves Space). Resumes at the speed you
        // paused from. Not while typing in a text field or while a menu / modal owns the keyboard.
        if (!JumpInPlayer.IsActive && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && !UIModalGuard.IsCapturing
            && !UIModalGuard.IsBlockingWorld && !IsTyping())
        {
            SetSpeed(Time.timeScale > 0f ? 0f : _resumeSpeed);
            // A button that still has focus from a click would also "press" on Space: drop the focus.
            var focused = GetComponent<UIDocument>()?.rootVisualElement?.panel?.focusController?.focusedElement as VisualElement;
            if (focused is Button) focused.Blur();
        }

        // F1: tooltips on/off (all of them - the world hover cards and the UI cards). For now; may move.
        if (!UIModalGuard.IsCapturing && Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
        {
            bool on = !TooltipSettings.Enabled;
            TooltipSettings.Enabled = on;
            var hover = FindAnyObjectByType<WorldHoverPopupUI>();
            if (hover != null) hover.SetEnabled(on);
            UIToast.Show(on ? "Tooltips ON  (F1)" : "Tooltips OFF  (F1)", 1.5f);
        }

        if (!UIModalGuard.IsCapturing && KeyBindings.Pressed(GameAction.ShiftManager))
            keys.ToggleUI(5);

        // 6 opens the Shift Manager. The Slot Assignment panel that used to live here is still
        // reachable by clicking a rack (PlacementStateMachine -> ShowForAisle); it just no longer has
        // a number key of its own.
        if (!UIModalGuard.IsCapturing && KeyBindings.Pressed(GameAction.Contracts))
            keys.ToggleUI(6);

        if (!UIModalGuard.IsCapturing && KeyBindings.Pressed(GameAction.WorkQueue))
            keys.ToggleUI(7);

        // 8 opens ORDERS (the Contracts panel, relabeled) — kept next to Purchasing on 9.
        if (!UIModalGuard.IsCapturing && KeyBindings.Pressed(GameAction.NewItem))
            keys.ToggleUI(8);

        // 9 opens PURCHASING — the inbound counterpart to Orders on 8.
        if (!UIModalGuard.IsCapturing && KeyBindings.Pressed(GameAction.Purchasing))
            keys.ToggleUI(9);

        // 0 opens the standalone Scheduler panel (dock appointment grid).
        if (!UIModalGuard.IsCapturing && KeyBindings.Pressed(GameAction.Scheduler))
            keys.ToggleUI(0);

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            // Confirmation modals (ConfirmationModal.Show — the Yes/No prompts) only resolve through
            // their own buttons. Escape must not dismiss them, and must not fall through to closing
            // whatever panel is open behind them while a decision is still pending.
            if (ConfirmationModal.IsOpen)
            {
                // handled: swallow the press, do nothing.
            }
            // A hotkey-less sub-popup (the Work Queue's Fill Rate shorts readout) is the innermost
            // thing on screen, so it backs out first — and CloseAuxiliaries returning true is what
            // stops the same press falling through and opening the pause menu behind it.
            else if (keys.CloseAuxiliaries())
            {
                // handled
            }
            // Save/load window takes priority: Escape closes it (and ensures
            // the pause menu doesn't pop back open in the same press) instead
            // of toggling the pause menu.
            else if (_saveLoadController != null && _saveLoadController.IsOpen)
            {
                _saveLoadController.Close();
                _pendingGoToMenu = false;
                _pendingCloseAfterSave = false;
                CloseMenuPopup();
            }
            else if (EmployeeCardOpen())
            {
                // Escape backs out of the open employee card first (which also drops the
                // outline/camera-follow focus via the card's Hide → DropFocus). Only when no
                // card is open does Escape fall through to the pause menu.
                _employeeInfoUI.Hide();
            }
            else if (BuildMenuUI.Instance != null && BuildMenuUI.Instance.IsReportsOpen)
            {
                // Reports is a bottom-bar HUD mode, not a UIKeyBindingManager panel, so it needs its
                // own check here — same priority tier as AnyPanelOpen below (an open full-screen HUD
                // element backing out before the pause menu), just a different owner.
                BuildMenuUI.Instance.CloseReports();
            }
            // The build menu is open: Escape closes it, an item in hand stays. The next one drops the item, the one after opens the pause menu (Mr Savage, 2026-12-22).
            else if (!_menuOpen && BuildMenuUI.Instance != null && BuildMenuUI.Instance.IsBuildOpen)
            {
                BuildMenuUI.Instance.CloseBuildMenu();
            }
            else if (keys.AnyPanelOpen)
            {
                // Any other non-modal UI (Shift Manager, Work Queue, Orders, Purchasing, Scheduler,
                // New Item, Dev Console, Hiring Board, Employee Roster, Employee List) is open.
                // Escape closes it and returns to the game screen instead of opening the pause menu
                // on top of it.
                keys.CloseAll();
            }
            else if (!_menuOpen && PalletCard.IsOpen)
            {
                PalletCard.Close();
            }
            else if (!_menuOpen && ToolOwnsEscape())
            {
                // PlacementStateMachine drops the item in hand on this press.
            }
            else
            {
                ToggleMenuPopup();
            }
        }

        // Reset pending flags if user closed save window without saving
        if ((_pendingGoToMenu || _pendingCloseAfterSave) && _saveLoadController != null)
        {
            bool windowOpen = _saveLoadController.IsOpen;
            if (_saveWindowWasOpen && !windowOpen)
            {
                _pendingGoToMenu = false;
                _pendingCloseAfterSave = false;
            }
            _saveWindowWasOpen = windowOpen;
        }
    }

    // ── Menu popup ────────────────────────────────────────────────

    private PlacementStateMachine _tools;
    private bool ToolOwnsEscape()
    {
        if (_tools == null) _tools = FindAnyObjectByType<PlacementStateMachine>();
        return _tools != null && _tools.OwnsEscape;
    }

    /// <summary>True if the employee info card is currently open (cached lookup).</summary>
    private bool EmployeeCardOpen()
    {
        if (_employeeInfoUI == null) _employeeInfoUI = FindAnyObjectByType<EmployeeInfoUI>();
        return _employeeInfoUI != null && _employeeInfoUI.IsVisible;
    }

    private void ToggleMenuPopup()
    {
        if (_menuOpen) CloseMenuPopup();
        else           OpenMenuPopup();
    }

    private void OpenMenuPopup()
    {
        if (_menuOverlay == null) return;
        _menuOpen = true;
        _menuOverlay.style.display = DisplayStyle.Flex;
        _menuOverlay.pickingMode   = PickingMode.Position;
        // The pause menu blocks EVERYTHING behind it (Tad, 2026-11-08): no world hover or clicks, no order-pallet cards popping up over it
        // (they used to appear when the cursor crossed pallets behind the buttons), no hotkeys, no camera. And it is drawn above every other
        // element of the HUD document, including cards that were pinned before it opened.
        UIModalGuard.PushBlocking(this, () => _menuOpen);
        UIInputGuard.RaiseToFront(_menuOverlay);
    }

    private void CloseMenuPopup()
    {
        if (_menuOverlay == null) return;
        _menuOpen = false;
        _menuOverlay.style.display = DisplayStyle.None;
        _menuOverlay.pickingMode   = PickingMode.Ignore;
        UIModalGuard.Pop(this);   // the world stays blocked for UIModalGuard.WorldGraceSeconds more, so the click that closed the menu cannot also land behind it
    }

    private void OnMenuDirectToMainMenu()
    {
        CloseMenuPopup();
        GoToMainMenu();
    }

    private void OnMenuSave()
    {
        CloseMenuPopup();
        _pendingCloseAfterSave = true;
        _saveWindowWasOpen     = false;
        _saveLoadController?.Open(SaveLoadMode.Save);
    }

    private void OnMenuLoad()
    {
        CloseMenuPopup();
        _saveLoadController?.Open(SaveLoadMode.Load);
    }

    private void OnExitGame()
    {
        CloseMenuPopup();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnSaveCompleted(int _)
    {
        if (_pendingGoToMenu)
        {
            _pendingGoToMenu = false;
            GoToMainMenu();
            return;
        }

        if (_pendingCloseAfterSave)
        {
            _pendingCloseAfterSave = false;
            _saveLoadController?.Close();
        }
    }

    private void GoToMainMenu()
    {
        MainMenuManager.SkipIntro = true;
        GameCore.TitleMenu.TitleMenuScene.Load();   // the title screen (the old MainMenu scene is retired)
    }

    // ── TopBar labels ─────────────────────────────────────────────

    // ── Game speed (time advancer) ────────────────────────────────
    private void WireSpeedControl(VisualElement topBar)
    {
        _spdPause   = topBar.Q<Button>("SpeedPause");
        _spdQuarter = topBar.Q<Button>("SpeedQuarter");
        _spdHalf    = topBar.Q<Button>("SpeedHalf");
        _spd1x      = topBar.Q<Button>("Speed1x");
        _spd2x      = topBar.Q<Button>("Speed2x");
        _spd3x      = topBar.Q<Button>("Speed3x");
        // 5x / 8x on the regular bar (Tad, 2026-11-05: "put them up there on the regular old speed bar").
        _spd5x      = topBar.Q<Button>("Speed5x");
        _spd8x      = topBar.Q<Button>("Speed8x");

        _spdPause?.RegisterCallback<ClickEvent>(_ => SetSpeed(0f));
        _spdQuarter?.RegisterCallback<ClickEvent>(_ => SetSpeed(0.25f));
        _spdHalf?.RegisterCallback<ClickEvent>(_ => SetSpeed(0.5f));
        _spd1x?.RegisterCallback<ClickEvent>(_ => SetSpeed(1f));
        _spd2x?.RegisterCallback<ClickEvent>(_ => SetSpeed(2f));
        _spd3x?.RegisterCallback<ClickEvent>(_ => SetSpeed(3f));
        _spd5x?.RegisterCallback<ClickEvent>(_ => SetSpeed(5f));
        _spd8x?.RegisterCallback<ClickEvent>(_ => SetSpeed(8f));

        IconSkin.ApplyTopBar(topBar);     // picture speed buttons + menu icon (2026-12-20)

        SetSpeed(0f); // always start paused — per Tad's explicit request, so a fresh session (or a
                      // just-loaded save) never has trucks/employees/the clock already moving before
                      // the player has had a chance to look at the state they're starting from.
    }

    /// <summary>Sets the game speed from outside (0 = paused), keeping the speed buttons in step.</summary>
    public void SetGameSpeed(float scale) => SetSpeed(scale);

    /// <summary>Redraws the bar now (after something set the clock without a time event, e.g. HAL's build-only hand-over).</summary>
    public void RefreshNow() => Refresh();

    // Holistic game speed: scales the whole simulation (clock, employees, animation).
    // 0 = paused. Uses Time.timeScale so everything advances together.
    private float _resumeSpeed = 1f;

    /// <summary>True while any UI document has a text field focused (Space must type a space there, not pause).</summary>
    private static bool IsTyping()
    {
        foreach (var doc in UIDocument.FindObjectsByType<UIDocument>())
        {
            var f = doc.rootVisualElement?.panel?.focusController?.focusedElement;
            if (f is TextField || f is TextElement te && te.parent is TextField) return true;
            if (f is VisualElement ve && ve.GetFirstAncestorOfType<TextField>() != null) return true;
        }
        return false;
    }

    /// <summary>HUD phase 1 (2026-12-20): the player sees Pause / 1x / 2x / 3x; the test speeds (1/4, 1/2, 5x, 8x) show only with
    /// the dev overlay (` key). A speed with no visible button (HAL runs at 5x) lights nothing.</summary>
    private bool _devSpeedsShown = true;
    private void ApplyDevSpeeds(bool show)
    {
        _devSpeedsShown = show;
        var d = show ? DisplayStyle.Flex : DisplayStyle.None;
        foreach (var b in new[] { _spdQuarter, _spdHalf, _spd5x, _spd8x }) if (b != null) b.style.display = d;
        SetSpeedHighlight(Time.timeScale);
    }

    private void SetSpeed(float scale)
    {
        Time.timeScale = scale;
        if (scale > 0f) _resumeSpeed = scale;
        SetSpeedHighlight(scale);
    }

    private void SetSpeedHighlight(float scale)
    {
        _spdPause?.RemoveFromClassList("topbar-speed-btn--active");
        _spdQuarter?.RemoveFromClassList("topbar-speed-btn--active");
        _spdHalf?.RemoveFromClassList("topbar-speed-btn--active");
        _spd1x?.RemoveFromClassList("topbar-speed-btn--active");
        _spd2x?.RemoveFromClassList("topbar-speed-btn--active");
        _spd3x?.RemoveFromClassList("topbar-speed-btn--active");
        _spd5x?.RemoveFromClassList("topbar-speed-btn--active");
        _spd8x?.RemoveFromClassList("topbar-speed-btn--active");

        Button active = scale <= 0f ? _spdPause
                      : Mathf.Approximately(scale, 0.25f) ? _spdQuarter
                      : Mathf.Approximately(scale, 0.5f) ? _spdHalf
                      : scale >= 8f ? _spd8x
                      : scale >= 5f ? _spd5x
                      : scale >= 3f ? _spd3x
                      : scale >= 2f ? _spd2x
                                    : _spd1x;
        bool exact = scale <= 0f || Mathf.Approximately(scale, 0.25f) || Mathf.Approximately(scale, 0.5f) ||
                     Mathf.Approximately(scale, 1f) || Mathf.Approximately(scale, 2f) || Mathf.Approximately(scale, 3f) ||
                     Mathf.Approximately(scale, 5f) || Mathf.Approximately(scale, 8f);
        if (!exact || (active != null && active.style.display == DisplayStyle.None)) active = null;
        active?.AddToClassList("topbar-speed-btn--active");
    }

    // Only one of the TopBar dropdowns may be open at a time.
    private void ToggleExclusive(ITopBarPanel panel)
    {
        bool wasOpen = panel.IsVisible;
        _capitalPanel?.Hide();
        _breakdownPanel?.Hide();
        _spentTodayPanel?.Hide();
        _shiftStatusPanel?.Hide();
        _reputationPanel?.Hide();
        if (!wasOpen) panel.Show();
    }

    // ── Auto-close TopBar dropdowns after ~1.5s unhovered ──────────────────────
    // Click opens a panel; if the mouse leaves BOTH the trigger label and the panel itself and
    // stays away, it auto-closes after _panelAutoCloseMs. Hovering either resets the idle clock.
    private const float PanelAutoCloseMs = 1500f;
    private readonly Dictionary<ITopBarPanel, bool> _panelHovered = new();
    private float _panelIdleMs;

    private void RegisterPanelHoverTracking(VisualElement trigger, ITopBarPanel panel)
    {
        _panelHovered[panel] = false;

        trigger.RegisterCallback<MouseEnterEvent>(_ => _panelHovered[panel] = true);
        trigger.RegisterCallback<MouseLeaveEvent>(_ => _panelHovered[panel] = false);
        panel.Root.RegisterCallback<MouseEnterEvent>(_ => _panelHovered[panel] = true);
        panel.Root.RegisterCallback<MouseLeaveEvent>(_ => _panelHovered[panel] = false);
    }

    private void PollPanelAutoClose()
    {
        ITopBarPanel active = _capitalPanel.IsVisible ? _capitalPanel
                            : _breakdownPanel.IsVisible ? _breakdownPanel
                            : _spentTodayPanel.IsVisible ? _spentTodayPanel
                            : _shiftStatusPanel.IsVisible ? _shiftStatusPanel
                            : _reputationPanel.IsVisible ? _reputationPanel
                            : null;

        if (active == null)
        {
            _panelIdleMs = 0f;
            return;
        }

        if (_panelHovered.TryGetValue(active, out bool hovered) && hovered)
        {
            _panelIdleMs = 0f;
            return;
        }

        _panelIdleMs += 100f;
        if (_panelIdleMs < PanelAutoCloseMs) return;

        active.Hide();
        _panelIdleMs = 0f;
    }

    public void SetState(string stateName) { }

    public void SetCell(int x, int y)
    {
        // Cell info moved to DevHud window via TopBar's SetCell routing
        if (_devHud == null) _devHud = FindAnyObjectByType<DevHudWindow>();
        if (_devHud != null) _devHud.SetCell(x, y);
    }
    private DevHudWindow _devHud;

    private int _lastMoney = -1;
    private int _lastRevenueThisHour = -1, _lastExpensesThisHour = -1;
    private int _lastRevenueLastHour = -1, _lastExpensesLastHour = -1;
    private int _lastExpensesToday = -1;
    private int _lastExpensesYesterday = -1;
    private int _lastMinute = -1, _lastHour = -1, _lastDay = -1;
    private int _lastReputationScore = -1;
    private int _lastProfitToday = int.MinValue;
    private TopBarDeltaFx _deltaFx;   // green/red change pop-ups on the capital, expense and reputation boxes

    private void Refresh()
    {
        if (_moneyService == null || _timeService == null) return;

        // Update capital — income shows green, spending red. The -1 sentinel skips the very first read.
        if (_moneyService.CurrentCapital != _lastMoney)
        {
            if (_lastMoney >= 0)
                _deltaFx?.Notify(_money.parent, _moneyService.CurrentCapital - _lastMoney, money: true);
            int prevMoney = _lastMoney;
            _lastMoney = _moneyService.CurrentCapital;
            _money.text = $"${_lastMoney:N0}";
            if (prevMoney >= 0 && System.Math.Abs(_lastMoney - prevMoney) >= 100)   // ignore pennies from the hourly tick
            {
                bool up = _lastMoney > prevMoney;
                GameCore.Hud.HudFx.Flash(_money, up ? new Color(0.45f, 1f, 0.55f) : new Color(1f, 0.45f, 0.4f), _money.resolvedStyle.color, 700);
                GameCore.Hud.HudFx.Pop(_money, 1.08f, 220);
            }
        }

        // Update hourly expense/revenue metrics
        if (_moneyService.ExpensesThisHour != _lastExpensesThisHour ||
            _moneyService.RevenueThisHour != _lastRevenueThisHour ||
            _moneyService.ExpensesLastHour != _lastExpensesLastHour ||
            _moneyService.RevenueLastHour != _lastRevenueLastHour)
        {
            // Only a RISE is new spending; the hour rolling over drops the figure back to 0 and that
            // is not a gain, so it stays silent.
            int hourExpenseRise = _moneyService.ExpensesThisHour - _lastExpensesThisHour;
            if (_lastExpensesThisHour >= 0 && hourExpenseRise > 0)
                _deltaFx?.Notify(_hourly.parent, -hourExpenseRise, money: true);

            _lastExpensesThisHour = _moneyService.ExpensesThisHour;
            _lastRevenueThisHour = _moneyService.RevenueThisHour;
            _lastExpensesLastHour = _moneyService.ExpensesLastHour;
            _lastRevenueLastHour = _moneyService.RevenueLastHour;

        }

        // HUD phase 1 (2026-12-20): the old "Hour Expenses" box now reads today's profit (revenue - expenses so far today).
        // Clicking it still opens the expense breakdown; the hour figures live in that panel.
        int profitToday = _moneyService.RevenueToday - _moneyService.ExpensesToday;
        if (profitToday != _lastProfitToday)
        {
            _lastProfitToday = profitToday;
            _hourly.text = profitToday >= 0 ? $"Today: +${profitToday:N0}" : $"Today: -${-profitToday:N0}";
            _hourly.style.color = profitToday >= 0 ? new Color(0.45f, 0.86f, 0.42f) : new Color(1f, 0.42f, 0.36f);
        }

        // Update daily expense metrics
        if (_moneyService.ExpensesToday != _lastExpensesToday ||
            _moneyService.ExpensesYesterday != _lastExpensesYesterday)
        {
            int todayExpenseRise = _moneyService.ExpensesToday - _lastExpensesToday;
            if (_lastExpensesToday >= 0 && todayExpenseRise > 0)
                _deltaFx?.Notify(_spent.parent, -todayExpenseRise, money: true);

            _lastExpensesToday = _moneyService.ExpensesToday;
            _lastExpensesYesterday = _moneyService.ExpensesYesterday;
            _spent.text = $"Today: ${_lastExpensesToday:N0} | Yesterday: ${_lastExpensesYesterday:N0}";
        }

        // Update reputation — resolved lazily (not cached at Init) for the same reason
        // ReputationPanel does: GameContext can construct TopBarUI before ReputationService.
        if (ServiceLocator.TryGet(out ReputationService reputation) && reputation != null &&
            reputation.Score != _lastReputationScore)
        {
            if (_lastReputationScore >= 0)
                _deltaFx?.Notify(_reputation.parent, reputation.Score - _lastReputationScore, money: false);
            _lastReputationScore = reputation.Score;
            // A brand-new company read "Unknown(0)" in alarm red; it now reads "New" in plain white until it earns a score.
            bool fresh = reputation.Score == 0;
            _reputation.text = fresh ? "Rep: New" : $"Rep: {ReputationService.BandLabel(reputation.Band)} ({reputation.Score})";
            _reputation.style.color = fresh ? new Color(0.93f, 0.96f, 0.98f) : ReputationService.ColorFor(reputation.Score);
            _reputationPanel?.RefreshIfVisible();
        }

        if (_timeService.Minute != _lastMinute ||
            _timeService.Hour   != _lastHour   ||
            _timeService.Day    != _lastDay)
        {
            _lastMinute = _timeService.Minute;
            _lastHour   = _timeService.Hour;
            _lastDay    = _timeService.Day;
            _time.text  = $"{GameWeek.Label(_lastDay)}  {_lastHour:00}:{_lastMinute:00}";
            _shiftStatusPanel?.RefreshIfVisible();
        }
    }

    // ── In-game settings ──────────────────────────────────────────

    private void OnMenuSettings()
    {
        CloseMenuPopup();
        _settingsPanel?.Open();
    }

    // ── Event handlers for new GameEvents-based system ────────────────

    private void OnMoneyChangedEvent(string eventId, int newBalance)
    {
        Refresh();
    }

    private void OnTimePassedEvent(string eventId, SimulationTimeData timeData)
    {
        Refresh();
    }

    private void OnDestroy()
    {
        // Unsubscribe from new GameEvents if EventManager is available
        if (_eventManager != null)
        {
            _eventManager.Unsubscribe<int>(GameEvents.Economy.OnMoneyChanged, OnMoneyChangedEvent);
            _eventManager.Unsubscribe<SimulationTimeData>(GameEvents.Time.OnMinutePassed, OnTimePassedEvent);
        }
        else
        {
            // Unsubscribe from legacy events if they were used as fallback
            if (_moneyService != null) _moneyService.OnMoneyChanged -= Refresh;
            if (_timeService  != null) _timeService.OnTimeChanged   -= Refresh;
        }

        if (SaveManager.Instance != null)
            SaveManager.Instance.OnSaveCompleted -= OnSaveCompleted;
        _breakdownPanel?.Dispose();
        _capitalPanel?.Dispose();
        _spentTodayPanel?.Dispose();
        _shiftStatusPanel?.Dispose();
        _reputationPanel?.Dispose();
        _shiftManagerPanel?.Dispose();
        _slotAssignmentPanel?.Dispose();
        _workQueuePanel?.Dispose();
    }
}
