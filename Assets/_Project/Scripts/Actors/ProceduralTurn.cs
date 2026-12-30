using UnityEngine;

/// <summary>
/// Universal procedural turning animation for V-mode player and all NPCs (2026-12-29).
/// Measures yaw angular velocity and horizontal speed each frame and layers natural turn body language
/// on top of the Animator pose in LateUpdate:
///   - Moving turns: torso banks inward, head/upper body lead into the turn, subtle shoulder counter-twist.
///   - Turning in place: head leads, torso follows, subtle weight shift & alternating pivot-foot step lift
///     so characters pivot naturally instead of rotating like rigid statues on the Y axis.
/// Runs on unscaled time so it works while paused (V mode) and stays smooth at 1x–10x speed.
/// </summary>
[DefaultExecutionOrder(1100)]
[DisallowMultipleComponent]
public sealed class ProceduralTurn : MonoBehaviour
{
    private Animator _animator;
    private AgentAnimation _legs;
    private BreakActivity _break;
    private NpcLedgePose _ledge;

    private float _prevYaw;
    private Vector3 _prevPos;
    private bool _init;

    private float _turnRateSmooth;     // deg/s, signed (+ = turning right, - = turning left)
    private float _speedSmooth;        // m/s
    private float _stepPhase;          // advances while turning in place to drive gentle foot pivot

    private const float DeadzoneDegPerSec = 8f;
    private const float FullTurnDegPerSec = 180f;
    private const float MovingSpeedRef = 1.1f;

    /// <summary>When true, temporarily skips procedural turn posing (e.g. during V-mode climb/intro/bathroom).</summary>
    public bool Suppressed { get; set; }

    public static void Attach(Animator body)
    {
        if (body == null || !body.isHuman || body.GetComponent<ProceduralTurn>() != null) return;
        body.gameObject.AddComponent<ProceduralTurn>()._animator = body;
    }

    private void Awake()
    {
        if (_animator == null) _animator = GetComponent<Animator>();
        _legs = GetComponentInParent<AgentAnimation>();
        _ledge = GetComponentInParent<NpcLedgePose>();
    }

    private void OnEnable()
    {
        _init = false;
        _turnRateSmooth = 0f;
        _speedSmooth = 0f;
        _stepPhase = 0f;
    }

    private void LateUpdate()
    {
        if (_animator == null || !_animator.isActiveAndEnabled || !_animator.isHuman) return;

        float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.0001f, 0.1f);
        float yaw = transform.eulerAngles.y;
        Vector3 pos = transform.position;

        if (!_init)
        {
            _prevYaw = yaw;
            _prevPos = pos;
            _init = true;
            return;
        }

        // Teleports reset smoothing so we never flash a turn snap
        Vector3 deltaPos = pos - _prevPos;
        deltaPos.y = 0f;
        if (deltaPos.sqrMagnitude > 4f)
        {
            _prevYaw = yaw;
            _prevPos = pos;
            _turnRateSmooth = 0f;
            _speedSmooth = 0f;
            return;
        }

        // Frozen simulation with zero movement: hold quiet
        if (Time.timeScale <= 0f && deltaPos.sqrMagnitude < 1e-6f && Mathf.Abs(Mathf.DeltaAngle(_prevYaw, yaw)) < 0.05f)
            return;

        float rawRate = Mathf.DeltaAngle(_prevYaw, yaw) / dt;
        float rawSpeed = deltaPos.magnitude / dt;
        _prevYaw = yaw;
        _prevPos = pos;

        // Clamp absurd spikes
        rawRate = Mathf.Clamp(rawRate, -480f, 480f);
        rawSpeed = Mathf.Clamp(rawSpeed, 0f, 8f);

        float blend = 1f - Mathf.Exp(-10f * dt);
        _turnRateSmooth = Mathf.Lerp(_turnRateSmooth, rawRate, blend);
        _speedSmooth = Mathf.Lerp(_speedSmooth, rawSpeed, 1f - Mathf.Exp(-8f * dt));

        // Skip while riding, seated/lying, or mid-climb
        if (Busy()) { _turnRateSmooth = 0f; return; }

        float absRate = Mathf.Abs(_turnRateSmooth);
        if (absRate < DeadzoneDegPerSec) return;

