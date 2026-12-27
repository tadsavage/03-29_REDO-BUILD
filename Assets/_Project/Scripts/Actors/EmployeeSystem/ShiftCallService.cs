using System;
using System.Collections.Generic;
using System.Linq;
using GameCore.Hud;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>What the end-of-shift call has to remember (saved).</summary>
[Serializable]
public class ShiftCallState
{
    public long askedGap = -1;            // the crew's going-home minute the player was last asked about
    public long quietUntil;               // sent home: no more questions before this minute
    public long warnedUntil;              // a supervisor told the player about the night that ends here
    public long overtimeUntil;            // ... and the crew was asked to stay until then
    public string bossGuid, bossName;     // who told them
    public long heldFrom;                 // orders shipped after this only made it because of the overtime
    public List<string> heldOrders = new();
    public bool sawSupervisor;            // one was on shift in the last hour
    public List<string> left = new();     // trucks that left tonight, not told yet
    public long leftSince;
    public bool toldTonight;
}

/// <summary>
/// The end of a shift with trailers still at the doors (Mr Savage, 2026-12-27). An hour before the last people who can load go home a SUPERVISOR on shift comes to the player
/// and asks whether the crew should stay. Without a supervisor nobody says a word: the dock closes, the drivers leave once their deadline has passed, and the player is told
/// afterwards. Numbers <see cref="ShiftCallRules"/>, window <see cref="ShiftCallUI"/>. Off in HAL blocks.
/// What a supervisor brings up always says "Supervisor NAME" (<see cref="Title"/>): the player has to see what they are paid for.
/// </summary>
public sealed class ShiftCallService : MonoBehaviour
{
    /// <summary>One trailer that will not be done.</summary>
    public sealed class Job { public string text; public long finish, back; public bool loads, picksCases, picksPallets; public List<string> orders = new(); }

    /// <summary>The question on the table.</summary>
    public sealed class Call { public EmployeeIdentity boss; public long gap, back, finish; public List<Job> jobs; public string line; public int Suggested => ShiftCallRules.HoursFor(gap, finish, EmployeeOvertimeService.HourChoices); }

    private static ShiftCallService s_instance;
    private static ShiftCallState s_state = new();
    private static float s_closedAt = -10f;
    private static bool s_closed;
    private float _next;

    private static readonly string[] Lines =
    {
        "Hey boss, we're not done yet. You want us to stay, or do we turn the lights off?",
        "Boss? The clock says go home. The dock says otherwise.",
        "Quick one. The crew's got one boot in the parking lot and there's still freight on my floor.",
        "I can count, and we're not going to make it. Overtime, or do I let them go?",
    };

