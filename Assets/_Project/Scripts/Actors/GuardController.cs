using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Lightweight gate security guard.
///
/// Sequence:
///   Posted → ExitPost → GateStop (wait) → CheckRear1 → CheckRear2 (wait)
///   → CheckRear1 → GateStop (wave) → fires onCleared → returns to Posted (walk)
/// </summary>
public class GuardController : MonoBehaviour
{
    public enum GuardState
    {
        Posted,
        MovingToExitPost,
        MovingToGateStop,
        WaitingAtGateStop,
        MovingToCheckRear1,
        MovingToCheckRear2,
        TurningToInspectRear,
        WaitingToOpenTrailer,
        InspectingTrailer,
        MovingBackToCheckRear1,
        MovingBackToGateStop,
        WavingIn,
        MovingBackToPosted,
        MovingToWaveSpot,   // 2026-12-16: stepping out of the shack to wave at an employee's car
        WavingAtCar,
        EnteringShack,      // 2026-12-16: idle = inside the shack (no NavMesh in there): a short scripted walk through the door
        LeavingShack,
        LookingIn,          // bent over, looking in a stopped car's window
        WalkingToSpot,      // straight, scripted walk (no NavMesh path: it looped round the bollards) from the door to a spot by a car
        WalkingBack,        // ... and back to the door
        Patrolling,         // 2026-12-17: a night round of the yard with the flashlight (GuardFlair starts it)
        PatrolLooking       // stopped at a patrol point, sweeping the beam
    }

    /// <summary>Who is in the car he checks: someone going home, a worker arriving on time, or one arriving late (2026-12-17).</summary>
    public enum CarMood { Leaving, OnTime, Late }

    /// <summary>Vigilance (GuardStats): multiplies every wait and look at the gate. 1 = the old timings.</summary>
    public float CheckTimeFactor = 1f;

    private CarMood _carMood;
    private bool _standoff;
    private GuardFlair _flair;
    private GuardFlair Flair { get { if (_flair == null) _flair = GetComponent<GuardFlair>(); return _flair; } }

    private float LookTotal()
    {
        float hold = LookHoldSeconds * (_carMood == CarMood.Late ? 1.8f : 1f) * CheckTimeFactor;   // a late worker gets a long, slow once-over
        return LookDownSeconds + hold + LookUpSeconds;
    }

    // ── Night patrol (2026-12-17) ───────────────────────────────────────────────────────────────────────
    private readonly System.Collections.Generic.List<Vector3> _patrol = new();
    private int _patrolIdx;

    public bool IsPatrolling => _state == GuardState.Patrolling || _state == GuardState.PatrolLooking;

    /// <summary>True when he is at his post with nothing to do: no truck, car, pre-check or patrol (GuardFlair's booth habits).</summary>
    public bool IdleAtPost => isActiveAndEnabled && _state == GuardState.Posted && !_sliding && _onCleared == null && !_preCheck
                              && _carReqs.Count == 0 && _pending.Count == 0 && !CarWaiting && _posted != null;

    /// <summary>The spot inside the shack (or out front) he stands on when posted.</summary>
    public Transform PostedAnchor => _posted;

    /// <summary>Starts a round of <paramref name="points"/> (NavMesh points); he comes back to the post after the last one, or as soon
    /// as a truck or car needs him. False if he is busy.</summary>
    public bool BeginPatrol(System.Collections.Generic.List<Vector3> points)
    {
        if (!IdleAtPost || points == null || points.Count == 0) return false;
        _patrol.Clear(); _patrol.AddRange(points);
        _patrolIdx = 0;
        SystemsLogWindow.LogGuard($"{DisplayName} takes the flashlight for a round of the yard.");
        LeaveShackThen(() => { SetDestination(GuardState.Patrolling, _patrol[0]); _stateTimer = 45f; });
        return true;
    }

    private bool _lookIn;
    private float _waveSeconds, _lookTotal;
    private System.Action _doneCb;
    private Vector3? _straightSpot, _faceDir;
    private Vector3 _doorOut;   // just outside the shack door, geometric (no NavMesh): the straight walks start and end here
    private bool _keepAgentOff, _abortWave;

    // Looking into a car (2026-12-16): bent from the hips, knees a little bent, HEAD KEPT UP so he looks into the cab; done on the bones
    // after the animation (LateUpdate), as a rotation about his own right axis.
    private const float LookDownSeconds = 1.2f, LookHoldSeconds = 3f, LookUpSeconds = 1.5f;
    // This rig has only Hips / Spine / Head (no Chest, UpperChest or Neck: measured live), so the Spine takes the whole lean.
    private const float SpineDeg = 32f, ChestDeg = 14f, UpperChestDeg = 8f, NeckKeepDeg = 0f, HeadKeepDeg = 12f, KneeDeg = 14f;
    private float _bend;   // 0 = standing, 1 = fully bent

    private void LateUpdate()
    {
        // The VISIBLE body is the child "ModularAvatar" rig; the Animator on the guard's root drives a hidden logic rig (measured live).
        if (_bend < 0.001f) return;
        if (_visibleAnim == null)
            foreach (var a in GetComponentsInChildren<Animator>(true))
                if (a.isHuman && a.transform != transform) { _visibleAnim = a; break; }
        if (_visibleAnim == null) return;
        _visibleAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        Vector3 axis = transform.right;
        float b = _bend;
        Rot(HumanBodyBones.LeftUpperLeg,  -KneeDeg * b, axis);       // thighs forward, shins back: knees bend a little
        Rot(HumanBodyBones.RightUpperLeg, -KneeDeg * b, axis);
        Rot(HumanBodyBones.LeftLowerLeg,   2f * KneeDeg * b, axis);
        Rot(HumanBodyBones.RightLowerLeg,  2f * KneeDeg * b, axis);
        Rot(HumanBodyBones.Spine,      SpineDeg * b, axis);          // forward from the hips
        Rot(HumanBodyBones.Chest,      ChestDeg * b, axis);
        Rot(HumanBodyBones.UpperChest, UpperChestDeg * b, axis);
        Rot(HumanBodyBones.Neck,      -NeckKeepDeg * b, axis);       // and the head stays up: cancel most of the lean
        Rot(HumanBodyBones.Head,      -HeadKeepDeg * b, axis);
    }

