using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using WoWControls;

/// <summary>
/// Point-and-click movement and interaction for V mode (2026-12-29).
/// Left-clicking the ground or an interactable while zoomed out (and with no build tool in hand)
/// pathfinds the boss there via NavMesh and automatically interacts on arrival.
/// Double-click or Shift+Click runs; any WASD/Space input immediately returns manual control.
/// </summary>
public sealed partial class JumpInPlayer
{
    private ClickMoveInput _clickInput;
    private PlacementStateMachine _buildTools;

    private bool _clickActive;
    private bool _clickRun;
    private Vector3 _clickDest;
    private Vector3 _clickFacePoint;
    private Transform _clickFollow;
    private float _clickArrivalDist;
    private Action _clickAction;

    private NavMeshPath _clickPath;
    private Vector3[] _clickCorners = Array.Empty<Vector3>();
    private int _clickCornerIdx;
    private float _clickRepathAt;
    private float _clickLastClickTime = -10f;
    private Vector3 _clickLastClickPos;
    private Vector3 _clickProgressPos;
    private float _clickProgressTime;
    private float _clickYawSmooth;

    private GameObject _reticleRoot;
    private LineRenderer[] _outerArcs;
    private LineRenderer _innerRing;
    private LineRenderer[] _cornerTicks;
    private LineRenderer _rippleRing;
    private Material _reticleMat;
    private Color _reticleColor;
    private float _reticleAge;
    private float _rippleAge = 99f;
    private int _clickConsumedFrame = -1;

    private const float DoubleClickWindow = 0.50f;
    private const float WaypointReach = 0.48f;
    private const float StuckTimeout = 1.25f;
    private const float RippleDuration = 0.45f;

    /// <summary>Wraps <see cref="WoWPlayerInput"/> so point-and-click can steer <see cref="WoWCharacterMovement"/>
    /// with zero duplicate movement logic while any keyboard/mouse-steer input cancels immediately.</summary>
    private sealed class ClickMoveInput : ICharacterInput
    {
        private readonly JumpInPlayer _owner;
        private readonly ICharacterInput _raw;

        public ClickMoveInput(JumpInPlayer owner, ICharacterInput raw)
        {
            _owner = owner;
            _raw = raw;
        }

        public CharacterCommand ReadCharacter()
        {
            var c = _raw.ReadCharacter();
            if (!_owner._clickActive) return c;

            // Any manual movement or steering input immediately cancels point-and-click.
            if (Mathf.Abs(c.Forward) > 0.01f || Mathf.Abs(c.Strafe) > 0.01f || Mathf.Abs(c.Turn) > 0.01f ||
                c.Jump || c.MouseForward || c.Steering || c.ToggleAutoRun)
            {
                _owner.CancelPointClick();
                return c;
            }

            if (_owner.TryComputeClickSteer(out float steerYaw, out bool run))
            {
                c.Forward = 1f;
                c.Run = run;
                c.Steering = true;
                c.SteerYaw = steerYaw;
            }
            return c;
        }
    }

    private void InitPointClick(PlacementStateMachine tools)
    {
        _buildTools = tools;
        _clickPath ??= new NavMeshPath();
        _clickInput = new ClickMoveInput(this, _input);
        _motor.InputSource = _clickInput;
        CancelPointClick();
    }

