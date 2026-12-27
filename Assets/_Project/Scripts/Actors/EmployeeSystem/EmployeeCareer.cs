using System;
using System.Collections.Generic;
using GameCore.Labor;
using UnityEngine;

/// <summary>
/// One employee's work record (Mr Savage, 2026-12-16: the Employee List is "the go-to place to research your staff"): hours on
/// the clock, overtime, days worked, jobs finished, pallets moved, cases picked, the last 14 days, and a short history of what
/// happened to them (hired, injured, suspended, back to work, let go). Lives on <see cref="EmployeeRecord.career"/>, so it is
/// saved with the record and kept in the former-employee archive. Saves from before this start at zero.
/// </summary>
[Serializable]
public class EmployeeCareer
{
    public const int RecentDays = 14;
    public const int MaxHistory = 40;

    public int careerMinutes;          // on the clock, all finished days (today is EmployeeRecord.minutesWorkedToday)
    public int careerOvertimeMinutes;
    public int daysWorked;             // days with any time on the clock
    public int tasksDone;
    public int palletsMoved;           // putaway, replenish, pallet pick, load, receive, return
    public int casesPicked;            // order selection
    public int tasksToday, palletsToday, casesToday;
    public float workToday;            // experience earned today: the measure behind the daily awards (AwardService)
    public List<int> recentMinutes = new List<int>();   // oldest first, one entry per finished day
    public List<int> recentTasks = new List<int>();
    public List<CareerEvent> history = new List<CareerEvent>();
    public List<PersonalAward> awards = new List<PersonalAward>();   // Staff File > Awards, oldest first

    [Serializable]
    public class CareerEvent
    {
        public int day;
        public string text;
        public int kind;   // 0 neutral, 1 good, 2 bad
    }

    public int MinutesIncludingToday(EmployeeRecord r) => careerMinutes + (r != null ? r.minutesWorkedToday : 0);
    public int TasksIncludingToday => tasksDone;

    /// <summary>Minutes on the clock over the last 7 days (finished days + today).</summary>
    public int LastWeekMinutes(EmployeeRecord r)
    {
        int sum = r != null ? r.minutesWorkedToday : 0;
        for (int i = Mathf.Max(0, recentMinutes.Count - 6); i < recentMinutes.Count; i++) sum += recentMinutes[i];
        return sum;
    }

    // ── recording ─────────────────────────────────────────────────────────────────────────────────────

    public static EmployeeCareer Of(EmployeeRecord r)
    {
        if (r == null) return null;
        if (r.career == null) r.career = new EmployeeCareer();
        if (r.career.recentMinutes == null) r.career.recentMinutes = new List<int>();
        if (r.career.recentTasks == null) r.career.recentTasks = new List<int>();
        if (r.career.history == null) r.career.history = new List<CareerEvent>();
        if (r.career.awards == null) r.career.awards = new List<PersonalAward>();
        return r.career;
    }

    /// <summary>A line in the person's history ("Day 4: Hired as a Receiver at $18.50/hr").</summary>
    public static void Note(EmployeeRecord r, string text, int kind = 0)
    {
        var c = Of(r);
        if (c == null || string.IsNullOrEmpty(text)) return;
        c.history.Add(new CareerEvent { day = GameWeek.Today, text = text, kind = kind });
        if (c.history.Count > MaxHistory) c.history.RemoveAt(0);
        SessionLineupTracker.Noted(r, c.history[c.history.Count - 1]);
    }

    /// <summary>Called by ShiftDutyService at the day rollover, before the day's counters are reset.</summary>
    public static void EndOfDay(EmployeeRecord r, int minutesWorked, int overtimeMinutes)
    {
        var c = Of(r);
        if (c == null) return;
        c.careerMinutes += Mathf.Max(0, minutesWorked);
        c.careerOvertimeMinutes += Mathf.Max(0, overtimeMinutes);
        if (minutesWorked > 0) c.daysWorked++;
        c.recentMinutes.Add(Mathf.Max(0, minutesWorked));
        c.recentTasks.Add(c.tasksToday);
        while (c.recentMinutes.Count > RecentDays) c.recentMinutes.RemoveAt(0);
        while (c.recentTasks.Count > RecentDays) c.recentTasks.RemoveAt(0);
        c.tasksToday = c.palletsToday = c.casesToday = 0;
        c.workToday = 0f;
    }

    // ── finished work tasks ───────────────────────────────────────────────────────────────────────────

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        // Domain Reload is off for Play entry: unhook first so the handler is never added twice.
        WorkQueueSystem.OnTaskCompleted -= OnTaskCompleted;
        WorkQueueSystem.OnTaskCompleted += OnTaskCompleted;
    }

    private static void OnTaskCompleted(WorkTask t)
    {
        if (t == null || string.IsNullOrEmpty(t.AssignedToEmployeeGuid)) return;
        var who = EmployeeRegistry.Instance != null ? EmployeeRegistry.Instance.GetByGuid(t.AssignedToEmployeeGuid) : null;
        var c = Of(who != null ? who.Record : null);
        if (c == null) return;
        c.tasksDone++;
        c.tasksToday++;
        switch (t.Type)
        {
            case WorkTaskType.OrderSelect:
                int cases = 0;
                if (t.HasPlan) foreach (var line in t.PlanLines()) cases += line.Value;
                c.casesPicked += cases;
                c.casesToday += cases;
                SessionLineupTracker.Moved(who.Record, 0, cases);
                break;
            case WorkTaskType.Putaway:
            case WorkTaskType.Replenish:
            case WorkTaskType.PalletPick:
            case WorkTaskType.Load:
            case WorkTaskType.Receive:
            case WorkTaskType.Return:
            case WorkTaskType.Dump:
                c.palletsMoved++;
                c.palletsToday++;
                SessionLineupTracker.Moved(who.Record, 1, 0);
                break;
        }
    }
}
