using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// A hired Security guard working the guard shack (Mr Savage, 2026-12-17). The shack used to spawn its own placeholder guard; now
/// the player hires a guard on the Hiring Board, the guard patrols like anyone else, and "Work at Guard Shack" (Actions menu,
/// <see cref="EmployeeAssignment.GuardShack"/>) sends them here:
///   1. they walk (their own AiNavigation) to the shack door (GuardAnchors/ExitPost);
///   2. their own walking / patrol / mood-gesture scripts are paused and a <see cref="GuardController"/> is added, tuned like the old
///      guard prefab; it walks them in to the same stand spot and facing the placeholder used (GuardAnchors/Posted), and from then on
///      it does everything the placeholder did (truck inspections, car checks, the fired worker's gate scene).
/// Leaving the post (Patrol, fired, quit) hands the body back. The post is the employee's saved assignment, so a load puts them back.
/// Two guards can work the gate: post 0 is the shack (inbound), post 1 out front on the outbound gate.
/// </summary>
public class GuardPost : MonoBehaviour
{
    public const int MaxGuards = 2;

    private static readonly List<GuardPost> s_all = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_all.Clear();

    private enum Stage { Starting, Walking, OnPost }

    private Stage _stage = Stage.Starting;
    private EmployeeIdentity _id;
    private int _post;
    private float _startAt, _seekAt, _walkSince;
    private int _tries;
    private GuardController _gc;
    private Vector3 _door;
    private bool _agentUpdPos, _agentUpdRot;

    // the employee's own scripts, paused while the guard script owns the body
    private readonly List<(Behaviour b, bool was)> _paused = new();

    /// <summary>Which post: 0 = in the shack (inbound), 1 = out front (outbound).</summary>
    public int Post => _post;
    public bool OnPost => _stage == Stage.OnPost;

    /// <summary>Sends this Security guard to work the guard shack. False (with a message) if they cannot.</summary>
    public static bool Take(EmployeeIdentity e)
    {
        if (e == null || e.Record == null) return false;
        if (e.Record.role.Normalize() != EmployeeRole.Security)
        {
            UIToast.Show("Only a Security guard can work the guard shack.", 2f);
            return false;
        }
        if (e.GetComponent<GuardPost>() != null) return true;   // already on it (or on the way)

        var yard = FindYard();
        if (yard == null || !yard.TryGuardAnchors(out _, out _, out _, out _, out _))
        {
            UIToast.Show("There is no guard shack to work at.", 2f);
            return false;
        }

        int post = FreePost(e.Record.guardPostSlot);
        if (post < 0)
        {
            UIToast.Show($"The guard shack already has {MaxGuards} guards.", 2f);
            return false;
        }

        e.Record.guardPostSlot = post;
        var gp = e.gameObject.AddComponent<GuardPost>();
        gp._id = e;
        gp._post = post;
        SystemsLogWindow.LogGuard($"{e.Record.employeeName} is heading out to work the guard shack" + (post == 1 ? " (outbound gate)." : "."));
        return true;
    }

    /// <summary>Takes them off the guard shack (no-op if they were not on it).</summary>
    public static void Release(EmployeeIdentity e)
    {
        if (e == null) return;
        var gp = e.GetComponent<GuardPost>();
        if (gp == null) return;
        gp.ReleaseNow();
        Destroy(gp);
    }

    private static int FreePost(int preferred)
    {
        bool[] used = new bool[MaxGuards];
        foreach (var g in s_all) if (g != null && g._post >= 0 && g._post < MaxGuards) used[g._post] = true;
        if (preferred >= 0 && preferred < MaxGuards && !used[preferred]) return preferred;
        for (int i = 0; i < MaxGuards; i++) if (!used[i]) return i;
        return -1;
    }

    private static TruckYardManager s_yard;
    private static TruckYardManager FindYard()
    {
        if (s_yard == null) s_yard = FindAnyObjectByType<TruckYardManager>();
        return s_yard;
    }

    private void OnEnable()  { if (!s_all.Contains(this)) s_all.Add(this); }
    private void OnDisable() { s_all.Remove(this); }

    private void Start()
    {
        if (_id == null) _id = GetComponent<EmployeeIdentity>();
        _startAt = Time.time + 0.5f;   // a save load assigns this in the middle of spawning: let the agent and avatar settle first
    }

