// METADATA file_path: Assets/1. Scripts/2. UI/EmployeeListPanelController.cs
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// STAFF FILES (key 4): everyone the company employs or has employed, and a full profile of the one selected
/// (Mr Savage, 2026-12-16: "the go-to place to research your staff"; the Roster, key 3, is the on-the-floor snapshot).
///
/// Left: a directory with search, a status filter (All / On site / Off shift / Away / Former), a job filter and a sort.
/// Right: the profile: who they are, where they are right now, their condition, their work record (hours, jobs, pallets,
/// cases, the last 14 days), schedule, pay, personality, history, and the actions. Someone is always selected.
///
/// The window frame (overlay, modal, title bar, close button) still comes from EmployeeListPanel.uxml; everything inside is
/// built in code. Work numbers come from <see cref="EmployeeCareer"/>.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class EmployeeListPanelController : MonoBehaviour, IUIPanel
{
    public static EmployeeListPanelController Instance { get; private set; }

    [SerializeField] private VisualTreeAsset _listItemTemplate;   // no longer used (kept so the scene reference stays valid)
    [SerializeField] private RoleIconLibrary _roleIconLibrary;

    [Header("Behaviour")]
    [Tooltip("Toggle the employee list with the 4 key in play mode.")]
    [SerializeField] private bool _enableHotkey = true;

    // ── frame ─────────────────────────────────────────────────────────────────────────────────────────
    private UIDocument _doc;
    private VisualElement _overlay, _modal;
    private Button _closeButton, _scaleButton;
    private ResizableWindow _resizer;
    private DraggableWindow _dragger;
    private Label _titleLabel, _countLabel;

    // ── tabs: the staff, and the boss's own file ──
    private BossFileView _management;
    private Button _staffTab, _managementTab;

    // ── body ──────────────────────────────────────────────────────────────────────────────────────────
    private VisualElement _body, _listBox, _profileBox;
    private ScrollView _listScroll, _profileScroll;
    private TextField _search;
    private DropdownField _roleFilter, _sort;
    private readonly Dictionary<string, Button> _groupChips = new Dictionary<string, Button>();
    private string _group = "all";

    private sealed class Entry
    {
        public EmployeeRecord Record;
        public EmployeeIdentity Identity;   // null for former employees
        public bool Former;
        public VisualElement Row, Dot;
        public Label StatusLabel;
    }
    private readonly List<Entry> _entries = new List<Entry>();
    private Entry _selected;
    private string _selectedGuid;

    // live bits of the open profile
    private Label _liveLine, _liveBadge;
    private VisualElement _riskRow;   // the RISK bar of the open file, kept live
    private IVisualElementScheduledItem _ticker;
    private float _fireArmedUntil;

    private bool _subscribed;
    private Coroutine _subscribeRetry;

    private const string AllRoles = "All jobs";
    private const string SortName = "Name", SortJob = "Job", SortNewest = "Newest hire", SortTenure = "Longest serving",
                         SortMorale = "Morale (low first)", SortFatigue = "Fatigue (high first)", SortWork = "Most work done";

    // ── palette ───────────────────────────────────────────────────────────────────────────────────────
    static readonly Color Ink = new Color32(234, 244, 255, 255);
    static readonly Color Soft = new Color32(176, 198, 216, 255);
    static readonly Color Dim = new Color32(118, 142, 162, 255);
    static readonly Color CardBg = new Color32(28, 38, 50, 255);
    static readonly Color CardBg2 = new Color32(22, 30, 40, 255);
    static readonly Color Rim = new Color32(92, 155, 196, 255);
    static readonly Color GoodC = new Color32(110, 220, 130, 255);
    static readonly Color BadC = new Color32(240, 110, 100, 255);
    static readonly Color WarnC = new Color32(245, 190, 80, 255);
    static readonly Color AwayC = new Color32(120, 170, 240, 255);
    static readonly Color OffC = new Color32(130, 145, 160, 255);

    // ─── Unity lifecycle ──────────────────────────────────────────────────────────────────────────────
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (UIKeyBindingManager.Instance != null) UIKeyBindingManager.Instance.RegisterUI(4, this);
    }

    private void Start()
    {
        if (UIKeyBindingManager.Instance != null) UIKeyBindingManager.Instance.RegisterUI(4, this);
    }

    private void OnDisable()
    {
        EmployeePhotoBooth.OnPortraitUpdated -= OnPortraitChanged;
        UnsubscribeFromRegistry();
    }

    private void Update()
    {
        if (!_enableHotkey || UIModalGuard.IsCapturing) return;
        if (KeyBindings.Pressed(GameAction.EmployeeList))
        {
            if (UIKeyBindingManager.Instance != null) UIKeyBindingManager.Instance.ToggleUI(4, this);
            else Toggle();
        }
    }

    private void OnPortraitChanged(EmployeeRecord _) { if (IsOpen) RebuildList(); }

    private void OnEnable()
    {
        EmployeePhotoBooth.OnPortraitUpdated -= OnPortraitChanged;
        EmployeePhotoBooth.OnPortraitUpdated += OnPortraitChanged;
        _doc = GetComponent<UIDocument>();
        var root = _doc != null ? _doc.rootVisualElement : null;
        if (root == null) return;
        _doc.sortingOrder = UILayers.WindowAboveHud;

        _overlay = root.Q<VisualElement>("employee-overlay");
        _modal = root.Q<VisualElement>("employee-modal");
        if (_overlay == null || _modal == null) return;
        _overlay.style.bottom = BuildMenuUI.BottomHudReservedHeight;
        _closeButton = root.Q<Button>("close-button");
        _countLabel = root.Q<Label>("employee-count");
        _titleLabel = root.Q<Label>(className: "title-label");

        // Size lives in StaffFiles.uss (#employee-modal): DraggableWindow.ResetToOriginal (the X) clears inline width/height.
        var sheet = Resources.Load<StyleSheet>("UI/StaffFiles");
        if (sheet != null && !_modal.styleSheets.Contains(sheet)) _modal.styleSheets.Add(sheet);

        _resizer = new ResizableWindow(_modal, minW: 1100f, minH: 620f, grip: 10f, titleInset: 62f);
        (_scaleButton, _) = PanelTitleChrome.Adopt(_closeButton, _resizer, onClose: null);
        var titleBar = root.Q<VisualElement>(className: "title-bar");
        _dragger = new DraggableWindow(_modal, titleBar, _closeButton);
        _closeButton?.RegisterCallback<ClickEvent>(_ => { _dragger?.ResetToOriginal(); Close(); });

        if (_titleLabel != null)
        {
            _titleLabel.text = "STAFF FILES";
            ReadableFont.Apply(_titleLabel, bold: true, size: 24);
            _titleLabel.style.letterSpacing = 1f;
            _titleLabel.style.color = Ink;
        }
        if (_countLabel != null)
        {
            _countLabel.style.display = DisplayStyle.Flex;
            ReadableFont.Apply(_countLabel, size: 14);
            _countLabel.style.color = Dim;
            _countLabel.style.marginLeft = 14f;
        }

        BuildBody();
        TrySubscribeToRegistry();
        Close();
        if (UIKeyBindingManager.Instance != null) UIKeyBindingManager.Instance.RegisterUI(4, this);
    }

    // ─── Open / Close ─────────────────────────────────────────────────────────────────────────────────
    public void Open()
    {
        if (_overlay == null) return;
        _overlay.style.display = DisplayStyle.Flex;
        _overlay.pickingMode = PickingMode.Position;
        _modal.pickingMode = PickingMode.Position;
        _resizer?.ResetToNormal();
        PanelTitleChrome.SyncScaleGlyph(_scaleButton, _resizer);
        TrySubscribeToRegistry();
        ShowTab(false);
        RebuildList();
        if (_ticker == null && _body != null) _ticker = _body.schedule.Execute(Tick).Every(1000);
    }

    public void Close()
    {
        if (_overlay == null) return;
        _overlay.style.display = DisplayStyle.None;
        _overlay.pickingMode = PickingMode.Ignore;
        _modal.pickingMode = PickingMode.Ignore;
    }

    public void Toggle() { if (IsOpen) Close(); else Open(); }
    public bool IsOpen => _overlay != null && _overlay.style.display == DisplayStyle.Flex;
    void IUIPanel.Show() => Open();
    void IUIPanel.Hide() => Close();

    // ─── Registry subscription ────────────────────────────────────────────────────────────────────────
    private void TrySubscribeToRegistry()
    {
        if (_subscribed) return;
        var registry = EmployeeRegistry.Instance;
        if (registry != null)
        {
            registry.OnEmployeeAdded += OnRegistryChanged;
            registry.OnEmployeeRemoved += OnRegistryChanged;
            _subscribed = true;
            if (_subscribeRetry != null) { StopCoroutine(_subscribeRetry); _subscribeRetry = null; }
            return;
        }
        if (_subscribeRetry == null && isActiveAndEnabled) _subscribeRetry = StartCoroutine(SubscribeRetryLoop());
    }

    private IEnumerator SubscribeRetryLoop()
    {
        var wait = new WaitForSeconds(0.25f);
        while (!_subscribed) { yield return wait; TrySubscribeToRegistry(); }
    }

    private void UnsubscribeFromRegistry()
    {
        if (_subscribeRetry != null) { StopCoroutine(_subscribeRetry); _subscribeRetry = null; }
        if (!_subscribed) return;
        var registry = EmployeeRegistry.Instance;
        if (registry != null)
        {
            registry.OnEmployeeAdded -= OnRegistryChanged;
            registry.OnEmployeeRemoved -= OnRegistryChanged;
        }
        _subscribed = false;
    }

    private void OnRegistryChanged(EmployeeIdentity _) { if (IsOpen) RebuildList(); }

    // ─── Status ───────────────────────────────────────────────────────────────────────────────────────
    private enum Group { OnSite, OffShift, Away, Former }

    private static Group GroupOf(Entry e)
    {
        var r = e.Record;
        if (e.Former || r.status == EmploymentStatus.Terminated || r.status == EmploymentStatus.Resigned || r.status == EmploymentStatus.Deceased || r.status == EmploymentStatus.MedicallyRetired) return Group.Former;
        if (r.isInjured || r.status == EmploymentStatus.Injured || r.status == EmploymentStatus.Suspended || r.status == EmploymentStatus.OnLeave) return Group.Away;
        if (e.Identity == null || ShiftDutyService.IsHome(e.Identity)) return Group.OffShift;
        return Group.OnSite;
    }

    /// <summary>Short status word + its colour, for the list and the badge.</summary>
    private static (string word, Color color) StatusOf(Entry e)
    {
        var r = e.Record;
        switch (GroupOf(e))
        {
            case Group.Former:
                return r.status == EmploymentStatus.Resigned ? ("Quit", OffC)
                     : r.status == EmploymentStatus.Deceased ? ("Deceased", OffC)
                     : r.status == EmploymentStatus.MedicallyRetired ? ("Disabled", OffC)
                     : ("Let go", BadC);
            case Group.Away:
                if (r.injuryFate == InjuryFate.Died) return ("Deceased", BadC);
                if (r.isInjured || r.status == EmploymentStatus.Injured) return ("Injured", BadC);
                if (r.status == EmploymentStatus.Suspended) return ("Suspended", WarnC);
                return ("On leave", AwayC);
            case Group.OffShift:
                return ("Off shift", OffC);
        }
        if (ShiftDutyService.IsOffDuty(e.Identity)) return ("Coming / going", AwayC);
        if (r.sentHomeUntilMinute > GameWeek.NowMinute) return (HrService.AwayWord(r) ?? "Sent home", WarnC);
        return ("On the floor", GoodC);
    }

    /// <summary>One sentence: where they are and what they are doing right now.</summary>
    private static string LiveLine(Entry e)
    {
        var r = e.Record;
        switch (GroupOf(e))
        {
            case Group.Former:
                var lastDay = LastEventDay(r);
                string on = lastDay > 0 ? " on " + GameWeek.Label(lastDay) : "";
                if (r.status == EmploymentStatus.Deceased) return $"Died on the job{on}: {r.injuryDescription.ToLowerInvariant()}. Records kept on file.";
                if (r.status == EmploymentStatus.MedicallyRetired) return $"Left{on}, hurt too badly to work again: {r.injuryDescription.ToLowerInvariant()}. Records kept on file.";
                return r.status == EmploymentStatus.Resigned
                    ? $"Quit{(lastDay > 0 ? " on " + GameWeek.Label(lastDay) : "")}. Records kept on file."
                    : $"No longer with the company{(lastDay > 0 ? " (since " + GameWeek.Label(lastDay) + ")" : "")}. Records kept on file.";
            case Group.Away:
                if (r.isInjured) return $"{r.injuryDescription}. {r.RecoveryText}";
                if (r.status == EmploymentStatus.Suspended) return "Suspended: not coming in until you bring them back.";
                return "On leave: not coming in until you bring them back.";
        }
        string duty = e.Identity != null ? BreakService.Describe(e.Identity) ?? ShiftDutyService.Describe(e.Identity) ?? CrewStage.Describe(e.Identity) ?? HrService.Describe(e.Identity) : null;
        if (!string.IsNullOrEmpty(duty)) return duty;
        return "At work: " + (r.currentAssignment switch
        {
            EmployeeAssignment.ReceiveInbound => "receiving inbound freight",
            EmployeeAssignment.DriveDockstalker => "driving a dock stocker",
            EmployeeAssignment.DriveReach => "driving a reach truck",
            EmployeeAssignment.OrderSelection => "selecting orders",
            EmployeeAssignment.GuardShack => "working the guard shack",
            EmployeeAssignment.Patrol => "on patrol, waiting for work",
            _ => r.currentAssignment.ToString().ToLower(),
        }) + ".";
    }

    private static int LastEventDay(EmployeeRecord r)
    {
        var c = r.career;
        return c != null && c.history != null && c.history.Count > 0 ? c.history[c.history.Count - 1].day : 0;
    }

    // ─── Body: directory + profile ────────────────────────────────────────────────────────────────────
    private void BuildBody()
    {
        if (_body != null) return;
        var old = _modal.Q<VisualElement>(className: "main-content");
        if (old != null) old.RemoveFromHierarchy();

        var tabs = new VisualElement();
        tabs.style.flexDirection = FlexDirection.Row;
        tabs.style.flexShrink = 0f;
        tabs.style.paddingLeft = 14f;
        tabs.style.paddingTop = 6f;
        _staffTab = WindowTab("Staff", false);
        _managementTab = WindowTab("Management", true);
        tabs.Add(_staffTab);
        tabs.Add(_managementTab);
        _modal.Add(tabs);

        _body = new VisualElement();
        _body.AddToClassList("sf-body");
        _modal.Add(_body);
        _management = new BossFileView();
        _modal.Add(_management);
        ShowTab(false);

        // ── directory ──
        _listBox = new VisualElement();
        _listBox.AddToClassList("sf-list");
        _body.Add(_listBox);

        _search = new TextField();
        _search.AddToClassList("sf-search");
        _search.textEdition.placeholder = "Search by name or ID...";
        _search.RegisterValueChangedCallback(_ => RebuildList());
        _listBox.Add(_search);
        var searchInput = _search.Q(className: "unity-base-text-field__input") ?? _search.Q(className: "unity-text-field__input");
        if (searchInput != null) foreach (var t in searchInput.Query<TextElement>().ToList()) ReadableFont.Apply(t, size: 15);

        var chips = new VisualElement();
        chips.AddToClassList("sf-chips");
        foreach (var (key, label) in new[] { ("all", "All"), ("onsite", "On site"), ("off", "Off shift"), ("away", "Away"), ("former", "Former") })
        {
            var k = key;
            var b = new Button(() => { _group = k; RebuildList(); }) { text = label };
            b.AddToClassList("sf-chip");
            ReadableFont.Apply(b, size: 13);
            _groupChips[key] = b;
            chips.Add(b);
        }
        _listBox.Add(chips);

        var drops = new VisualElement();
        drops.AddToClassList("sf-drops");
        var roleChoices = new List<string> { AllRoles };
        foreach (EmployeeRole role in Enum.GetValues(typeof(EmployeeRole))) roleChoices.Add(role.DisplayName());
        _roleFilter = new DropdownField(roleChoices, 0);
        _roleFilter.AddToClassList("sf-drop");
        _roleFilter.RegisterValueChangedCallback(_ => RebuildList());
        HudDropdownStyle.Apply(_roleFilter);
        _sort = new DropdownField(new List<string> { SortName, SortJob, SortNewest, SortTenure, SortMorale, SortFatigue, SortWork }, 0);
        _sort.AddToClassList("sf-drop");
        _sort.RegisterValueChangedCallback(_ => RebuildList());
        HudDropdownStyle.Apply(_sort);
        drops.Add(_roleFilter);
        drops.Add(_sort);
        _listBox.Add(drops);

        _listScroll = new ScrollView(ScrollViewMode.Vertical);
        _listScroll.AddToClassList("sf-scroll");
        _listScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        _listBox.Add(_listScroll);
        NoGroupTransform(_listScroll);

        // ── profile ──
        _profileBox = new VisualElement();
        _profileBox.AddToClassList("sf-profile");
        _body.Add(_profileBox);
        _profileScroll = new ScrollView(ScrollViewMode.Vertical);
        _profileScroll.AddToClassList("sf-scroll");
        _profileScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        _profileBox.Add(_profileScroll);
        NoGroupTransform(_profileScroll);
    }

    private Button WindowTab(string text, bool management)
    {
        var b = new Button(() => ShowTab(management)) { text = text };
        b.AddToClassList("sf-chip");
        ReadableFont.Apply(b, bold: true, size: 15);
        b.style.width = 150f;
        b.style.height = 30f;
        return b;
    }

    private void ShowTab(bool management)
    {
        if (_body == null || _management == null) return;
        _body.style.display = management ? DisplayStyle.None : DisplayStyle.Flex;
        _management.style.display = management ? DisplayStyle.Flex : DisplayStyle.None;
        _staffTab.EnableInClassList("sf-chip-on", !management);
        _managementTab.EnableInClassList("sf-chip-on", management);
        if (management && IsOpen) _management.Enter();
    }

    /// <summary>Straight to the boss's file (the button on the boss's ID card).</summary>
    public void OpenBossFile()
    {
        if (!IsOpen)
        {
            if (UIKeyBindingManager.Instance != null) UIKeyBindingManager.Instance.ToggleUI(4, this);
            else Open();
        }
        ShowTab(true);
    }

    /// <summary>A ScrollView's content gets UsageHints.GroupTransform by default, and under the maximize button's scale
    /// transform (ResizableWindow.ApplyScale) that content stopped drawing at all: blank list and profile (2026-12-16,
    /// found live). Plain rendering draws it fine at any scale; the lists here are short, so the cost is nothing.</summary>
    private static void NoGroupTransform(ScrollView sv)
    {
        if (sv == null) return;
        sv.contentContainer.usageHints = UsageHints.None;
    }

    // ─── Directory ────────────────────────────────────────────────────────────────────────────────────
    private List<Entry> Everyone()
    {
        var list = new List<Entry>();
        var seen = new HashSet<string>();
        var registry = EmployeeRegistry.Instance;
        if (registry != null)
            foreach (var id in registry.All)
            {
                if (id == null || id.Record == null || id.SystemManaged) continue;
                list.Add(new Entry { Record = id.Record, Identity = id });
                if (!string.IsNullOrEmpty(id.Record.employeeGuid)) seen.Add(id.Record.employeeGuid);
            }
        if (FormerEmployeeArchive.HasInstance)
            foreach (var r in FormerEmployeeArchive.Instance.All)
                if (r != null && (string.IsNullOrEmpty(r.employeeGuid) || seen.Add(r.employeeGuid)))
                    list.Add(new Entry { Record = r, Former = true });
        return list;
    }

    private void RebuildList()
    {
        if (_listScroll == null) return;
        var all = Everyone();

        // chip counts (before the other filters, so the chips read as "how many of each")
        int onsite = 0, off = 0, away = 0, former = 0;
        foreach (var e in all)
            switch (GroupOf(e)) { case Group.OnSite: onsite++; break; case Group.OffShift: off++; break; case Group.Away: away++; break; default: former++; break; }
        SetChip("all", $"All {all.Count}");
        SetChip("onsite", $"On site {onsite}");
        SetChip("off", $"Off shift {off}");
        SetChip("away", $"Away {away}");
        SetChip("former", $"Former {former}");
        foreach (var kv in _groupChips) kv.Value.EnableInClassList("sf-chip-on", kv.Key == _group);
        if (_countLabel != null) _countLabel.text = $"{all.Count - former} employed  ·  {former} former";

        string q = _search != null ? (_search.value ?? "").Trim() : "";
        string role = _roleFilter != null ? _roleFilter.value : AllRoles;
        _entries.Clear();
        foreach (var e in all)
        {
            var g = GroupOf(e);
            if (_group == "onsite" && g != Group.OnSite) continue;
            if (_group == "off" && g != Group.OffShift) continue;
            if (_group == "away" && g != Group.Away) continue;
            if (_group == "former" && g != Group.Former) continue;
            if (role != AllRoles && e.Record.role.DisplayName() != role) continue;
            if (q.Length > 0 && (e.Record.employeeName ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                             && (e.Record.employeeId ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
            _entries.Add(e);
        }
        SortEntries();

        _listScroll.Clear();
        if (_entries.Count == 0)
        {
            var none = Txt(all.Count == 0 ? "Nobody on the payroll yet. Hire people on the Hiring Board (Staff > Hiring)." : "Nobody matches these filters.", 14, Dim);
            none.style.whiteSpace = WhiteSpace.Normal;
            none.style.unityTextAlign = TextAnchor.MiddleCenter;
            none.style.marginTop = 30f;
            _listScroll.Add(none);
        }
        foreach (var e in _entries) _listScroll.Add(BuildRow(e));

        // Someone is always selected (Mr Savage: an empty profile "looks really dumb").
        Entry keep = _entries.Find(x => x.Record.employeeGuid == _selectedGuid && !string.IsNullOrEmpty(_selectedGuid));
        Select(keep ?? (_entries.Count > 0 ? _entries[0] : null));
    }

    private void SetChip(string key, string text) { if (_groupChips.TryGetValue(key, out var b)) b.text = text; }

    private void SortEntries()
    {
        string s = _sort != null ? _sort.value : SortName;
        Comparison<Entry> byName = (a, b) => string.Compare(a.Record.employeeName, b.Record.employeeName, StringComparison.OrdinalIgnoreCase);
        Comparison<Entry> cmp = s switch
        {
            SortJob => (a, b) => { int c = string.Compare(a.Record.role.DisplayName(), b.Record.role.DisplayName(), StringComparison.Ordinal); return c != 0 ? c : byName(a, b); },
            SortNewest => (a, b) => b.Record.hireGameDay.CompareTo(a.Record.hireGameDay),
            SortTenure => (a, b) => a.Record.hireGameDay.CompareTo(b.Record.hireGameDay),
            SortMorale => (a, b) => a.Record.morale.CompareTo(b.Record.morale),
            SortFatigue => (a, b) => b.Record.fatigue.CompareTo(a.Record.fatigue),
            SortWork => (a, b) => (b.Record.career?.tasksDone ?? 0).CompareTo(a.Record.career?.tasksDone ?? 0),
            _ => byName,
        };
        // former employees always sink below current ones; ties fall back to the name so the order never jumps
        _entries.Sort((a, b) =>
        {
            int f = (GroupOf(a) == Group.Former).CompareTo(GroupOf(b) == Group.Former);
            if (f != 0) return f;
            int c = cmp(a, b);
            return c != 0 ? c : byName(a, b);
        });
    }

    private VisualElement BuildRow(Entry e)
    {
        var r = e.Record;
        Color rc = RoleColors.For(r.role);
        bool former = GroupOf(e) == Group.Former;

        var row = new VisualElement();
        row.AddToClassList("sf-row");
        if (former) row.AddToClassList("sf-row-former");
        row.style.borderLeftColor = rc;
        row.userData = e;
        row.RegisterCallback<ClickEvent>(_ => Select(e));

        var pic = new VisualElement();
        pic.AddToClassList("sf-row-pic");
        pic.style.borderTopColor = pic.style.borderBottomColor = pic.style.borderLeftColor = pic.style.borderRightColor = rc;
        var sprite = EmployeePhotoBooth.ResolveDisplaySprite(r);
        if (sprite != null) pic.style.backgroundImage = new StyleBackground(sprite);
        row.Add(pic);

        var mid = new VisualElement();
        mid.AddToClassList("sf-row-mid");
        var name = Txt(r.employeeName, 15, Ink, bold: true);
        mid.Add(name);
        var job = Txt(r.role.DisplayName(), 12, RoleColors.Light(r.role));
        mid.Add(job);
        var stat = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 2f } };
        var dot = new VisualElement();
        dot.AddToClassList("sf-dot");
        stat.Add(dot);
        var statusLbl = Txt("", 12, Soft);
        stat.Add(statusLbl);
        mid.Add(stat);
        row.Add(mid);

        if (!former)
        {
            // tiny morale / fatigue pips at the right
            var mini = new VisualElement();
            mini.AddToClassList("sf-row-mini");
            mini.Add(MiniBar(r.morale, new Color32(80, 200, 100, 255), "Morale"));
            mini.Add(MiniBar(r.fatigue, new Color32(220, 60, 60, 255), "Fatigue"));
            row.Add(mini);
        }

        e.Row = row; e.Dot = dot; e.StatusLabel = statusLbl;
        RefreshRowStatus(e);
        return row;
    }

    private static VisualElement MiniBar(float pct, Color c, string tip)
    {
        var bg = new VisualElement();
        bg.AddToClassList("sf-mini-bg");
        var fill = new VisualElement();
        fill.AddToClassList("sf-mini-fill");
        fill.style.backgroundColor = c;
        fill.style.width = Length.Percent(Mathf.Clamp(pct, 0f, 100f));
        bg.Add(fill);
        RuntimeTooltip.Attach(bg, $"{tip} {pct:0}%");
        return bg;
    }

    private static void RefreshRowStatus(Entry e)
    {
        var (word, col) = StatusOf(e);
        if (e.StatusLabel != null) e.StatusLabel.text = word;
        if (e.Dot != null) e.Dot.style.backgroundColor = col;
    }

    private void Tick()
    {
        if (IsOpen && _management != null && _management.style.display == DisplayStyle.Flex) _management.Refresh();
        if (!IsOpen) return;
        foreach (var e in _entries) RefreshRowStatus(e);
        if (_selected != null)
        {
            if (_liveLine != null) _liveLine.text = LiveLine(_selected);
            RefreshRisk();
            if (_liveBadge != null) { var (w, c) = StatusOf(_selected); _liveBadge.text = w.ToUpper(); Badge(_liveBadge, c); }
        }
    }

    /// <summary>Children of a StatBar: name, track (with the fill in it), value.</summary>
    private void RefreshRisk()
    {
        if (_riskRow == null || _selected?.Record == null) return;
        float risk = _selected.Record.accidentRisk;
        var c = AccidentService.RiskColor(risk);
        _riskRow[0].style.color = c;
        _riskRow[1][0].style.backgroundColor = c;
        _riskRow[1][0].style.width = Length.Percent(risk);
        ((Label)_riskRow[2]).text = $"{risk:0}%";
        _riskRow[2].style.color = risk >= AccidentRules.Red ? BadC : Ink;
    }

    // ─── Profile ──────────────────────────────────────────────────────────────────────────────────────
    private void Select(Entry e)
    {
        bool changed = _selected != e;
        _selected = e;
        _selectedGuid = e?.Record?.employeeGuid;
        foreach (var x in _entries) x.Row?.EnableInClassList("sf-row-on", x == e);
        BuildProfile(e);
        if (changed && e != null)
        {
            _profileScroll.scrollOffset = Vector2.zero;
            var content = _profileScroll.contentContainer;
            content.style.opacity = 0f;
            content.experimental.animation.Start(0f, 1f, 220, (el, t) =>
            {
                el.style.opacity = t;
                el.style.translate = new Translate(0f, (1f - t) * 10f, 0f);
            });
        }
    }

    private void BuildProfile(Entry e)
    {
        _profileScroll.Clear();
        _liveLine = null; _liveBadge = null;
        if (e == null)
        {
            var empty = new VisualElement { style = { alignItems = Align.Center, marginTop = 140f } };
            empty.Add(Txt("No one to show", 22, Soft, bold: true));
            empty.Add(Txt("Change the filters on the left, or hire someone on the Hiring Board (Staff > Hiring).", 14, Dim));
            _profileScroll.Add(empty);
            return;
        }

        var r = e.Record;
        var c = EmployeeCareer.Of(r);
        Color rc = RoleColors.For(r.role);
        var group = GroupOf(e);

        // ── hero ──
        var hero = new VisualElement();
        hero.AddToClassList("sf-hero");
        hero.style.borderTopColor = rc;
        hero.style.backgroundColor = Color.Lerp(CardBg, rc, 0.10f);

        var pic = new VisualElement();
        pic.AddToClassList("sf-hero-pic");
        pic.style.borderTopColor = pic.style.borderBottomColor = pic.style.borderLeftColor = pic.style.borderRightColor = rc;
        var sprite = EmployeePhotoBooth.ResolveDisplaySprite(r);
        if (sprite != null) pic.style.backgroundImage = new StyleBackground(sprite);
        var badge = RoleColors.Badge(r.role, 30f);   // guards: gold badge on the photo corner (2026-12-17)
        if (badge != null) { badge.style.position = Position.Absolute; badge.style.right = -8; badge.style.bottom = -8; pic.Add(badge); pic.style.overflow = Overflow.Visible; }
        hero.Add(pic);

        var info = new VisualElement { style = { flexGrow = 1f, flexShrink = 1f } };
        var topLine = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
        var nm = Txt(r.employeeName, 28, Ink, bold: true);
        nm.style.flexShrink = 1f;
        nm.style.whiteSpace = WhiteSpace.Normal;
        topLine.Add(nm);
        topLine.Add(new VisualElement { style = { flexGrow = 1f } });
        var (word, wc) = StatusOf(e);
        _liveBadge = Txt(word.ToUpper(), 12, Ink, bold: true);
        Badge(_liveBadge, wc);
        topLine.Add(_liveBadge);
        info.Add(topLine);

        var pills = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 4f, flexWrap = Wrap.Wrap } };
        var rolePill = new VisualElement();
        rolePill.AddToClassList("sf-pill");
        rolePill.style.backgroundColor = new Color(rc.r, rc.g, rc.b, 0.25f);
        rolePill.style.borderTopColor = rolePill.style.borderBottomColor = rolePill.style.borderLeftColor = rolePill.style.borderRightColor = rc;
        if (_roleIconLibrary != null)
        {
            var icon = _roleIconLibrary.GetIcon(r.role);
            if (icon != null)
            {
                var ic = new VisualElement();
                ic.AddToClassList("sf-pill-icon");
                ic.style.backgroundImage = new StyleBackground(icon);
                rolePill.Add(ic);
            }
        }
        rolePill.Add(Txt(r.role.DisplayName(), 13, RoleColors.Light(r.role), bold: true));
        pills.Add(rolePill);
        pills.Add(Pill($"ID {r.employeeId}", Soft));
        pills.Add(Pill($"LVL {Mathf.Max(1, r.skillLevel)}", new Color32(244, 200, 70, 255)));
        info.Add(pills);

        _liveLine = Txt(LiveLine(e), 15, Ink);
        _liveLine.style.whiteSpace = WhiteSpace.Normal;
        _liveLine.style.marginTop = 10f;
        info.Add(_liveLine);

        info.Add(TenureLine(r, c, group));

        if (group == Group.OnSite && e.Identity != null)
        {
            var find = new Button(() => { var id = e.Identity; Close(); EmployeeHighlighter.Instance.FocusAndHighlight(id); }) { text = "Find on the floor" };
            find.AddToClassList("sf-btn");
            find.style.alignSelf = Align.FlexStart;
            find.style.marginTop = 10f;
            ReadableFont.Apply(find, bold: true, size: 14);
            info.Add(find);
        }
        hero.Add(info);
        _profileScroll.Add(hero);

        // ── two columns of sections ──
        var cols = new VisualElement();
        cols.AddToClassList("sf-cols");
        var left = new VisualElement();
        left.AddToClassList("sf-col");
        var right = new VisualElement();
        right.AddToClassList("sf-col");
        cols.Add(left); cols.Add(right);
        _profileScroll.Add(cols);

        left.Add(ConditionSection(r, group));
        left.Add(WorkSection(r, c));
        left.Add(PersonalitySection(r));
        var boss = r.role == EmployeeRole.Supervisor ? LeadershipSection(r) : BossSection(r);
        if (boss != null) left.Add(boss);
        right.Add(ScheduleSection(r, group));
        right.Add(PaySection(r, c));
        if (HrService.Active || r.hr?.sheets?.Count > 0) right.Add(HrSection(r));
        right.Add(AwardsSection(c));
        right.Add(HistorySection(r, c));

        if (group != Group.Former) _profileScroll.Add(ActionsSection(e));
    }

    private Label TenureLine(EmployeeRecord r, EmployeeCareer c, Group g)
    {
        string text;
        if (r.hireGameDay >= 1)
        {
            int days = Mathf.Max(1, GameWeek.Today - r.hireGameDay + 1);
            text = $"Hired {GameWeek.Label(r.hireGameDay)}";
            text += g == Group.Former ? $"  ·  worked {c.daysWorked} day{(c.daysWorked == 1 ? "" : "s")}" : $"  ·  {days} day{(days == 1 ? "" : "s")} with the company";
        }
        else text = string.IsNullOrEmpty(r.hireDateIso) ? "Hire date not on file" : $"Hired {r.hireDateIso}";
        var l = Txt(text, 13, Dim);
        l.style.marginTop = 4f;
        return l;
    }

    // ── sections ──
    private VisualElement Section(string title, string subtitle = null)
    {
        var s = new VisualElement();
        s.AddToClassList("sf-section");
        var h = Txt(title, 13, Rim, bold: true);
        h.style.letterSpacing = 1.5f;
        s.Add(h);
        if (!string.IsNullOrEmpty(subtitle))
        {
            var sub = Txt(subtitle, 12, Dim);
            sub.style.whiteSpace = WhiteSpace.Normal;
            sub.style.marginBottom = 4f;
            s.Add(sub);
        }
        return s;
    }

    private VisualElement ConditionSection(EmployeeRecord r, Group g)
    {
        var s = Section(g == Group.Former ? "CONDITION WHEN THEY LEFT" : "HOW THEY'RE DOING");
        s.Add(StatBar("Fatigue", r.fatigue, new Color32(220, 60, 60, 255), r.fatigue >= 80f));
        _riskRow = null;
        if (g != Group.Former)
            s.Add(_riskRow = StatBar("Risk", r.accidentRisk, AccidentService.RiskColor(r.accidentRisk), r.accidentRisk >= AccidentRules.Red));
        s.Add(StatBar("Morale", r.morale, new Color32(80, 200, 100, 255), r.morale < 25f));
        s.Add(StatBar("To next level", GrowthService.Progress(r) * 100f, new Color32(244, 200, 70, 255), false));
        if (g != Group.Former || GrowthService.Of(r).skills.Count > 0)
        {
            var learned = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 4f, marginBottom = 4f } };
            var tiles = SkillTreeUI.Learned(r, 30f); tiles.style.flexShrink = 1f; tiles.style.flexGrow = 1f; tiles.style.flexBasis = 0f;
            if (r.growth.skills.Count == 0) tiles.Add(Txt("No skills learned yet.", 13, Soft));
            learned.Add(tiles);
            if (g != Group.Former) { var open = SkillTreeUI.OpenButton(r); open.style.marginTop = 0f; open.style.width = 160f; learned.Add(open); }
            s.Add(learned);
        }
        if (r.role == EmployeeRole.Security)   // the two guard stats (GuardStats, 2026-12-17), 1-10 shown as 10-100
        {
            s.Add(StatBar("Vigilance", GuardStats.Vigilance(r) * 10f, RoleColors.BadgeGold, false));
            s.Add(StatBar("Intimidation", GuardStats.Intimidation(r) * 10f, RoleColors.BadgeGold, false));
        }

        if (g != Group.Former)
        {
            var chips = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 6f } };
            float pace = WorkPace.For(r);
            var paceChip = Pill($"Work pace {Mathf.RoundToInt(pace * 100f)}%", pace < 0.95f ? WarnC : pace > 1.02f ? GoodC : Soft);
            string why = WorkPace.Describe(r);
            if (!string.IsNullOrEmpty(why)) RuntimeTooltip.Attach(paceChip, why);
            chips.Add(paceChip);
            if (BreakService.IsFloorRole(r.role))
            {
                float hands = WorkPace.Skill(r);
                var handChip = Pill($"Hand work {Mathf.RoundToInt(hands * 100f)}%", hands < 0.95f ? WarnC : hands > 1.02f ? GoodC : Soft);
                RuntimeTooltip.Attach(handChip, "From their level: how fast they pick, receive and work the forks. Work and lessons from a supervisor bring the next level.");
                chips.Add(handChip);
            }
            if (r.fatigue >= 75f) chips.Add(Pill("Exhausted", BadC));
            if (r.morale < 25f) chips.Add(Pill("Miserable", BadC));
            else if (r.morale >= 75f) chips.Add(Pill("Happy", GoodC));
            string talk = JobTalkService.Describe(r);
            if (talk != null) chips.Add(Pill(talk.TrimEnd('.'), r.jobTalk.stage >= 2 || r.jobTalk.quitAtMinute != 0 ? BadC : WarnC));
            s.Add(chips);
            AddFeelings(s, r);
        }

        if (r.isInjured)
        {
            var box = Txt($"Injury: {r.injuryDescription}. {r.RecoveryText}", 13, BadC, bold: true);
            box.style.whiteSpace = WhiteSpace.Normal;
            box.style.marginTop = 8f;
            box.style.backgroundColor = new Color(0.86f, 0.24f, 0.24f, 0.15f);
            box.style.paddingTop = box.style.paddingBottom = 6f; box.style.paddingLeft = box.style.paddingRight = 8f;
            Round(box, 6f);
            s.Add(box);
        }
        return s;
    }

    /// <summary>Why their morale is where it is: the five feelings it follows, each with its reason as a tooltip (2026-12-23).</summary>
    private void AddFeelings(VisualElement s, EmployeeRecord r)
    {
        string summary = EmployeeFeelings.Describe(r);
        if (summary == null) return;   // HAL block: morale follows the old rule
        var head = Txt("WHY THEY FEEL THIS WAY", 12, Dim, bold: true);
        head.style.marginTop = 12f;
        s.Add(head);
        foreach (var f in EmployeeFeelings.All)
        {
            float v = EmployeeFeelings.Get(r, f);
            var row = StatBar(EmployeeFeelings.Name(f), v, EmployeeFeelings.ColorFor(v), v < 35f);
            RuntimeTooltip.Attach(row, EmployeeFeelings.Why(r, f));
            s.Add(row);
        }
        var line = Txt(summary, 13, Soft);
        line.style.whiteSpace = WhiteSpace.Normal;
        line.style.marginTop = 8f;
        s.Add(line);
    }

    private VisualElement StatBar(string label, float value, Color col, bool alarm)
    {
        float pct = Mathf.Clamp(value, 0f, 100f);
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 6f } };
        var l = Txt(label, 13, col, bold: true);
        l.style.width = 92f; l.style.flexShrink = 0f;   // wide enough for "Intimidation"
        row.Add(l);
        var bg = new VisualElement();
        bg.AddToClassList("sf-bar-bg");
        var fill = new VisualElement();
        fill.AddToClassList("sf-bar-fill");
        fill.style.backgroundColor = col;
        fill.style.width = Length.Percent(0f);
        bg.Add(fill);
        row.Add(bg);
        var v = Txt($"{pct:0}%", 14, alarm ? BadC : Ink, bold: true);
        v.style.width = 48f;
        v.style.unityTextAlign = TextAnchor.MiddleRight;
        row.Add(v);
        fill.experimental.animation.Start(0f, 1f, 600, (f, t) => f.style.width = Length.Percent(pct * (1f - (1f - t) * (1f - t) * (1f - t))));
        return row;
    }

    private VisualElement WorkSection(EmployeeRecord r, EmployeeCareer c)
    {
        var s = Section("WORK RECORD", "Counted since this record was started.");
        float hours = c.MinutesIncludingToday(r) / 60f;

        // the one number for their job
        string headline, headlineLabel;
        switch (r.role)
        {
            case EmployeeRole.OrderSelector:
                headline = hours >= 0.5f ? $"{c.casesPicked / hours:0}" : "-";
                headlineLabel = "cases picked per hour on the clock";
                break;
            case EmployeeRole.ReachTruckOperator:
            case EmployeeRole.DockStockerOperator:
            case EmployeeRole.Receiver:
                headline = hours >= 0.5f ? $"{c.palletsMoved / hours:0.0}" : "-";
                headlineLabel = "pallets per hour on the clock";
                break;
            default:
                headline = hours >= 0.5f ? $"{c.tasksDone / hours:0.0}" : "-";
                headlineLabel = "jobs per hour on the clock";
                break;
        }
        var big = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexEnd, marginTop = 4f, marginBottom = 6f } };
        var bigNum = Txt(headline, 34, Ink, bold: true);
        bigNum.style.marginRight = 10f;
        big.Add(bigNum);
        var bigLbl = Txt(headlineLabel, 13, Soft);
        bigLbl.style.marginBottom = 6f;
        bigLbl.style.whiteSpace = WhiteSpace.Normal;
        bigLbl.style.flexShrink = 1f;
        big.Add(bigLbl);
        s.Add(big);

        var tiles = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
        tiles.Add(Tile($"{c.tasksDone}", "jobs done"));
        tiles.Add(Tile($"{c.palletsMoved}", "pallets moved"));
        tiles.Add(Tile($"{c.casesPicked}", "cases picked"));
        tiles.Add(Tile($"{hours:0.#}", "hours worked"));
        int weekMin = c.LastWeekMinutes(r);
        tiles.Add(Tile($"{weekMin / 60f:0.#}", "hours, last 7 days"));
        int weeks = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(1, r.hireGameDay >= 1 ? GameWeek.Today - r.hireGameDay + 1 : c.daysWorked) / 7f));
        tiles.Add(Tile($"{hours / weeks:0.#}", "hours a week (avg)"));
        tiles.Add(Tile($"{(c.careerOvertimeMinutes + r.overtimeMinutesToday) / 60f:0.#}", "overtime hours"));
        tiles.Add(Tile($"{c.daysWorked}", "days worked"));
        s.Add(tiles);

        // last 14 days of hours
        var chartTitle = Txt("Hours, last 14 days", 12, Dim);
        chartTitle.style.marginTop = 8f;
        s.Add(chartTitle);
        var chart = new VisualElement();
        chart.AddToClassList("sf-chart");
        var days = new List<int>(c.recentMinutes);
        days.Add(r.minutesWorkedToday);
        while (days.Count < EmployeeCareer.RecentDays + 1) days.Insert(0, 0);
        if (days.Count > EmployeeCareer.RecentDays + 1) days.RemoveRange(0, days.Count - (EmployeeCareer.RecentDays + 1));
        int max = 600;
        foreach (int m in days) max = Mathf.Max(max, m);
        for (int i = 0; i < days.Count; i++)
        {
            bool today = i == days.Count - 1;
            var col = new VisualElement { style = { flexGrow = 1f, flexBasis = 0, justifyContent = Justify.FlexEnd, alignItems = Align.Center, marginLeft = 1.5f, marginRight = 1.5f } };
            var bar = new VisualElement();
            bar.AddToClassList("sf-chart-bar");
            float h = days[i] <= 0 ? 2f : Mathf.Max(4f, 56f * days[i] / max);
            bar.style.height = 0f;
            bar.style.backgroundColor = today ? (Color)new Color32(244, 200, 70, 255) : days[i] > 0 ? Rim : new Color(1f, 1f, 1f, 0.12f);
            int idx = i;
            bar.schedule.Execute(() => bar.experimental.animation.Start(0f, 1f, 350, (b, t) => b.style.height = h * t)).ExecuteLater(idx * 25);
            RuntimeTooltip.Attach(col, today ? $"Today: {days[i] / 60f:0.#} h so far" : $"{days.Count - 1 - i} day{(days.Count - 1 - i == 1 ? "" : "s")} ago: {days[i] / 60f:0.#} h");
            col.Add(bar);
            chart.Add(col);
        }
        s.Add(chart);
        return s;
    }

    private VisualElement Tile(string value, string label)
    {
        var t = new VisualElement();
        t.AddToClassList("sf-tile");
        t.Add(Txt(value, 19, Ink, bold: true));
        var l = Txt(label, 11, Dim);
        l.style.whiteSpace = WhiteSpace.Normal;
        t.Add(l);
        return t;
    }

    private VisualElement ScheduleSection(EmployeeRecord r, Group g)
    {
        var s = Section("SCHEDULE");
        if (g == Group.Former)
        {
            s.Add(Txt("No longer on the schedule.", 13, Dim));
            return s;
        }
        int today = GameWeek.Today;
        var plan = ShiftClock.PlanFor(r, today) ?? new ShiftPlan();
        bool scheduled = ShiftClock.IsScheduled(r);
        int todayDow = GameWeek.DayOfWeek(today);
        var week = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 6f } };
        for (int i = 0; i < 7; i++)
        {
            int start = plan.StartOn(i);
            bool off = scheduled && start < 0;
            bool night = !off && start >= 0 && GameWeek.IsNightStart(start);
            var cell = new VisualElement();
            cell.AddToClassList("sf-day");
            if (off) cell.AddToClassList("sf-day-off");
            if (night) cell.AddToClassList("sf-day-night");
            if (i == todayDow) cell.AddToClassList("sf-day-today");
            cell.Add(Txt(GameWeek.Short[i], 11, i == todayDow ? WarnC : Dim, bold: true));
            cell.Add(Txt(!scheduled ? "ANY" : off ? "OFF" : GameWeek.Clock(start), 13, off ? Dim : Ink, bold: !off));
            week.Add(cell);
        }
        s.Add(week);

        string note = !scheduled
            ? "No schedule yet: works around the clock. Set one in the Shift Manager (Staff > Shifts)."
            : $"{(plan.tenHour ? "10" : "8")} h shifts, {plan.WeeklyPaidHours:0} h a week.";
        if (scheduled && r.pendingEffectiveDay >= 0) note += $" New schedule from {GameWeek.Label(r.pendingEffectiveDay)}.";
        var n = Txt(note, 13, Soft);
        n.style.whiteSpace = WhiteSpace.Normal;
        n.style.marginTop = 6f;
        s.Add(n);
        s.Add(Txt(r.shiftPreference switch
        {
            ShiftPreference.Days => "Prefers day shifts.",
            ShiftPreference.Nights => "Prefers night shifts.",
            _ => "Happy on days or nights.",
        }, 13, Dim));
        return s;
    }

    private VisualElement PaySection(EmployeeRecord r, EmployeeCareer c)
    {
        var s = Section("PAY");
        var tiles = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 4f } };
        tiles.Add(Tile($"${r.hourlyWage:0.00}", "an hour"));
        var plan = ShiftClock.PlanFor(r, GameWeek.Today);
        if (plan != null && plan.HasAny) tiles.Add(Tile($"${r.hourlyWage * plan.WeeklyPaidHours:#,0}", "a week (scheduled)"));
        tiles.Add(Tile($"${r.totalWagesPaid:#,0}", "paid so far"));
        s.Add(tiles);
        return s;
    }

    private VisualElement PersonalitySection(EmployeeRecord r)
    {
        var s = Section("PERSONALITY");
        EmployeeTraits.EnsureRolled(r);
        float mood = Mathf.Clamp(r.moodBalance, -100f, 100f);

        var track = new VisualElement { style = { height = 12f, flexDirection = FlexDirection.Row, backgroundColor = new Color(0f, 0f, 0f, 0.35f), marginTop = 6f, overflow = Overflow.Hidden } };
        Round(track, 6f);
        var lhs = new VisualElement { style = { flexGrow = 1f, flexBasis = 0, flexDirection = FlexDirection.RowReverse } };
        lhs.Add(new VisualElement { style = { backgroundColor = BadC, height = Length.Percent(100), width = Length.Percent(Mathf.Max(0f, -mood)) } });
        var rhs = new VisualElement { style = { flexGrow = 1f, flexBasis = 0, flexDirection = FlexDirection.Row } };
        rhs.Add(new VisualElement { style = { backgroundColor = GoodC, height = Length.Percent(100), width = Length.Percent(Mathf.Max(0f, mood)) } });
        track.Add(lhs);
        track.Add(new VisualElement { style = { width = 2f, backgroundColor = Ink } });
        track.Add(rhs);
        s.Add(track);
        var ends = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 2f } };
        ends.Add(Txt("unhappy", 11, Dim));
        var mw = Txt($"Overall mood: {EmployeeMorale.MoodWord(mood)}", 13, mood >= 25f ? GoodC : mood <= -25f ? BadC : Ink, bold: true);
        mw.style.flexGrow = 1f;
        mw.style.unityTextAlign = TextAnchor.MiddleCenter;
        ends.Add(mw);
        ends.Add(Txt("happy", 11, Dim));
        s.Add(ends);

        if (r.role.Normalize() == EmployeeRole.Security)
        {
            var style = GuardPatrolRules.Style(r);
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexStart, marginTop = 7f } };
            var chip = Pill(GuardPatrolRules.Name(style), Soft);
            chip.style.minWidth = 130f;
            chip.style.flexShrink = 0f;
            row.Add(chip);
            var d = Txt(GuardPatrolRules.Tip(style), 12, Soft);
            d.style.whiteSpace = WhiteSpace.Normal;
            d.style.flexShrink = 1f;
            row.Add(d);
            s.Add(row);
        }
        string care = AccidentService.CareTag(r);
        if (care != null)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexStart, marginTop = 7f } };
            var chip = Pill(care, care == "Careless" ? WarnC : GoodC);
            chip.style.minWidth = 130f;
            chip.style.flexShrink = 0f;
            row.Add(chip);
            var d = Txt(care == "Careless" ? "Their risk of an accident fills faster while they work." : "Their risk of an accident fills slower while they work.", 12, Soft);
            d.style.whiteSpace = WhiteSpace.Normal;
            d.style.flexShrink = 1f;
            d.style.marginLeft = 8f;
            row.Add(d);
            s.Add(row);
        }

        for (int i = 0; i < (r.traits?.Count ?? 0); i++)
        {
            var t = r.traits[i];
            var row = TraitUI.Line(t, 32f, 14, 13);
            row.style.marginTop = 7f;
            s.Add(row);
        }
        return s;
    }

    /// <summary>A supervisor: how they lead and what the crew thinks of it (2026-12-24).</summary>
    private VisualElement LeadershipSection(EmployeeRecord r)
    {
        var s = Section("LEADERSHIP");
        foreach (var t in SupervisorService.TraitsOf(r).traits)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexStart, marginTop = 7f } };
            var chip = Pill((t.good ? "+ " : "- ") + SupervisorRules.Name(t.pair, t.good), t.good ? GoodC : BadC);
            chip.style.minWidth = 130f; chip.style.flexShrink = 0f;
            row.Add(chip);
            var d = Txt(SupervisorRules.Description(t.pair, t.good), 12, Soft);
            d.style.whiteSpace = WhiteSpace.Normal; d.style.flexShrink = 1f; d.style.marginLeft = 8f;
            row.Add(d);
            s.Add(row);
        }
        var (respect, fear, count) = SupervisorService.CrewView(r);
        var head = Txt(count == 0 ? "The crew has not made up its mind yet." : $"What the crew thinks ({count} {(count == 1 ? "person" : "people")})", 13, Ink);
        head.style.marginTop = 10f;
        s.Add(head);
        if (count > 0) OpinionBars(s, respect, fear);
        if (r.lead.warnings > 0)
        {
            var worth = Txt($"Warned you {r.lead.warnings} time{(r.lead.warnings == 1 ? "" : "s")} that work was left at the end of a shift. "
                + (r.lead.savedOrders > 0 ? $"Saved {r.lead.savedOrders} order{(r.lead.savedOrders == 1 ? "" : "s")} worth ${r.lead.savedMoney:N0}." : "No order saved by it yet."), 13, r.lead.savedOrders > 0 ? GoodC : Soft);
            worth.style.whiteSpace = WhiteSpace.Normal; worth.style.marginTop = 10f;
            s.Add(worth);
        }
        if (r.status != EmploymentStatus.Active || !SupervisorService.Active) return s;
        int complaints = r.lead.complaints != null ? r.lead.complaints.Count : 0;
        var talk = ActionBtn(complaints == 0 ? "Talk about leading" : complaints == 1 ? "1 complaint: deal with it" : $"{complaints} complaints: deal with them", () => BossTalkUI.Open(r.employeeGuid), complaints > 0 ? "sf-btn sf-btn-good" : "sf-btn");
        talk.style.marginTop = 10f; talk.style.marginLeft = 0f; talk.style.alignSelf = Align.FlexStart;
        s.Add(talk);
        FocusButtons(s, r);
        return s;
    }

    /// <summary>What this supervisor should care about: five buttons, the one in force is green.</summary>
    private void FocusButtons(VisualElement s, EmployeeRecord r)
    {
        var now = SupervisorCoaching.Focus(r);
        var head = Txt("What they look after", 13, Ink);
        head.style.marginTop = 12f;
        s.Add(head);
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
        foreach (var f in CoachRules.AllFocus)
        {
            var b = ActionBtn(CoachRules.Name(f), () => { SupervisorCoaching.SetFocus(r, f); RebuildList(); }, f == now ? "sf-btn sf-btn-good" : "sf-btn");
            b.style.marginTop = 6f; b.style.marginLeft = 0f; b.style.marginRight = 6f;
            RuntimeTooltip.Attach(b, CoachRules.Description(f));
            row.Add(b);
        }
        s.Add(row);
        var d = Txt(CoachRules.Description(now), 12, Soft);
        d.style.whiteSpace = WhiteSpace.Normal; d.style.marginTop = 6f;
        s.Add(d);
    }

    private void OpinionBars(VisualElement s, float respect, float fear)
    {
        s.Add(StatBar("Respect", respect, respect < SupervisorRules.Disliked ? BadC : respect < SupervisorRules.Respected ? WarnC : GoodC, false));
        s.Add(StatBar("Fear", fear, fear >= SupervisorRules.Feared ? BadC : WarnC, false));
    }

    /// <summary>A worker: what they think of each supervisor they have worked with. Null when there is none.</summary>
    private VisualElement BossSection(EmployeeRecord r)
    {
        if (r.bossOpinions == null || r.bossOpinions.Count == 0 || EmployeeRegistry.Instance == null) return null;
        VisualElement s = null;
        foreach (var o in r.bossOpinions)
            foreach (var e in EmployeeRegistry.Instance.All)
            {
                if (e == null || e.Record == null || e.Record.employeeGuid != o.boss) continue;
                s ??= Section("THE BOSS ON THE FLOOR");
                var l = Txt($"{e.Record.employeeName}: {SupervisorRules.OpinionWord(o.respect, o.fear)}", 13, Ink);
                l.style.marginTop = 6f; l.style.whiteSpace = WhiteSpace.Normal;
                s.Add(l);
                OpinionBars(s, o.respect, o.fear);
                string feud = SupervisorTrouble.Feud(o);
                if (feud != null) s.Add(Txt(feud, 13, Dim));
            }
        return s;
    }

    /// <summary>How much the crew likes them, where they stand on the ladder, and every sheet (click = read it).</summary>
    private VisualElement HrSection(EmployeeRecord r)
    {
        var f = HrService.Of(r);
        var s = Section("HR FILE", HrRules.Name(f.step));
        s.Add(StatBar("Popular", f.liked, f.liked < 35f ? BadC : f.liked <= 65f ? WarnC : GoodC, false));
        s.Add(Txt(HrRules.LikedWord(f.liked), 13, Dim));
        string rumor = RomanceService.Rumor(r);
        if (rumor != null) s.Add(Txt(rumor, 13, Dim));
        for (int i = f.sheets.Count - 1; i >= 0; i--)
        {
            var w = f.sheets[i];
            string how = w.open ? "waiting for HR" : w.letOff ? "torn up" : HrRules.Name(w.step).ToLowerInvariant();
            var b = ActionBtn($"{GameWeek.Label(w.day)}  ·  {HrRules.Name(w.what)}: {how}", () => { if (!w.open) HrMeetingUI.ShowSheet(r, w); else UIToast.Show("Not signed yet. HR will call them in.", 3f); }, "sf-btn");
            b.style.marginTop = 6f; b.style.marginLeft = 0f; b.style.unityTextAlign = TextAnchor.MiddleLeft; b.style.whiteSpace = WhiteSpace.Normal; b.style.height = StyleKeyword.Auto;
            s.Add(b);
        }
        if (f.sheets.Count == 0) s.Add(Txt("Nothing in here. Yet.", 13, Dim));
        return s;
    }

    private VisualElement AwardsSection(EmployeeCareer c)
    {
        int n = c.awards?.Count ?? 0;
        var s = Section("AWARDS", n == 0 ? null : $"{n}");
        if (n == 0) s.Add(Txt("Nothing on the shelf yet.", 13, Dim));
        for (int i = n - 1; i >= Mathf.Max(0, n - 6); i--)
        {
            var a = c.awards[i];
            var row = new VisualElement { style = { marginTop = 6f } };
            row.Add(Txt($"{AwardRules.Title(a.kind)}  ·  {GameWeek.Label(a.day)}", 13, new Color(1f, 0.80f, 0.28f), bold: true));
            var t = Txt(a.text, 13, Ink);
            t.style.whiteSpace = WhiteSpace.Normal;
            row.Add(t);
            s.Add(row);
        }
        var all = JobTalkUI.Btn("All records and awards", JobTalkUI.Plain, AwardsUI.Open);
        all.style.height = 32f; ReadableFont.Apply(all, true, 14);
        s.Add(all);
        return s;
    }

    private VisualElement HistorySection(EmployeeRecord r, EmployeeCareer c)
    {
        var s = Section("HISTORY");
        var list = new List<EmployeeCareer.CareerEvent>(c.history);
        if (list.Count == 0 || !list[0].text.StartsWith("Hired"))
            list.Insert(0, new EmployeeCareer.CareerEvent { day = Mathf.Max(0, r.hireGameDay), text = $"Hired as {r.role.DisplayName()}", kind = 1 });
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var ev = list[i];
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexStart, marginTop = 6f } };
            var dot = new VisualElement();
            dot.AddToClassList("sf-hist-dot");
            dot.style.backgroundColor = ev.kind == 1 ? GoodC : ev.kind == 2 ? BadC : Rim;
            row.Add(dot);
            var col = new VisualElement { style = { flexShrink = 1f } };
            col.Add(Txt(ev.day >= 1 ? GameWeek.Label(ev.day) : "Before records", 11, Dim, bold: true));
            var t = Txt(ev.text, 13, Ink);
            t.style.whiteSpace = WhiteSpace.Normal;
            col.Add(t);
            row.Add(col);
            s.Add(row);
        }
        return s;
    }

    private VisualElement ActionsSection(Entry e)
    {
        var r = e.Record;
        var bar = new VisualElement();
        bar.AddToClassList("sf-actions");
        bool active = r.status == EmploymentStatus.Active && !r.isInjured;
        if (active)
        {
            if (e.Identity != null && JobTalkService.Active && !JobTalkService.HasQuit(r))
                bar.Add(ActionBtn(JobTalkService.ActionRaise, () => JobTalkService.TryAction(JobTalkService.ActionRaise, e.Identity), "sf-btn sf-btn-good"));
            if (SurveyService.WhyNoTalk(e.Identity) == null)
                bar.Add(ActionBtn(SurveyService.ActionTalk, () => SurveyService.TryAction(SurveyService.ActionTalk, e.Identity), "sf-btn sf-btn-good"));
            if (e.Identity != null && r.role.Normalize() == EmployeeRole.Security)   // the gate or the floor
            {
                bool atGate = r.currentAssignment == EmployeeAssignment.GuardShack;
                bar.Add(ActionBtn("Gate duty", () => { EmployeeAssignmentService.Assign(e.Identity, EmployeeAssignment.GuardShack); RebuildList(); }, atGate ? "sf-btn sf-btn-good" : "sf-btn"));
                bar.Add(ActionBtn("Patrol", () => { EmployeeAssignmentService.Assign(e.Identity, EmployeeAssignment.Patrol); RebuildList(); }, atGate ? "sf-btn" : "sf-btn sf-btn-good"));
            }
            bar.Add(ActionBtn("Send on leave", () => SetStatus(r, EmploymentStatus.OnLeave), "sf-btn"));
            bar.Add(ActionBtn("Suspend", () => SetStatus(r, EmploymentStatus.Suspended), "sf-btn"));
        }
        else if (r.injuryFate != InjuryFate.Recovers) return bar;   // on their way out for good: nothing to decide
        else if (r.isInjured)
        {
            bar.Add(ActionBtn("Mark as recovered", () => { EmployeeLifecycleService.Instance?.Recover(r.employeeGuid); RebuildList(); }, "sf-btn"));
        }
        else
        {
            bar.Add(ActionBtn("Bring back to work", () => SetStatus(r, EmploymentStatus.Active), "sf-btn sf-btn-good"));
        }
        bar.Add(new VisualElement { style = { flexGrow = 1f } });
        Button fire = null;
        fire = ActionBtn("Let go", () =>
        {
            if (Time.unscaledTime > _fireArmedUntil)
            {
                _fireArmedUntil = Time.unscaledTime + 3f;
                fire.text = "Click again to let go";
                fire.schedule.Execute(() => { if (fire != null && Time.unscaledTime > _fireArmedUntil) fire.text = "Let go"; }).ExecuteLater(3100);
                return;
            }
            _fireArmedUntil = 0f;
            FireRecord(e);
        }, "sf-btn sf-btn-danger");
        bar.Add(fire);
        return bar;
    }

    private Button ActionBtn(string text, Action onClick, string classes)
    {
        var b = new Button(onClick) { text = text };
        foreach (var c in classes.Split(' ')) b.AddToClassList(c);
        ReadableFont.Apply(b, bold: true, size: 14);
        return b;
    }

    private void SetStatus(EmployeeRecord r, EmploymentStatus st)
    {
        EmployeeLifecycleService.Instance?.SetStatus(r, st);
        RebuildList();
    }

    private void FireRecord(Entry e)
    {
        if (e?.Record == null) return;
        if (e.Identity != null) EmployeeTerminationService.Terminate(e.Identity);
        else EmployeeLifecycleService.Instance?.Fire(e.Record.employeeGuid);
        RebuildList();
    }

    // ── small builders ──
    private static Label Txt(string text, int size, Color color, bool bold = false)
    {
        var l = new Label(text);
        ReadableFont.Apply(l, bold: bold, size: size);
        l.style.color = color;
        l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0f;
        l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0f;
        l.pickingMode = PickingMode.Ignore;
        return l;
    }

    private static Label Pill(string text, Color c)
    {
        var p = Txt(text, 12, c, bold: true);
        p.AddToClassList("sf-pill");
        // Txt zeroes padding/margins inline, which beats the USS: set the pill's own here.
        p.style.paddingLeft = p.style.paddingRight = 10f;
        p.style.paddingTop = p.style.paddingBottom = 3f;
        p.style.marginRight = 6f;
        p.style.marginBottom = 4f;
        p.style.borderTopWidth = p.style.borderBottomWidth = p.style.borderLeftWidth = p.style.borderRightWidth = 1f;
        Round(p, 11f);
        p.style.unityTextAlign = TextAnchor.MiddleCenter;
        p.style.backgroundColor = new Color(c.r, c.g, c.b, 0.14f);
        p.style.borderTopColor = p.style.borderBottomColor = p.style.borderLeftColor = p.style.borderRightColor = new Color(c.r, c.g, c.b, 0.6f);
        p.pickingMode = PickingMode.Position;   // for tooltips
        return p;
    }

    private static void Badge(Label l, Color c)
    {
        l.style.backgroundColor = new Color(c.r, c.g, c.b, 0.25f);
        l.style.borderTopColor = l.style.borderBottomColor = l.style.borderLeftColor = l.style.borderRightColor = c;
        l.style.borderTopWidth = l.style.borderBottomWidth = l.style.borderLeftWidth = l.style.borderRightWidth = 2f;
        Round(l, 12f);
        l.style.paddingLeft = l.style.paddingRight = 12f;
        l.style.paddingTop = l.style.paddingBottom = 4f;
        l.style.color = Color.Lerp(c, Color.white, 0.35f);
        l.style.letterSpacing = 1f;
        l.style.flexShrink = 0f;
    }

    private static void Round(VisualElement e, float r)
    {
        e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
    }

#if UNITY_EDITOR
    [ContextMenu("Open Employee List")]
    private void EditorOpen() => Open();
#endif
}
