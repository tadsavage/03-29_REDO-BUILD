using UnityEngine;

/// <summary>The numbers of the on-foot player's jump (tested), all in metres and real seconds.</summary>
public static class JumpInMotion
{
    /// <summary>Standing/walking jump: 2.0 m height, ~0.69 s airtime (another 25% quicker than 0.92 s).</summary>
    public const float Gravity = 33.6f;
    public const float JumpSpeed = 11.59f;
    public const float StandJumpHeight = 2.0f;
    public const float StandGravity = 33.6f;
    public const float StandJumpSpeed = 11.59f;

    /// <summary>Running jump: ~35% shorter airtime (~0.52 s) and snappy 0.80 m stride so feet stay under the body.</summary>
    public const float RunJumpHeight = 0.80f;
    public const float RunGravity = 24f;
    public const float RunJumpSpeed = 6.20f;

    /// <summary>The boss walks; Shift makes it a run. The clips in JumpInPlayer.controller are set to the same two speeds.</summary>
    public const float WalkSpeed = 2.5f, RunSpeed = 5f;
    /// <summary>Off the ground longer than this without a jump = falling (steps down a stair are shorter).</summary>
    public const float FallAfter = 0.18f;

    public static float JumpHeight => StandJumpHeight;

    /// <summary>How the drawn body is turned from the way the character faces, for a speed of its own (x = right, z = ahead): sideways steps are
    /// taken turned to the side, backward ones (backwards = true, the clip runs the other way) facing ahead.</summary>
    public static float BodyTurn(float x, float z, out bool backwards)
    {
        backwards = z < -0.01f;
        return Mathf.Atan2(backwards ? -x : x, Mathf.Abs(z)) * Mathf.Rad2Deg;
    }

    /// <summary>Where in the jump clip the body is: 0 leaving the ground, 0.5 at the top, 1 about to land. A longer fall holds the last pose.</summary>
    public static float Phase(float vertical, bool running = false)
    {
        float v = running ? RunJumpSpeed : StandJumpSpeed;
        return Mathf.Clamp01((v - vertical) / (2f * v));
    }

    /// <summary>Hips above the floor when standing; the clips go higher than that in the air.</summary>
    public const float HipHeight = 0.99f;

    /// <summary>The part of each clip (0 to 1) between leaving the ground and touching it again (matched to JumpNEW and Running JumpNEW RootT.y curves).</summary>
    public static float ClipTime(float phase, bool running) => running ? Mathf.Lerp(0.02f, 0.84f, phase) : Mathf.Lerp(0.24f, 0.56f, phase);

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
