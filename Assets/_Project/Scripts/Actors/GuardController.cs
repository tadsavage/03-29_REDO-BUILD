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
        WalkingBack         // ... and back to the door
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
    public bool InspectCar(Transform car, Vector3 spot, System.Action done)
    {
        if (car == null || _state != GuardState.Posted) return false;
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
    public bool WaveAt(Transform face, Vector3 spot, float seconds)
    {
        if (face == null || _state != GuardState.Posted) return false;
        _lookIn = false; _doneCb = null;
        return WaveAtCar(face, seconds, spot);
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

    private bool SlideToward(Vector3 goal)
    {
        Vector3 to = goal - transform.position;
        float step = walkSpeed * Time.deltaTime;
        _sliding = true;
        if (to.magnitude > step)
        {
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            if (flat.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat.normalized), turnSpeed * Time.deltaTime);
            transform.position += to.normalized * step;
            return false;
        }
        transform.position = goal;
        _sliding = false;
        return true;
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
        _agent.enabled = true;
        if (NavMesh.SamplePosition(transform.position, out var h, 3f, NavMesh.AllAreas)) _agent.Warp(h.position);
        else if (_hasDoorStep) _agent.Warp(_doorStep);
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

    private void Awake()
    {
        _animator = GetComponentInChildren<Animator>();
        // The bend rotates bones AFTER the animation each frame; a culled (off-screen) animator stops rewriting them, so the rotation
        // would pile up frame after frame (a foot measured 1.6 m up).
        if (_animator != null) _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        _agent    = GetComponent<NavMeshAgent>();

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
            _footstepSource = gameObject.AddComponent<AudioSource>();
            _footstepSource.clip = footstepClip;
            _footstepSource.loop = true;
            _footstepSource.volume = footstepVolume;
            _footstepSource.spatialBlend = 1f;
            _footstepSource.playOnAwake = false;
        }
    }

    public void Init(Transform posted, Transform exitPost, Transform gateStop,
                     Transform checkRear1, Transform checkRear2, Gate_Open_Close gateArm = null)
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
            if (NavMesh.SamplePosition(exitPost.position, out var hit, 2f, NavMesh.AllAreas)) { _doorStep = hit.position; _hasDoorStep = true; }
            else { _doorStep = exitPost.position; _hasDoorStep = true; }
        }
        else if (posted != null) { _doorOut = posted.position; _doorStep = posted.position; _hasDoorStep = true; }

        if (posted != null)
        {
            // start inside the shack, agent off (there is no mesh in there)
            if (_agent != null) _agent.enabled = false;
            transform.position = posted.position;
            transform.rotation = posted.rotation;
            _inside = true;
        }

        _state = GuardState.Posted;
    }

    /// <summary>Runs <paramref name="next"/> now, or after he has walked out of the shack if he is inside it.</summary>
    private void LeaveShackThen(System.Action next)
    {
        if (!_inside || !_hasDoorStep) { if (_agent != null && !_agent.enabled) { _agent.enabled = true; } next(); return; }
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

    private void StopWaveAnim()
    {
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
    private readonly System.Collections.Generic.List<(Transform car, Vector3 spot, System.Action done)> _carReqs = new();

    /// <summary>A car is stopped at the gate and wants checking. He does it as soon as he is free, BEFORE any truck still waiting
    /// (but never in the middle of the truck he is on). The callback fires when the car may go.</summary>
    public void RequestCarCheck(Transform car, Vector3 spot, System.Action done)
    {
        if (car == null) return;
        foreach (var r in _carReqs) if (r.car == car) return;
        if (_carReqs.Count == 0 && InspectCar(car, spot, done)) return;
        _carReqs.Add((car, spot, done));
    }

    /// <summary>Set by something that is about to call <see cref="WaveAt"/> (the fired employee's scene) so queued trucks do not take him first.</summary>
    public bool CarWaiting;

    /// <summary>The car gave up waiting / was removed.</summary>
    public void CancelCarCheck(Transform car) { _carReqs.RemoveAll(r => r.car == car); }

    private void Update()
    {
        UpdateAnimationState();
        UpdateAudio();

        // A car at the outbound gate has PRIORITY over the trucks still queued: as soon as he has finished the truck he is on, he goes to the car.
        // Then the trucks (walking back / stepping into the shack counts as free: turn round).
        _carReqs.RemoveAll(r => r.car == null);
        if (_carReqs.Count > 0 || _pending.Count > 0 || CarWaiting)
        {
            if (_state == GuardState.MovingBackToPosted) _state = GuardState.Posted;
            else if (_state == GuardState.WalkingBack && AtDoor) { RestoreAgentOutside(); _inside = false; _state = GuardState.Posted; }
            else if (_state == GuardState.EnteringShack) { ClearStraight(); _inside = true; _state = GuardState.Posted; }
            if (_state == GuardState.Posted)
            {
                if (_carReqs.Count > 0)
                {
                    var r = _carReqs[0];
                    if (InspectCar(r.car, r.spot, r.done)) _carReqs.RemoveAt(0);
                }
                else if (!CarWaiting && _pending.Count > 0)
                {
                    var p = _pending.Dequeue();
                    BeginInspection(p.truck, p.cleared);
                }
            }
        }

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
                    _stateTimer = waitAtGateStop;
                    StopMovement();
                }
                break;

            case GuardState.WaitingAtGateStop:
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f)
                    SetDestination(GuardState.MovingToCheckRear1, _checkRear1.position);
                break;

            case GuardState.MovingToCheckRear1:
                if (HasArrived())
                    SetDestination(GuardState.MovingToCheckRear2, _checkRear2.position);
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
                    _stateTimer = waitBeforeOpen;
                }
                break;

            case GuardState.WaitingToOpenTrailer:
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f)
                {
                    if (_currentTruck != null)
                        _currentTruck.OpenTrailerDoors();

                    _state      = GuardState.InspectingTrailer;
                    _stateTimer = waitAtCheckRear;
                }
                break;

            case GuardState.InspectingTrailer:
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f)
                {
                    if (_currentTruck != null)
                        _currentTruck.CloseTrailerDoors();

                    SetDestination(GuardState.MovingBackToCheckRear1, _checkRear1.position);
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
                    _gateArm?.RaiseArm();

                    _state      = GuardState.WavingIn;
                    _stateTimer = waitWavingIn;
                    StopMovement();
                    StartWaveAnim(_stateTimer);
                }
                break;

            case GuardState.WavingIn:
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f)
                {
                    StopWaveAnim();
                    _onCleared?.Invoke();
                    _onCleared = null;
                    SetDestination(GuardState.MovingBackToPosted, _hasDoorStep ? _doorStep : _posted.position);
                }
                break;

            case GuardState.MovingToWaveSpot:
                if (HasArrived())
                {
                    if (_lookIn) { _state = GuardState.LookingIn; _lookTotal = LookDownSeconds + LookHoldSeconds + LookUpSeconds; _stateTimer = _lookTotal; StopMovement(); }
                    else BeginWaving();
                }
                break;

            case GuardState.WalkingToSpot:
                if (_straightSpot.HasValue && !SlideToward(_straightSpot.Value)) break;
                if (_abortWave) EndWaving();
                else if (_lookIn) { _state = GuardState.LookingIn; _lookTotal = LookDownSeconds + LookHoldSeconds + LookUpSeconds; _stateTimer = _lookTotal; }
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
                Vector3 goal = entering ? _posted.position : (_keepAgentOff ? _doorOut : _doorStep);
                Vector3 to = goal - transform.position;
                float step = walkSpeed * 0.8f * Time.deltaTime;
                _sliding = true;
                if (to.magnitude > step)
                {
                    Vector3 flat = new Vector3(to.x, 0f, to.z);
                    if (flat.sqrMagnitude > 0.0001f)
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat.normalized), turnSpeed * Time.deltaTime);
                    transform.position += to.normalized * step;
                    break;
                }
                transform.position = goal;
                _sliding = false;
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
