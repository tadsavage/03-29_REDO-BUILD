using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameCore.Actors;
using GameCore.Economy;
using GameCore.Labor;
using GameCore.Services;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>Saved in <see cref="SaveData"/>.maintenance. The machines' own damage is saved with the machines.</summary>
[Serializable] public class MaintenanceState { public int pmDays = MaintenanceRules.DefaultPmDays; }

/// <summary>
/// The mechanics (2026-12-24): who fixes what and when. One of them walks over with a cart, gets a dead machine going again, drives it into a bay of the
/// shop, works on it, drives it out. A repair under way is not saved: after a load the machine is broken again, but its parts stay paid.
/// The mechanic from outside is in MaintenanceService.Outside.cs. Numbers: <see cref="MaintenanceRules"/>.
/// </summary>
public partial class MaintenanceService : MonoBehaviour
{
    private const int RetryMinutes = 20;          // could not get to it: something else first
    private const float DriveSpeed = 1.5f, MaxOff = 0.5f, Beside = 2.9f;

    private enum Step { Going, Reviving, Driving, Working, Leaving }

    private sealed class Job
    {
        public MachineCondition m; public EmployeeIdentity e; public FixJob what; public MaintenanceShop shop; public MaintenanceShop.Bay bay;
        public CrewStage.Part part; public Coroutine run; public GameObject props; public Transform cart, wrench;
        public Step step; public long done;
        public bool aboard, over, stuck;          // over = called off while it drives: the drive ends itself, then the job
    }

    private static MaintenanceService s_instance;
    private static MaintenanceState s_state = new();
    private static readonly List<Job> s_jobs = new();
    private static readonly HashSet<MachineCondition> s_pmNow = new();
    private static readonly HashSet<MachineCondition> s_repairNow = new();     // damaged but running, the player wants it repaired
    private static readonly Dictionary<MachineCondition, long> s_later = new();
    private static readonly Dictionary<MaintenanceShop, Job> s_door = new();   // one machine at a time through a shop's door
    private static MachineCondition s_first;
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_state = new(); s_jobs.Clear(); Forget(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("MaintenanceService");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<MaintenanceService>();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => Restore(null);
    }

    private static void Forget() { s_repairNow.Clear(); s_pmNow.Clear(); s_later.Clear(); s_door.Clear(); s_first = null; }

    // ── for the window, the cards and the save ────────────────────────────────────────────────────────────

    public static bool Active => AccidentService.Active;
    public static int PmDays { get => s_state.pmDays; set => s_state.pmDays = value; }
    public static MaintenanceState Capture() => new() { pmDays = s_state.pmDays };

    /// <summary>Everybody drops what they do. Null = nothing saved: the normal settings.</summary>
    public static void Restore(MaintenanceState saved)
    {
        if (s_instance != null) s_instance.StopAllCoroutines();
        foreach (var j in s_jobs.ToArray()) { MheTravel.ForceEnd(j.m, s_instance); if (j.props != null) Destroy(j.props); if (j.bay != null) j.bay.In = null; if (j.e != null) ToolHands.For(j.e).Done(); }
        s_jobs.Clear(); Forget(); OutsideGone(true);
        s_state = saved ?? new MaintenanceState();
    }

    public static IEnumerable<EmployeeIdentity> Staff() => EmployeeRegistry.Instance == null ? Enumerable.Empty<EmployeeIdentity>()
        : EmployeeRegistry.Instance.All.Where(e => e != null && e.Record != null && e.Record.role == EmployeeRole.Mechanic && !e.SystemManaged);

    public static bool IsWorking(EmployeeIdentity e) { foreach (var j in s_jobs) if (j.e == e) return true; return false; }
    /// <summary>On a machine right now: nobody calls them off it, that would leave it in the middle of the floor.</summary>
    public static bool IsDriving(EmployeeIdentity e) { foreach (var j in s_jobs) if (j.e == e) return j.aboard; return false; }

    /// <summary>Why none of our own can come, null when one can.</summary>
    public static string WhyNoMechanic()
    {
        if (MaintenanceShop.All.Count == 0) return "There is no maintenance shop. Build > Break room & offices.";
        var all = Staff().ToList();
        if (all.Count == 0) return "You have no mechanic. Hire one: Staff > Hiring.";
        return all.Any(HrService.OnTheClock) ? null : "No mechanic is on shift right now.";
    }

