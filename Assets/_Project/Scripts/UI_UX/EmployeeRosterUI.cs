// METADATA file_path: Assets/3. UI/7. EmployeeUI/EmployeeRosterUI.cs
using System;
using System.Collections.Generic;
using GameCore.Labor;
using GameCore.Services;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;

/// <summary>
/// Left-side employee roster (toggle with the 3 key). Lists every registered employee as
/// an ID card — identity + stats + level on the left, photo + current task on the
/// right, and an actions dropdown across the bottom (Terminate for now).
///
/// Sorted A–Z by name by default; the top dropdown re-sorts or filters by role.
/// Reads live from EmployeeRegistry and rebuilds on add/remove. Same aesthetic as
/// the Hiring Board / Employee Info panels.
///
/// Uses its own UIDocument. Assign EmployeeRoster.uxml as the Source Asset and a
/// RoleIconLibrary in the inspector.
/// Implements IUIPanel for keybinding exclusivity via UIKeyBindingManager.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class EmployeeRosterUI : MonoBehaviour, IUIPanel
{
    public static EmployeeRosterUI Instance { get; private set; }

    [Header("Role icons")]
    [SerializeField] private RoleIconLibrary _roleIconLibrary;

    [Header("Behaviour")]
    [Tooltip("Toggle the roster with the 3 key in play mode.")]
    [SerializeField] private bool _enableHotkey = true;

    [Header("Termination Walk-Off")]
    [Tooltip("Angry-face emote shown over a fired employee's head. Assign the Kenney emote_faceAngry sprite, " +
             "or leave empty to load 'emote_faceAngry' from Resources/Emotes.")]
    [SerializeField] private Sprite _angryEmote;
    [Tooltip("Seconds the fired employee waves at the guard shack before leaving.")]
    [SerializeField] private float _waveSeconds = 3f;

    // ── UI refs ─────────────────────────────────────────────────────────────────
    private UIDocument     _doc;
    private VisualElement  _overlay;
    private VisualElement  _panel;
    private VisualElement  _list;
    private Button         _close;
    private Button         _scaleBtn;
    private Label          _summaryText;
    private DropdownField  _filter;
    private DraggableWindow _dragger;   // drag-by-title-bar + reset-on-X
    private ResizableWindow _resizeWindow;

    private EmployeeInfoUI _infoUI;     // cached target for shift-click → detail panel

    private bool _subscribed;

    // Sort/filter options (sorts first, then a "Role: X" entry per role)
    private const string SortNameAZ   = "Name (A-Z)";
    private const string SortMoraleLo = "Morale (Low first)";
    private const string SortMoraleHi = "Morale (High first)";
    private const string SortFatigue  = "Fatigue (High first)";
    private const string SortSkill    = "Level (High first)";
    private const string SortId       = "Employee ID";
    private const string RolePrefix   = "Role: ";

    private void Awake()
    {
        // First instance wins; the panel is DontDestroyOnLoad and outlives scene loads. See the fuller
        // note in HiringBoardUI.Awake — re-registration after a scene load is handled in Update.
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        // Register with UIKeyBindingManager for keybinding exclusivity (key 3)
        if (UIKeyBindingManager.Instance != null)
            UIKeyBindingManager.Instance.RegisterUI(3, this);
    }

    private void OnPortraitChanged(EmployeeRecord _) { if (IsOpen) RebuildList(); }

    private void OnEnable()
    {
        EmployeePhotoBooth.OnPortraitUpdated -= OnPortraitChanged;
        EmployeePhotoBooth.OnPortraitUpdated += OnPortraitChanged;
        _doc = GetComponent<UIDocument>();
        var root = _doc != null ? _doc.rootVisualElement : null;
        if (root == null) { Debug.LogError("[EmployeeRosterUI] No rootVisualElement."); return; }

        // Own document must draw above the HUD document (top bar + panels 5-9 built into it),
        // matching HiringBoardUI/ToolsWindowController. Without this the roster was left at its
        // stale scene-serialized sortingOrder, well below UILayers.Hud, so the top bar covered it.
        _doc.sortingOrder = UILayers.WindowAboveHud;

        _overlay = root.Q<VisualElement>("er-overlay");
        _list    = root.Q<VisualElement>("er-list");
        _close   = root.Q<Button>("er-close");
        _summaryText = root.Q<Label>("er-summary-text");
        _filter  = root.Q<DropdownField>("er-filter");

        // Red X → close AND reset position to the original spot next time.
        _close?.RegisterCallback<ClickEvent>(_ => { _dragger?.ResetToOriginal(); Close(); });

        // Drag the panel by its title bar (session-only position memory).
        _panel = root.Q<VisualElement>("er-panel");
        var titleBar = root.Q<VisualElement>(className: "er-title-bar");
        _dragger = new DraggableWindow(_panel, titleBar, _close);

        // Resize + close corner, restyled to match the shared house look (Hiring Board, Employee
        // List, Contracts, ...) instead of the smaller bespoke buttons this panel used to build.
        if (_panel != null)
        {
            _resizeWindow = new ResizableWindow(_panel, minW: 400f, minH: 300f, grip: 8f, titleInset: 56f);
            (_scaleBtn, _) = PanelTitleChrome.Adopt(_close, _resizeWindow, onClose: null);
        }

        if (_filter != null)
        {
            _filter.choices = BuildFilterChoices();
            _filter.index = 0;
            _filter.RegisterValueChangedCallback(_ => RebuildList());
        }

        TrySubscribe();
        Close();

        // Re-register with UIKeyBindingManager in case it was created after Awake
        if (UIKeyBindingManager.Instance != null)
            UIKeyBindingManager.Instance.RegisterUI(3, this);
    }

    private void OnDisable()
    {
        EmployeePhotoBooth.OnPortraitUpdated -= OnPortraitChanged;
        if (_subscribed && EmployeeRegistry.Instance != null)
        {
            EmployeeRegistry.Instance.OnEmployeeAdded   -= OnRegistryChanged;
            EmployeeRegistry.Instance.OnEmployeeRemoved -= OnRegistryChanged;
        }
        _subscribed = false;
    }

    private void Update()
    {
        if (!_enableHotkey || UIModalGuard.IsCapturing) return;
        if (KeyBindings.Pressed(GameAction.EmployeeRoster))
        {
            // Route through UIKeyBindingManager for exclusivity
            if (UIKeyBindingManager.Instance != null)
                UIKeyBindingManager.Instance.ToggleUI(3, this);
            else
                Toggle();  // Fallback if manager not available
        }
    }

    private void TrySubscribe()
    {
        if (_subscribed || EmployeeRegistry.Instance == null) return;
        EmployeeRegistry.Instance.OnEmployeeAdded   += OnRegistryChanged;
        EmployeeRegistry.Instance.OnEmployeeRemoved += OnRegistryChanged;
        _subscribed = true;
    }

    private void OnRegistryChanged(EmployeeIdentity _) => RebuildList();

    // ── Open / Close ──────────────────────────────────────────────────────────
    public void Open()
    {
        if (_overlay == null) return;
        TrySubscribe();
        _overlay.style.display = DisplayStyle.Flex;
        RebuildList();
        PlayEntrance();
        EnsureTicker();
    }

    public void Close()
    {
        if (_overlay == null) return;
        _overlay.style.display = DisplayStyle.None;
    }

    public void Toggle()
    {
        if (_overlay != null && _overlay.style.display == DisplayStyle.Flex) Close();
        else Open();
    }

    public bool IsOpen => _overlay != null && _overlay.style.display == DisplayStyle.Flex;

    // IUIPanel interface wrappers
    void IUIPanel.Show() => Open();
    void IUIPanel.Hide() => Close();

    // ── Filter choices ──────────────────────────────────────────────────────────
    private List<string> BuildFilterChoices()
    {
        var choices = new List<string>
        {
            SortNameAZ, SortMoraleLo, SortMoraleHi, SortFatigue, SortSkill, SortId,
        };
        foreach (EmployeeRole role in Enum.GetValues(typeof(EmployeeRole)))
            choices.Add(RolePrefix + role.DisplayName());
        return choices;
    }

    // ── List building ───────────────────────────────────────────────────────────
    private void RebuildList()
    {
        if (_list == null) return;
        _list.Clear();
        _live.Clear();

        var registry = EmployeeRegistry.Instance;
        if (registry == null)
        {
            _list.Add(MakeEmpty("Registry not available."));
            return;
        }

        // Collect valid employees.
        var people = new List<EmployeeIdentity>();
        // Only the warehouse crew on the property right now (2026-12-16): people show up when their car comes through the
        // truck gate and drop off when they go home. Everyone else is in Staff Files (key 4). Truck drivers never show.
        foreach (var e in registry.All)
            if (e != null && e.Record != null && e.Record.role != EmployeeRole.TruckDriver && ShiftDutyService.IsOnProperty(e)) people.Add(e);
        _shownSig = OnPropertySig();

        // Apply filter/sort from the dropdown.
        string sel = _filter != null ? _filter.value : SortNameAZ;
        ApplyFilterSort(people, sel);

        if (people.Count == 0)
        {
            _list.Add(MakeEmpty("Nobody on the property right now. Everyone on staff is under Staff > Staff files."));
        }
        else
        {
            // Hoisted out of BuildCard/GetCurrentActionText: a full-scene FindObjectsByType scan
            // once per list rebuild instead of once per employee card (was O(cards × MHE slots)).
            var mheSlots = FindObjectsByType<MHEOperatorSlot>();
            _mheSlots = mheSlots;
            foreach (var e in people)
                _list.Add(BuildCard(e, mheSlots));
        }

        UpdateSummaryText(people.Count, sel);
    }

    private void UpdateSummaryText(int count, string filterSelection)
    {
        if (_summaryText == null) return;

        string summaryLabel = "Total Employees";
        if (!string.IsNullOrEmpty(filterSelection))
        {
            if (filterSelection.StartsWith(RolePrefix))
            {
                string roleName = filterSelection.Substring(RolePrefix.Length);
                summaryLabel = $"Total {roleName}";
            }
            else
            {
                summaryLabel = filterSelection switch
                {
                    SortNameAZ => "Total Employees",
                    SortMoraleLo => "Total Employees",
                    SortMoraleHi => "Total Employees",
                    SortFatigue => "Total Employees",
                    SortSkill => "Total Employees",
                    SortId => "Total Employees",
                    _ => "Total Employees"
                };
            }
        }

        // Crew at a glance (2026-12-16): how many are working, tired, unhappy.
        int working = 0, tired = 0, unhappy = 0;
        foreach (var l in _live)
        {
            if (l.Working) working++;
            if (l.Id.Record.fatigue >= 75f) tired++;
            if (l.Id.Record.morale < 30f) unhappy++;
        }
        string head = summaryLabel == "Total Employees" ? $"{count} on the property" : $"{count} {summaryLabel.Substring(6)}";
        string text = $"{head}  ·  {working} working";
        if (tired > 0) text += $"  ·  <color=#FF8C7A>{tired} tired</color>";
        if (unhappy > 0) text += $"  ·  <color=#FFB45A>{unhappy} unhappy</color>";
        _summaryText.enableRichText = true;
        _summaryText.text = text;
    }

    private void ApplyFilterSort(List<EmployeeIdentity> people, string sel)
    {
        if (!string.IsNullOrEmpty(sel) && sel.StartsWith(RolePrefix))
        {
            string roleName = sel.Substring(RolePrefix.Length);
            people.RemoveAll(e => e.Record.role.DisplayName() != roleName);
            people.Sort((a, b) => string.Compare(a.Record.employeeName, b.Record.employeeName, StringComparison.OrdinalIgnoreCase));
            return;
        }

        switch (sel)
        {
            case SortMoraleLo: people.Sort((a, b) => a.Record.morale.CompareTo(b.Record.morale)); break;
            case SortMoraleHi: people.Sort((a, b) => b.Record.morale.CompareTo(a.Record.morale)); break;
            case SortFatigue:  people.Sort((a, b) => b.Record.fatigue.CompareTo(a.Record.fatigue)); break;
            case SortSkill:    people.Sort((a, b) => b.Record.skill.CompareTo(a.Record.skill)); break;
            case SortId:       people.Sort((a, b) => string.Compare(a.Record.employeeId, b.Record.employeeId, StringComparison.OrdinalIgnoreCase)); break;
            default:           people.Sort((a, b) => string.Compare(a.Record.employeeName, b.Record.employeeName, StringComparison.OrdinalIgnoreCase)); break;
        }
    }

    // ── Live bits of each card (status dot + text), refreshed every second while open ──
    private sealed class LiveCard
    {
        public EmployeeIdentity Id;
        public VisualElement Dot;
        public Label Status;
        public bool Working;
        public VisualElement Risk;   // its RISK row, kept live
    }
    private readonly List<LiveCard> _live = new List<LiveCard>();
    private MHEOperatorSlot[] _mheSlots = new MHEOperatorSlot[0];
    private IVisualElementScheduledItem _ticker, _pulse;

    private static readonly Color WorkingDot = new Color32(90, 225, 120, 255);
    private static readonly Color IdleDot    = new Color32(120, 140, 160, 255);

    private VisualElement BuildCard(EmployeeIdentity identity, MHEOperatorSlot[] mheSlots)
    {
        // A crew card, not a stat sheet (Mr Savage, 2026-12-16): job-colour stripe + portrait frame, job tag, a live status
        // dot, stat bars that fill on open, level / mood / pace chips, the HUD-styled Actions dropdown.
        var r = identity.Record;
        Color roleCol = RoleColors.For(r.role);

        var card = new VisualElement();
        card.AddToClassList("er-card");
        card.userData = identity;
        card.style.borderLeftColor = roleCol;
        card.RegisterCallback<PointerEnterEvent>(_ => Rim(card, roleCol));
        card.RegisterCallback<PointerLeaveEvent>(_ => Rim(card, new Color(1f, 1f, 1f, 0.07f)));

        // Shift-click a card → tidy the screen (close roster), open this employee's detail
        // panel, and highlight + focus them in the world. Plain clicks are untouched, so the
        // Actions dropdown etc. keep working normally.
        card.RegisterCallback<PointerDownEvent>(evt =>
        {
            if (!evt.shiftKey) return;
            OnCardShiftClick(identity);
            evt.StopPropagation();
        });

        // ── Top: portrait + who they are + what they're doing ─────────────────
        var top = new VisualElement();
        top.AddToClassList("er-top");

        var avatar = new VisualElement();
        avatar.AddToClassList("er-avatar");
        avatar.style.borderTopColor = avatar.style.borderBottomColor = avatar.style.borderLeftColor = avatar.style.borderRightColor = roleCol;
        var sprite = LoadAvatar(r);
        if (sprite != null) avatar.style.backgroundImage = new StyleBackground(sprite);
        var badge = RoleColors.Badge(r.role, 20f);   // guards wear a gold badge on the portrait corner (2026-12-17)
        if (badge != null)
        {
            badge.style.position = Position.Absolute;
            badge.style.right = -6; badge.style.bottom = -6;
            avatar.Add(badge);
            avatar.style.overflow = Overflow.Visible;
        }
        top.Add(avatar);

        var who = new VisualElement();
        who.AddToClassList("er-who");
        var name = new Label(r.employeeName);
        name.AddToClassList("er-name");
        who.Add(name);

        var rolePill = new VisualElement();
        rolePill.AddToClassList("er-role");
        rolePill.style.backgroundColor = new Color(roleCol.r, roleCol.g, roleCol.b, 0.22f);
        rolePill.style.borderTopColor = rolePill.style.borderBottomColor = rolePill.style.borderLeftColor = rolePill.style.borderRightColor = new Color(roleCol.r, roleCol.g, roleCol.b, 0.7f);
        var roleIcon = new VisualElement();
        roleIcon.AddToClassList("er-role-icon");
        if (_roleIconLibrary != null)
        {
            var icon = _roleIconLibrary.GetIcon(r.role);
            if (icon != null) roleIcon.style.backgroundImage = new StyleBackground(icon);
            else roleIcon.style.display = DisplayStyle.None;
        }
        rolePill.Add(roleIcon);
        var roleName = new Label(r.role.DisplayName());
        roleName.AddToClassList("er-role-name");
        roleName.style.color = RoleColors.Light(r.role);
        rolePill.Add(roleName);
        who.Add(rolePill);

        var id = new Label(r.employeeId);
        id.AddToClassList("er-id");
        who.Add(id);

        var statusRow = new VisualElement();
        statusRow.AddToClassList("er-status");
        var dot = new VisualElement();
        dot.AddToClassList("er-dot");
        var status = new Label();
        status.AddToClassList("er-status-text");
        statusRow.Add(dot);
        statusRow.Add(status);
        who.Add(statusRow);
        top.Add(who);
        card.Add(top);

        var live = new LiveCard { Id = identity, Dot = dot, Status = status };
        _live.Add(live);
        RefreshLive(live, mheSlots);

        // ── Stats ─────────────────────────────────────────────────────────────
        var stats = new VisualElement();
        stats.AddToClassList("er-stats");
        stats.Add(StatRow("Fatigue", r.fatigue, "er-fatigue", "er-fatigue-fill"));
        var risk = StatRow("Risk", r.accidentRisk, "er-risk", "er-risk-fill");
        RuntimeTooltip.Attach(risk, "Chance of an accident. Work fills it; breaks, a coffee, lying down or going home bring it down.");
        stats.Add(risk);
        live.Risk = risk;
        RefreshRisk(live);
        stats.Add(StatRow("Morale",  r.morale,  "er-morale",  "er-morale-fill"));
        var exp = StatRow("Exp", GrowthService.Progress(r) * 100f, "er-skill", "er-skill-fill");
        exp.Q<Label>(className: "er-stat-val").text = GrowthService.XpShort(r);
        stats.Add(exp);
        card.Add(stats);

        // ── Chips: level, mood, pace ──────────────────────────────────────────
        var chips = new VisualElement();
        chips.AddToClassList("er-chips");
        var lvl = new Label($"LVL {Mathf.Max(1, r.skillLevel)}");
        lvl.AddToClassList("er-chip");
        lvl.AddToClassList("er-chip-level");
        RuntimeTooltip.Attach(lvl, $"Hand work at {Mathf.RoundToInt(WorkPace.Skill(r) * 100f)}%. Every level makes picking, receiving and fork work a little faster, with fewer mistakes and accidents.");
        chips.Add(lvl);
        var skills = SkillTreeUI.OpenButton(r);
        skills.style.height = 24f; skills.style.marginTop = 0f; skills.style.marginRight = 6f; ReadableFont.Apply(skills, true, 13);
        chips.Add(skills);

        string mood; string moodClass;
        if (r.morale >= 75f)      { mood = "Happy";     moodClass = "er-chip-good"; }
        else if (r.morale >= 45f) { mood = "Okay";      moodClass = "er-chip-ok"; }
        else if (r.morale >= 25f) { mood = "Grumpy";    moodClass = "er-chip-warn"; }
        else                      { mood = "Miserable"; moodClass = "er-chip-bad"; }
        var moodChip = new Label(mood);
        moodChip.AddToClassList("er-chip");
        moodChip.AddToClassList(moodClass);
        chips.Add(moodChip);

        if (r.role.Normalize() == EmployeeRole.Security)
        {
            var style = GuardPatrolRules.Style(r);
            var styleChip = new Label(GuardPatrolRules.Name(style));
            styleChip.AddToClassList("er-chip");
            RuntimeTooltip.Attach(styleChip, GuardPatrolRules.Tip(style));
            chips.Add(styleChip);
        }
        string care = AccidentService.CareTag(r);
        if (care != null)
        {
            var careChip = new Label(care);
            careChip.AddToClassList("er-chip");
            careChip.AddToClassList(care == "Careless" ? "er-chip-warn" : "er-chip-good");
            RuntimeTooltip.Attach(careChip, care == "Careless" ? AccidentRules.CarelessTip : AccidentRules.CarefulTip);
            chips.Add(careChip);
        }

        if (r.fatigue >= 75f)
        {
            var tired = new Label("Exhausted");
            tired.AddToClassList("er-chip");
            tired.AddToClassList("er-chip-bad");
            chips.Add(tired);
        }

        float pace = WorkPace.For(r);
        var paceChip = new Label($"Pace {Mathf.RoundToInt(pace * 100f)}%");
        paceChip.AddToClassList("er-chip");
        paceChip.AddToClassList(pace < 0.95f ? "er-chip-warn" : pace > 1.02f ? "er-chip-good" : "er-chip-ok");
        string why = WorkPace.Describe(r);
        if (!string.IsNullOrEmpty(why)) RuntimeTooltip.Attach(paceChip, why);
        chips.Add(paceChip);
        card.Add(chips);

        // ── Actions dropdown ──────────────────────────────────────────────────
        var actions = new DropdownField();
        actions.AddToClassList("er-actions");

        // Build action choices (Patrol, role-specific assignment, Ask OT, Send Home, Terminate)
        var choices = new List<string> { "Actions...", "Patrol" };
        var roleAssignment = r.role.RoleSpecificAssignment();
        if (roleAssignment.HasValue)
            choices.Add(roleAssignment.Value.DisplayName());
        choices.Add(AccidentService.ActionCoffee);
        choices.Add(AccidentService.ActionLieDown);
        choices.Add("Ask to Work OT");
        choices.Add("Send Home");
        choices.Add(JobTalkService.ActionRaise);
        if (SurveyService.FollowUpLeft > 0) choices.Add(SurveyService.ActionTalk);
        SupervisorTalks.AddActions(identity, choices);
        choices.Add("Terminate");

        actions.choices = choices;
        actions.index = 0;
        actions.RegisterValueChangedCallback(evt =>
        {
            OnRosterActionSelected(evt.newValue, identity);
            actions.SetValueWithoutNotify("Actions...");
        });
        HudDropdownStyle.Apply(actions);
        card.Add(actions);

        return card;
    }

    private static void Rim(VisualElement e, Color c)
    {
        e.style.borderTopColor = e.style.borderBottomColor = e.style.borderRightColor = c;
    }

    private static void RefreshLive(LiveCard l, MHEOperatorSlot[] slots)
    {
        if (l?.Id == null || l.Id.Record == null) return;
        string text = GetCurrentActionText(l.Id.Record, slots ?? new MHEOperatorSlot[0]);
        string away = BreakService.Describe(l.Id) ?? ShiftDutyService.Describe(l.Id) ?? CrewStage.Describe(l.Id) ?? HrService.Describe(l.Id);
        if (away != null) text = away;
        l.Working = away == null && text != "Patrolling";
        l.Status.text = text;
        l.Status.style.color = l.Working ? (Color)new Color32(190, 240, 200, 255) : (Color)new Color32(150, 170, 190, 255);
        l.Dot.style.backgroundColor = l.Working ? WorkingDot : IdleDot;
        if (!l.Working) l.Dot.style.opacity = 1f;
        RefreshRisk(l);
    }

    private static void RefreshRisk(LiveCard l)
    {
        if (l.Risk == null) return;
        float risk = l.Id.Record.accidentRisk;
        var c = AccidentService.RiskColor(risk);
        var fill = l.Risk.Q(className: "er-bar-fill");
        fill.userData = risk;
        fill.style.width = Length.Percent(risk);
        fill.style.backgroundColor = c;
        l.Risk.Q<Label>(className: "er-stat-name").style.color = c;
        var v = l.Risk.Q<Label>(className: "er-stat-val");
        v.text = $"{Mathf.RoundToInt(risk)}%";
        v.style.color = c;
    }

    /// <summary>While the roster is open: statuses refresh every second, working dots pulse.</summary>
    private string _shownSig = "";

    /// <summary>Who is on the property now, as one string, so the ticker can tell when it changed.</summary>
    private static string OnPropertySig()
    {
        var registry = EmployeeRegistry.Instance;
        if (registry == null) return "";
        var sb = new System.Text.StringBuilder();
        foreach (var e in registry.All)
            if (e != null && e.Record != null && e.Record.role != EmployeeRole.TruckDriver && ShiftDutyService.IsOnProperty(e))
                sb.Append(e.Record.employeeGuid).Append('|');
        return sb.ToString();
    }

    private void EnsureTicker()
    {
        if (_list == null) return;
        if (_ticker == null)
            _ticker = _list.schedule.Execute(() =>
            {
                if (!IsOpen) return;
                // someone came through the gate or went home: rebuild (no entrance animation)
                if (OnPropertySig() != _shownSig) { RebuildList(); return; }
                foreach (var l in _live) RefreshLive(l, _mheSlots);
                UpdateSummaryText(_live.Count, _filter != null ? _filter.value : SortNameAZ);
            }).Every(1000);
        if (_pulse == null)
            _pulse = _list.schedule.Execute(() =>
            {
                if (!IsOpen) return;
                float a = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.realtimeSinceStartup * 4f));
                foreach (var l in _live) if (l.Working) l.Dot.style.opacity = a;
            }).Every(50);
    }

    /// <summary>On opening: cards slide in one after another, then their bars fill.</summary>
    private void PlayEntrance()
    {
        if (_list == null) return;
        int i = 0;
        foreach (var child in _list.Children())
        {
            if (!child.ClassListContains("er-card")) continue;
            var card = child;
            int delay = Mathf.Min(i++, 10) * 55;
            card.style.opacity = 0f;
            card.style.translate = new Translate(-24f, 0f, 0f);
            card.schedule.Execute(() =>
            {
                card.experimental.animation.Start(0f, 1f, 280, (e, t) =>
                {
                    float k = 1f - (1f - t) * (1f - t) * (1f - t);
                    e.style.opacity = k;
                    e.style.translate = new Translate((1f - k) * -24f, 0f, 0f);
                }).OnCompleted(() => { card.style.opacity = StyleKeyword.Null; card.style.translate = StyleKeyword.Null; });
                card.Query(className: "er-bar-fill").ForEach(fill =>
                {
                    if (!(fill.userData is float target)) return;
                    fill.style.width = Length.Percent(0f);
                    fill.experimental.animation.Start(0f, 1f, 650, (f, t) =>
                    {
                        float k = 1f - (1f - t) * (1f - t) * (1f - t);
                        f.style.width = Length.Percent(target * k);
                    });
                });
            }).ExecuteLater(delay);
        }
    }

    private VisualElement StatRow(string label, float value, string colorClass, string fillClass)
    {
        float pct = Mathf.Clamp(value, 0f, 100f);

        var row = new VisualElement();
        row.AddToClassList("er-stat-row");

        var nameLbl = new Label(label);
        nameLbl.AddToClassList("er-stat-name");
        nameLbl.AddToClassList(colorClass);

        var valLbl = new Label($"{Mathf.RoundToInt(pct)}%");
        valLbl.AddToClassList("er-stat-val");
        valLbl.AddToClassList(colorClass);

        var bg = new VisualElement();
        bg.AddToClassList("er-bar-bg");
        var fill = new VisualElement();
        fill.AddToClassList("er-bar-fill");
        fill.AddToClassList(fillClass);
        fill.style.width = Length.Percent(pct);
        fill.userData = pct;   // PlayEntrance fills the bar up to this
        bg.Add(fill);

        // A worrying number glows: fatigue high or morale / safety low.
        bool alarm = (fillClass == "er-fatigue-fill" && pct >= 80f) || (fillClass == "er-morale-fill" && pct < 25f);
        if (alarm) valLbl.AddToClassList("er-stat-alarm");

        row.Add(nameLbl);
        row.Add(bg);
        row.Add(valLbl);
        return row;
    }

    // ── Actions ───────────────────────────────────────────────────────────────
    private void OnRosterActionSelected(string action, EmployeeIdentity identity)
    {
        if (identity == null || identity.Record == null) return;

        if (action == "Terminate")
        {
            TerminateEmployee(identity);
            return;
        }

        if (action == "Patrol")
        {
            EmployeeAssignmentService.Assign(identity, EmployeeAssignment.Patrol);
            return;
        }

        if (AccidentService.TryAction(action, identity) || JobTalkService.TryAction(action, identity) || SurveyService.TryAction(action, identity) || SupervisorTalks.TryAction(action, identity)) return;

        if (action == "Ask to Work OT")
        {
            EmployeeOvertimeService.AskToWorkOvertime(identity);
            return;
        }

        if (action == "Send Home")
        {
            EmployeeOvertimeService.SendHome(identity);
            return;
        }

        // Check for role-specific assignment
        var roleAssignment = identity.Record.role.RoleSpecificAssignment();
        if (roleAssignment.HasValue && action == roleAssignment.Value.DisplayName())
        {
            EmployeeAssignmentService.Assign(identity, roleAssignment.Value);
            return;
        }
    }

    private void TerminateEmployee(EmployeeIdentity identity)
    {
        if (identity == null || identity.Record == null) return;

        // Full termination (HR status, archive, unregister, walk-off) lives in one shared
        // service so the roster, info card, and list panel all behave identically.
        EmployeeTerminationService.Terminate(identity, _angryEmote, _waveSeconds);

        RebuildList();
    }

    // ── Shift-click → detail + highlight ─────────────────────────────────────────
    private void OnCardShiftClick(EmployeeIdentity identity)
    {
        if (identity == null || identity.Record == null) return;

        // Close the roster to clean up the screen, then show this employee's detail panel.
        Close();

        if (_infoUI == null) _infoUI = FindAnyObjectByType<EmployeeInfoUI>();
        _infoUI?.Show(identity.Record);
        AudioManager.Play("UIClick");

        // Outline them in the world and make them the camera focal point.
        EmployeeHighlighter.Instance.FocusAndHighlight(identity);
    }

    // ── Helpers ─────────────────────────────────────────────────────────────────
    private static VisualElement MakeEmpty(string msg)
    {
        var lbl = new Label(msg);
        lbl.AddToClassList("er-empty");
        return lbl;
    }

    private static string GetCurrentActionText(EmployeeRecord record, MHEOperatorSlot[] mheSlots)
    {
        if (record == null) return "—";

        // Check if employee is currently operating a vehicle
        foreach (var slot in mheSlots)
        {
            if (slot.CurrentOperator != null && slot.CurrentOperator.Record.employeeId == record.employeeId)
            {
                // Get the vehicle type from the slot's data
                var placedObj = slot.GetComponent<PlacedObject>();
                if (placedObj != null && placedObj.data != null)
                {
                    return $"Operating {placedObj.data.name}";
                }
                return "Operating Vehicle";
            }
        }

        // Check if employee has an active work task
        if (ServiceLocator.TryGet<WorkQueueSystem>(out var workQueue) && workQueue != null)
        {
            var tasks = workQueue.Tasks;
            foreach (var task in tasks)
            {
                if (task.Status == WorkTaskStatus.Assigned && task.RequiredRole == record.role)
                {
                    // This is a simple check - in a real system you'd track which specific employee is assigned
                    return task.Type switch
                    {
                        WorkTaskType.Receive => "Receiving",
                        WorkTaskType.Putaway => "Putting Away",
                        WorkTaskType.Replenish => "Replenishing",
                        WorkTaskType.OrderSelect => "Selecting Order",
                        WorkTaskType.PalletPick => "Pallet Picking",
                        WorkTaskType.Load => "Loading",
                        _ => task.Type.ToString()
                    };
                }
            }
        }

        // Show their assignment if they don't have an active task.
        // Vehicle assignments (DriveReach, DriveDockstalker) only show when actively operating.
        // Until then, show as "Patrolling" instead.
        return record.currentAssignment switch
        {
            EmployeeAssignment.Patrol => "Patrolling",
            EmployeeAssignment.DriveReach => "Patrolling",      // Will show "Operating Reach Truck" if actually in one
            EmployeeAssignment.DriveDockstalker => "Patrolling", // Will show "Operating Dockstalker" if actually in one
            EmployeeAssignment.OrderSelection => "Order Selection",
            EmployeeAssignment.ReceiveInbound => "Receive Inbound",
            EmployeeAssignment.GuardShack => "Working the guard shack",
            _ => "Patrolling"
        };
    }

    private static Sprite LoadAvatar(EmployeeRecord record)
    {
        var resolved = EmployeePhotoBooth.ResolveDisplaySprite(record);
        if (resolved != null) return resolved;

        string avatarResourceKey = record?.avatarResourceKey;
        if (string.IsNullOrEmpty(avatarResourceKey)) return null;
        string fullKey = $"EmployeeAssets/{avatarResourceKey}";
        var sprite = Resources.Load<Sprite>(fullKey);
        if (sprite == null)
        {
            var tex = Resources.Load<Texture2D>(fullKey);
            if (tex != null)
                sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }
        return sprite;
    }
}
