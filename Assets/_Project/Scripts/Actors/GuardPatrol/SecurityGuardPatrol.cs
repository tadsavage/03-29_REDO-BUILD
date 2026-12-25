using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

/// <summary>
/// A Security guard whose assignment is "Patrol" (2026-12-25): walks the building, looks around, and gets up to something at every stop - speed traps, badge checks,
/// secret cigarettes (<c>.Bits</c>). What they like doing comes from <see cref="GuardPatrolRules.Style"/>; all numbers from <see cref="GuardBehaviorData"/>.
/// "Work at Guard Shack" is still <see cref="GuardPost"/>. Lets go of everything the moment somebody else wants the guard (shift end, a hurt back, a new
/// assignment). Nothing but the personality and who was bothered when is saved. Off in HAL blocks.
/// </summary>
[DefaultExecutionOrder(1002)]     // after AgentAnimation has set the walking speed
public partial class SecurityGuardPatrol : MonoBehaviour
{
    private static readonly HashSet<EmployeeIdentity> s_victims = new();      // being dealt with by one of the guards

    private EmployeeIdentity _e;
    private AiNavigation _nav;
    private NavMeshAgent _agent;
    private AgentAnimation _anim;
    private GuardPoses _poses;
    private EmoteBubble _bubble;
    private Coroutine _run;
    private readonly List<Transform> _props = new();
    private CrewStage.Part _held;             // the worker who has to stand still for this
    private EmployeeIdentity _victim;
    private GuardBit? _last, _now, _forced;
    private bool _there, _sneaking;
    private float _next;

