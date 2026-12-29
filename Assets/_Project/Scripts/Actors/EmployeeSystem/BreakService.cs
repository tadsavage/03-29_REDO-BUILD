using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Labor;
using GameCore.Services;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Breaks (Tad, 2026-12-08). The whole floor crew breaks at the same fixed clock times: in every 8-hour shift a 15-minute break two hours
/// in, a 30-minute lunch four hours in and another 15-minute break six hours in (02:00 / 04:00 lunch / 06:00, 10:00 / 12:00 lunch / 14:00,
/// 18:00 / 20:00 lunch / 22:00). Floor crew = order selectors, receivers, reach truck and dock stocker operators.
///
/// How a worker takes a break:
///  1. At the break time they become "due": they claim no new work (WorkQueueSystem refuses their claims, the selector and receiver
///     drivers stop polling) and finish whatever they are doing. A driver also waits until the machine is parked and empty.
///  2. Free: a driver steps off the machine (it stays where it is), and they walk to a spot in the nearest break room with room.
///  3. They get the FULL break length once they arrive, then go back to work; a driver walks back to the machine they left.
///  - A worker still busy an hour after the break started skips it. A worker who cannot reach the room in 45 game minutes gives up.
///  - No break room placed: nobody leaves the floor, and every crew member loses <see cref="MissedBreakMorale"/> morale per missed break.
///  - HAL's blocks never take breaks (they would change the warehouse the step 1 gate is measuring). <see cref="Enabled"/> turns them off.
///
/// Break state is not saved: a game loaded mid-break simply has everyone back at work; a driver who was off their machine is sent back
/// to a free machine of their kind (see <see cref="SendDriversBackToMachines"/>).
/// </summary>
public class BreakService : MonoBehaviour
{
    public static bool Enabled = true;

    /// <summary>(minute of the day the break starts, length in game minutes).</summary>
    private static readonly (int start, int length)[] Schedule =
    {
        (2 * 60, 15), (4 * 60, 30), (6 * 60, 15),
        (10 * 60, 15), (12 * 60, 30), (14 * 60, 15),
        (18 * 60, 15), (20 * 60, 30), (22 * 60, 15),
    };

    public const float MissedBreakMorale = 5f;
    private const int GiveUpWaitingMinutes = 60;   // still busy this long after the break started: skip it
    private const int GiveUpWalkingMinutes = 45;   // could not reach the room in this long: back to work
    private const int DriverOffMachineGraceMinutes = 20;

    private enum Phase { Due, Walking, Resting, WrappingUp }
    private const int WrapUpMaxMinutes = 15;   // carrying the mug back takes longer than this: it snaps home and they go

    private class BreakState
    {
        public Phase phase;
        public int length;
        public BreakKind kind;        // Coffee / LieDown = the player sent them (SendOnBreak)
        public long since;            // game minute the current phase began
        public long restUntil;
        public BreakRoom room;
        public Transform spot;
        public MHEOperatorSlot machine;   // the machine a driver stepped off
        public int seekTries;
    }

    private static BreakService s_instance;
    private static readonly Dictionary<EmployeeIdentity, BreakState> s_states = new();
    private readonly Dictionary<EmployeeIdentity, long> _driverOffMachineSince = new();