    private void PointClickUpdate(Keyboard keyboard)
    {
        if (!_active || _intro || _camera == null || _body == null || _view == null) return;

        // If a build tool is picked up or player gets busy/climbs/drives, stop any active click walk.
        bool building = _buildTools != null && _buildTools.HasToolInHand;
        if (building || Busy || Climbing || IsDrivingReachTruck)
        {
            if (_clickActive) CancelPointClick();
            return;
        }

        // Handle short left-click when zoomed out (3rd-person / bird's-eye) and not over UI.
        if (_input != null && _input.Clicked && !Blocked() && _view.Distance >= FirstPerson && !UIInputGuard.IsPointerOverUIToolkit())
        {
            HandlePointClick(keyboard);
        }

        if (!_clickActive) return;

        // Update moving target (e.g. a walking employee)
        if (_clickFollow != null)
        {
            _clickDest = _clickFollow.position;
            _clickFacePoint = _clickFollow.position;
            if (Time.unscaledTime >= _clickRepathAt)
            {
                _clickRepathAt = Time.unscaledTime + 0.4f;
                ComputeClickPath(_body.transform.position, _clickDest);
            }
        }

        UpdateClickRing();

        // Check arrival
        Vector3 me = _body.transform.position;
        Vector3 toGoal = _clickDest - me;
        float horizDist = new Vector2(toGoal.x, toGoal.z).magnitude;
        float vertDist = Mathf.Abs(toGoal.y);

        if (horizDist <= _clickArrivalDist && vertDist < 2.2f)
        {
            var action = _clickAction;
            Vector3 face = _clickFacePoint;
            CancelPointClick();
            FaceClickPoint(face);
            action?.Invoke();
            return;
        }

        // Stuck detection (using unscaled time so it works while paused too)
        if (Vector3.Distance(me, _clickProgressPos) > 0.10f)
        {
            _clickProgressPos = me;
            _clickProgressTime = Time.unscaledTime;
        }
        else if (Time.unscaledTime - _clickProgressTime > StuckTimeout)
        {
            CancelPointClick();
        }
    }

    private void HandlePointClick(Keyboard keyboard)
    {
        var mouse = Mouse.current;
        if (mouse == null) return;
        Vector2 screenPos = mouse.position.ReadValue();
        Ray ray = _camera.ScreenPointToRay(screenPos);

        bool shiftHeld = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
        float sinceLast = Time.unscaledTime - _clickLastClickTime;

        WorldClickPick.SyncPhysicsIfPaused();

        // 0. Yourself: the boss's ID card
        if (ClickedSelf(ray))
        {
            _clickConsumedFrame = Time.frameCount;
            CancelPointClick();
            var head = _animator != null && _animator.isHuman ? _animator.GetBoneTransform(HumanBodyBones.Head) : null;
            BossCard.Show(head, _body.transform);
            return;
        }

        // 1. Check interactables first (employees, doors, bathroom fixtures, vending, pallets)
        if (TryPickClickInteractable(ray, out Vector3 targetPos, out Vector3 facePoint, out Transform follow, out float reach, out Action action))
        {
            _clickConsumedFrame = Time.frameCount;
            bool run = shiftHeld || (sinceLast <= DoubleClickWindow && Vector3.Distance(targetPos, _clickLastClickPos) < 2.5f);
            _clickLastClickTime = Time.unscaledTime;
            _clickLastClickPos = targetPos;
            BeginPointClick(targetPos, facePoint, follow, reach, run, action, isInteract: true);
            return;
        }

        // 2. Otherwise check walkable ground / deck / dock / road
        if (TryPickClickGround(ray, out Vector3 groundPoint))
        {
            _clickConsumedFrame = Time.frameCount;
            bool run = shiftHeld || (sinceLast <= DoubleClickWindow && Vector3.Distance(groundPoint, _clickLastClickPos) < 2.5f);
            _clickLastClickTime = Time.unscaledTime;
            _clickLastClickPos = groundPoint;
            BeginPointClick(groundPoint, groundPoint, null, 0.35f, run, null, isInteract: false);
        }
    }

/// <summary>Does the ray pass through the boss's own body?</summary>
    private bool ClickedSelf(Ray ray)
    {
        for (int i = 1; i <= 8; i++)
        {
            Vector3 p = _body.transform.position + Vector3.up * (Height * i / 8.5f);
            float along = Vector3.Dot(p - ray.origin, ray.direction);
            if (along > 0f && (ray.origin + ray.direction * along - p).sqrMagnitude < 0.3f * 0.3f) return true;
        }
        return false;
    }

