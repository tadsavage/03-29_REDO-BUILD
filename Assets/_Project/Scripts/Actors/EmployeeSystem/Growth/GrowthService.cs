using System;
using GameCore.Economy;
using GameCore.Labor;
using GameCore.Services;
using UnityEngine;

/// <summary>
/// People get better by doing their job (2026-12-25). Work Queue jobs count by themselves, other work calls <see cref="Award"/> when it is done.
/// Off in HAL blocks. Whoever wants to celebrate listens to <see cref="OnLevelUp"/>.
/// </summary>
public static class GrowthService
{
    public static bool Active => EmployeeFeelings.Active;
    /// <summary>Once per award, with the new level, also when it was more than one level.</summary>
    public static event Action<EmployeeRecord, int> OnLevelUp;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        OnLevelUp = null;
        WorkQueueSystem.OnTaskCompleted -= TaskDone;   // Domain Reload is off for Play entry
        WorkQueueSystem.OnTaskCompleted += TaskDone;
    }

    private static void TaskDone(WorkTask t)
    {
        if (t == null || string.IsNullOrEmpty(t.AssignedToEmployeeGuid) || EmployeeRegistry.Instance == null) return;
        var who = EmployeeRegistry.Instance.GetByGuid(t.AssignedToEmployeeGuid);
        if (who != null) Award(who.Record, GrowthRules.TaskXp(t.Type));
    }

    /// <summary>A record from before levels meant anything keeps its level and starts at the bottom of it.</summary>
    public static EmployeeGrowth Of(EmployeeRecord r)
    {
        r.growth ??= new EmployeeGrowth();
        r.growth.skills ??= new();
        if (r.growth.started) return r.growth;
        r.growth.started = true; r.growth.xp = 0; r.growth.rest = 0f;
        r.skillLevel = Mathf.Clamp(r.skillLevel, 1, GrowthRules.Top);
        r.skill = GrowthRules.SkillNumber(r.skillLevel, 0);
        return r.growth;
    }

    /// <summary>How far to the next level, 0 to 1.</summary>
    public static float Progress(EmployeeRecord r) { int need = GrowthRules.Need(r.skillLevel); return need <= 0 ? 1f : Mathf.Clamp01(Of(r).xp / (float)need); }
    public static string XpShort(EmployeeRecord r) => r.skillLevel >= GrowthRules.Top ? "TOP" : $"{Of(r).xp}/{GrowthRules.Need(r.skillLevel)}";

    public static int PointsLeft(EmployeeRecord r) => SkillBook.Left(Of(r), r.skillLevel);

    /// <summary>Learned, not worked for: a lesson, a talk. Counts for the level, not for awards.</summary>
    public static bool Teach(EmployeeRecord r, float xp) => Add(r, xp);

    public static void Award(EmployeeIdentity e, float xp) { if (e != null) Award(e.Record, xp); }

    /// <summary>True = at least one level up.</summary>
    public static bool Award(EmployeeRecord r, float xp)
    {
        if (r == null || xp <= 0f || !Active) return false;
        EmployeeCareer.Of(r).workToday += xp; SessionLineupTracker.Worked(r, xp);   // awards rank all the work, also past the day's limit
        var g = Of(r);
        if (g.jobDay != GameWeek.Today) { g.jobDay = GameWeek.Today; g.jobToday = 0f; }
        float counted = GrowthRules.Counted(g.jobToday, xp);
        g.jobToday += counted;
        return Add(r, counted);
    }

    /// <summary>Pay for showing up, called for every minute on the clock: once each full hour, whatever the job.</summary>
    public static void OnTheClock(EmployeeRecord r)
    {
        int m = r.minutesWorkedToday;
        if (m > 0 && m % 60 == 0 && m <= GrowthRules.PaidHoursADay * 60) Add(r, GrowthRules.PerHour);
    }

    /// <summary>The average level of the people on staff.</summary>
    private static float CrewAverage()
    {
        if (EmployeeRegistry.Instance == null) return 1f;
        int sum = 0, n = 0;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            var r = e != null && !e.SystemManaged ? e.Record : null;
            if (r == null || r.status != EmploymentStatus.Active) continue;
            sum += Mathf.Clamp(r.skillLevel, 1, GrowthRules.Top); n++;
        }
        return n > 0 ? sum / (float)n : 1f;
    }

    private static bool Add(EmployeeRecord r, float xp)
    {
        if (r == null || xp <= 0f || !Active) return false;
        var g = Of(r);
        g.rest += xp * TraitEffects.Learn(r) * GrowthRules.Behind(r.skillLevel, CrewAverage());
        int whole = Mathf.FloorToInt(g.rest + 0.0001f);
        g.rest = Mathf.Max(0f, g.rest - whole);
        int level = r.skillLevel, up = GrowthRules.Add(g, ref level, whole);
        r.skillLevel = level;
        r.skill = GrowthRules.SkillNumber(level, g.xp);
        if (up == 0) return false;
        TraitWheel.LeveledUp(r, level - up, level);
        EmployeeCareer.Note(r, $"Reached level {level}", 1);
        SystemsLogWindow.Log($"{r.employeeName} reached level {level}.");
        OnLevelUp?.Invoke(r, level);
        return true;
    }

    /// <summary>Jobs that have no finished work of their own to count: the podium ranks them as ordinary workers.</summary>
    public static bool ByTheHour(EmployeeRole role) => role is not (EmployeeRole.OrderSelector or EmployeeRole.ReachTruckOperator or EmployeeRole.DockStockerOperator or EmployeeRole.Receiver
        or EmployeeRole.Mechanic or EmployeeRole.RefrigerationTech or EmployeeRole.Sanitation or EmployeeRole.Security or EmployeeRole.Buyer or EmployeeRole.HR or EmployeeRole.Supervisor);

    /// <summary>All points back for $1,000. False = nothing spent, or no money.</summary>
    public static bool Retrain(EmployeeRecord r)
    {
        var g = Of(r);
        if (SkillBook.Spent(g) == 0 || !ServiceLocator.TryGet(out MoneyService money) || money == null || !money.CanAfford(GrowthRules.RetrainCost)) return false;
        money.Deduct(GrowthRules.RetrainCost, FinanceCategory.Training);
        SkillBook.Retrain(g);
        EmployeeCareer.Note(r, "Retrained: all skill points back");
        return true;
    }
}
