using System;
using System.Collections.Generic;
using GameCore.Labor;
using UnityEngine;

/// <summary>Points in one skill. The id is saved: never rename one.</summary>
[Serializable] public class SkillRank { public string id; public int n; }

/// <summary>What somebody learned here (docs/superpowers/specs/2026-12-25-employee-skills-design.md). The level itself is <see cref="EmployeeRecord.skillLevel"/>, 1 to 20.</summary>
[Serializable]
public class EmployeeGrowth
{
    public bool started;       // false = a record from before levels meant anything
    public int xp;             // toward the next level
    public float rest;         // the part of a point not counted yet
    public List<SkillRank> skills = new();
    public int favorDay;       // the last day a driver did them a favour ("The Driver Likes Them")
    public int spins;          // on the bonus wheel, not used yet (TraitWheel)
    public int lifeDay;        // the last day life gave them a trait (TraitLife)
    public int overtimeShifts, rotDays, rotDay;   // on the way to one
    public int donutDay, lunchDay;                // Snack Smuggler, Snack Thief
    public float coldMinutes;  // today in rooms below 36 F
}

/// <summary>Every number of levels and experience, without any scene.</summary>
public static class GrowthRules
{
    public const int Top = 20, RetrainCost = 1000;
    public const float Repair = 8f, Checkup = 4f, MessCleaned = 4f, CoolingVisit = 10f, TruckChecked = 3f, PurchaseOrder = 3f, HrMeeting = 6f, SupervisorTalk = 3f, PalletOffTrailer = 1f, PerHour = 2f, Coached = 2f;

    /// <summary>Experience from this level to the next one, 0 at the top.</summary>
    public static int Need(int level) => level >= Top ? 0 : 10 + 10 * Mathf.Max(1, level);

    /// <summary>Adds experience, returns how many levels that was.</summary>
    public static int Add(EmployeeGrowth g, ref int level, int xp)
    {
        level = Mathf.Clamp(level, 1, Top);
        int from = level;
        g.xp += Mathf.Max(0, xp);
        while (level < Top && g.xp >= Need(level)) { g.xp -= Need(level); level++; }
        if (level >= Top) g.xp = 0;
        return level - from;
    }

    /// <summary>Straight lines between the values at level 1, 5, 10 and 20.</summary>
    public static float Curve(int level, float l1, float l5, float l10, float l20)
    {
        level = Mathf.Clamp(level, 1, Top);
        return level <= 5 ? Mathf.LerpUnclamped(l1, l5, (level - 1) / 4f) : level <= 10 ? Mathf.LerpUnclamped(l5, l10, (level - 5) / 5f) : Mathf.LerpUnclamped(l10, l20, (level - 10) / 10f);
    }

    /// <summary>Picking, receiving, working the forks, repairs. Not driving, not walking.</summary>
    public static float HandPace(int level) => Curve(level, 0.85f, 1f, 1.08f, 1.15f);
    public static float Mistakes(int level) => Curve(level, 1.6f, 1f, 0.7f, 0.4f);
    public static float Risk(int level) => Curve(level, 1.3f, 1f, 0.85f, 0.7f);
    /// <summary>The fair wage as a share of the job's range: a veteran is worth more than its top.</summary>
    public static float WageShare(int level) => Curve(level, 0f, 0.375f, 0.75f, 1.25f);

    /// <summary>The old 0-100 number, for sorting and for what still reads it.</summary>
    public static float SkillNumber(int level, int xp)
    {
        level = Mathf.Clamp(level, 1, Top);
        return Mathf.Clamp((level - 1 + (level < Top ? (float)xp / Need(level) : 0f)) / (Top - 1) * 100f, 0f, 100f);
    }

    /// <summary>A picking trip takes 80 to 130 game minutes, a reach truck job about 9: with 8 points everybody learns about as fast (measured 2026-12-25).</summary>
    public static int TaskXp(WorkTaskType t) => t == WorkTaskType.OrderSelect ? 8 : t == WorkTaskType.ChargeMHE ? 0 : 1;

    public static float LessonXp(int level) => Mathf.Lerp(10f, 4f, (Mathf.Clamp(level, 1, Top) - 1) / (float)(Top - 1));
}