    private bool TryPickClickInteractable(Ray ray, out Vector3 targetPos, out Vector3 facePoint,
        out Transform follow, out float reach, out Action action)
    {
        targetPos = default;
        facePoint = default;
        follow = null;
        reach = 1.6f;
        action = null;

        // Check GuardShackDoor proximity along ray (doors may have no collider of their own)
        GuardShackDoor bestDoor = null;
        float bestDoorDist = float.MaxValue;
        for (int i = 0; i < GuardShackDoor.All.Count; i++)
        {
            var d = GuardShackDoor.All[i];
            if (d == null) continue;
            Vector3 dp = d.DoorPoint;
            float along = Vector3.Dot(dp - ray.origin, ray.direction);
            if (along < 0.2f || along > 60f) continue;
            Vector3 closest = ray.origin + ray.direction * along;
            if ((closest - dp).sqrMagnitude < 0.65f * 0.65f && along < bestDoorDist)
            {
                bestDoorDist = along;
                bestDoor = d;
            }
        }

        var hits = Physics.RaycastAll(ray, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        if (bestDoor != null && (hits.Length == 0 || bestDoorDist <= hits[0].distance + 0.5f))
        {
            Vector3 dp = bestDoor.DoorPoint;
            Vector3 fromDoor = _body.transform.position - dp;
            fromDoor.y = 0f;
            Vector3 stand = dp + (fromDoor.sqrMagnitude > 0.01f ? fromDoor.normalized : bestDoor.transform.right) * 1.05f;
            stand.y = bestDoor.transform.position.y;
            targetPos = stand;
            facePoint = dp;
            reach = 1.35f;
            action = bestDoor.ToggleByPlayer;
            return true;
        }

        foreach (var hit in hits)
        {
            if (IsOwnCollider(hit.collider)) continue;
            var col = hit.collider;

            // Bathroom stall
            var stall = col.GetComponentInParent<BathroomStall>();
            if (stall != null && !stall.Broken)
            {
                var bath = stall.GetComponentInParent<Bathroom>();
                targetPos = stall.StandPoint;
                facePoint = stall.DoorPoint;
                reach = 1.25f;
                action = () =>
                {
                    if (stall.Shut) stall.Shut = false;
                    else if (stall.NeedsFlush) Flush(stall);
                    else if (bath != null && stall.User == null) Sit(bath, stall);
                };
                return true;
            }

            // Bathroom sink
            var sink = col.GetComponentInParent<BathroomSink>();
            if (sink != null && sink.User == null)
            {
                targetPos = sink.StepBack;
                facePoint = sink.tap != null ? sink.tap.position : sink.transform.position;
                reach = 1.15f;
                action = () => Wash(sink);
                return true;
            }

            // Bathroom urinal
            var urinal = col.GetComponentInParent<BathroomUrinal>();
            if (urinal != null)
            {
                targetPos = urinal.StepBack;
                facePoint = urinal.Bowl;
                reach = 1.15f;
                action = () => { if (urinal.NeedsFlush) Flush(urinal); else Pee(urinal); };
                return true;
            }

            // Bathroom attendant stand
            var stand = col.GetComponentInParent<BathroomStand>();
            if (stand != null && stand.Man != null)
            {
                targetPos = stand.Man.position;
                facePoint = stand.Man.position;
                reach = 1.9f;
                action = () => OpenScents(stand);
                return true;
            }

            // Drivable reach truck: click to walk up and mount onto the dead man pedal.
            var rtSlot = col.GetComponentInParent<MHEOperatorSlot>();
            if (IsDrivableReachTruck(rtSlot))
            {
                targetPos = rtSlot.transform.TransformPoint(new Vector3(0.95f, 0f, 0.25f));
                targetPos.y = rtSlot.transform.position.y;
                facePoint = rtSlot.OperatorAnchor != null ? rtSlot.OperatorAnchor.position : rtSlot.transform.position;
                reach = 1.65f;
                action = () => TryMountReachTruck(rtSlot);
                return true;
            }

            // Standard F-interactables (Employee, VendingMachine, OutboundPalletBuilder, PalletData)
            if (UseOf(col) is { } use)
            {
                var emp = col.GetComponentInParent<EmployeeIdentity>();
                follow = emp != null ? emp.transform : null;
                targetPos = follow != null ? follow.position : hit.point;
                facePoint = targetPos;
                reach = emp != null ? 1.85f : 1.75f;
                action = use;
                return true;
            }

            // Stop checking behind solid non-trigger walls/floors
            if (!col.isTrigger && hit.normal.y < 0.65f) break;
        }

        return false;
    }

    private bool TryPickClickGround(Ray ray, out Vector3 point)
    {
        point = default;
        float bestDist = float.MaxValue;
        bool found = false;

        // Main world physics
        var hits = Physics.RaycastAll(ray, 150f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            var h = hits[i];
            if (IsOwnCollider(h.collider) || h.normal.y < 0.65f) continue;
            if (h.distance < bestDist) { bestDist = h.distance; point = h.point; found = true; }
        }

        // Walker solid scene (catches docks, shack deck, raised warehouse floors without standard colliders)
        if (_solids != null && _solids.Physics3D.Raycast(ray.origin, ray.direction, out var solidHit, 150f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            if (solidHit.normal.y >= 0.65f && solidHit.distance < bestDist)
            {
                bestDist = solidHit.distance;
                point = solidHit.point;
                found = true;
            }
        }

        return found;
    }

    private void BeginPointClick(Vector3 dest, Vector3 facePoint, Transform follow, float arrivalDist, bool run, Action action, bool isInteract)
    {
        _clickDest = dest;
        _clickFacePoint = facePoint;
        _clickFollow = follow;
        _clickArrivalDist = arrivalDist;
        _clickRun = run;
        _clickAction = action;
        _clickActive = true;
        _clickProgressPos = _body.transform.position;
        _clickProgressTime = Time.unscaledTime;
        _clickRepathAt = Time.unscaledTime + 0.4f;
        _clickYawSmooth = _controller != null ? _controller.transform.eulerAngles.y : _yaw;

        ComputeClickPath(_body.transform.position, dest);
        ShowClickRing(dest, isInteract);
    }

    private void ComputeClickPath(Vector3 from, Vector3 to)
    {
        _clickPath ??= new NavMeshPath();
        bool startOk = NavMesh.SamplePosition(from, out var startHit, 2.0f, NavMesh.AllAreas);
        bool endOk = NavMesh.SamplePosition(to, out var endHit, 2.0f, NavMesh.AllAreas);

        if (startOk && endOk && NavMesh.CalculatePath(startHit.position, endHit.position, NavMesh.AllAreas, _clickPath)
            && _clickPath.corners != null && _clickPath.corners.Length >= 2)
        {
            // Append the exact clicked point if it's slightly off the NavMesh (e.g. inside guard shack or tight doorway)
            var c = _clickPath.corners;
            if (Vector3.Distance(c[c.Length - 1], to) > 0.25f && Vector3.Distance(c[c.Length - 1], to) < 3.0f)
            {
                _clickCorners = new Vector3[c.Length + 1];
                Array.Copy(c, _clickCorners, c.Length);
                _clickCorners[c.Length] = to;
            }
            else
            {
                _clickCorners = c;
            }
            _clickCornerIdx = 1;
        }
        else
        {
            // Direct walk fallback (works inside guard shack, on platforms, or off-NavMesh decks)
            _clickCorners = new[] { from, to };
            _clickCornerIdx = 1;
        }
    }

    private bool TryComputeClickSteer(out float steerYaw, out bool run)
    {
        steerYaw = _clickYawSmooth;
        run = _clickRun;
        if (!_clickActive || _body == null || _clickCorners == null || _clickCorners.Length == 0) return false;

        Vector3 me = _body.transform.position;
        while (_clickCornerIdx < _clickCorners.Length - 1)
        {
            Vector3 d = _clickCorners[_clickCornerIdx] - me;
            d.y = 0f;
            if (d.sqrMagnitude <= WaypointReach * WaypointReach) _clickCornerIdx++;
            else break;
        }

        Vector3 target = _clickCorners[Mathf.Min(_clickCornerIdx, _clickCorners.Length - 1)];
        Vector3 dir = target - me;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return false;

        float desiredYaw = Quaternion.LookRotation(dir.normalized, Vector3.up).eulerAngles.y;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        _clickYawSmooth = Mathf.MoveTowardsAngle(_clickYawSmooth, desiredYaw, 360f * dt);
        steerYaw = _clickYawSmooth;
        return true;
    }

    private void FaceClickPoint(Vector3 point)
    {
        if (_controller == null || _body == null) return;
        Vector3 dir = point - _body.transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;
        float yaw = Quaternion.LookRotation(dir.normalized, Vector3.up).eulerAngles.y;
        _controller.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        _body.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private void CancelPointClick()
    {
        _clickActive = false;
        _clickFollow = null;
        _clickAction = null;
        _clickCorners = Array.Empty<Vector3>();
        _clickCornerIdx = 0;
        if (_reticleRoot != null) _reticleRoot.SetActive(false);
    }

    private void LeavePointClick()
    {
        CancelPointClick();
        if (_reticleRoot != null) Destroy(_reticleRoot);
        if (_reticleMat != null) Destroy(_reticleMat);
        _reticleRoot = null;
        _outerArcs = null;
        _innerRing = null;
        _cornerTicks = null;
        _rippleRing = null;
        _reticleMat = null;
        _clickInput = null;
        _buildTools = null;
    }

    private void EnsureReticle()
    {
        if (_reticleRoot != null) return;

        _reticleRoot = new GameObject("[JumpInClickReticle]") { hideFlags = HideFlags.DontSave };
        var shader = Shader.Find("Sprites/Default");
        _reticleMat = shader != null ? new Material(shader) : null;

        LineRenderer MakeLine(string name, int count, float width, bool loop)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_reticleRoot.transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = loop;
            lr.positionCount = count;
            lr.startWidth = lr.endWidth = width;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (_reticleMat != null) lr.sharedMaterial = _reticleMat;
            return lr;
        }

        // 4 outer segmented digital arcs (rotating clockwise)
        _outerArcs = new LineRenderer[4];
        for (int i = 0; i < 4; i++)
            _outerArcs[i] = MakeLine($"OuterArc_{i}", 10, 0.032f, false);

        // Inner sleek octagon/ring (counter-rotating)
        _innerRing = MakeLine("InnerRing", 8, 0.020f, true);

        // 4 inward-pointing corner tick brackets
        _cornerTicks = new LineRenderer[4];
        for (int i = 0; i < 4; i++)
            _cornerTicks[i] = MakeLine($"Tick_{i}", 2, 0.026f, false);

        // Expanding digital ping ripple on each click
        _rippleRing = MakeLine("RippleRing", 32, 0.035f, true);
    }

    private void ShowClickRing(Vector3 at, bool isInteract)
    {
        EnsureReticle();
        _reticleColor = isInteract
            ? new Color(1.00f, 0.80f, 0.24f, 0.80f)   // warm holographic gold for interactables
            : new Color(0.24f, 0.90f, 1.00f, 0.76f);  // modern digital cyan for movement
        _reticleAge = 0f;
        _rippleAge = 0f;
        _reticleRoot.transform.position = new Vector3(at.x, at.y + 0.04f, at.z);
        _reticleRoot.SetActive(true);
        UpdateClickRing();
    }

    private void UpdateClickRing()
    {
        if (_reticleRoot == null || !_reticleRoot.activeSelf) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        _reticleAge += dt;
        _rippleAge += dt;
        _reticleRoot.transform.position = new Vector3(_clickDest.x, _clickDest.y + 0.04f, _clickDest.z);

        // Crisp pop-in scale + gentle holographic breathing pulse
        float pop = LedgeClimbPose.Smooth01(_reticleAge / 0.14f);
        float pulse = 1f + Mathf.Sin(_reticleAge * 5.2f) * 0.045f;
        float outerR = 0.36f * pop * pulse;
        float innerR = 0.19f * pop * (1f - Mathf.Sin(_reticleAge * 5.2f) * 0.035f);

        // Subtle digital shimmer on alpha
        float shimmer = 0.88f + 0.12f * Mathf.Sin(_reticleAge * 18f);
        Color mainCol = new Color(_reticleColor.r, _reticleColor.g, _reticleColor.b, _reticleColor.a * pop * shimmer);
        Color dimCol = new Color(_reticleColor.r, _reticleColor.g, _reticleColor.b, _reticleColor.a * 0.55f * pop);

        // 1. Outer segmented arcs rotating smoothly clockwise
        float outerSpin = _reticleAge * 1.15f;
        const float arcSpan = 0.95f; // radians per arc (~54 deg, leaves crisp 36 deg digital gaps)
        for (int s = 0; s < 4; s++)
        {
            var lr = _outerArcs[s];
            lr.startColor = lr.endColor = mainCol;
            float baseAng = outerSpin + s * (Mathf.PI * 0.5f);
            int n = lr.positionCount;
            for (int i = 0; i < n; i++)
            {
                float a = baseAng + (i / (float)(n - 1)) * arcSpan;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * outerR, 0f, Mathf.Sin(a) * outerR));
            }
        }

        // 2. Inner octagon counter-rotating
        float innerSpin = -_reticleAge * 1.65f;
        _innerRing.startColor = _innerRing.endColor = dimCol;
        for (int i = 0; i < _innerRing.positionCount; i++)
        {
            float a = innerSpin + (i / (float)_innerRing.positionCount) * Mathf.PI * 2f;
            _innerRing.SetPosition(i, new Vector3(Mathf.Cos(a) * innerR, 0.005f, Mathf.Sin(a) * innerR));
        }

        // 3. Four inward digital tick brackets
        float tickIn = outerR * 0.66f;
        float tickOut = outerR * 0.92f;
        for (int s = 0; s < 4; s++)
        {
            var lr = _cornerTicks[s];
            lr.startColor = lr.endColor = mainCol;
            float a = outerSpin + s * (Mathf.PI * 0.5f) + arcSpan * 0.5f;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            lr.SetPosition(0, new Vector3(ca * tickIn, 0.006f, sa * tickIn));
            lr.SetPosition(1, new Vector3(ca * tickOut, 0.006f, sa * tickOut));
        }

        // 4. Expanding click ping ripple (fades out smoothly over RippleDuration)
        if (_rippleAge < RippleDuration)
        {
            _rippleRing.enabled = true;
            float u = _rippleAge / RippleDuration;
            float ease = 1f - (1f - u) * (1f - u);
            float r = Mathf.Lerp(0.14f, 0.64f, ease);
            Color ripCol = new Color(_reticleColor.r, _reticleColor.g, _reticleColor.b, _reticleColor.a * (1f - u) * 0.95f);
            _rippleRing.startColor = _rippleRing.endColor = ripCol;
            _rippleRing.startWidth = _rippleRing.endWidth = Mathf.Lerp(0.042f, 0.008f, u);
            for (int i = 0; i < _rippleRing.positionCount; i++)
            {
                float a = (i / (float)_rippleRing.positionCount) * Mathf.PI * 2f;
                _rippleRing.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0.008f, Mathf.Sin(a) * r));
            }
        }
        else
        {
            _rippleRing.enabled = false;
        }
    }
}
