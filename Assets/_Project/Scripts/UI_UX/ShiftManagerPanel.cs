using System;
using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using UnityEngine;
using UnityEngine.UIElements;
using K = StaffUIKit;

/// <summary>
/// The Shift Manager (key 5), rebuilt 2026-12-10 as a schedule grid (Tad: "make it pretty, intuitive, friendly, not janky").
///
/// SCHEDULE tab: pick a day (SUN..SAT) at the top; every floor worker is a row, grouped by role and then by seniority
/// (longest-serving first), with a 24-hour timeline beside them (night hours, 17:00-05:00, tinted). A shift is a block:
/// click an empty stretch of a row to place one, drag it to move it (30-minute steps), right-click it or press its x to
/// give that day off. Each person is an 8 h or 10 h employee (8.5 / 10.5 h on the clock with a 30-minute lunch in the
/// middle). FILL WEEK FROM SUNDAY repeats each person's Sunday start over their working days (5 for 8 h, 4 for 10 h).
/// Blocks outside a person's preferred day/night carry their morale cost; the footer lists every warning (start times
/// moving by more than 2 h, under 40 h) and what CONFIRM will cost in morale. Confirmed changes take effect after 48 h
/// notice; a person's very first schedule starts at once.
///
/// COVERAGE tab: how many people are on the clock each hour of the chosen day, by role, plus each person's week.
///
/// Edits are a draft until CONFIRM. Rules and numbers: Docs/Shifts_Morale_Traits_Design.md, ShiftDutyService, ShiftPlan.
/// </summary>
public class ShiftManagerPanel : IUIPanel
{
    private const float LabelColWidth = 300f;
    private const float RowHeight = 46f;
    private const float HeaderHeight = 34f;
    private const int Snap = 30;
    public const int NoticeMinutes = 48 * 60;
    public const float VarianceLimitMinutes = 120f;
    public const float VarianceMorale = 1f;
    public const float Under40Morale = 3f;

    // Job and colour together: two separate lists went out of step when a job was added, and the COVERAGE tab crashed (2026-12-27).
    private static readonly (EmployeeRole role, Color color)[] Jobs =
    {
        (EmployeeRole.OrderSelector, new Color(0.30f, 0.62f, 0.85f)),
        (EmployeeRole.Receiver, new Color(0.90f, 0.62f, 0.30f)),
        (EmployeeRole.ReachTruckOperator, new Color(0.48f, 0.80f, 0.50f)),
        (EmployeeRole.DockStockerOperator, new Color(0.75f, 0.52f, 0.86f)),
        (EmployeeRole.Buyer, new Color(0.93f, 0.45f, 0.70f)),
        (EmployeeRole.HR, new Color(0.95f, 0.82f, 0.35f)),
        (EmployeeRole.Supervisor, new Color(0.40f, 0.82f, 0.80f)),
        (EmployeeRole.Sanitation, new Color(0.62f, 0.78f, 0.42f)),
        (EmployeeRole.Mechanic, new Color(0.80f, 0.36f, 0.28f)),
        (EmployeeRole.RefrigerationTech, new Color(0.80f, 0.91f, 0.97f)),
    };
    private static readonly EmployeeRole[] RoleOrder = Array.ConvertAll(Jobs, j => j.role);
    private static readonly Color[] RoleColors = Array.ConvertAll(Jobs, j => j.color);

    private class Draft
    {
        public EmployeeIdentity who;
        public EmployeeRecord r;
        public ShiftPlan original;   // what will be in force once any pending change lands
        public ShiftPlan plan;       // the edit
        public bool wasScheduled;
        public VisualElement timeline;
        public Label hoursLabel, lengthChip, nameLabel;
        public bool Changed => !plan.SameAs(original) || (plan.HasAny && plan.tenHour != original.tenHour);
    }

    private enum Tab { Schedule, Coverage }

    private readonly ITimeService _timeService;
    private readonly VisualElement _overlay;
    private VisualElement _modal, _body, _dayBar, _tabBar, _footer;
    private ResizableWindow _resizeWindow;
    private readonly List<Draft> _drafts = new();
    private Tab _tab = Tab.Schedule;
    private int _day;            // selected day of the week, 0 = Sun
    private bool _visible;
    private IVisualElementScheduledItem _ticker;

    // drag state
    private Draft _dragDraft;
    private VisualElement _dragBlock;
    private int _dragGrabOffset, _dragStart;
    private bool _dragMoved;

    public ShiftManagerPanel(VisualElement root, ITimeService timeService)
    {
        _timeService = timeService;
        _overlay = BuildShell();
        root.Add(_overlay);
        Hide();
    }

    // ── IUIPanel / outside API ──────────────────────────────────────────────────────────────────────────

    public bool IsVisible => _visible;
    public bool IsOpen => _visible;
    public bool HasUnsavedChanges => _drafts.Any(d => d.Changed);

    public void Toggle() { if (_visible) TryClose(); else Show(); }

    public void Show()
    {
        _visible = true;
        _overlay.style.display = DisplayStyle.Flex;
        _overlay.pickingMode = PickingMode.Position;
        _day = GameWeek.DayOfWeek(GameWeek.Today);
        LoadDrafts();
        Rebuild();
        _ticker ??= _overlay.schedule.Execute(Tick).Every(1000);
        _ticker.Resume();
    }

    public void Hide()
    {
        _visible = false;
        _overlay.style.display = DisplayStyle.None;
        _overlay.pickingMode = PickingMode.Ignore;
        _ticker?.Pause();
        _drafts.Clear();
    }

    public void Dispose() { if (_overlay.parent != null) _overlay.RemoveFromHierarchy(); }

    /// <summary>Tab / the key: an untouched schedule just closes; unconfirmed edits ask first.</summary>
    public void TryClose() => RequestClose(null);

    /// <summary>Opens the panel right after new people were hired: says some of them have no schedule yet (2026-12-15).</summary>
    public void ShowForNewHires()
    {
        if (!_visible) Show();
        ConfirmationModal.ShowNotice("Some employees don't have schedules. Please set up their schedule.");
    }

    public void RequestClose(Action onClosed)
    {
        if (!HasUnsavedChanges) { LeaveUnlessUnscheduled(onClosed); return; }
        // One discard prompt at a time: a second close request while ours is still up (a double-fired X, Tab, a
        // panel hotkey) must not stack or replace it, and the flag clears the moment it is answered.
        if (_discardPromptOpen && ConfirmationModal.IsOpen) return;
        _discardPromptOpen = true;
        // Mr Savage, 2026-12-19: Yes confirms the changes and leaves, No goes back to the schedule to finish them
        // (throwing changes away is the DISCARD button).
        ConfirmationModal.Show("You haven't confirmed these changes yet. Should we confirm them now?",
            () => { _discardPromptOpen = false; Confirm(); LeaveUnlessUnscheduled(onClosed); },
            () => { _discardPromptOpen = false; });
    }

