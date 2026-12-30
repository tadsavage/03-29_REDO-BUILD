using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Makes the Shift Manager's plans real (Tad, 2026-12-10). For every floor worker with a plan it decides, minute by minute,
/// whether they should be at work (<see cref="ShiftClock.ShouldBeWorking"/>), and when not:
///  1. CLOCKING OUT: they take no new work (BreakService.IsOnBreak answers true) and finish the job in hand, 45 game min max.
///  2. WALKING OUT: a driver steps off the machine, then walks to the yard entrance (EmployeeSpawner.SpawnPosition).
///  3. HOME: hidden at the entrance, takes nothing. When the next shift (or asked overtime) starts they reappear there and go
///     back to work; a driver walks back to a free machine of their kind.
/// Unscheduled workers work around the clock, as before. HAL blocks are left alone (like breaks). Also runs, for EVERYONE:
/// the minute accounting (worked / overtime minutes), the hourly morale drift + wavering trait, the off-preference shift
/// charge, and at each game midnight the daily stat tick, mood, trait growth and the switch to a plan whose notice ran out.
/// Duty state is not saved: a loaded game re-evaluates it on the first tick (people who should be home walk out again).
/// </summary>
public class ShiftDutyService : MonoBehaviour
{
    public static bool Enabled = true;

    public const int ClockOutGiveUpMinutes = 45;
    /// <summary>With freight on the machine they finish the delivery first. At 45 minutes a picker was taken off a loaded jack, the night
    /// had no crew, and the truck left without it (OG2311, 2026-12-26).</summary>
    public const int ClockOutLoadedGiveUpMinutes = 120;
    public const int WalkOutGiveUpMinutes = 40;
    public const float OffPreferenceMorale = 2f;

    // Saved as ints (DutySnapshot.phase): only ever add to the end.
    private enum Phase { ClockingOut, WalkingOut, Home, Arriving, ToClock, Waiting }

    /// <summary>Game minutes a car may take to bring someone in before they simply appear at the entrance.</summary>
    private const int ArriveGiveUpMinutes = 120;

    /// <summary>Workers leave home this many game minutes before their shift (Mr Savage, 2026-12-15): drive in, park, walk to the time
    /// clock, punch in, and are at work when the shift starts.</summary>
    public const int ArriveLeadMinutes = 45;

    private const float TickSeconds = 0.25f;   // real seconds between duty ticks

    /// <summary>Longest a worker spends getting to and through the time clock before they skip it and go to work.</summary>
    private const int ClockGiveUpMinutes = 90;

    private class DutyState
    {
        public Phase phase;
        public long since;
        public int seekTries;
        public List<Renderer> hidden;
        public List<Collider> hiddenColliders;   // switched off with the body: a worker who is "gone home" is not there to click, bump or steer round
        public bool agentWasOn;
        public Vector3? arrivalPoint;  // where the car let them out (Phase.Arriving -> Home -> Return)
        public TimeClock clock;        // ToClock: the clock they are lining up at
        public int place = -1;         // ToClock: place in its line last seen (0 = at the clock)
        public float punchUntil;       // ToClock: real seconds of punching in still to go (> 0 = at the clock punching)
        public BreakRoom room;         // Waiting: the break room spot they hold
        public Transform spot;
        public Vector3? refuge;        // ToClock / Waiting while it burns: where they stand outside
    }

    // A load wipes and respawns every employee: the shift rules stand still until the saved duty states are back (RestoreDuty).
    private static readonly LoadHold s_loadHold = new();

    private static ShiftDutyService s_instance;
    private static readonly Dictionary<EmployeeIdentity, DutyState> s_states = new();

    private SimulationTimeService _clock;
    private EmployeeSpawner _spawner;
    private float _spawnerSearchAt;
    private long _lastMinute = -1;
    private int _lastDay = -1;
    private int _lastHour = -1;
    private float _tick;
    private bool _startArrivalsDone;   // the "everyone on shift pulls in" moment at the very first Play of a new game has happened

    /// <summary>A new game's clock starts at Day 1, 08:00 (SimulationTimeService's default).</summary>
    public const int GameStartMinute = 8 * 60;