        // Signed normalized turn intensity in [-1, 1] (+ = turning right, - = turning left)
        float sign = Mathf.Sign(_turnRateSmooth);
        float mag = Mathf.Clamp01((absRate - DeadzoneDegPerSec) / (FullTurnDegPerSec - DeadzoneDegPerSec));
        float turn = sign * LedgeClimbPose.Smooth01(mag);
        float moveBlend = Mathf.Clamp01(_speedSmooth / MovingSpeedRef);
        float inPlaceW = (1f - moveBlend) * Mathf.Abs(turn);

        Transform B(HumanBodyBones b) => _animator.GetBoneTransform(b);
        var hips = B(HumanBodyBones.Hips);
        var spine = B(HumanBodyBones.Spine);
        var chest = B(HumanBodyBones.Chest);
        var upperChest = B(HumanBodyBones.UpperChest);
        var head = B(HumanBodyBones.Head);

        Vector3 up = Vector3.up;
        Vector3 fwd = transform.forward;
        Vector3 right = transform.right;

        // 1. Head leads into the turn, upper torso follows (classic AAA turn anticipation)
        float headLeadDeg = turn * Mathf.Lerp(14f, 18f, moveBlend);
        float torsoLeadDeg = turn * Mathf.Lerp(10f, 12f, moveBlend);
        LedgeClimbPose.ApplyBoneRot(spine, torsoLeadDeg * 0.45f, up);
        LedgeClimbPose.ApplyBoneRot(chest, torsoLeadDeg * 0.35f, up);
        LedgeClimbPose.ApplyBoneRot(upperChest, torsoLeadDeg * 0.20f, up);
        LedgeClimbPose.ApplyBoneRot(head, headLeadDeg, up);

        // 2. Banking lean inward while moving (left turn leans slightly left, right turn leans slightly right)
        float bankDeg = -turn * Mathf.Lerp(2.5f, 8.5f, moveBlend);
        LedgeClimbPose.ApplyBoneRot(spine, bankDeg * 0.65f, fwd);
        LedgeClimbPose.ApplyBoneRot(chest, bankDeg * 0.35f, fwd);
        // Keep head slightly level against the bank so eyes stay on the horizon
        LedgeClimbPose.ApplyBoneRot(head, -bankDeg * 0.55f, fwd);

        // 3. Subtle shoulder/arm follow-through on sharp turns
        float armLagDeg = -turn * 6f * moveBlend;
        LedgeClimbPose.ApplyBoneRot(B(HumanBodyBones.LeftUpperArm), armLagDeg, right);
        LedgeClimbPose.ApplyBoneRot(B(HumanBodyBones.RightUpperArm), -armLagDeg, right);

        // 4. Turning in place: subtle weight shift & alternating foot pivot lift
        if (inPlaceW > 0.04f)
        {
            _stepPhase += dt * (4.5f + Mathf.Abs(_turnRateSmooth) * 0.025f);
            float wave = Mathf.Sin(_stepPhase);

            // Tiny lateral weight shift & hip dip
            if (hips != null)
            {
                hips.position += right * (wave * 0.022f * inPlaceW);
                hips.position -= up * (Mathf.Abs(wave) * 0.018f * inPlaceW);
            }

            // Alternating knee flex so the feet feel like they're stepping around the turn
            float liftL = Mathf.Max(0f, wave) * 18f * inPlaceW;
            float liftR = Mathf.Max(0f, -wave) * 18f * inPlaceW;
            LedgeClimbPose.ApplyLegTuck(B(HumanBodyBones.LeftUpperLeg), B(HumanBodyBones.LeftLowerLeg), right, liftL);
            LedgeClimbPose.ApplyLegTuck(B(HumanBodyBones.RightUpperLeg), B(HumanBodyBones.RightLowerLeg), right, liftR);
        }
    }

    private bool Busy()
    {
        if (Suppressed) return true;
        if (_ledge != null && _ledge.IsActive) return true;
        if (_legs == null) return false;
        if (_legs.IsRiding) return true;
        if (_break == null) _break = _legs.GetComponent<BreakActivity>();
        return _break != null && (_break.IsSeated || _break.Lying || _break.AtDesk);
    }
}
