// METADATA file_path: Assets/3. UI/7. EmployeeUI/HiringBoardUI.cs
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;

/// <summary>
/// Hiring Board modal. Lists applicants from <see cref="HiringService"/> as cards
/// (built in code, styled via HiringBoard.uss), and wires HIRE / COUNTER OFFER /
/// POST NEW LISTING actions.
///
/// Uses its own UIDocument (not the shared HUD), following the EmployeeListPanel
/// pattern. Assign the HiringBoard.uxml as the UIDocument Source Asset and a
/// RoleIconLibrary in the inspector.
///
/// Open via HiringBoardUI.Instance?.Open() — or press 2 in play mode.
/// Implements IUIPanel for keybinding exclusivity via UIKeyBindingManager.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class HiringBoardUI : MonoBehaviour, IUIPanel
{
    // ─── Singleton ────────────────────────────────────────────────────────────
    public static HiringBoardUI Instance { get; private set; }

    [Header("Role Icons")]
    [SerializeField] private RoleIconLibrary _roleIconLibrary;

    [Header("Behaviour")]
    [Tooltip("Toggle the hiring board with the 2 key in play mode.")]
    [SerializeField] private bool _enableHotkey = true;

    // ─── UI refs ──────────────────────────────────────────────────────────────
    private UIDocument _doc;
    private VisualElement _overlay;
    private VisualElement _modal;
    private VisualElement _list;
    private VisualElement _animLayer;   // full-screen, unclipped layer for fly-off cards + sparkles
    private VisualElement _tooltip;     // styled hover tooltip for trait words
    private Label _tooltipText;
    private DraggableWindow _dragger;   // drag-by-title-bar + reset-on-X
    private ResizableWindow _resizer;   // edge grips + the title-bar resize button
    private Button _scaleButton;
    private Button _closeButton;
    private Button _refreshButton;
    private Label _countLabel;

    // Role filter. The selection is tracked as an enum, never as the dropdown's
    // label text — labels carry a live count ("Receiver (4)") that changes as
    // applicants are hired, so string matching would lose the selection.
    private DropdownField _roleFilter;
    private Button _filterClear;
    private EmployeeRole? _filterRole;                 // null = All Roles
    private readonly List<EmployeeRole?> _filterChoiceRoles = new List<EmployeeRole?>();
    private bool _syncingFilter;                       // guards rebuild → SetValue → rebuild
    private const string FilterAll = "All Roles";

    // Sortable column headers
    private Label _hApplicant, _hPosition, _hExperience, _hSalary;
    private const string T_APPLICANT  = "NAME";
    private const string T_POSITION   = "POSITION";
    private const string T_EXPERIENCE = "EXPERIENCE";
    private const string T_SALARY     = "WAGE";

    private bool _subscribed;

    // ─── Sorting ──────────────────────────────────────────────────────────────
    private enum SortColumn { Name, Position, Experience, Salary }
    private SortColumn _sortColumn = SortColumn.Salary;
    private bool _sortAscending;   // false = descending (first click)
    private bool _hasSorted;       // until a header is clicked, keep roster order

    // ─── Unity lifecycle ──────────────────────────────────────────────────────
    private void Awake()
    {
        // The FIRST instance wins and later copies destroy themselves. This is correct and load-bearing:
        // this panel's GameObject lives in the DontDestroyOnLoad scene, so the original survives every
        // scene load while the reloaded scene brings a fresh transient copy. Keeping the persistent one
        // is what preserves its state; letting the newcomer win instead leaves the static pointing at a
        // copy that is about to be destroyed (measured: Instance became a MissingReferenceException).
        //
        // What this does NOT solve — and what actually broke keys 2/3/4 — is that a scene load also
        // builds a fresh UIKeyBindingManager with an empty registry, and the surviving panel's Awake
        // has long since run, so nothing re-registers it. That is fixed in Update by passing `this` to
        // ToggleUI, which re-asserts registration at the point of use.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // Register with UIKeyBindingManager for keybinding exclusivity (key 2)
        if (UIKeyBindingManager.Instance != null)
        {
            Debug.Log("[HiringBoardUI.Awake] Registering with UIKeyBindingManager for key 2");
            UIKeyBindingManager.Instance.RegisterUI(2, this);
        }
        else
        {
            Debug.LogWarning("[HiringBoardUI.Awake] UIKeyBindingManager.Instance is null!");
        }
    }

    private void Start()
    {
        if (UIKeyBindingManager.Instance != null)
        {
            Debug.Log("[HiringBoardUI.Start] Registering with UIKeyBindingManager for key 2");
            UIKeyBindingManager.Instance.RegisterUI(2, this);
        }
    }

    // Portraits arrive one per frame after a refresh (HiringService.QueuePortrait), so fill in just that
    // card's frame; rebuilding the whole list per portrait replayed the card entrance 24 times (2026-12-19).
    private readonly Dictionary<EmployeeRecord, VisualElement> _portraitByRecord = new Dictionary<EmployeeRecord, VisualElement>();

    private void OnPortraitChanged(EmployeeRecord rec)
    {
        if (!IsOpen || rec == null) return;
        if (!_portraitByRecord.TryGetValue(rec, out var frame) || frame == null || frame.panel == null) return;
        var sprite = LoadAvatar(rec.avatarResourceKey);
        if (sprite != null) frame.style.backgroundImage = new StyleBackground(sprite);
    }

    private void OnEnable()
    {
        EmployeePhotoBooth.OnPortraitUpdated -= OnPortraitChanged;
        EmployeePhotoBooth.OnPortraitUpdated += OnPortraitChanged;
        _doc = GetComponent<UIDocument>();
        // Own document — at its old 95 the HUD (999999) drew over it, so it could never cover the top
        // bar. Below the toast, which owns the layer above this one.
        if (_doc != null) _doc.sortingOrder = UILayers.WindowAboveHud;
        var root = _doc != null ? _doc.rootVisualElement : null;
        if (root == null)
        {
            Debug.LogError("[HiringBoardUI] No rootVisualElement.");
            return;
        }

        _overlay = root.Q<VisualElement>("hb-overlay");
        _modal = root.Q<VisualElement>("hb-modal");
        _list = root.Q<VisualElement>("hb-list");
        _closeButton = root.Q<Button>("hb-close");
        _refreshButton = root.Q<Button>("hb-refresh");
        _countLabel = root.Q<Label>("hb-count");

        _roleFilter  = root.Q<DropdownField>("hb-role-filter");
        _filterClear = root.Q<Button>("hb-filter-clear");
        BuildRoleFilter();

        _hApplicant  = root.Q<Label>("hb-h-applicant");
        _hPosition   = root.Q<Label>("hb-h-position");
        _hExperience = root.Q<Label>("hb-h-experience");
        _hSalary     = root.Q<Label>("hb-h-salary");

        // Full-screen, unclipped layer so cards can fly past the modal edges.
        if (_overlay != null)
        {
            _animLayer = new VisualElement { name = "hb-anim-layer" };
            _animLayer.pickingMode = PickingMode.Ignore;
            _animLayer.style.position = Position.Absolute;
            _animLayer.style.left = 0; _animLayer.style.top = 0;
            _animLayer.style.right = 0; _animLayer.style.bottom = 0;
            _animLayer.style.overflow = Overflow.Visible;
            _overlay.Add(_animLayer); // added after modal → renders on top

            // Styled trait tooltip (hidden until hover), topmost so it's never clipped.
            _tooltip = new VisualElement { name = "hb-tooltip" };
            _tooltip.AddToClassList("hb-tooltip");
            _tooltip.pickingMode = PickingMode.Ignore;
            _tooltip.style.display = DisplayStyle.None;
            _tooltipText = new Label { name = "hb-tooltip-text" };
            _tooltipText.AddToClassList("hb-tooltip-text");
            _tooltipText.pickingMode = PickingMode.Ignore;
            _tooltip.Add(_tooltipText);
            _overlay.Add(_tooltip);
        }

        // Standard corner: resize on the left, close on the right — same chrome as ContractsPanel (6).
        // Built here rather than in the UXML so all five panels share one implementation.
        // minH matches the .hb-scroll height (540) plus title/filter/header/footer chrome; vertical
        // resize is off because the card list scrolls and a taller window shows no more of it.
        _resizer = new ResizableWindow(_modal, minW: 720f, minH: 400f, grip: 10f,
                                       titleInset: 62f, allowVerticalResize: false);
        // onClose is null: the ClickEvent handler below already closes, and wiring both would fire
        // twice on one click.
        (_scaleButton, _) = PanelTitleChrome.Adopt(_closeButton, _resizer, onClose: null);

        // Red X → close AND reset position to the original spot next time.
        // Named handlers (not inline lambdas) so OnDisable's Unregister calls actually remove
        // them — an inline lambda passed to UnregisterCallback creates a NEW delegate instance
        // that never matches the one RegisterCallback stored, so the "unregister" below was a
        // silent no-op and every OnEnable (e.g. a DontDestroyOnLoad scene-reload cycle) stacked
        // another duplicate handler on top of the last one.
        _closeButton?.RegisterCallback<ClickEvent>(OnCloseClicked);
        _refreshButton?.RegisterCallback<ClickEvent>(OnRefreshClicked);

        // Drag the modal by its title bar (session-only position memory).
        var titleBar = root.Q<VisualElement>(className: "hb-title-bar");
        _dragger = new DraggableWindow(_modal, titleBar, _closeButton);

        _hApplicant?.RegisterCallback<ClickEvent>(OnApplicantHeaderClicked);
        _hPosition?.RegisterCallback<ClickEvent>(OnPositionHeaderClicked);
        _hExperience?.RegisterCallback<ClickEvent>(OnExperienceHeaderClicked);
        _hSalary?.RegisterCallback<ClickEvent>(OnSalaryHeaderClicked);

        TrySubscribe();
        Close();

        // Re-register with UIKeyBindingManager in case it was created after Awake
        if (UIKeyBindingManager.Instance != null)
            UIKeyBindingManager.Instance.RegisterUI(2, this);
    }

    private void OnDisable()
    {
        EmployeePhotoBooth.OnPortraitUpdated -= OnPortraitChanged;
        if (_subscribed && HiringService.Instance != null)
            HiringService.Instance.OnRosterChanged -= RebuildList;
        _subscribed = false;

        // Named handlers, so these actually unregister.
        _roleFilter?.UnregisterValueChangedCallback(OnRoleFilterChanged);
        _filterClear?.UnregisterCallback<ClickEvent>(OnClearFilterClicked);

        // Unregister all UI callbacks to prevent duplicates on re-enable
        _closeButton?.UnregisterCallback<ClickEvent>(OnCloseClicked);
        _refreshButton?.UnregisterCallback<ClickEvent>(OnRefreshClicked);
        _hApplicant?.UnregisterCallback<ClickEvent>(OnApplicantHeaderClicked);
        _hPosition?.UnregisterCallback<ClickEvent>(OnPositionHeaderClicked);
        _hExperience?.UnregisterCallback<ClickEvent>(OnExperienceHeaderClicked);
        _hSalary?.UnregisterCallback<ClickEvent>(OnSalaryHeaderClicked);
    }

    private void OnCloseClicked(ClickEvent _) { _dragger?.ResetToOriginal(); Close(); }
    private void OnRefreshClicked(ClickEvent _) => HiringService.Instance?.RefreshRoster();
    private void OnApplicantHeaderClicked(ClickEvent _) => OnHeaderClicked(SortColumn.Name);
    private void OnPositionHeaderClicked(ClickEvent _) => OnHeaderClicked(SortColumn.Position);
    private void OnExperienceHeaderClicked(ClickEvent _) => OnHeaderClicked(SortColumn.Experience);
    private void OnSalaryHeaderClicked(ClickEvent _) => OnHeaderClicked(SortColumn.Salary);

    private void Update()
    {
        if (!_enableHotkey || UIModalGuard.IsCapturing) return;

        if (KeyBindings.Pressed(GameAction.HiringBoard))
        {
            // Route through UIKeyBindingManager for exclusivity. Passing `this` re-asserts the
            // registration, so a manager rebuilt by a scene load can't leave this key dead.
            if (UIKeyBindingManager.Instance != null)
                UIKeyBindingManager.Instance.ToggleUI(2, this);
            else
                Toggle();  // Fallback if manager not available
        }
    }

    private void TrySubscribe()
    {
        if (_subscribed || HiringService.Instance == null) return;
        HiringService.Instance.OnRosterChanged += RebuildList;
        _subscribed = true;
    }

    // ─── Open / Close ─────────────────────────────────────────────────────────
    // Who already had no schedule when the board opened: only people who show up AFTER that count as new hires (2026-12-15).
    private HashSet<string> _unscheduledAtOpen;

    private static bool NeedsSchedule(EmployeeIdentity e) =>
        ShiftManagerPanel.IsScheduleable(e) && !ShiftClock.IsScheduled(e.Record) && !string.IsNullOrEmpty(e.Record.employeeGuid);

    private void SnapshotUnscheduled()
    {
        _unscheduledAtOpen = new HashSet<string>();
        if (EmployeeRegistry.Instance == null) return;
        foreach (var e in EmployeeRegistry.Instance.All)
            if (e != null && e.Record != null && NeedsSchedule(e)) _unscheduledAtOpen.Add(e.Record.employeeGuid);
    }

    /// <summary>After the board closes: anyone hired during this visit still has no schedule, so open the Shift Manager and say so.</summary>
    private void CheckNewHiresNeedSchedules()
    {
        if (EmployeeRegistry.Instance == null) return;
        bool any = false;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || !NeedsSchedule(e)) continue;
            if (_unscheduledAtOpen != null && _unscheduledAtOpen.Contains(e.Record.employeeGuid)) continue;
            any = true; break;
        }
        if (!any) return;
        var topBar = FindAnyObjectByType<TopBarUI>();
        var panel = topBar != null ? topBar.ShiftManagerPanel : null;
        if (panel == null) return;
        UIKeyBindingManager.Instance?.CloseAll();
        panel.ShowForNewHires();
    }

    public void Open()
    {
        if (_overlay == null) return;
        if (!IsOpen) SnapshotUnscheduled();
        TrySubscribe();
        _overlay.style.display = DisplayStyle.Flex;
        // The overlay stays PickingMode.Ignore (its UXML default) rather than Position: it's a
        // full-screen dim backdrop, and making it pickable would let it swallow every click on
        // screen — including on the bottom play bar rendered in a different, lower-sorted
        // UIDocument — so only the X inside the modal itself could ever close it. Only the modal
        // box needs to capture clicks; that's what matches the other eight panels, where clicking
        // this button again, or any other play-bar button, closes it normally.
        if (_modal != null) _modal.pickingMode = PickingMode.Position;
        _resizer?.ResetToNormal();
        PanelTitleChrome.SyncScaleGlyph(_scaleButton, _resizer);
        RebuildList();
        PlayEntrance();
    }

    public void Close()
    {
        if (_overlay == null) return;
        bool wasOpen = IsOpen;
        _overlay.style.display = DisplayStyle.None;
        if (_modal != null) _modal.pickingMode = PickingMode.Ignore;
        // A beat later, so the new hires' employee objects exist and whatever closed the board has finished closing things.
        if (wasOpen) _overlay.schedule.Execute(CheckNewHiresNeedSchedules).StartingIn(500);
    }

    public void Toggle()
    {
        if (_overlay != null && _overlay.style.display == DisplayStyle.Flex)
            Close();
        else
            Open();
    }

    public bool IsOpen => _overlay != null && _overlay.style.display == DisplayStyle.Flex;

    // IUIPanel interface wrappers
    void IUIPanel.Show() => Open();
    void IUIPanel.Hide() => Close();

    // ─── Role filter ───────────────────────────────────────────────────────────
    /// <summary>
    /// One-time wiring. The choice list itself is rebuilt per roster change by
    /// <see cref="SyncRoleFilterChoices"/>.
    /// </summary>
    private void BuildRoleFilter()
    {
        if (_roleFilter == null) return;

        _roleFilter.UnregisterValueChangedCallback(OnRoleFilterChanged);
        _roleFilter.RegisterValueChangedCallback(OnRoleFilterChanged);

        // ClickEvent (not Button.clicked) to match the close/refresh buttons above.
        _filterClear?.UnregisterCallback<ClickEvent>(OnClearFilterClicked);
        _filterClear?.RegisterCallback<ClickEvent>(OnClearFilterClicked);
    }

    private void OnClearFilterClicked(ClickEvent _) => ClearRoleFilter();

    /// <summary>
    /// Rebuilds the choices from the roles actually present on the board, each with
    /// its applicant count.
    ///
    /// Deliberately NOT sourced from HiringCandidateGenerator's HireableRoles: that
    /// array is only the fallback for an unforced Generate() call. The board's real
    /// role mix comes from RolePoolConfig.startingSkilledRoles plus HiringService's
    /// EnsureMinimumRole guarantees, which put Boss/Admin/Exterminator applicants on
    /// the board — filtering built from HireableRoles would leave those unfilterable.
    ///
    /// The selected role is always kept in the list even when no applicant currently
    /// holds it, so POST NEW LISTING (which regenerates the roster wholesale) can't
    /// silently reset the player's filter.
    /// </summary>
    private void SyncRoleFilterChoices(IReadOnlyList<HiringCandidate> roster)
    {
        if (_roleFilter == null) return;

        var counts = new Dictionary<EmployeeRole, int>();
        foreach (var c in roster)
        {
            if (c == null) continue;
            counts.TryGetValue(c.role, out int n);
            counts[c.role] = n + 1;
        }
        if (_filterRole.HasValue && !counts.ContainsKey(_filterRole.Value))
            counts[_filterRole.Value] = 0;

        var choices = new List<string> { $"{FilterAll} ({roster.Count})" };
        _filterChoiceRoles.Clear();
        _filterChoiceRoles.Add(null);

        // Enum declaration order, matching EmployeeRosterUI's role list — it groups
        // the floor roles ahead of the indirect ones rather than scattering them.
        foreach (EmployeeRole role in System.Enum.GetValues(typeof(EmployeeRole)))
        {
            if (!counts.TryGetValue(role, out int n)) continue;
            choices.Add($"{role.DisplayName()} ({n})");
            _filterChoiceRoles.Add(role);
        }

        int index = _filterChoiceRoles.IndexOf(_filterRole);
        if (index < 0) { index = 0; _filterRole = null; }

        _syncingFilter = true;
        _roleFilter.choices = choices;
        _roleFilter.SetValueWithoutNotify(choices[index]);
        _syncingFilter = false;

        bool active = _filterRole.HasValue;
        _roleFilter.EnableInClassList("hb-filter-active", active);
        if (_filterClear != null)
            _filterClear.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private void OnRoleFilterChanged(ChangeEvent<string> _)
    {
        if (_syncingFilter || _roleFilter == null) return;

        int index = _roleFilter.index;
        _filterRole = (index >= 0 && index < _filterChoiceRoles.Count)
            ? _filterChoiceRoles[index]
            : null;

        RebuildList();
    }

    private void ClearRoleFilter()
    {
        _filterRole = null;
        RebuildList();
    }

    // ─── List building ─────────────────────────────────────────────────────────
    private void RebuildList()
    {
        if (_list == null) return;
        HideTooltip(); // a hovered chip may be about to be destroyed
        _list.Clear();
        _portraitByRecord.Clear();

        var service = HiringService.Instance;
        if (service == null)
        {
            _list.Add(new Label("Hiring service not available.") { });
            return;
        }

        var roster = service.Roster;
        SyncRoleFilterChoices(roster);

        // Filter a display copy so the service's roster order is untouched.
        var display = new List<HiringCandidate>();
        foreach (var candidate in roster)
        {
            if (_filterRole.HasValue && candidate.role != _filterRole.Value) continue;
            display.Add(candidate);
        }

        if (display.Count == 0)
        {
            // Distinguish "nobody applied" from "nobody matches your filter" —
            // otherwise an active filter reads as an empty job market.
            var empty = new Label(_filterRole.HasValue
                ? $"No {_filterRole.Value.DisplayName()} applicants right now. Try another role or post a new listing."
                : "No candidates right now. Post a new listing.");
            empty.AddToClassList("hb-empty");
            _list.Add(empty);
        }
        else
        {
            if (_hasSorted) display.Sort(CompareCandidates);

            foreach (var candidate in display)
                _list.Add(BuildCard(candidate));
        }

        if (_countLabel != null)
        {
            string noun = display.Count == 1 ? "candidate" : "candidates";
            _countLabel.text = _filterRole.HasValue
                ? $"{display.Count} {noun} · filtered from {roster.Count}"
                : $"{display.Count} {noun}";
            if (SurveyService.HiringNote != null) _countLabel.text += "  ·  " + SurveyService.HiringNote;
        }

        UpdateHeaderArrows();
    }

    // ─── Sorting ───────────────────────────────────────────────────────────────
    private void OnHeaderClicked(SortColumn column)
    {
        // Same column → flip direction. New column → start descending (Excel-style).
        if (_hasSorted && _sortColumn == column)
            _sortAscending = !_sortAscending;
        else
        {
            _sortColumn = column;
            _sortAscending = false;
        }
        _hasSorted = true;
        RebuildList();
    }

    private int CompareCandidates(HiringCandidate a, HiringCandidate b)
    {
        int cmp;
        switch (_sortColumn)
        {
            case SortColumn.Name:
                cmp = string.Compare(a.LastName + a.FirstName, b.LastName + b.FirstName,
                                     System.StringComparison.OrdinalIgnoreCase);
                break;
            case SortColumn.Position:
                cmp = string.Compare(a.role.DisplayName(), b.role.DisplayName(),
                                     System.StringComparison.OrdinalIgnoreCase);
                break;
            case SortColumn.Experience:
                cmp = a.yearsExperience.CompareTo(b.yearsExperience);
                break;
            case SortColumn.Salary:
                cmp = a.EffectiveSalary.CompareTo(b.EffectiveSalary);
                break;
            default:
                cmp = 0;
                break;
        }
        return _sortAscending ? cmp : -cmp;
    }

    private void UpdateHeaderArrows()
    {
        SetHeader(_hApplicant,  T_APPLICANT,  SortColumn.Name);
        SetHeader(_hPosition,   T_POSITION,   SortColumn.Position);
        SetHeader(_hExperience, T_EXPERIENCE, SortColumn.Experience);
        SetHeader(_hSalary,     T_SALARY,     SortColumn.Salary);
    }

    private void SetHeader(Label label, string baseText, SortColumn column)
    {
        if (label == null) return;
        bool active = _hasSorted && _sortColumn == column;
        string arrow = active ? (_sortAscending ? "  ▲" : "  ▼") : "";
        label.text = baseText + arrow;
        label.EnableInClassList("hb-header-active", active);
    }

    private VisualElement BuildCard(HiringCandidate c)
    {
        // A profile card, not a spreadsheet row (Mr Savage, 2026-12-16): role band, big portrait, experience pips,
        // trait tags, the applicant's own pitch, the asking wage, HIRE / COUNTER.
        Color roleCol = RoleColor(c.role);

        var card = new VisualElement();
        card.AddToClassList("hb-card");
        card.userData = c; // lets us find the rebuilt card again (e.g. after a counter)
        card.RegisterCallback<PointerEnterEvent>(_ => SetRim(card, roleCol));
        card.RegisterCallback<PointerLeaveEvent>(_ => SetRim(card, new Color(1f, 1f, 1f, 0.07f)));

        // ── Role band ─────────────────────────────────────────────────────────
        var band = new VisualElement();
        band.AddToClassList("hb-band");
        band.style.backgroundColor = new Color(roleCol.r * 0.55f, roleCol.g * 0.55f, roleCol.b * 0.55f, 1f);
        var bandIcon = new VisualElement();
        bandIcon.AddToClassList("hb-band-icon");
        if (_roleIconLibrary != null)
        {
            var sprite = _roleIconLibrary.GetIcon(c.role);
            if (sprite != null) bandIcon.style.backgroundImage = new StyleBackground(sprite);
        }
        band.Add(bandIcon);
        var badge = RoleColors.Badge(c.role, 22f);
        if (badge != null) { badge.style.marginRight = 6; band.Add(badge); }
        var roleName = new Label(c.role.DisplayName().ToUpper());
        roleName.AddToClassList("hb-band-role");
        band.Add(roleName);
        string ribbon = c.counterAccepted ? "DEAL!" : c.yearsExperience >= 8 ? "VETERAN" : c.yearsExperience <= 2 ? "ROOKIE" : null;
        if (ribbon != null)
        {
            var r = new Label(ribbon);
            r.AddToClassList("hb-ribbon");
            r.AddToClassList(c.counterAccepted ? "hb-ribbon-deal" : c.yearsExperience >= 8 ? "hb-ribbon-vet" : "hb-ribbon-rookie");
            band.Add(r);
        }
        card.Add(band);

        // ── Portrait + info ───────────────────────────────────────────────────
        var body = new VisualElement();
        body.AddToClassList("hb-body");
        var portrait = new VisualElement();
        portrait.AddToClassList("hb-portrait");
        portrait.style.borderTopColor = portrait.style.borderBottomColor = portrait.style.borderLeftColor = portrait.style.borderRightColor = roleCol;
        var portraitSprite = LoadAvatar(c.record?.avatarResourceKey);
        if (portraitSprite != null)
            portrait.style.backgroundImage = new StyleBackground(portraitSprite);
        if (c.record != null) _portraitByRecord[c.record] = portrait;
        body.Add(portrait);

        var info = new VisualElement();
        info.AddToClassList("hb-info");
        var first = new Label(c.FirstName);
        first.AddToClassList("hb-firstname");
        var last = new Label(c.LastName.ToUpper());
        last.AddToClassList("hb-lastname");
        info.Add(first);
        info.Add(last);

        var expRow = new VisualElement();
        expRow.AddToClassList("hb-exp-row");
        var pips = new VisualElement();
        pips.AddToClassList("hb-pips");
        for (int i = 0; i < 10; i++)
        {
            var pip = new VisualElement();
            pip.AddToClassList("hb-pip");
            if (i < c.yearsExperience) pip.AddToClassList("hb-pip-on");
            pips.Add(pip);
        }
        expRow.Add(pips);
        var exp = new Label(c.yearsExperience == 1 ? "1 yr" : $"{c.yearsExperience} yrs");
        exp.AddToClassList("hb-exp");
        expRow.Add(exp);
        info.Add(expRow);

        // Security only (2026-12-17): the two guard stats, as pip rows in badge gold.
        if (c.role == EmployeeRole.Security && c.record != null)
        {
            info.Add(GuardStatRow("VIGILANCE", GuardStats.Vigilance(c.record),
                "How fast they check trucks and cars at the gate, and how rarely they nod off on the night shift."));
            info.Add(GuardStatRow("INTIMIDATION", GuardStats.Intimidation(c.record),
                "How long a fired worker dares to carry on at the gate. High enough and they skip the rude gesture."));
        }

        // Supervisors show how they lead instead of the general strength and weakness (2026-12-24).
        var lead = SupervisorService.TraitsOf(c.record);
        if (lead != null)
            foreach (var t in lead.traits)
            {
                var chip = new Label((t.good ? "+  " : "−  ") + SupervisorRules.Name(t.pair, t.good));
                chip.AddToClassList("hb-chip");
                if (!t.good) chip.AddToClassList("hb-chip-weak");
                AttachTooltip(chip, SupervisorRules.Description(t.pair, t.good));
                info.Add(chip);
            }

        var strChip = new Label("+  " + c.strength);
        strChip.AddToClassList("hb-chip");
        AttachTooltip(strChip, HiringTraitLoader.GetDescription(c.strength));
        if (lead == null) info.Add(strChip);
        var weakChip = new Label("−  " + c.weakness);
        weakChip.AddToClassList("hb-chip");
        weakChip.AddToClassList("hb-chip-weak");
        AttachTooltip(weakChip, HiringTraitLoader.GetDescription(c.weakness));
        if (lead == null) info.Add(weakChip);
        if (c.record.role.Normalize() == EmployeeRole.Security)
        {
            var style = GuardPatrolRules.Style(c.record);
            var styleChip = new Label(GuardPatrolRules.Name(style));
            styleChip.AddToClassList("hb-chip");
            AttachTooltip(styleChip, GuardPatrolRules.Tip(style));
            info.Add(styleChip);
        }
        string care = AccidentService.CareTag(c.record);
        if (care != null)
        {
            var careChip = new Label(care);
            careChip.AddToClassList("hb-chip");
            if (care == "Careless") careChip.AddToClassList("hb-chip-careless");
            AttachTooltip(careChip, care == "Careless" ? AccidentRules.CarelessTip : AccidentRules.CarefulTip);
            info.Add(careChip);
        }
        body.Add(info);
        card.Add(body);

        // ── Their pitch ───────────────────────────────────────────────────────
        var quote = new Label(ApplicantPitch.For(c));
        quote.AddToClassList("hb-quote");
        quote.style.borderLeftColor = roleCol;
        card.Add(quote);

        // ── Wage + actions ────────────────────────────────────────────────────
        var foot = new VisualElement();
        foot.AddToClassList("hb-foot");
        var wage = new VisualElement();
        wage.AddToClassList("hb-wage");
        var wageLbl = new Label(c.counterAccepted ? "AGREED WAGE" : "ASKING");
        wageLbl.AddToClassList("hb-wage-label");
        wage.Add(wageLbl);
        var salary = new Label($"${c.EffectiveSalary:0.00}/hr");
        salary.AddToClassList("hb-salary");
        if (c.counterAccepted)
            salary.AddToClassList("hb-salary-countered");
        else if (c.maxWage > c.minWage)
        {
            // cheap for the role = green, pricey = orange
            float t = Mathf.InverseLerp(c.minWage, c.maxWage, c.EffectiveSalary);
            salary.style.color = Color.Lerp(new Color(0.55f, 0.92f, 0.60f), new Color(1f, 0.66f, 0.36f), t);
        }
        wage.Add(salary);
        if (c.counterAccepted)
        {
            var note = new Label("COUNTER ACCEPTED");
            note.AddToClassList("hb-salary-note");
            wage.Add(note);
        }
        foot.Add(wage);

        var hireBtn = new Button(() => OnHire(c, card)) { text = "HIRE" };
        hireBtn.AddToClassList("hb-btn");
        hireBtn.AddToClassList("hb-btn-hire");
        var counterBtn = new Button(() => OnCounter(c, card)) { text = "COUNTER" };
        counterBtn.AddToClassList("hb-btn");
        counterBtn.AddToClassList("hb-btn-counter");
        if (c.counterUsed)
        {
            counterBtn.SetEnabled(false);
            counterBtn.AddToClassList("hb-btn-disabled");
        }
        foot.Add(counterBtn);
        foot.Add(hireBtn);
        card.Add(foot);

        return card;
    }

    private static void SetRim(VisualElement e, Color c)
    {
        e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = c;
    }

    private static Color RoleColor(EmployeeRole role) => RoleColors.For(role);

    /// <summary>One guard stat: a small label, ten pips (gold), and the word for it (Green / Steady / Sharp / Elite).</summary>
    private VisualElement GuardStatRow(string label, int value, string tip)
    {
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.alignItems = Align.Center;
        row.style.marginBottom = 4;
        var l = new Label(label);
        l.style.fontSize = 10;
        l.style.width = 78;
        l.style.flexShrink = 0;
        l.style.color = RoleColors.BadgeGold;
        l.style.unityFontStyleAndWeight = FontStyle.Bold;
        l.style.paddingLeft = l.style.paddingRight = 0;
        l.style.marginLeft = l.style.marginRight = 0;
        row.Add(l);
        var pips = new VisualElement();
        pips.AddToClassList("hb-pips");
        for (int i = 0; i < 10; i++)
        {
            var pip = new VisualElement();
            pip.AddToClassList("hb-pip");
            if (i < value) pip.style.backgroundColor = RoleColors.BadgeGold;
            pips.Add(pip);
        }
        row.Add(pips);
        var word = new Label(GuardStats.Describe(value));
        word.style.fontSize = 11;
        word.style.color = new Color(1f, 1f, 1f, 0.75f);
        row.Add(word);
        AttachTooltip(row, tip);
        return row;
    }

    /// <summary>On opening, the cards drop in one after another (only on open, not on every rebuild).</summary>
    private void PlayEntrance()
    {
        if (_list == null) return;
        int i = 0;
        foreach (var child in _list.Children())
        {
            if (!child.ClassListContains("hb-card")) continue;
            var card = child;
            int delay = Mathf.Min(i++, 12) * 45;
            card.style.opacity = 0f;
            card.schedule.Execute(() =>
            {
                card.experimental.animation.Start(0f, 1f, 260, (e, t) =>
                {
                    float k = 1f - (1f - t) * (1f - t);
                    e.style.opacity = k;
                    e.style.translate = new Translate(0f, (1f - k) * 18f, 0f);
                }).OnCompleted(() => { card.style.opacity = StyleKeyword.Null; card.style.translate = StyleKeyword.Null; });
            }).ExecuteLater(delay);
        }
    }

    // ─── Actions ───────────────────────────────────────────────────────────────
    private void OnHire(HiringCandidate c, VisualElement card)
    {
        AudioManager.Play("ButtonClick");

        // Capture geometry BEFORE the roster mutation rebuilds (and detaches) the list.
        Rect bound = GetBoundInLayer(card);

        HiringService.Instance?.Hire(c);

        // Celebrate: grow + slide off the bottom-right corner.
        FlyCardOff(card, bound, isHire: true);
    }

    private void OnCounter(HiringCandidate c, VisualElement card)
    {
        Rect bound = GetBoundInLayer(card);

        bool accepted = HiringService.Instance?.CounterOffer(c) ?? false;
        AudioManager.Play(accepted ? "ValidPlace" : "InvalidPlace");

        if (accepted)
        {
            // Roster rebuilt → find the refreshed card and pop its (now green) salary.
            var fresh = FindCardFor(c);
            if (fresh != null)
                fresh.schedule.Execute(() =>
                {
                    var lbl = fresh.Q<Label>(className: "hb-salary");
                    if (lbl == null) return;
                    PopLabel(lbl);
                    SpawnSparkles(CenterInLayer(lbl));
                }).ExecuteLater(16); // defer one tick so layout resolves
        }
        else
        {
            // Rejected: red tint + grow + fling off the top-left corner.
            FlyCardOff(card, bound, isHire: false);
        }
    }

    // ─── Animations ──────────────────────────────────────────────────────────────
    /// <summary>
    /// Detaches a card to the full-screen anim layer and flies it off-screen:
    /// grows largest as it crosses the panel edge, then shrinks into the corner
    /// while fading. Hire → bottom-right (slower); reject → top-left (faster, red).
    /// </summary>
    private void FlyCardOff(VisualElement card, Rect bound, bool isHire)
    {
        if (card == null || _animLayer == null) return;

        card.pickingMode = PickingMode.Ignore;
        card.RemoveFromHierarchy();
        card.style.position = Position.Absolute;
        card.style.left = bound.x;
        card.style.top = bound.y;
        card.style.width = bound.width;
        card.style.height = bound.height;
        card.style.marginLeft = 0; card.style.marginRight = 0;
        card.style.marginTop = 0; card.style.marginBottom = 0;
        card.AddToClassList(isHire ? "hb-card-hired" : "hb-card-rejected");
        _animLayer.Add(card);

        float screenW = _overlay.worldBound.width;
        float screenH = _overlay.worldBound.height;

        float peak     = isHire ? 1.8f  : 2.0f;
        float endScale = isHire ? 0.12f : 0.05f;
        int   dur      = isHire ? 1200  : 900;

        float tx = isHire ? (screenW - bound.x + 120f) : -(bound.x + bound.width + 120f);
        float ty = isHire ? (screenH - bound.y + 120f) : -(bound.y + bound.height + 120f);

        var captured = card;
        card.experimental.animation.Start(0f, 1f, dur, (e, t) =>
        {
            float posT = t * t;                 // ease-in: slides slowly, then leaves fast
            float x = tx * posT;
            float y = ty * posT;

            // Grow to peak by 40%, then shrink toward the corner.
            float s = t < 0.4f
                ? Mathf.Lerp(1f, peak, t / 0.4f)
                : Mathf.Lerp(peak, endScale, (t - 0.4f) / 0.6f);

            // Hold opacity, fade out over the last quarter.
            float o = t < 0.75f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.75f) / 0.25f);

            e.style.translate = new Translate(new Length(x), new Length(y), 0f);
            e.style.scale = new Scale(new Vector3(s, s, 1f));
            e.style.opacity = o;
        }).OnCompleted(() => captured.RemoveFromHierarchy());
    }

    /// <summary>Quick scale pop (1 → 1.5 → 1) over ~0.5s — used on an accepted counter.</summary>
    private void PopLabel(Label label)
    {
        if (label == null) return;
        var captured = label;
        label.experimental.animation.Start(0f, 1f, 500, (e, t) =>
        {
            float s = 1f + Mathf.Sin(t * Mathf.PI) * 0.5f; // peaks at 1.5 mid-way
            e.style.scale = new Scale(new Vector3(s, s, 1f));
        }).OnCompleted(() => captured.style.scale = new Scale(Vector3.one));
    }

    /// <summary>Asset-free glitter: a burst of small gold/white dots flying outward and fading.</summary>
    private void SpawnSparkles(Vector2 center, int count = 12)
    {
        if (_animLayer == null) return;

        for (int i = 0; i < count; i++)
        {
            var dot = new VisualElement();
            dot.pickingMode = PickingMode.Ignore;
            dot.style.position = Position.Absolute;

            float size = Random.Range(5f, 9f);
            dot.style.width = size; dot.style.height = size;
            float r = size * 0.5f;
            dot.style.borderTopLeftRadius = r; dot.style.borderTopRightRadius = r;
            dot.style.borderBottomLeftRadius = r; dot.style.borderBottomRightRadius = r;
            dot.style.backgroundColor = (i % 2 == 0)
                ? new Color(1f, 0.85f, 0.30f)   // gold
                : new Color(1f, 1f, 1f);        // white
            dot.style.left = center.x; dot.style.top = center.y;
            _animLayer.Add(dot);

            float ang  = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
            float dist = Random.Range(45f, 95f);
            float tx = Mathf.Cos(ang) * dist;
            float ty = Mathf.Sin(ang) * dist;

            var captured = dot;
            dot.experimental.animation.Start(0f, 1f, 520, (e, t) =>
            {
                e.style.translate = new Translate(new Length(tx * t), new Length(ty * t), 0f);
                float s = Mathf.Lerp(1.3f, 0f, t);
                e.style.scale = new Scale(new Vector3(s, s, 1f));
                e.style.opacity = 1f - t;
            }).OnCompleted(() => captured.RemoveFromHierarchy());
        }
    }

    // ─── Geometry helpers (coords relative to the anim layer) ──────────────────────
    private VisualElement FindCardFor(HiringCandidate c)
    {
        if (_list == null) return null;
        foreach (var child in _list.Children())
            if (child.userData as HiringCandidate == c) return child;
        return null;
    }

    private Rect GetBoundInLayer(VisualElement ve)
    {
        Rect wb = ve.worldBound;
        Vector2 o = _animLayer != null ? _animLayer.worldBound.position : Vector2.zero;
        return new Rect(wb.x - o.x, wb.y - o.y, wb.width, wb.height);
    }

    private Vector2 CenterInLayer(VisualElement ve)
    {
        Rect wb = ve.worldBound;
        Vector2 o = _animLayer != null ? _animLayer.worldBound.position : Vector2.zero;
        return new Vector2(wb.center.x - o.x, wb.center.y - o.y);
    }

    // ─── Trait tooltip ───────────────────────────────────────────────────────────
    private void AttachTooltip(VisualElement target, string description)
    {
        if (string.IsNullOrEmpty(description)) return;
        target.RegisterCallback<PointerEnterEvent>(_ => ShowTooltip(description, target));
        target.RegisterCallback<PointerLeaveEvent>(_ => HideTooltip());
    }

    private void ShowTooltip(string description, VisualElement target)
    {
        if (_tooltip == null || _overlay == null) return;
        _tooltipText.text = description;

        const float w = 210f, h = 140f, pad = 8f;
        Rect wb = target.worldBound;
        Vector2 o = _overlay.worldBound.position;
        float screenW = _overlay.worldBound.width;
        float screenH = _overlay.worldBound.height;

        float left = wb.center.x - o.x - w / 2f;     // centered over the chip
        float top  = wb.y - o.y - h - pad;           // above the chip…
        if (top < pad) top = (wb.yMax - o.y) + pad;  // …or below if no room

        left = Mathf.Clamp(left, pad, Mathf.Max(pad, screenW - w - pad));
        top  = Mathf.Clamp(top,  pad, Mathf.Max(pad, screenH - h - pad));

        _tooltip.style.left = left;
        _tooltip.style.top = top;
        _tooltip.style.display = DisplayStyle.Flex;
    }

    private void HideTooltip()
    {
        if (_tooltip != null) _tooltip.style.display = DisplayStyle.None;
    }

    // ─── Helpers ───────────────────────────────────────────────────────────────
    private static Sprite LoadAvatar(string avatarResourceKey)
    {
        if (string.IsNullOrEmpty(avatarResourceKey)) return null;
        if (avatarResourceKey.StartsWith("Custom_") && 
            EmployeePhotoBooth.CustomAvatarCache.TryGetValue(avatarResourceKey, out var cachedSprite))
        {
            if (cachedSprite != null)
                return cachedSprite;
        }
        string fullKey = $"EmployeeAssets/{avatarResourceKey}";
        var sprite = Resources.Load<Sprite>(fullKey);
        if (sprite == null)
        {
            var tex = Resources.Load<Texture2D>(fullKey);
            if (tex != null)
                sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                                       new Vector2(0.5f, 0.5f));
        }
        return sprite;
    }
}
