using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Drives the MaleStaff animator and agent heading. Owns visual rotation
/// (UpdateRotation=false on the NavMeshAgent); writes it in LateUpdate so it
/// wins the ordering battle against NavMeshAgent's internal PreLateUpdate step.
///
/// Animation rules (highest priority first):
///   1. Climbing / JumpingDown  — override everything
///   2. Waving                  — agent is stuck with no waypoints
///   3. Walk + Turn             — agent is mid-path
///   4. Idle                    — everything else
/// </summary>
public class AgentAnimation : MonoBehaviour
{
    private NavMeshAgent        _agent;
    private Animator            _animator;

    // The staff controllers do not all carry every parameter (FemaleStaff has no IsWaving ...). Animator.SetBool on a missing
    // parameter logs "Parameter 'X' does not exist" every frame, which the bot counted as a bug (block 18). Set only what exists.
    private System.Collections.Generic.HashSet<int> _paramHashes;
    private RuntimeAnimatorController _paramsFor;
    private void SafeSetBool(string name, bool value)
    {
        if (_animator == null) return;
        if (_paramHashes == null || _paramsFor != _animator.runtimeAnimatorController)
        {
            _paramsFor = _animator.runtimeAnimatorController;
            _paramHashes = new System.Collections.Generic.HashSet<int>();
            if (_animator.isActiveAndEnabled && _paramsFor != null)
                foreach (var prm in _animator.parameters) if (prm.type == AnimatorControllerParameterType.Bool) _paramHashes.Add(prm.nameHash);
        }
        int h = Animator.StringToHash(name);
        if (_paramHashes.Contains(h)) _animator.SetBool(h, value);
    }
    private AiNavigation        _navigation;
    private Rigidbody           _rb;
    private NoWaypointIndicator _indicator;

    [Header("Movement")]
    [Tooltip("Base walk speed set on the NavMeshAgent.")]
    [SerializeField] private float walkSpeed         = 1.4f;   // matches the Polyperfect Walk_Male/Female clips (~1.3-1.4 m/s) so feet don't slide
    // Walk speed after mood (Mr Savage, 2026-12-15): a happy worker walks up to 15% faster, a tired or miserable one slower (WorkPace).
    private EmployeeIdentity _identity;
    private bool _identityLooked;
    private float Walk
    {
        get
        {
            if (!_identityLooked) { _identity = GetComponent<EmployeeIdentity>(); _identityLooked = true; }
            return _identity != null ? walkSpeed * WorkPace.For(_identity) * SkillEffects.Walk(_identity.Record) : walkSpeed;
        }
    }

    [Tooltip("Degrees per second for visual heading rotation (higher = snappier turns).")]
    [SerializeField] private float turnSpeed         = 480f;
    [Tooltip("Seconds the agent pauses at a waypoint before resuming.")]
    [SerializeField] private float idleDelay         = 1.5f;
    [Tooltip("NavMeshAgent stopping distance (metres from waypoint).")]
    [SerializeField] private float waypointThreshold = 0.5f;

    [Header("Turn")]
    [Tooltip("Degrees between agent forward and desired heading that triggers a turn animation.")]
    [SerializeField] private float angleThreshold    = 40f;
    [Tooltip("Fraction of walkSpeed applied while turning. 0 = stop, 1 = full speed.")]
    [SerializeField, Range(0f, 1f)] private float speedAdj = 0.55f;
    [Tooltip("Distance to next path corner at which pre-turn slow-down begins.")]
    [SerializeField] private float turnLookAheadDist = 2f;

    [Header("Waving")]
    [Tooltip("Seconds agent idles with no waypoints before the wave animation starts.")]
    [SerializeField] private float waveDelay = 2f;

    // ── Runtime state ──────────────────────────────────────────────────────────
    private bool  _isWaiting;
    private bool  _everHadPath;
    private float _waveTimer;

    // True while this employee is riding an MHE as its operator (own NavMeshAgent is
    // disabled by MHEOperatorSlot, so the normal isOnNavMesh-driven path below would
    // zero every bool and bail). Set by MHEOperatorSlot.AssignOperator/VacateOperator.
    private bool _ridingMHE;
    public bool IsRiding => _ridingMHE;