    /// <summary>A PM out of turn, as soon as the machine has nothing to do.</summary>
    public static bool PmNow(MachineCondition m) => m != null && !m.OutOfService && WhyNoMechanic() == null && s_pmNow.Add(m);
    public static bool PmAsked(MachineCondition m) => s_pmNow.Contains(m);

    /// <summary>Our own mechanic repairs it: a broken one goes to the front of the line, a damaged one comes in when it is free.</summary>
    public static bool AskRepair(MachineCondition m)
    {
        if (m == null || WhyNoMechanic() != null) return false;
        if (m.State == MachineState.Broken) { RepairNext(m); return true; }
        if (m.State != MachineState.Working || m.Damage <= 0f) return false;
        s_repairNow.Add(m); s_pmNow.Add(m);
        return true;
    }
    public static bool RepairAsked(MachineCondition m) => m != null && (s_repairNow.Contains(m) || IsNext(m));

    /// <summary>To the front of the line.</summary>
    public static void RepairNext(MachineCondition m) { s_first = m; s_later.Remove(m); }
    public static bool IsNext(MachineCondition m) => m != null && s_first == m;

    /// <summary>What is happening to it, in one line.</summary>
    public static string Status(MachineCondition m)
    {
        var j = s_jobs.Find(x => x.m == m);
        if (j != null && j.e != null)
        {
            string who = j.e.Record.employeeName;
            return j.step switch
            {
                Step.Going => $"{who} is on the way.",
                Step.Reviving => $"{who} is getting it to move.",
                Step.Driving => $"{who} is driving it to the shop.",
                Step.Working => $"{who} is working on it, done around {GameWeek.Clock((int)(j.done % 1440))}.",
                _ => "All done. Coming out of the shop."
            };
        }
        if (m.State == MachineState.OutsideOrdered) return OutsideStatus(m);
        if (m.State == MachineState.Broken)
            return WhyNoMechanic() ?? (IsNext(m) ? "First in line: a mechanic comes as soon as one is free." : FreeBay(m, out _) == null ? "Waiting for a free bay." : "A mechanic comes as soon as one is free.");
        if (m.OutOfService) return m.Words() + ".";
        if (PmAsked(m)) return WhyNoMechanic() ?? "PM as soon as it has nothing to do.";
        if (PmDays <= 0) return "No PMs planned.";
        long left = m.LastPm + PmDays * 1440L - GameWeek.NowMinute;
        return left > 0 ? $"Next PM in {Mathf.Max(1, Mathf.CeilToInt(left / 1440f))} day{(left > 1440 ? "s" : "")}." : $"PM overdue{(left < -1440 ? $" by {-left / 1440} days" : "")}." + (WhyNoMechanic() is { } why ? " " + why : "");
    }

