// METADATA file_path: Assets/1. Scripts/2. UI/EmployeeListPanelController.cs
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;

/// <summary>
/// Modal employee list + detail panel.
/// Uses its own UIDocument (not shared with HUD) — following the SaveLoadWindow pattern.
///
/// Open via EmployeeListPanelController.Instance?.Open() — or press the 4 key in play mode.
/// Wire in UIBootstrapper via [SerializeField] or FindObjectOfType.
/// Implements IUIPanel for keybinding exclusivity via UIKeyBindingManager.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class EmployeeListPanelController : MonoBehaviour, IUIPanel
{
    // ─── Singleton ────────────────────────────────────────────────────────────
    public static EmployeeListPanelController Instance { get; private set; }

    // ─── Serialized ───────────────────────────────────────────────────────────
    [SerializeField] private VisualTreeAsset _listItemTemplate;
    [SerializeField] private RoleIconLibrary _roleIconLibrary;

    [Header("Behaviour")]
    [Tooltip("Toggle the employee list with the 4 key in play mode.")]
    [SerializeField] private bool _enableHotkey = true;

    // ─── State ────────────────────────────────────────────────────────────────
    private UIDocument _doc;
    private VisualElement _overlay;
    private VisualElement _modal;
    private Button _closeButton;
    private ResizableWindow _resizer;   // edge grips + the title-bar resize button
    private DraggableWindow _dragger;   // drag-by-title-bar + reset-on-X
    private Button _scaleButton;
    private Label _employeeCountLabel;
    private ScrollView _scrollView;
    private VisualElement _listContainer;

    // Filter buttons
    private Button _filterAll;
    private Button _filterActive;
    private Button _filterInjured;
    private Button _filterFormer;

    // Detail panel
    private VisualElement _detailColumn;
    private VisualElement _detailPlaceholder;
    private Label _detailName;
    private Label _detailId;
    private Label _detailStatusBadge;
    private VisualElement _detailJobIcon;

    // Stat bars
    private VisualElement _detailFatigueFill, _detailSafetyFill, _detailMoraleFill, _detailSkillFill;
    private Label _detailFatigueVal, _detailSafetyVal, _detailMoraleVal, _detailSkillVal, _detailSkillLevel;

    // Employment info
    private Label _detailWage, _detailHireDate, _detailTotalPaid;

    // Schedule
    private VisualElement _scheduleWeek;
    private Label _scheduleNotes;

    // Injury
    private VisualElement _injurySection;
    private Label _injuryDescription;
    private Label _injuryRecovery;

    // Action buttons
    private Button _actionFire, _actionSuspend, _actionLeave;
    private Button _actionReactivate, _actionInjure, _actionRecover;

    // Row tracking
    private readonly List<VisualElement> _rows = new List<VisualElement>();
    private EmployeeRecord _selectedRecord;
    private string _activeFilter = "all";

    // Camera cache for locate-button
    private FreeLookCamera _camera;

    // Subscription guard
    private bool _subscribed;
    private Coroutine _subscribeRetry;

    // ─── Unity lifecycle ──────────────────────────────────────────────────────
    private void Awake()
    {
        // Newcomer wins — see the matching note in HiringBoardUI.Awake. This is a plain scene object,
        // so on a scene load the fresh instance owns the live UIDocument; the old guard destroyed it
        // instead and left key 4 unregistered for the rest of the session.
        // First instance wins; the panel is DontDestroyOnLoad and outlives scene loads. See the fuller
        // note in HiringBoardUI.Awake — re-registration after a scene load is handled in Update.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // Register with UIKeyBindingManager for keybinding exclusivity (key 4)
        if (UIKeyBindingManager.Instance != null)
        {
            Debug.Log("[EmployeeListPanelController.Awake] Registering with UIKeyBindingManager for key 4");
            UIKeyBindingManager.Instance.RegisterUI(4, this);
        }
        else
        {
            Debug.LogWarning("[EmployeeListPanelController.Awake] UIKeyBindingManager.Instance is null!");
        }
    }

    private void Start()
    {
        if (UIKeyBindingManager.Instance != null)
        {
            Debug.Log("[EmployeeListPanelController.Start] Registering with UIKeyBindingManager for key 4");
            UIKeyBindingManager.Instance.RegisterUI(4, this);
        }
    }

    private void OnDisable()
    {
        EmployeePhotoBooth.OnPortraitUpdated -= OnPortraitChanged;
        UnsubscribeFromRegistry();
    }

    private void Update()
    {
        if (!_enableHotkey || UIModalGuard.IsCapturing) return;

        // Debug all keys pressed this frame
        if (Keyboard.current != null)
        {
            if (Keyboard.current.digit1Key.wasPressedThisFrame) Debug.Log("[EmployeeListPanelController.Update] digit1Key detected!");
            if (Keyboard.current.digit2Key.wasPressedThisFrame) Debug.Log("[EmployeeListPanelController.Update] digit2Key detected!");
            if (Keyboard.current.digit3Key.wasPressedThisFrame) Debug.Log("[EmployeeListPanelController.Update] digit3Key detected!");
            if (Keyboard.current.digit4Key.wasPressedThisFrame) Debug.Log("[EmployeeListPanelController.Update] digit4Key detected!");
        }

        if (KeyBindings.Pressed(GameAction.EmployeeList))
        {
            Debug.Log("[EmployeeListPanelController] Digit4Key triggered, calling ToggleUI(4)");
            // Route through UIKeyBindingManager for exclusivity
            if (UIKeyBindingManager.Instance != null)
            {
                Debug.Log("[EmployeeListPanelController] UIKeyBindingManager.Instance found, calling ToggleUI(4)");
                UIKeyBindingManager.Instance.ToggleUI(4, this);
            }
            else
            {
                Debug.LogWarning("[EmployeeListPanelController] UIKeyBindingManager.Instance is null, falling back to direct toggle");
                Toggle();  // Fallback if manager not available
            }
        }
    }

    private void OnPortraitChanged(EmployeeRecord _) { if (IsOpen) RebuildList(); }

    private void OnEnable()
    {
        EmployeePhotoBooth.OnPortraitUpdated -= OnPortraitChanged;
        EmployeePhotoBooth.OnPortraitUpdated += OnPortraitChanged;
        _doc = GetComponent<UIDocument>();
        if (_doc == null)
        {
            Debug.LogError("[EmployeeListPanel] No UIDocument found on GameObject.");
            return;
        }

        var root = _doc.rootVisualElement;
        if (root == null) return;

        // Own document must draw above the HUD document (top bar + panels 5-9 built into it),
        // matching HiringBoardUI/ToolsWindowController/EmployeeRosterUI. Without this the panel was
        // left at its stale scene-serialized sortingOrder, well below UILayers.Hud.
        _doc.sortingOrder = UILayers.WindowAboveHud;

        // Overlay / modal
        _overlay = root.Q<VisualElement>("employee-overlay");
        _modal = root.Q<VisualElement>("employee-modal");

        // The overlay is full-screen in the UXML and goes pickable while open, which would swallow
        // clicks on the bottom bar's buttons and the Build/Play tabs. Reserve the HUD's strip — see
        // the note on workqueue-overlay in WorkQueuePanel.Build.
        if (_overlay != null) _overlay.style.bottom = BuildMenuUI.BottomHudReservedHeight;
        _closeButton = root.Q<Button>("close-button");
        _employeeCountLabel = root.Q<Label>("employee-count");

        // Standard corner: resize on the left, close on the right — same chrome as ContractsPanel (6).
        // onClose is null because the ClickEvent handler registered later already closes; wiring both
        // would fire twice on a single click.
        _resizer = new ResizableWindow(_modal, minW: 720f, minH: 420f, grip: 10f, titleInset: 62f);
        (_scaleButton, _) = PanelTitleChrome.Adopt(_closeButton, _resizer, onClose: null);

        // Drag the modal by its title bar (session-only position memory), same pattern as the
        // Employee Roster (3) and Contracts (6) panels. Missing this was why the panel couldn't
        // be moved at all — every other numbered panel wires a DraggableWindow, this one never did.
        var titleBar = root.Q<VisualElement>(className: "title-bar");
        _dragger = new DraggableWindow(_modal, titleBar, _closeButton);

        // List
        _scrollView = root.Q<ScrollView>("employee-scroll");
        _listContainer = root.Q<VisualElement>("employee-list-container");

        // Filters
        _filterAll = root.Q<Button>("filter-all");
        _filterActive = root.Q<Button>("filter-active");
        _filterInjured = root.Q<Button>("filter-injured");
        _filterFormer = root.Q<Button>("filter-former");

        // Detail
        _detailColumn = root.Q<VisualElement>("detail-column");
        _detailPlaceholder = root.Q<VisualElement>("detail-placeholder");
        _detailName = root.Q<Label>("detail-name");
        _detailId = root.Q<Label>("detail-id");
        _detailStatusBadge = root.Q<Label>("detail-status-badge");
        _detailJobIcon = root.Q<VisualElement>("detail-job-icon");

        _detailFatigueFill = root.Q<VisualElement>("detail-fatigue-fill");
        _detailSafetyFill = root.Q<VisualElement>("detail-safety-fill");
        _detailMoraleFill = root.Q<VisualElement>("detail-morale-fill");
        _detailSkillFill = root.Q<VisualElement>("detail-skill-fill");

        _detailFatigueVal = root.Q<Label>("detail-fatigue-val");
        _detailSafetyVal = root.Q<Label>("detail-safety-val");
        _detailMoraleVal = root.Q<Label>("detail-morale-val");
        _detailSkillVal = root.Q<Label>("detail-skill-val");
        _detailSkillLevel = root.Q<Label>("detail-skill-level");

        _detailWage = root.Q<Label>("detail-wage");
        _detailHireDate = root.Q<Label>("detail-hire-date");
        _detailTotalPaid = root.Q<Label>("detail-total-paid");

        _scheduleWeek = root.Q<VisualElement>("schedule-week");
        _scheduleNotes = root.Q<Label>("schedule-notes");

        BuildMoodSection();

        _injurySection = root.Q<VisualElement>("injury-section");
        _injuryDescription = root.Q<Label>("injury-description");
        _injuryRecovery = root.Q<Label>("injury-recovery");

        _actionFire = root.Q<Button>("action-fire");
        _actionSuspend = root.Q<Button>("action-suspend");
        _actionLeave = root.Q<Button>("action-leave");
        _actionReactivate = root.Q<Button>("action-reactivate");
        _actionInjure = root.Q<Button>("action-injure");
        _actionRecover = root.Q<Button>("action-recover");

        // ── Wire events ───────────────────────────────────────────────────────
        _closeButton?.RegisterCallback<ClickEvent>(_ => { _dragger?.ResetToOriginal(); Close(); });

        _filterAll?.RegisterCallback<ClickEvent>(_ => SetFilter("all"));
        _filterActive?.RegisterCallback<ClickEvent>(_ => SetFilter("active"));
        _filterInjured?.RegisterCallback<ClickEvent>(_ => SetFilter("injured"));
        _filterFormer?.RegisterCallback<ClickEvent>(_ => SetFilter("former"));

        // Action buttons — delegate to EmployeeLifecycleService
        _actionFire?.RegisterCallback<ClickEvent>(_ => FireSelected());
        _actionSuspend?.RegisterCallback<ClickEvent>(_ => SuspendSelected());
        _actionLeave?.RegisterCallback<ClickEvent>(_ => LeaveSelected());
        _actionReactivate?.RegisterCallback<ClickEvent>(_ => ReactivateSelected());
        _actionInjure?.RegisterCallback<ClickEvent>(_ => InjureSelected());
        _actionRecover?.RegisterCallback<ClickEvent>(_ => RecoverSelected());

        // Subscribe to registry events for live updates (lazy/retry)
        TrySubscribeToRegistry();

        Close();

        // Re-register with UIKeyBindingManager in case it was created after Awake
        if (UIKeyBindingManager.Instance != null)
            UIKeyBindingManager.Instance.RegisterUI(4, this);
    }

    // ─── Open / Close ─────────────────────────────────────────────────────────
    public void Open()
    {
        if (_overlay == null) return;
        _overlay.style.display = DisplayStyle.Flex;
        _overlay.pickingMode = PickingMode.Position;
        _modal.pickingMode = PickingMode.Position;
        _resizer?.ResetToNormal();
        PanelTitleChrome.SyncScaleGlyph(_scaleButton, _resizer);
        TrySubscribeToRegistry(); // ensure subscription alive on open
        RebuildList();
    }

    public void Close()
    {
        if (_overlay == null) return;
        _overlay.style.display = DisplayStyle.None;
        _overlay.pickingMode = PickingMode.Ignore;
        _modal.pickingMode = PickingMode.Ignore;
    }

    public void Toggle()
    {
        if (_overlay != null && _overlay.style.display == DisplayStyle.Flex)
            Close();
        else
            Open();
    }

    /// <summary>IUIPanel implementation: true if this panel is currently visible.</summary>
    public bool IsOpen => _overlay != null && _overlay.style.display == DisplayStyle.Flex;

    // IUIPanel interface wrappers
    void IUIPanel.Show() => Open();
    void IUIPanel.Hide() => Close();

    // ─── Registry subscription (lazy/retry) ──────────────────────────────────
    private void TrySubscribeToRegistry()
    {
        if (_subscribed) return;

        var registry = EmployeeRegistry.Instance;
        if (registry != null)
        {
            registry.OnEmployeeAdded   += OnRegistryChanged;
            registry.OnEmployeeRemoved += OnRegistryChanged;
            _subscribed = true;
            if (_subscribeRetry != null)
            {
                StopCoroutine(_subscribeRetry);
                _subscribeRetry = null;
            }
            return;
        }

        // Registry not spawned yet — start polling
        if (_subscribeRetry == null)
            _subscribeRetry = StartCoroutine(SubscribeRetryLoop());
    }

    private IEnumerator SubscribeRetryLoop()
    {
        var wait = new WaitForSeconds(0.25f);
        while (!_subscribed)
        {
            yield return wait;
            TrySubscribeToRegistry();
        }
    }

    private void UnsubscribeFromRegistry()
    {
        if (_subscribeRetry != null)
        {
            StopCoroutine(_subscribeRetry);
            _subscribeRetry = null;
        }

        if (!_subscribed) return;

        var registry = EmployeeRegistry.Instance;
        if (registry != null)
        {
            registry.OnEmployeeAdded   -= OnRegistryChanged;
            registry.OnEmployeeRemoved -= OnRegistryChanged;
        }
        _subscribed = false;
    }

    private void OnRegistryChanged(EmployeeIdentity _) => RebuildList();

    // ─── List building ────────────────────────────────────────────────────────
    private void RebuildList()
    {
        if (_listContainer == null) return;

        // Clear existing rows
        _listContainer.Clear();
        _rows.Clear();

        var registry = EmployeeRegistry.Instance;
        if (registry == null) return;

        var all = registry.All;
        int count = 0;

        foreach (var identity in all)
        {
            if (identity?.Record == null) continue;
            var record = identity.Record;

            // Apply filter
            if (!PassesFilter(record)) continue;

            var row = BuildRow(record, identity);
            _listContainer.Add(row);
            _rows.Add(row);
            count++;
        }

        if (_employeeCountLabel != null)
            _employeeCountLabel.text = $"({count})";

        // If selected record no longer in filtered list, clear selection
        if (_selectedRecord != null && !_rows.Exists(r => r.userData == _selectedRecord))
        {
            SelectRecord(null);
        }
    }

    private VisualElement BuildRow(EmployeeRecord record, EmployeeIdentity identity)
    {
        if (_listItemTemplate == null)
        {
            Debug.LogError("[EmployeeListPanel] List item template is not assigned.");
            return new VisualElement();
        }

        var row = _listItemTemplate.Instantiate();
        row.userData = record;

        // Status dot
        var dot = row.Q<VisualElement>("status-dot");
        ApplyStatusDot(dot, record);

        // Name + ID
        var nameLabel = row.Q<Label>("row-name");
        var idLabel = row.Q<Label>("row-id");
        if (nameLabel != null) nameLabel.text = record.employeeName;
        if (idLabel != null) idLabel.text = record.employeeId;

        // Mini bars (fatigue, safety, morale, skill)
        var fatigueFill = row.Q<VisualElement>("row-fatigue-fill");
        var safetyFill = row.Q<VisualElement>("row-safety-fill");
        var moraleFill = row.Q<VisualElement>("row-morale-fill");
        var skillFill = row.Q<VisualElement>("row-skill-fill");
        if (fatigueFill != null) fatigueFill.style.width = Length.Percent(Mathf.Clamp(record.fatigue, 0f, 100f));
        if (safetyFill != null) safetyFill.style.width = Length.Percent(Mathf.Clamp(record.safety, 0f, 100f));
        if (moraleFill != null) moraleFill.style.width = Length.Percent(Mathf.Clamp(record.morale, 0f, 100f));
        if (skillFill != null) skillFill.style.width = Length.Percent(Mathf.Clamp(record.skill, 0f, 100f));

        // Shift label
        var shiftLabel = row.Q<Label>("row-shift");
        if (shiftLabel != null)
            shiftLabel.text = record.shift.ToString().ToUpper();

        // ── Role icon ─────────────────────────────────────────────────────────
        var roleIcon = row.Q<VisualElement>("row-role-icon");
        if (_roleIconLibrary != null && roleIcon != null)
        {
            var sprite = _roleIconLibrary.GetIcon(record.role);
            if (sprite != null)
                roleIcon.style.backgroundImage = new StyleBackground(sprite);
        }

        // ── Locate button ─────────────────────────────────────────────────────
        var locBtn = row.Q<Button>("row-location-btn");
        if (locBtn != null)
        {
            var capturedRecord = record;
            var capturedIdentity = identity;
            locBtn.clicked += () => FocusCameraOn(capturedIdentity, capturedRecord);
        }

        // ── Task label ────────────────────────────────────────────────────────
        var taskLabel = row.Q<Label>("row-task");
        if (taskLabel != null)
        {
            // TODO: map to AI FSM state (Putting Up Pallet / Bringing Down Pallet / Staging a Pallet)
            taskLabel.text = "ToBeImplemented";
        }

        // ── Performance label ─────────────────────────────────────────────────
        var perfLabel = row.Q<Label>("row-performance");
        if (perfLabel != null)
        {
            var metric = record.role.PerformanceMetric();
            perfLabel.text = metric switch
            {
                EmployeePerformanceMetric.CasesPerHour   => "-- CPH",   // TODO: real CPH when work-tracking exists
                EmployeePerformanceMetric.PalletsPerHour => "-- PPH",   // TODO: real PPH
                _                                        => "Indirect"
            };
        }

        // Click to select
        row.RegisterCallback<ClickEvent>(_ => SelectRecord(record));

        // Highlight if selected
        if (_selectedRecord == record)
            row.AddToClassList("employee-row-selected");

        return row;
    }

    // ─── Selection ────────────────────────────────────────────────────────────
    private void SelectRecord(EmployeeRecord record)
    {
        _selectedRecord = record;

        // Update row highlights
        foreach (var row in _rows)
        {
            bool isSelected = row.userData == record;
            if (isSelected)
                row.AddToClassList("employee-row-selected");
            else
                row.RemoveFromClassList("employee-row-selected");
        }

        if (record == null)
        {
            _detailColumn.style.display = DisplayStyle.None;
            _detailPlaceholder.style.display = DisplayStyle.Flex;
            return;
        }

        _detailColumn.style.display = DisplayStyle.Flex;
        _detailPlaceholder.style.display = DisplayStyle.None;

        RefreshDetailPanel(record);
    }

    // ─── Detail panel refresh ────────────────────────────────────────────────
    private void RefreshDetailPanel(EmployeeRecord record)
    {
        // Header
        if (_detailName != null) _detailName.text = record.employeeName;
        if (_detailId != null) _detailId.text = record.employeeId;

        // Portrait
        if (_detailJobIcon != null)
        {
            Sprite customSprite = EmployeePhotoBooth.ResolveDisplaySprite(record);

            if (customSprite != null)
            {
                _detailJobIcon.style.backgroundImage = new StyleBackground(customSprite);
            }
            else
            {
                string resourceKey = !string.IsNullOrEmpty(record.avatarResourceKey)
                    ? $"EmployeeAssets/{record.avatarResourceKey}"
                    : (record.gender == EmployeeGender.Female ? "EmployeeAssets/Female/avatar_01" : "EmployeeAssets/Male/avatar_01");

                var tex = Resources.Load<Texture2D>(resourceKey);
                if (tex != null)
                {
                    _detailJobIcon.style.backgroundImage = Background.FromTexture2D(tex);
                }
                else
                {
                    Debug.LogWarning($"[EmployeeListPanel] Portrait not found at Resources/{resourceKey} for employee {record.employeeName} (key='{record.avatarResourceKey}')");
                    _detailJobIcon.style.backgroundImage = StyleKeyword.None;
                    // Show a gender-tinted fallback color so blank is obvious
                    _detailJobIcon.style.backgroundColor = record.gender == EmployeeGender.Female
                        ? new Color(0.7f, 0.3f, 0.5f, 0.6f)
                        : new Color(0.2f, 0.5f, 0.8f, 0.6f);
                }
            }
        }

        // Status badge
        if (_detailStatusBadge != null)
        {
            _detailStatusBadge.text = record.status == EmploymentStatus.Terminated
                ? EmployeePhotoBooth.TerminatedPlaceholderLabel
                : record.status.ToString().ToUpper();
            _detailStatusBadge.RemoveFromClassList("status-active");
            _detailStatusBadge.RemoveFromClassList("status-injured");
            _detailStatusBadge.RemoveFromClassList("status-onleave");
            _detailStatusBadge.RemoveFromClassList("status-suspended");
            _detailStatusBadge.RemoveFromClassList("status-terminated");
            _detailStatusBadge.RemoveFromClassList("status-resigned");
            _detailStatusBadge.RemoveFromClassList("status-deceased");

            string statusClass = record.status switch
            {
                EmploymentStatus.Active => "status-active",
                EmploymentStatus.OnLeave => "status-onleave",
                EmploymentStatus.Injured => "status-injured",
                EmploymentStatus.Suspended => "status-suspended",
                EmploymentStatus.Terminated => "status-terminated",
                EmploymentStatus.Resigned => "status-resigned",
                EmploymentStatus.Deceased => "status-deceased",
                _ => "status-active"
            };
            _detailStatusBadge.AddToClassList(statusClass);
        }

        // Stat bars
        SetBar(_detailFatigueFill, _detailFatigueVal, record.fatigue);
        SetBar(_detailSafetyFill, _detailSafetyVal, record.safety);
        SetBar(_detailMoraleFill, _detailMoraleVal, record.morale);
        SetBar(_detailSkillFill, _detailSkillVal, record.skill);

        if (_detailSkillLevel != null)
            _detailSkillLevel.text = $"LVL {record.skillLevel}";

        // Employment
        if (_detailWage != null) _detailWage.text = $"${record.hourlyWage:F2}/hr";
        if (_detailHireDate != null) _detailHireDate.text = record.hireDateIso;
        if (_detailTotalPaid != null) _detailTotalPaid.text = $"${record.totalWagesPaid:F2}";

        // Mood meter + traits
        RefreshMoodSection(record);

        // Schedule
        RebuildScheduleOverview(record);

        // Injury
        if (record.isInjured)
        {
            if (_injurySection != null) _injurySection.style.display = DisplayStyle.Flex;
            if (_injuryDescription != null) _injuryDescription.text = record.injuryDescription;
            if (_injuryRecovery != null) _injuryRecovery.text = $"{record.injuryRecoveryDaysLeft} DAYS REMAINING";
        }
        else
        {
            if (_injurySection != null) _injurySection.style.display = DisplayStyle.None;
        }

        // Action button state
        UpdateActionButtons(record);
    }

    /// <summary>The week from the Shift Manager plan (key 5): each day's start time, or OFF. Sun..Sat, today outlined.</summary>
    private void RebuildScheduleOverview(EmployeeRecord record)
    {
        if (_scheduleWeek == null) return;
        _scheduleWeek.Clear();

        int today = GameWeek.Today;
        var plan = ShiftClock.PlanFor(record, today) ?? new ShiftPlan();
        bool scheduled = ShiftClock.IsScheduled(record);
        int todayDow = GameWeek.DayOfWeek(today);

        for (int i = 0; i < 7; i++)
        {
            var dayCell = new VisualElement();
            dayCell.AddToClassList("schedule-day");
            int start = plan.StartOn(i);
            if (start < 0) dayCell.AddToClassList("schedule-day-off");
            if (i == todayDow) StaffUIKit.Box(dayCell, StaffUIKit.Warn, 1, 4);

            var dayNameLabel = new Label(GameWeek.Short[i]);
            dayNameLabel.AddToClassList("schedule-day-name");
            dayCell.Add(dayNameLabel);

            var shiftLabel = new Label(!scheduled ? "ALL" : start < 0 ? "OFF" : GameWeek.Clock(start));
            shiftLabel.AddToClassList("schedule-day-shift");
            shiftLabel.style.fontSize = 11;
            if (start >= 0 && GameWeek.IsNightStart(start)) shiftLabel.style.color = StaffUIKit.NightText;
            dayCell.Add(shiftLabel);

            _scheduleWeek.Add(dayCell);
        }

        if (_scheduleNotes != null)
        {
            string text;
            if (!scheduled) text = "No schedule yet: works around the clock. Set one in the Shift Manager (key 5).";
            else
            {
                text = $"{(plan.tenHour ? "10" : "8")} h shifts, {plan.WeeklyPaidHours:0} h a week. {ShiftClock.Describe(record, GameWeek.NowMinute)}.";
                if (record.pendingEffectiveDay >= 0)
                    text += $" New schedule from Day {record.pendingEffectiveDay} ({GameWeek.Short[GameWeek.DayOfWeek(record.pendingEffectiveDay)]}).";
            }
            _scheduleNotes.text = text;
        }
    }

    // ── Mood meter + traits (2026-12-10) ─────────────────────────────────────────────────────────────────
    private VisualElement _moodSection, _moodNeg, _moodPos, _traitList;
    private Label _moodWord, _moodHint, _prefLabel;

    /// <summary>Code-built section placed right under STATS: the slow background mood as a centre-zero meter (left of
    /// the line is bad, right is good), the three traits with what each does, and the shift preference.</summary>
    private void BuildMoodSection()
    {
        if (_moodSection != null || _detailMoraleFill == null) return;
        VisualElement stats = _detailMoraleFill;
        while (stats != null && !stats.ClassListContains("detail-section")) stats = stats.parent;
        if (stats?.parent == null) return;

        _moodSection = new VisualElement();
        _moodSection.AddToClassList("detail-section");
        var header = new Label("MOOD & TRAITS");
        header.AddToClassList("section-header");
        _moodSection.Add(header);

        var track = new VisualElement();
        track.style.height = 16;
        track.style.flexDirection = FlexDirection.Row;
        track.style.backgroundColor = new Color(0f, 0f, 0f, 0.35f);
        StaffUIKit.Radius(track, 8);
        track.style.overflow = Overflow.Hidden;
        track.style.marginTop = 4;

        var left = new VisualElement { style = { flexGrow = 1, flexBasis = 0, flexDirection = FlexDirection.RowReverse } };
        _moodNeg = new VisualElement { style = { backgroundColor = StaffUIKit.Bad, height = Length.Percent(100) } };
        left.Add(_moodNeg);
        var mid = new VisualElement { style = { width = 2, backgroundColor = StaffUIKit.Title } };
        var right = new VisualElement { style = { flexGrow = 1, flexBasis = 0, flexDirection = FlexDirection.Row } };
        _moodPos = new VisualElement { style = { backgroundColor = StaffUIKit.Good, height = Length.Percent(100) } };
        right.Add(_moodPos);
        track.Add(left); track.Add(mid); track.Add(right);
        _moodSection.Add(track);

        var ends = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 2 } };
        ends.Add(StaffUIKit.Text("unhappy", 10, StaffUIKit.Faint));
        _moodWord = StaffUIKit.Text("", 13, StaffUIKit.Title, true);
        _moodWord.style.flexGrow = 1;
        _moodWord.style.unityTextAlign = TextAnchor.MiddleCenter;
        ends.Add(_moodWord);
        ends.Add(StaffUIKit.Text("happy", 10, StaffUIKit.Faint));
        _moodSection.Add(ends);

        _moodHint = StaffUIKit.Text("", 11, StaffUIKit.Subtle);
        _moodHint.style.whiteSpace = WhiteSpace.Normal;
        _moodHint.style.marginTop = 2;
        _moodSection.Add(_moodHint);

        _traitList = new VisualElement { style = { marginTop = 8 } };
        _moodSection.Add(_traitList);

        _prefLabel = StaffUIKit.Text("", 12, StaffUIKit.Subtle, true);
        _prefLabel.style.marginTop = 6;
        _moodSection.Add(_prefLabel);

        stats.parent.Insert(stats.parent.IndexOf(stats) + 1, _moodSection);
    }

    private void RefreshMoodSection(EmployeeRecord r)
    {
        if (_moodSection == null) BuildMoodSection();
        if (_moodSection == null || r == null) return;
        EmployeeTraits.EnsureRolled(r);

        float mood = Mathf.Clamp(r.moodBalance, -100f, 100f);
        _moodNeg.style.width = Length.Percent(Mathf.Max(0f, -mood));
        _moodPos.style.width = Length.Percent(Mathf.Max(0f, mood));
        _moodWord.text = $"{EmployeeMorale.MoodWord(mood)} ({StaffUIKit.Signed(Mathf.Round(mood))})";
        _moodWord.style.color = mood >= 25f ? StaffUIKit.Good : mood <= -25f ? StaffUIKit.Bad : StaffUIKit.Title;
        _moodHint.text = $"The slow mood meter: good days nudge it right, bad days left. Morale drifts toward {EmployeeMorale.DriftTarget(r):0}.";

        _traitList.Clear();
        for (int i = 0; i < (r.traits?.Count ?? 0); i++)
        {
            var t = r.traits[i];
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexStart, marginBottom = 4 } };
            var chip = StaffUIKit.Text(EmployeeTraits.Name(t), 12, t.good ? StaffUIKit.Good : StaffUIKit.Bad, true);
            chip.style.backgroundColor = t.good ? new Color(0.12f, 0.30f, 0.17f, 1f) : new Color(0.36f, 0.13f, 0.12f, 1f);
            StaffUIKit.Radius(chip, 9);
            StaffUIKit.Pad(chip, 2, 8);
            chip.style.flexShrink = 0;
            chip.style.minWidth = 118;
            chip.style.unityTextAlign = TextAnchor.MiddleCenter;
            row.Add(chip);
            string desc = EmployeeTraits.Description(t.pair, t.good);
            if (i == EmployeeTraits.WaveringSlot) desc += " (Changes with morale.)";
            var d = StaffUIKit.Text(desc, 11, StaffUIKit.Subtle);
            d.style.whiteSpace = WhiteSpace.Normal;
            d.style.flexShrink = 1;
            d.style.marginLeft = 8;
            row.Add(d);
            _traitList.Add(row);
        }

        _prefLabel.text = r.shiftPreference switch
        {
            ShiftPreference.Days => "Prefers DAY shifts (start before 17:00).",
            ShiftPreference.Nights => "Prefers NIGHT shifts (start 17:00 or later).",
            _ => "Happy on days or nights.",
        };
    }

    private void UpdateActionButtons(EmployeeRecord record)
    {
        bool isActive = record.status == EmploymentStatus.Active;
        bool isTerminated = record.status == EmploymentStatus.Terminated
                         || record.status == EmploymentStatus.Resigned
                         || record.status == EmploymentStatus.Deceased;
        bool isInjured = record.isInjured;

        SetButtonEnabled(_actionFire, isActive);
        SetButtonEnabled(_actionSuspend, isActive);
        SetButtonEnabled(_actionLeave, isActive);
        SetButtonEnabled(_actionReactivate, !isActive && !isTerminated);
        SetButtonEnabled(_actionInjure, isActive && !isInjured);
        SetButtonEnabled(_actionRecover, isInjured);
    }

    private void SetButtonEnabled(Button btn, bool enabled)
    {
        if (btn == null) return;
        btn.SetEnabled(enabled);
        btn.style.opacity = enabled ? 1f : 0.35f;
    }

    // ─── Action handlers ──────────────────────────────────────────────────────
    private void FireSelected()
    {
        if (_selectedRecord == null) return;

        // Route through the shared termination service so firing here does the full process
        // (archive + unregister + walk-off), identical to the roster and info card. Fall back
        // to a record-only fire if the live scene object isn't found.
        var identity = EmployeeRegistry.Instance?.GetByGuid(_selectedRecord.employeeGuid);
        if (identity != null)
            EmployeeTerminationService.Terminate(identity);
        else
            EmployeeLifecycleService.Instance?.Fire(_selectedRecord.employeeGuid);

        RebuildList();
    }

    private void SuspendSelected()
    {
        if (_selectedRecord == null) return;
        EmployeeLifecycleService.Instance?.SetStatus(_selectedRecord, EmploymentStatus.Suspended);
        RebuildList();
    }

    private void LeaveSelected()
    {
        if (_selectedRecord == null) return;
        EmployeeLifecycleService.Instance?.SetStatus(_selectedRecord, EmploymentStatus.OnLeave);
        RebuildList();
    }

    private void ReactivateSelected()
    {
        if (_selectedRecord == null) return;
        EmployeeLifecycleService.Instance?.SetStatus(_selectedRecord, EmploymentStatus.Active);
        RebuildList();
    }

    private void InjureSelected()
    {
        if (_selectedRecord == null) return;
        EmployeeLifecycleService.Instance?.Injure(_selectedRecord.employeeGuid, "Workplace incident", 5);
        RebuildList();
    }

    private void RecoverSelected()
    {
        if (_selectedRecord == null) return;
        EmployeeLifecycleService.Instance?.Recover(_selectedRecord.employeeGuid);
        RebuildList();
    }

    // ─── Filters ──────────────────────────────────────────────────────────────
    private void SetFilter(string filter)
    {
        _activeFilter = filter;

        _filterAll?.RemoveFromClassList("filter-active");
        _filterActive?.RemoveFromClassList("filter-active");
        _filterInjured?.RemoveFromClassList("filter-active");
        _filterFormer?.RemoveFromClassList("filter-active");

        _filterAll?.AddToClassList("filter-inactive");
        _filterActive?.AddToClassList("filter-inactive");
        _filterInjured?.AddToClassList("filter-inactive");
        _filterFormer?.AddToClassList("filter-inactive");

        switch (filter)
        {
            case "all":
                _filterAll?.RemoveFromClassList("filter-inactive");
                _filterAll?.AddToClassList("filter-active");
                break;
            case "active":
                _filterActive?.RemoveFromClassList("filter-inactive");
                _filterActive?.AddToClassList("filter-active");
                break;
            case "injured":
                _filterInjured?.RemoveFromClassList("filter-inactive");
                _filterInjured?.AddToClassList("filter-active");
                break;
            case "former":
                _filterFormer?.RemoveFromClassList("filter-inactive");
                _filterFormer?.AddToClassList("filter-active");
                break;
        }

        RebuildList();
    }

    private bool PassesFilter(EmployeeRecord record)
    {
        return _activeFilter switch
        {
            "all" => true,
            "active" => record.status == EmploymentStatus.Active
                     || record.status == EmploymentStatus.OnLeave
                     || record.status == EmploymentStatus.Suspended,
            "injured" => record.isInjured,
            "former" => record.status == EmploymentStatus.Terminated
                     || record.status == EmploymentStatus.Resigned
                     || record.status == EmploymentStatus.Deceased,
            _ => true
        };
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────
    private void FocusCameraOn(EmployeeIdentity identity, EmployeeRecord record)
    {
        if (identity == null) return;

        // Use EmployeeHighlighter to show outline and make camera follow
        EmployeeHighlighter.Instance.FocusAndHighlight(identity);

        if (record != null)
            SelectRecord(record);
    }

    private void SetBar(VisualElement bar, Label valueLabel, float pct)
    {
        if (bar != null)
            bar.style.width = Length.Percent(Mathf.Clamp(pct, 0f, 100f));
        if (valueLabel != null)
            valueLabel.text = $"{pct:F0}%";
    }

    private void ApplyStatusDot(VisualElement dot, EmployeeRecord record)
    {
        if (dot == null) return;
        dot.RemoveFromClassList("status-dot-active");
        dot.RemoveFromClassList("status-dot-injured");
        dot.RemoveFromClassList("status-dot-onleave");
        dot.RemoveFromClassList("status-dot-former");

        string dotClass = record.isInjured ? "status-dot-injured"
            : record.status == EmploymentStatus.OnLeave ? "status-dot-onleave"
            : record.status == EmploymentStatus.Terminated || record.status == EmploymentStatus.Resigned || record.status == EmploymentStatus.Deceased ? "status-dot-former"
            : "status-dot-active";

        dot.AddToClassList(dotClass);
    }

    // ─── Editor debug ─────────────────────────────────────────────────────────
#if UNITY_EDITOR
    [ContextMenu("Open Employee List")]
    private void EditorOpen() => Open();
#endif
}
