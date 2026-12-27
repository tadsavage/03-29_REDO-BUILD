/// <summary>Where somebody without work spends the time.</summary>
public enum HangoutSpot { None, BreakRoom, Outside, Chat, Bathroom, Wall }

/// <summary>What people do when there is no work (2026-12-27): the numbers and the choice, without Unity, so it can be tested.
/// It is not a break: no rest, no morale, no risk change (Mr Savage's design <c>2026-12-27-idle-hangouts-design.md</c>).</summary>
public static class HangoutRules
{
    public const int StandMinutes = 3;                    // game minutes without work before they wander off
    public const int StayMin = 12, StayMax = 30;          // game minutes at one spot, then somewhere else
    public const int WalkGiveUpMinutes = 40;
    public const float MaxWalk = 60f;                     // metres on foot: a job must not have to wait for somebody at the far end of the yard

    public const float DoorGap = 3f;                      // metres: nobody hangs around in a doorway

    /// <summary>How much somebody likes a spot. Smokers go outside; a wall is only for when there is nowhere else.</summary>
    public static float Weight(HangoutSpot s, bool smoker, HangoutSpot last)
    {
        float w = s switch
        {
            HangoutSpot.BreakRoom => smoker ? 3f : 5f,
            HangoutSpot.Outside => smoker ? 6f : 2f,
            HangoutSpot.Chat => smoker ? 1f : 3f,
            HangoutSpot.Bathroom => 1f,
            _ => 0f,
        };
        return s == last ? w * 0.1f : w;
    }

    /// <summary>Picks one of the spots in <paramref name="open"/>; <paramref name="roll"/> is 0 to 1.</summary>
    public static HangoutSpot Pick(System.Collections.Generic.IReadOnlyList<HangoutSpot> open, bool smoker, HangoutSpot last, float roll)
    {
        float sum = 0f;
        foreach (var s in open) sum += Weight(s, smoker, last);
        if (sum <= 0f) return open.Count > 0 ? open[0] : HangoutSpot.None;
        float at = roll * sum;
        var pick = HangoutSpot.None;
        foreach (var s in open)
        {
            float w = Weight(s, smoker, last);
            if (w <= 0f) continue;
            pick = s;
            if ((at -= w) < 0f) break;
        }
        return pick;
    }

    /// <summary>Only outside or in the break room: nobody lights up in the bathroom or between the stock.</summary>
    public static bool MaySmoke(HangoutSpot s) => s == HangoutSpot.Outside || s == HangoutSpot.BreakRoom;
}
