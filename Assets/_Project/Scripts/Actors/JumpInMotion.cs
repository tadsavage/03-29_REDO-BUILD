using UnityEngine;

/// <summary>The numbers of the on-foot player's jump (tested), all in metres and real seconds.</summary>
public static class JumpInMotion
{
    public const float Gravity = 20f;
    /// <summary>The boss walks; Shift makes it a run. The clips in JumpInPlayer.controller are set to the same two speeds.</summary>
    public const float WalkSpeed = 2.5f, RunSpeed = 5f;
    /// <summary>Feet reach 1.6 m: enough for a dock edge, a pallet of product or a barrier.</summary>
    public const float JumpSpeed = 8f;
    /// <summary>Off the ground longer than this without a jump = falling (steps down a stair are shorter).</summary>
    public const float FallAfter = 0.18f;

    public static float JumpHeight => JumpSpeed * JumpSpeed / (2f * Gravity);

    /// <summary>How the drawn body is turned from the way the character faces, for a speed of its own (x = right, z = ahead): sideways steps are
    /// taken turned to the side, backward ones (backwards = true, the clip runs the other way) facing ahead.</summary>
    public static float BodyTurn(float x, float z, out bool backwards)
    {
        backwards = z < -0.01f;
        return Mathf.Atan2(backwards ? -x : x, Mathf.Abs(z)) * Mathf.Rad2Deg;
    }

    /// <summary>Where in the jump clip the body is: 0 leaving the ground, 0.5 at the top, 1 about to land. A longer fall holds the last pose.</summary>
    public static float Phase(float vertical) => Mathf.Clamp01((JumpSpeed - vertical) / (2f * JumpSpeed));

    /// <summary>Hips above the floor when standing; the clips go higher than that in the air.</summary>
    public const float HipHeight = 0.99f;

    /// <summary>The part of each clip (0 to 1) between leaving the ground and touching it again (matched to Mixamo Male_Regular_Body@Jump and Running Jump RootT.y curves).</summary>
    public static float ClipTime(float phase, bool running) => running ? Mathf.Lerp(0.02f, 0.78f, phase) : Mathf.Lerp(0.02f, 0.72f, phase);

    // -- Ducking under a rack --

    /// <summary>Six inches: less room than this over the head (or hat) and the player ducks.</summary>
    public const float DuckRoom = 0.1524f;
    /// <summary>What a ducked head keeps free above it.</summary>
    public const float DuckClear = 0.08f;
    /// <summary>A duck is never less than this: a back bent well forward and soft knees, as in Mr Savage's picture.</summary>
    public const float DuckLeast = 0.22f;
    /// <summary>And never more: a crouch, not a crawl.</summary>
    public const float DuckMost = 0.6f;
    /// <summary>Looked for overhead from this high: over a pallet, under a beam.</summary>
    public const float DuckFrom = 1.2f;
    /// <summary>The duck starts this long before the beam is reached, so a runner is down in time.</summary>
    public const float DuckAhead = 0.3f;

    /// <summary>How far the head has to come down. Both from the floor: the lowest thing overhead, and the top of the head or hat standing up.</summary>
    public static float DuckDrop(float overhead, float top) =>
        overhead - top >= DuckRoom ? 0f : Mathf.Clamp(top + DuckClear - overhead, DuckLeast, DuckMost);

    /// <summary>The part of a duck the knees do; the back and neck do the rest.</summary>
    public static float DuckKnees(float drop) => Mathf.Min(drop * 0.35f, 0.22f);

    /// <summary>What bumps into things: never over 1.8 m, so a tall boss still fits through every door, and shorter while ducking.</summary>
    public static float WalkerHeight(float top, float drop) => Mathf.Max(1.1f, Mathf.Min(1.8f, top) - drop);
}
