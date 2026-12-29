using System;
using System.Collections;
using System.Collections.Generic;
using GameCore.Actors;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// The porter's day (2026-12-24): takes a free Sanitation Jack, picks up one kind of trash at a time, empties the cans, carries full loads out to the yard
/// dumpsters (PorterService.Dumpster.cs) and makes the rounds. What comes next = <see cref="PorterRules"/>. All driving = <see cref="MheTravel"/>.
/// While a turn runs the porter counts as busy; as soon as anything else wants them (a break, a blocked toilet, the end of the shift, HR) they finish the piece
/// in hand, park the jack and step off. Nothing is saved but the bin: after a load they simply start again.
/// </summary>
public partial class PorterService : MonoBehaviour
{
    private const float WalkSpeed = 1.7f, StopShort = 2.3f, HandReach = 4.5f;
    private const int BusyAisleMinutes = 5, FailedMinutes = 30;

    private sealed class Turn
    {
        public EmployeeIdentity e;
        public MHEOperatorSlot jack;
        public SanitationJack kit;
        public string what = "Getting the Sanitation Jack";
        public Coroutine run;
        public Transform tool; public Vector3 toolAt; public Quaternion toolRot;
        public GameObject bag;
        public Litter piece; public TrashBin can;
        public int lap;
        public bool riding;                    // got on the jack: from now on losing it ends the turn
        public Vector3? parked;
        public float workAt; public bool work; // Patrol looks for work twice a second, not every frame
        public TrashBin Bin => kit != null ? kit.Bin : null;
    }

    private static PorterService s_instance;
    private static readonly List<Turn> s_turns = new();
    private static readonly Dictionary<int, long> s_skipPiece = new(), s_skipAisle = new();
    private static readonly Dictionary<TrashBin, long> s_skipBin = new();
    private static readonly Dictionary<EmployeeIdentity, long> s_rest = new();
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_turns.Clear(); Forget(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("PorterService");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<PorterService>();
    }

    private static void Forget() { s_skipPiece.Clear(); s_skipAisle.Clear(); s_skipBin.Clear(); s_rest.Clear(); s_noWay = 0; s_lent = null; }

    /// <summary>A game is loaded: nobody is at anything.</summary>
    public static void Clear()
    {
        foreach (var t in s_turns.ToArray()) End(t);
        Forget();
    }

    private static Turn Of(EmployeeIdentity e) { foreach (var t in s_turns) if (t.e == e) return t; return null; }
    public static bool IsBusy(EmployeeIdentity e) => s_turns.Count > 0 && Of(e) != null;
    public static string Describe(EmployeeIdentity e) => Of(e)?.what;
    /// <summary>A porter's turn owns this jack: battery and parking code keep their hands off.</summary>
    public static bool IsWorking(MHEOperatorSlot jack) { foreach (var t in s_turns) if (t.jack == jack) return true; return false; }
    /// <summary>Stops at once, wherever they are, and puts them back on foot.</summary>
    public static void Release(EmployeeIdentity e) { if (Of(e) is { } t) End(t); }