    private SimulationTimeService _clock;
    private WorkQueueSystem _queue;
    private long _lastMinute = -1;
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_states.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("BreakService");
        DontDestroyOnLoad(go);   // the menu scene loads first: the service must outlive it
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => s_states.Clear();   // a new scene = new crew: nobody is on break
        s_instance = go.AddComponent<BreakService>();
    }

    private void OnDestroy()
    {
        if (s_instance == this) s_instance = null;
        s_states.Clear();
    }

    // ── queries used by the rest of the game ──────────────────────────────────────────────────────────────

    /// <summary>True from the moment a break is called for this worker until they are back at work: they take no new work.
    /// ALSO true while the worker is clocking out or off duty (<see cref="ShiftDutyService"/>): every place that hands out work
    /// already asks this, and "not here to take work" is exactly what it means there.</summary>
    public static bool IsOnBreak(EmployeeIdentity e) => e != null && (s_states.ContainsKey(e) || ShiftDutyService.IsOffDuty(e) || AmbulanceService.IsPatient(e) || AccidentService.IsHeld(e) || HrService.IsHeld(e) || CrewStage.IsHeld(e));

    public static bool IsOnBreak(string employeeGuid)
    {
        if (string.IsNullOrEmpty(employeeGuid)) return false;
        if (ShiftDutyService.IsOffDuty(employeeGuid) || AmbulanceService.IsPatient(employeeGuid) || AccidentService.IsHeld(employeeGuid) || HrService.IsHeld(employeeGuid) || CrewStage.IsHeld(employeeGuid)) return true;
        if (s_states.Count == 0) return false;
        foreach (var e in s_states.Keys)
            if (e != null && e.Record != null && e.Record.employeeGuid == employeeGuid) return true;
        return false;
    }

    /// <summary>A real break (not off duty).</summary>
    public static bool IsOnRealBreak(EmployeeIdentity e) => e != null && s_states.ContainsKey(e);

    /// <summary>Ends a worker's break at once (their shift ended mid-break): no walk back, the duty service takes over.</summary>
    public static void EndBreakFor(EmployeeIdentity e)
    {
        if (e == null || s_instance == null || !s_states.TryGetValue(e, out var s)) return;
        s_instance.Finish(e, s, back: false);
    }

    /// <summary>The game minute a worker's break ends, once they are resting (false while still walking there).</summary>
    public static bool TryGetRestEnd(EmployeeIdentity e, out long minute)
    {
        minute = 0;
        if (e == null || !s_states.TryGetValue(e, out var s) || s.phase != Phase.Resting) return false;
        minute = s.restUntil;
        return true;
    }

    /// <summary>Called to a break and not in the room yet.</summary>
    public static bool IsOnTheWayToRest(EmployeeIdentity e) => e != null && s_states.TryGetValue(e, out var s) && (s.phase == Phase.Due || s.phase == Phase.Walking);

    /// <summary>Between jobs: no live task, not on a pick run, not receiving, a driver's machine parked and empty.</summary>
    public static bool IsBetweenJobs(EmployeeIdentity e) => e != null && s_instance != null && s_instance.IsFree(e);

    /// <summary>A driver steps off their machine (it stays where it is) and is set down beside it. Returns the machine (null for a jack or none).</summary>
    public static MHEOperatorSlot StepOffMachine(EmployeeIdentity e)
    {
        var slot = e != null ? e.AssignedSlot : null;
        if (slot == null) return null;
        var machine = slot.IsPalletJack ? null : slot;
        slot.VacateOperator();
        var agent = e.GetComponent<NavMeshAgent>();
        Vector3 beside = slot.transform.position + slot.transform.right * 1.2f;
        var filter = new NavMeshQueryFilter { agentTypeID = agent != null ? agent.agentTypeID : 0, areaMask = NavMesh.AllAreas };
        if (NavMesh.SamplePosition(beside, out var hit, 2.5f, filter) || NavMesh.SamplePosition(e.transform.position, out hit, 3f, filter))
        {
            e.transform.position = hit.position;
            if (agent != null && agent.isActiveAndEnabled) agent.Warp(hit.position);
        }
        e.transform.rotation = Quaternion.Euler(0f, e.transform.eulerAngles.y, 0f);
        return machine;
    }

    /// <summary>"On break (12 min left)" etc. for cards; null when working.</summary>
    public static string Describe(EmployeeIdentity e)
    {
        if (e != null && !s_states.ContainsKey(e) && PorterService.Describe(e) is { } porter) return porter;
        if (e == null || !s_states.TryGetValue(e, out var s) || s_instance == null || s_instance._clock == null) return HangoutService.Describe(e);
        long now = s_instance._clock.TotalMinutesElapsed;
        return s.phase switch
        {
            Phase.Due when s.kind == BreakKind.Coffee => "Going for a coffee after this job",
            Phase.Due when s.kind == BreakKind.LieDown => "Going to lie down after this job",
            Phase.Due when s.kind == BreakKind.Pizza => "Going for pizza after this job",
            Phase.Due => "Break called: finishing current job",
            Phase.Walking => "Walking to the break room",
            Phase.Resting when s.kind == BreakKind.FirstAid => $"Getting over it in the break room ({Mathf.Max(0, (int)(s.restUntil - now))} min left)",
            Phase.Resting when s.kind == BreakKind.Party => "Welcome-back party",
            Phase.Resting when s.kind == BreakKind.Pizza => $"Having pizza ({Mathf.Max(0, (int)(s.restUntil - now))} min left)",
            Phase.WrappingUp => "Putting the coffee mug back",
            _ when s.kind == BreakKind.Coffee => $"Having a coffee ({Mathf.Max(0, (int)(s.restUntil - now))} min left)",
            _ when s.kind == BreakKind.LieDown => $"Lying down ({Mathf.Max(0, (int)(s.restUntil - now))} min left)",
            _ => $"On break ({Mathf.Max(0, (int)(s.restUntil - now))} min left)",
        };
    }

    /// <summary>The player sends one person to the break room: they finish the job in hand, go, and come back. False + a reason
    /// that reads on after their name.</summary>
    public static bool SendOnBreak(EmployeeIdentity e, BreakKind kind, out string why)
    {
        why = null;
        if (s_instance == null || s_instance._clock == null || !Enabled || HalIsPlaying()) why = "can't take a break right now.";
        else if (!IsFloorCrew(e)) why = "doesn't take breaks in the break room.";
        else if (ShiftDutyService.IsOffDuty(e)) why = "is not on the clock.";
        else if (s_states.ContainsKey(e)) why = "is already on a break.";
        else if (!AnyRoom()) why = "has nowhere to rest. Place a Break Room first.";
        if (why != null) return false;
        s_states[e] = new BreakState
        {
            phase = Phase.Due, kind = kind, since = s_instance._clock.TotalMinutesElapsed,
            length = kind switch { BreakKind.LieDown => AccidentRules.LieDownMinutes, BreakKind.FirstAid => AccidentService.FirstAidMinutes, BreakKind.Party or BreakKind.Pizza => AccidentService.PartyMinutes, _ => AccidentRules.CoffeeMinutes }
        };
        return true;
    }

    public static bool AnyRoom()
    {
        foreach (var r in BreakRoom.All) if (r != null && r.HasSpots) return true;
        return false;
    }

    // ── loop ──────────────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.25f;

        // Fetched every tick: the services are rebuilt with each scene, a cached one would be a dead object from the menu.
        ServiceLocator.TryGet(out _clock);
        ServiceLocator.TryGet(out _queue);
        if (_clock == null) return;

        long now = _clock.TotalMinutesElapsed;
        bool active = Enabled && !HalIsPlaying();
        if (!active)
        {
            if (s_states.Count > 0) EndAll("breaks switched off");
            _lastMinute = now;
            return;
        }

        if (_lastMinute < 0 || now < _lastMinute || now - _lastMinute > 24 * 60) _lastMinute = now;   // first tick / loaded save: no catch-up
        for (long m = _lastMinute + 1; m <= now; m++)
        {
            int ofDay = (int)(m % (24 * 60));
            // Unscheduled crew: the fixed clock times. Scheduled crew: breaks timed from their own shift start.
            foreach (var b in Schedule)
                if (b.start == ofDay) CallBreak(b.length, m, null);
            CallShiftBreaks(m);
        }
        _lastMinute = now;

        var keys = new List<EmployeeIdentity>(s_states.Keys);
        foreach (var e in keys) Advance(e, now);

        SendDriversBackToMachines(now);
    }

    private static bool HalIsPlaying()
    {
        var bot = GameCore.Diagnostics.PlaytestBot.Instance;
        return bot != null && bot.Running && !bot.ObserveOnly;
    }

    /// <summary>Breaks for scheduled workers, from their shift start: 15 min at +2 h, the 30 min lunch in the middle, 15 min 2 h 15 m before the end.</summary>
    private void CallShiftBreaks(long m)
    {
        if (EmployeeRegistry.Instance == null) return;
        List<EmployeeIdentity> shortOnes = null, lunches = null;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (!IsFloorCrew(e) || !ShiftClock.IsScheduled(e.Record) || ShiftDutyService.IsOffDuty(e)) continue;
            if (!ShiftClock.ScheduledWindowAt(e.Record, m, out long from, out long to)) continue;
            long at = m - from, len = to - from;
            if (at == 120 || at == len - 135) (shortOnes ??= new()).Add(e);
            else if (at == len / 2 - 15) (lunches ??= new()).Add(e);
        }
        if (shortOnes != null) CallBreak(15, m, shortOnes);
        if (lunches != null) CallBreak(30, m, lunches);
    }

    internal static bool IsFloorCrew(EmployeeIdentity e) => IsFit(e) && IsFloorRole(e.Record.role);

    /// <summary>A real, healthy employee who is not on the way out (any job).</summary>
    internal static bool IsFit(EmployeeIdentity e)
    {
        if (e == null || !e.isActiveAndEnabled || e.Record == null || !e.Record.IsAvailableForWork) return false;
        if (!e.name.StartsWith("Employee_")) return false;   // not the portrait-booth clone
        if (e.GetComponent<EmployeeTerminationWalk>() != null || AccidentService.IsDown(e)) return false;
        return true;
    }

    /// <summary>The jobs that take breaks in the break room and carry accident risk.</summary>
    public static bool IsFloorRole(EmployeeRole role)
    {
        var r = role.Normalize();
        return r == EmployeeRole.OrderSelector || r == EmployeeRole.Receiver
            || r == EmployeeRole.ReachTruckOperator || r == EmployeeRole.DockStockerOperator
            || r == EmployeeRole.Sanitation   // the porter drives a machine now (2026-12-24)
            || r == EmployeeRole.Buyer;   // the Buyer takes her breaks in the break room like everyone else
    }

    private void CallBreak(int length, long now, List<EmployeeIdentity> who)
    {
        var crew = who;
        if (crew == null)
        {
            crew = new List<EmployeeIdentity>();
            if (EmployeeRegistry.Instance != null)
                foreach (var e in EmployeeRegistry.Instance.All)
                    if (IsFloorCrew(e) && !ShiftClock.IsScheduled(e.Record) && !ShiftDutyService.IsOffDuty(e)) crew.Add(e);
        }
        if (crew.Count == 0) return;

        if (!AnyRoom())
        {
            foreach (var e in crew)
            {
                EmployeeMorale.Change(e, -MissedBreakMorale, "missed break: no break room");
                AccidentService.AddRisk(e.Record, AccidentRules.MissedBreak);
                EmployeeFeelings.Add(e, Feeling.Safe, -MoraleRules.MissedBreakHit);
            }
            SystemsLogWindow.LogWarning($"Break time, but there is no break room: {crew.Count} worker(s) kept working and lost {MissedBreakMorale:0} morale. Place a Break Room (Build > Flavor).");
            return;
        }

        foreach (var e in crew)
        {
            if (s_states.TryGetValue(e, out var old))
            {
                if (old.phase == Phase.Due && length >= old.length) { old.length = length; old.since = now; old.kind = BreakKind.Normal; }   // still busy from the last one: this one replaces it
                continue;
            }
            s_states[e] = new BreakState { phase = Phase.Due, length = length, since = now };
        }
        string kind = length >= 30 ? "Lunch" : "Break";
        SystemsLogWindow.Log($"{kind} time ({length} min): {crew.Count} worker(s) finish their current job and head to the break room.");
    }

    private void Advance(EmployeeIdentity e, long now)
    {
        if (!s_states.TryGetValue(e, out var s)) return;
        if (e == null || !IsFloorCrew(e)) { Finish(e, s, back: false); return; }
        var nav = e.GetComponent<AiNavigation>();
        if (nav == null) { Finish(e, s, back: false); return; }

        switch (s.phase)
        {
            case Phase.Due:
                if (now - s.since > GiveUpWaitingMinutes)   // busy all break long: skipped
                {
                    if (s.kind == BreakKind.Normal) AccidentService.AddRisk(e.Record, AccidentRules.MissedBreak);
                    else if (s.kind == BreakKind.Coffee || s.kind == BreakKind.LieDown) SystemsLogWindow.Log($"{e.Record.employeeName} was too busy to {(s.kind == BreakKind.Coffee ? "get that coffee" : "go and lie down")}.");
                    Finish(e, s, back: false);
                    return;
                }
                if (!IsFree(e)) return;
                StartWalk(e, s, nav, now);
                break;

            case Phase.Walking:
                if (now - s.since > GiveUpWalkingMinutes)
                {
                    Debug.LogWarning($"[BreakService] {e.Record.employeeName} could not reach the break room in {GiveUpWalkingMinutes} game minutes - back to work.");
                    Finish(e, s, back: true);
                    return;
                }
                if (!nav.IsSeekingTask)   // someone cancelled the walk (a rebake, a recovery), or it "arrived" far off: ask again
                {
                    var walker = e.GetComponent<NavMeshAgent>();
                    if (walker != null && !walker.isActiveAndEnabled) break;   // agent switched off for now: wait (the 45 min cap still holds)
                    if (++s.seekTries > 4) { Finish(e, s, back: true); return; }
                    Seek(e, s, nav);
                }
                break;

            case Phase.Resting:
                var act = BreakActivity.Get(e);
                if (now >= s.restUntil && !(act != null && act.Shopping))
                {
                    AccidentService.Rested(e, s.kind);
                    // Cigarette out, up from the chair, and the mug goes back where it came from before anyone returns to work.
                    var who = e;
                    if (act != null && act.TryWrapUp(() => OnWrappedUp(who)))
                    {
                        s.phase = Phase.WrappingUp;
                        s.since = now;
                        return;
                    }
                    Finish(e, s, back: true);
                    return;
                }
                var habits = BreakActivity.Get(e);
                if (habits != null && habits.OwnsFacing) break;
                if (s.spot != null)
                {
                    Vector3 f = s.spot.forward; f.y = 0f;
                    if (f.sqrMagnitude > 0.01f) e.transform.rotation = Quaternion.RotateTowards(e.transform.rotation, Quaternion.LookRotation(f), 360f * Time.unscaledDeltaTime);
                }
                break;

            case Phase.WrappingUp:
                if (now - s.since > WrapUpMaxMinutes) Finish(e, s, back: true);   // Finish snaps the mug home
                break;
        }
    }

    private void OnWrappedUp(EmployeeIdentity e)
    {
        if (e == null || !s_states.TryGetValue(e, out var s) || s.phase != Phase.WrappingUp) return;
        Finish(e, s, back: true);
    }

    /// <summary>Between jobs: no live task, not on a pick run, not receiving, and a driver's machine is standing, empty and not on an errand.</summary>
    private bool IsFree(EmployeeIdentity e)
    {
        string guid = e.Record.employeeGuid;
        if (_queue != null && !string.IsNullOrEmpty(guid))
            foreach (var t in _queue.GetAllTasks())
                if (t != null && t.Status == WorkTaskStatus.Assigned && t.AssignedToEmployeeGuid == guid) return false;

        if (MaintenanceService.IsDriving(e)) return false;   // a machine on its way to the shop
        if (CoolingTechs.HasTools(e)) return false;   // on the roof
        if (PorterService.IsBusy(e)) return false;        // finishes the piece in hand and parks the jack first
        if (EquipmentBattery.IsHelper(e)) return false;   // taking a machine to / from a charger

        var selector = e.GetComponent<GameCore.Actors.OrderSelectionTaskDriver>();
        if (selector != null && !selector.IsIdle) return false;
        var receiver = e.GetComponent<GameCore.Actors.ReceivingTaskDriver>();
        if (receiver != null && !receiver.IsIdle) return false;

        var slot = e.AssignedSlot;
        if (slot != null)
        {
            if (slot.IsPalletJack) return !GameCore.Actors.OrderSelectionTaskDriver.IsJackClaimed(slot);
            var battery = slot.GetComponent<EquipmentBattery>();
            if (GameCore.Actors.MheTravel.IsTravelling(slot)) return false;
            if (battery != null && (battery.IsBusy || battery.CarryingPallet || battery.IsMoving)) return false;
        }
        return true;
    }

    private void StartWalk(EmployeeIdentity e, BreakState s, AiNavigation nav, long now)
    {
        // A driver steps off; the machine stays where it is parked. The Buyer gets up from her desk.
        HangoutService.StopFor(e);
        if (e.AssignedSlot != null) s.machine = StepOffMachine(e);
        BreakActivity.Get(e)?.Abort();

        // Nearest room that still has a free spot; all full: the nearest room anyway.
        BreakRoom best = null; float bestD = float.MaxValue; bool bestFree = false;
        foreach (var r in BreakRoom.All)
        {
            if (r == null || !r.HasSpots) continue;
            bool free = r.FreeSpots > 0;
            float d = (r.transform.position - e.transform.position).sqrMagnitude;
            if ((free && !bestFree) || (free == bestFree && d < bestD)) { best = r; bestD = d; bestFree = free; }
        }
        Transform spot = null;
        var body = e.GetComponent<NavMeshAgent>();
        bool found = best != null && s.kind == BreakKind.LieDown && body != null
            && best.TryTakeFloorSpot(e, new NavMeshQueryFilter { agentTypeID = body.agentTypeID, areaMask = body.areaMask }, out spot);
        if (!found) found = best != null && best.TryTakeSpot(e, e.transform.position, out spot);
        if (!found) { Finish(e, s, back: true); return; }

        s.room = best; s.spot = spot;
        s.phase = Phase.Walking; s.since = now; s.seekTries = 0;
        nav.Patrol();   // drops any walk to a machine / waypoint
        Seek(e, s, nav);
    }

    private void Seek(EmployeeIdentity e, BreakState s, AiNavigation nav)
    {
        if (s.spot == null) return;
        nav.CancelSeekPosition();
        nav.SetTaskBusy(true);   // no patrol hijack while walking / resting
        var who = e;
        nav.SeekPosition(s.spot.position, () => OnArrived(who));
    }

    private void OnArrived(EmployeeIdentity e)
    {
        if (e == null || !s_states.TryGetValue(e, out var s) || s.phase != Phase.Walking || _clock == null) return;
        // A false arrival (2026-12-13: a worker whose agent was off, e.g. just out of their car, "arrived" in the yard 30 m away and
        // took the whole break there): not there yet, so keep walking; Advance asks again once the seek has ended.
        if (s.spot != null)
        {
            Vector3 d = SameFloor.Gap(e.transform.position, s.spot.position);
            if (d.magnitude > 2.5f) return;
        }
        long now = _clock.TotalMinutesElapsed;
        s.phase = Phase.Resting;
        s.since = now;
        s.restUntil = now + s.length;
        // Coffee, a smoke, a chair (BreakActivity).
        BreakActivity.For(e)?.BeginBreak(s.room, s.spot, s.kind);
    }

    private void Finish(EmployeeIdentity e, BreakState s, bool back)
    {
        s_states.Remove(e);
        if (s.room != null) s.room.Release(e);
        if (e == null) return;
        BreakActivity.Get(e)?.Abort();   // cigarette gone, mug home, chair free, standing
        var nav = e.GetComponent<AiNavigation>();
        if (nav == null) return;
        if (s.phase == Phase.Due) return;   // never left their work: nothing to undo
        if (back && s.phase != Phase.Walking) LitterService.Discard(e, TrashKind.Garbage);

        nav.CancelSeekPosition();
        nav.SetTaskBusy(false);
        if (!back) { nav.Patrol(); return; }

        // A driver walks back to the machine they left (or another free one of the same kind).
        var machine = s.machine != null && !s.machine.IsOccupied && s.machine.AcceptsOperatorFrom(e) ? s.machine : FindMachineFor(e);
        if (machine != null) { nav.Patrol(); nav.SeekEquipment(machine); return; }
        nav.Patrol();
    }

    private void EndAll(string why)
    {
        Debug.Log($"[BreakService] Ending every break: {why}.");
        foreach (var kv in new List<KeyValuePair<EmployeeIdentity, BreakState>>(s_states)) Finish(kv.Key, kv.Value, back: true);
        s_states.Clear();
    }

    // ── drivers left without a machine (a game saved mid-break) ─────────────────────────────────────────

    private static bool IsDriverRole(EmployeeRole r) => r == EmployeeRole.ReachTruckOperator || r == EmployeeRole.DockStockerOperator;

    internal static MHEOperatorSlot FindMachineFor(EmployeeIdentity e)
    {
        if (e?.Record == null || !IsDriverRole(e.Record.role.Normalize())) return null;
        string kind = e.Record.role.Normalize() == EmployeeRole.ReachTruckOperator ? "REACH TRUCK" : "DOCK STOCKER";
        MHEOperatorSlot best = null; float bestD = float.MaxValue;
        foreach (var b in EquipmentBattery.All)
        {
            if (b == null || b.Slot == null || b.KindName != kind || b.Slot.IsOccupied || !b.Slot.AcceptsOperatorFrom(e)) continue;
            float d = (b.transform.position - e.transform.position).sqrMagnitude;
            if (d < bestD) { bestD = d; best = b.Slot; }
        }
        return best;
    }

    /// <summary>A driver standing on foot (not on break, not walking to a machine, no errand) for <see cref="DriverOffMachineGraceMinutes"/>
    /// while a free machine of their kind stands empty is sent to it. Covers a game saved while drivers were on break.</summary>
    private void SendDriversBackToMachines(long now)
    {
        if (EmployeeRegistry.Instance == null) return;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (!IsFloorCrew(e) || !IsDriverRole(e.Record.role.Normalize())) continue;
            if (IsOnBreak(e)) { _driverOffMachineSince.Remove(e); continue; }   // clocked out, hurt, in a talk or a scene: the machine waits
            // Only someone whose job is driving: a driver the player put on Patrol stays on Patrol.
            var job = e.Record.currentAssignment;
            if (job != EmployeeAssignment.DriveReach && job != EmployeeAssignment.DriveDockstalker) continue;
            var nav = e.GetComponent<AiNavigation>();
            bool offMachine = e.AssignedSlot == null && !s_states.ContainsKey(e) && !EquipmentBattery.IsHelper(e)
                              && nav != null && !nav.IsSeekingEquipment && !nav.IsSeekingTask;
            if (!offMachine) { _driverOffMachineSince.Remove(e); continue; }
            if (!_driverOffMachineSince.TryGetValue(e, out long since)) { _driverOffMachineSince[e] = now; continue; }
            if (now - since < DriverOffMachineGraceMinutes) continue;
            _driverOffMachineSince.Remove(e);
            var machine = FindMachineFor(e);
            if (machine != null) nav.SeekEquipment(machine);
        }
    }
}
