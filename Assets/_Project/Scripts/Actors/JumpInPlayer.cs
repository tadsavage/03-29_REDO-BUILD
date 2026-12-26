using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>Optional on-foot view of the existing warehouse, using the normal game camera.</summary>
public sealed partial class JumpInPlayer : MonoBehaviour
{
    private const float Height = 1.8f;
    private const float Radius = 0.3f;
    private const float EyeHeight = 1.6f;
    private const float WalkSpeed = 2.88f;   // also the walk / run steps of Resources/JumpIn/JumpInPlayer.controller
    private const float RunSpeed = 5.4f;
    private const float InteractDistance = 3f;
    private const float MaxZoom = 5f;
    private const float ZoomPerClick = 0.6f;   // metres for one click of the wheel
    private const float DockDoorReach = 2.2f;
    private const int JumpInVolumeLayer = 28;

    private Camera _camera;
    private FreeLookCamera _freeLook;
    private CharacterController _controller;   // walks among the solid copies (JumpInSolids); the body in the warehouse follows it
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
    private float _vertical, _yaw, _pitch, _distance, _zoom, _bob;
    private bool _active, _looking, _cursorFree, _turnHeld, _jumped, _inAir, _runJump;
    private float _airTime;
    private int _floorBefore;
    private Vector3 _lastGround;
    private readonly HashSet<Collider> _doorsNear = new(), _doorsNow = new();
    private readonly Collider[] _touching = new Collider[48];
    private bool _wasPaused;
    private readonly List<Collider> _dockDoors = new();
    private readonly HashSet<Collider> _dockOpen = new();
    private float _dockListAt;
    private float _animSpeed;
    private static readonly int SpeedParam = Animator.StringToHash("Speed");
    private CursorLockMode _previousLock;
    private bool _previousVisible;
    private static readonly int JumpParam = Animator.StringToHash("JumpPhase");
    private static readonly int MoveState = Animator.StringToHash("Idle Walk Run");
    private static readonly int StandJumpState = Animator.StringToHash("Jump Standing");
    private static readonly int RunJumpState = Animator.StringToHash("Jump Running");
    private static Collider s_playerCollider;
    public static bool IsActive { get; private set; }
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
        _solids.Tick(_body.transform.position);
        if (_intro) { IntroUpdate(keyboard, mouse); return; }

        bool blocked = !Application.isFocused || UIInputGuard.IsTextFieldFocused || UIModalGuard.IsCapturing;
        UpdateLooking(keyboard, mouse, blocked);

        if (!blocked)
        {
            if (_looking)
            {
                var delta = mouse.delta.ReadValue();
                _yaw += delta.x * 0.12f;
                _pitch = Mathf.Clamp(_pitch - delta.y * 0.12f, -80f, 80f);
            }
            if (!UIInputGuard.IsPointerOverUIToolkit() || _looking)
                _zoom = Mathf.Clamp(_zoom - WheelClicks(mouse.scroll.ReadValue().y) * ZoomPerClick, 0f, MaxZoom);
            _distance = Mathf.Lerp(_distance, _zoom, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            if (Mathf.Abs(_distance - _zoom) < 0.01f) _distance = _zoom;
            Move(keyboard);
            if (keyboard.eKey.wasPressedThisFrame && (_looking || !UIInputGuard.IsPointerOverUIToolkit())) Interact();
        }
        else
        {
            if (_steps != null && _steps.isPlaying) _steps.Stop();
            Move(null);   // no keys, but a jump still comes down
        }
        UpdateDoors();
        PositionCamera();
    }

    /// <summary>The mouse turns the view by itself, no button needed (Mr Savage, 2026-12-26). It is an ordinary pointer again while a window is
    /// open, after E opened a card and after Alt; a click on the world (or Alt) takes it back. The right button always turns.</summary>
    private void UpdateLooking(Keyboard keyboard, Mouse mouse, bool blocked)
    {
        if (blocked) { _turnHeld = false; SetLooking(false); return; }
        if (keyboard.leftAltKey.wasPressedThisFrame) _cursorFree = !_cursorFree;
        if (!mouse.rightButton.isPressed) _turnHeld = false;
        else if (mouse.rightButton.wasPressedThisFrame && !UIInputGuard.IsPointerOverUIToolkit()) _turnHeld = true;

        var panels = UIKeyBindingManager.Instance;
        bool window = panels != null && (panels.AnyPanelOpen || panels.AnyAuxiliaryOpen);
        if (!window && _cursorFree && mouse.leftButton.wasPressedThisFrame && !UIInputGuard.IsPointerOverUIToolkit()) _cursorFree = false;
        SetLooking(_turnHeld || !(_cursorFree || window));
    }

