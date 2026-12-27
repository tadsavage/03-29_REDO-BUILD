using System;

/// <summary>
/// The numbers behind the end-of-shift call (Mr Savage, 2026-12-27), with no scene in them: when a supervisor comes to the player because the last people who can load go home
/// with trailers unfinished, and when the dock counts as closed for the night. Minutes are absolute game minutes. The game side is <see cref="ShiftCallService"/>.
/// </summary>
public static class ShiftCallRules
{
    public const int AskMinutes = 60;        // this long before the crew goes home the supervisor may speak up
    public const int LastCallMinutes = 15;   // ... and now they do for anything unfinished, however quick it looks
    public const int MinGapMinutes = 120;    // a shorter hole in the schedule is not "the night"
    public const int CloseAfterMinutes = 60; // nobody to load for this long = closed (the last ones finish the job in hand first)
    public const int SameGapMinutes = 30;    // asked about this moment already
    private const int Step = 5;

    /// <summary>The minute from which nobody is there, looking <paramref name="horizon"/> minutes ahead. -1 = somebody is there all that time, or nobody is there now.</summary>
    public static long EndOfCover(Func<long, bool> covered, long now, int horizon)
    {
        if (!covered(now)) return -1;
        for (long m = (now / Step + 1) * Step; m <= now + horizon; m += Step) if (!covered(m)) return m;
        return -1;
    }

    /// <summary>The first minute somebody is there again (3 days ahead at most, then that).</summary>
    public static long BackAt(Func<long, bool> covered, long from)
    {
        long m = from;
        for (; m < from + 3 * 1440; m += Step) if (covered(m)) break;
        return m;
    }

    /// <summary>Should somebody speak up now? <paramref name="finish"/> = when the work would be done if everybody stayed.</summary>
    public static bool ShouldAsk(long now, long gap, long finish) =>
        gap > now && gap - now <= AskMinutes && (finish > gap || gap - now <= LastCallMinutes);

    /// <summary>The shortest overtime on offer that gets the work done, else the longest.</summary>
    public static int HoursFor(long gap, long finish, int[] choices)
    {
        foreach (int h in choices) if (gap + h * 60 >= finish) return h;
        return choices[choices.Length - 1];
    }

    /// <summary>Closed for the night: nobody who can load for the last hour, and nobody for the next two.</summary>
    public static bool Closed(Func<long, bool> covered, long now)
    {
        for (long m = now - CloseAfterMinutes; m <= now + MinGapMinutes; m += Step) if (covered(m)) return false;
        return true;
    }
}