    // Rotation computed in Update, committed in LateUpdate so it fires after
    // NavMeshAgent's PreLateUpdate (which would otherwise reset it to zero).
    private Quaternion _pendingRotation;
    private bool       _hasPendingRotation;

    // Set by a task driver (e.g. ReceiverReceivingWorkflow) to smoothly turn the agent to face a
    // fixed world point and hold that heading — overrides the normal velocity/path-based heading in
    // UpdateHeading while set. Must be cleared when the task ends, or the agent stays locked facing
    // the old point and never resumes normal walk-facing.
    private Vector3? _faceOverridePoint;

    /// <summary>Smoothly turns the agent to face a world point (e.g. the pallet during receiving)
    /// and holds that heading until ClearFaceOverride() is called.</summary>
    public void FaceTowards(Vector3 worldPoint) => _faceOverridePoint = worldPoint;

    /// <summary>Releases a facing override set by FaceTowards, resuming normal movement-based heading.</summary>
    public void ClearFaceOverride() => _faceOverridePoint = null;

    // ── Lifecycle ──────────────────────────────────────────────────────────────

    void Start()
    {
        _agent      = GetComponent<NavMeshAgent>();
        _animator   = GetComponent<Animator>();
        _navigation = GetComponent<AiNavigation>();
        _indicator  = GetComponent<NoWaypointIndicator>();
        _rb         = GetComponent<Rigidbody>();

        _pendingRotation = transform.rotation;

        _agent.speed            = Walk;
        _agent.angularSpeed     = turnSpeed;   // used for internal NavMesh path planning only
        _agent.acceleration     = 12f;
        _agent.stoppingDistance = waypointThreshold;
        _agent.updateRotation   = false;       // this script owns heading

        // Mood you can see (2026-12-15): posture, little gestures and emotes from morale and fatigue.
        if (GetComponent<EmployeeIdentity>() != null && GetComponent<EmployeeBodyLanguage>() == null)
            gameObject.AddComponent<EmployeeBodyLanguage>();
    }

    /// <summary>
    /// Called by MHEOperatorSlot when this employee boards/leaves an MHE (which also covers
    /// every other way a rider stops driving — reassignment to Patrol and Termination both
    /// vacate the slot first). Boarding disables this component entirely, matching the same
    /// treatment NavMeshAgent/AiNavigation already get: the vehicle's own movement carries the
    /// rider, so nothing here needs to run. The locomotion bools are zeroed FIRST so the rider
    /// holds a clean idle pose instead of freezing mid-stride for the rest of the ride.
    /// Vacating re-enables the component so normal walk/turn/wave animation resumes.
    /// </summary>
    public void SetRidingMHE(bool riding)
    {
        _ridingMHE = riding;

        if (riding)
        {
            if (_animator != null) SetAllBools(false);
            enabled = false;
        }
        else
        {
            _waveTimer = 0f;
            enabled = true;
        }
    }