    private bool _discardPromptOpen;
    private bool _leavePromptOpen;

    /// <summary>Closes, but first asks once if anyone on the crew still has no schedule in force (a simple yes / no).</summary>
    private void LeaveUnlessUnscheduled(Action onClosed)
    {
        bool anyMissing = false;
        if (EmployeeRegistry.Instance != null)
            foreach (var e in EmployeeRegistry.Instance.All)
                if (IsScheduleable(e) && !ShiftClock.IsScheduled(e.Record)) { anyMissing = true; break; }
        if (!anyMissing) { Hide(); onClosed?.Invoke(); return; }
        if (_leavePromptOpen && ConfirmationModal.IsOpen) return;
        _leavePromptOpen = true;
        ConfirmationModal.Show("Not all employees have a schedule. Are you sure you want to leave?",
            () => { _leavePromptOpen = false; Hide(); onClosed?.Invoke(); },
            () => { _leavePromptOpen = false; });
    }

    // Shifts cannot start in the past (2026-12-15): on today's row the earliest start is the first snap step after the now line.
    private static int EarliestStart(int dayOfWeek)
    {
        var c = GameWeek.Service();
        if (c == null || dayOfWeek != GameWeek.DayOfWeek(GameWeek.Today)) return 0;
        int now = c.Hour * 60 + c.Minute;
        return Mathf.Min((now / Snap + 1) * Snap, 1440 - Snap);
    }

    // ── data ──────────────────────────────────────────────────────────────────────────────────────────────

