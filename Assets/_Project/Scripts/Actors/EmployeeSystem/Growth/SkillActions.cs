using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Inventory;
using GameCore.Labor;
using GameCore.Services;
using UnityEngine;

/// <summary>
/// Skills that do something instead of being a factor (2026-12-25): Hype Man, Born Leader, Janitor's Best Friend, Plumber's Buddy, Hot Streak, Damage Detective,
/// Code-Date Hawk, The Driver Likes Them. Looks around twice a second. Nothing here is saved except the driver's favour (on the person).
/// </summary>
public class SkillActions : MonoBehaviour
{
    public const float Near = 10f, MessNear = 8f, LeaderPace = 0.05f, HypePace = 0.04f, PlungerChance = 0.6f;
    public const int HypeMinutes = 30, StreakPallets = 3, ClogPatience = 2, FavorMinutes = 30, DamagePays = 150, DueSoonMinutes = 60;

    private static SkillActions s_instance;
    private static readonly Dictionary<string, float> s_led = new();                      // guid -> pace from a leader close by
    private static readonly Dictionary<string, (long until, float pace)> s_hyped = new();
    private static readonly Dictionary<string, int> s_streak = new();
    private static readonly Dictionary<string, (int day, int n)> s_swept = new();
    private static readonly HashSet<int> s_plunged = new();                              // clogs somebody already tried
    private float _tick;

    /// <summary>A booked truck has to be out within the hour.</summary>
    public static bool TruckDueSoon { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_instance = null; Clear();
        WorkQueueSystem.OnTaskCompleted -= TaskDone; WorkQueueSystem.OnTaskCompleted += TaskDone;
        OrderService.OnOrderShipped -= Shipped; OrderService.OnOrderShipped += Shipped;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("SkillActions");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<SkillActions>();
    }

    /// <summary>Also when a game is loaded.</summary>
    public static void Clear() { s_led.Clear(); s_hyped.Clear(); s_streak.Clear(); s_swept.Clear(); s_plunged.Clear(); TruckDueSoon = false; }

    // ── other people's pace ───────────────────────────────────────────────────────────────────────────────

    public static float CrewPace(EmployeeRecord r)
    {
        if (r == null || string.IsNullOrEmpty(r.employeeGuid)) return 1f;
        float p = s_led.TryGetValue(r.employeeGuid, out float led) ? led : 1f;
        if (s_hyped.Count > 0 && s_hyped.TryGetValue(r.employeeGuid, out var h) && GameWeek.NowMinute < h.until) p *= h.pace;
        return p;
    }

    private static void Shipped(OrderData _) => TruckFinished();

    /// <summary>A truck was emptied or sent off: whoever has a Hype Man close by gets going.</summary>
    public static void TruckFinished()
    {
        if (!GrowthService.Active || EmployeeRegistry.Instance == null) return;
        foreach (var man in EmployeeRegistry.Instance.All)
        {
            int n = man != null ? SkillEffects.Rank(man.Record, "basics.hype_man") : 0;
            if (n == 0 || !HrService.OnTheClock(man)) continue;
            BathroomService.Say(man, s_hypeLines);
            foreach (var e in EmployeeRegistry.Instance.All)
                if (e != null && e != man && e.Record != null && HrService.OnTheClock(e) && SameFloor.Distance(e.transform.position, man.transform.position) <= Near)
                    if (!s_hyped.TryGetValue(e.Record.employeeGuid, out var h) || h.pace <= 1f + HypePace * n || h.until < GameWeek.NowMinute) s_hyped[e.Record.employeeGuid] = (GameWeek.NowMinute + HypeMinutes, 1f + HypePace * n);
        }
    }
    private static readonly string[] s_hypeLines = { "WOOOOO! PALLETS!", "THAT'S HOW WE SHIP!", "WHO'S HOUSE? WAREHOUSE!", "Another one! Hands in, everybody!", "Hell yeah! Next truck!" };

    // ── hot streak ────────────────────────────────────────────────────────────────────────────────────────

    private static void TaskDone(WorkTask t)
    {
        if (t == null || t.Type != WorkTaskType.OrderSelect || string.IsNullOrEmpty(t.AssignedToEmployeeGuid)) return;
        s_streak.TryGetValue(t.AssignedToEmployeeGuid, out int n); s_streak[t.AssignedToEmployeeGuid] = n + 1;
        if (n + 1 != StreakPallets || EmployeeRegistry.Instance == null) return;
        var who = EmployeeRegistry.Instance.GetByGuid(t.AssignedToEmployeeGuid);
        if (who != null && SkillEffects.Rank(who.Record, "sel.hot_streak") > 0) EmployeeMorale.Float(who, "Hot streak!", EmployeeMorale.UpColor);
    }
    public static bool OnAStreak(EmployeeRecord r) => s_streak.Count > 0 && r != null && s_streak.TryGetValue(r.employeeGuid, out int n) && n >= StreakPallets && SkillEffects.Rank(r, "sel.hot_streak") > 0;
    /// <summary>A mistake or a break ends it.</summary>
    public static void EndStreak(EmployeeRecord r) { if (r != null) s_streak.Remove(r.employeeGuid); }

