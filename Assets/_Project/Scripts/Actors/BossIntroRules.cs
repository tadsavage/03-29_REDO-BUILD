using UnityEngine;

/// <summary>Every number and line of the boss's vest scene (the first Jump In of a game, 2026-12-26).</summary>
public static class BossIntroRules
{
    public enum Part { Sweep, Vest, Line, Swing, Done }

    public const float SweepSeconds = 1.5f, VestSeconds = 2.3f, LineSeconds = 1.0f, SwingSeconds = 1.2f;
    public const float Total = SweepSeconds + VestSeconds + LineSeconds + SwingSeconds;

    // the vest, in seconds from the start of its part (2x speed)
    public const float ShowUntil = 0.6f, OverUntil = 1.0f, RightArmAt = 1.18f, RightArmMid = 1.35f, LeftArmAt = 1.55f, TugFrom = 1.75f;

    public const float Distance = 3.5f;       // metres, in front and behind
    public const float FrontPitch = 17f;      // degrees down: "a little above him"
    public const float BackPitch = 15f;
    public const float FrontPivot = 1.25f;    // looks at the chest while the vest goes on
    public const float BackPivot = 1.6f;      // the player's eye height, where the on-foot camera turns

    public static Part At(float t, out float into)
    {
        into = Mathf.Max(0f, t);
        if (into < SweepSeconds) return Part.Sweep;
        into -= SweepSeconds;
        if (into < VestSeconds) return Part.Vest;
        into -= VestSeconds;
        if (into < LineSeconds) return Part.Line;
        into -= LineSeconds;
        if (into < SwingSeconds) return Part.Swing;
        into = 0f;
        return Part.Done;
    }

    public static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    public const int Lines = 3;

    public static string Line(int pick, string playerName)
    {
        string name = string.IsNullOrWhiteSpace(playerName) ? "Tug Dudley" : playerName.Trim();
        switch (((pick % Lines) + Lines) % Lines)
        {
            case 0: return "OK, let's show them how it's done!";
            case 1: return "There's a reason we're called bosses... and here it comes!";
            default: return $"If you want something done... call {name}!";
        }
    }

    /// <summary>The camera going round the boss, 0 = in front of them, 1 = behind them (where the player takes over).</summary>
    public static void Orbit(float swing, float bossYaw, out float yaw, out float pitch, out float pivot)
    {
        float s = Ease(swing);
        yaw = bossYaw + 180f * (1f - s);
        pitch = Mathf.Lerp(FrontPitch, BackPitch, s);
        pivot = Mathf.Lerp(FrontPivot, BackPivot, s);
    }
}