    private void Update()
    {
        if (_id == null || _id.Record == null) { Destroy(this); return; }
        // quit / fired / walking off: the post is over
        if (_id.Record.status != EmploymentStatus.Active || GetComponent<EmployeeTerminationWalk>() != null)
        {
            ReleaseNow();
            Destroy(this);
            return;
        }

        switch (_stage)
        {
            case Stage.Starting:
                if (Time.time < _startAt) return;
                BeginWalk();
                break;
            case Stage.Walking:
                UpdateWalk();
                break;
        }
    }

    private void BeginWalk()
    {
        var yard = FindYard();
        if (yard == null || !yard.TryGuardAnchors(out var shackSpot, out var shackDoor, out _, out _, out _)) { Debug.LogWarning($"[GuardPost] {name}: no guard shack anchors - staying put."); return; }
        PostAnchors(shackSpot, shackDoor, out var posted, out var exitPost);
        Vector3 doorAnchor = exitPost != null ? exitPost.position : posted.position;
        _door = NavMesh.SamplePosition(doorAnchor, out var hit, 2f, NavMesh.AllAreas) ? hit.position : doorAnchor;

        // Already there (a save load, standing in the shack or at its door): straight onto the post.
        if (Flat(transform.position - posted.position) < 3.5f || Flat(transform.position - _door) < 1.5f)
        {
            Arrive(instant: Flat(transform.position - posted.position) < 3.5f);
            return;
        }

        _stage = Stage.Walking;
        _walkSince = Time.time;
        _tries = 0;
        Seek();
    }

    private void Seek()
    {
        var nav = GetComponent<AiNavigation>();
        _seekAt = Time.time + 3f;
        if (nav == null) { Arrive(instant: false); return; }
        nav.CancelSeekPosition();
        nav.SetTaskBusy(true);   // no patrol hijack on the way
        nav.SeekPosition(_door, () => { if (this != null && _stage == Stage.Walking && Flat(transform.position - _door) < 2.5f) Arrive(instant: false); });
    }

    private void UpdateWalk()
    {
        if (Flat(transform.position - _door) < 1.0f) { Arrive(instant: false); return; }
        var nav = GetComponent<AiNavigation>();
        if (nav != null && nav.IsSeekingTask) return;
        if (Time.time < _seekAt) return;
        // The seek ended short (blocked, path wiped by a rebake): try again a few times, then put them at the door.
        if (++_tries > 6 || Time.time - _walkSince > 240f)
        {
            Debug.LogWarning($"[GuardPost] {name} could not walk to the guard shack door - placing them there.");
            var agent = GetComponent<NavMeshAgent>();
            transform.position = _door;
            if (agent != null && agent.isActiveAndEnabled) agent.Warp(_door);
            Arrive(instant: false);
            return;
        }
        Seek();
    }