    /// <summary>One click of the wheel is 1 here (Input System, uniform scroll); with the platform's own numbers it is 120 on Windows.</summary>
    private static float WheelClicks(float scroll) => Mathf.Abs(scroll) >= 30f ? scroll / 120f : scroll;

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
        _solids.FillNow(_body.transform.position);
        _lastGround = _body.transform.position;
        _floorBefore = FloorView.Level;
        var tag = _body.AddComponent<AgentTypeTag>();
        tag.agentType = AgentType.Human;
        BuildVisual();
        if (_visual != null) _vest = BossVest.Make(_visual, _animator, FindFirstObjectByType<EmployeeSpawner>().BossAvatarModel);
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
        _pitch = 0f;
        _distance = _zoom = 0f;
        _vertical = 0f;
        _bob = 0f;
        _animSpeed = 0f;
        _airTime = 0f;
        _jumped = _inAir = false;
        _wasPaused = false;
        _doorsNear.Clear();
        _dockOpen.Clear();
        _dockListAt = 0f;
        _cursorFree = _turnHeld = false;
        _previousLock = Cursor.lockState;
        _previousVisible = Cursor.visible;
        _freeLook.enabled = false;
        _active = true;
        IsActive = true;
        EnableFocusOverride();
        if (!s_introPlayed && _visual != null) { StartIntro(cameraAt, cameraTurn); return; }
        PositionCamera();
        ShowControlsToast();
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
        if (_active && _intro) IntroArms();
    }

    /// <summary>The jump clips lift the hips by themselves, and the real jump lifts the whole body: take the clip's own lift out again.</summary>
    private void KeepClipDown()
    {
        if (_visual == null || !_visual.activeInHierarchy || _animator == null || !_animator.isHuman) return;
        var hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
        if (hips == null) return;
        float lift = _inAir ? Mathf.Max(0f, hips.position.y - _visual.transform.position.y - JumpInMotion.HipHeight) : 0f;
        _visual.transform.localPosition = Vector3.down * lift;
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
    }

    private void Move(Keyboard keyboard)
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        var input = keyboard == null ? Vector2.zero : new Vector2((keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
            (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
        input = Vector2.ClampMagnitude(input, 1f);
        bool running = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
        float speed = input.magnitude * (running ? RunSpeed : WalkSpeed);
        var direction = Quaternion.Euler(0f, _yaw, 0f) * new Vector3(input.x, 0f, input.y);
        bool stood = _controller.isGrounded;
        if (stood && _vertical <= 0f) { _vertical = JumpInMotion.Stick(speed); _jumped = false; }
        if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame && !_jumped && (stood || _airTime < JumpInMotion.LateJump))
        {
            _vertical = JumpInMotion.JumpSpeed;
            _jumped = true;
        }
        else if (!stood) _vertical -= JumpInMotion.Gravity * dt;
        var hit = _controller.Move((direction * (running ? RunSpeed : WalkSpeed) + Vector3.up * _vertical) * dt);
        bool grounded = _controller.isGrounded;
        if (stood && !grounded && !_jumped) _vertical = 0f;                       // walked off an edge: start falling from rest
        if ((hit & CollisionFlags.Above) != 0 && _vertical > 0f) _vertical = 0f;   // bumped the head
        _airTime = grounded ? 0f : _airTime + dt;
        if (grounded) _lastGround = _controller.transform.position;
        else if (_controller.transform.position.y < _lastGround.y - 25f)
        {
            _controller.enabled = false;                                          // fell out of the world: back to the last floor
            _controller.transform.position = _lastGround + Vector3.up * 0.5f;
            _controller.enabled = true;
            _vertical = 0f;
        }
        _body.transform.position = _controller.transform.position;
        // Up a stair onto the second floor and down again: the view shows the floor the player is on.
        float feet = _body.transform.position.y;
        if (grounded && SecondFloor.Exists)
        {
            if (FloorView.Level == 0 && feet > SecondFloor.Top - 0.3f) FloorView.Set(1);
            else if (FloorView.Level == 1 && feet < SecondFloor.Top - 1f) FloorView.Set(0);
        }
        if (direction.sqrMagnitude > 0.01f)
            _body.transform.rotation = Quaternion.Slerp(_body.transform.rotation, Quaternion.LookRotation(direction), 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
        bool walking = direction.sqrMagnitude > 0.01f && _airTime < JumpInMotion.FallAfter && !_jumped;
        Animate(speed);
        if (walking) _bob += Time.unscaledDeltaTime * (running ? 12f : 8f);
        if (_steps != null)
        {
            _steps.pitch = running ? 1.3f : 1f;
            if (walking && !_steps.isPlaying) _steps.Play();
            else if (!walking && _steps.isPlaying) _steps.Stop();
        }
    }

    /// <summary>Idle, walk and run blend into each other by speed in metres a second.</summary>
    private void Animate(float speed)
    {
        _animSpeed = Mathf.MoveTowards(_animSpeed, speed, 18f * Time.unscaledDeltaTime);
        if (_animator != null && _animator.runtimeAnimatorController != null && _animator.isActiveAndEnabled) _animator.SetFloat(SpeedParam, _animSpeed);
        AnimateJump();
    }

    /// <summary>The jump clips have no clock of their own: the pose follows how fast the body goes up or down, so it always fits the jump.</summary>
    private void AnimateJump()
    {
        bool air = _jumped || _airTime > JumpInMotion.FallAfter;
        if (_animator == null || _animator.runtimeAnimatorController == null || !_animator.isActiveAndEnabled) return;   // first person: caught up when shown again
        bool begins = air && !_inAir;
        if (begins) _runJump = _animSpeed > 1f;
        if (air) _animator.SetFloat(JumpParam, JumpInMotion.ClipTime(JumpInMotion.Phase(_vertical), _runJump));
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

    private void PositionCamera()
    {
        var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 eye = _body.transform.position + Vector3.up * (EyeHeight + (_controller.isGrounded ? Mathf.Sin(_bob) * 0.025f : 0f));
        float distance = _distance;
        if (distance > 0.05f)
        {
            if (_solids.SphereCast(eye, 0.15f, -(rotation * Vector3.forward), distance, out var hit)) distance = Mathf.Max(0f, hit.distance - 0.05f);
        }
        _camera.transform.SetPositionAndRotation(eye - rotation * Vector3.forward * distance, rotation);
        if (_visual != null) _visual.SetActive(distance > 0.5f);
    }

    private void Interact()
    {
        var hits = Physics.RaycastAll(new Ray(_camera.transform.position, _camera.transform.forward), InteractDistance + _distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            var target = hit.collider;
            if (IsOwnCollider(target)) continue;
            if (Vector3.Distance(hit.point, _body.transform.position + Vector3.up * EyeHeight) > InteractDistance)
            {
                if (!target.isTrigger) break;
                continue;
            }
            var person = target.GetComponentInParent<EmployeeIdentity>();
            if (person != null && person.Record != null)
            {
                var ui = FindFirstObjectByType<EmployeeInfoUI>();
                if (ui != null) { ui.Show(person.Record); _cursorFree = true; }
                else Debug.LogWarning("[JumpInPlayer] Employee info panel is unavailable.");
                return;
            }
            var vending = target.GetComponentInParent<VendingMachine>();
            if (vending != null) { VendingUI.Open(vending); _cursorFree = true; return; }
            var outbound = target.GetComponentInParent<OutboundPalletBuilder>();
            if (outbound != null && !string.IsNullOrEmpty(outbound.OrderId)) { OrderPalletCard.Toggle(outbound); _cursorFree = true; return; }
            var pallet = target.GetComponentInParent<GameCore.Inventory.PalletData>();
            if (pallet != null) { PalletCard.Click(pallet.gameObject); _cursorFree = true; return; }
            if (!target.isTrigger) break;
        }
    }

    private void SetLooking(bool looking)
    {
        if (_looking == looking) return;
        _looking = looking;
        if (looking) Mouse.current?.WarpCursorPosition(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));   // never left resting on a HUD button
        Cursor.lockState = looking ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !looking;
    }

    private void Leave()
    {
        ClearIntro();
        _vest?.Destroy();
        _vest = null;
        _active = false;
        IsActive = false;
        s_playerCollider = null;
        _looking = false;
        Cursor.lockState = _previousLock;
        Cursor.visible = _previousVisible;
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
        if (!_active || _intro) return;
        var old = GUI.color;
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(Screen.width * 0.5f - 6f, Screen.height * 0.5f - 1f, 12f, 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(Screen.width * 0.5f - 1f, Screen.height * 0.5f - 6f, 2f, 12f), Texture2D.whiteTexture);
        GUI.color = old;
    }
}
