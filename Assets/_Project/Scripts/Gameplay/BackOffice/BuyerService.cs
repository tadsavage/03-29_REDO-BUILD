using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The Buyer is an ordinary employee (<see cref="EmployeeRole.Buyer"/>): hired on the Hiring Board, paid by the hour, scheduled in the
/// Shift Manager (late nights, days off, asked overtime), clocked in and out and sent on breaks like the floor crew.
/// This class adds what is special about her (Tad, 2026-12-12):
///  - LEVELS: everyone starts as Buyer I; every purchase order she places earns a point, and at <see cref="LevelTwoAt"/> she is Buyer II.
///  - AVAILABILITY: <see cref="Check"/> says whether she can take an order right now (on duty, an office is placed, she is at her desk),
///    and if not, her out-of-office note. The Scheduler's BUY IT FOR ME button reads it.
///  - WHERE SHE WORKS: on duty with an office placed she walks through its door to her desk and stays there. With NO office she goes to
///    the break room (or wanders if there is none) and now and then asks "Anyone know where my office is?".
/// Break, shift and car logic stay in <see cref="BreakService"/> / <see cref="ShiftDutyService"/>; while either has her she is left alone.
/// </summary>
public class BuyerService : MonoBehaviour
{
    /// <summary>Purchase orders placed before a Buyer I becomes a Buyer II.</summary>
    public const int LevelTwoAt = 10;
    /// <summary>Chance a Buyer I fumbles a line (orders one pallet short, or drops it).</summary>
    public const float LevelOneMistakeChance = 0.2f;

    private const float LostLineEvery = 75f;       // real seconds between "Anyone know where my office is?"
    public const string LostLine = "Anyone know where my office is?";

    private enum Mode { None, ToDoor, ToSeat, AtDesk, LostBreakRoom, LostWander }

    private class State
    {
        public Mode mode;
        public float nextSpeech;
        public float since;
        public int tries;
        public BreakRoom room;
        public BuyerOffice office;
    }

