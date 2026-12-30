using System;
using System.Collections.Generic;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;

public struct BossPoint { public int day; public float value; }

/// <summary>The lines behind the trend charts. Reputation and jobs come from history the game already keeps, so they reach back before the Boss File existed.</summary>
public static class BossTrends
{
    public static List<BossPoint> Of(List<BossDay> days, Func<BossDay, float> what)
    {
        var l = new List<BossPoint>();
        foreach (var d in days) l.Add(new BossPoint { day = d.day, value = what(d) });
        return l;
    }

    public static List<BossPoint> Reputation(BossFacts f)
    {
        var changes = new Dictionary<int, int>(); int first = f.day;
        if (ServiceLocator.TryGet(out ReputationService rep))
            foreach (var c in rep.History) { if (c.day < 1 || c.day > f.day) continue; changes.TryGetValue(c.day, out int n); changes[c.day] = n + c.delta; first = Mathf.Min(first, c.day); }
        if (changes.Count == 0) first = 1;   // never moved: a flat line
        return Backwards(f.reputation, f.day, first, changes);
    }

    /// <summary>From today's score back to the first day a change is known for.</summary>
    public static List<BossPoint> Backwards(int now, int today, int first, Dictionary<int, int> changes)
    {
        var l = new List<BossPoint>(); int score = now;
        for (int d = today; d >= Mathf.Max(first, today - BossFileRules.DaysKept + 1); d--)
        {
            l.Insert(0, new BossPoint { day = d, value = Mathf.Max(0, score) });
            changes.TryGetValue(d, out int delta); score -= delta;
        }
        return l;
    }

    public static int JobsToday()
    {
        int n = 0;
        if (EmployeeRegistry.Instance != null)
            foreach (var e in EmployeeRegistry.Instance.All) if (e != null && e.Record != null && !e.SystemManaged) n += EmployeeCareer.Of(e.Record).tasksToday;
        return n;
    }

    public static List<BossPoint> Jobs(int today)
    {
        var sum = new int[EmployeeCareer.RecentDays]; int longest = 0;   // [0] = yesterday
        if (EmployeeRegistry.Instance != null)
            foreach (var e in EmployeeRegistry.Instance.All)
            {
                if (e == null || e.Record == null || e.SystemManaged) continue;
                var r = EmployeeCareer.Of(e.Record).recentTasks;
                int n = Mathf.Min(r.Count, sum.Length, today - 1);
                for (int i = 0; i < n; i++) sum[i] += r[r.Count - 1 - i];
                longest = Mathf.Max(longest, n);
            }
        var l = new List<BossPoint>();
        for (int i = longest - 1; i >= 0; i--) l.Add(new BossPoint { day = today - 1 - i, value = sum[i] });
        l.Add(new BossPoint { day = today, value = JobsToday() });
        return l;
    }
}
