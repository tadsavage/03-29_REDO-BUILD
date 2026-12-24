using UnityEngine;

/// <summary>The maths of a placed object falling in: how high, how tilted and how squashed it is at any moment. No scene access.</summary>
public static class DropMotion
{
    public const float Height = 2.44f;      // 8 feet
    public const float FallTime = 0.36f;    // faster than real gravity would be: it is thrown down, not lowered
    public const float Gravity = 2f * Height / (FallTime * FallTime);
    const float SquashTime = 0.13f;

    /// <summary>How high each little bounce goes, for something of this weight.</summary>
    public static float BounceHeight(DropWeight w, int bounce)
    {
        float first = w == DropWeight.Heavy ? 0.17f : w == DropWeight.Metal ? 0.24f : 0.32f;
        return bounce == 0 ? first : bounce == 1 ? first * 0.26f : bounce == 2 ? first * 0.05f : 0f;
    }

    static float AirTime(float height) => 2f * Mathf.Sqrt(2f * height / Gravity);

    /// <summary>When it touches the ground for the nth time (0 = the slam).</summary>
    public static float TouchTime(DropWeight w, int touch)
    {
        float t = FallTime;
        for (int i = 0; i < touch; i++) t += AirTime(BounceHeight(w, i));
        return t;
    }

    public static float Duration(DropWeight w) => TouchTime(w, 3);

    /// <summary>Touches so far at time t: 0 while falling, 1 after the slam, up to 4 when it has settled.</summary>
    public static int Touches(DropWeight w, float t)
    {
        int n = 0;
        while (n < 4 && t >= TouchTime(w, n)) n++;
        return n;
    }

    /// <summary>Height above where it ends up. Exactly 0 at every touch and after the last one.</summary>
    public static float Lift(DropWeight w, float t)
    {
        if (t <= 0f) return Height;
        int n = Touches(w, t);
        if (n == 0) return Mathf.Max(0f, Height - 0.5f * Gravity * t * t);
        if (n > 3) return 0f;
        float h = BounceHeight(w, n - 1), s = t - TouchTime(w, n - 1), air = AirTime(h);
        return Mathf.Max(0f, 0.5f * Gravity * s * (air - s));
    }

    /// <summary>-1 to 1. Flat at every touch, so no corner ever goes through the floor on landing.</summary>
    public static float Tilt(DropWeight w, float t)
    {
        int n = Touches(w, t);
        if (n == 0) { float x = Mathf.Clamp01(t / FallTime); return 1f - x * x; }
        if (n > 3) return 0f;
        float a = TouchTime(w, n - 1), b = TouchTime(w, n);
        float size = n == 1 ? 0.55f : n == 2 ? 0.2f : 0.05f;
        return (n % 2 == 1 ? -size : size) * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(a, b, t));
    }

    /// <summary>1 = its own height. Dips for a moment at the slam and is back to exactly 1 at the end.</summary>
    public static float Squash(DropWeight w, float t)
    {
        float s = t - FallTime;
        if (s <= 0f || s >= SquashTime) return 1f;
        float depth = w == DropWeight.Heavy ? 0.05f : 0.08f;
        return 1f - depth * Mathf.Sin(Mathf.PI * Mathf.Sqrt(s / SquashTime));
    }

    /// <summary>A dragged-out row lands as a wave that starts where the drag started. Long rows go faster, so the wait never passes maxWait.</summary>
    public static float WaveDelay(float distance, float farthest, float perCell = 0.05f, float maxWait = 0.7f)
        => farthest <= 0f ? 0f : distance * Mathf.Min(perCell, maxWait / farthest);
}

public enum DropWeight { Light, Metal, Heavy }
