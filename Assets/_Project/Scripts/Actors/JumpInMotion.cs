using UnityEngine;

/// <summary>The numbers of the on-foot player's jump (tested), all in metres and real seconds.</summary>
public static class JumpInMotion
{
    public const float Gravity = 20f;
    /// <summary>Feet reach 1.6 m: enough for a dock edge, a pallet of product or a barrier.</summary>
    public const float JumpSpeed = 8f;
    /// <summary>A jump pressed this long after walking off an edge still counts.</summary>
    public const float LateJump = 0.12f;
    /// <summary>Off the ground longer than this without a jump = falling (steps down a stair are shorter).</summary>
    public const float FallAfter = 0.18f;

    public static float JumpHeight => JumpSpeed * JumpSpeed / (2f * Gravity);

    /// <summary>Pressed to the ground hard enough to stay on a stair going down at this speed.</summary>
    public static float Stick(float speed) => -Mathf.Max(2f, speed * 1.2f);

    /// <summary>Where in the jump clip the body is: 0 leaving the ground, 0.5 at the top, 1 about to land. A longer fall holds the last pose.</summary>
    public static float Phase(float vertical) => Mathf.Clamp01((JumpSpeed - vertical) / (2f * JumpSpeed));

    /// <summary>Hips above the floor when standing; the clips go higher than that in the air.</summary>
    public const float HipHeight = 0.99f;

    /// <summary>The part of each clip (0 to 1) between leaving the ground and touching it again; the crouch and the walk around it are not used.</summary>
    public static float ClipTime(float phase, bool running) => running ? Mathf.Lerp(0.04f, 0.64f, phase) : Mathf.Lerp(0.36f, 0.59f, phase);
}
