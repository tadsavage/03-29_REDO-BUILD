using System;

public enum Treat { Donuts, Pizza, FamilyDay }

/// <summary>When each treat was last bought. Saved in SaveData.treats. Days start at 1, so 0 = never.</summary>
[Serializable]
public class TreatLog
{
    public int[] lastDay = new int[3];
    public int[] repeats = new int[3];   // how many came too soon after the one before
}

/// <summary>What treats cost and do (step 3 of docs/superpowers/specs/2026-12-23-morale-survey-design.md). Pure: tested and simulated by
/// TreatRulesTests. The game side is <see cref="TreatService"/>.</summary>
public static class TreatRules
{
    public const int FreshAfterDays = 3;
    public const float UnderpaidBelow = 30f, UnderpaidShare = 0.5f;

    public static int Cost(Treat t) => t switch { Treat.Donuts => 60, Treat.Pizza => 250, _ => 2000 };

    /// <summary>The full lift. morale = the jolt you see over their heads, mood = the slow meter.</summary>
    public static (float appreciated, float fun, float morale, float mood) Lift(Treat t) => t switch
    {
        Treat.Donuts => (5f, 0f, 1f, 0f),
        Treat.Pizza => (8f, 10f, 2f, 3f),
        _ => (15f, 20f, 5f, 10f),
    };

    /// <summary>How many times in a row this would come too soon: 0 = it feels special.</summary>
    public static int RepeatNow(TreatLog log, Treat t, int day)
    {
        int last = log.lastDay[(int)t];
        return last == 0 || day - last >= FreshAfterDays ? 0 : log.repeats[(int)t] + 1;
    }

    public static float Share(int repeat) => repeat <= 0 ? 1f : repeat == 1 ? 0.5f : repeat == 2 ? 0.1f : 0.02f;

    /// <summary>Pizza does not pay the rent: someone badly paid gets half out of it.</summary>
    public static float Share(Treat t, int repeat, float paid) =>
        Share(repeat) * (t == Treat.Pizza && paid < UnderpaidBelow ? UnderpaidShare : 1f);

    public static void Bought(TreatLog log, Treat t, int day)
    {
        log.repeats[(int)t] = RepeatNow(log, t, day);
        log.lastDay[(int)t] = day;
    }
}