    private void LoadDrafts()
    {
        _drafts.Clear();
        if (EmployeeRegistry.Instance == null) return;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (!IsScheduleable(e)) continue;
            var r = e.Record;
            EmployeeTraits.EnsureRolled(r);
            var orig = (r.pendingEffectiveDay >= 0 ? r.pendingShiftPlan : r.shiftPlan) ?? new ShiftPlan();
            _drafts.Add(new Draft { who = e, r = r, original = orig.Clone(), plan = orig.Clone(), wasScheduled = ShiftClock.IsScheduled(r) });
        }
        _drafts.Sort((a, b) =>
        {
            int ra = RoleIndex(a.r.role), rb = RoleIndex(b.r.role);
            if (ra != rb) return ra.CompareTo(rb);
            int s = a.r.hireGameDay.CompareTo(b.r.hireGameDay);
            if (s != 0) return s;
            s = string.CompareOrdinal(a.r.hireDateIso ?? "", b.r.hireDateIso ?? "");
            return s != 0 ? s : string.CompareOrdinal(a.r.employeeName ?? "", b.r.employeeName ?? "");
        });
    }

    /// <summary>Floor crew the Shift Manager schedules (and who get a default shift when hired).</summary>
    public static bool IsScheduleable(EmployeeIdentity e)
    {
        if (e == null || e.Record == null || e.SystemManaged || e.Record.status != EmploymentStatus.Active) return false;
        if (!e.name.StartsWith("Employee_")) return false;
        return RoleIndex(e.Record.role) < RoleOrder.Length;
    }

    private static int RoleIndex(EmployeeRole role)
    {
        int i = Array.IndexOf(RoleOrder, role.Normalize());
        return i < 0 ? RoleOrder.Length : i;
    }

    private static string RoleTitle(EmployeeRole role) => role.Normalize() switch
    {
        EmployeeRole.OrderSelector => "ORDER SELECTORS",
        EmployeeRole.Receiver => "RECEIVERS",
        EmployeeRole.ReachTruckOperator => "REACH TRUCK DRIVERS",
        EmployeeRole.DockStockerOperator => "DOCK STOCKER DRIVERS",
        EmployeeRole.Buyer => "BUYERS",
        EmployeeRole.HR => "HUMAN RESOURCES",
        EmployeeRole.Supervisor => "SUPERVISORS",
        EmployeeRole.Mechanic => "MECHANICS",
        EmployeeRole.RefrigerationTech => "REFRIGERATION",
        _ => role.DisplayName().ToUpperInvariant(),
    };

    /// <summary>The game day a change confirmed now takes effect: the first day starting 48 h or more from now.</summary>
    public static int EffectiveDayFromNow()
    {
        long at = GameWeek.NowMinute + NoticeMinutes;
        return (int)((at + 1439) / 1440) + 1;
    }

    /// <summary>Morale the SHAPE of a week costs at confirm: start times moving more than 2 h, under 40 h.</summary>
    private static float ShapeCost(EmployeeRecord r, ShiftPlan p)
    {
        if (p == null || !p.HasAny) return 0f;
        float c = 0f;
        if (p.StartSpreadMinutes > VarianceLimitMinutes) c += VarianceMorale * EmployeeTraits.HabitFactor(r);
        if (p.WeeklyPaidHours < 40f) c += Under40Morale;
        return c;
    }

    /// <summary>Morale the plan's off-preference shifts cost over a week (charged as they are worked).</summary>
    private static float WeeklyPreferenceCost(EmployeeRecord r, ShiftPlan p)
    {
        float c = 0f;
        for (int d = 0; d < 7; d++) c += ShiftDutyService.OffPreferenceCost(r, p.StartOn(d));
        return c;
    }

    // Before the game's first Play nobody has worked a shift yet: setting up the crew costs no morale and needs no notice.
    private static float ConfirmCost(Draft d) =>
        ShiftDutyService.BeforeGameStart ? 0f : d.Changed ? Mathf.Max(0f, ShapeCost(d.r, d.plan) - (d.wasScheduled ? ShapeCost(d.r, d.original) : 0f)) : 0f;

    // ── shell ─────────────────────────────────────────────────────────────────────────────────────────────

    private VisualElement BuildShell()
    {
        var overlay = new VisualElement { name = "shift-mgr-overlay" };
        overlay.style.position = Position.Absolute;
        overlay.style.left = 0; overlay.style.top = 0; overlay.style.right = 0;
        overlay.style.bottom = BuildMenuUI.BottomHudReservedHeight;
        overlay.style.backgroundColor = new Color(0f, 0f, 0f, 0.55f);

        _modal = new VisualElement { name = "shift-mgr-modal" };
        _modal.style.position = Position.Absolute;
        _modal.style.left = 60; _modal.style.top = 40;
        _modal.style.width = 1560; _modal.style.height = 860;
        _modal.style.backgroundColor = K.Bg;
        K.Box(_modal, K.Border, 3, 16);
        K.Pad(_modal, 14, 18);
        _modal.style.flexDirection = FlexDirection.Column;
        overlay.Add(_modal);

        // Title bar: title, tabs, then the house resize / close corner.
        var titleBar = new VisualElement();
        titleBar.style.flexDirection = FlexDirection.Row;
        titleBar.style.alignItems = Align.Center;
        titleBar.style.flexShrink = 0;
        titleBar.style.marginBottom = 10;
        var title = K.Text("SHIFT MANAGER", 30, K.Title, true);
        title.style.marginRight = 24;
        titleBar.Add(title);
        _tabBar = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1 } };
        titleBar.Add(_tabBar);
        _modal.Add(titleBar);

        _resizeWindow = new ResizableWindow(_modal, minW: 1000f, minH: 520f, grip: 8f, titleInset: 56f);
        var (_, closeButton) = PanelTitleChrome.Attach(titleBar, _resizeWindow, () => RequestClose(null));
        new DraggableWindow(_modal, titleBar, closeButton, _tabBar);

        _dayBar = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 0, marginBottom = 8 } };
        _modal.Add(_dayBar);

        _body = new VisualElement { style = { flexGrow = 1, flexShrink = 1, flexDirection = FlexDirection.Column, minHeight = 0 } };
        _modal.Add(_body);

        _footer = new VisualElement { style = { flexShrink = 0, flexDirection = FlexDirection.Row, alignItems = Align.FlexEnd, marginTop = 10 } };
        _modal.Add(_footer);
        return overlay;
    }

    private void Rebuild()
    {
        BuildTabs();
        BuildDayBar();
        _body.Clear();
        if (_tab == Tab.Schedule) BuildSchedule();
        else BuildCoverage();
        BuildFooter();
    }

    private void BuildTabs()
    {
        _tabBar.Clear();
        foreach (var t in new[] { Tab.Schedule, Tab.Coverage })
        {
            var tab = t;
            bool on = _tab == tab;
            var b = K.WithFont(new Button(() => { _tab = tab; AudioManager.Play("UIClick"); Rebuild(); }) { text = tab == Tab.Schedule ? "SCHEDULE" : "COVERAGE" }, 16, true);
            b.style.height = 40;
            b.style.paddingLeft = b.style.paddingRight = 20;
            b.style.marginRight = 6;
            b.style.backgroundColor = on ? K.Orange : K.Card;
            b.style.color = on ? K.OrangeText : K.Subtle;
            K.Box(b, on ? K.OrangeEdge : K.BlueEdge, 2, 8);
            _tabBar.Add(b);
        }
    }

    private void BuildDayBar()
    {
        _dayBar.Clear();
        int today = GameWeek.Today;
        int todayDow = GameWeek.DayOfWeek(today);
        for (int d = 0; d < 7; d++)
        {
            int dow = d;
            int dayNumber = today + ((dow - todayDow + 7) % 7);
            bool on = dow == _day;
            var pill = new Button(() => { _day = dow; AudioManager.Play("SchedulerDayChange"); Rebuild(); }) { text = "" };
            pill.style.width = 92; pill.style.height = 52;
            pill.style.marginRight = 6; pill.style.marginLeft = 0;
            pill.style.flexDirection = FlexDirection.Column;
            pill.style.alignItems = Align.Center; pill.style.justifyContent = Justify.Center;
            pill.style.backgroundColor = on ? K.Orange : K.Card;
            K.Box(pill, on ? K.OrangeEdge : dow == todayDow ? K.Warn : K.BlueEdge, 2, 9);
            var n = K.Text(GameWeek.Short[dow], 17, on ? K.OrangeText : K.Title, true); n.pickingMode = PickingMode.Ignore;
            var s = K.Text(dow == todayDow ? $"today" : $"Day {dayNumber}", 12, on ? K.OrangeText : dow == todayDow ? K.Warn : K.Subtle);
            s.pickingMode = PickingMode.Ignore;
            pill.Add(n); pill.Add(s);
            _dayBar.Add(pill);
        }

        _dayBar.Add(K.Spacer(grow: true));
        bool skipOn = NightSkipService.Enabled;
        var skip = K.Ghost(skipOn ? "SKIP NIGHTS: ON" : "SKIP NIGHTS: OFF", () => { NightSkipService.Enabled = !NightSkipService.Enabled; AudioManager.Play("UIClick"); BuildDayBar(); });
        skip.style.color = skipOn ? K.Good : K.Subtle;
        skip.style.marginRight = 8;
        RuntimeTooltip.Attach(skip, "When the whole crew has gone home and the next shift is 2 hours or more away, the screen fades out and the clock spins ahead to 30 minutes before the next shift. The warehouse keeps running underneath (wages, trucks, deadlines). Keep a night crew and it never happens.");
        _dayBar.Add(skip);
        if (_tab == Tab.Schedule)
        {
            var fill = K.Ghost("FILL WEEK FROM SUNDAY", FillWeekFromSunday);
            RuntimeTooltip.Attach(fill, "Repeats each person's Sunday start time over their working days (5 days for 8 h people, 4 for 10 h), the rest off. Anyone off on Sunday uses their first shift of the week.");
            _dayBar.Add(fill);
        }
    }

    // ── SCHEDULE tab ─────────────────────────────────────────────────────────────────────────────────────

    private void BuildSchedule()
    {
        int eff = EffectiveDayFromNow();
        var notice = K.Text($"Changes you confirm now take effect on {GameWeek.Label(eff)}: 48 hours' notice. Someone's very first schedule starts right away.", 13, K.Subtle);
        notice.style.marginBottom = 6;
        _body.Add(notice);

        int unscheduled = _drafts.Count(d => !d.plan.HasAny);
        if (unscheduled > 0)
        {
            var banner = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 0, marginBottom = 8 } };
            banner.style.backgroundColor = new Color(0.33f, 0.26f, 0.08f, 1f);
            K.Box(banner, K.Warn, 1, 8);
            K.Pad(banner, 6, 12);
            var t = K.Text($"{unscheduled} {(unscheduled == 1 ? "person has" : "people have")} no schedule: they work around the clock and nobody sends them home. Give them shifts, or let the game suggest some.", 14, K.Warn, true);
            t.style.flexGrow = 1; t.style.flexShrink = 1; t.style.whiteSpace = WhiteSpace.Normal;
            banner.Add(t);
            var auto = K.Primary("SUGGEST SHIFTS", AutoSchedule, 14);
            auto.style.height = 32;
            RuntimeTooltip.Attach(auto, "Fills in a week for everyone without one: their preferred day or night start, 5 days for 8 h people (4 for 10 h), days off staggered so every day is covered. Nothing changes until you CONFIRM.");
            banner.Add(auto);
            _body.Add(banner);
        }

        if (_drafts.Count == 0)
        {
            var none = K.Text("No floor crew yet. Hire selectors, receivers and drivers on the Hiring Board (Staff > Hiring).", 16, K.Subtle);
            none.style.marginTop = 30; none.style.unityTextAlign = TextAnchor.MiddleCenter;
            _body.Add(none);
            return;
        }

        // Hour header, lined up with the timelines below.
        var header = new VisualElement { style = { flexDirection = FlexDirection.Row, height = HeaderHeight, flexShrink = 0 } };
        var teamHead = K.Text("TEAM", 13, K.Subtle, true);
        teamHead.style.width = LabelColWidth; teamHead.style.flexShrink = 0;
        teamHead.style.unityTextAlign = TextAnchor.MiddleLeft; teamHead.style.paddingLeft = 10;
        header.Add(teamHead);
        var hours = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row, backgroundColor = K.Card } };
        K.Box(hours, K.BlueEdge, 1, 6);
        for (int h = 0; h < 24; h++)
        {
            bool night = h >= 17 || h < 5;
            var c = new VisualElement { style = { flexGrow = 1, flexBasis = 0, justifyContent = Justify.Center } };
            if (night) c.style.backgroundColor = new Color(K.Night.r, K.Night.g, K.Night.b, 0.28f);
            if (h > 0) { c.style.borderLeftWidth = 1; c.style.borderLeftColor = new Color(K.BlueEdge.r, K.BlueEdge.g, K.BlueEdge.b, 0.7f); }
            var l = K.Text($"{h:00}", 12, night ? K.NightText : K.Title, true);
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Add(l);
            hours.Add(c);
        }
        header.Add(hours);
        header.Add(K.Spacer(w: 12));   // the scroll bar's width
        _body.Add(header);

        var legend = new VisualElement { style = { flexDirection = FlexDirection.Row, flexShrink = 0, marginTop = 4, marginBottom = 4, marginLeft = LabelColWidth } };
        legend.Add(LegendSwatch(K.Day, "Day shift"));
        legend.Add(LegendSwatch(K.Night, "Night shift (starts 17:00 - 05:00)"));
        legend.Add(LegendSwatch(K.Warn, "Edited, not confirmed"));
        var how = K.Text("Click a row to add a shift  ·  drag to move  ·  right-click or x to clear the day", 12, K.Faint);
        how.style.marginLeft = 14;
        legend.Add(how);
        _body.Add(legend);

        var scroll = new ScrollView(ScrollViewMode.Vertical);
        scroll.style.flexGrow = 1;
        scroll.verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible;
        _body.Add(scroll);

        int lastRole = -1;
        int roleCount = 0;
        Label groupLabel = null;
        foreach (var d in _drafts)
        {
            int ri = RoleIndex(d.r.role);
            if (ri != lastRole)
            {
                if (groupLabel != null) groupLabel.text += $"  ·  {roleCount}";
                lastRole = ri; roleCount = 0;
                var g = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, height = 30, marginTop = 6 } };
                var bar = new VisualElement { style = { width = 6, height = 18, backgroundColor = RoleColors[Mathf.Min(ri, RoleColors.Length - 1)], marginRight = 8 } };
                K.Radius(bar, 3);
                g.Add(bar);
                groupLabel = K.Text(RoleTitle(d.r.role), 15, K.Title, true);
                g.Add(groupLabel);
                scroll.Add(g);
            }
            roleCount++;
            scroll.Add(BuildRow(d));
        }
        if (groupLabel != null) groupLabel.text += $"  ·  {roleCount}";
    }

    private static VisualElement LegendSwatch(Color c, string text)
    {
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginRight = 14 } };
        var sw = new VisualElement { style = { width = 14, height = 10, backgroundColor = c, marginRight = 5 } };
        K.Radius(sw, 3);
        row.Add(sw);
        row.Add(K.Text(text, 12, K.Subtle));
        return row;
    }

    private VisualElement BuildRow(Draft d)
    {
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, height = RowHeight, flexShrink = 0, marginBottom = 3 } };

        // Left: status dot, name, a line about them, the 8H / 10H switch and the week's hours.
        var left = new VisualElement { style = { width = LabelColWidth, flexShrink = 0, flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 8, paddingRight = 8 } };
        left.style.backgroundColor = K.Card;
        K.Radius(left, 6);
        var dot = new VisualElement { style = { width = 10, height = 10, marginRight = 8, flexShrink = 0 } };
        K.Radius(dot, 5);
        dot.style.backgroundColor = StatusColor(d, out string status);
        RuntimeTooltip.Attach(dot, status);
        left.Add(dot);

        var names = new VisualElement { style = { flexGrow = 1, flexShrink = 1, overflow = Overflow.Hidden } };
        d.nameLabel = K.Text(d.r.employeeName, 15, K.Title, true);
        d.nameLabel.style.overflow = Overflow.Hidden;
        names.Add(d.nameLabel);
        string pref = d.r.shiftPreference == ShiftPreference.Days ? "prefers days" : d.r.shiftPreference == ShiftPreference.Nights ? "prefers nights" : "days or nights";
        string tenure = d.r.hireGameDay > 0 ? $"since {GameWeek.Label(d.r.hireGameDay)}" : "";
        var sub = K.Text($"{tenure}{(tenure.Length > 0 ? "  ·  " : "")}{pref}  ·  morale {d.r.morale:0}", 11, K.Subtle);
        names.Add(sub);
        left.Add(names);
        RuntimeTooltip.Attach(names, PersonTooltip(d));

        d.lengthChip = K.Text("", 13, K.Title, true);
        d.lengthChip.style.width = 40; d.lengthChip.style.height = 24;
        d.lengthChip.style.unityTextAlign = TextAnchor.MiddleCenter;
        d.lengthChip.style.marginLeft = 6; d.lengthChip.style.flexShrink = 0;
        K.Radius(d.lengthChip, 12);
        d.lengthChip.RegisterCallback<PointerDownEvent>(evt =>
        {
            if (evt.button != 0) return;
            d.plan.tenHour = !d.plan.tenHour;
            AudioManager.Play("UIClick");
            RefreshRow(d);
            BuildFooter();
            evt.StopPropagation();
        });
        RuntimeTooltip.Attach(d.lengthChip, "8 h or 10 h employee: an 8.5 h or 10.5 h block with a 30-minute lunch in the middle. Click to switch.");
        left.Add(d.lengthChip);

        d.hoursLabel = K.Text("", 13, K.Title, true);
        d.hoursLabel.style.width = 46; d.hoursLabel.style.flexShrink = 0;
        d.hoursLabel.style.unityTextAlign = TextAnchor.MiddleRight;
        RuntimeTooltip.Attach(d.hoursLabel, "Paid hours this week. Under 40 h costs morale (no part-timers yet).");
        left.Add(d.hoursLabel);
        row.Add(left);
        row.Add(K.Spacer(w: 6));

        // Right: the day's timeline.
        var tl = new VisualElement { style = { flexGrow = 1, position = Position.Relative, overflow = Overflow.Hidden } };
        tl.style.backgroundColor = K.BgDeep;
        K.Box(tl, new Color(K.BlueEdge.r, K.BlueEdge.g, K.BlueEdge.b, 0.6f), 1, 6);
        d.timeline = tl;
        tl.RegisterCallback<PointerDownEvent>(evt => OnTimelineDown(d, evt));
        tl.RegisterCallback<PointerMoveEvent>(evt => OnTimelineMove(evt));
        tl.RegisterCallback<PointerUpEvent>(evt => OnTimelineUp(evt));
        row.Add(tl);

        RefreshRow(d);
        return row;
    }

    private static Color StatusColor(Draft d, out string text)
    {
        long now = GameWeek.NowMinute;
        if (ShiftDutyService.IsHome(d.who)) { text = ShiftClock.Describe(d.r, now); return K.Faint; }
        if (ShiftDutyService.IsOffDuty(d.who)) { text = ShiftDutyService.Describe(d.who); return K.Subtle; }
        if (ShiftClock.InOvertime(d.r, now)) { text = ShiftClock.Describe(d.r, now); return K.Warn; }
        text = ShiftClock.Describe(d.r, now);
        return K.Good;
    }

    private static string PersonTooltip(Draft d)
    {
        var lines = new List<string> { $"{d.r.employeeName} ({d.r.role.DisplayName()})", $"Morale {d.r.morale:0}  ·  mood {EmployeeMorale.MoodWord(d.r.moodBalance)}" };
        if (d.r.traits != null) lines.Add("Traits: " + string.Join(", ", d.r.traits.Select(EmployeeTraits.Name)));
        lines.Add(d.r.shiftPreference == ShiftPreference.Either ? "Fine with days or nights." : $"Prefers {(d.r.shiftPreference == ShiftPreference.Days ? "DAY" : "NIGHT")} shifts: the other kind costs {ShiftDutyService.OffPreferenceMorale * EmployeeTraits.HabitFactor(d.r):0} morale each.");
        if (d.r.pendingEffectiveDay >= 0) lines.Add($"A confirmed change starts on {GameWeek.Label(d.r.pendingEffectiveDay)}.");
        return string.Join("\n", lines);
    }

    /// <summary>Redraws one person's timeline (selected day) and their left-hand figures.</summary>
    private void RefreshRow(Draft d)
    {
        if (d.timeline == null) return;
        var tl = d.timeline;
        tl.Clear();

        for (int h = 0; h < 24; h++)
        {
            bool night = h >= 17 || h < 5;
            if (night)
            {
                var tint = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, top = 0, bottom = 0, left = Length.Percent(h / 24f * 100f), width = Length.Percent(100f / 24f), backgroundColor = new Color(K.Night.r, K.Night.g, K.Night.b, 0.05f) } };
                tl.Add(tint);
            }
            if (h > 0)
            {
                var line = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, top = 0, bottom = 0, width = 1, left = Length.Percent(h / 24f * 100f), backgroundColor = new Color(K.BlueEdge.r, K.BlueEdge.g, K.BlueEdge.b, h % 6 == 0 ? 0.6f : 0.25f) } };
                tl.Add(line);
            }
        }

        // Yesterday's night shift running past midnight, faded.
        int prev = (_day + 6) % 7;
        int ps = d.plan.StartOn(prev);
        if (ps >= 0 && ps + d.plan.LengthMinutes > 1440)
        {
            int tail = ps + d.plan.LengthMinutes - 1440;
            var ghost = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, top = 6, bottom = 6, left = 0, width = Length.Percent(tail / 14.4f) } };
            ghost.style.backgroundColor = new Color(K.Night.r, K.Night.g, K.Night.b, 0.35f);
            K.Radius(ghost, 5);
            var gl = K.Text($"from {GameWeek.Short[prev]}", 11, K.NightText);
            gl.style.paddingLeft = 6; gl.style.unityTextAlign = TextAnchor.MiddleLeft; gl.style.height = Length.Percent(100);
            ghost.Add(gl);
            tl.Add(ghost);
        }

        int s = d.plan.StartOn(_day);
        if (s >= 0) tl.Add(BuildBlock(d, s));

        if (_day == GameWeek.DayOfWeek(GameWeek.Today))
        {
            var nowLine = new VisualElement { pickingMode = PickingMode.Ignore, name = "now-line", style = { position = Position.Absolute, top = 0, bottom = 0, width = 2, backgroundColor = K.Warn } };
            tl.Add(nowLine);
            PlaceNow(nowLine);
        }

        // Left-hand figures.
        d.lengthChip.text = d.plan.tenHour ? "10H" : "8H";
        d.lengthChip.style.backgroundColor = d.plan.tenHour ? new Color(0.36f, 0.27f, 0.12f, 1f) : new Color(0.14f, 0.28f, 0.38f, 1f);
        float hrs = d.plan.WeeklyPaidHours;
        d.hoursLabel.text = d.plan.HasAny ? $"{hrs:0}h" : "--";
        d.hoursLabel.style.color = !d.plan.HasAny ? K.Faint : hrs < 40f ? K.Bad : hrs > 40f ? K.Warn : K.Good;
        d.nameLabel.style.color = d.Changed ? K.Warn : K.Title;
    }

    private static void PlaceNow(VisualElement line)
    {
        var c = GameWeek.Service();
        if (c == null) return;
        line.style.left = Length.Percent((c.Hour * 60 + c.Minute) / 14.4f);
    }

    private VisualElement BuildBlock(Draft d, int start)
    {
        int len = d.plan.LengthMinutes;
        bool night = GameWeek.IsNightStart(start);
        int visible = Mathf.Min(len, 1440 - start);
        float cost = ShiftDutyService.OffPreferenceCost(d.r, start);
        bool edited = d.Changed && start != d.original.StartOn(_day) || (d.Changed && d.plan.tenHour != d.original.tenHour);

        var b = new VisualElement { name = "shift-block" };
        b.style.position = Position.Absolute;
        b.style.top = 5; b.style.bottom = 5;
        b.style.left = Length.Percent(start / 14.4f);
        b.style.width = Length.Percent(visible / 14.4f);
        b.style.backgroundColor = night ? K.Night : K.Day;
        b.style.flexDirection = FlexDirection.Row;
        b.style.alignItems = Align.Center;
        b.style.overflow = Overflow.Hidden;
        K.Box(b, edited ? K.Warn : cost > 0 ? K.Bad : new Color(1f, 1f, 1f, 0.25f), edited || cost > 0 ? 2 : 1, 6);
        b.RegisterCallback<PointerEnterEvent>(_ => b.style.backgroundColor = night ? Color.Lerp(K.Night, Color.white, 0.12f) : Color.Lerp(K.Day, Color.white, 0.12f));
        b.RegisterCallback<PointerLeaveEvent>(_ => b.style.backgroundColor = night ? K.Night : K.Day);

        // Lunch notch in the middle.
        int lunchAt = len / 2 - 15;
        if (lunchAt < visible)
        {
            var lunch = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, top = 0, bottom = 0, left = Length.Percent(lunchAt * 100f / visible), width = Length.Percent(Mathf.Min(30, visible - lunchAt) * 100f / visible), backgroundColor = new Color(0f, 0f, 0f, 0.28f) } };
            b.Add(lunch);
        }

        var label = K.Text($"{GameWeek.Clock(start)} - {GameWeek.Clock(start + len)}", 13, night ? Color.white : K.DayText, true);
        label.pickingMode = PickingMode.Ignore;
        label.style.marginLeft = 8;
        label.style.flexShrink = 0;
        b.Add(label);
        if (start + len > 1440)
        {
            var spill = K.Text("→ next day", 11, K.NightText);
            spill.pickingMode = PickingMode.Ignore;
            spill.style.marginLeft = 6; spill.style.flexShrink = 0;
            b.Add(spill);
        }
        b.Add(K.Spacer(grow: true));
        if (cost > 0f)
        {
            var badge = K.Text($"-{cost:0} morale", 12, Color.white, true);
            badge.pickingMode = PickingMode.Ignore;
            badge.style.backgroundColor = new Color(0.62f, 0.20f, 0.16f, 1f);
            K.Radius(badge, 8);
            K.Pad(badge, 1, 6);
            badge.style.marginRight = 4; badge.style.flexShrink = 0;
            b.Add(badge);
        }
        var x = K.Text("x", 14, new Color(1f, 1f, 1f, 0.75f), true);
        x.style.width = 20; x.style.unityTextAlign = TextAnchor.MiddleCenter; x.style.flexShrink = 0;
        x.RegisterCallback<PointerDownEvent>(evt =>
        {
            if (evt.button != 0) return;
            ClearDay(d);
            evt.StopPropagation();
        });
        b.Add(x);

        string tip = $"{GameWeek.Long[_day]}: {GameWeek.Clock(start)} - {GameWeek.Clock(start + len)} ({(night ? "night" : "day")} shift, lunch {GameWeek.Clock(start + lunchAt)}).";
        if (cost > 0f) tip += $"\n{d.r.employeeName} prefers {(d.r.shiftPreference == ShiftPreference.Days ? "days" : "nights")}: -{cost:0} morale when this shift is worked.";
        tip += "\nDrag to move. Right-click or x to give the day off.";
        RuntimeTooltip.Attach(b, tip);

        b.RegisterCallback<PointerDownEvent>(evt => OnBlockDown(d, b, evt));
        return b;
    }

    // ── interaction ───────────────────────────────────────────────────────────────────────────────────────

    private static int MinuteAt(VisualElement timeline, Vector2 worldPos)
    {
        float w = timeline.resolvedStyle.width;
        if (float.IsNaN(w) || w < 1f) return 0;
        float x = timeline.WorldToLocal(worldPos).x;
        return Mathf.Clamp(Mathf.RoundToInt(x / w * 1440f), 0, 1439);
    }

    private static int SnapMinute(int m) => Mathf.Clamp(Mathf.RoundToInt(m / (float)Snap) * Snap, 0, 1440 - Snap);

    private void OnTimelineDown(Draft d, PointerDownEvent evt)
    {
        if (evt.button != 0 || _dragDraft != null) return;
        // Place a block starting where the click landed (snapped), so the click reads as "start here".
        int start = Mathf.Max(SnapMinute(MinuteAt(d.timeline, evt.position)), EarliestStart(_day));
        d.plan.SetStart(_day, start);
        AudioManager.Play("UIClick");
        RefreshRow(d);
        BuildFooter();
        evt.StopPropagation();
    }

    private void OnBlockDown(Draft d, VisualElement block, PointerDownEvent evt)
    {
        if (evt.button == 1) { ClearDay(d); evt.StopPropagation(); return; }
        if (evt.button != 0) return;
        _dragDraft = d;
        _dragBlock = block;
        _dragStart = d.plan.StartOn(_day);
        _dragGrabOffset = MinuteAt(d.timeline, evt.position) - _dragStart;
        _dragMoved = false;
        d.timeline.CapturePointer(evt.pointerId);
        evt.StopPropagation();
    }

    private void OnTimelineMove(PointerMoveEvent evt)
    {
        if (_dragDraft == null || _dragBlock == null) return;
        int s = Mathf.Max(SnapMinute(MinuteAt(_dragDraft.timeline, evt.position) - _dragGrabOffset), EarliestStart(_day));   // never left of the now line
        if (s == _dragDraft.plan.StartOn(_day)) return;
        _dragMoved = true;
        _dragDraft.plan.SetStart(_day, s);
        _dragBlock.style.left = Length.Percent(s / 14.4f);
        _dragBlock.style.width = Length.Percent(Mathf.Min(_dragDraft.plan.LengthMinutes, 1440 - s) / 14.4f);
        var label = _dragBlock.Q<Label>();
        if (label != null) label.text = $"{GameWeek.Clock(s)} - {GameWeek.Clock(s + _dragDraft.plan.LengthMinutes)}";
    }

    private void OnTimelineUp(PointerUpEvent evt)
    {
        if (_dragDraft == null) return;
        var d = _dragDraft;
        if (d.timeline.HasPointerCapture(evt.pointerId)) d.timeline.ReleasePointer(evt.pointerId);
        _dragDraft = null; _dragBlock = null;
        if (_dragMoved) AudioManager.Play("UIClick");
        RefreshRow(d);
        BuildFooter();
        evt.StopPropagation();
    }

    private void ClearDay(Draft d)
    {
        d.plan.SetStart(_day, ShiftPlan.Off);
        AudioManager.Play("UIClick");
        RefreshRow(d);
        BuildFooter();
    }

    private void FillWeekFromSunday()
    {
        int changed = 0;
        foreach (var d in _drafts)
        {
            int anchor = -1;
            for (int i = 0; i < 7 && anchor < 0; i++) if (d.plan.StartOn(i) >= 0) anchor = i;
            if (anchor < 0) continue;
            int start = d.plan.StartOn(anchor);
            int days = d.plan.tenHour ? 4 : 5;
            for (int i = 0; i < 7; i++)
            {
                int rel = (i - anchor + 7) % 7;
                d.plan.SetStart(i, rel < days ? start : ShiftPlan.Off);
            }
            changed++;
        }
        AudioManager.Play("UIClick");
        UIToast.Show(changed > 0 ? $"Filled the week for {changed} people from their Sunday shift." : "Nobody has a shift to copy yet: give people a Sunday shift first.", 2.5f);
        Rebuild();
    }

    /// <summary>Suggests a week for everyone without shifts: preferred day (06:00) or night (18:00) starts, staggered days off.</summary>
    private void AutoSchedule()
    {
        int i = 0;
        foreach (var d in _drafts)
        {
            if (d.plan.HasAny) continue;
            int start = d.r.shiftPreference == ShiftPreference.Nights ? 18 * 60 : d.r.shiftPreference == ShiftPreference.Days ? 6 * 60 : (i % 2 == 0 ? 6 * 60 : 14 * 60);
            int days = d.plan.tenHour ? 4 : 5;
            int firstDay = (i * 2) % 7;
            for (int k = 0; k < 7; k++) d.plan.SetStart(k, ((k - firstDay + 7) % 7) < days ? start : ShiftPlan.Off);
            i++;
        }
        AudioManager.Play("UIClick");
        UIToast.Show($"Suggested shifts for {i} people. Look them over, then CONFIRM.", 2.5f);
        Rebuild();
    }

    private void Tick()
    {
        if (!_visible || _tab != Tab.Schedule) return;
        foreach (var d in _drafts)
        {
            var line = d.timeline?.Q("now-line");
            if (line != null) PlaceNow(line);
        }
    }

    // ── footer: warnings + confirm ───────────────────────────────────────────────────────────────────────

    private void BuildFooter()
    {
        _footer.Clear();

        var warnings = new List<(string text, Color color)>();
        foreach (var d in _drafts)
        {
            var p = d.plan;
            if (!p.HasAny) continue;
            if (p.StartSpreadMinutes > VarianceLimitMinutes)
                warnings.Add(($"{d.r.employeeName}: start times move {p.StartSpreadMinutes / 60f:0.#} h across the week. People hate that: -{VarianceMorale * EmployeeTraits.HabitFactor(d.r):0} morale, and their body clock never settles.", K.Bad));
            if (p.WeeklyPaidHours < 40f)
                warnings.Add(($"{d.r.employeeName}: only {p.WeeklyPaidHours:0} h this week (under 40): -{Under40Morale:0} morale.", K.Bad));
            else if (p.WeeklyPaidHours > 40f)
                warnings.Add(($"{d.r.employeeName}: {p.WeeklyPaidHours:0} h this week: more than 40 h tires them out faster.", K.Warn));
            float pref = WeeklyPreferenceCost(d.r, p);
            if (pref > 0f)
                warnings.Add(($"{d.r.employeeName}: shifts outside their preferred hours cost -{pref:0} morale over the week.", K.Warn));
        }

        var warnBox = new ScrollView(ScrollViewMode.Vertical);
        warnBox.style.flexGrow = 1; warnBox.style.flexShrink = 1;
        warnBox.style.maxHeight = 96;
        warnBox.style.marginRight = 14;
        if (warnings.Count == 0)
            warnBox.Add(K.Text(_drafts.Count > 0 ? "No schedule problems." : "", 13, K.Good, true));
        foreach (var (text, color) in warnings.OrderBy(w => w.color == K.Bad ? 0 : 1))
        {
            var l = K.Text("!  " + text, 13, color, color == K.Bad);
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.marginBottom = 2;
            warnBox.Add(l);
        }
        _footer.Add(warnBox);

        var right = new VisualElement { style = { flexShrink = 0, alignItems = Align.FlexEnd } };
        var changed = _drafts.Where(d => d.Changed).ToList();
        float cost = changed.Sum(ConfirmCost);
        string summary = changed.Count == 0 ? "No changes yet."
            : $"{changed.Count} {(changed.Count == 1 ? "person" : "people")} changed  ·  confirming costs {(cost > 0 ? $"-{cost:0}" : "0")} morale";
        var sum = K.Text(summary, 14, cost > 0 ? K.Bad : K.Title, true);
        sum.style.marginBottom = 6;
        right.Add(sum);
        var buttons = new VisualElement { style = { flexDirection = FlexDirection.Row } };
        var discard = K.Ghost("DISCARD", () => { LoadDrafts(); AudioManager.Play("UIClick"); Rebuild(); });
        discard.style.marginRight = 8;
        discard.SetEnabled(changed.Count > 0);
        buttons.Add(discard);
        var confirm = K.Primary("CONFIRM SCHEDULE", Confirm);
        confirm.SetEnabled(changed.Count > 0);
        confirm.style.opacity = changed.Count > 0 ? 1f : 0.45f;
        confirm.style.marginRight = 8;
        buttons.Add(confirm);
        var done = K.Ghost("DONE", () => { AudioManager.Play("UIClick"); RequestClose(null); });
        // All good (Mr Savage, 2026-12-15): everyone has a schedule, nothing is left unconfirmed and there is no red warning,
        // so DONE turns green to say "you can leave now".
        bool allGood = _drafts.Count > 0 && _drafts.All(d => d.plan.HasAny) && changed.Count == 0 && !warnings.Any(w => w.color == K.Bad);
        if (allGood)
        {
            var green = K.Good;
            var greenHi = Color.Lerp(K.Good, Color.white, 0.25f);
            var ink = new Color(0.06f, 0.16f, 0.08f, 1f);
            done.style.backgroundColor = green;
            done.style.color = ink;
            done.style.borderTopColor = done.style.borderBottomColor = done.style.borderLeftColor = done.style.borderRightColor = greenHi;
            done.tooltip = "Everyone is scheduled and there is nothing to fix.";
            done.RegisterCallback<PointerEnterEvent>(_ => { done.style.backgroundColor = greenHi; done.style.color = ink; });
            done.RegisterCallback<PointerLeaveEvent>(_ => { done.style.backgroundColor = green; done.style.color = ink; });
        }
        buttons.Add(done);
        right.Add(buttons);
        _footer.Add(right);
    }

    private void Confirm()
    {
        var changed = _drafts.Where(d => d.Changed).ToList();
        if (changed.Count == 0) return;
        int eff = EffectiveDayFromNow();
        bool instant = ShiftDutyService.BeforeGameStart;   // game not played yet: every change starts now, no 48 h notice
        float total = 0f;
        foreach (var d in changed)
        {
            float cost = ConfirmCost(d);
            if (!d.wasScheduled || instant)
            {
                d.r.shiftPlan = d.plan.Clone();       // first schedule (or set up before the game starts): starts now
                d.r.pendingShiftPlan = new ShiftPlan();
                d.r.pendingEffectiveDay = -1;
            }
            else
            {
                d.r.pendingShiftPlan = d.plan.Clone();
                d.r.pendingEffectiveDay = eff;
            }
            if (cost > 0f) total += -EmployeeMorale.Change(d.who, -cost, "schedule change");
        }
        AudioManager.Play("UI_Save");
        int firsts = changed.Count(d => !d.wasScheduled || instant), later = changed.Count - firsts;
        string when = later == 0 ? "They start right away."
            : firsts == 0 ? $"Changes take effect {GameWeek.Label(eff)}."
            : $"New schedules start now; changes take effect {GameWeek.Label(eff)}.";
        SystemsLogWindow.Log($"Schedule confirmed for {changed.Count} worker(s). {when}" + (total > 0f ? $" Morale cost {total:0}." : ""));
        UIToast.Show($"Schedule confirmed. {when}", 2.5f);
        LoadDrafts();
        Rebuild();
    }

    // ── COVERAGE tab ─────────────────────────────────────────────────────────────────────────────────────

    private void BuildCoverage()
    {
        _body.Add(K.Text($"{GameWeek.Long[_day]}: people on the clock each hour (your edited plan, before confirming). Unscheduled people count every hour.", 13, K.Subtle));

        var counts = new int[24, RoleOrder.Length];
        int max = 1;
        for (int h = 0; h < 24; h++)
        {
            int sum = 0;
            foreach (var d in _drafts)
            {
                if (!OnAt(d.plan, _day, h * 60 + 30)) continue;
                counts[h, RoleIndex(d.r.role)]++;
                sum++;
            }
            max = Mathf.Max(max, sum);
        }

        var chart = new VisualElement { style = { flexDirection = FlexDirection.Row, height = 260, flexShrink = 0, marginTop = 10, alignItems = Align.FlexEnd, backgroundColor = K.BgDeep } };
        K.Box(chart, K.BlueEdge, 1, 8);
        K.Pad(chart, 8, 8);
        for (int h = 0; h < 24; h++)
        {
            var col = new VisualElement { style = { flexGrow = 1, flexBasis = 0, height = Length.Percent(100), flexDirection = FlexDirection.Column, justifyContent = Justify.FlexEnd, alignItems = Align.Stretch, marginLeft = 2, marginRight = 2 } };
            int total = 0;
            for (int ri = RoleOrder.Length - 1; ri >= 0; ri--)
            {
                int n = counts[h, ri];
                if (n == 0) continue;
                total += n;
                var seg = new VisualElement { style = { height = Length.Percent(n * 82f / max), backgroundColor = RoleColors[ri] } };
                col.Add(seg);
            }
            var num = K.Text(total.ToString(), 12, total == 0 ? K.Bad : K.Title, true);
            num.style.unityTextAlign = TextAnchor.MiddleCenter;
            col.Insert(0, num);
            var hl = K.Text($"{h:00}", 11, h >= 17 || h < 5 ? K.NightText : K.Subtle);
            hl.style.unityTextAlign = TextAnchor.MiddleCenter;
            col.Add(hl);
            RuntimeTooltip.Attach(col, $"{h:00}:00-{h + 1:00}:00\n" + string.Join("\n", RoleOrder.Select((r, i) => $"{RoleTitle(r)}: {counts[h, i]}")));
            chart.Add(col);
        }
        _body.Add(chart);

        var legend = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 6, flexShrink = 0 } };
        for (int i = 0; i < RoleOrder.Length; i++) legend.Add(LegendSwatch(RoleColors[i], RoleTitle(RoleOrder[i])));
        _body.Add(legend);

        // Week table.
        var scroll = new ScrollView(ScrollViewMode.Vertical) { style = { flexGrow = 1, marginTop = 10 } };
        scroll.Add(TableRow(true, "NAME", "ROLE", "SHIFT", "DAYS", "HOURS", "EST. PAY / WEEK", "OFF-PREF"));
        float pay = 0f, hours = 0f;
        foreach (var d in _drafts)
        {
            var p = d.plan;
            float h = p.HasAny ? p.WeeklyPaidHours : 168f;
            float w = h * d.r.hourlyWage;
            pay += w; hours += h;
            float pref = WeeklyPreferenceCost(d.r, p);
            string days = p.HasAny ? string.Join(" ", Enumerable.Range(0, 7).Where(i => p.StartOn(i) >= 0).Select(i => GameWeek.Short[i].Substring(0, 2))) : "every day";
            scroll.Add(TableRow(false, d.r.employeeName, d.r.role.DisplayName(), p.HasAny ? (p.tenHour ? "10 h" : "8 h") : "none",
                days, p.HasAny ? $"{h:0}" : "all", $"${w:N0}", pref > 0 ? $"-{pref:0}" : "-"));
        }
        scroll.Add(TableRow(true, "TOTAL", "", "", "", $"{hours:0}", $"${pay:N0}", ""));
        _body.Add(scroll);
    }

    private static bool OnAt(ShiftPlan p, int dow, int minuteOfDay)
    {
        if (!p.HasAny) return true;
        int s = p.StartOn(dow);
        if (s >= 0 && minuteOfDay >= s && minuteOfDay < s + p.LengthMinutes) return true;
        int ps = p.StartOn((dow + 6) % 7);
        return ps >= 0 && minuteOfDay + 1440 < ps + p.LengthMinutes;
    }

    private static VisualElement TableRow(bool head, params string[] cells)
    {
        float[] widths = { 220, 200, 80, 220, 80, 150, 90 };
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, height = 26, flexShrink = 0, alignItems = Align.Center } };
        if (head) row.style.backgroundColor = K.Card;
        row.style.borderBottomWidth = 1;
        row.style.borderBottomColor = new Color(K.BlueEdge.r, K.BlueEdge.g, K.BlueEdge.b, 0.4f);
        for (int i = 0; i < cells.Length; i++)
        {
            var l = K.Text(cells[i], 13, head ? K.Subtle : K.Title, head || i == 0);
            l.style.width = widths[Mathf.Min(i, widths.Length - 1)];
            l.style.paddingLeft = 8;
            l.style.overflow = Overflow.Hidden;
            row.Add(l);
        }
        return row;
    }
}
