using UnityEngine;

/// <summary>
/// How the toast's clipboard moves (Mr Savage, 2026-12-28): it drops in from the top, the nail catches it with a jerk, it swings
/// left and right like a picture hung up too quickly, and hangs still. Only arithmetic, in real seconds; tested.
/// </summary>
public static class ClipboardMotion
{
    public const float DropTime = 0.34f;     // falling, until the nail catches it
    public const float SwingTime = 2.8f;     // from the catch until it hangs dead still
    public const float LeaveTime = 0.24f;    // yanked back up

    const float FallTilt = 5f;               // degrees, straightens out on the way down
    const float SwingDegrees = 11f;
    const float SwingPeriod = 0.95f;
    const float SwingDecay = 1.15f;
    const float FallTurn = -9f;              // about its upright axis: only enough to give it some body
    const float TurnDegrees = 20f;
    const float TurnPeriod = 1.35f;          // slower than the swing, so the two never move in step
    const float TurnDecay = 1.1f;
    const float JerkPixels = 26f;
    const float JerkPeriod = 0.2f;
    const float JerkDecay = 9f;

    /// <summary>Panel pixels BELOW where it hangs (negative = still above), t seconds after it was let go from `height` above.</summary>
    public static float Drop(float t, float height)
    {
        if (t <= 0f) return -height;
        if (t < DropTime) { float x = t / DropTime; return -height * (1f - x * x); }
        return Jerk(t - DropTime);
    }

    /// <summary>The string going tight: a quick dip below the nail that dies out at once.</summary>
    public static float Jerk(float s) =>
        s <= 0f || s >= SwingTime ? 0f : JerkPixels * Mathf.Sin(2f * Mathf.PI * s / JerkPeriod) * Mathf.Exp(-JerkDecay * s);

    /// <summary>Degrees it hangs crooked, t seconds after it was let go.</summary>
    public static float Tilt(float t)
    {
        if (t < DropTime) { float x = Mathf.Clamp01(t / DropTime); return FallTilt * (1f - x * x); }
        return Swing(t - DropTime);
    }

    /// <summary>Degrees, s seconds after the catch. Starts straight, exactly 0 again from SwingTime on.</summary>
    public static float Swing(float s)
    {
        if (s <= 0f || s >= SwingTime) return 0f;
        return -SwingDegrees * Mathf.Sin(2f * Mathf.PI * s / SwingPeriod) * Mathf.Exp(-SwingDecay * s) * Rest(s);
    }

    /// <summary>Degrees it is turned about its upright axis, t seconds after it was let go. Above 0 = its right side is further away.</summary>
    public static float Turn(float t)
    {
        if (t < DropTime) { float x = Mathf.Clamp01(t / DropTime); return FallTurn * (1f - x * x); }
        float s = t - DropTime;
        return s >= SwingTime ? 0f : TurnDegrees * Mathf.Sin(2f * Mathf.PI * s / TurnPeriod) * Mathf.Exp(-TurnDecay * s) * Rest(s);
    }

    // The last bit is eased out, so it never stops with a snap.
    static float Rest(float s) { float r = Mathf.InverseLerp(SwingTime, SwingTime * 0.6f, s); return r * r * (3f - 2f * r); }

    /// <summary>Degrees the writing runs, by how many letters there are; below 0 = uphill to the right. A few words get dashed off
    /// on a slant, like a right-handed person does; a long note has to be nearly level to fit.</summary>
    public static float WritingAngle(int letters) => letters <= 32 ? -11f : letters <= 70 ? -7f : -2f;

    /// <summary>Panel pixels below where it hangs while it is pulled away again.</summary>
    public static float Leave(float s, float height) { float x = Mathf.Clamp01(s / LeaveTime); return -height * x * x; }
}