    /// <summary>True while the game's clock still stands at its starting minute (a new game that has not been played yet).
    /// Schedules confirmed now take effect at once: the 48 h notice rule only starts once the game is running.</summary>
    public static bool BeforeGameStart =>
        ServiceLocator.TryGet(out SimulationTimeService c) && c != null && c.TotalMinutesElapsed <= GameStartMinute;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_states.Clear(); s_cameIn.Clear(); s_loadHold.End(); }

    // ── save / load (2026-12-15) ──────────────────────────────────────────────────────────────────────────

    /// <summary>One worker's step in getting to or leaving work, as written to the save file.</summary>
    [System.Serializable]
    public class DutySnapshot
    {
        public string employeeGuid;
        public int phase;    // Phase
        public long since;
        public int place;    // ToClock: place in the time clock line
    }

    public static List<DutySnapshot> Capture()
    {
        var list = new List<DutySnapshot>();
        foreach (var kv in s_states)
        {
            var e = kv.Key;
            if (e == null || e.Record == null || string.IsNullOrEmpty(e.Record.employeeGuid)) continue;
            list.Add(new DutySnapshot { employeeGuid = e.Record.employeeGuid, phase = (int)kv.Value.phase, since = kv.Value.since, place = kv.Value.place });
        }
        return list;
    }

    /// <summary>A load is about to destroy every employee: forget their states and hold the shift rules until <see cref="RestoreDuty"/>.</summary>
    public static void BeginLoad()
    {
        s_states.Clear(); s_cameIn.Clear();
        s_loadHold.Begin();   // not for ever: a load can fail half way
    }

    /// <summary>Puts every saved worker back at their step: at home and in their car hidden, in line at the clock, waiting for the shift.
    /// Run after the employees are respawned and before the cars (which need the Arriving drivers).</summary>
    public static void RestoreDuty(List<DutySnapshot> saved)
    {
        // Anybody sent home before the saved states were back is switched on again first: hiding them a second time forgot that they had ever been
        // on, and they stayed invisible and frozen for good (block 47, 2026-12-27).
        foreach (var kv in s_states)
        {
            if (kv.Key == null) continue;
            kv.Value.clock?.Leave(kv.Key);
            kv.Value.room?.Release(kv.Key);
            Unhide(kv.Key, kv.Value);
            var early = kv.Key.GetComponent<AiNavigation>();
            if (early != null) early.SetTaskBusy(false);
        }
        s_states.Clear(); s_cameIn.Clear();
        if (saved != null && saved.Count > 0 && EmployeeRegistry.Instance != null)
        {
            var byGuid = new Dictionary<string, EmployeeIdentity>();
            foreach (var e in EmployeeRegistry.Instance.All)
                if (e != null && e.Record != null && !string.IsNullOrEmpty(e.Record.employeeGuid)) byGuid[e.Record.employeeGuid] = e;
            var ordered = new List<DutySnapshot>(saved);
            ordered.Sort((a, b) => a.place.CompareTo(b.place));   // the clock line re-forms in the same order
            foreach (var s in ordered)
            {
                if (s == null || string.IsNullOrEmpty(s.employeeGuid) || !byGuid.TryGetValue(s.employeeGuid, out var e)) continue;
                var phase = (Phase)s.phase;
                var st = new DutyState { phase = phase, since = s.since };
                s_states[e] = st;
                if (phase == Phase.Home || phase == Phase.Arriving) Hide(e, st);
                else if (phase == Phase.ToClock || phase == Phase.Waiting)
                {
                    WalkOnFoot(e);   // the load may have put a driver back on their machine
                    var nav = e.GetComponent<AiNavigation>();
                    if (nav != null) { nav.CancelSeekPosition(); nav.SetTaskBusy(true); }
                }
            }
        }
        s_loadHold.End();
        if (s_instance != null) s_instance._lastMinute = -1;
    }

    /// <summary>The "car let them out here" callback for a worker driving in (used when a saved car resumes its trip).</summary>
    public static System.Action<Vector3> ArrivalCallbackFor(EmployeeIdentity e) => at => CarArrived(e, at);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("ShiftDutyService");
        DontDestroyOnLoad(go);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) =>
        {
            s_states.Clear(); s_cameIn.Clear();
            if (s_instance != null) { s_instance._lastMinute = -1; s_instance._lastDay = -1; s_instance._lastHour = -1; s_instance._startArrivalsDone = false; }
        };
        s_instance = go.AddComponent<ShiftDutyService>();
    }

    private void OnDestroy()
    {
        if (s_instance == this) s_instance = null;
        s_states.Clear(); s_cameIn.Clear();
    }

    // ── queries ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The jobs that come and go by the Shift Manager: the floor, the Buyer, and since 2026-12-23 HR and the supervisors.</summary>
    public static bool HasShifts(EmployeeRole role) => BreakService.IsFloorRole(role) || role == EmployeeRole.HR || role == EmployeeRole.Supervisor || role == EmployeeRole.Sanitation || role == EmployeeRole.Mechanic || role == EmployeeRole.RefrigerationTech;
    private static bool OnShifts(EmployeeIdentity e) => BreakService.IsFit(e) && HasShifts(e.Record.role);

    /// <summary>Clocking out, walking out or at home: takes no new work.</summary>
    /// <summary>When and where people last came in: a husband or wife gets out of the same car.</summary>
    private static readonly Dictionary<EmployeeIdentity, (long at, Vector3 where)> s_cameIn = new();

    public static bool IsOffDuty(EmployeeIdentity e) => e != null && s_states.ContainsKey(e);

    public static bool IsOffDuty(string employeeGuid)
    {
        if (string.IsNullOrEmpty(employeeGuid) || s_states.Count == 0) return false;
        foreach (var e in s_states.Keys)
            if (e != null && e.Record != null && e.Record.employeeGuid == employeeGuid) return true;
        return false;
    }

    /// <summary>On the property right now (Mr Savage, 2026-12-16: "the moment they come through that truck gate, they should show up"):
    /// not at home, not still driving up to the gate, not off sick / suspended / on leave / gone. The Roster (key 3) lists only these.</summary>
    public static bool IsOnProperty(EmployeeIdentity e)
    {
        if (e == null || e.Record == null || e.SystemManaged) return false;
        var r = e.Record;
        if (r.status != EmploymentStatus.Active || r.isInjured) return false;
        if (!s_states.TryGetValue(e, out var s)) return true;   // at work
        if (s.phase == Phase.Home) return false;
        if (s.phase == Phase.Arriving) return !EmployeeCarService.NotThroughGateYet(e);
        return true;
    }

    /// <summary>A fired employee: shifts stop managing them (no clocking out, no car trip of ours), the time clock line lets them go.</summary>
    public static void Forget(EmployeeIdentity e)
    {
        if (e == null) return;
        ReleaseFromClock(e);
        s_states.Remove(e);
    }

    /// <summary>Where someone leaves: their parked car, else the yard entrance.</summary>
    public static Vector3 WayOut(EmployeeIdentity e) =>
        EmployeeCarService.TryGetParkedCar(e, out var car) || (RomanceService.RidesWith(e, out var driver) && IsOffDuty(driver) && EmployeeCarService.TryGetParkedCar(driver, out car)) ? car.DoorPoint() : s_instance != null ? s_instance.Exit() : e.transform.position;

    /// <summary>A load is putting everyone back: nobody else may move them.</summary>
    public static bool Loading => s_loadHold.Holding;

    /// <summary>An injured worker leaves for home at once (picked up by the ambulance). They stay hidden there until they have recovered;
    /// then the normal shift start drives them in. Their own car, if it is in the lot, goes home too.</summary>
    public static void SendHomeInjured(EmployeeIdentity e)
    {
        if (e == null || s_instance == null || IsHome(e)) return;
        if (s_states.TryGetValue(e, out var old))
        {
            if (old.punchUntil > 0f) ReleaseFromClock(e);
            old.clock?.Leave(e);
            old.room?.Release(e);
            Unhide(e, old);
        }
        var st = new DutyState { since = GameWeek.NowMinute };
        s_states[e] = st;
        WarpTo(e, s_instance.Exit());
        s_instance.GoHome(e, st);
    }

    /// <summary>Gone home (hidden at the entrance).</summary>
    public static bool IsHome(EmployeeIdentity e) => e != null && s_states.TryGetValue(e, out var s) && s.phase == Phase.Home;

    /// <summary>Punched in, standing in the break room until the shift starts (killing time: mood clips).</summary>
    public static bool IsWaitingForShift(EmployeeIdentity e) => e != null && s_states.TryGetValue(e, out var s) && s.phase == Phase.Waiting;

    /// <summary>At the time clock, keying in (the 5 s punch). The punch-in clip must not be cut short by leftover walking speed.</summary>
    public static bool IsPunchingIn(EmployeeIdentity e) => e != null && s_states.TryGetValue(e, out var s) && s.phase == Phase.ToClock && s.punchUntil > 0f;

    /// <summary>True while shifts are actually enforced (not in a HAL block, not switched off).</summary>
    public static bool Active => Enabled && !HalIsPlaying();

    /// <summary>"Clocking out", "Walking home", "Off duty - next shift Tue 06:00" for cards; null when at work.</summary>
    public static string Describe(EmployeeIdentity e)
    {
        if (e == null || !s_states.TryGetValue(e, out var s)) return null;
        return s.phase switch
        {
            Phase.ClockingOut => "Shift over: finishing current job",
            Phase.WalkingOut => "Shift over: heading home",
            Phase.Arriving => "Driving in to work",
            Phase.ToClock => s.punchUntil > 0f ? "Punching in" : s.place > 0 ? $"In line at the time clock ({s.place} ahead)" : "Walking to the time clock",
            Phase.Waiting => "Punched in: waiting for the shift to start",
            _ =>ShiftClock.Describe(e.Record, GameWeek.NowMinute),
        };
    }

    /// <summary>Pay rule for the game hour that just ended. Returns false when the old (unscheduled) rule applies.</summary>
    /// <summary>Default week for someone with no schedule (Tad, 2026-12-10: "give everyone a default shift when hired"):
    /// 08:00 for day people and "either" people, 18:00 for night people; 5 days for 8 h people (4 for 10 h), with the
    /// days off spread by the person's id so the whole crew does not take the same weekend. Starts at once.</summary>
    public static void AssignDefaultShift(EmployeeRecord r)
    {
        if (r == null) return;
        EmployeeTraits.EnsureRolled(r);
        var plan = new ShiftPlan { tenHour = r.shiftPlan != null && r.shiftPlan.tenHour };
        int start = r.shiftPreference == ShiftPreference.Nights ? 18 * 60 : 8 * 60;
        int days = plan.tenHour ? 4 : 5;
        int firstDay = Mathf.Abs((r.employeeGuid ?? r.employeeName ?? "").GetHashCode()) % 7;
        for (int d = 0; d < 7; d++) plan.SetStart(d, ((d - firstDay + 7) % 7) < days ? start : ShiftPlan.Off);
        // The Buyer keeps office hours (Tad, 2026-12-12): in at 9:00, Monday to Friday. Change it in the Shift Manager like anyone else's.
        if (r.role == EmployeeRole.Buyer || r.role == EmployeeRole.HR)
        {
            start = r.role == EmployeeRole.HR ? 8 * 60 : 9 * 60;
            for (int d = 0; d < 7; d++) plan.SetStart(d, d >= 1 && d <= 5 ? start : ShiftPlan.Off);
        }
        r.shiftPlan = plan;
        r.pendingShiftPlan = new ShiftPlan();
        r.pendingEffectiveDay = -1;
        var days7 = new System.Collections.Generic.List<string>();
        for (int d = 0; d < 7; d++) if (plan.StartOn(d) >= 0) days7.Add(GameWeek.Short[d]);
        SystemsLogWindow.Log($"{r.employeeName} gets a default shift: {GameWeek.Clock(start)} - {GameWeek.Clock(start + plan.LengthMinutes)}, {string.Join(" ", days7)}. Change it in the Shift Manager (Staff > Shifts).");
    }

    public static bool TryPayRate(EmployeeRecord r, long minuteInHour, out float multiplier)
    {
        multiplier = 0f;
        if (!Active || r == null) return false;
        bool ot = ShiftClock.InOvertime(r, minuteInHour);
        if (!ShiftClock.IsScheduled(r) && !ot) return false;
        if (!ShiftClock.ShouldBeWorking(r, minuteInHour)) { multiplier = 0f; return true; }
        multiplier = ot ? 1.5f : 1f;
        return true;
    }

    // ── loop ──────────────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        s_loadHold.Step(Time.unscaledDeltaTime);
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = TickSeconds;
        if (s_loadHold.Holding) return;

        ServiceLocator.TryGet(out _clock);
        if (_clock == null || EmployeeRegistry.Instance == null) return;
        long now = _clock.TotalMinutesElapsed;
        int day = _clock.Day, hour = _clock.Hour;

        // Every record gets traits / a preference the first time it is seen (old saves, new hires).
        foreach (var e in EmployeeRegistry.Instance.All)
            if (e != null && e.Record != null && (!e.Record.traitsRolled || e.Record.hireGameDay < 0)) EmployeeTraits.EnsureRolled(e.Record);

        // ...and a default shift if they have none (new hires, old saves), so nobody works around the clock.
        // Not during HAL blocks: HAL's crews stay on the old around-the-clock rule.
        // (2026-12-15, Tad: new hires start with a BLANK schedule. Closing the Hiring Board opens the Shift Manager so the player
        // fills it in. AssignDefaultShift stays for anything that wants it, but nobody gets one automatically any more.)

        // ── minute accounting ──
        if (_lastMinute < 0 || now < _lastMinute || now - _lastMinute > 24 * 60) _lastMinute = now;   // first tick / loaded save
        long steps = now - _lastMinute;
        if (steps > 0)
        {
            foreach (var e in EmployeeRegistry.Instance.All)
            {
                var r = e != null ? e.Record : null;
                if (r == null || r.status != EmploymentStatus.Active || e.SystemManaged) continue;
                bool home = IsHome(e);
                for (long m = _lastMinute; m < now; m++)
                {
                    if (home || !ShiftClock.ShouldBeWorking(r, m)) continue;
                    r.minutesWorkedToday++;
                    SessionLineupTracker.MinuteWorked(r);
                    if (ShiftClock.InOvertime(r, m)) r.overtimeMinutesToday++;
                    GrowthService.OnTheClock(r);
                }
            }
        }
        _lastMinute = now;

        // ── day change: yesterday's tick, then plans whose notice has run out ──
        if (_lastDay < 0) _lastDay = day;
        if (day != _lastDay)
        {
            OnNewDay(day);
            _lastDay = day;
        }

        // ── hour change: drift ──
        if (_lastHour < 0) _lastHour = hour;
        if (hour != _lastHour)
        {
            _lastHour = hour;
            foreach (var e in EmployeeRegistry.Instance.All)
            {
                var r = e != null ? e.Record : null;
                if (r == null || r.status != EmploymentStatus.Active || e.SystemManaged) continue;
                EmployeeMorale.HourlyDrift(r);
            }
        }

        if (!Active)
        {
            if (s_states.Count > 0) EndAll("shifts switched off");
            return;
        }

        // ── a new game's first Play: everyone who is on shift right now pulls in (Mr Savage, 2026-12-13) ──
        // They are hired while the game is paused, so they would otherwise simply be standing in the yard at 08:00. Instead they
        // start "at home" and the normal shift-start path below drives them in (car, parking lot, walk to work).
        // Workers with the day off are not on the property at all while a new game sits paused: they used to stand in the lot until the
        // clock ran, then walk out and vanish (Mr Savage, 2026-12-14). Send them home (hidden) the moment they exist.
        if (!_startArrivalsDone && now <= GameStartMinute + 5)
        {
            foreach (var e in new List<EmployeeIdentity>(EmployeeRegistry.Instance.All))
            {
                if (!OnShifts(e) || e.SystemManaged || s_states.ContainsKey(e)) continue;
                if (ShiftClock.ShouldBeWorking(e.Record, now)) continue;
                var off = new DutyState { phase = Phase.Home, since = now };
                s_states[e] = off;
                GoHome(e, off);
            }
        }
        if (!_startArrivalsDone && Time.timeScale > 0f)
        {
            _startArrivalsDone = true;
            if (now <= GameStartMinute + 5) BringCrewInForStart(now);
        }

        // ── duty ──
        int clockedOut = 0, clockedIn = 0;
        foreach (var e in new List<EmployeeIdentity>(EmployeeRegistry.Instance.All))
        {
            if (!OnShifts(e))
            {
                if (e != null && e.Record != null && e.Record.isInjured && IsHome(e)) continue;   // hurt: stays home until recovered, then drives in as usual
                if (e != null && s_states.TryGetValue(e, out var stale)) { Return(e, stale); s_states.Remove(e); }
                continue;
            }
            var r = e.Record;
            bool should = ShiftClock.ShouldBeWorking(r, now);
            // "soon": the shift starts within the lead time, so they should already be on their way in (2026-12-15)
            bool soon = should || ShiftClock.ShouldBeWorking(r, now + ArriveLeadMinutes);
            bool away = s_states.TryGetValue(e, out var st);
            if (!away)
            {
                // At work. Off the clock and no shift coming up: clock out. (Early and the shift is coming: stay.)
                if (!soon)
                {
                    s_states[e] = new DutyState { phase = Phase.ClockingOut, since = now };
                    clockedOut++;
                }
            }
            else if (st.phase == Phase.Home && soon && !HrService.StaysAway(e, now))
            {
                // Married to a coworker: they come in one car, the driver's. No driver on the way = their own car as usual.
                if (RomanceService.RidesWith(e, out var driver))
                {
                    s_states.TryGetValue(driver, out var ds);
                    if (s_cameIn.TryGetValue(driver, out var came) && now - came.at >= 0 && now - came.at < 15 && !IsHome(driver))
                    {
                        clockedIn++;
                        ShowUpAt(e, st, EmployeeCarService.TryGetParkedCar(driver, out var ride) ? ride.DoorPoint() : came.where, now);
                        continue;
                    }
                    if (ds != null && (ds.phase == Phase.Arriving || (!should && ds.phase == Phase.Home && ShiftClock.ShouldBeWorking(driver.Record, now + ArriveLeadMinutes)))) continue;   // waits for the driver
                }
                clockedIn++;
                // Their shift is coming up: they drive in. The car parks (or drops them at the lot entrance) and calls back.
                var who = e;
                if (EmployeeCarService.TryArrive(e, at => CarArrived(who, at))) { st.phase = Phase.Arriving; st.since = now; }
                else ShowUpAt(e, st, Exit(), now);   // no yard / car: they walk in from the entrance
            }
            else if (should && (st.phase == Phase.ClockingOut || st.phase == Phase.WalkingOut))
            {
                // On shift again (asked to stay, schedule changed) before they got away: straight back to work.
                Return(e, st);
                s_states.Remove(e);
            }
            if (should) ChargeOffPreference(e, now);
        }
        if (clockedOut > 0) SystemsLogWindow.Log($"Shift change: {clockedOut} worker(s) clock out and head home.");
        if (clockedIn > 0) SystemsLogWindow.Log($"Shift change: {clockedIn} worker(s) on their way in for their shift.");

        foreach (var e in new List<EmployeeIdentity>(s_states.Keys)) Advance(e, now);
        JobTalkService.Tick(now);
    }

    private static bool HalIsPlaying()
    {
        var bot = GameCore.Diagnostics.PlaytestBot.Instance;
        return bot != null && bot.Running && !bot.ObserveOnly;
    }

    /// <summary>The shift is over: does somebody still busy get to finish the job in hand?</summary>
    public static bool FinishesJob(long minutesOver, bool freightOnMachine) => minutesOver < (freightOnMachine ? ClockOutLoadedGiveUpMinutes : ClockOutGiveUpMinutes);

    /// <summary>Clocked out long enough ago that a picker stops picking and only delivers what is on the jack.</summary>
    public static bool MustWrapUp(EmployeeIdentity e) =>
        e != null && s_states.TryGetValue(e, out var s) && s.phase == Phase.ClockingOut && !FinishesJob(GameWeek.NowMinute - s.since, false);

    private static bool HasFreight(EmployeeIdentity e)
    {
        var selector = e.GetComponent<GameCore.Actors.OrderSelectionTaskDriver>();
        if (selector != null && selector.HasLoadedJack) return true;
        var battery = e.AssignedSlot != null && !e.AssignedSlot.IsPalletJack ? e.AssignedSlot.GetComponent<EquipmentBattery>() : null;
        return battery != null && battery.CarryingPallet;
    }

    private void Advance(EmployeeIdentity e, long now)
    {
        if (!s_states.TryGetValue(e, out var s)) return;
        if (e == null) { s_states.Remove(e); return; }
        if (s.phase == Phase.Arriving)
        {
            // The car normally calls CarArrived itself; this is only the safety net if it never does.
            if (now - s.since > ArriveGiveUpMinutes) CarArrived(e, Exit());
            return;
        }
        if (s.phase == Phase.Home) return;
        var nav = e.GetComponent<AiNavigation>();
        if (nav == null)
        {
            if (s.phase == Phase.ToClock || s.phase == Phase.Waiting) { Return(e, s); s_states.Remove(e); }
            else GoHome(e, s);
            return;
        }

        if ((s.phase == Phase.ToClock || s.phase == Phase.Waiting) && WaitOutFire(e, s, nav, now)) return;

        switch (s.phase)
        {
            case Phase.ToClock: AdvanceClock(e, s, nav, now); break;
            case Phase.Waiting: AdvanceWaiting(e, s, nav, now); break;

            case Phase.ClockingOut:
                if (BreakService.IsOnRealBreak(e)) BreakService.EndBreakFor(e);
                if (FinishesJob(now - s.since, HasFreight(e)) && !BreakService.IsBetweenJobs(e)) return;
                if (e.AssignedSlot != null) BreakService.StepOffMachine(e);
                s.phase = Phase.WalkingOut; s.since = now; s.seekTries = 0;
                nav.Patrol();
                Seek(e, s, nav);
                break;

            case Phase.WalkingOut:
                if (now - s.since > WalkOutGiveUpMinutes) { GoHome(e, s); return; }
                if (!nav.IsSeekingTask)
                {
                    if (++s.seekTries > 4) { GoHome(e, s); return; }
                    Seek(e, s, nav);
                }
                break;
        }
    }

    private Vector3 Exit()
    {
        if (_spawner == null && Time.unscaledTime >= _spawnerSearchAt)
        {
            _spawnerSearchAt = Time.unscaledTime + 5f;
            _spawner = FindAnyObjectByType<EmployeeSpawner>();
        }
        return _spawner != null ? _spawner.SpawnPosition : Vector3.zero;
    }

    private void Seek(EmployeeIdentity e, DutyState s, AiNavigation nav)
    {
        nav.CancelSeekPosition();
        nav.SetTaskBusy(true);   // no patrol hijack on the way out
        var who = e;
        // Drivers walk to their car; everyone else to the yard entrance.
        Vector3 target = WayOut(e);
        nav.SeekPosition(target, () =>
        {
            if (who == null || !s_states.TryGetValue(who, out var st) || st.phase != Phase.WalkingOut) return;
            // A false "arrived" (path wiped / stopped short) must not send the car off with nobody in it: not at the car yet = keep
            // walking (Advance re-seeks, up to its retry limit).
            if (EmployeeCarService.TryGetParkedCar(who, out var mine))
            {
                Vector3 d = who.transform.position - mine.transform.position; d.y = 0f;
                if (d.sqrMagnitude > 6f * 6f) return;
            }
            GoHome(who, st);
        });
    }

    /// <summary>Puts every floor worker whose shift is on right now "at home" (hidden); the next tick drives them in.</summary>
    private void BringCrewInForStart(long now)
    {
        foreach (var e in new List<EmployeeIdentity>(EmployeeRegistry.Instance.All))
        {
            if (!OnShifts(e) || e.SystemManaged || s_states.ContainsKey(e)) continue;
            if (!ShiftClock.ShouldBeWorking(e.Record, now)) continue;
            if (e.AssignedSlot != null) BreakService.StepOffMachine(e);
            var st = new DutyState { phase = Phase.Home, since = now };
            s_states[e] = st;
            GoHome(e, st);
        }
    }

    private void GoHome(EmployeeIdentity e, DutyState s)
    {
        s.phase = Phase.Home;
        if (e == null) return;
        Hide(e, s);
        EmployeeCarService.Depart(e);  // in the car: it backs out and drives off (nothing happens if they have no car here)
    }

    /// <summary>Out of the world (at home, or sitting in their car): no body to see, click, bump or steer round.</summary>
    private static void Hide(EmployeeIdentity e, DutyState s)
    {
        if (e.AssignedSlot != null) BreakService.StepOffMachine(e);   // nobody goes home sitting on a machine (a load re-boards drivers)
        var nav = e.GetComponent<AiNavigation>();
        if (nav != null) { nav.CancelSeekPosition(); nav.SetTaskBusy(true); }
        s.hidden = new List<Renderer>();
        foreach (var rend in e.GetComponentsInChildren<Renderer>())
            if (rend != null && rend.enabled) { rend.enabled = false; s.hidden.Add(rend); }
        s.hiddenColliders = new List<Collider>();
        foreach (var col in e.GetComponentsInChildren<Collider>())
            if (col != null && col.enabled) { col.enabled = false; s.hiddenColliders.Add(col); }
        var homeAgent = e.GetComponent<NavMeshAgent>();
        s.agentWasOn = homeAgent != null && homeAgent.enabled;
        if (s.agentWasOn) homeAgent.enabled = false;
    }

    private static void Unhide(EmployeeIdentity e, DutyState s)
    {
        if (s.hidden != null)
            foreach (var rend in s.hidden) if (rend != null) rend.enabled = true;
        s.hidden = null;
        if (s.hiddenColliders != null)
            foreach (var col in s.hiddenColliders) if (col != null) col.enabled = true;
        s.hiddenColliders = null;
        if (s.agentWasOn)
        {
            var back = e.GetComponent<NavMeshAgent>();
            if (back != null) back.enabled = true;   // re-enabled before any warp, so the agent lands where it is put
        }
        s.agentWasOn = false;
    }

    /// <summary>Off any machine and walking: the time clock line and the break room are done on foot.</summary>
    private static void WalkOnFoot(EmployeeIdentity e)
    {
        if (e.AssignedSlot != null) BreakService.StepOffMachine(e);
        var agent = e.GetComponent<NavMeshAgent>();
        if (agent != null && !agent.enabled && e.AssignedSlot == null) agent.enabled = true;
    }

    private static void WarpTo(EmployeeIdentity e, Vector3 at)
    {
        var agent = e.GetComponent<NavMeshAgent>();
        if (agent != null && NavMesh.SamplePosition(at, out var hit, 4f, new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas }))
            at = hit.position;
        e.transform.position = at;
        if (agent != null && agent.isActiveAndEnabled) agent.Warp(at);
    }

    internal static void GoToWork(EmployeeIdentity e)
    {
        var nav = e.GetComponent<AiNavigation>();
        if (nav == null) return;
        nav.CancelSeekPosition();
        nav.SetTaskBusy(false);
        nav.Patrol();
        var machine = BreakService.FindMachineFor(e);
        if (machine != null) nav.SeekEquipment(machine);
    }

    /// <summary>The car has let them out (in a bay, or at the lot entrance): show them there and send them to the time clock.</summary>
    private static void CarArrived(EmployeeIdentity e, Vector3 at)
    {
        if (e == null || !s_states.TryGetValue(e, out var st) || st.phase != Phase.Arriving) return;
        ShowUpAt(e, st, at, GameWeek.Service() != null ? GameWeek.Service().TotalMinutesElapsed : st.since);
    }

    /// <summary>They are here (out of the car, or walked in from the entrance): visible again, off to punch in.</summary>
    private static void ShowUpAt(EmployeeIdentity e, DutyState st, Vector3 at, long now)
    {
        st.arrivalPoint = at;
        s_cameIn[e] = (now, at);
        Unhide(e, st);
        WalkOnFoot(e);
        WarpTo(e, at);
        st.since = now; st.place = -1; st.punchUntil = 0f; st.seekTries = 0;
        st.clock = TimeClock.Nearest(e.transform.position);
        if (st.clock == null) { AfterPunch(e, st, now); return; }   // no break room / clock: straight on, as before
        st.phase = Phase.ToClock;
        var nav = e.GetComponent<AiNavigation>();
        if (nav != null) { nav.CancelSeekPosition(); nav.SetTaskBusy(true); }
    }

    /// <summary>Punched in (or there was no clock): to work if the shift is on, else wait in the break room until it starts.</summary>
    private static void AfterPunch(EmployeeIdentity e, DutyState st, long now)
    {
        if (ShiftClock.ShouldBeWorking(e.Record, now) || BreakRoom.All.Count == 0)
        {
            GoToWork(e);
            s_states.Remove(e);
            return;
        }
        st.phase = Phase.Waiting; st.since = now; st.seekTries = 0; st.room = null; st.spot = null;
    }

    /// <summary>The shift got called off while they were on their way in (schedule changed, sent home): leave again.</summary>
    private static bool ShiftCalledOff(EmployeeIdentity e, DutyState s, long now)
    {
        if (ShiftClock.ShouldBeWorking(e.Record, now + ArriveLeadMinutes + 30)) return false;
        if (s.punchUntil > 0f) ReleaseFromClock(e);
        s.clock?.Leave(e); s.clock = null;
        s.room?.Release(e); s.room = null;
        s.punchUntil = 0f;
        s.phase = Phase.ClockingOut; s.since = now;
        return true;
    }

    private static void AdvanceClock(EmployeeIdentity e, DutyState s, AiNavigation nav, long now)
    {
        if (ShiftCalledOff(e, s, now)) return;
        if (s.clock == null || !s.clock.isActiveAndEnabled || !s.clock.IsUsable)
        {
            if (s.punchUntil > 0f) ReleaseFromClock(e);
            s.clock?.Leave(e);
            s.clock = TimeClock.Nearest(e.transform.position); s.place = -1; s.punchUntil = 0f;
            if (s.clock == null) { AfterPunch(e, s, now); return; }
        }
        if (s.punchUntil <= 0f && now - s.since > ClockGiveUpMinutes)
        {
            Debug.LogWarning($"[ShiftDutyService] {e.Record.employeeName} could not get to the time clock in {ClockGiveUpMinutes} game minutes - going straight to work.");
            s.clock.Leave(e); s.clock = null;
            AfterPunch(e, s, now);
            return;
        }

        if (s.punchUntil > 0f)
        {
            // punchUntil = real seconds of punching left; Advance runs every TickSeconds of real time, and the clock waits while paused
            HoldAtClock(e, s.clock);
            if (Time.timeScale > 0f) s.punchUntil -= TickSeconds;
            if (s.punchUntil > 0f) return;
            ReleaseFromClock(e);
            s.clock.Punched(e);
            s.clock.Leave(e); s.clock = null; s.punchUntil = 0f; s.place = -1;
            Debug.Log($"[ShiftDutyService] {e.Record.employeeName} punched in at {GameWeek.Clock((int)(now % 1440))}.");
            AfterPunch(e, s, now);
            return;
        }

        int place = s.clock.Join(e);
        // The give-up clock only runs while the line is not moving (a 5-real-second punch at 8x is a lot of game time each).
        if (s.place >= 0 && place < s.place) s.since = now;
        Vector3 spot = s.clock.SpotFor(place);
        Vector3 d = SameFloor.Gap(e.transform.position, spot);
        if (e.AssignedSlot != null) WalkOnFoot(e);   // something boarded them on the way: off again, the line is on foot
        // At the front: on the spot, or as close as the floor lets them get (a rail or bin in front of the wall).
        bool atClock = d.sqrMagnitude < 0.8f * 0.8f;
        if (place == 0 && !atClock && d.sqrMagnitude < 1.5f * 1.5f && ++s.seekTries >= 4) atClock = true;   // within reach for a second
        if (place == 0 && atClock)
        {
            s.seekTries = 0;
            nav.CancelSeekPosition();
            HoldAtClock(e, s.clock);   // stop dead first: still coasting at walking speed, the body-language code cancels the clip at once
            s.punchUntil = TimeClock.PunchSeconds;
            s.clock.BeginPunch(e);
            return;
        }
        if (place != s.place || (!nav.IsSeekingTask && d.sqrMagnitude > 0.6f * 0.6f))
        {
            s.place = place;
            nav.CancelSeekPosition();
            nav.SeekPosition(spot, null);
        }
    }

    /// <summary>Punching in: no coasting or sliding (Mr Savage, 2026-12-15: they slid past the clock facing it, "moonwalking"),
    /// face the clock, and step onto the punch spot so the hand reaches the clock.</summary>
    private static void HoldAtClock(EmployeeIdentity e, TimeClock clock)
    {
        var ag = e.GetComponent<NavMeshAgent>();
        if (ag != null && ag.isActiveAndEnabled && ag.isOnNavMesh)
        {
            ag.isStopped = true;
            ag.velocity = Vector3.zero;
            Vector3 d = clock.PunchSpot - e.transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.0004f) ag.Move(Vector3.ClampMagnitude(d, 0.12f));   // a small shuffle each tick, kept on the mesh
        }
        e.transform.rotation = clock.FacingClock;
    }

    private static void ReleaseFromClock(EmployeeIdentity e)
    {
        var ag = e.GetComponent<NavMeshAgent>();
        if (ag != null && ag.isActiveAndEnabled && ag.isOnNavMesh) ag.isStopped = false;
    }

    /// <summary>It burns (2026-12-26): nobody lines up at the clock or sits in the break room. They wait outside with the others, then carry on.</summary>
    private static bool WaitOutFire(EmployeeIdentity e, DutyState s, AiNavigation nav, long now)
    {
        if (!FireService.Evacuating)
        {
            if (s.refuge == null) return false;
            if (now - s.since < 20 && !FireService.WayBack(e)) return true;
            s.refuge = null; s.since = now; s.seekTries = 0; s.place = -1;
            nav.CancelSeekPosition();
            return false;
        }
        if (s.punchUntil > 0f || s.phase == Phase.Waiting && ShiftClock.ShouldBeWorking(e.Record, now)) return false;   // on the clock: FireService takes them
        if (s.refuge == null)
        {
            if (FireService.PlaceOutside(e) is not { } spot) return false;
            s.clock?.Leave(e); s.clock = null;
            s.room?.Release(e); s.room = null; s.spot = null;
            s.refuge = spot; s.seekTries = 0;
            nav.CancelSeekPosition();
        }
        s.since = now;
        if (!nav.IsSeekingTask && s.seekTries < 6 && SameFloor.Gap(e.transform.position, s.refuge.Value).sqrMagnitude > 1f) { s.seekTries++; nav.SeekPosition(s.refuge.Value, null); }
        return true;
    }

    private static void AdvanceWaiting(EmployeeIdentity e, DutyState s, AiNavigation nav, long now)
    {
        if (ShiftClock.ShouldBeWorking(e.Record, now))
        {
            s.room?.Release(e); s.room = null;
            GoToWork(e);
            s_states.Remove(e);
            return;
        }
        if (ShiftCalledOff(e, s, now)) return;
        if (s.room == null || !s.room.isActiveAndEnabled)
        {
            BreakRoom best = null; float bestD = float.MaxValue;
            foreach (var r in BreakRoom.All)
            {
                if (r == null || !r.HasSpots) continue;
                float dd = (r.transform.position - e.transform.position).sqrMagnitude;
                if (dd < bestD) { bestD = dd; best = r; }
            }
            if (best == null || !best.TryTakeSpot(e, e.transform.position, out var spot)) return;   // nowhere to wait: stand where they are
            s.room = best; s.spot = spot; s.seekTries = 0;
            nav.CancelSeekPosition();
            nav.SeekPosition(spot.position, null);
            return;
        }
        if (s.spot != null && !nav.IsSeekingTask && s.seekTries < 6)
        {
            Vector3 d = SameFloor.Gap(e.transform.position, s.spot.position);
            if (d.sqrMagnitude > 1f) { s.seekTries++; nav.SeekPosition(s.spot.position, null); }
        }
    }

    /// <summary>Back to work: shown again at the entrance if they had gone home, then off to work / their machine.</summary>
    private void Return(EmployeeIdentity e, DutyState s)
    {
        if (e == null) return;
        s.clock?.Leave(e); s.clock = null;
        s.room?.Release(e); s.room = null;
        Unhide(e, s);
        if (e.GetComponent<AiNavigation>() == null) return;
        if (s.phase == Phase.Home) WarpTo(e, s.arrivalPoint ?? Exit());
        if (s.phase != Phase.ClockingOut) GoToWork(e);
    }

    private void EndAll(string why)
    {
        Debug.Log($"[ShiftDutyService] Everyone back to work: {why}.");
        foreach (var kv in new List<KeyValuePair<EmployeeIdentity, DutyState>>(s_states)) Return(kv.Key, kv.Value);
        s_states.Clear(); s_cameIn.Clear();
    }

    /// <summary>A shift outside the person's preferred day/night costs -2 morale (Shift Anchor 0, Creature of Habit -4), once, as it starts.</summary>
    private static void ChargeOffPreference(EmployeeIdentity e, long now)
    {
        var r = e.Record;
        if (!ShiftClock.ScheduledWindowAt(r, now, out long from, out _)) return;
        int startDay = (int)(from / 1440) + 1;
        if (r.lastOffPreferenceChargeDay == startDay) return;
        r.lastOffPreferenceChargeDay = startDay;
        float hit = OffPreferenceCost(r, (int)(from % 1440));
        if (hit > 0f) EmployeeMorale.Change(e, -hit, "shift outside their preferred hours");
    }

    /// <summary>What a shift starting at this minute of day costs this person (0 if it suits them).</summary>
    public static float OffPreferenceCost(EmployeeRecord r, int startMinute)
    {
        if (r == null || startMinute < 0 || r.shiftPreference == ShiftPreference.Either) return 0f;
        bool night = GameWeek.IsNightStart(startMinute);
        bool mismatch = (r.shiftPreference == ShiftPreference.Days && night) || (r.shiftPreference == ShiftPreference.Nights && !night);
        return mismatch ? OffPreferenceMorale * EmployeeTraits.HabitFactor(r) : 0f;
    }

    private void OnNewDay(int day)
    {
        BossFile.NewDay(day);
        AwardService.DayEnded(day - 1);   // before the loop below puts the day's counters back to zero
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            var r = e != null ? e.Record : null;
            if (r == null || e.SystemManaged) continue;
            if (r.status == EmploymentStatus.Active || r.status == EmploymentStatus.OnLeave)
            {
                bool scheduled = ShiftClock.IsScheduled(r);
                EmployeeStatSystem.DailyTick(r, r.minutesWorkedToday, r.overtimeMinutesToday, scheduled);
                TraitLife.DayEnded(r);
                EmployeeFeelings.EndOfDay(r);   // before DayEnded: a day off clears the risk it reads
                AccidentService.DayEnded(r, scheduled);
            }
            EmployeeCareer.EndOfDay(r, r.minutesWorkedToday, r.overtimeMinutesToday);
            r.minutesWorkedToday = 0;
            r.overtimeMinutesToday = 0;

            if (r.pendingEffectiveDay >= 0 && day >= r.pendingEffectiveDay)
            {
                r.shiftPlan = r.pendingShiftPlan != null ? r.pendingShiftPlan.Clone() : new ShiftPlan();
                r.pendingShiftPlan = new ShiftPlan();
                r.pendingEffectiveDay = -1;
                SystemsLogWindow.Log($"{r.employeeName}'s new schedule starts today.");
            }
        }
        JobTalkService.NewDay(day);   // raises and quitting, on the morale the day ended with
        HrService.NewDay(day);
        SurveyService.NewDay(day);    // promises fall due, forms are filled in
    }
}
