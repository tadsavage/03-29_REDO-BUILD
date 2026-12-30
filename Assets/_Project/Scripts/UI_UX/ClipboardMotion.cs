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

    // Several at once (Mr Savage, 2026-12-29): side by side, the new one wedging itself into the middle.
    public const int Most = 5;
    public const float SlideSmooth = 0.16f;  // seconds, how lazily they make room
    const float Apart = 0.98f;               // of a board's width between two nails (the picture has bare edges)
    const float TrailPerPixel = 0.006f;      // degrees per pixel a second
    const float MostTrail = 6f;

    /// <summary>Where a new one goes in the row (0 = far left) when `hanging` are up: the middle, so the others are pushed apart,
    /// one side and then the other.</summary>
    public static int Wedge(int hanging) => hanging / 2;

    /// <summary>Panel pixels from the middle of the screen to nail `index` of `count`. A narrow screen makes them overlap rather
    /// than leave it.</summary>
    public static float Place(int index, int count, float board, float screen)
    {
        if (count < 2) return 0f;
        float apart = Mathf.Min(board * Apart, Mathf.Max(0f, screen - board) / (count - 1));
        return (index - (count - 1) * 0.5f) * apart;
    }

    /// <summary>Degrees the foot drags behind while the nail slides, `speed` pixels a second (right = positive).</summary>
    public static float Trail(float speed) => Mathf.Clamp(speed * TrailPerPixel, -MostTrail, MostTrail);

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

    // Clicked: it comes off the nail like a grape off the stalk, a little hop and then straight down.
    const float PluckUp = 260f;              // pixels a second
    const float PluckGravity = 3200f;
    const float PluckSpin = 95f;             // degrees a second
    const float PluckDrift = 70f;            // pixels a second, to the side

    /// <summary>Panel pixels below where it was, t seconds after it was clicked off the nail.</summary>
    public static float Pluck(float t) => t <= 0f ? 0f : -PluckUp * t + 0.5f * PluckGravity * t * t;

    public static float PluckTilt(float t, float side) => side * PluckSpin * Mathf.Max(0f, t);
    public static float PluckSlide(float t, float side) => side * PluckDrift * Mathf.Max(0f, t);

    /// <summary>A loose sheet of paper, t seconds after it came free: where it is (panel pixels from where it started, y down) and
    /// how it is turned (degrees). side = -1 or 1, the way the draught takes it; seed 0..1 makes each sheet its own.</summary>
    public static void Flutter(float t, float side, float seed, out Vector2 at, out float roll, out float pitch, out float yaw)
    {
        t = Mathf.Max(0f, t);
        float up = Mathf.Lerp(220f, 420f, seed), sink = Mathf.Lerp(300f, 230f, seed), wind = Mathf.Lerp(55f, 150f, seed);
        float w = Mathf.Lerp(4.2f, 5.6f, seed), phase = seed * 6.28f, ease = Mathf.Min(1f, t * 2f);
        const float k = 2.6f;                   // how fast the air stops the upward kick
        float x = side * (110f * (1f - Mathf.Exp(-3f * t)) + wind * t) + 55f * ease * Mathf.Sin(w * t + phase);
        float y = sink * t - (sink + up) * (1f - Mathf.Exp(-k * t)) / k + 16f * ease * Mathf.Sin(2f * w * t + phase);
        at = new Vector2(x, y);
        roll = ease * 30f * Mathf.Sin(w * t + phase) + side * 18f * t;
        pitch = ease * 62f * Mathf.Sin(w * 1.3f * t + phase * 2f);
        yaw = ease * 38f * Mathf.Sin(w * 0.8f * t + phase * 3f);
    }

    /// <summary>Panel pixels below where it hangs while it is pulled away again.</summary>
    public static float Leave(float s, float height) { float x = Mathf.Clamp01(s / LeaveTime); return -height * x * x; }
}
