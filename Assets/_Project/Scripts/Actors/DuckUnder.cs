using UnityEngine;

/// <summary>Everybody ducks under what is lower than they are (Mr Savage, 2026-12-28): the crew, guards, visitors. The pose is <see cref="DuckPose"/>,
/// what is low is <see cref="LowThings"/>. A new kind of person: call <see cref="Attach"/> with the Animator of the body that is drawn.
/// Runs after everything else that poses a body.</summary>
[DefaultExecutionOrder(1500)]
[DisallowMultipleComponent]
public sealed class DuckUnder : MonoBehaviour
{
    private DuckPose _pose;
    private Animator _animator;
    private AgentAnimation _legs;
    private BreakActivity _break;
    private float _drop, _dropSpeed;
    private Vector3 _last, _going;
    private bool _near;
    private float _lookAt;

    /// <summary>Everybody drawn and on the scene now (the boss on foot is not in here): used by whatever happens at people's feet.</summary>
    public static readonly System.Collections.Generic.List<DuckUnder> Everybody = new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEverybody() => Everybody.Clear();
    private void OnEnable() => Everybody.Add(this);

    public Animator Body => _animator;
    /// <summary>Not on a machine, a chair or the floor.</summary>
    public bool OnFoot => !Busy();

    /// <summary>Metres the head is down now.</summary>
    public float Drop => _drop;
    public float Top => _pose != null ? _pose.Top : 0f;

    public static void Attach(Animator body)
    {
        if (body == null || !body.isHuman) return;
        if (body.GetComponent<DuckUnder>() == null) body.gameObject.AddComponent<DuckUnder>()._animator = body;
        ProceduralTurn.Attach(body);
    }

    private void Start()
    {
        if (_animator == null) _animator = GetComponent<Animator>();
        _pose = new DuckPose(_animator, transform);
        _legs = GetComponentInParent<AgentAnimation>();
        _last = transform.position;
        if (!_pose.Valid) enabled = false;
    }

    private void OnDisable() { Everybody.Remove(this); _pose?.Undo(); _drop = _dropSpeed = 0f; }

    private void Update() => _pose.Undo();

    private void LateUpdate()
    {
        float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.0001f, 0.1f);
        Vector3 at = transform.position, step = at - _last;
        _last = at;
        if (step.sqrMagnitude > 9f) step = Vector3.zero;                       // put somewhere else, not walked
        _going = Vector3.Lerp(_going, step / dt, 1f - Mathf.Exp(-12f * dt));   // real seconds, so the duck is in time at 10x as well
        if (!_animator.isActiveAndEnabled) return;

        if (Time.unscaledTime >= _lookAt || step.sqrMagnitude > 0.04f)
        {
            _lookAt = Time.unscaledTime + 0.15f;
            _near = !Busy() && LowThings.Near(at, at + _going * JumpInMotion.DuckAhead);
            if (_near && _drop < 0.01f) _pose.MeasureIfChanged();
        }
        if (Time.timeScale <= 0f && _drop > 0.004f && step.sqrMagnitude < 1e-6f) { _pose.Bend(_drop); return; }      // paused halfway: nobody straightens up in a frozen picture
        float wanted = 0f;
        if (_near && _pose.Top > 0f && _pose.Upright)
            wanted = JumpInMotion.DuckDrop(DuckPose.Overhead(LowThings.Physics, at, _going, transform.forward, _pose.HeadAt, _pose.Top), _pose.Top);
        if (wanted <= 0f && _drop < 0.004f) { _drop = _dropSpeed = 0f; return; }
        _drop = Mathf.SmoothDamp(_drop, wanted, ref _dropSpeed, wanted > _drop ? 0.07f : 0.14f, Mathf.Infinity, dt);
        if (_drop > 0.004f && _pose.Top > 0f) _pose.Bend(_drop);
    }

    /// <summary>On a machine, on a chair or on the floor: somebody else decides how the body is held.</summary>
    private bool Busy()
    {
        if (_legs == null) return false;
        if (_legs.IsRiding) return true;
        if (_break == null) _break = _legs.GetComponent<BreakActivity>();
        return _break != null && (_break.IsSeated || _break.Lying || _break.AtDesk);
    }
}