    // ── whose turn ────────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        for (int i = s_jobs.Count - 1; i >= 0; i--)
        {
            if (i >= s_jobs.Count) continue;
            var j = s_jobs[i];
            bool lost = j.m == null || !j.m.isActiveAndEnabled || j.e == null || (j.part != null && j.part.Over) || (j.aboard && j.m.Battery.Slot.CurrentOperator != j.e)
                        || (j.bay != null && j.bay.Gone);
            if (lost && !j.over) CallOff(j);
        }
        _tick -= Time.deltaTime;
        if (_tick > 0f) return;
        _tick = 0.5f;
        if (GameWeek.Service() == null || ShiftDutyService.Loading || !Active) return;
        s_pmNow.RemoveWhere(m => m == null || m.OutOfService);
        if (s_first == null || (s_first.State != MachineState.Broken && !s_jobs.Exists(j => j.m == s_first))) s_first = null;
        Outside(GameWeek.NowMinute);
        if (MaintenanceShop.All.Count == 0) return;
        foreach (var e in Staff().ToList())
            if (!IsWorking(e) && HrService.OnTheClock(e) && CrewStage.Available(e) && BreakService.IsBetweenJobs(e)) Next(e);
    }

    /// <summary>What this mechanic does next, the nearest of what is most urgent.</summary>
    private void Next(EmployeeIdentity e)
    {
        long now = GameWeek.NowMinute;
        var line = new List<(int turn, float far, MachineCondition m)>();
        foreach (var m in MachineCondition.All)
        {
            if (m == null || m.Battery == null || m.Battery.Slot == null || s_jobs.Exists(j => j.m == m) || (s_later.TryGetValue(m, out long at) && now < at)) continue;
            int turn = MaintenanceRules.Turn(m == s_first, m.State, m.State == MachineState.Broken && InTheWay(m), WantsPm(m, now));
            if (turn >= 0) line.Add((turn, SameFloor.Gap(e.transform.position, m.transform.position).sqrMagnitude, m));
        }
        foreach (var (_, _, m) in line.OrderBy(x => x.turn).ThenBy(x => x.far))
            if (Begin(m, e)) return;
    }

    private static bool InTheWay(MachineCondition m)
    {
        Vector3 at = m.Battery.BodyCentre;
        return MaintenanceRules.InTheWay(MheTravel.IsHoldingUp(m.Battery.Slot, 1f), GameCore.Actors.AisleFlow.IsInAisle(at), LaneNamingService.TryGetSlot(SceneLookup.Grid.WorldToCell(at), out _));
    }

    private static bool WantsPm(MachineCondition m, long now)
    {
        if (m.State != MachineState.Working || (!PmAsked(m) && !MaintenanceRules.PmDue(PmDays, m.LastPm, now))) return false;
        var b = m.Battery;
        int others = MachineCondition.All.Count(o => o != null && o != m && o.Kind == m.Kind && !o.OutOfService);
        return MaintenanceRules.MayTakeForPm(b.IsBusy || b.OnOwnTrip || b.NeedsCharge || MheTravel.IsTravelling(b.Slot), b.CarryingPallet, others, others == 0 && WorkWaiting(m.Kind));
    }

    private static bool WorkWaiting(MachineKind k)
    {
        var role = k switch { MachineKind.ReachTruck => EmployeeRole.ReachTruckOperator, MachineKind.DockStocker => EmployeeRole.DockStockerOperator, _ => EmployeeRole.OrderSelector };
        if (ServiceLocator.TryGet(out WorkQueueSystem queue) && queue != null)
            foreach (var t in queue.GetAllTasks())
                if (t.RequiredRole == role && !t.AnyRole && t.Status is WorkTaskStatus.Open or WorkTaskStatus.Available) return true;
        return k == MachineKind.DockStocker && TruckController.ActiveTrucks().Any(t => t.DockedAt != null);   // unloading is no task in the queue
    }

    /// <summary>The bay it stands in already, else one that nobody has and nothing stands in.</summary>
    private static MaintenanceShop.Bay FreeBay(MachineCondition m, out MaintenanceShop shop)
    {
        MaintenanceShop.Bay best = null; shop = null; float near = float.MaxValue;
        foreach (var s in MaintenanceShop.All)
            foreach (var b in s.Bays)
            {
                if (b.In != null && b.In != m) continue;
                if (StandsIn(m, b)) { shop = s; return b; }
                if (MachineCondition.All.Any(o => o != null && o != m && StandsIn(o, b))) continue;
                float d = (b.Approach - m.transform.position).sqrMagnitude;
                if (d < near) { near = d; best = b; shop = s; }
            }
        return best;
    }
    private static bool StandsIn(MachineCondition m, MaintenanceShop.Bay b) => SameFloor.Gap(m.transform.position, b.Centre).magnitude < 1.5f;

    // ── one job ───────────────────────────────────────────────────────────────────────────────────────────

    private bool Begin(MachineCondition m, EmployeeIdentity e)
    {
        var bay = FreeBay(m, out var shop);
        if (bay == null) return false;
        var spot = StandsIn(m, bay) ? CrewStage.Reachable(e, bay.MechanicSpot, 1.5f) : SpotBeside(m, e);
        if (spot == null) { Later(m); return false; }
        var j = new Job { m = m, e = e, what = m.State == MachineState.Broken || s_repairNow.Contains(m) ? FixJob.Repair : FixJob.Pm, bay = bay, shop = shop };
        if (!Stage(j, spot.Value, "Off to fix a machine")) return false;
        s_pmNow.Remove(m); s_repairNow.Remove(m);
        m.Mechanic = e; bay.In = m;
        if (m.State == MachineState.Working)
        {
            m.SetState(MachineState.Limping);             // taken: nobody starts anything with it. It has no damage of a hundred, so it does not crawl
            m.Battery.StepOffBroken();
        }
        MakeProps(j);
        ToolHands.For(e).Push(j.cart);
        s_jobs.Add(j);
        j.run = StartCoroutine(Run(j));
        return true;
    }

    private IEnumerator Run(Job j)
    {
        var m = j.m;
        while (!j.part.There) yield return null;
        if (!CloseEnough(j)) { Later(m); End(j); yield break; }
        Say(j.e, j.what == FixJob.Pm ? MaintenanceLines.Pm : MaintenanceLines.Broken);
        bool onSite = false;
        if (!StandsIn(m, j.bay))
        {
            if (m.State == MachineState.Broken || m.State == MachineState.Finishing) { j.step = Step.Reviving; yield return Work(j, MaintenanceRules.LimpMinutes); }
            j.step = Step.Driving;
            while (Taken(j)) yield return null;           // somebody else is on their way in or out
            s_door[j.shop] = j;
            bool there = false;
            for (int i = 0; i < 2 && !there && !j.over; i++) yield return DriveIn(j, ok => there = ok);
            if (j.over) { End(j); yield break; }
            OpenDoor(j);
            BreakService.StepOffMachine(j.e); j.aboard = false;
            onSite = !there;
            if (onSite)
            {
                Debug.LogWarning($"[MaintenanceService] {m.name} did not get into the shop - it is fixed where it stands.");
                j.bay.In = null; j.bay = null;
            }
        }
        m.SetState(onSite ? MachineState.FixedOnSite : MachineState.InBay);
        yield return null;
        var spot = onSite ? SpotBeside(m, j.e) : CrewStage.Reachable(j.e, j.bay.MechanicSpot, 1.5f) ?? SpotBeside(m, j.e);
        yield return Restage(j, spot);
        if (j.stuck) { Later(m); End(j); yield break; }
        if (!m.Paid && ServiceLocator.TryGet(out MoneyService money) && money != null)
        {
            m.Paid = true;
            Pay(money, j.what == FixJob.Pm ? MaintenanceRules.Parts(m.Kind, j.what) : MaintenanceRules.RepairParts(m.Kind, m.Damage), "Machine parts");
        }
        j.step = Step.Working;
        yield return Work(j, MaintenanceRules.BayMinutes(m.Kind, j.what, j.e.Record.skillLevel, onSite));
        m.Mend();
        GrowthService.Award(j.e, j.what == FixJob.Pm ? GrowthRules.Checkup : GrowthRules.Repair);
        Say(j.e, MaintenanceLines.Done);
        SystemsLogWindow.Log($"{j.e.Record.employeeName} {(j.what == FixJob.Pm ? "did the PM on" : "fixed")} {m.Battery.Label}.");
        if (!onSite)
        {
            j.step = Step.Leaving;
            while (Taken(j)) yield return null;
            s_door[j.shop] = j;
            yield return DriveOut(j);
        }
        End(j);
    }

    /// <summary>A stage of its own for every place they stand and work: the crew system keeps everybody else's hands off them meanwhile.</summary>
    private static bool Stage(Job j, Vector3 spot, string what)
    {
        j.part = new CrewStage.Part { e = j.e, spot = spot, look = () => j.m != null ? j.m.Battery.BodyCentre : j.e.transform.position + j.e.transform.forward, what = what, minutes = 100000, patience = 5 };
        if (CrewStage.Join(j.part)) return true;
        j.part = null;
        return false;
    }

    private IEnumerator Restage(Job j, Vector3? spot)
    {
        j.stuck = spot == null;
        if (spot != null && j.part != null) CrewStage.MoveTo(j.part, spot.Value);   // on foot all the time: it stood in the bay already
        else for (float t = 0f; spot != null && !Stage(j, spot.Value, "Fixing a machine"); t += Time.deltaTime)
        {
            if (t > 4f) { j.stuck = true; yield break; }
            yield return null;
        }
        if (j.stuck) yield break;
        while (!j.part.There) yield return null;
        j.stuck = !CloseEnough(j);
    }

    private IEnumerator Work(Job j, int minutes)
    {
        j.done = GameWeek.NowMinute + minutes;
        var who = j.e.transform;
        j.cart.SetPositionAndRotation(who.position + who.right * 0.75f - who.forward * 0.1f, who.rotation);
        j.cart.gameObject.SetActive(true); j.wrench.gameObject.SetActive(true);
        ToolHands.For(j.e).Wrench(j.wrench);
        float sound = 0.5f, line = Random.Range(8f, 20f);
        while (GameWeek.NowMinute < j.done)
        {
            sound -= Time.deltaTime; line -= Time.deltaTime;
            if (sound <= 0f) { sound = Random.Range(2.5f, 5f); Sound(Random.value < 0.7f ? "Ratchet" : "Hammer", who.position); }
            if (line <= 0f) { line = Random.Range(25f, 60f); Say(j.e, MaintenanceLines.Working); }
            yield return null;
        }
        ToolHands.For(j.e).Done();
        j.wrench.gameObject.SetActive(false);
    }

    // ── driving ───────────────────────────────────────────────────────────────────────────────────────────

    private static bool Taken(Job j) => s_door.TryGetValue(j.shop, out var o) && o != j && s_jobs.Contains(o);
    private static void OpenDoor(Job j) { if (j.shop != null && s_door.TryGetValue(j.shop, out var o) && o == j) s_door.Remove(j.shop); }

    private static bool Board(Job j)
    {
        var slot = j.m.Battery.Slot;
        if (slot.CurrentOperator == j.e) return true;
        ToolHands.For(j.e).Done();
        j.cart.gameObject.SetActive(false); j.wrench.gameObject.SetActive(false);
        var part = j.part; j.part = null;
        CrewStage.Leave(part, false);
        slot.AssignOperator(j.e);
        if (slot.CurrentOperator != j.e) return false;
        slot.GetComponent<AiNavigation>()?.GoIdleKeepOperator();   // no round of its own
        j.aboard = true;
        return true;
    }

    private static IEnumerator DriveIn(Job j, Action<bool> done)
    {
        if (!Board(j)) { done(false); yield break; }
        var m = j.m; var t = m.transform; var bay = j.bay;
        m.SetState(MachineState.Limping);
        bool ok = false;
        yield return MheTravel.Leg(t, bay.Approach, "shop", r => ok = r, abort: () => j.over, driver: s_instance);
        if (!ok || j.over || Off(t, bay.Approach) > 1.2f) { done(false); yield break; }
        yield return MheTravel.Turn(t, bay.Route[0] - t.position);
        foreach (var p in bay.Route)
        {
            if (j.over) yield break;
            if (Off(t, p) > 0.3f) yield return MheTravel.Turn(t, p - t.position);
            yield return MheTravel.Straight(t, p, DriveSpeed);
            if (t == null || Off(t, p) > MaxOff) { done(false); yield break; }
        }
        if (j.over) yield break;
        yield return MheTravel.Turn(t, bay.Facing);
        done(true);
    }

    private static IEnumerator DriveOut(Job j)
    {
        if (!Board(j)) yield break;
        var t = j.m.transform;
        for (int i = j.bay.Route.Length - 2; i >= -1 && !j.over; i--)
        {
            var p = i >= 0 ? j.bay.Route[i] : j.bay.Approach;
            var way = p - t.position; way.y = 0f;
            // backwards the way it came in: no turning round in a small shop
            if (way.magnitude > 0.3f && Vector3.Angle(-t.forward, way) > 5f) yield return MheTravel.Turn(t, -way);
            yield return MheTravel.Straight(t, p, DriveSpeed);
            if (t == null) yield break;
        }
        // not left standing in front of the door, nor on the nearest floor to it: two of them there once shut the way to the shop
        if (j.over || Off(t, j.bay.Approach) > MaxOff) yield break;
        if (!MheParking.TryFindIdleSpot(j.m.Battery, out var spot) && !MheParking.TryFindIdleSpotNear(j.m.Battery, j.bay.Approach, MheParking.ParkRadius, out spot, true)) yield break;
        bool there = false;
        yield return MheTravel.Leg(t, spot.Pos, "shop", r => there = r, abort: () => j.over, driver: s_instance);
        if (there && !j.over && t != null) yield return MheTravel.Turn(t, spot.Forward);
    }

    private static float Off(Transform t, Vector3 p) { if (t == null) return 99f; var d = p - t.position; d.y = 0f; return d.magnitude; }

    // ── the end of it ─────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Shift over, hurt, fired, machine or shop sold. A machine on the move stops by itself first (its driving must not be cut off half way).</summary>
    private static void CallOff(Job j)
    {
        j.over = true;
        if (!j.aboard) { End(j); return; }
        if (j.e != null && j.m != null && j.m.Battery.Slot.CurrentOperator == j.e) BreakService.StepOffMachine(j.e);
    }

    private static void End(Job j)
    {
        if (!s_jobs.Remove(j)) return;
        if (j.run != null && !j.aboard && s_instance != null) s_instance.StopCoroutine(j.run);
        if (j.props != null) Destroy(j.props);
        OpenDoor(j);
        if (j.bay != null && j.bay.In == j.m) j.bay.In = null;
        if (j.e != null)
        {
            ToolHands.For(j.e).Done();
            if (j.part != null) CrewStage.Leave(j.part);
            else if (j.m != null && j.m.Battery.Slot.CurrentOperator == j.e) BreakService.StepOffMachine(j.e);
            if (j.part == null && BreakService.IsFit(j.e) && !ShiftDutyService.IsOffDuty(j.e)) ShiftDutyService.GoToWork(j.e);
        }
        if (j.m == null) return;
        j.m.Mechanic = null;
        if (j.m.State == MachineState.OutsideOrdered) return;
        j.m.SetState(j.m.ForksOff ? MachineState.Broken : MaintenanceRules.Unfinished(j.m.Damage));
        if (!j.m.OutOfService) j.m.Battery.CallDriverBack();
    }

    private static void Later(MachineCondition m)
    {
        s_later[m] = GameWeek.NowMinute + RetryMinutes;
        Debug.LogWarning($"[MaintenanceService] No way for a mechanic to {m.name} at {m.transform.position} - trying again in {RetryMinutes} minutes.");
    }

    private static void Pay(MoneyService money, int price, string what)
    {
        money.RemoveCapital(price, FinanceCategory.Maintenance, what);   // its own line under Maintenance in the money window
        money.RecordSpentTodayByObjectCategory(FinanceCategory.Maintenance, price);
    }

    // ── little things ─────────────────────────────────────────────────────────────────────────────────────

    private static bool CloseEnough(Job j) => SameFloor.Gap(j.e.transform.position, j.m.Battery.BodyCentre).magnitude < Beside;

    /// <summary>Beside it, else in front of or behind it; null when there is no way on foot.</summary>
    private static Vector3? SpotBeside(MachineCondition m, EmployeeIdentity e)
    {
        var t = m.transform; var mid = m.Battery.BodyCentre; mid.y = t.position.y; var half = m.Battery.BodyHalfExtents;
        foreach (var dir in new[] { t.right * (half.x + 0.6f), -t.right * (half.x + 0.6f), t.forward * (half.z + 0.5f), -t.forward * (half.z + 0.5f) })
            if (CrewStage.Reachable(e, mid + dir, 0.9f) is { } p && SameFloor.Gap(p, mid).magnitude < Beside) return p;
        return null;
    }

    private static void MakeProps(Job j)
    {
        j.props = new GameObject("MechanicTools");
        Transform Make(string name)
        {
            var prefab = Resources.Load<GameObject>("Maintenance/" + name);
            var t = (prefab != null ? Instantiate(prefab) : new GameObject(name)).transform;
            t.SetParent(j.props.transform, false);
            return t;
        }
        j.cart = Make("ToolCart"); j.wrench = Make("Wrench"); j.wrench.gameObject.SetActive(false);
    }

    private static void Say(EmployeeIdentity e, string[] of) { if (e != null) WorldSpeechBubbles.Show(e.transform, SanitationLines.Pick(of), 4f); }
    private static void Sound(string clip, Vector3 at)
    {
        var c = Resources.Load<AudioClip>("Maintenance/" + clip);
        if (c != null) AudioSource.PlayClipAtPoint(c, at, 0.45f);
    }
}