    // ── receiving ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A pallet has been checked in, before its papers are written.</summary>
    public static void Received(EmployeeIdentity who, PalletMasterRecord pallet)
    {
        if (who == null || pallet == null || !GrowthService.Active) return;
        int hawk = SkillEffects.Rank(who.Record, "recv.code_date_hawk");
        if (hawk > 0 && pallet.ExpirationDayNumber >= 0) pallet.ExpirationDayNumber += hawk;
        int eye = SkillEffects.Rank(who.Record, "recv.damage_detective");
        if (eye == 0 || string.IsNullOrEmpty(pallet.VendorId) || Random.value >= 0.02f * eye) return;
        if (!ServiceLocator.TryGet(out MoneyService money) || money == null) return;
        money.AddCapital(DamagePays, FinanceCategory.VendorClaims);
        SystemsLogWindow.Log($"{who.Record.employeeName} found damage on a pallet. The vendor pays ${DamagePays}.");
        EmployeeMorale.Float(who, $"+${DamagePays}", EmployeeMorale.UpColor);
    }

    // ── the driver's favour ───────────────────────────────────────────────────────────────────────────────

    /// <summary>This truck is out of time. True = somebody who loaded it gets half an hour out of the driver, once a day.</summary>
    public static bool DriverWaits(IEnumerable<OrderData> orders)
    {
        if (!GrowthService.Active || EmployeeRegistry.Instance == null || !ServiceLocator.TryGet(out WorkQueueSystem queue) || queue == null) return false;
        var ids = new HashSet<string>(orders.Where(o => o != null).Select(o => o.OrderId));
        foreach (var t in queue.GetAllTasks())
        {
            if (t.Type != WorkTaskType.Load || t.OrderId == null || !ids.Contains(t.OrderId) || string.IsNullOrEmpty(t.AssignedToEmployeeGuid)) continue;
            var who = EmployeeRegistry.Instance.GetByGuid(t.AssignedToEmployeeGuid);
            if (who == null || SkillEffects.Rank(who.Record, "dock.the_driver_likes_them") == 0 || who.Record.growth.favorDay == GameWeek.Today) continue;
            who.Record.growth.favorDay = GameWeek.Today;
            SystemsLogWindow.Log($"The driver likes {who.Record.employeeName} and waits another {FavorMinutes} minutes.");
            return true;
        }
        return false;
    }

    // ── twice a second ────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.5f;
        if (EmployeeRegistry.Instance == null || GameWeek.Service() == null) return;
        if (!GrowthService.Active || ShiftDutyService.Loading) { if (s_led.Count > 0 || TruckDueSoon) Clear(); return; }
        long now = GameWeek.NowMinute;
        Lead();
        TruckDueSoon = ServiceLocator.TryGet(out DockScheduleService dock) && dock != null && dock.Appointments.Any(a => a.Kind != AppointmentKind.Inbound && !a.ClosedOut && !a.Parked && Soon(dock.DeadlineMinute(a) - now));
        if (MessService.Active && MessService.All.Count > 0) Sweep(now);
    }
    private static bool Soon(long left) => left >= 0 && left <= DueSoonMinutes;

    private static void Lead()
    {
        s_led.Clear();
        foreach (var boss in EmployeeRegistry.Instance.All)
        {
            if (boss == null || SkillEffects.Rank(boss.Record, "basics.born_leader") == 0 || !HrService.OnTheClock(boss)) continue;
            foreach (var e in EmployeeRegistry.Instance.All)
                if (e != null && e != boss && e.Record != null && !string.IsNullOrEmpty(e.Record.employeeGuid) && SameFloor.Distance(e.transform.position, boss.transform.position) <= Near) s_led[e.Record.employeeGuid] = 1f + LeaderPace;
        }
    }

    /// <summary>Puddles on the way past, and blocked toilets nobody was sent to.</summary>
    private static void Sweep(long now)
    {
        s_plunged.RemoveWhere(id => MessService.Get(id) == null);
        foreach (var m in MessService.All.ToArray())
        {
            if (m.Order != MessOrder.None) continue;
            bool clog = m.leaking;
            if (clog && (now - m.since < ClogPatience || s_plunged.Contains(m.id))) continue;
            foreach (var e in EmployeeRegistry.Instance.All)
            {
                if (e == null || e.Record == null || SkillEffects.Rank(e.Record, clog ? "basics.plumbers_buddy" : "basics.janitors_best_friend") is var n && n == 0) continue;
                if (!HrService.OnTheClock(e) || !CrewStage.Available(e) || !BreakService.IsBetweenJobs(e)) continue;
                if (clog)
                {
                    s_plunged.Add(m.id);
                    if (Random.value >= PlungerChance) { SystemsLogWindow.Log($"{e.Record.employeeName} jiggled the handle. It did not help."); break; }
                    if (CleanupService.Volunteer(m, e)) break;
                    s_plunged.Remove(m.id);   // could not get there: somebody else may try
                    continue;
                }
                s_swept.TryGetValue(e.Record.employeeGuid, out var did);
                int today = did.day == GameWeek.Today ? did.n : 0;
                if (today >= 2 * n || SameFloor.Distance(e.transform.position, MessService.Center(m.Source, m.level)) > MessNear) continue;
                if (!CleanupService.Volunteer(m, e)) continue;
                s_swept[e.Record.employeeGuid] = (GameWeek.Today, today + 1);
                break;
            }
        }
    }
}