    void Update()
    {
        if (_animator == null) return;

        if (_ridingMHE)
        {
            // No emotes, no nav-indicator logic while riding — the rider's own NoWaypointIndicator
            // is disabled by MHEOperatorSlot.AssignOperator, which freezes IsShowingIndicator at
            // whatever it last read (NOT necessarily false), so this must never consult it. Just
            // loop whatever idle/drive pose the rig has; the vehicle's own movement carries them.
            SafeSetBool("IsWaving",       false);
            SafeSetBool("IsWalking",      false);
            SafeSetBool("IsTurningLeft",  false);
            SafeSetBool("IsTurningRight", false);
            return;
        }

        if (!_agent.isOnNavMesh)
        {
            SetAllBools(false);
            return;
        }

        if (_agent.hasPath || _agent.velocity.sqrMagnitude > 0.01f)
            _everHadPath = true;

        // ── Arrival check ──────────────────────────────────────────────────────
        bool arrived = !_agent.pathPending
                    && _agent.remainingDistance <= _agent.stoppingDistance + 0.1f
                    && _agent.pathStatus == NavMeshPathStatus.PathComplete;

        bool traversing = _navigation != null && _navigation.IsTraversingLink;
        bool taskBusy   = _navigation != null && _navigation.IsTaskBusy;
        if (arrived && !_isWaiting && _everHadPath && !traversing && !taskBusy)
            StartCoroutine(WaitAtWaypointRoutine());

        // ── Visual heading ─────────────────────────────────────────────────────
        if (!_isWaiting)
            UpdateHeading(arrived);

        // ── Priority 1: Climbing / JumpingDown ────────────────────────────────
        bool climbing    = _navigation != null && _navigation.IsTraversingLedgeUp;
        bool jumpingDown = _navigation != null && _navigation.IsTraversingLedgeDown;
        if (climbing || jumpingDown)
        {
            // Freeze _pendingRotation to the current transform so LateUpdate doesn't
            // fight AiNavigation.TraverseLink(), which sets the rotation once at the
            // start of each traversal. Each frame we snapshot what TraverseLink set.
            _pendingRotation    = transform.rotation;
            _hasPendingRotation = true;

            SetAllBools(false);
            // Leave raw Animator clip bools off when NpcLedgePose is driving the procedural IK/glide pose.
            var ledgePose = GetComponent<NpcLedgePose>();
            bool useProcedural = ledgePose != null && ledgePose.IsActive;
            SafeSetBool("IsClimbing",    climbing && !useProcedural);
            SafeSetBool("IsJumpingDown", jumpingDown && !useProcedural);
            return;
        }
        SafeSetBool("IsClimbing",    false);
        SafeSetBool("IsJumpingDown", false);

        // ── Priority 2: Waving ─────────────────────────────────────────────────
        bool indicatorOn = _indicator != null && _indicator.IsShowingIndicator;
        _waveTimer       = indicatorOn ? _waveTimer + Time.deltaTime : 0f;
        bool waving      = indicatorOn && _waveTimer >= waveDelay;
        SafeSetBool("IsWaving", waving);
        if (waving)
        {
            SafeSetBool("IsWalking",      false);
            SafeSetBool("IsTurningLeft",  false);
            SafeSetBool("IsTurningRight", false);
            return;
        }

        // ── Priority 3 & 4: Walk + Turn / Idle ────────────────────────────────
        // IsWalking is driven by remaining path distance, NOT velocity.
        // This makes the walk animation stop on the exact frame the agent arrives
        // rather than ~0.3s later when velocity finally winds down to zero.
        bool isWalking = !_isWaiting
                      && _agent.hasPath
                      && !_agent.pathPending
                      && _agent.remainingDistance > _agent.stoppingDistance + 0.05f;

        SafeSetBool("IsWalking", isWalking);

        // Turn bools: compare desired heading (path intent) to current facing.
        // desiredVelocity is slightly ahead of actual movement, so turn animations
        // lead the physical turn — which is the correct feel.
        bool turningLeft  = false;
        bool turningRight = false;

        if (isWalking && _agent.velocity.sqrMagnitude > 0.04f)
        {
            var flat = new Vector3(_agent.desiredVelocity.x, 0f, _agent.desiredVelocity.z);
            if (flat.sqrMagnitude > 0.01f)
            {
                float angle = Vector3.SignedAngle(transform.forward, flat.normalized, Vector3.up);
                if (Mathf.Abs(angle) >= angleThreshold)
                {
                    turningLeft  = angle < 0f;
                    turningRight = angle > 0f;
                }
            }
        }

        SafeSetBool("IsTurningLeft",  turningLeft);
        SafeSetBool("IsTurningRight", turningRight);

        // ── Speed ──────────────────────────────────────────────────────────────
        UpdateSpeed(isWalking, turningLeft || turningRight);
    }

    private BreakActivity _breakActivity;

    void LateUpdate()
    {
        if (!_hasPendingRotation) return;
        // A worker sitting down (break room chair, the Buyer's desk) turns to the chair in BreakActivity.LateUpdate. Restoring the old
        // heading here every frame fought it: the whole body twitched a few degrees each frame (2026-12-14). Let it own the facing.
        if (_breakActivity == null) TryGetComponent(out _breakActivity);   // added at runtime by BreakActivity.For, so look again until it exists
        if (_breakActivity != null && _breakActivity.OwnsFacing && !_breakActivity.WalkingOver) { _pendingRotation = transform.rotation; return; }
        // Taking part in a scene: CrewStage turns them to what they look at (2026-12-25: this line undid it every frame, so mechanics worked with their backs to the machine).
        if (CrewStage.OwnsBody(_identity)) { _pendingRotation = transform.rotation; return; }
        transform.rotation = _pendingRotation;
        if (_rb != null) _rb.MoveRotation(_pendingRotation);
    }