    public static bool Active => SupervisorService.Active && ShiftDutyService.Active;
    public static string Title(EmployeeRecord r) => "Supervisor " + r.employeeName;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_state = new ShiftCallState(); s_closedAt = -10f; s_closed = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("[ShiftCall]") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<ShiftCallService>();
    }

    public static ShiftCallState Capture() => s_state;
    public static void Restore(ShiftCallState s)
    {
        ShiftCallUI.Drop();
        s_state = s ?? new ShiftCallState();
        s_state.heldOrders ??= new List<string>(); s_state.left ??= new List<string>();
        s_closedAt = -10f;
    }

    private void OnEnable() => OrderService.OnOrderShipped += Shipped;
    private void OnDisable() => OrderService.OnOrderShipped -= Shipped;

    // ── who is there ─────────────────────────────────────────────────────

    private static List<EmployeeRecord> People(EmployeeRole role)
    {
        var list = new List<EmployeeRecord>();
        foreach (var e in EmployeeRegistry.Instance.All)
            if (e != null && e.Record != null && !e.SystemManaged && e.Record.IsAvailableForWork && e.Record.role.Normalize() == role) list.Add(e.Record);
        return list;
    }

    private static Func<long, bool> Cover(EmployeeRole role)
    {
        var who = People(role);
        return m => { foreach (var r in who) if (ShiftClock.ShouldBeWorking(r, m)) return true; return false; };
    }

    /// <summary>Nobody is there to load or unload, and nobody comes for a while. A company that never hired anybody for it is not "closed".</summary>
    public static bool Closed
    {
        get
        {
            if (Time.unscaledTime - s_closedAt < 0.5f) return s_closed;
            s_closedAt = Time.unscaledTime;
            s_closed = Active && !ShiftDutyService.Loading && EmployeeRegistry.Instance != null && People(EmployeeRole.DockStockerOperator).Count > 0
                && ShiftCallRules.Closed(Cover(EmployeeRole.DockStockerOperator), GameWeek.NowMinute);
            return s_closed;
        }
    }

    // ── the clock ────────────────────────────────────────────────────────

    private void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.5f;
        if (!Active || ShiftDutyService.Loading || Time.timeScale <= 0f || EmployeeRegistry.Instance == null || GameWeek.Service() == null || UIModalGuard.IsBlockingWorld) return;
        long now = GameWeek.NowMinute;
        if (s_state.left.Count > 0 && now - s_state.leftSince >= 15 && !s_state.toldTonight) { s_state.toldTonight = true; ShiftCallUI.ShowClosed(s_state, new List<string>(s_state.left)); s_state.left.Clear(); return; }
        if (!Closed && now - s_state.leftSince > 240) s_state.toldTonight = false;
        if (now < s_state.quietUntil || ShiftCallUI.IsOpen) return;

        var call = Look(now);
        if (call == null) return;
        if (Math.Abs(call.gap - s_state.askedGap) < ShiftCallRules.SameGapMinutes) return;
        call.boss = Supervisor();
        s_state.sawSupervisor = call.boss != null;
        if (call.boss == null) return;                       // nobody says a word
        Ask(call, now);
    }

    private static EmployeeIdentity Supervisor()
    {
        EmployeeIdentity onBreak = null;                      // they put the coffee down for this
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || e.Record.role != EmployeeRole.Supervisor || !HrService.OnTheClock(e)) continue;
            if (!BreakService.IsOnBreak(e)) return e;
            onBreak = e;
        }
        return onBreak;
    }

    /// <summary>The trailers that will not be done when the people they need go home within the hour. Null = nothing to say.</summary>
    internal static Call Look(long now)
    {
        var load = Cover(EmployeeRole.DockStockerOperator); var cases = Cover(EmployeeRole.OrderSelector); var pallets = Cover(EmployeeRole.ReachTruckOperator);
        long loadGap = ShiftCallRules.EndOfCover(load, now, ShiftCallRules.AskMinutes), caseGap = ShiftCallRules.EndOfCover(cases, now, ShiftCallRules.AskMinutes),
            palletGap = ShiftCallRules.EndOfCover(pallets, now, ShiftCallRules.AskMinutes);
        if (loadGap < 0 && caseGap < 0 && palletGap < 0) return null;
        if (!ServiceLocator.TryGet(out DockScheduleService dock) || dock == null || !ServiceLocator.TryGet(out OrderService orders) || orders == null) return null;

        var trucks = TruckController.ActiveTrucks();
        int stockers = People(EmployeeRole.DockStockerOperator).Count(r => ShiftClock.ShouldBeWorking(r, now));
        Call call = null;
        void Add(Job j, long gap)
        {
            if (!ShiftCallRules.ShouldAsk(now, gap, j.finish)) return;
            call ??= new Call { gap = gap, jobs = new List<Job>() };
            call.gap = Math.Min(call.gap, gap); call.finish = Math.Max(call.finish, j.finish); call.back = Math.Max(call.back, j.back);
            call.jobs.Add(j);
        }

        foreach (var a in dock.Appointments)
        {
            if (a == null || a.Parked || a.IsHold || a.Kind == AppointmentKind.Inbound || a.OrderIds == null || a.OrderIds.Count == 0) continue;   // not IsComplete: that says yes as soon as loading starts
            long due = dock.DeadlineMinute(a) - 1440, slot = (long)(a.Day - 1) * 1440 + a.StartMinute;   // the dock counts day 1 from minute 1440
            if (now > dock.DriverGiveUpMinute(a) - 1440) continue;
            var open = orders.ActiveOrders.Where(o => o != null && a.OrderIds.Contains(o.OrderId) && o.Status != OrderData.OrderStatus.Loaded
                && o.Status != OrderData.OrderStatus.Shipped && o.Status != OrderData.OrderStatus.Cancelled).ToList();
            if (open.Count == 0) continue;
            var est = OrderPickEstimate.For(open);
            var truck = trucks.FirstOrDefault(t => t != null && t.IsOutbound && !t.IsLeaving && t.OutboundAppointmentId == a.Id);
            int aboard = truck != null && truck.LoadContainer != null ? truck.LoadContainer.childCount : 0;

            long gap = -1, back = 0;
            void Need(bool needed, long g, Func<long, bool> cover)
            {
                if (!needed || g < 0) return;
                long b = ShiftCallRules.BackAt(cover, g);
                if (b - g < ShiftCallRules.MinGapMinutes) return;
                gap = gap < 0 ? g : Math.Min(gap, g); back = Math.Max(back, b);
            }
            Need(true, loadGap, load); Need(est.looseCases > 0, caseGap, cases); Need(est.palletPicks > 0, palletGap, pallets);
            if (gap < 0 || due >= back) continue;            // the next crew is in time for it

            int toLoad = est.pallets;                        // still to be picked, plus what waits in a lane or on a machine
            foreach (var p in SceneRegistry<OutboundPalletBuilder>.Active())
                if (p != null && a.OrderIds.Contains(p.OrderId) && p.Lifecycle != PalletLifecycle.Shipped) toLoad++;
            if (toLoad == 0) continue;
            float each = est.loadMinutes > 0f ? est.loadMinutes : OrderPickEstimate.DefaultLoadMinutes;
            long finish = Math.Max(truck != null ? now : Math.Max(now, slot), now + (long)(est.Hours * 60f)) + (long)(toLoad * each / Mathf.Max(1, stockers));
            string name = open[0].OrderNumber + (open.Count > 1 ? $" (+{open.Count - 1})" : "");
            Add(new Job
            {
                finish = finish, back = back, loads = true, picksCases = est.looseCases > 0, picksPallets = est.palletPicks > 0, orders = open.Select(o => o.OrderId).ToList(),
                text = $"Door {a.DoorNumber}: {name}, " + (truck == null ? $"truck comes at {GameWeek.Clock((int)(slot % 1440))}" : est.HasWork ? "still being picked" : $"{aboard} of {aboard + toLoad} pallets aboard")
                    + $", due {GameWeek.Clock((int)(due % 1440))}",
            }, gap);
        }

        if (loadGap >= 0)
        {
            long back = ShiftCallRules.BackAt(load, loadGap);
            foreach (var t in trucks)
            {
                if (t == null || t.IsOutbound || t.IsLeaving || t.InboundLeavesAt < 0 || t.InboundLeavesAt >= back || back - loadGap < ShiftCallRules.MinGapMinutes) continue;
                int n = t.LoadContainer != null ? t.LoadContainer.childCount : 0;
                if (n == 0) continue;
                Add(new Job { finish = now + (long)(n * OrderPickEstimate.DefaultLoadMinutes / Mathf.Max(1, stockers)), back = back, loads = true,
                    text = $"Delivery {t.AssignedShipment.PONumber}: {n} pallets to unload, the driver leaves at {GameWeek.Clock((int)(t.InboundLeavesAt % 1440))}" }, loadGap);
            }
        }
        return call;
    }

    // ── the question and the answer ───────────────────────────────────

    private static void Ask(Call call, long now)
    {
        var r = call.boss.Record;
        call.line = Lines[Random.Range(0, Lines.Length)];
        s_state.askedGap = call.gap; s_state.warnedUntil = call.back; s_state.overtimeUntil = 0;
        s_state.bossGuid = r.employeeGuid; s_state.bossName = r.employeeName;
        SupervisorService.TraitsOf(r).warnings++;
        int n = call.jobs.Count;
        SystemsLogWindow.LogWarning($"{Title(r)}: \"{call.line}\" {n} trailer{(n == 1 ? "" : "s")} not done, the crew goes home at {GameWeek.Clock((int)(call.gap % 1440))}.");
        EmployeeCareer.Note(r, $"Warned you that {n} trailer{(n == 1 ? " was" : "s were")} not done before the crew went home");
        WorldSpeechBubbles.Show(call.boss.transform, call.line, 5f);
        ShiftCallUI.ShowCall(call);
    }

    /// <summary>Everybody the unfinished trailers need who would be gone before the overtime ends.</summary>
    public static List<EmployeeIdentity> Crew(Call call, int hours)
    {
        long until = call.gap + hours * 60, now = GameWeek.NowMinute;
        var list = new List<EmployeeIdentity>();
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || e.SystemManaged || !HrService.OnTheClock(e)) continue;
            var role = e.Record.role.Normalize();
            bool needed = role == EmployeeRole.DockStockerOperator || (role == EmployeeRole.OrderSelector && call.jobs.Any(j => j.picksCases))
                || (role == EmployeeRole.ReachTruckOperator && call.jobs.Any(j => j.picksPallets));
            if (needed && ShiftClock.IsScheduled(e.Record) && EmployeeOvertimeService.OvertimeStart(e.Record, now) < until) list.Add(e);
        }
        return list;
    }

    public static int Cost(Call call, int hours) =>
        Mathf.RoundToInt((Crew(call, hours).Sum(e => e.Record.hourlyWage) + (call.boss != null ? call.boss.Record.hourlyWage : 0f)) * 1.5f * hours);

    /// <summary>The supervisor asks the crew. Whoever says no still works their shift to the end.</summary>
    public static void Stay(Call call, int hours)
    {
        int yes = 0; var no = new List<string>();
        foreach (var e in Crew(call, hours))
        {
            float morale = EmployeeOvertimeService.MoraleFor(e.Record, hours);
            if (Random.value < EmployeeOvertimeService.RefuseChance(e.Record, hours))
            {
                no.Add(e.Record.employeeName);
                EmployeeMorale.Change(e, morale, $"asked for {hours} h overtime (refused)");
                EmployeeMorale.Float(e, "Not tonight!", EmployeeMorale.DownColor);
            }
            else { yes++; EmployeeOvertimeService.Agreed(e, hours, morale); }
        }
        string boss = call.boss != null && call.boss.Record != null ? Title(call.boss.Record) : "Your supervisor";
        if (yes > 0 && call.boss != null && ShiftClock.IsScheduled(call.boss.Record)) EmployeeOvertimeService.Agreed(call.boss, hours, 0f);
        string until = GameWeek.Clock((int)((call.gap + hours * 60) % 1440));
        string text = yes == 0 ? $"{boss} asked everybody. Nobody wants to stay." : $"{boss}: {yes} stay{(yes == 1 ? "s" : "")} until about {until}." + (no.Count > 0 ? $" Not staying: {string.Join(", ", no)}." : "");
        if (yes == 0) SystemsLogWindow.LogWarning(text); else SystemsLogWindow.Log(text);
        UIToast.Show(text, 5f);
        if (yes == 0) { s_state.quietUntil = call.back; return; }
        s_state.overtimeUntil = call.gap + hours * 60;
        s_state.heldFrom = call.gap;
        s_state.heldOrders = call.jobs.SelectMany(j => j.orders).Distinct().ToList();
    }

    public static void SendHome(Call call)
    {
        s_state.quietUntil = call.back;
        SystemsLogWindow.Log($"You told {(call.boss != null && call.boss.Record != null ? Title(call.boss.Record) : "your supervisor")} to let the crew go home. What is not done stays behind.");
    }

    // ── what came of it ──────────────────────────────────────────────────

    /// <summary>An order went out after the crew would have been gone: the supervisor gets the credit.</summary>
    private static void Shipped(OrderData o)
    {
        if (o == null || !s_state.heldOrders.Remove(o.OrderId) || GameWeek.NowMinute < s_state.heldFrom || Closed) return;
        var e = EmployeeRegistry.Instance != null ? EmployeeRegistry.Instance.GetByGuid(s_state.bossGuid) : null;
        var l = e != null ? SupervisorService.TraitsOf(e.Record) : null;
        if (l == null) return;
        l.savedOrders++; l.savedMoney += o.TotalRevenue;
        string text = $"Order {o.OrderNumber} (${o.TotalRevenue:N0}) made it out because the crew stayed.";
        SystemsLogWindow.Log($"Good thing {Title(e.Record)} spoke up. {text}");
        EmployeeCareer.Note(e.Record, $"Saved order {o.OrderNumber} (${o.TotalRevenue:N0}) by speaking up in time");
        HudAlerts.Raise("shiftsaved:" + o.OrderId, HudAlertLevel.Good, $"Good thing {Title(e.Record)} spoke up", text, null, 60f);
    }

    /// <summary>A driver gave up on a closed dock (from <see cref="TruckController"/>).</summary>
    public static void TruckLeft(string what)
    {
        if (!Closed) return;
        SystemsLogWindow.LogWarning($"{what}. There was no one on shift.");
        if (s_state.toldTonight) { HudAlerts.Raise("shiftleft:" + what, HudAlertLevel.Danger, "Another truck left", what + ". Still nobody on shift.", null, 120f); return; }
        if (s_state.left.Count == 0) s_state.leftSince = GameWeek.NowMinute;
        s_state.left.Add(what);
    }
}