    // ── who and which jack ────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        for (int i = s_turns.Count - 1; i >= 0; i--) if (i < s_turns.Count && !Fine(s_turns[i])) End(s_turns[i]);
        _tick -= Time.deltaTime;
        if (_tick > 0f) return;
        _tick = 0.5f;
        if (GameWeek.Service() == null || ShiftDutyService.Loading) return;
        if (s_lent != null && !CleanupService.Busy) Lend(null);
        if (!LitterService.Active) { if (s_turns.Count > 0) Clear(); return; }
        if (EmployeeRegistry.Instance == null) return;
        long now = GameWeek.NowMinute;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || e.Record.role != EmployeeRole.Sanitation || IsBusy(e) || !HrService.OnTheClock(e) || Wanted(e)) continue;
            if (s_rest.TryGetValue(e, out long until) && now < until || !BreakService.IsBetweenJobs(e) || e.GetComponent<AiNavigation>() == null) continue;
            var jack = FreeJack(e);
            if (jack == null) continue;
            var t = new Turn { e = e, jack = jack, kit = jack.GetComponent<SanitationJack>() };
            s_turns.Add(t);
            t.run = StartCoroutine(Run(t));
        }
    }

    /// <summary>Somebody or something else wants them: a break, HR, a scene, a toilet, home time.</summary>
    private static bool Wanted(EmployeeIdentity e) => BreakService.IsOnBreak(e) || !HrService.OnTheClock(e) || CleanupService.Needs(e) || ShiftDutyService.Loading;

    private static MHEOperatorSlot FreeJack(EmployeeIdentity e)
    {
        MHEOperatorSlot best = null; float least = float.MaxValue;
        foreach (var s in MHEOperatorSlot.All)
        {
            if (s == null || !s.isActiveAndEnabled || !s.IsSanitationJack || IsWorking(s) || !s.AcceptsOperator || s.GetComponent<AiNavigation>() == null) continue;
            if (s.IsOccupied && s.CurrentOperator != e) continue;
            var po = s.GetComponent<PlacedObject>();
            if (po == null || po.data == null) continue;
            float d = s.CurrentOperator == e ? -1f : (s.transform.position - e.transform.position).sqrMagnitude;
            if (d < least) { least = d; best = s; }
        }
        return best;
    }

    /// <summary>The turn can go on: the person is well and here, the jack is still theirs.</summary>
    private static bool Fine(Turn t) =>
        t.e != null && t.jack != null && t.kit != null && t.Bin != null && t.jack.isActiveAndEnabled && BreakService.IsFit(t.e) && (t.jack.CurrentOperator == t.e || !t.riding) && !t.jack.BatteryFlat;

    private static void End(Turn t)
    {
        if (!s_turns.Remove(t)) return;
        if (t.run != null && s_instance != null) s_instance.StopCoroutine(t.run);
        if (t.jack != null) MheTravel.ForceEnd(t.jack, s_instance);
        PutBack(t);
        if (t.bag != null) Destroy(t.bag);
        if (t.e == null) return;
        s_rest[t.e] = GameWeek.NowMinute + 1;
        ToolHands.For(t.e).Done();
        WrapActing.Walking(t.e.transform, false);
        var nav = t.e.GetComponent<AiNavigation>();
        if (nav != null) { nav.CancelSeekPosition(); nav.SetTaskBusy(false); }
        bool aboard = t.jack != null && t.jack.OperatorAboard && t.jack.CurrentOperator == t.e;
        if (aboard) BreakService.StepOffMachine(t.e);
        else if (t.jack != null && t.jack.CurrentOperator == t.e) t.jack.VacateOperator();
        else if (t.e.AssignedSlot == null || t.jack == null) OnFoot(t.e);
        if (nav != null && nav.isActiveAndEnabled && BreakService.IsFit(t.e) && !BreakService.IsOnBreak(t.e)) nav.Patrol();
    }

    /// <summary>The jack disappeared under them: what VacateOperator would have done.</summary>
    private static void OnFoot(EmployeeIdentity e)
    {
        e.AssignedSlot = null;
        e.GetComponent<AgentAnimation>()?.SetRidingMHE(false);
        var agent = e.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (agent != null) agent.enabled = true;
        var nav = e.GetComponent<AiNavigation>(); if (nav != null) nav.enabled = true;
    }

    // ── one turn ──────────────────────────────────────────────────────────────────────────────────────────

    private IEnumerator Run(Turn t)
    {
        yield return Board(t);
        if (t.jack.CurrentOperator != t.e) { s_rest[t.e] = GameWeek.NowMinute + 10; End(t); yield break; }
        while (!Wanted(t.e))
        {
            long now = GameWeek.NowMinute;
            var next = Plan(t, now, out var can);
            switch (next.job)
            {
                case PorterJob.EmptyBin: t.what = "Taking out the trash"; yield return TakeOut(t, next.kind); break;
                case PorterJob.EmptyCan: t.what = "Emptying a trash can"; yield return EmptyCan(t, can, next.kind); break;
                case PorterJob.Sweep: t.what = "Sweeping up"; yield return Sweep(t, next.kind, now); break;
                default: t.what = "Making the rounds"; yield return Patrol(t); break;
            }
            yield return null;
        }
        t.what = "Parking the jack";
        if (CleanupService.Needs(t.e)) Lend(t.kit);
        if (!Parked(t)) yield return Park(t);
        End(t);
    }

    /// <summary>What to do next, also asked during a round: a round ends only for work that can really be started.</summary>
    private static (PorterJob job, TrashKind kind) Plan(Turn t, long now, out TrashBin can)
    {
        can = FullCan(t, now);
        bool room = now >= s_noWay && FindDumpster(t.Bin.load.Most(), t.jack.transform.position) != null;
        return PorterRules.Next(true, t.Bin.load, room, can != null ? can.load.Most() : null, OnFloor(t, now));
    }

    private static bool Parked(Turn t) => t.parked.HasValue && Flat(t.jack.transform.position - t.parked.Value).magnitude < 0.5f;

    private const float BoardReach = 2.2f;
    private IEnumerator Board(Turn t)
    {
        if (t.jack.CurrentOperator != t.e)
        {
            // Beside the jack, on the side they come from: people avoid a standing machine as a 4 m long box, so a spot on the far side is never reached.
            var nav = t.e.GetComponent<AiNavigation>(); var walker = t.e.GetComponent<UnityEngine.AI.NavMeshAgent>();
            Vector3 at = t.jack.OperatorAnchor.position; float until = Time.time + 90f;
            bool Near() => Flat(t.e.transform.position - at).magnitude < BoardReach && Mathf.Abs(t.e.transform.position.y - at.y) < 0.6f;
            nav.SetTaskBusy(true);
            while (!Near() && Time.time < until && !t.jack.IsOccupied && !Wanted(t.e))
            {
                Vector3 side = t.jack.transform.right * 1.2f;
                if (Vector3.Dot(side, t.e.transform.position - at) < 0f) side = -side;
                var spot = CrewStage.Reachable(t.e, at + side) ?? CrewStage.Reachable(t.e, at - side) ?? CrewStage.Reachable(t.e, at, 2f);
                if (spot == null) break;
                bool ended = false;
                nav.CancelSeekPosition();
                nav.SeekPosition(spot.Value, () => ended = true);
                while (!ended && !Near() && Time.time < until && !t.jack.IsOccupied && !Wanted(t.e))
                {
                    // A patrol stop that was still waiting can send them elsewhere in the middle of this walk.
                    if (walker.isActiveAndEnabled && walker.isOnNavMesh && !walker.pathPending && Flat(walker.destination - spot.Value).magnitude > 1.5f) walker.SetDestination(spot.Value);
                    yield return null;
                }
                yield return null;
            }
            nav.CancelSeekPosition(); nav.SetTaskBusy(false);
            if (!Near() || t.jack.IsOccupied || Wanted(t.e)) yield break;
            t.jack.AssignOperator(t.e);
            if (t.jack.CurrentOperator != t.e) yield break;
        }
        t.riding = true;
        // The turn drives this jack: its own patrol has to be off (AssignOperator starts it).
        var own = t.jack.GetComponent<AiNavigation>(); own.CancelSeekPosition(); own.enabled = false;
        var agent = t.jack.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null) { if (agent.isActiveAndEnabled && agent.isOnNavMesh) agent.isStopped = true; agent.enabled = false; }
    }

    private static IEnumerator Drive(Turn t, Vector3 to, float arrive, Action<bool> done, Func<bool> abort = null)
    {
        if (Flat(t.jack.transform.position - to).magnitude <= arrive) { done(true); yield break; }
        yield return MheTravel.Leg(t.jack.transform, to, "porter", done, arrive, abort, s_instance);
    }

    /// <summary>Walks the porter over the floor to a point, step by step (their own agent is off while the jack is theirs). False = no way.</summary>
    private static IEnumerator WalkTo(Turn t, Vector3 to, float stop, Action<bool> done)
    {
        var way = AmbulanceService.Way(t.e.transform.position, to);
        if (way == null) { done(Flat(t.e.transform.position - to).magnitude <= stop + 0.6f); yield break; }
        var who = t.e.transform;
        WrapActing.Walking(who, true);
        foreach (var p in way)
        {
            if (Flat(who.position - to).magnitude <= stop && Mathf.Abs(who.position.y - to.y) < 0.6f) break;
            while ((who.position - p).sqrMagnitude > 0.0009f)
            {
                WrapActing.Hustle(who, WalkSpeed);
                Vector3 d = Flat(p - who.position);
                if (d.sqrMagnitude > 1e-5f) who.rotation = Quaternion.RotateTowards(who.rotation, Quaternion.LookRotation(d), 540f * Time.deltaTime);
                who.position = Vector3.MoveTowards(who.position, p, WalkSpeed * Time.deltaTime);
                yield return null;
            }
        }
        WrapActing.Walking(who, false);
        yield return WrapActing.Face(who, to - who.position, () => t.e != null);
        done(true);
    }

    private static IEnumerator BackOn(Turn t)
    {
        PutBack(t);
        ToolHands.For(t.e).Done();
        yield return WalkTo(t, t.jack.OperatorAnchor.position, 1.3f, _ => { });
        t.jack.StepOn();
    }

    // ── litter and cans ───────────────────────────────────────────────────────────────────────────────────

    private static bool Skipped<T>(Dictionary<T, long> of, T key, long now) => of.TryGetValue(key, out long until) && now < until;
    private static bool OpenAisle(Vector3 at, long now) { int a = AisleFlow.AisleAt(at); return a < 0 || !Skipped(s_skipAisle, a, now); }

    private static bool Free(Turn t, Litter l, long now)
    {
        if (Skipped(s_skipPiece, l.id, now) || !OpenAisle(l.At, now) || AisleInUse(t, l.At)) return false;
        foreach (var o in s_turns) if (o != t && o.piece == l) return false;
        return true;
    }

    private static TrashLoad OnFloor(Turn t, long now)
    {
        var n = new TrashLoad();
        foreach (var l in LitterService.All) if (Free(t, l, now)) n.Add(l.Kind, 1);
        return n;
    }

    private static Litter Nearest(Turn t, TrashKind kind, Vector3 from, float range, long now)
    {
        Litter best = null; float least = range * range;
        foreach (var l in LitterService.All)
        {
            float d = Flat(l.At - from).sqrMagnitude;
            if (l.Kind == kind && d < least && Free(t, l, now)) { least = d; best = l; }
        }
        return best;
    }

    private static TrashBin FullCan(Turn t, long now)
    {
        TrashBin best = null; float least = float.MaxValue;
        foreach (var b in SceneRegistry<TrashBin>.Active())
        {
            if (b == null || !b.IsCan || !b.Full || !b.Placed || Skipped(s_skipBin, b, now) || !OpenAisle(b.transform.position, now) || AisleInUse(t, b.transform.position)) continue;
            bool taken = false; foreach (var o in s_turns) taken |= o != t && o.can == b;
            float d = (b.transform.position - t.jack.transform.position).sqrMagnitude;
            if (!taken && d < least) { least = d; best = b; }
        }
        return best;
    }

    /// <summary>Another machine is at work in the aisle this point is in (and we are not in it already).</summary>
    private static bool AisleInUse(Turn t, Vector3 at)
    {
        int a = AisleFlow.AisleAt(at);
        if (a < 0) return false;
        foreach (var s in MHEOperatorSlot.All)
        {
            if (s == null || s == t.jack || !s.IsOccupied || AisleFlow.AisleAt(s.transform.position) != a) continue;
            s_skipAisle[a] = GameWeek.NowMinute + BusyAisleMinutes;
            return true;
        }
        return false;
    }

    private static IEnumerator Sweep(Turn t, TrashKind kind, long now)
    {
        var l = t.piece = Nearest(t, kind, t.jack.transform.position, 1000f, now);
        if (l == null || AisleInUse(t, l.At)) { t.piece = null; yield break; }
        bool ok = false;
        yield return Drive(t, l.At, StopShort, r => ok = r, () => !LitterService.Exists(l));
        if (!LitterService.Exists(l)) { t.piece = null; yield break; }
        if (!ok && Flat(l.At - t.jack.transform.position).magnitude > HandReach) { s_skipPiece[l.id] = GameWeek.NowMinute + FailedMinutes; t.piece = null; yield break; }

        t.jack.StepOff();
        while (l != null && !t.Bin.Full)
        {
            bool board = kind == TrashKind.Wood;
            if (!board) { Take(t, t.kit.Broom); ToolHands.For(t.e).Carry(t.tool); }
            yield return WalkTo(t, l.At, 0.85f, r => ok = r);
            if (!ok) { s_skipPiece[l.id] = GameWeek.NowMinute + FailedMinutes; break; }
            if (board) ToolHands.For(t.e).Stoop(); else ToolHands.For(t.e).Sweep(t.tool);
            yield return new WaitForSeconds(board ? 1.4f : 2.5f);
            if (LitterService.PickUp(l)) t.Bin.Take(kind, 1);
            // The next one close by is quicker on foot.
            l = t.piece = Wanted(t.e) || MheTravel.IsHoldingUp(t.jack, 1f) ? null : Nearest(t, kind, t.jack.transform.position, HandReach, GameWeek.NowMinute);
        }
        t.piece = null;
        yield return BackOn(t);
        yield return MakeWay(t);
    }

    private static IEnumerator EmptyCan(Turn t, TrashBin can, TrashKind kind)
    {
        t.can = can;
        bool ok = false; var at = can.transform.position;
        if (AisleInUse(t, at)) { t.can = null; yield break; }
        yield return Drive(t, at, StopShort + 0.4f, r => ok = r, () => can == null);
        if (can != null && (ok || Flat(at - t.jack.transform.position).magnitude < HandReach + 1f))
        {
            t.jack.StepOff();
            yield return WalkTo(t, at, 1.0f, r => ok = r);
            if (ok && can != null)
            {
                ToolHands.For(t.e).Stoop();
                yield return new WaitForSeconds(3f);
                if (can != null && LitterRules.Move(can.load, t.Bin.load, kind, t.Bin.Capacity, LitterRules.CanCapacity) > 0) { can.Show(); t.Bin.Show(); }
            }
            yield return BackOn(t);
        }
        else ok = false;
        if (!ok && can != null) s_skipBin[can] = GameWeek.NowMinute + FailedMinutes;
        t.can = null;
        yield return MakeWay(t);
    }

    // ── out of the way ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Somebody is waiting behind us in an aisle: out by the far end, and not back for a while.</summary>
    private static IEnumerator MakeWay(Turn t)
    {
        int a = AisleFlow.AisleAt(t.jack.transform.position);
        if (a < 0 || !MheTravel.IsHoldingUp(t.jack, 1f)) yield break;
        s_skipAisle[a] = GameWeek.NowMinute + BusyAisleMinutes;
        yield return Park(t);
    }

    private static IEnumerator Park(Turn t)
    {
        var battery = t.jack.GetComponent<EquipmentBattery>();
        if (battery == null) yield break;
        for (int i = 0; i < 3; i++)
        {
            if (!MheParking.TryFindIdleSpot(battery, out var spot, i > 0)) continue;
            bool ok = false;
            yield return Drive(t, spot.Pos, 0.6f, r => ok = r);
            if (!ok) continue;
            t.parked = t.jack.transform.position;
            yield break;
        }
    }

    /// <summary>One aisle from its first bay to its last, then a while on a quiet spot. Ends as soon as there is work.</summary>
    private static IEnumerator Patrol(Turn t)
    {
        int n = AisleFlow.Count;
        bool Work() { if (Time.time >= t.workAt) { t.workAt = Time.time + 0.5f; t.work = Wanted(t.e) || Plan(t, GameWeek.NowMinute, out _).job != PorterJob.Patrol; } return t.work; }
        for (int i = 0; i < n; i++)
        {
            int a = t.lap++ % n;
            var (low, high) = AisleFlow.Ends(a, t.jack.transform.position.y);
            if (AisleInUse(t, (low + high) * 0.5f)) continue;
            bool ok = false;
            yield return Drive(t, low, 1.2f, r => ok = r, Work);
            if (ok && !Work() && !AisleInUse(t, high)) yield return Drive(t, high, 1.2f, r => ok = r, Work);
            break;
        }
        if (Work()) yield break;
        if (!Parked(t)) yield return Park(t);
        for (float until = Time.time + Random.Range(30f, 60f); Time.time < until && !Work() && !MheTravel.IsHoldingUp(t.jack, 1f);) yield return new WaitForSeconds(0.5f);
    }

    /// <summary>The mop and the bucket are away to a toilet; null = back on the jack.</summary>
    private static void Lend(SanitationJack kit)
    {
        var was = s_lent; s_lent = kit;
        foreach (var k in new[] { was, kit }) if (k != null) { bool on = k != kit; k.Mop.gameObject.SetActive(on); k.Bucket.gameObject.SetActive(on); }
    }
    private static SanitationJack s_lent;

    // ── tools ─────────────────────────────────────────────────────────────────────────────────────────────

    private static void Take(Turn t, Transform tool)
    {
        if (t.tool == tool || tool == null) return;
        PutBack(t);
        t.tool = tool; t.toolAt = tool.localPosition; t.toolRot = tool.localRotation;
    }

    private static void PutBack(Turn t)
    {
        if (t.tool != null) { if (t.e != null) ToolHands.For(t.e).Done(); t.tool.localPosition = t.toolAt; t.tool.localRotation = t.toolRot; }
        t.tool = null;
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
}
