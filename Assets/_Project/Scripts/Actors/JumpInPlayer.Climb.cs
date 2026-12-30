using UnityEngine;

/// <summary>
/// Procedural ledge climbing and jumping down for the boss in V mode (2026-12-29).
/// Measures the exact ledge face and top height, locks both hands onto the real lip (ledgeY + 0.05 m)
/// with analytical 2-bone arm IK during Climb Up, and uses a smooth flying-squirrel glide pose in midair
/// with ground-only landing absorption during Jump Down.
/// Runs on unscaled time so it works while paused, just like walking and the bathroom.
/// </summary>
public sealed partial class JumpInPlayer
{
    private const float MinLedgeHeight = 0.40f;   // shorter than this: CharacterController.stepOffset handles it
    private const float MaxLedgeHeight = 2.00f;   // "less than two meters tall"
    private const float ClimbReach = 1.05f;       // how far forward from feet to detect a face
    private const float DropReach = 0.85f;        // how far forward to probe for a drop-off
    private const float HandAboveLip = 0.05f;     // hands grab just 5 cm above the measured ledge top
    private const float HandSpread = 0.24f;       // half-width between left and right hands on the lip

    private bool _climbing;
    private bool _climbingUp;
    private float _climbT;
    private float _climbDuration;
    private float _climbHeight;                   // measured rise or drop in metres
    private Vector3 _climbFrom, _climbTo, _climbLip;
    private Vector3 _climbInto;                   // horizontal unit direction pointing into the ledge (or off the drop)
    private float _climbYaw;
    private float _prevAnimSpeed = 1f;
    private bool _climbGroundedSound;

    private bool Climbing => _climbing;

    /// <summary>True while climbing up or jumping down; pauses normal walking for the duration.</summary>
    private bool ClimbUpdate()
    {
        if (!_climbing) return false;
        _prompt = null;
        _use = null;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        _climbT += dt / Mathf.Max(0.2f, _climbDuration);
        float k = Mathf.Clamp01(_climbT);

        // Arc over the measured ledge lip so the body never clips straight through the edge.
        Vector3 pos;
        if (_climbingUp)
        {
            float lipClearY = _climbTo.y + 0.02f;
            float standDist = Mathf.Max(0.25f, Vector3.Distance(
                new Vector3(_climbFrom.x, 0f, _climbFrom.z),
                new Vector3(_climbLip.x, 0f, _climbLip.z)));
            // Stay right against the wall during reach/pull, then pull hips cleanly up and onto the lip.
            Vector3 hugPos = _climbLip - _climbInto * Mathf.Min(0.32f, standDist);
            hugPos.y = _climbFrom.y;

            if (k < 0.22f)
            {
                // Phase 1: step right up to the ledge face while reaching hands onto the exact lip.
                float u = Smooth01(k / 0.22f);
                pos = Vector3.Lerp(_climbFrom, hugPos, u);
            }
            else if (k < 0.68f)
            {
                // Phase 2: pull up vertically first, then ease forward onto the lip (natural mantle curve).
                float u = (k - 0.22f) / 0.46f;
                float uY = Smooth01(Mathf.Clamp01(u * 1.15f));
                float uXZ = u * u * (3f - 2f * u);
                float pullStartForward = Smooth01(Mathf.Clamp01((u - 0.22f) / 0.78f));
                pos = Vector3.Lerp(hugPos, _climbLip, pullStartForward * uXZ);
                pos.y = Mathf.Lerp(_climbFrom.y, lipClearY, uY);
            }
            else
            {
                // Phase 3: step/settle onto the landing point on top.
                float u = Smooth01((k - 0.68f) / 0.32f);
                pos = Vector3.Lerp(new Vector3(_climbLip.x, lipClearY, _climbLip.z), _climbTo, u);
            }
        }
        else
        {
            // Jump down: quick hop off (0..0.20), smooth airborne glide to touchdown (0.20..0.72),
            // then planted at _climbTo while absorbing the landing (0.72..1.00).
            float hopPeak = _climbFrom.y + Mathf.Lerp(0.14f, 0.24f, Mathf.InverseLerp(MinLedgeHeight, MaxLedgeHeight, _climbHeight));
            if (k < 0.20f)
            {
                float u = Smooth01(k / 0.20f);
                pos = Vector3.Lerp(_climbFrom, _climbLip, u);
                pos.y = Mathf.Lerp(_climbFrom.y, hopPeak, Mathf.Sin(u * Mathf.PI * 0.5f));
            }
            else if (k < 0.72f)
            {
                float u = (k - 0.20f) / 0.52f;
                pos = Vector3.Lerp(_climbLip, _climbTo, u);
                pos.y = Mathf.Lerp(hopPeak, _climbTo.y, u * u);
            }
            else
            {
                pos = _climbTo;
                if (!_climbGroundedSound)
                {
                    _climbGroundedSound = true;
                    if (_steps != null && _steps.clip != null)
                        AudioSource.PlayClipAtPoint(_steps.clip, _climbTo, 0.45f);
                }
            }
        }

        var rot = Quaternion.Euler(0f, _climbYaw, 0f);
        _controller.transform.SetPositionAndRotation(pos, rot);
        _body.transform.SetPositionAndRotation(pos, rot);
        if (_visual != null) _visual.transform.localRotation = Quaternion.identity;
        _bodyTurn = 0f;

        if (_steps != null && _steps.isPlaying) _steps.Stop();
        Vector3 pivot = pos + Vector3.up * _view.PivotHeight;
        _solids.Sight(pivot, pivot + Quaternion.Euler(_view.Pitch, _view.Yaw, 0f) * Vector3.back * _view.WantedDistance);
        _solids.Ceiling(pos, RoofAbove(pos));

        if (k >= 1f) FinishClimb();
        return true;
    }

