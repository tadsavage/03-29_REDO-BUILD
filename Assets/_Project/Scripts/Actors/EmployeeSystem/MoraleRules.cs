using System;
using UnityEngine;

/// <summary>The five things a person feels about the job. Order is saved nowhere, but the survey will ask them in this order.</summary>
public enum Feeling { Safe, Paid, Schedule, Appreciated, Fun }

/// <summary>What one person feels, 0-100 each (2026-12-23). Saved on <see cref="EmployeeRecord.feelings"/>. Paid is not stored:
/// it is read from the wage every time, so a raise or a new skill level shows at once.</summary>
[Serializable]
public class FeelingState
{
    public bool ready;              // false = older save or new hire: filled in from their morale the first time it is read
    public float safe, schedule, appreciated, fun;
    public int daysSinceAccident;   // days since the last accident they heard about
}

/// <summary>One day in someone's life, as the feelings see it.</summary>
public struct FeelingDay
{
    public bool worked, scheduled, breakRoom, twoDaysOffTogether, homebody;
    public int shiftsPerWeek, startSpreadMinutes;
    public float weeklyHours, overtimeHours, offPreference;   // offPreference: 0 suits them, 1 wrong half of the clock, 2 = Creature of Habit
    public float habitFactor;                                 // 0 Flexible, 1, 2 Creature of Habit
    public int overtimeAttitude;                              // +1 loves it, -1 hates it
    public float risk;                                        // their accident risk at the end of the day
}

/// <summary>
/// The numbers behind the five feelings (design: docs/superpowers/specs/2026-12-23-morale-survey-design.md). Pure maths, no scene:
/// tested and simulated by MoraleRulesTests. Morale drifts toward the average of the five instead of toward 50, so how the
/// player treats people decides where they settle.
/// </summary>
public static class MoraleRules
{
    public const float SafeBase = 50f, SafeStreakBonus = 10f, HighRisk = 70f, HighRiskHit = 15f, MissedBreakHit = 3f;
    public const int SafeStreakDays = 10;
    public const float PaidAtMarket = 45f, PaidPerWhole = 250f;   // 10% over the going rate = +25
    public const float ScheduleBase = 40f, UnscheduledTarget = 20f;
    public const float AppreciatedFloor = 20f, AppreciatedFade = 3f;
    public const float FunBase = 25f, BreakRoomFun = 10f;
    public const float PullPerDay = 0.15f;       // each night a feeling closes this share of the gap to where it belongs
    public const float OvertimeHitPerHour = 2.5f;
    public const float OutlookShift = 5f, MoodWeight = 0.1f;

    /// <summary>The hourly rate the market pays this level (1-20) in a job paying min..max. A veteran is worth more than max.</summary>
    public static float GoingRate(float min, float max, int skillLevel) =>
        Mathf.LerpUnclamped(min, max, GrowthRules.WageShare(skillLevel));

    public static float Paid(float wage, float goingRate)
    {
        if (wage <= 0f || goingRate <= 0f) return PaidAtMarket;
        return Mathf.Clamp(PaidAtMarket + PaidPerWhole * (wage / goingRate - 1f), 0f, 100f);
    }

    /// <summary>How a week like this feels in the long run.</summary>
    public static float ScheduleTarget(FeelingDay d)
    {
        if (!d.scheduled) return UnscheduledTarget;   // on the floor around the clock
        float t = ScheduleBase;
        if (d.offPreference > 0f) t -= 12f * d.offPreference; else t += 5f;
        if (d.twoDaysOffTogether) t += 10f;
        if (d.shiftsPerWeek >= 7) t -= 25f; else if (d.shiftsPerWeek == 6) t -= 12f;
        if (d.startSpreadMinutes > 120) t -= 10f * d.habitFactor;
        if (d.weeklyHours < 40f && !d.homebody) t -= 10f;
        return Mathf.Clamp(t, 0f, 100f);
    }

    public static float SafeTarget(FeelingDay d, int daysSinceAccident) =>
        SafeBase + (daysSinceAccident >= SafeStreakDays ? SafeStreakBonus : 0f) - (d.risk >= HighRisk ? HighRiskHit : 0f);

    /// <summary>Midnight: every feeling moves toward where the way they are treated puts it.</summary>
    public static void EndOfDay(FeelingState f, FeelingDay d)
    {
        f.daysSinceAccident++;
        f.safe = Pull(f.safe, SafeTarget(d, f.daysSinceAccident));
        f.schedule = Pull(f.schedule, ScheduleTarget(d));
        if (d.overtimeHours > 0f)
        {
            float h = d.overtimeHours;
            if (d.overtimeAttitude > 0) h = Mathf.Max(0f, h - 4f);   // Loves Overtime: the first 4 h are free
            f.schedule -= h * OvertimeHitPerHour * (d.overtimeAttitude < 0 ? 2f : 1f);
        }
        f.appreciated = Mathf.MoveTowards(f.appreciated, AppreciatedFloor, AppreciatedFade);
        f.fun = Pull(f.fun, FunBase + (d.breakRoom ? BreakRoomFun : 0f));
        Clamp(f);
    }

    private static float Pull(float now, float target) => Mathf.Lerp(now, target, PullPerDay);

    /// <summary>A knock or a lift. Lifts shrink as the feeling nears 100, so ten good orders are not ten times one.</summary>
    public static void Add(FeelingState f, Feeling which, float amount)
    {
        float now = Get(f, which, 0f);
        if (amount > 0f) amount *= Mathf.Clamp01((100f - now) / 60f);
        now = Mathf.Clamp(now + amount, 0f, 100f);
        switch (which)
        {
            case Feeling.Safe: f.safe = now; break;
            case Feeling.Schedule: f.schedule = now; break;
            case Feeling.Appreciated: f.appreciated = now; break;
            case Feeling.Fun: f.fun = now; break;
        }
    }

    public static float Get(FeelingState f, Feeling which, float paid) => which switch
    {
        Feeling.Safe => f.safe,
        Feeling.Paid => paid,
        Feeling.Schedule => f.schedule,
        Feeling.Appreciated => f.appreciated,
        _ => f.fun,
    };

    /// <summary>First read: start the four stored feelings so that the five average out at the morale they already have.</summary>
    public static void Fill(FeelingState f, float morale, float paid)
    {
        float each = Mathf.Clamp((Mathf.Clamp(morale, 0f, 100f) * 5f - paid) / 4f, 0f, 100f);
        f.safe = f.schedule = f.appreciated = f.fun = each;
        f.ready = true;
    }

    public static float Average(FeelingState f, float paid) => (f.safe + paid + f.schedule + f.appreciated + f.fun) / 5f;

    /// <summary>Where morale settles. outlook: +1 Upbeat, -1 Grumpy. mood: the slow meter, -100..100.</summary>
    public static float Target(FeelingState f, float paid, int outlook, float mood) =>
        Mathf.Clamp(Average(f, paid) + outlook * OutlookShift + mood * MoodWeight, 0f, 100f);

    private static void Clamp(FeelingState f)
    {
        f.safe = Mathf.Clamp(f.safe, 0f, 100f);
        f.schedule = Mathf.Clamp(f.schedule, 0f, 100f);
        f.appreciated = Mathf.Clamp(f.appreciated, 0f, 100f);
        f.fun = Mathf.Clamp(f.fun, 0f, 100f);
    }
}
