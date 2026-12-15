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
    public const int WalkOutGiveUpMinutes = 40;
    public const float OffPreferenceMorale = 2f;

    private enum Phase { ClockingOut, WalkingOut, Home, Arriving }

    /// <summary>Game minutes a car may take to bring someone in before they simply appear at the entrance.</summary>
    private const int ArriveGiveUpMinutes = 120;

    private class DutyState
    {
        public Phase phase;
        public long since;
        public int seekTries;
        public List<Renderer> hidden;
        public List<Collider> hiddenColliders;   // switched off with the body: a worker who is "gone home" is not there to click, bump or steer round
        public bool agentWasOn;
        public Vector3? arrivalPoint;  // where the car let them out (Phase.Arriving -> Home -> Return)
    }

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
    private static void ResetStatics() { s_instance = null; s_states.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("ShiftDutyService");
        DontDestroyOnLoad(go);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) =>
        {
            s_states.Clear();
            if (s_instance != null) { s_instance._lastMinute = -1; s_instance._lastDay = -1; s_instance._lastHour = -1; s_instance._startArrivalsDone = false; }
        };
        s_instance = go.AddComponent<ShiftDutyService>();
    }

    private void OnDestroy()
    {
        if (s_instance == this) s_instance = null;
        s_states.Clear();
    }

    // ── queries ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Clocking out, walking out or at home: takes no new work.</summary>
    public static bool IsOffDuty(EmployeeIdentity e) => e != null && s_states.ContainsKey(e);

    public static bool IsOffDuty(string employeeGuid)
    {
        if (string.IsNullOrEmpty(employeeGuid) || s_states.Count == 0) return false;
        foreach (var e in s_states.Keys)
            if (e != null && e.Record != null && e.Record.employeeGuid == employeeGuid) return true;
        return false;
    }

    /// <summary>Gone home (hidden at the entrance).</summary>
    public static bool IsHome(EmployeeIdentity e) => e != null && s_states.TryGetValue(e, out var s) && s.phase == Phase.Home;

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
        if (r.role == EmployeeRole.Buyer)
        {
            start = 9 * 60;
            for (int d = 0; d < 7; d++) plan.SetStart(d, d >= 1 && d <= 5 ? start : ShiftPlan.Off);
        }
        r.shiftPlan = plan;
        r.pendingShiftPlan = new ShiftPlan();
        r.pendingEffectiveDay = -1;
        var days7 = new System.Collections.Generic.List<string>();
        for (int d = 0; d < 7; d++) if (plan.StartOn(d) >= 0) days7.Add(GameWeek.Short[d]);
        SystemsLogWindow.Log($"{r.employeeName} gets a default shift: {GameWeek.Clock(start)} - {GameWeek.Clock(start + plan.LengthMinutes)}, {string.Join(" ", days7)}. Change it in the Shift Manager (key 5).");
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
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.25f;

        ServiceLocator.TryGet(out _clock);
        if (_clock == null || EmployeeRegistry.Instance == null) return;
        long now = _clock.TotalMinutesElapsed;
        int day = _clock.Day, hour = _clock.Hour;

        // Every record gets traits / a preference the first time it is seen (old saves, new hires).
        foreach (var e in EmployeeRegistry.Instance.All)
            if (e != null && e.Record != null && !e.Record.traitsRolled) EmployeeTraits.EnsureRolled(e.Record);

        // ...and a default shift if they have none (new hires, old saves), so nobody works around the clock.
        // Not during HAL blocks: HAL's crews stay on the old around-the-clock rule.
        if (Active)
            foreach (var e in EmployeeRegistry.Instance.All)
                if (ShiftManagerPanel.IsScheduleable(e) && !ShiftClock.IsScheduled(e.Record)) AssignDefaultShift(e.Record);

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
                    if (ShiftClock.InOvertime(r, m)) r.overtimeMinutesToday++;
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

        // ── hour change: drift + wavering trait ──
        if (_lastHour < 0) _lastHour = hour;
        if (hour != _lastHour)
        {
            _lastHour = hour;
            foreach (var e in EmployeeRegistry.Instance.All)
            {
                var r = e != null ? e.Record : null;
                if (r == null || r.status != EmploymentStatus.Active || e.SystemManaged) continue;
                EmployeeMorale.HourlyDrift(r);
                EmployeeTraits.UpdateWaver(r, e);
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
                if (!BreakService.IsFloorCrew(e) || e.SystemManaged || s_states.ContainsKey(e)) continue;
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
            if (!BreakService.IsFloorCrew(e))
            {
                if (e != null && s_states.TryGetValue(e, out var stale)) { Return(e, stale); s_states.Remove(e); }
                continue;
            }
            var r = e.Record;
            bool should = ShiftClock.ShouldBeWorking(r, now);
            bool away = s_states.TryGetValue(e, out var st);
            if (!should && !away)
            {
                s_states[e] = new DutyState { phase = Phase.ClockingOut, since = now };
                clockedOut++;
            }
            else if (should && away && st.phase != Phase.Arriving)
            {
                if (st.phase == Phase.Home)
                {
                    clockedIn++;
                    // Shift starts: they drive in. The car parks (or drops them at the lot entrance) and calls back.
                    var who = e;
                    if (EmployeeCarService.TryArrive(e, at => CarArrived(who, at)))
                    {
                        st.phase = Phase.Arriving; st.since = now;
                        continue;
                    }
                }
                Return(e, st);
                s_states.Remove(e);
            }
            if (should) ChargeOffPreference(e, now);
        }
        if (clockedOut > 0) SystemsLogWindow.Log($"Shift change: {clockedOut} worker(s) clock out and head home.");
        if (clockedIn > 0) SystemsLogWindow.Log($"Shift change: {clockedIn} worker(s) clock in.");

        foreach (var e in new List<EmployeeIdentity>(s_states.Keys)) Advance(e, now);
    }

    private static bool HalIsPlaying()
    {
        var bot = GameCore.Diagnostics.PlaytestBot.Instance;
        return bot != null && bot.Running && !bot.ObserveOnly;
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
        var nav = e.GetComponent<AiNavigation>();
        if (nav == null) { GoHome(e, s); return; }

        switch (s.phase)
        {
            case Phase.ClockingOut:
                if (BreakService.IsOnRealBreak(e)) BreakService.EndBreakFor(e);
                if (now - s.since < ClockOutGiveUpMinutes && !BreakService.IsBetweenJobs(e)) return;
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
        Vector3 target = EmployeeCarService.TryGetParkedCar(e, out var car) ? car.DoorPoint() : Exit();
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
            if (!BreakService.IsFloorCrew(e) || e.SystemManaged || s_states.ContainsKey(e)) continue;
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
        var nav = e.GetComponent<AiNavigation>();
        if (nav != null) { nav.CancelSeekPosition(); nav.SetTaskBusy(true); }
        s.hidden = new List<Renderer>();
        foreach (var rend in e.GetComponentsInChildren<Renderer>())
            if (rend != null && rend.enabled) { rend.enabled = false; s.hidden.Add(rend); }
        // Not just invisible: out of the world. No collider to click or bump, no nav agent for others to steer round.
        s.hiddenColliders = new List<Collider>();
        foreach (var col in e.GetComponentsInChildren<Collider>())
            if (col != null && col.enabled) { col.enabled = false; s.hiddenColliders.Add(col); }
        var homeAgent = e.GetComponent<NavMeshAgent>();
        s.agentWasOn = homeAgent != null && homeAgent.enabled;
        if (s.agentWasOn) homeAgent.enabled = false;
        EmployeeCarService.Depart(e);  // in the car: it backs out and drives off (nothing happens if they have no car here)
    }

    /// <summary>The car has let them out (in a bay, or at the lot entrance): show them there and send them to work.</summary>
    private static void CarArrived(EmployeeIdentity e, Vector3 at)
    {
        if (e == null || !s_states.TryGetValue(e, out var st) || st.phase != Phase.Arriving) return;
        st.phase = Phase.Home;
        st.arrivalPoint = at;
        if (s_instance != null) s_instance.Return(e, st);
        s_states.Remove(e);
    }

    /// <summary>Back to work: shown again at the entrance if they had gone home, then off to work / their machine.</summary>
    private void Return(EmployeeIdentity e, DutyState s)
    {
        if (e == null) return;
        if (s.hidden != null)
            foreach (var rend in s.hidden) if (rend != null) rend.enabled = true;
        s.hidden = null;
        if (s.hiddenColliders != null)
            foreach (var col in s.hiddenColliders) if (col != null) col.enabled = true;
        s.hiddenColliders = null;
        if (s.agentWasOn)
        {
            var back = e.GetComponent<NavMeshAgent>();
            if (back != null) back.enabled = true;   // re-enabled before the warp below, so the agent lands on the entrance
        }
        s.agentWasOn = false;

        var nav = e.GetComponent<AiNavigation>();
        if (nav == null) return;
        if (s.phase == Phase.Home)
        {
            Vector3 at = s.arrivalPoint ?? Exit();
            var agent = e.GetComponent<NavMeshAgent>();
            if (agent != null && NavMesh.SamplePosition(at, out var hit, 4f, new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas }))
                at = hit.position;
            e.transform.position = at;
            if (agent != null && agent.isActiveAndEnabled) agent.Warp(at);
        }
        if (s.phase != Phase.ClockingOut)
        {
            nav.CancelSeekPosition();
            nav.SetTaskBusy(false);
            nav.Patrol();
            var machine = BreakService.FindMachineFor(e);
            if (machine != null) nav.SeekEquipment(machine);
        }
    }

    private void EndAll(string why)
    {
        Debug.Log($"[ShiftDutyService] Everyone back to work: {why}.");
        foreach (var kv in new List<KeyValuePair<EmployeeIdentity, DutyState>>(s_states)) Return(kv.Key, kv.Value);
        s_states.Clear();
    }

    /// <summary>A shift outside the person's preferred day/night costs -2 morale (Flexible 0, Creature of Habit -4), once, as it starts.</summary>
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
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            var r = e != null ? e.Record : null;
            if (r == null || e.SystemManaged) continue;
            if (r.status == EmploymentStatus.Active || r.status == EmploymentStatus.OnLeave)
            {
                bool scheduled = ShiftClock.IsScheduled(r);
                EmployeeStatSystem.DailyTick(r, r.minutesWorkedToday, r.overtimeMinutesToday, scheduled);
                EmployeeTraits.DailyGrowth(r, e);
            }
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
    }
}