    // ── Heading ────────────────────────────────────────────────────────────────

    private void UpdateHeading(bool arrived)
    {
        if (_faceOverridePoint.HasValue)
        {
            Vector3 faceDir = _faceOverridePoint.Value - transform.position;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.0001f)
            {
                _pendingRotation    = Quaternion.RotateTowards(_pendingRotation, Quaternion.LookRotation(faceDir.normalized), turnSpeed * Time.deltaTime);
                _hasPendingRotation = true;
            }
            return;
        }

        Vector3 vel = _agent.velocity;
        vel.y = 0f;

        if (vel.sqrMagnitude > 0.04f)
        {
            // Moving: face actual velocity direction — stable, no oscillation.
            _pendingRotation    = Quaternion.RotateTowards(_pendingRotation, Quaternion.LookRotation(vel.normalized), turnSpeed * Time.deltaTime);
            _hasPendingRotation = true;
        }
        else if (!arrived && _agent.hasPath && !_agent.pathPending)
        {
            // Standing still with a valid destination: pre-rotate toward it so
            // the agent already faces the right direction when walking starts.
            Vector3 dir = _agent.steeringTarget - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                _pendingRotation    = Quaternion.RotateTowards(_pendingRotation, Quaternion.LookRotation(dir.normalized), turnSpeed * Time.deltaTime);
                _hasPendingRotation = true;
            }
        }
    }

    // ── Speed ──────────────────────────────────────────────────────────────────

    private void UpdateSpeed(bool isWalking, bool turning)
    {
        if (!isWalking)
        {
            _agent.speed = Walk;
            return;
        }

        float target = Walk;

        if (turning)
        {
            target = Walk * speedAdj;
        }
        else
        {
            // Pre-slow approaching a sharp path corner.
            var corners = _agent.path.corners;
            if (corners.Length >= 3)
            {
                var p2 = new Vector2(transform.position.x, transform.position.z);
                var p1 = new Vector2(corners[1].x,         corners[1].z);
                if (Vector2.Distance(p2, p1) <= turnLookAheadDist)
                {
                    Vector3 inDir  = new Vector3(corners[1].x - transform.position.x, 0f, corners[1].z - transform.position.z).normalized;
                    Vector3 outDir = new Vector3(corners[2].x - corners[1].x,         0f, corners[2].z - corners[1].z        ).normalized;
                    float ca = Vector3.Angle(inDir, outDir);
                    if (ca >= angleThreshold)
                    {
                        float t = Mathf.Clamp01((ca - angleThreshold) / (180f - angleThreshold));
                        target = Mathf.Lerp(Walk, Walk * speedAdj, t);
                    }
                }
            }
        }

        _agent.speed = Mathf.MoveTowards(_agent.speed, target, Walk * 6f * Time.deltaTime);
    }

    // ── Coroutine ──────────────────────────────────────────────────────────────

    private IEnumerator WaitAtWaypointRoutine()
    {
        _isWaiting   = true;
        _agent.speed = Walk;

        if (_agent.isActiveAndEnabled && _agent.isOnNavMesh)
            _agent.isStopped = true;

        // Request next destination immediately so the path computes during the pause,
        // meaning the agent starts moving instantly when isStopped=false.
        _navigation?.GoToRandomWaypoint();

        yield return new WaitForSeconds(idleDelay);

        // Don't release the agent if TraverseLink owns isStopped right now.
        if (_agent != null && _agent.isActiveAndEnabled
            && (_navigation == null || !_navigation.IsTraversingLink))
            _agent.isStopped = false;

        _isWaiting = false;
    }

    // ── Helper ─────────────────────────────────────────────────────────────────

    private void SetAllBools(bool v)
    {
        SafeSetBool("IsWalking",      v);
        SafeSetBool("IsTurningLeft",  v);
        SafeSetBool("IsTurningRight", v);
        SafeSetBool("IsWaving",       v);
        SafeSetBool("IsClimbing",     v);
        SafeSetBool("IsJumpingDown",  v);
    }
}