    private static BuyerService s_instance;
    private static readonly Dictionary<EmployeeIdentity, State> s_states = new();
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_states.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("BuyerService");
        DontDestroyOnLoad(go);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => s_states.Clear();
        s_instance = go.AddComponent<BuyerService>();
    }

    private void OnDestroy() { if (s_instance == this) s_instance = null; s_states.Clear(); }

    // ── levels ────────────────────────────────────────────────────────────────────────────────────────────

    public static int Level(EmployeeRecord r) => r != null && r.buyerXp >= LevelTwoAt ? 2 : 1;
    public static string Title(int level) => level >= 2 ? "Buyer II" : "Buyer I";

    /// <summary>One point for a purchase order she placed; says so in the log when she earns her promotion.</summary>
    public static void AddExperience(EmployeeRecord r, int points = 1)
    {
        if (r == null || r.role != EmployeeRole.Buyer) return;
        int before = Level(r);
        r.buyerXp += points;
        GrowthService.Award(r, points * GrowthRules.PurchaseOrder);
        if (before < 2 && Level(r) >= 2)
            SystemsLogWindow.Log($"{r.employeeName} has earned her promotion to Buyer II: better deals, far fewer mistakes.", new Color(1f, 0.45f, 0.78f));
    }

    // ── who is a Buyer, and can she take an order now ─────────────────────────────────────────────────────

    public static IEnumerable<EmployeeIdentity> Buyers()
    {
        if (EmployeeRegistry.Instance == null) yield break;
        foreach (var e in EmployeeRegistry.Instance.All)
            if (IsBuyer(e)) yield return e;
    }

    private static bool IsBuyer(EmployeeIdentity e) =>
        e != null && e.isActiveAndEnabled && e.Record != null && e.Record.role == EmployeeRole.Buyer
        && e.Record.status == EmploymentStatus.Active && e.name.StartsWith("Employee_") && !e.SystemManaged;

    /// <summary>Everyone who works at a desk: the Buyers, and HR once an HR office stands (without one HR walks about as before).</summary>
    private static IEnumerable<EmployeeIdentity> DeskStaff()
    {
        foreach (var e in Buyers()) yield return e;
        if (HrOffice.Any) foreach (var e in HrService.Staff()) yield return e;
    }

    private static BuyerOffice OfficeFor(EmployeeIdentity e) =>
        e.Record.role == EmployeeRole.HR ? HrOffice.For(e) : BuyerOffice.For(e);

    public static bool IsAtDesk(EmployeeIdentity e) => e != null && s_states.TryGetValue(e, out var st) && st.mode == Mode.AtDesk;

    private static long Now()
    {
        ServiceLocator.TryGet(out SimulationTimeService clock);
        return clock != null ? clock.TotalMinutesElapsed : 0;
    }

    /// <summary>On shift (scheduled, asked overtime or unscheduled), not sent home, not clocking out and not on her break.</summary>
    internal static bool OnDuty(EmployeeIdentity e) =>
        e.Record.IsAvailableForWork && !ShiftDutyService.IsOffDuty(e) && !BreakService.IsOnRealBreak(e)
        && ShiftClock.ShouldBeWorking(e.Record, Now());

    public struct Availability
    {
        public bool Ok;
        public EmployeeIdentity Buyer;
        /// <summary>The words for the player: her out-of-office note when she is not available.</summary>
        public string Message;
    }

    public static Availability Check()
    {
        EmployeeIdentity first = null;
        foreach (var e in Buyers())
        {
            first ??= e;
            if (OnDuty(e) && BuyerOffice.All.Count > 0 && s_states.TryGetValue(e, out var st) && st.mode == Mode.AtDesk)
                return new Availability { Ok = true, Buyer = e, Message = "" };
        }
        if (first == null)
            return new Availability { Message = "You don't have a Buyer yet. Hire one on the Hiring Board (Staff > Hiring), and build her a Buyer's Office (Build bar > Offices)." };

        var r = first.Record;
        long now = Now();
        string msg;
        if (BuyerOffice.All.Count == 0)
            msg = $"Hi, this is {r.employeeName}. I have no office to work from! Please build me a Buyer's Office (Build bar > Offices). Thanks!";
        else if (BreakService.IsOnRealBreak(first))
            msg = BreakService.TryGetRestEnd(first, out long back)
                ? $"Hi, I am currently out of office on my break. I return on {GameWeek.Label((int)(back / 1440) + 1)} at {Time12((int)(back % 1440))}. Have a nice day!"
                : "Hi, I am currently out of office on my break. I will be right back. Have a nice day!";
        else if (OnDuty(first))
            msg = "Hi, I am just getting settled at my desk. Give me a minute!";
        else if (ReturnMinute(r, now, out long ret))
            msg = $"Hi, I am currently out of office. I return on {GameWeek.Label((int)(ret / 1440) + 1)} at {Time12((int)(ret % 1440))}. Have a nice day!";
        else
            msg = "Hi, I am currently out of office, and nothing is on my schedule. Check my shifts in the Shift Manager. Have a nice day!";
        return new Availability { Buyer = first, Message = msg };
    }

    /// <summary>The next game minute she is at work: the end of a sent-home, the start of asked overtime, or her next scheduled shift.</summary>
    private static bool ReturnMinute(EmployeeRecord r, long now, out long minute)
    {
        minute = -1;
        long from = r.sentHomeUntilMinute > now ? r.sentHomeUntilMinute : now;
        if (ShiftClock.ScheduledWindowAt(r, from, out _, out _) || !ShiftClock.IsScheduled(r)) minute = from;
        else if (ShiftClock.NextWindowAfter(r, from, out long nf, out _)) minute = nf;
        if (r.overtimeFromMinute > now && (minute < 0 || r.overtimeFromMinute < minute)) minute = r.overtimeFromMinute;
        return minute >= 0;
    }

    /// <summary>"9am", "12:30pm".</summary>
    public static string Time12(int minuteOfDay)
    {
        int h = minuteOfDay / 60, m = minuteOfDay % 60;
        string ap = h < 12 ? "am" : "pm";
        int h12 = h % 12 == 0 ? 12 : h % 12;
        return m == 0 ? $"{h12}{ap}" : $"{h12}:{m:00}{ap}";
    }

    // ── where she is ──────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.5f;
        if (EmployeeRegistry.Instance == null) return;

        var seen = new HashSet<EmployeeIdentity>();
        foreach (var e in new List<EmployeeIdentity>(DeskStaff()))
        {
            seen.Add(e);
            Drive(e);
        }
        if (s_states.Count != seen.Count)
            foreach (var e in new List<EmployeeIdentity>(s_states.Keys))
                if (!seen.Contains(e)) Forget(e);
    }

    private static void Forget(EmployeeIdentity e)
    {
        if (s_states.TryGetValue(e, out var st) && st.room != null && e != null) st.room.Release(e);
        s_states.Remove(e);
        BreakActivity.Get(e)?.LeaveDesk();   // up from the desk chair, monitor off
    }

    private void Drive(EmployeeIdentity e)
    {
        var nav = e.GetComponent<AiNavigation>();
        if (nav == null) return;

        // Off shift, going home, on a break, or being driven in by a car: the duty / break services own her. Start over when she is back.
        if (!OnDuty(e) || (FireService.Burning && CrewStage.IsHeld(e)))   // a fire: out, like everybody else
        {
            if (s_states.ContainsKey(e)) Forget(e);
            return;
        }

        var office = OfficeFor(e);
        if (!s_states.TryGetValue(e, out var st)) { st = new State { nextSpeech = Time.time + 20f }; s_states[e] = st; }

        if (office != null)
        {
            if (st.room != null) { st.room.Release(e); st.room = null; }
            if (st.mode == Mode.AtDesk && st.office == office) { HoldAtDesk(e, office); return; }
            if (st.office != office || st.mode == Mode.None || st.mode == Mode.LostBreakRoom || st.mode == Mode.LostWander) { st.office = office; GoTo(e, nav, st, office.DoorPoint, Mode.ToDoor); return; }

            // On the way: re-ask if the walk was cancelled, and never stand about for ever.
            Vector3 target = st.mode == Mode.ToDoor ? office.DoorPoint : office.SeatPoint;
            if (Flat(e.transform.position, target) < 1.3f) { Arrived(e, nav, st); return; }
            if (!nav.IsSeekingTask && Time.time - st.since > 3f)
            {
                if (++st.tries > 5) { SnapToSeat(e, office); EnterDesk(e, nav, st); return; }
                GoTo(e, nav, st, target, st.mode);
            }
            return;
        }

        // No office placed: the break room if there is one, otherwise wander, and ask where it is now and then.
        st.office = null;
        BreakRoom room = null;
        foreach (var r in BreakRoom.All) if (r != null && r.HasSpots) { room = r; break; }
        if (room != null && st.mode != Mode.LostBreakRoom)
        {
            if (st.room != null) st.room.Release(e);
            if (room.TryTakeSpot(e, e.transform.position, out var spot))
            {
                st.room = room; st.mode = Mode.LostBreakRoom; st.since = Time.time;
                nav.Patrol(); nav.CancelSeekPosition(); nav.SetTaskBusy(true);
                var who = e;
                nav.SeekPosition(spot.position, () => { });
            }
        }
        else if (room == null && st.mode != Mode.LostWander)
        {
            if (st.room != null) { st.room.Release(e); st.room = null; }
            st.mode = Mode.LostWander;
            nav.CancelSeekPosition(); nav.SetTaskBusy(false); nav.Patrol();
        }

        if (Time.time >= st.nextSpeech)
        {
            st.nextSpeech = Time.time + LostLineEvery;
            WorldSpeechBubbles.Show(e.transform, LostLine, 5f);
        }
    }

    private static float Flat(Vector3 a, Vector3 b) => SameFloor.Distance(a, b);

    private static void GoTo(EmployeeIdentity e, AiNavigation nav, State st, Vector3 target, Mode mode)
    {
        BreakActivity.Get(e)?.LeaveDesk();
        st.mode = mode; st.since = Time.time;
        nav.Patrol();
        nav.CancelSeekPosition();
        nav.SetTaskBusy(true);   // no patrol hijack on the way
        var who = e;
        nav.SeekPosition(target, () =>
        {
            if (who == null || !s_states.TryGetValue(who, out var s)) return;
            Arrived(who, who.GetComponent<AiNavigation>(), s);
        });
    }

    private static void Arrived(EmployeeIdentity e, AiNavigation nav, State st)
    {
        if (st.office == null || nav == null) return;
        if (st.mode == Mode.ToDoor)
        {
            if (Flat(e.transform.position, st.office.DoorPoint) > 3f) return;   // a false arrival: the next tick asks again
            st.tries = 0;
            GoTo(e, nav, st, st.office.SeatPoint, Mode.ToSeat);
        }
        else if (st.mode == Mode.ToSeat)
        {
            if (Flat(e.transform.position, st.office.SeatPoint) > 3f) return;
            SnapToSeat(e, st.office);
            EnterDesk(e, nav, st);
        }
    }

    private static void EnterDesk(EmployeeIdentity e, AiNavigation nav, State st)
    {
        st.mode = Mode.AtDesk;
        nav.CancelSeekPosition();
        nav.SetTaskBusy(true);
        // Into her office chair (only a Buyer may sit in it): the monitor lights up and she types away.
        if (st.office != null) BreakActivity.For(e)?.SitAtDesk(st.office);
        e.Record.officeRoom = RoomService.RoomOf(st.office)?.id ?? "";
    }

    private static void SnapToSeat(EmployeeIdentity e, BuyerOffice office)
    {
        var agent = e.GetComponent<NavMeshAgent>();
        Vector3 p = office.SeatPoint;
        if (NavMesh.SamplePosition(p, out var hit, 1.5f, NavMesh.AllAreas)) p = hit.position;
        e.transform.position = p;
        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.Warp(p);
    }

    private static void HoldAtDesk(EmployeeIdentity e, BuyerOffice office)
    {
        // Seated: the chair decides how she faces; if she somehow is not, sit her down. Standing: face the desk.
        var act = BreakActivity.Get(e);
        if (act == null || !act.AtDesk)
        {
            if (office.Chair == null || BreakActivity.For(e) == null || !BreakActivity.For(e).SitAtDesk(office))
                e.transform.rotation = Quaternion.RotateTowards(e.transform.rotation, office.SeatRotation, 270f * Time.unscaledDeltaTime * 0.5f);
        }
        // If something pushed her off her spot, walk back.
        if (Flat(e.transform.position, office.SeatPoint) > 2.5f && s_states.TryGetValue(e, out var st))
        {
            var nav = e.GetComponent<AiNavigation>();
            if (nav != null) GoTo(e, nav, st, office.DoorPoint, Mode.ToDoor);
        }
    }
}