    /// <summary>At the door (or already inside): the guard script takes over the body and walks them in to the post.</summary>
    private void Arrive(bool instant)
    {
        var yard = FindYard();
        if (yard == null || !yard.TryGuardAnchors(out var shackSpot, out var shackDoor, out var gateStop, out var rear1, out var rear2)) return;
        PostAnchors(shackSpot, shackDoor, out var posted, out var exitPost);

        var nav = GetComponent<AiNavigation>();
        if (nav != null) nav.CancelSeekPosition();
        PauseOwnScripts();

        _gc = GetComponent<GuardController>();
        if (_gc == null) _gc = gameObject.AddComponent<GuardController>();
        _gc.enabled = true;
        _gc.CopySettingsFrom(yard.GuardTemplate);
        _gc.Post = _post;
        var agent = GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            // The guard script steers by the agent itself. An employee's agent neither moves nor turns the body (updatePosition /
            // updateRotation off: AiNavigation and AgentAnimation do that), and those are paused now, so let the agent do it.
            _agentUpdPos = agent.updatePosition; _agentUpdRot = agent.updateRotation;
            agent.updatePosition = true;
            agent.updateRotation = true;
        }
        _gc.Init(posted, exitPost, gateStop, rear1, rear2, yard.GateArm, walkInFromDoor: !instant);
        _stage = Stage.OnPost;
        if (GetComponent<GuardFlashlight>() == null) gameObject.AddComponent<GuardFlashlight>();
        _gc.CheckTimeFactor = GuardStats.CheckTimeFactor(_id.Record);   // Vigilance: quicker (or slower) checks at the gate
        if (GetComponent<GuardFlair>() == null) gameObject.AddComponent<GuardFlair>();   // booth life, greetings, standoff, night patrol
        SystemsLogWindow.LogGuard($"{_id.Record.employeeName} is now working the guard shack" + (_post == 1 ? ", out front on the outbound gate." : "."));
    }

    private void PauseOwnScripts()
    {
        _paused.Clear();
        Pause(GetComponent<AiNavigation>());
        Pause(GetComponent<AgentAnimation>());
        Pause(GetComponent<EmployeeBodyLanguage>());
        Pause(GetComponent<NoWaypointIndicator>());
        var clips = GetComponent<MoodClipPlayer>();
        if (clips != null) clips.Stop(quick: true);
    }

    private void Pause(Behaviour b)
    {
        if (b == null) return;
        _paused.Add((b, b.enabled));
        b.enabled = false;
    }

    private void ReleaseNow()
    {
        if (_gc != null)
        {
            _gc.Retire();
            _gc.enabled = false;   // off the duty list now, before anything else asks for "the guard"
            Destroy(_gc);
            _gc = null;
        }
        var flair = GetComponent<GuardFlair>();
        if (flair != null) { flair.StopAll(); Destroy(flair); }
        var torch = GetComponent<GuardFlashlight>();
        if (torch != null) Destroy(torch);
        foreach (var (b, was) in _paused) if (b != null) b.enabled = was;
        _paused.Clear();

        var agent = GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            if (_stage == Stage.OnPost) { agent.updatePosition = _agentUpdPos; agent.updateRotation = _agentUpdRot; }   // AiNavigation / AgentAnimation own the body again
            if (!agent.enabled) agent.enabled = true;
            if (NavMesh.SamplePosition(transform.position, out var h, 3f, NavMesh.AllAreas) && agent.isActiveAndEnabled) agent.Warp(h.position);
        }
        var nav = GetComponent<AiNavigation>();
        if (nav != null) { nav.CancelSeekPosition(); nav.SetTaskBusy(false); }
        if (_stage == Stage.OnPost && _id != null && _id.Record != null)
            SystemsLogWindow.LogGuard($"{_id.Record.employeeName} has left the guard shack.");
        _stage = Stage.Starting;
    }

    /// <summary>Where this guard stands and which point they step out to. Post 0 = the old guard's spot inside the shack and its door
    /// (GuardAnchors/Posted, ExitPost). Post 1 = out front, a spot outside the shack door toward the outbound gate arm, facing the
    /// outbound lane; it stands and "steps out" from the same spot. A child named "OutboundPost" under GuardAnchors overrides it.</summary>
    private void PostAnchors(Transform shackSpot, Transform shackDoor, out Transform posted, out Transform exitPost)
    {
        posted = shackSpot; exitPost = shackDoor;
        if (_post != 1) return;
        var t = OutboundPostAnchor(shackSpot, shackDoor);
        posted = t; exitPost = t;
    }

    private static Transform OutboundPostAnchor(Transform shackSpot, Transform shackDoor)
    {
        var parent = shackSpot.parent;
        var found = parent != null ? parent.Find("OutboundPost") : null;
        if (found != null) return found;

        Vector3 door = shackDoor != null ? shackDoor.position : shackSpot.position;
        Vector3 outDir = door - shackSpot.position; outDir.y = 0f;
        outDir = outDir.sqrMagnitude > 0.01f ? outDir.normalized : -shackSpot.forward;
        Vector3 spot = door + outDir * OutFromDoor;
        var yard = FindYard();
        var arm = yard != null ? yard.ExitArm : null;
        if (arm != null)
        {
            Vector3 along = arm.transform.position - door; along.y = 0f;
            along -= outDir * Vector3.Dot(along, outDir);   // along the shack wall only
            spot += along * TowardExitArm;
        }
        // NOT snapped to the NavMesh: the shack's platform has none (the nearest mesh is the outbound lane itself). He stands on the
        // platform with his agent off, like the shack guard inside, and steps off it to the road when he has work.
        spot.y = shackSpot.position.y;
        var go = new GameObject("OutboundPost");
        go.transform.SetParent(parent, true);
        go.transform.position = spot;
        go.transform.rotation = Quaternion.LookRotation(outDir);   // facing the outbound lane
        return go.transform;
    }

    // The out-front spot: this far out from the shack door, and this share of the way along the shack toward the outbound arm.
    private const float OutFromDoor = 0.7f, TowardExitArm = 0.35f;

    private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
}