    private void Rot(HumanBodyBones bone, float deg, Vector3 axis)
    {
        var t = _visibleAnim.GetBoneTransform(bone);
        if (t != null) t.rotation = Quaternion.AngleAxis(deg, axis) * t.rotation;
    }

    /// <summary>Turns him toward <see cref="_faceDir"/> if set, else toward the wave target.</summary>
    private void FaceTarget()
    {
        Vector3 d;
        if (_faceDir.HasValue) d = _faceDir.Value;
        else if (_waveTarget != null) { d = _waveTarget.position - transform.position; d.y = 0f; }
        else return;
        if (d.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d.normalized), turnSpeed * Time.deltaTime);
    }

    /// <summary>A car has stopped at the gate: he walks straight out of the door to <paramref name="spot"/> (beside the driver's window),
    /// bends over to look in, stands up and waves, then <paramref name="done"/> fires (the car then goes on). False = he is busy.</summary>
    public bool InspectCar(Transform car, Vector3 spot, System.Action done, CarMood mood = CarMood.Leaving)
    {
        if (car == null || _state != GuardState.Posted) return false;
        _carMood = mood;
        _standoff = false;
        _lookIn = true;
        _doneCb = done;
        // he stands beside the car's door: face the car square on (straight across, from his spot to the car's centre line)
        Vector3 toCab = car.position - spot; toCab.y = 0f;
        _faceDir = toCab.sqrMagnitude > 0.0001f ? toCab.normalized : (Vector3?)null;
        if (WaveAtCar(car, 1.6f, spot)) return true;
        _lookIn = false; _doneCb = null; _faceDir = null;
        return false;
    }

    /// <summary>The fired employee's scene: he walks out to <paramref name="spot"/>, faces <paramref name="face"/> and waves until
    /// <see cref="EndWaveEarly"/> (or <paramref name="seconds"/>). False = he is busy.</summary>
    public bool WaveAt(Transform face, Vector3 spot, float seconds, bool standoff = false)
    {
        if (face == null || _state != GuardState.Posted) return false;
        _lookIn = false; _doneCb = null;
        _carMood = CarMood.Leaving;
        _standoff = standoff;   // a fired worker: he squares up and points them off the property instead of waving
        if (WaveAtCar(face, seconds, spot)) return true;
        _standoff = false;
        return false;
    }

    public bool IsWavingNow => _state == GuardState.WavingAtCar;

    /// <summary>Just outside the shack door (where his straight walks start and end).</summary>
    public Vector3 DoorOutPoint => _doorOut;

    /// <summary>Stops a long wave (the fired employee is back in the car).</summary>
    public void EndWaveEarly()
    {
        _abortWave = true;
        if (_state == GuardState.WavingAtCar) _stateTimer = 0f;
    }

    private bool SlideToward(Vector3 goal) => StepToward(goal, walkSpeed);

    // ── Feet on the floor (2026-12-20) ───────────────────────────────────────────────────────────────
    // His scripted walks (agent off) used to move in 3D from wherever he stood to the goal: started from a raised NavMesh island (a car
    // baked into the mesh) he glided down through the air, and on the shack's concrete platform (no collider, not in the bake) he walked
    // with his feet 0.22 m in it. Now he moves flat and stands on the floor under him: the platform top on the platform, else the goal's
    // ground height.

    /// <summary>Floor height under <paramref name="p"/>: the shack platform's top over the platform, else <paramref name="groundY"/>.</summary>
    private static float FloorY(Vector3 p, float groundY) => ShackDeck.TryTopAt(p, out float top) ? top : groundY;

    private static Vector3 OnFloor(Vector3 p, float groundY) { p.y = FloorY(p, groundY); return p; }

    /// <summary>Ground height at his post: the NavMesh just outside the shack door (the yard is flat around the gate).</summary>
    private float GroundY => _hasDoorStep ? _doorStep.y : (_posted != null ? _posted.position.y : transform.position.y);

    /// <summary>Safety net (2026-12-20): NavMesh patches baked on top of vehicles sit 0.9-1.4 m up (hood / roof height). If his agent ever
    /// puts him up on one, he floats there and cannot path anywhere (walks in place). Drop him back to the floor-level NavMesh.</summary>
    private float _liftCheckAt;
    private void KeepFeetOnFloor()
    {
        if (_agent == null || !_agent.enabled || Time.time < _liftCheckAt) return;
        _liftCheckAt = Time.time + 0.25f;
        Vector3 pos = transform.position;
        float lift = pos.y - FloorY(pos, GroundY);
        if (lift < 0.45f) return;
        if (SampleFloor(pos, 4f, GroundY, out var at))
        {
            bool going = _agent.isOnNavMesh && _agent.hasPath && !_agent.isStopped;
            Vector3 dest = going ? _agent.destination : at;
            _agent.Warp(at);
            if (going && _agent.isOnNavMesh) _agent.SetDestination(dest);
            Debug.LogWarning($"[GuardController] {name} was {lift:F2} m above the floor at {pos} (state {_state}) - put back on the ground at {at}.");
        }
    }

    /// <summary>One flat step toward <paramref name="goal"/>, feet on the floor. True on arrival.</summary>
    private bool StepToward(Vector3 goal, float speed)
    {
        Vector3 pos = transform.position;
        Vector3 flat = new Vector3(goal.x - pos.x, 0f, goal.z - pos.z);
        float step = speed * Time.deltaTime;
        _sliding = true;
        if (flat.magnitude > step)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat.normalized), turnSpeed * Time.deltaTime);
            transform.position = OnFloor(pos + flat.normalized * step, goal.y);
            return false;
        }
        transform.position = OnFloor(goal, goal.y);
        _sliding = false;
        return true;
    }

    /// <summary>The NavMesh point nearest <paramref name="p"/> AT ITS OWN FLOOR LEVEL (within 0.5 m up or down). A plain SamplePosition takes
    /// the nearest point in 3D, which beside the outbound post was a NavMesh island baked on a car roof 1 m up (no path to anywhere):
    /// he was put on it, floated, and walked in place there (2026-12-20).</summary>
    private static bool SampleFloor(Vector3 p, float radius, out Vector3 at) => SampleFloor(p, radius, p.y, out at);

    /// <summary>As above, but the floor is measured from <paramref name="groundY"/> (the ground at his post), NOT from where he stands now:
    /// once he was up on a raised patch, his own height made the patch look like the floor and he stayed on it (2026-12-20).</summary>
    private static bool SampleFloor(Vector3 p, float radius, float groundY, out Vector3 at)
    {
        at = p;
        float floor = FloorY(p, groundY);
        float best = float.MaxValue; bool found = false;
        if (NavMesh.SamplePosition(p, out var h, radius, NavMesh.AllAreas) && Mathf.Abs(h.position.y - floor) < 0.5f)
        { at = h.position; return true; }
        // the nearest point is on another level: look around at floor level
        for (float r = 0.5f; r <= radius + 0.01f; r += 0.5f)
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                Vector3 q = new Vector3(p.x + Mathf.Cos(a) * r, floor, p.z + Mathf.Sin(a) * r);
                if (!NavMesh.SamplePosition(q, out var hq, 0.45f, NavMesh.AllAreas) || Mathf.Abs(hq.position.y - floor) >= 0.5f) continue;
                Vector3 d = hq.position - p; d.y = 0f;
                if (d.sqrMagnitude < best) { best = d.sqrMagnitude; at = hq.position; found = true; }
            }
        return found;
    }

    /// <summary>Agent on, standing on the floor-level NavMesh where he is (enabling an agent snaps it to the nearest mesh in 3D).</summary>
    private void EnableAgentOnFloor(Vector3 near, float radius)
    {
        if (_agent == null) return;
        _agent.enabled = true;
        if (SampleFloor(near, radius, GroundY, out var at)) _agent.Warp(at);
        else if (_hasDoorStep) _agent.Warp(_doorStep);
    }

    // He only hands over to the next job (agent back on) once he is back at the door: re-enabling the agent beside a car snapped him
    // onto the NavMesh straight into it (2026-12-17).
    private bool AtDoor { get { Vector3 d = transform.position - _doorOut; d.y = 0f; return d.sqrMagnitude < 1.4f; } }

    private void ClearStraight() { _straightSpot = null; _keepAgentOff = false; _abortWave = false; _sliding = false; }

    /// <summary>He is outside with the agent off (cut short): put the agent back on the NavMesh where he stands.</summary>
    private void RestoreAgentOutside()
    {
        ClearStraight();
        if (_agent == null) return;
        EnableAgentOnFloor(transform.position, 3f);
    }

    private void FinishWaveCallback()
    {
        _lookIn = false;
        _faceDir = null;
        _bend = 0f;
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);   // stand up straight (keep the way he faces)
        var cb = _doneCb; _doneCb = null;
        cb?.Invoke();
    }

    // The post is INSIDE the shack, where there is no NavMesh: the agent used to slide to the nearest mesh edge (the shack wall) and stand
    // in it. Now he walks to the door step on the NavMesh, then slides (agent off) to his post, and back out when he has work.
    private Vector3 _doorStep;
    private bool _hasDoorStep;
    private bool _inside;
    private bool _sliding;
    private float _doorWaitSince = -1f;
    private GuardState _lastDoorState;
    private System.Action _afterLeave;

    [Header("Movement")]
    [SerializeField] private float walkSpeed        = 1.4f;   // matches the new Walk_Male clip (~1.3 m/s)
    [SerializeField] private float turnSpeed        = 240f;
    [SerializeField] private float arrivedThreshold = 0.5f;

    [Header("Timing")]
    // All halved per Tad's "cut any time delays in half" request.
    [SerializeField] private float waitAtGateStop = 1.5f;  // was 3
    [SerializeField] private float waitBeforeOpen = 0.5f;  // was 1
    [SerializeField] private float waitAtCheckRear = 1f;   // was 2
    [SerializeField] private float waitWavingIn   = 1.0f;  // was 2

    [Header("Audio")]
    [SerializeField] private AudioClip footstepClip;
    [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.4f;
    public AudioClip FootstepClip => footstepClip;

    [Header("State (read-only)")]
    [SerializeField] private GuardState _state = GuardState.Posted;

    private Transform _posted;
    private Transform _exitPost;
    private Transform _gateStop;
    private Transform _checkRear1;
    private Transform _checkRear2;
    private Gate_Open_Close _gateArm;

    private float           _stateTimer;
    private System.Action   _onCleared;
    private Animator        _animator;
    private Animator        _visibleAnim;
    private NavMeshAgent    _agent;
    private AudioSource     _footstepSource;
    private TruckController _currentTruck;

    private static readonly int IsWalking = Animator.StringToHash("IsWalking");
    private static readonly int IsWaving  = Animator.StringToHash("IsWaving");

    public GuardState State => _state;

    // ── Guards on duty (2026-12-17) ─────────────────────────────────────────────────────────────────────
    // The guard is a HIRED Security employee now (GuardPost adds this component when the player picks "Work at Guard Shack"); the
    // placeholder NPC the shack used to spawn is gone. Everything that wants "the guard" reads these instead of a scene search.
    private static readonly System.Collections.Generic.List<GuardController> s_onDuty = new();

    /// <summary>The guard working the shack (inbound gate, truck inspections), or null if nobody is posted.</summary>
    public static GuardController Shack
    {
        get { foreach (var g in s_onDuty) if (g != null && g.isActiveAndEnabled && g.Post == 0) return g; return null; }
    }

    /// <summary>The second guard, out front on the outbound gate, or null.</summary>
    public static GuardController Outbound
    {
        get { foreach (var g in s_onDuty) if (g != null && g.isActiveAndEnabled && g.Post == 1) return g; return null; }
    }

    /// <summary>Who checks cars leaving and faces a fired worker: the outbound guard if there is one, else the shack guard.</summary>
    public static GuardController ForCars
    {
        get
        {
            var o = Outbound; var s = Shack;
            if (o != null && (!o.IsPatrolling || s == null)) return o;   // out on a night round: the shack guard takes the cars
            return s != null ? s : o;
        }
    }

    /// <summary>0 = the shack (inbound), 1 = out front on the outbound gate.</summary>
    public int Post { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_onDuty.Clear(); s_yard = null; }

    private void OnEnable()  { if (!s_onDuty.Contains(this)) s_onDuty.Add(this); }
    private void OnDisable() { s_onDuty.Remove(this); }

    /// <summary>Copies the tuning (speeds, waits, footstep sound) from the old guard prefab's component, so a hired guard moves and
    /// sounds exactly like the placeholder did.</summary>
    public void CopySettingsFrom(GuardController template)
    {
        if (template == null) return;
        walkSpeed = template.walkSpeed; turnSpeed = template.turnSpeed; arrivedThreshold = template.arrivedThreshold;
        waitAtGateStop = template.waitAtGateStop; waitBeforeOpen = template.waitBeforeOpen;
        waitAtCheckRear = template.waitAtCheckRear; waitWavingIn = template.waitWavingIn;
        footstepClip = template.footstepClip; footstepVolume = template.footstepVolume;
        SetupAgentAndAudio();
    }

    /// <summary>He leaves the post (fired, sent to patrol, replaced): anything waiting on him is let go so no truck or car is stuck at the
    /// gate, and he is left standing on the NavMesh just outside the shack door.</summary>
    public void Retire()
    {
        StopWaveAnim();
        EndPreCheck(cleared: false);   // a truck he was checking in early gets the normal check at the gate
        _bend = 0f; _lookIn = false; _faceDir = null; _waveTarget = null; _sliding = false;
        _standoff = false; _carMood = CarMood.Leaving; _patrol.Clear();
        if (_currentTruck != null) { _currentTruck.CloseTrailerDoors(); _currentTruck = null; }
        var cleared = _onCleared; _onCleared = null;
        var waiting = new System.Collections.Generic.List<System.Action>();
        if (cleared != null) waiting.Add(cleared);
        while (_pending.Count > 0) { var p = _pending.Dequeue(); if (p.cleared != null) waiting.Add(p.cleared); }
        foreach (var r in _carReqs) if (r.done != null) waiting.Add(r.done);
        _carReqs.Clear();
        var done = _doneCb; _doneCb = null; if (done != null) waiting.Add(done);
        if (waiting.Count > 0) _gateArm?.RaiseArm();
        foreach (var w in waiting) { try { w(); } catch (System.Exception ex) { Debug.LogWarning($"[GuardController] {name}: a gate callback failed while leaving the post: {ex.Message}"); } }
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        if (_footstepSource != null) _footstepSource.Stop();
        _animator?.SetBool(IsWalking, false);
        if (_inside && _hasDoorStep) transform.position = _doorStep;
        _inside = false;
        ClearStraight();
        if (_agent != null)
        {
            EnableAgentOnFloor(transform.position, 3f);
            if (_agent.isOnNavMesh) _agent.isStopped = false;
        }
        _state = GuardState.Posted;
    }

    // ── Pre-checking trucks waiting in line (the outbound guard, Post 1; Mr Savage 2026-12-17) ─────────────────────────────────
    // With nothing else to do he checks in the trucks 2nd and 3rd in the gate line: the very same walk round the truck the shack
    // guard does at the gate (driver's door, along the trailer, the rear doors, back, wave), with the gate's anchors moved onto the
    // waiting truck (temporary children, so they follow it if it moves up). The truck then drives straight through at the gate.
    private bool _preCheck;
    private TruckController _preTruck;
    private Transform _savedGateStop, _savedRear1, _savedRear2;
    private readonly System.Collections.Generic.List<GameObject> _preAnchors = new();
    private float _preScanAt;
    private static TruckYardManager s_yard;

    /// <summary>True while he is checking in a truck that is still waiting in line.</summary>
    public bool IsPreChecking => _preCheck;

    private static TruckYardManager Yard()
    {
        if (s_yard == null) s_yard = FindAnyObjectByType<TruckYardManager>();
        return s_yard;
    }

    /// <summary>Starts checking in <paramref name="truck"/> where it waits in line. False if he is busy or the gate has no anchors.</summary>
    public bool BeginPreCheck(TruckController truck)
    {
        if (truck == null || _state != GuardState.Posted || _preCheck) return false;
        if (_gateStop == null || _checkRear1 == null || _checkRear2 == null) return false;
        var yard = Yard();
        if (yard == null || !yard.GateStopPosition.HasValue || !yard.GateEnterNoTurnPosition.HasValue) return false;

        // The gate's frame: where the truck stops for the check, facing the way it drives through.
        Vector3 origin = yard.GateStopPosition.Value;
        Vector3 fwd = yard.GateEnterNoTurnPosition.Value - origin; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) return false;
        Quaternion gateFrame = Quaternion.LookRotation(fwd.normalized);
        Vector3 tf = truck.transform.forward; tf.y = 0f;
        Quaternion truckFrame = tf.sqrMagnitude > 0.01f ? Quaternion.LookRotation(tf.normalized) : gateFrame;

        Transform Make(Transform src, string n)
        {
            Vector3 local = Quaternion.Inverse(gateFrame) * (src.position - origin);
            var go = new GameObject("GuardPreCheck_" + n);
            go.transform.SetParent(truck.transform, true);
            go.transform.position = truck.transform.position + truckFrame * local;
            go.transform.rotation = truckFrame * (Quaternion.Inverse(gateFrame) * src.rotation);
            _preAnchors.Add(go);
            return go.transform;
        }

        _savedGateStop = _gateStop; _savedRear1 = _checkRear1; _savedRear2 = _checkRear2;
        _gateStop   = Make(_savedGateStop, "GateStop");
        _checkRear1 = Make(_savedRear1, "CheckRear1");
        _checkRear2 = Make(_savedRear2, "CheckRear2");
        _preCheck = true;
        _preTruck = truck;
        truck.PreCheckBy = this;
        _currentTruck = truck;
        _onCleared = null;
        SystemsLogWindow.LogGuard($"{DisplayName} walks down the line to check in {truck.name} early.");
        LeaveShackThen(() => SetDestination(GuardState.MovingToGateStop, _gateStop.position));
        return true;
    }

    private string DisplayName
    {
        get { var id = GetComponent<EmployeeIdentity>(); return id != null && id.Record != null ? id.Record.employeeName : name; }
    }

    /// <summary>True once he has reached the truck and begun the check (from then on the truck waits for him at the gate).</summary>
    public bool PreCheckStarted => _preCheck && _state != GuardState.LeavingShack && _state != GuardState.MovingToGateStop;

    /// <summary>The truck reached the gate before he got to it: the shack guard checks it there, and he goes back to his post.</summary>
    public void CancelPreCheck()
    {
        if (!_preCheck) return;
        EndPreCheck(cleared: false);
        if (_state == GuardState.LeavingShack) _afterLeave = () => SetDestination(GuardState.MovingBackToPosted, _hasDoorStep ? _doorStep : _posted.position);
        else if (_posted != null) SetDestination(GuardState.MovingBackToPosted, _hasDoorStep ? _doorStep : _posted.position);
    }

    /// <summary>Puts the gate's own anchors back after a pre-check.</summary>
    private void EndPreCheck(bool cleared)
    {
        if (!_preCheck) return;
        var t = _preTruck;
        _preCheck = false; _preTruck = null;
        if (_savedGateStop != null) _gateStop = _savedGateStop;
        if (_savedRear1 != null) _checkRear1 = _savedRear1;
        if (_savedRear2 != null) _checkRear2 = _savedRear2;
        foreach (var go in _preAnchors) if (go != null) Destroy(go);
        _preAnchors.Clear();
        if (_currentTruck == t) _currentTruck = null;
        if (t != null)
        {
            if (cleared) { t.MarkPreCleared(); SystemsLogWindow.LogGuard($"{t.name} is checked in early and will roll straight through the gate."); }
            else t.PreCheckAbandoned();
        }
    }

    /// <summary>Outbound guard, idle: check in the next truck waiting 2nd or 3rd in line.</summary>
    private void TryPreCheckNext()
    {
        if (Post != 1 || _state != GuardState.Posted || _preCheck || CarWaiting || _carReqs.Count > 0 || _pending.Count > 0) return;
        if (Time.time < _preScanAt) return;
        _preScanAt = Time.time + 1f;
        var yard = Yard();
        if (yard == null) return;
        var line = yard.GateQueue;
        for (int i = 1; i < line.Count && i <= 2; i++)
        {
            var t = line[i];
            if (t == null || t.PreCleared || t.PreCheckBy != null || !t.StoppedInLine) continue;
            if (BeginPreCheck(t)) return;
        }
    }

    /// <summary>The spot at the trailer's rear, moved up to the doors when it is a short LTL trailer.</summary>
    private Vector3 RearSpot(Transform anchor)
    {
        if (_currentTruck == null || !_currentTruck.IsLtl) return anchor.position;
        Vector3 f = _currentTruck.transform.forward; f.y = 0f;
        return anchor.position + f.normalized * _currentTruck.TrailerCut;
    }

    /// <summary>The anchor he is walking to in this state (pre-check only: the anchors ride on a truck that may move up the line).</summary>
    private Transform AnchorFor(GuardState s) => s switch
    {
        GuardState.MovingToGateStop or GuardState.MovingBackToGateStop => _gateStop,
        GuardState.MovingToCheckRear1 or GuardState.MovingBackToCheckRear1 => _checkRear1,
        GuardState.MovingToCheckRear2 => _checkRear2,
        _ => null
    };

    private void Awake()
    {
        _animator = GetComponentInChildren<Animator>();
        // The bend rotates bones AFTER the animation each frame; a culled (off-screen) animator stops rewriting them, so the rotation
        // would pile up frame after frame (a foot measured 1.6 m up).
        if (_animator != null) _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (var a in GetComponentsInChildren<Animator>(true))
            if (a.isHuman && a.transform != transform) { DuckUnder.Attach(a); break; }      // the body that is drawn
        _agent    = GetComponent<NavMeshAgent>();
        SetupAgentAndAudio();
    }

    private void SetupAgentAndAudio()
    {
        // Setup NavMeshAgent for script-controlled movement
        if (_agent != null)
        {
            _agent.speed = walkSpeed;
            _agent.angularSpeed = turnSpeed;
            _agent.stoppingDistance = arrivedThreshold;
            _agent.acceleration = 12f;
        }

        // Setup audio for footsteps
        if (footstepClip != null)
        {
            if (_footstepSource == null) _footstepSource = gameObject.AddComponent<AudioSource>();
            _footstepSource.clip = footstepClip;
            _footstepSource.loop = true;
            _footstepSource.volume = footstepVolume;
            _footstepSource.spatialBlend = 1f;
            _footstepSource.playOnAwake = false;
        }
    }

    public void Init(Transform posted, Transform exitPost, Transform gateStop,
                     Transform checkRear1, Transform checkRear2, Gate_Open_Close gateArm = null, bool walkInFromDoor = false)
    {
        _posted     = posted;
        _exitPost   = exitPost;
        _gateStop   = gateStop;
        _checkRear1 = checkRear1;
        _checkRear2 = checkRear2;
        _gateArm    = gateArm;

        // The shack door: the ExitPost anchor sits right outside it (measured live: door mesh x 6.28, ExitPost x 5.34, same z). The old
        // search for a transform NAMED "GS_Door" found an empty group at the FRONT of the shack (3 m off), which sent him round the front
        // wall to the corner bollard every time (2026-12-16).
        _hasDoorStep = false;
        _doorOut = Vector3.zero;
        if (exitPost != null)
        {
            _doorOut = new Vector3(exitPost.position.x, posted != null ? posted.position.y : exitPost.position.y, exitPost.position.z);
            if (SampleFloor(exitPost.position, 2f, out var hit)) { _doorStep = hit; _hasDoorStep = true; }
            else { _doorStep = exitPost.position; _hasDoorStep = true; }
        }
        else if (posted != null) { _doorOut = posted.position; _doorStep = posted.position; _hasDoorStep = true; }

        _state = GuardState.Posted;
        if (posted != null)
        {
            // start inside the shack, agent off (there is no mesh in there)
            if (_agent != null) _agent.enabled = false;
            if (walkInFromDoor && _hasDoorStep)
            {
                // A hired guard who has just walked to the door: the same short scripted walk in that he does after every job.
                _inside = false;
                _state = GuardState.EnteringShack;
            }
            else
            {
                transform.position = OnFloor(posted.position, posted.position.y);   // on the shack's platform, not in it
                transform.rotation = posted.rotation;
                _inside = true;
            }
        }
    }

    /// <summary>Runs <paramref name="next"/> now, or after he has walked out of the shack if he is inside it.</summary>
    private void LeaveShackThen(System.Action next)
    {
        if (!_inside || !_hasDoorStep) { if (_agent != null && !_agent.enabled) EnableAgentOnFloor(transform.position, 3f); next(); return; }
        _afterLeave = next;
        _state = GuardState.LeavingShack;
    }

    private Transform _waveTarget;

    /// <summary>The guard steps out of the shack (to the exit post), faces the car and waves for
    /// <paramref name="seconds"/>, then walks back. Used for employees driving in and out. Does nothing
    /// unless the guard is idle at his post (a truck inspection always wins).</summary>
    public bool WaveAtCar(Transform car, float seconds, Vector3? straightSpot = null)
    {
        if (car == null || _state != GuardState.Posted) return false;
        _waveTarget = car;
        _stateTimer = seconds;
        _waveSeconds = seconds;
        _abortWave = false;
        _straightSpot = straightSpot;
        _keepAgentOff = straightSpot.HasValue;
        LeaveShackThen(() =>
        {
            if (_straightSpot.HasValue)
            {
                if (_agent != null) _agent.enabled = false;
                _state = GuardState.WalkingToSpot;
            }
            else if (_exitPost != null) SetDestination(GuardState.MovingToWaveSpot, _exitPost.position);
            else BeginWaving();
        });
        return true;
    }

    private MoodClipPlayer _clipPlayer;
    private bool _clipWave;

    /// <summary>Starts the wave: Mr Savage's Mixamo clip (Happy/Male_Regular_Body@Waving) from the mood clip library; falls back to the
    /// old IsWaving animator bool when the clip is missing or will not play on this rig (2026-12-16).</summary>
    private void StartWaveAnim(float seconds)
    {
        // GuardFlair's versions (2026-12-17): the standoff with a fired worker, a salute for a worker on time, a curt wave for a late one.
        var fl = Flair;
        if (fl != null && _state == GuardState.WavingAtCar)
        {
            if (_standoff && fl.BeginStandoff(_waveTarget, seconds)) { _clipWave = false; return; }
            if (_carMood == CarMood.OnTime && fl.Salute(seconds)) { _clipWave = false; return; }
            if (_carMood == CarMood.Late) fl.Grumble();
        }
        AnimationClip clip = null;
        var lib = MoodClipLibrary.Instance;
        if (lib != null)
            foreach (var e in lib.entries)
                if (e != null && e.clip != null && e.clip.name.IndexOf("Waving", System.StringComparison.OrdinalIgnoreCase) >= 0) { clip = e.clip; break; }
        if (clip != null)
        {
            _clipPlayer = MoodClipPlayer.For(this);
            _clipWave = _clipPlayer != null && _clipPlayer.Play(clip, Mathf.Max(seconds, clip.length));
        }
        if (!_clipWave) _animator?.SetBool(IsWaving, true);
    }

    private void NoteLookIn()
    {
        var f = Flair;
        if (f != null && _carMood == CarMood.Late) f.SuspiciousLook(_lookTotal);
    }

    private void StopWaveAnim()
    {
        var f = Flair;
        if (f != null) f.EndGesture();
        if (_clipWave && _clipPlayer != null) _clipPlayer.Stop();
        _clipWave = false;
        _animator?.SetBool(IsWaving, false);
    }

    private void BeginWaving()
    {
        _state = GuardState.WavingAtCar;
        StopMovement();
        StartWaveAnim(_stateTimer);
    }

    private void EndWaving()
    {
        StopWaveAnim();
        FinishWaveCallback();
        _waveTarget = null;
        _standoff = false;
        _carMood = CarMood.Leaving;
        if (_straightSpot.HasValue) { _state = GuardState.WalkingBack; return; }   // back the straight way he came
        if (_posted != null) SetDestination(GuardState.MovingBackToPosted, _hasDoorStep ? _doorStep : _posted.position);
        else _state = GuardState.Posted;
    }

    public void BeginInspection(TruckController truck, System.Action onCleared)
    {
        // A truck arriving while he is out for a car (walking there, looking in, waving) WAITS: it used to cancel the car check
        // on the spot, so he walked over and turned straight back (2026-12-17).
        if (_state == GuardState.WalkingBack && AtDoor) { RestoreAgentOutside(); _inside = false; _state = GuardState.Posted; }
        if (_state == GuardState.EnteringShack) { ClearStraight(); _inside = true; _state = GuardState.Posted; }   // turn round in the doorway
        if (_state != GuardState.Posted)
        {
            // 2026-12-16: this used to clear the truck on the spot (no inspection), so the truck right behind one just waved
            // in rolled through the gate without stopping (the guard was still walking back to his post). It waits its turn now.
            _pending.Enqueue((truck, onCleared));
            return;
        }
        _currentTruck = truck;
        _onCleared    = onCleared;

        // Out the door, straight round to the truck (the NavMesh path hugs the shack): no detour via the exit post.
        LeaveShackThen(() => SetDestination(GuardState.MovingToGateStop, _gateStop.position));
    }

    private readonly System.Collections.Generic.Queue<(TruckController truck, System.Action cleared)> _pending = new();
    private readonly System.Collections.Generic.List<(Transform car, Vector3 spot, System.Action done, CarMood mood)> _carReqs = new();

    /// <summary>A car is stopped at the gate and wants checking. He does it as soon as he is free, BEFORE any truck still waiting
    /// (but never in the middle of the truck he is on). The callback fires when the car may go.</summary>
    public void RequestCarCheck(Transform car, Vector3 spot, System.Action done, CarMood mood = CarMood.Leaving)
    {
        if (car == null) return;
        foreach (var r in _carReqs) if (r.car == car) return;
        if (_carReqs.Count == 0 && InspectCar(car, spot, done, mood)) return;
        _carReqs.Add((car, spot, done, mood));
    }

    /// <summary>Set by something that is about to call <see cref="WaveAt"/> (the fired employee's scene) so queued trucks do not take him first.</summary>
    public bool CarWaiting;

    /// <summary>The car gave up waiting / was removed.</summary>
    public void CancelCarCheck(Transform car) { _carReqs.RemoveAll(r => r.car == car); }

    private void Update()
    {
        KeepFeetOnFloor();
        UpdateAnimationState();
        UpdateAudio();

        // A car at the outbound gate has PRIORITY over the trucks still queued: as soon as he has finished the truck he is on, he goes to the car.
        // Then the trucks (walking back / stepping into the shack counts as free: turn round).
        _carReqs.RemoveAll(r => r.car == null);
        if (_carReqs.Count > 0 || _pending.Count > 0 || CarWaiting)
        {
            if (_state == GuardState.MovingBackToPosted) _state = GuardState.Posted;
            else if (IsPatrolling) { _patrol.Clear(); _inside = false; _state = GuardState.Posted; }   // the round is cut short: straight to the job
            else if (_state == GuardState.WalkingBack && AtDoor) { RestoreAgentOutside(); _inside = false; _state = GuardState.Posted; }
            else if (_state == GuardState.EnteringShack) { ClearStraight(); _inside = true; _state = GuardState.Posted; }
            if (_state == GuardState.Posted)
            {
                if (_carReqs.Count > 0)
                {
                    var r = _carReqs[0];
                    if (InspectCar(r.car, r.spot, r.done, r.mood)) _carReqs.RemoveAt(0);
                }
                else if (!CarWaiting && _pending.Count > 0)
                {
                    var p = _pending.Dequeue();
                    BeginInspection(p.truck, p.cleared);
                }
            }
        }

        // Outbound guard: the truck he was checking in early is gone (drove off, despawned) -> back to his post.
        if (_preCheck && _preTruck == null)
        {
            EndPreCheck(cleared: false);
            StopWaveAnim();
            if (_posted != null) SetDestination(GuardState.MovingBackToPosted, _hasDoorStep ? _doorStep : _posted.position);
        }
        // ...and the truck may move up the line while he walks round it: keep walking to where its anchor is NOW.
        if (_preCheck && _agent != null && _agent.enabled && _agent.isOnNavMesh)
        {
            var a = AnchorFor(_state);
            if (a != null)
            {
                Vector3 spot = a == _checkRear1 || a == _checkRear2 ? RearSpot(a) : a.position;
                Vector3 d = spot - _agent.destination; d.y = 0f;
                if (d.sqrMagnitude > 0.25f) { _agent.isStopped = false; _agent.SetDestination(spot); }
            }
        }
        TryPreCheckNext();

        switch (_state)
        {
            case GuardState.MovingToExitPost:
                if (HasArrived())
                    SetDestination(GuardState.MovingToGateStop, _gateStop.position);
                break;

            case GuardState.MovingToGateStop:
                if (HasArrived())
                {
                    _state      = GuardState.WaitingAtGateStop;
                    _stateTimer = waitAtGateStop * CheckTimeFactor;
                    StopMovement();
                }
                break;

            case GuardState.WaitingAtGateStop:
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f)
                    SetDestination(GuardState.MovingToCheckRear1, RearSpot(_checkRear1));
                break;

            case GuardState.MovingToCheckRear1:
                if (HasArrived())
                    SetDestination(GuardState.MovingToCheckRear2, RearSpot(_checkRear2));
                break;

            case GuardState.MovingToCheckRear2:
                if (HasArrived())
                {
                    _state      = GuardState.TurningToInspectRear;
                    StopMovement();
                }
                break;

            case GuardState.TurningToInspectRear:
                // Face the passenger-side rear trailer door of the truck being inspected.
                // Falls back to the CheckRear2 anchor's rotation if the door is missing.
                Quaternion targetRot;
                Transform door = _currentTruck != null ? _currentTruck.PassengerDoor : null;
                if (door != null)
                {
                    Vector3 toDoor = door.position - transform.position;
                    toDoor.y = 0f;
                    targetRot = toDoor.sqrMagnitude > 0.01f
                        ? Quaternion.LookRotation(toDoor.normalized)
                        : transform.rotation;
                }
                else
                {
                    targetRot = _checkRear2 != null ? _checkRear2.rotation : transform.rotation;
                }

                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
                if (Quaternion.Angle(transform.rotation, targetRot) < 0.5f)
                {
                    _state      = GuardState.WaitingToOpenTrailer;
                    _stateTimer = waitBeforeOpen * CheckTimeFactor;
                }
                break;

            case GuardState.WaitingToOpenTrailer:
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f)
                {
                    if (_currentTruck != null)
                        _currentTruck.OpenTrailerDoors();

                    _state      = GuardState.InspectingTrailer;
                    _stateTimer = waitAtCheckRear * CheckTimeFactor;
                }
                break;

            case GuardState.InspectingTrailer:
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f)
                {
                    if (_currentTruck != null)
                        _currentTruck.CloseTrailerDoors();

                    SetDestination(GuardState.MovingBackToCheckRear1, RearSpot(_checkRear1));
                }
                break;

            case GuardState.MovingBackToCheckRear1:
                if (HasArrived())
                    SetDestination(GuardState.MovingBackToGateStop, _gateStop.position);
                break;

            case GuardState.MovingBackToGateStop:
                if (HasArrived())
                {
                    // Tad's spec: the gate arm stays down through the whole inspection and only
                    // raises right here — the guard is back at the driver, about to wave them
                    // through — not the instant the truck's collider touched the trigger (the old,
                    // confirmed-premature behavior). Fires before the wave itself, per "right before
                    // he waves to go in."
                    if (!_preCheck) _gateArm?.RaiseArm();   // a truck checked in early is not at the arm yet

                    _state      = GuardState.WavingIn;
                    _stateTimer = waitWavingIn * CheckTimeFactor;
                    StopMovement();
                    StartWaveAnim(_stateTimer);
                    { var f = Flair; if (f != null) f.Nod(); }   // a nod to the driver as he waves them in (2026-12-17)
                }
                break;

            case GuardState.WavingIn:
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f)
                {
                    StopWaveAnim();
                    if (_preCheck) EndPreCheck(cleared: true);
                    GrowthService.Award(GetComponent<EmployeeIdentity>(), GrowthRules.TruckChecked);
                    _onCleared?.Invoke();
                    _onCleared = null;
                    SetDestination(GuardState.MovingBackToPosted, _hasDoorStep ? _doorStep : _posted.position);
                }
                break;

            case GuardState.MovingToWaveSpot:
                if (HasArrived())
                {
                    if (_lookIn) { _state = GuardState.LookingIn; _lookTotal = LookTotal(); NoteLookIn(); _stateTimer = _lookTotal; StopMovement(); }
                    else BeginWaving();
                }
                break;

            case GuardState.WalkingToSpot:
                if (_straightSpot.HasValue && !SlideToward(_straightSpot.Value)) break;
                if (_abortWave) EndWaving();
                else if (_lookIn) { _state = GuardState.LookingIn; _lookTotal = LookTotal(); NoteLookIn(); _stateTimer = _lookTotal; }
                else BeginWaving();
                break;

            case GuardState.WalkingBack:
                if (SlideToward(_doorOut)) _state = GuardState.EnteringShack;
                break;

            case GuardState.LookingIn:
            {
                // Turn square to the car (yaw only), and bend forward (pitch) from the waist: the whole body pivots at the feet. The old
                // version set the Animator's localRotation, and the Animator is on the guard's ROOT, so that wiped his facing every frame.
                _stateTimer -= Time.deltaTime;
                float elapsed = _lookTotal - _stateTimer;
                // down over 1.2 s, hold (3 s), then slowly back up over 1.5 s; the bend itself is done on the bones in LateUpdate
                float down = Mathf.Clamp01(elapsed / LookDownSeconds);
                float up   = Mathf.Clamp01(_stateTimer / LookUpSeconds);
                float k = Mathf.Min(down, up);
                _bend = k * k * (3f - 2f * k);
                float bend = 0f;   // the root stays upright
                Vector3 want = _faceDir ?? (_waveTarget != null ? _waveTarget.position - transform.position : transform.forward);
                want.y = 0f;
                float yaw = transform.eulerAngles.y;
                if (want.sqrMagnitude > 0.01f)
                    yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg, turnSpeed * Time.deltaTime);
                transform.rotation = Quaternion.Euler(bend, yaw, 0f);
                if (_stateTimer <= 0f)
                {
                    transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    _bend = 0f;
                    _stateTimer = _waveSeconds;
                    BeginWaving();
                }
                break;
            }

            case GuardState.EnteringShack:
            case GuardState.LeavingShack:
            {
                bool entering = _state == GuardState.EnteringShack;
                if (Post == 0)
                {
                    var shackDoor = GuardShackDoor.Nearest(_doorOut, 3.5f);
                    if (shackDoor != null)
                    {
                        if (_lastDoorState != _state) { _lastDoorState = _state; _doorWaitSince = Time.time; }
                        shackDoor.Shut = false;
                        // Give the door a brief moment to swing open before stepping through it (never wait forever).
                        if (!shackDoor.IsOpenEnough && Time.time - _doorWaitSince < 0.75f)
                        {
                            _sliding = false;
                            break;
                        }
                    }
                }
                Vector3 goal = entering ? _posted.position : (_keepAgentOff ? _doorOut : _doorStep);
                if (!StepToward(goal, walkSpeed * 0.8f)) break;
                _lastDoorState = GuardState.Posted;
                if (entering)
                {
                    ClearStraight();
                    _inside = true;
                    transform.rotation = _posted.rotation;
                    _state = GuardState.Posted;
                }
                else
                {
                    _inside = false;
                    if (_agent != null && !_keepAgentOff)   // a straight walk to a car keeps the agent off
                    {
                        _agent.enabled = true;
                        if (_agent.isOnNavMesh) _agent.Warp(_doorStep);
                    }
                    var next = _afterLeave; _afterLeave = null;
                    if (next != null) next(); else _state = GuardState.Posted;
                }
                break;
            }

            case GuardState.WavingAtCar:
                FaceTarget();
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f || _waveTarget == null) EndWaving();
                break;

            case GuardState.Patrolling:
                if (_patrolIdx >= _patrol.Count) { SetDestination(GuardState.MovingBackToPosted, _hasDoorStep ? _doorStep : _posted.position); break; }
                _stateTimer -= Time.deltaTime;   // a leg that cannot finish (blocked path) ends after 45 s
                if (HasArrived() || _stateTimer <= 0f)
                {
                    StopMovement();
                    _state = GuardState.PatrolLooking;
                    _stateTimer = 3.5f;
                }
                break;

            case GuardState.PatrolLooking:
            {
                // turn slowly one way then the other while the beam sweeps
                float a = Mathf.Sin(Time.time * 1.1f) * 50f * Time.deltaTime;
                transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y + a, 0f);
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f)
                {
                    _patrolIdx++;
                    if (_patrolIdx < _patrol.Count) { SetDestination(GuardState.Patrolling, _patrol[_patrolIdx]); _stateTimer = 45f; }
                    else
                    {
                        _patrol.Clear();
                        SetDestination(GuardState.MovingBackToPosted, _hasDoorStep ? _doorStep : _posted.position);
                    }
                }
                break;
            }

            case GuardState.MovingBackToPosted:
                if (HasArrived())
                {
                    StopMovement();
                    if (_hasDoorStep && _posted != null)
                    {
                        if (_agent != null) _agent.enabled = false;   // no NavMesh inside the shack
                        _state = GuardState.EnteringShack;
                    }
                    else
                    {
                        _state = GuardState.Posted;
                        transform.rotation = _posted.rotation;
                    }
                }
                break;
        }
    }

    private void SetDestination(GuardState nextState, Vector3 pos)
    {
        _state = nextState;
        if (_agent != null && _agent.isOnNavMesh)
        {
            _agent.isStopped = false;
            _agent.SetDestination(pos);
        }
    }

    private bool HasArrived()
    {
        if (_agent == null || !_agent.isOnNavMesh) return true;
        if (!_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance)
        {
            if (!_agent.hasPath || _agent.velocity.sqrMagnitude < 0.01f)
                return true;
        }
        return false;
    }

    private void StopMovement()
    {
        if (_agent != null && _agent.isOnNavMesh)
        {
            _agent.isStopped = true;
            _agent.velocity = Vector3.zero;
        }
    }

    private void UpdateAnimationState()
    {
        if (_animator == null) return;

        bool moving = _sliding || (_agent != null && _agent.enabled && _agent.velocity.sqrMagnitude > 0.1f);
        _animator.SetBool(IsWalking, moving);
    }

    private void UpdateAudio()
    {
        if (_footstepSource == null) return;

        bool moving = (_sliding || (_agent != null && _agent.enabled && _agent.velocity.sqrMagnitude > 0.1f)) && !(_state == GuardState.WavingIn || _state == GuardState.InspectingTrailer || _state == GuardState.WaitingAtGateStop);
        
        if (moving && !_footstepSource.isPlaying)
            _footstepSource.Play();
        else if (!moving && _footstepSource.isPlaying)
            _footstepSource.Stop();
    }
}