    private static GuardBehaviorData D => GuardBehaviorData.Current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_victims.Clear();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var go = new GameObject("GuardPatrols");
        DontDestroyOnLoad(go);
        go.AddComponent<Finder>();
    }

    /// <summary>Gives every guard the component: people come from the hiring board, saves and the shack.</summary>
    private sealed class Finder : MonoBehaviour
    {
        private float _t;
        private void Update()
        {
            if ((_t -= Time.unscaledDeltaTime) > 0f || EmployeeRegistry.Instance == null) return;
            _t = 1f;
            s_victims.RemoveWhere(v => v == null);
            foreach (var e in EmployeeRegistry.Instance.All)
                if (e != null && !e.SystemManaged && e.Record != null && e.Record.role.Normalize() == EmployeeRole.Security && !e.TryGetComponent(out SecurityGuardPatrol _)) e.gameObject.AddComponent<SecurityGuardPatrol>();
        }
    }

    // ── for the cards and for tests ───────────────────────────────────────────────────────────────────────

    public static bool IsPatrolling(EmployeeIdentity e) => e != null && e.TryGetComponent(out SecurityGuardPatrol p) && p._run != null;

    /// <summary>In the middle of something: no yawns and stretches now.</summary>
    public static bool OwnsBody(EmployeeIdentity e) => e != null && e.TryGetComponent(out SecurityGuardPatrol p) && p._run != null && p._poses != null && p._poses.Now != GuardPoses.Act.None;

    /// <summary>One line for the cards, null when they are not on patrol.</summary>
    public static string Describe(EmployeeIdentity e)
    {
        if (!IsPatrolling(e)) return null;
        return e.GetComponent<SecurityGuardPatrol>()._now switch
        {
            GuardBit.SpeedTrap => "On patrol: running a speed trap",
            GuardBit.BollardSalute => "On patrol: paying respect to a barrier",
            GuardBit.Notepad => "On patrol: taking VERY serious notes",
            GuardBit.SneakySmoke => "On patrol: \"checking the perimeter\"",
            GuardBit.BreakRoomSniff => "On patrol: inspecting the snacks",
            GuardBit.ClumsyNightstick => "On patrol: showing off the nightstick",
            GuardBit.CartoonStealth => "On patrol: being invisible",
            GuardBit.BadgeInspection => "On patrol: checking badges",
            GuardBit.Confiscation => "On patrol: seizing contraband",
            _ => "On patrol",
        };
    }

    /// <summary>For testing: do this next, now.</summary>
    public void Force(GuardBit bit) { Drop(); _forced = bit; _next = 0f; }

    // ── running ───────────────────────────────────────────────────────────────────────────────────────────

    private void Awake()
    {
        _e = GetComponent<EmployeeIdentity>(); _nav = GetComponent<AiNavigation>(); _agent = GetComponent<NavMeshAgent>(); _anim = GetComponent<AgentAnimation>();
    }

    private bool Mine() =>
        EmployeeFeelings.Active && _nav != null && _agent != null && _e.Record != null && _e.Record.currentAssignment == EmployeeAssignment.Patrol && _e.AssignedSlot == null
        && !ShiftDutyService.Loading && !_e.TryGetComponent(out GuardPost _) && HrService.OnTheClock(_e) && CrewStage.Available(_e);

    private void Update()
    {
        if (_sneaking && _agent != null) _agent.speed = D.sneakSpeed;
        if ((_next -= Time.deltaTime) > 0f) return;
        _next = 0.2f;
        bool mine = Mine();
        if (!mine) { if (_run != null) { bool same = _e.Record != null && _e.Record.currentAssignment == EmployeeAssignment.Patrol; Drop(); if (same && !EmployeeFeelings.Active) _nav.SetTaskBusy(false); } return; }
        if (_run == null && _agent.isActiveAndEnabled && _agent.isOnNavMesh) _run = StartCoroutine(Round());
    }

    private void OnDisable() => Drop();

    /// <summary>Everything back as it was. Does not touch the walk: whoever took over has started their own.</summary>
    private void Drop()
    {
        StopAllCoroutines();      // the bit inside the round and a radar flash too
        _run = null; _now = null;
        EndBit();
        if (_poses != null) _poses.Off();
        ClearProps();
    }

    private void EndBit()
    {
        if (_held != null) { CrewStage.Leave(_held); _held = null; }
        if (_victim is not null) { s_victims.Remove(_victim); _victim = null; }
        _sneaking = false;
        if (_bubble != null) _bubble.ClearPriority();
        if (_anim != null) _anim.ClearFaceOverride();
        ClearProps(true);
        if (_poses != null) { _poses.Right = _poses.Left = null; _poses.Do(GuardPoses.Act.None); }
    }

    private void ClearProps(bool keepBelt = false)
    {
        for (int i = _props.Count - 1; i >= 0; i--)
        {
            if (keepBelt && _poses != null && _props[i] == _poses.Belt && _props[i] != null) continue;
            if (_props[i] != null) Destroy(_props[i].gameObject);
            _props.RemoveAt(i);
        }
    }

    private Transform Take(GuardProps.Kind k) { var t = GuardProps.Make(k); _props.Add(t); return t; }

    private IEnumerator Round()
    {
        yield return new WaitForSeconds(0.3f);
        _poses = GuardPoses.For(this);
        _poses.Do(GuardPoses.Act.None);
        _poses.Belt = Take(GuardProps.Kind.Baton);
        _bubble = TryGetComponent(out EmoteBubble b) ? b : gameObject.AddComponent<EmoteBubble>();
        while (true)
        {
            for (int n = _forced.HasValue ? 0 : Random.Range(D.plainStops.x, D.plainStops.y + 1); n > 0; n--)
            {
                if (!PatrolStops.Anywhere(out var at, out var look) || CrewStage.Reachable(_e, at, 3f) is not { } spot) { yield return new WaitForSeconds(1f); continue; }
                yield return Walk(spot);
                Face(look);
                yield return new WaitForSeconds(Random.Range(D.lookAroundSeconds.x, D.lookAroundSeconds.y));
                _anim.ClearFaceOverride();
            }
            if (!Choose(out var bit)) { yield return new WaitForSeconds(3f); continue; }
            _now = _last = bit;
            yield return Perform(bit);
            EndBit();
            _now = null;
            yield return new WaitForSeconds(1f);
        }
    }

    private bool Choose(out GuardBit bit)
    {
        if (_forced.HasValue) { bit = _forced.Value; _forced = null; return true; }
        var can = new List<GuardBit> { GuardBit.ClumsyNightstick, GuardBit.SneakySmoke, GuardBit.CartoonStealth, GuardBit.Notepad };
        if (PatrolStops.AnyBarrier) can.Add(GuardBit.BollardSalute);
        if (BreakRoom.All.Count > 0) can.Add(GuardBit.BreakRoomSniff);
        if (SomebodyMoving() != null) can.Add(GuardBit.SpeedTrap);
        if (Somebody() != null) { can.Add(GuardBit.BadgeInspection); can.Add(GuardBit.Confiscation); }
        return GuardPatrolRules.Pick(D.Own(GuardPatrolRules.Style(_e.Record)), can, _last, D.ownBitChance, Random.value, Random.value, out bit);
    }

    // ── walking ───────────────────────────────────────────────────────────────────────────────────────────

    private void Go(Vector3 to) { _nav.CancelSeekPosition(); _nav.SetTaskBusy(true); _nav.SeekPosition(to, () => { }); }

    /// <summary>Walks there; <see cref="_there"/> says whether it worked. On tip-toe it takes a break every few steps to look around.</summary>
    private IEnumerator Walk(Vector3 to, bool sneak = false)
    {
        _anim.ClearFaceOverride();
        _there = false; _sneaking = sneak;
        float until = Time.time + D.walkPatience, freeze = Time.time + Random.Range(D.sneakSteps.x, D.sneakSteps.y);
        int tries = 0;
        Go(to);
        while (Time.time < until)
        {
            yield return new WaitForSeconds(0.1f);
            float d = SameFloor.Distance(transform.position, to);
            if (d < 0.8f) { _there = true; break; }
            if (sneak && Time.time >= freeze)
            {
                CrewStage.StandStill(_e); _poses.Frozen = true;
                yield return new WaitForSeconds(D.sneakFreeze);
                _poses.Frozen = false; freeze = Time.time + Random.Range(D.sneakSteps.x, D.sneakSteps.y); Go(to);
            }
            else if (!_nav.IsSeekingTask) { if (++tries > 3) { _there = d < 2f; break; } Go(to); }
        }
        _sneaking = false;
        CrewStage.StandStill(_e);
    }

    /// <summary>Walks up to somebody who may be walking themselves.</summary>
    private IEnumerator WalkUpTo(EmployeeIdentity who, float near, bool sneak = false)
    {
        _anim.ClearFaceOverride();
        _there = false;
        float until = Time.time + D.walkPatience, again = 0f, freeze = Time.time + D.sneakSteps.y; int misses = 0;
        while (Time.time < until && who != null && CrewStage.Available(who))
        {
            float d = SameFloor.Distance(transform.position, who.transform.position);
            bool creep = sneak && d < 9f;
            if (creep != _sneaking) { _sneaking = creep; _poses.Do(creep ? GuardPoses.Act.Sneak : GuardPoses.Act.None); if (creep) { Say(GuardLines.Creep); until = Mathf.Min(until, Time.time + 30f); } }
            if (d < near && InSight(who.transform.position)) { _there = true; break; }
            if (creep && Time.time >= freeze)
            {
                CrewStage.StandStill(_e); _poses.Frozen = true;
                yield return new WaitForSeconds(D.sneakFreeze);
                _poses.Frozen = false; freeze = Time.time + Random.Range(D.sneakSteps.x, D.sneakSteps.y); again = 0f;
            }
            if (Time.time >= again || !_nav.IsSeekingTask)
            {
                again = Time.time + 1.5f;
                if (CrewStage.Reachable(_e, who.transform.position, 1.5f) is { } at) { misses = 0; Go(at); }
                else if (++misses > 4) break;                    // they walk past things nobody can stand beside, and floors are rebuilt: look again
            }
            yield return new WaitForSeconds(0.1f);
        }
        _sneaking = false;
        CrewStage.StandStill(_e);
    }

    /// <summary>Nothing in between that a person has to walk round.</summary>
    private bool InSight(Vector3 at) => !NavMesh.Raycast(transform.position, at, out _, new NavMeshQueryFilter { agentTypeID = _agent.agentTypeID, areaMask = NavMesh.AllAreas });

    private void Face(Vector3 at) => _anim.FaceTowards(at);
    private void Say(string[] lines, EmployeeIdentity about = null) => Say(GuardLines.Pick(lines, about));
    private void Say(string line) => WorldSpeechBubbles.Show(transform, line, 3.5f);
    private void Icon(string name) { var s = GuardProps.Icon(name); if (s != null) _bubble.SetPriority(s); }

    // ── the crew ──────────────────────────────────────────────────────────────────────────────────────────

    private static bool MayBother(EmployeeIdentity w) => GuardPatrolRules.CanHassle(w.Record.guardHassle, GameWeek.NowMinute, D.hoursBetweenHits, D.hitsPerDay);

    /// <summary>Somebody on foot, at work, not bothered lately and not being dealt with by the other guard.</summary>
    private EmployeeIdentity Somebody()
    {
        EmployeeIdentity pick = null; int n = 0;
        foreach (var w in EmployeeRegistry.Instance.All)
            if (w != null && w != _e && w.AssignedSlot == null && BreakService.IsFloorCrew(w) && w.Record.role != EmployeeRole.Buyer && HrService.OnTheClock(w) && CrewStage.Available(w) && MayBother(w) && !s_victims.Contains(w)
                && (w.transform.position - transform.position).sqrMagnitude < D.workerRange * D.workerRange && Random.Range(0, ++n) == 0) pick = w;
        return pick;
    }

    private bool Claim(EmployeeIdentity w) { if (w == null || !s_victims.Add(w)) return false; _victim = w; return true; }

    /// <summary>They stop and turn round. Somebody in the middle of a job does not: the guard shouts at them all the same.</summary>
    private void Stop(EmployeeIdentity w)
    {
        if (w.AssignedSlot != null) return;
        var p = new CrewStage.Part { e = w, spot = w.transform.position, look = () => transform.position, what = "Held up by security", minutes = 15 };
        if (CrewStage.Join(p)) _held = p;
    }

    private void Hit(EmployeeIdentity w, Feeling f, string[] lines, string clip = "Angry")
    {
        if (w == null || w.Record == null) return;
        WorldSpeechBubbles.Show(w.transform, GuardLines.Pick(lines), 3.5f);
        var h = w.Record.guardHassle ??= new GuardHassle();
        if (MayBother(w) && D.feelingLoss > 0f)
        {
            GuardPatrolRules.NoteHassle(h, GameWeek.NowMinute);
            EmployeeFeelings.Add(w, f, -D.feelingLoss);
            EmployeeMorale.Float(w, "Annoyed", EmployeeMorale.DownColor);
        }
        if (_held != null && _held.e == w && _held.There) { var c = MoodClipLibrary.Named(clip); if (c != null) MoodClipPlayer.For(w).Play(c, Mathf.Min(c.length, 4f)); }
    }
}
