using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using WoWControls;

/// <summary>Optional on-foot view of the existing warehouse, using the normal game camera. Keys, camera and walking are <see cref="WoWControls"/>;
/// this is the body, its animation, doors, floors and using things. Runs after the walker has moved.</summary>
[DefaultExecutionOrder(10)]
public sealed partial class JumpInPlayer : MonoBehaviour
{
    private const float Height = 1.8f;
    private const float Radius = 0.3f;
    private const float EyeHeight = 1.6f;
    private const float InteractDistance = 3f;
    private const float FirstPerson = 0.6f;    // camera closer than this: the body is not drawn, there is a crosshair
    private const float DockDoorReach = 2.2f;
    private const int JumpInVolumeLayer = 28;

    private Camera _camera;
    private FreeLookCamera _freeLook;
    private CharacterController _controller;   // walks among the solid copies (JumpInSolids); the body in the warehouse follows it
    private WoWCharacterMovement _motor;
    private WoWPlayerInput _input;
    private WoWCameraController _view;
    private JumpInSolids _solids;
    private CapsuleCollider _presence;        // what doors feel
    private GameObject _body;
    private GameObject _visual;
    private Animator _animator;
    private AudioSource _steps;
    private UniversalAdditionalCameraData _cameraData;
    private Volume _focusOverride;
    private VolumeProfile _focusProfile;
    private bool _addedVolumeLayer;
    private float _yaw, _bodyTurn;
    private bool _active, _inAir, _runJump;
    private float _airTime;
    private float _cancelAirTimer;
    private ProceduralTurn _turn;
    private int _floorBefore;
    private Vector3 _lastGround;
    private readonly HashSet<Collider> _doorsNear = new(), _doorsNow = new();
    private readonly Collider[] _touching = new Collider[48];
    private bool _wasPaused;
    private readonly List<Collider> _dockDoors = new();
    private readonly HashSet<Collider> _dockOpen = new();
    private float _dockListAt;
    private float _animSpeed;
    private float _tall = 1f;                 // the boss against the 1.78 m of the rig
    private static readonly int SpeedParam = Animator.StringToHash("Speed");
    private bool _previousVisible;
    private static readonly int StepParam = Animator.StringToHash("StepDirection");
    private static readonly int JumpParam = Animator.StringToHash("JumpPhase");
    private static readonly int MoveState = Animator.StringToHash("Idle Walk Run");
    private static readonly int StandJumpState = Animator.StringToHash("Jump Standing");
    private static readonly int RunJumpState = Animator.StringToHash("Jump Running");
    private static Collider s_playerCollider;
    private static JumpInPlayer s_active;
    public static bool IsActive { get; private set; }
    /// <summary>The boss's drawn body while on foot, else null.</summary>
    public static Animator Body => IsActive && s_active != null ? s_active._animator : null;
    /// <summary>The left button was clicked, not held to turn the camera (WorldClickPick.LeftClick).
    /// Suppressed on frames where V-mode point-and-click consumed the click to walk/interact.</summary>
    public static bool Clicked => s_active != null && s_active._input != null && s_active._input.Clicked
                               && s_active._clickConsumedFrame != Time.frameCount;
    /// <summary>The mouse is turning the camera.</summary>
    public static bool IsTurning => s_active != null && s_active._view != null && s_active._view.IsTurning;
    /// <summary>Where the player stands, while on foot.</summary>
    public static Vector3 Feet => s_playerCollider != null ? s_playerCollider.transform.position : Vector3.zero;
    /// <summary>Seconds for a moving door: the player walks while the game is paused, so doors open for them then too.</summary>
    public static float DoorDelta => IsActive && Time.timeScale == 0f ? Time.unscaledDeltaTime : Time.deltaTime;
    public static bool IsOwnCollider(Collider collider) => IsActive && collider != null && collider == s_playerCollider;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void RegisterSceneHandler()
    {
        IsActive = false;
        IntroPlaying = false;
        s_introPlayed = false;
        s_playerCollider = null;
        s_active = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallCurrentScene() => Install(SceneManager.GetActiveScene());

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) s_introPlayed = false;
        Install(scene);
    }

    private static void Install(Scene scene)
    {
        if (scene.path != "Assets/_Project/Scenes/Main.unity") return;
        if (FindFirstObjectByType<JumpInPlayer>() == null)
            new GameObject("JumpInPlayer").AddComponent<JumpInPlayer>();
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard == null || mouse == null) return;

        if (keyboard.vKey.wasPressedThisFrame && Application.isFocused && !UIInputGuard.IsTextFieldFocused && !UIModalGuard.IsCapturing)
        {
            if (_active) Leave();
            else Enter();
        }
        if (!_active) return;
        if (_controller == null || _body == null) { Leave(); return; }   // the scene went away under us
        _duck?.Undo();
        _solids.Tick(_body.transform.position);
        if (_intro) { IntroUpdate(keyboard, mouse); return; }
        if (ClimbUpdate()) return;
        if (ReachTruckUpdate(keyboard)) return;

        bool busy = BathroomUpdate(keyboard);
        if (!busy) { PointClickUpdate(keyboard); FollowWalker(); }
        if (!busy && string.IsNullOrEmpty(_prompt)) FindLedge();
        if (KeyBindings.Pressed(GameAction.WalkHelp) && !Blocked()) _help?.Toggle();
        if (keyboard.fKey.wasPressedThisFrame && !Blocked() && !UseBathroom()) Interact();
        UpdateDoors();
    }

    private JumpInHelp _help;

    /// <summary>The card with the controls stays over the head, or the hat.</summary>
    private void FollowHelp()
    {
        if (_help == null || _body == null || _view == null) return;
        float top = _duck != null && _duck.Top > 0f ? _duck.Top : Height;
        _help.Follow(_camera, _body.transform.position + Vector3.up * (top - _drop + 0.08f), _view.Distance < FirstPerson, _intro || UIModalGuard.IsCapturing);
    }

    /// <summary>No keys and no mouse for the walker: the scene is running, a menu is open or the player is typing.</summary>
    private bool Blocked() => _intro || !Application.isFocused || UIInputGuard.IsTextFieldFocused || UIModalGuard.IsCapturing;

    /// <summary>The camera and the mouse are the player's from here.</summary>
    private void HandOver(float yaw)
    {
        _controller.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        _view.enabled = true;
        _view.SetTarget(_controller.transform, _visual);
        _view.Place(yaw, BossIntroRules.BackPitch, BossIntroRules.Distance);
        _help ??= new JumpInHelp();
        ShowControlsToast();
    }

    private void Enter()
    {
        var tools = FindFirstObjectByType<PlacementStateMachine>();
        if (tools != null && tools.HasToolInHand)
        {
            UIToast.Show("Put away the current build tool before jumping in.", 3f);
            return;
        }
        if (PickSlotCameraFocus.IsActive)
        {
            UIToast.Show("Return to the warehouse view before jumping in.", 3f);
            return;
        }
        _camera = Camera.main;
        _freeLook = _camera != null ? _camera.GetComponent<FreeLookCamera>() : null;
        var yard = FindFirstObjectByType<TruckYardManager>();
        if (_freeLook == null || !_freeLook.isActiveAndEnabled || yard == null ||
            !yard.TryGuardAnchors(out var posted, out var door, out _, out _, out _))
        {
            UIToast.Show("Jump in is unavailable: the camera or guard shack is missing.", 3f);
            return;
        }

        var anchor = door != null ? door : posted;
        Vector3 outside = anchor.position - posted.position;
        outside.y = 0f;
        outside = outside.sqrMagnitude > 0.01f ? outside.normalized : -anchor.forward;
        Vector3 candidate = anchor.position + outside * 3f;
        var stall = ParkingStall.FindFree(candidate);
        Vector3 stallGround = default;
        bool found = stall != null && (stall.Mouth - candidate).sqrMagnitude < 100f &&
            FindGround(stall.Mouth, out stallGround);
        Vector3 ground;
        if (found) ground = stallGround;
        else if (!FindGround(candidate, out ground))
        {
            UIToast.Show("There is no clear ground near the guard shack to jump into.", 3f);
            return;
        }

        _body = new GameObject("JumpInBody");
        _body.transform.position = ground + Vector3.up * 0.05f;
        _presence = _body.AddComponent<CapsuleCollider>();
        _presence.isTrigger = true;
        _presence.height = Height;
        _presence.radius = Radius;
        _presence.center = Vector3.up * (Height * 0.5f);
        s_playerCollider = _presence;
        var rigid = _body.AddComponent<Rigidbody>();
        rigid.isKinematic = true;
        rigid.useGravity = false;

        _solids = new JumpInSolids(_body.transform);
        var walker = new GameObject("JumpInWalker");
        SceneManager.MoveGameObjectToScene(walker, _solids.Scene);
        walker.transform.position = _body.transform.position;
        _controller = walker.AddComponent<CharacterController>();
        _controller.height = Height;
        _controller.radius = Radius;
        _controller.center = Vector3.up * (Height * 0.5f);
        _controller.skinWidth = 0.03f;
        _controller.minMoveDistance = 0f;
        _controller.stepOffset = 0.35f;
        _controller.slopeLimit = 50f;
        walker.transform.rotation = Quaternion.Euler(0f, _camera.transform.eulerAngles.y, 0f);
        _input = walker.AddComponent<WoWPlayerInput>();
        _input.ClickPixels = 4f;
        _input.KeyboardBlocked = Blocked;
        _input.PointerBlocked = () => UIInputGuard.IsPointerOverUIToolkit();
        _input.RotateBlocked = () => tools != null && tools.HasToolInHand;
        _motor = walker.AddComponent<WoWCharacterMovement>();
        _motor.UseUnscaledTime = true;
        _motor.IsWalking = true;      // Shift runs (Mr Savage, 2026-12-28)
        _motor.SetSpeeds(JumpInMotion.WalkSpeed, JumpInMotion.RunSpeed);
        InitPointClick(tools);
        _view = _camera.gameObject.AddComponent<WoWCameraController>();
        _view.enabled = false;
        _input.CameraController = _view;
        _solids.FillNow(_body.transform.position);
        _lastGround = _body.transform.position;
        _floorBefore = FloorView.Level;
        var tag = _body.AddComponent<AgentTypeTag>();
        tag.agentType = AgentType.Human;
        BuildVisual();
        Vector3 cameraAt = _camera.transform.position;
        Quaternion cameraTurn = _camera.transform.rotation;
        var clip = yard.GuardTemplate != null ? yard.GuardTemplate.FootstepClip : null;
        if (clip != null)
        {
            _steps = _body.AddComponent<AudioSource>();
            _steps.clip = clip;
            _steps.loop = true;
            _steps.volume = 0.4f;
            _steps.spatialBlend = 0f;
        }
        _yaw = _camera.transform.eulerAngles.y;
        _body.transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        _bodyTurn = 0f;
        _animSpeed = 0f;
        _airTime = 0f;
        _inAir = false;
        _wasPaused = false;
        _doorsNear.Clear();
        _dockOpen.Clear();
        _dockListAt = 0f;
        _previousVisible = Cursor.visible;
        _freeLook.enabled = false;
        _active = true;
        IsActive = true;
        s_active = this;
        ManagerProfileStore.Saved += OnNewLook;
        EnableFocusOverride();
        if (!s_introPlayed && _visual != null) { StartIntro(cameraAt, cameraTurn); return; }
        HandOver(_yaw);
    }

    private void EnableFocusOverride()
    {
        if (!_camera.TryGetComponent(out _cameraData))
        {
            Debug.LogWarning("[JumpInPlayer] Camera has no URP data; depth of field cannot be overridden.");
            return;
        }

        int layerMask = 1 << JumpInVolumeLayer;
        _addedVolumeLayer = (_cameraData.volumeLayerMask.value & layerMask) == 0;
        _cameraData.volumeLayerMask |= layerMask;
        var go = new GameObject("[JumpInFocus]") { hideFlags = HideFlags.DontSave, layer = JumpInVolumeLayer };
        _focusOverride = go.AddComponent<Volume>();
        _focusOverride.isGlobal = true;
        _focusOverride.priority = 1000f;
        _focusProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        _focusProfile.Add<DepthOfField>().mode.Override(DepthOfFieldMode.Off);
        _focusOverride.sharedProfile = _focusProfile;
    }

    private void LateUpdate()
    {
        // Applying a graphics preset disables other scene DoF volumes.
        if (_active && _focusOverride != null && !_focusOverride.enabled) _focusOverride.enabled = true;
        if (_active) KeepClipDown();
        if (_active) SpreadJumpLegs();
        if (_active && !_intro && !Busy && !Climbing && !IsDrivingReachTruck) Duck();
        if (_turn != null) _turn.Suppressed = _intro || Busy || Climbing || IsDrivingReachTruck;
        if (_active) ClimbPose();
        if (_active) ReachTruckPose();
        if (_active) BathroomPose();
        if (_active && _intro) IntroArms();
        FollowHelp();
    }

    /// <summary>The jump clips bake both hip height and forward RootT.z drift (e.g. 3.3 m on Running JumpNEW).
    /// Cancel the clip's own Y lift and XZ drift while airborne AND during the landing crossfade back to
    /// Idle/Walk/Run so the body never lurches forward for a couple of frames right as you touch down.</summary>
    private void KeepClipDown()
    {
        if (_visual == null || !_visual.activeInHierarchy || _animator == null || !_animator.isHuman) return;
        var hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
        if (hips == null) return;

        if (_inAir) _cancelAirTimer = 0.25f;
        else if (_cancelAirTimer > 0f) _cancelAirTimer -= Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (!_inAir && _cancelAirTimer <= 0f) { _visual.transform.localPosition = Vector3.zero; return; }

        Vector3 hipWorld = hips.position - _visual.transform.position;
        Vector3 hipLocal = _visual.transform.InverseTransformVector(hipWorld);
        float lift = _inAir ? Mathf.Max(0f, hipLocal.y - JumpInMotion.HipHeight * _tall) : 0f;
        // Pull visual back horizontally (in parent space) to cancel any Mixamo RootT.x / RootT.z baked travel.
        Vector3 cancelLocal = _visual.transform.localRotation * new Vector3(-hipLocal.x, 0f, -hipLocal.z);
        _visual.transform.localPosition = new Vector3(cancelLocal.x, -lift, cancelLocal.z);
    }

    private float _legSpreadW;

    /// <summary>Widens the knees (~12 in / 0.305 m) and ankles (~8 in / 0.203 m) during the stationary/walking
    /// jump so he holds an athletic stance instead of pinching his legs together like a cannonball.</summary>
    private void SpreadJumpLegs()
    {
        if (_visual == null || !_visual.activeInHierarchy || _animator == null || !_animator.isHuman) return;
        float targetW = (_inAir && !_runJump) ? 1f : 0f;
        _legSpreadW = Mathf.MoveTowards(_legSpreadW, targetW, Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 14f);
        if (_legSpreadW <= 0.001f) return;

        var uL = _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        var uR = _animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        var kL = _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        var kR = _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        var aL = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        var aR = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
        if (uL == null || uR == null || kL == null || kR == null || aL == null || aR == null) return;

        Vector3 right = _visual.transform.right;
        Vector3 fwd = _visual.transform.forward;

        // 1. Wide athletic knee gap (~15 in / 0.38 m)
        const float targetKneeGap = 0.38f;
        float curKneeGap = Mathf.Abs(Vector3.Dot(kR.position - kL.position, right));
        if (curKneeGap < targetKneeGap)
        {
            float thighLen = Mathf.Max(0.2f, Vector3.Distance(uL.position, kL.position));
            float pushPerLeg = (targetKneeGap - curKneeGap) * 0.5f;
            float deg = Mathf.Asin(Mathf.Clamp01(pushPerLeg / thighLen)) * Mathf.Rad2Deg * _legSpreadW;
            uL.rotation = Quaternion.AngleAxis(-deg, fwd) * uL.rotation;
            uR.rotation = Quaternion.AngleAxis(deg, fwd) * uR.rotation;
        }

        // 2. Wide athletic ankle gap (~12.6 in / 0.32 m)
        const float targetAnkleGap = 0.32f;
        float curAnkleGap = Mathf.Abs(Vector3.Dot(aR.position - aL.position, right));
        float shinLen = Mathf.Max(0.2f, Vector3.Distance(kL.position, aL.position));
        float ankleDelta = (targetAnkleGap - curAnkleGap) * 0.5f;
        float ankleDeg = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(ankleDelta / shinLen, -0.65f, 0.65f)) * Mathf.Rad2Deg, -30f, 30f) * _legSpreadW;
        kL.rotation = Quaternion.AngleAxis(-ankleDeg, fwd) * kL.rotation;
        kR.rotation = Quaternion.AngleAxis(ankleDeg, fwd) * kR.rotation;
    }

    private static bool FindGround(Vector3 candidate, out Vector3 ground)
    {
        var hits = Physics.RaycastAll(candidate + Vector3.up * 10f, Vector3.down, 30f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            if (hit.normal.y < 0.7f || Mathf.Abs(hit.point.y - candidate.y) > 2f) continue;
            Vector3 bottom = hit.point + Vector3.up * (Radius + 0.1f);
            Vector3 top = hit.point + Vector3.up * (Height - Radius);
            if (Physics.CheckCapsule(bottom, top, Radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            ground = hit.point;
            return true;
        }
        ground = default;
        return false;
    }

    private void BuildVisual()
    {
        _tall = 1f;
        var me = ManagerProfileStore.Load();
        if (me == null || !BuildManager(me))
        {
            BuildSuitedBoss();
            if (_visual != null) _vest = BossVest.Make(_visual, _animator, FindFirstObjectByType<EmployeeSpawner>().BossAvatarModel);
        }
        MeasureHead();
    }

    /// <summary>The player's own manager (2026-12-26), always in a hi-vis vest on the floor: the one they chose, or the crew's orange one.</summary>
    private bool BuildManager(ManagerProfile me)
    {
        var bareLook = me.Copy();
        bareLook.Set("vest", "", -1);
        if (string.IsNullOrEmpty(me.Get("vest")?.part)) me.Set("vest", me.gender == "female" ? "Female_Vest_Safety-Orange" : BossVest.Part, -1);
        _visual = AvatarAppearanceController.BuildAvatar(me);
        if (_visual == null) { Debug.LogWarning("[JumpInPlayer] The manager could not be built; the suited boss walks instead."); return false; }
        _visual.transform.SetParent(_body.transform, false);
        _animator = _visual.GetComponent<Animator>();
        if (_animator == null || !_animator.isHuman) { Destroy(_visual); _visual = null; _animator = null; return false; }
        _tall = me.heightCm / 100f / AvatarAppearanceController.RestHeight;
        var bare = AvatarAppearanceController.BuildAvatar(bareLook);
        if (bare != null) { bare.name = "ManagerWithoutVest"; bare.SetActive(false); bare.transform.position = Vector3.down * 500f; }
        _vest = BossVest.FromAvatar(_visual, bare);
        AvatarAppearanceController.Animate(_visual, Resources.Load<RuntimeAnimatorController>("JumpIn/JumpInPlayer"));
        _animator.keepAnimatorStateOnDisable = true;              // the body is switched off in first person
        ProceduralTurn.Attach(_animator);
        _turn = _animator.GetComponent<ProceduralTurn>();
        return true;
    }

    /// <summary>The look was changed while on foot.</summary>
    private void OnNewLook(ManagerProfile me)
    {
        if (!_active || _body == null || _intro) return;
        _vest?.Destroy();
        _vest = null;
        if (_visual != null) { _visual.SetActive(false); Destroy(_visual); }
        _visual = null; _animator = null;
        BuildVisual();
        if (_view != null) _view.SetTarget(_controller.transform, _visual);
    }

    private void BuildSuitedBoss()
    {
        var spawner = FindFirstObjectByType<EmployeeSpawner>();
        if (spawner == null || spawner.BossAvatarModel == null)
        {
            Debug.LogWarning("[JumpInPlayer] Boss avatar is not assigned; third-person body is unavailable.");
            return;
        }
        _visual = Instantiate(spawner.BossAvatarModel, _body.transform);
        _visual.transform.localPosition = Vector3.zero;
        _visual.transform.localRotation = Quaternion.identity;
        _visual.transform.localScale = Vector3.one;
        foreach (var wander in _visual.GetComponentsInChildren<Polyperfect.People.People_WanderScript>(true)) Destroy(wander);
        foreach (var cc in _visual.GetComponentsInChildren<CharacterController>(true)) Destroy(cc);
        foreach (var agent in _visual.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) Destroy(agent);
        foreach (var collider in _visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        _animator = _visual.GetComponent<Animator>();
        if (_animator == null) _animator = _visual.AddComponent<Animator>();
        var moves = Resources.Load<RuntimeAnimatorController>("JumpIn/JumpInPlayer");
        if (moves == null) Debug.LogWarning("[JumpInPlayer] Resources/JumpIn/JumpInPlayer.controller is missing; the character will not move their legs.");
        _animator.runtimeAnimatorController = moves;
        _animator.applyRootMotion = false;
        _animator.updateMode = AnimatorUpdateMode.UnscaledTime;   // walking works while the game is paused, so the legs have to as well
        _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        _animator.keepAnimatorStateOnDisable = true;              // the body is switched off in first person
        if (_animator.runtimeAnimatorController != null) { _animator.Rebind(); _animator.Update(0.4f); }
        ProceduralTurn.Attach(_animator);
        _turn = _animator.GetComponent<ProceduralTurn>();
    }

    /// <summary>The body in the warehouse goes where the walker went, with legs, steps and the right floor in view.</summary>
    private void FollowWalker()
    {
        var walker = _controller.transform;
        bool grounded = _motor.IsGrounded;
        _airTime = grounded ? 0f : _airTime + Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (grounded) _lastGround = walker.position;
        else if (walker.position.y < _lastGround.y - 25f) _motor.Teleport(_lastGround + Vector3.up * 0.5f, _motor.Yaw);   // fell out of the world
        _body.transform.SetPositionAndRotation(walker.position, walker.rotation);

        // Up a stair onto the second floor and down again: the view shows the floor the player is on.
        float feet = walker.position.y;
        if (grounded && SecondFloor.Exists)
        {
            if (FloorView.Level == 0 && feet > SecondFloor.Top - 0.3f) FloorView.Set(1);
            else if (FloorView.Level == 1 && feet < SecondFloor.Top - 1f) FloorView.Set(0);
        }

        // The camera is stopped by whatever lies between, as far back as it is zoomed, and by the roof overhead.
        Vector3 pivot = walker.position + Vector3.up * _view.PivotHeight;
        _solids.Sight(pivot, pivot + Quaternion.Euler(_view.Pitch, _view.Yaw, 0f) * Vector3.back * _view.WantedDistance);
        _solids.Ceiling(walker.position, RoofAbove(walker.position));

        Vector3 velocity = _motor.Velocity;
        velocity.y = 0f;
        float speed = velocity.magnitude;
        if (grounded && _visual != null)
        {
            Vector3 own = Quaternion.Inverse(walker.rotation) * velocity;
            bool backwards = false;
            float turn = speed > 0.1f ? JumpInMotion.BodyTurn(own.x, own.z, out backwards) : 0f;
            _bodyTurn = Mathf.LerpAngle(_bodyTurn, turn, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            _visual.transform.localRotation = Quaternion.Euler(0f, _bodyTurn, 0f);
            if (speed > 0.1f && _animator != null && _animator.runtimeAnimatorController != null) _animator.SetFloat(StepParam, backwards ? -1f : 1f);
        }
        Animate(speed);

        if (_steps == null) return;
        bool walking = speed > 0.1f && !_inAir;
        _steps.pitch = speed > 4.5f ? 1.3f : 1f;
        if (walking && !_steps.isPlaying) _steps.Play();
        else if (!walking && _steps.isPlaying) _steps.Stop();
    }

    /// <summary>Underside of the roof over this spot, or null: none there, or it is switched off.</summary>
    private static float? RoofAbove(Vector3 at)
    {
        var roof = GameCore.Building.Roof.RoofService.Instance;
        if (roof == null || !roof.Built || !roof.Visible || roof.Grid == null) return null;
        var local = (at - roof.Grid.Origin) / roof.Grid.CellSize;
        float under = roof.DeckWorldY - 0.5f;
        return at.y + Height < under && roof.HasRoofAt(new Vector2Int(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.z))) ? under : null;
    }

    /// <summary>Idle, walk and run blend into each other by speed in metres a second.</summary>
    private void Animate(float speed)
    {
        _animSpeed = Mathf.MoveTowards(_animSpeed, speed, 24f * Time.unscaledDeltaTime);
        if (_animator == null || _animator.runtimeAnimatorController == null || !_animator.isActiveAndEnabled) return;
        _animator.SetFloat(SpeedParam, _animSpeed);

        // The jump clips have no clock of their own: the pose follows how fast the body goes up or down, so it always fits the jump.
        bool wantRunJump = _inAir ? _runJump : _animSpeed > 3.2f;
        if (wantRunJump) _motor.SetJump(JumpInMotion.RunJumpHeight, JumpInMotion.RunGravity);
        else _motor.SetJump(JumpInMotion.StandJumpHeight, JumpInMotion.StandGravity);

        float vertical = _motor.Velocity.y;
        bool air = !_motor.IsGrounded && (_inAir || vertical > 0.5f || _airTime > JumpInMotion.FallAfter);
        if (air && !_inAir) _runJump = _animSpeed > 3.2f;   // standing/walking (2.5 m/s) = regular Jump, running (5 m/s) = Running Jump
        if (air) _animator.SetFloat(JumpParam, JumpInMotion.ClipTime(JumpInMotion.Phase(vertical, _runJump), _runJump));
        if (air == _inAir) return;
        _inAir = air;
        _animator.CrossFadeInFixedTime(!air ? MoveState : _runJump ? RunJumpState : StandJumpState, air ? 0.08f : 0.15f);
    }

    /// <summary>Doors open by a physics trigger, and physics stands still while the game is paused: tell them ourselves then.</summary>
    private void UpdateDoors()
    {
        UpdateDockDoors();
        bool paused = Time.timeScale == 0f;
        if (!paused) { _wasPaused = false; return; }
        _doorsNow.Clear();
        Vector3 foot = _body.transform.position;
        int n = Physics.OverlapCapsuleNonAlloc(foot + Vector3.up * Radius, foot + Vector3.up * (Height - Radius), Radius, _touching,
            Physics.AllLayers, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
            if (_touching[i].isTrigger && IsDoor(_touching[i])) _doorsNow.Add(_touching[i]);
        if (_wasPaused)
        {
            foreach (var d in _doorsNow) if (!_doorsNear.Contains(d)) d.SendMessage("OnTriggerEnter", _presence, SendMessageOptions.DontRequireReceiver);
            foreach (var d in _doorsNear) if (d != null && !_doorsNow.Contains(d)) d.SendMessage("OnTriggerExit", _presence, SendMessageOptions.DontRequireReceiver);
        }
        _wasPaused = true;
        _doorsNear.Clear();
        _doorsNear.UnionWith(_doorsNow);
    }

    private static bool IsDoor(Collider c) => c.TryGetComponent(out ManDoorController _) || c.TryGetComponent(out EntranceDoorController _);

    /// <summary>A dock door's own trigger lies on the truck side only, and its shutter is solid: it rolls up for the player from either side.
    /// The walker's collider stands for the player here, so the door's own count of who is in the doorway stays right.</summary>
    private void UpdateDockDoors()
    {
        if (Time.unscaledTime >= _dockListAt)
        {
            _dockListAt = Time.unscaledTime + 3f;
            _dockDoors.Clear();
            foreach (var door in FindObjectsByType<RollupDoorController>(FindObjectsSortMode.None))
                if (door.TryGetComponent(out Collider area)) _dockDoors.Add(area);
        }
        Vector3 chest = _body.transform.position + Vector3.up;
        foreach (var area in _dockDoors)
        {
            if (area == null) continue;
            bool near = area.bounds.SqrDistance(chest) < DockDoorReach * DockDoorReach;
            if (near && _dockOpen.Add(area)) area.SendMessage("OnTriggerEnter", _controller, SendMessageOptions.DontRequireReceiver);
            else if (!near && _dockOpen.Remove(area)) area.SendMessage("OnTriggerExit", _controller, SendMessageOptions.DontRequireReceiver);
        }
    }

    /// <summary>F: in first person what the crosshair is on, otherwise the nearest thing in front of the character.</summary>
    private void Interact()
    {
        WorldClickPick.SyncPhysicsIfPaused();
        Vector3 eye = _body.transform.position + Vector3.up * EyeHeight;
        if (_view.Distance < FirstPerson)
        {
            var hits = Physics.RaycastAll(new Ray(_camera.transform.position, _camera.transform.forward), InteractDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (IsOwnCollider(hit.collider)) continue;
                if (UseOf(hit.collider) is { } use) { use(); return; }
                if (!hit.collider.isTrigger) return;
            }
            return;
        }

        Action best = null;
        float bestScore = float.MaxValue;
        foreach (var near in Physics.OverlapSphere(eye + Vector3.down * 0.5f, InteractDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
        {
            if (IsOwnCollider(near)) continue;
            var box = near.bounds;
            Vector3 towards = Vector3.ProjectOnPlane(box.center - eye, Vector3.up);
            float angle = Vector3.Angle(_body.transform.forward, towards);
            if (angle > 60f) continue;
            Vector3 line = box.ClosestPoint(eye) - eye;
            float score = line.magnitude + angle / 30f;
            if (score >= bestScore || UseOf(near) is not { } use) continue;
            if (line.magnitude > 0.3f && _solids.SphereCast(eye, 0.05f, line.normalized, line.magnitude - 0.25f, out _)) continue;   // behind a wall
            best = use;
            bestScore = score;
        }
        best?.Invoke();
    }

    /// <summary>What F does with this, or null.</summary>
    private static Action UseOf(Collider target)
    {
        var person = target.GetComponentInParent<EmployeeIdentity>();
        if (person != null && person.Record != null)
            return () =>
            {
                var ui = FindFirstObjectByType<EmployeeInfoUI>();
                if (ui != null) ui.Show(person.Record);
                else Debug.LogWarning("[JumpInPlayer] Employee info panel is unavailable.");
            };
        var vending = target.GetComponentInParent<VendingMachine>();
        if (vending != null) return () => VendingUI.Open(vending);
        var outbound = target.GetComponentInParent<OutboundPalletBuilder>();
        if (outbound != null && !string.IsNullOrEmpty(outbound.OrderId)) return () => OrderPalletCard.Toggle(outbound);
        var pallet = target.GetComponentInParent<GameCore.Inventory.PalletData>();
        if (pallet != null) return () => PalletCard.Click(pallet.gameObject);
        return null;
    }

    private void Leave()
    {
        ManagerProfileStore.Saved -= OnNewLook;
        ClearIntro();
        _help?.Close();
        _help = null;
        BossCard.Close();
        LeaveClimb();
        LeaveReachTruck();
        LeavePointClick();
        LeaveBathroom();
        _vest?.Destroy();
        _vest = null;
        _active = false;
        IsActive = false;
        s_playerCollider = null;
        if (s_active == this) s_active = null;
        if (_view != null)
        {
            _view.enabled = false;      // gives the mouse pointer back
            Destroy(_view);
        }
        _view = null;
        _input = null;
        _motor = null;
        if (_presence != null)
            foreach (var d in _doorsNear) if (d != null && Time.timeScale == 0f) d.SendMessage("OnTriggerExit", _presence, SendMessageOptions.DontRequireReceiver);
        _doorsNear.Clear();
        if (_controller != null)
            foreach (var d in _dockOpen) if (d != null) d.SendMessage("OnTriggerExit", _controller, SendMessageOptions.DontRequireReceiver);
        _dockOpen.Clear();
        if (_controller != null) Destroy(_controller.gameObject);
        _controller = null;
        _solids?.Close();
        _solids = null;
        _presence = null;
        if (FloorView.Level != _floorBefore) FloorView.Set(_floorBefore);
        if (_body != null) Destroy(_body);
        _body = null;
        _visual = null;
        _animator = null;
        _steps = null;
        if (_focusOverride != null)
        {
            _focusOverride.enabled = false;
            Destroy(_focusOverride.gameObject);
            _focusOverride = null;
        }
        if (_focusProfile != null) Destroy(_focusProfile);
        _focusProfile = null;
        if (_cameraData != null && _addedVolumeLayer)
            _cameraData.volumeLayerMask &= ~(1 << JumpInVolumeLayer);
        _cameraData = null;
        _addedVolumeLayer = false;
        if (_freeLook != null) _freeLook.enabled = true;
    }

    private void OnDestroy()
    {
        if (_active) Leave();
    }

    private void OnGUI()
    {
        if (_active && !_intro) { DrawPrompt(); DrawScents(); DrawReachTruckHealth(); }
        if (!_active || _intro || _view == null || _view.Distance >= FirstPerson) return;
        var old = GUI.color;
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(Screen.width * 0.5f - 6f, Screen.height * 0.5f - 1f, 12f, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(Screen.width * 0.5f - 1f, Screen.height * 0.5f - 6f, 2f, 12f), Texture2D.whiteTexture);
        GUI.color = old;
    }
}
