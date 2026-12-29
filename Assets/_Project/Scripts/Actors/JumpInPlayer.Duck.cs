using UnityEngine;

/// <summary>The on-foot player ducks under low things (2026-12-28): the first beam of an empty rack is about 1.83 m up, less than a tall boss
/// or a hard hat. The pose is <see cref="DuckPose"/>, the same as everybody else's; numbers: <see cref="JumpInMotion"/>.</summary>
public sealed partial class JumpInPlayer
{
    private DuckPose _duck;
    private float _drop, _dropSpeed;

    private void MeasureHead()
    {
        _drop = _dropSpeed = 0f;
        _duck = _visual != null ? new DuckPose(_animator, _visual.transform) : null;
        _duck?.Measure();
    }

    /// <summary>After the animation, every frame: how low it is here and just ahead, and the body bent to fit under it.</summary>
    private void Duck()
    {
        if (_duck == null || _duck.Top <= 0f || _visual == null || !_visual.activeInHierarchy || _animator == null || !_animator.isActiveAndEnabled) return;
        float top = _duck.Top;
        float wanted = JumpInMotion.DuckDrop(DuckPose.Overhead(_solids.Physics3D, _body.transform.position, _motor.Velocity, _visual.transform.forward, _duck.HeadAt, top), top);
        _drop = Mathf.SmoothDamp(_drop, wanted, ref _dropSpeed, wanted > _drop ? 0.07f : 0.14f, Mathf.Infinity, Mathf.Clamp(Time.unscaledDeltaTime, 0.0001f, 0.1f));
        if (_view != null) _view.PivotDrop = _drop;
        // The walker is as tall as the figure and ducks along, or it would stop at the beam the head has just gone under.
        float height = JumpInMotion.WalkerHeight(top, _drop);
        if (Mathf.Abs(_controller.height - height) > 0.002f)
        {
            _controller.height = height;
            _controller.center = Vector3.up * (height * 0.5f);
        }
        if (_drop > 0.004f) _duck.Bend(_drop);
    }
}