    private void FindLedge()
    {
        if (_inAir || _solids == null || _body == null || _controller == null) return;
        Vector3 me = _body.transform.position;
        Vector3 fwd = _body.transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) return;
        fwd.Normalize();

        if (TryFindClimbUp(me, fwd, out var upTop, out var upLip, out var upDir))
        {
            Offer("Climb up", () => StartLedgeMove(upTop, upLip, upDir, climbUp: true));
            return;
        }
        if (TryFindJumpDown(me, fwd, out var downFloor))
        {
            Offer("Jump down", () => StartLedgeMove(downFloor, default, fwd, climbUp: false));
        }
    }

    private bool TryFindClimbUp(Vector3 me, Vector3 fwd, out Vector3 landing, out Vector3 lip, out Vector3 intoDir)
    {
        landing = default;
        lip = default;
        intoDir = fwd;
        var phys = _solids.Physics3D;

        // Probe waist height first (catches pallets & docks), then chest height (catches taller ledges)
        RaycastHit face = default;
        bool hitFace = phys.Raycast(me + Vector3.up * 0.50f, fwd, out face, ClimbReach, Physics.AllLayers, QueryTriggerInteraction.Ignore)
                    || phys.Raycast(me + Vector3.up * 0.95f, fwd, out face, ClimbReach, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        if (!hitFace || Mathf.Abs(face.normal.y) > 0.45f) return false;

        Vector3 into = -new Vector3(face.normal.x, 0f, face.normal.z);
        if (into.sqrMagnitude < 0.01f) return false;
        into.Normalize();
        if (Vector3.Dot(fwd, into) < 0.45f) return false;   // must actually be facing the ledge

        // Drop a ray straight down just past the lip to find the exact top surface
        Vector3 probeTop = new Vector3(face.point.x, me.y + MaxLedgeHeight + 0.5f, face.point.z) + into * 0.42f;
        if (!phys.Raycast(probeTop, Vector3.down, out var top, MaxLedgeHeight + 0.6f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            return false;

        float rise = top.point.y - me.y;
        if (rise < MinLedgeHeight || rise >= MaxLedgeHeight || top.normal.y < 0.72f)
            return false;

        // Make sure there's room to stand on top (no wall right behind the lip)
        Vector3 standPos = top.point + into * 0.18f;
        if (!HasHeadroom(standPos))
            return false;

        // Exact edge lip coordinates (face X/Z, measured top Y)
        lip = new Vector3(face.point.x, top.point.y, face.point.z) + into * 0.05f;
        landing = standPos;
        intoDir = into;
        return true;
    }

    private bool TryFindJumpDown(Vector3 me, Vector3 fwd, out Vector3 landing)
    {
        landing = default;
        var phys = _solids.Physics3D;

        // Make sure nothing solid blocks stepping off the edge
        if (phys.SphereCast(me + Vector3.up * 1.0f, 0.2f, fwd, out _, DropReach * 0.85f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            return false;

        Vector3 aheadTop = me + fwd * DropReach + Vector3.up * 0.55f;
        if (!phys.Raycast(aheadTop, Vector3.down, out var floor, MaxLedgeHeight + 0.8f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            return false;

        float drop = me.y - floor.point.y;
        if (drop < MinLedgeHeight + 0.05f || drop >= MaxLedgeHeight || floor.normal.y < 0.72f)
            return false;

        Vector3 landPos = floor.point + fwd * 0.22f;
        if (!HasHeadroom(landPos))
            return false;

        landing = landPos;
        return true;
    }

    private bool HasHeadroom(Vector3 feet)
    {
        var phys = _solids.Physics3D;
        Vector3 b = feet + Vector3.up * (Radius + 0.08f);
        Vector3 t = feet + Vector3.up * (Height - Radius - 0.05f);
        return phys.OverlapCapsule(b, t, Radius * 0.85f, new Collider[1], Physics.AllLayers, QueryTriggerInteraction.Ignore) == 0;
    }

    private void StartLedgeMove(Vector3 target, Vector3 measuredLip, Vector3 faceDir, bool climbUp)
    {
        if (_climbing || _controller == null || _motor == null) return;
        _climbing = true;
        _climbingUp = climbUp;
        _climbT = 0f;
        _climbGroundedSound = false;
        _climbFrom = _controller.transform.position;
        _climbTo = target + Vector3.up * 0.03f;
        _climbInto = faceDir.sqrMagnitude > 0.001f ? faceDir.normalized : _body.transform.forward;
        _climbYaw = Quaternion.LookRotation(_climbInto, Vector3.up).eulerAngles.y;
        _climbHeight = Mathf.Abs(_climbTo.y - _climbFrom.y);

        float hNorm = Mathf.InverseLerp(MinLedgeHeight, MaxLedgeHeight, _climbHeight);
        _climbDuration = climbUp
            ? Mathf.Lerp(0.72f, 1.28f, hNorm)
            : Mathf.Lerp(0.74f, 1.08f, hNorm);

        _climbLip = climbUp
            ? new Vector3(measuredLip.x, _climbTo.y, measuredLip.z)
            : Vector3.Lerp(_climbFrom, new Vector3(_climbTo.x, _climbFrom.y, _climbTo.z), 0.42f);

        _prompt = null;
        _use = null;
        _motor.enabled = false;
        _controller.enabled = false;

        if (_animator != null && _animator.runtimeAnimatorController != null && _animator.isActiveAndEnabled)
        {
            _prevAnimSpeed = _animator.speed;
            _animator.speed = 1f;
            _animator.SetFloat(SpeedParam, 0f);
            // Clean neutral base so procedural IK/gliding never fights the raw Mixamo 2 m reach or midair chop.
            _animator.CrossFadeInFixedTime(MoveState, 0.08f, 0);
        }
    }

    // ── Procedural bone posing (runs in LateUpdate after Animator) ───────────────────────────────────────

    private void ClimbPose()
    {
        if (!_climbing || _visual == null || !_visual.activeInHierarchy || _animator == null || !_animator.isHuman) return;
        float k = Mathf.Clamp01(_climbT);
        if (_climbingUp)
            LedgeClimbPose.PoseClimbUp(_animator, _visual.transform, k, _climbHeight, _climbLip, _climbInto, _climbTo.y);
        else
            LedgeClimbPose.PoseJumpDown(_animator, _visual.transform, k, _climbHeight);
    }

    private void FinishClimb()
    {
        _climbing = false;
        if (_animator != null && _animator.runtimeAnimatorController != null && _animator.isActiveAndEnabled)
        {
            _animator.speed = _prevAnimSpeed;
            _animator.CrossFadeInFixedTime(MoveState, 0.12f, 0);
        }
        if (_motor != null && _controller != null)
        {
            _motor.Teleport(_climbTo, _climbYaw);
            _motor.enabled = true;
            _controller.enabled = true;
        }
        _lastGround = _climbTo;
    }

    private void LeaveClimb()
    {
        if (!_climbing) return;
        _climbing = false;
        if (_animator != null) _animator.speed = _prevAnimSpeed;
    }

    private static float Smooth01(float x) => LedgeClimbPose.Smooth01(x);
}
