using System;
using System.Collections.Generic;
using System.Linq;
using GameCore.Labor;
using UnityEngine;

/// <summary>One person's last play session (or one day), as the podium and the awards see it.</summary>
public class PodiumPerson
{
    public EmployeeRecord rec;
    public int minutes, jobs, pallets, cases;
    public float work;                                  // experience earned: the only number that counts every kind of job
    public List<EmployeeCareer.CareerEvent> notes = new();
}

public class PodiumPlace
{
    public PodiumPerson who;
    public int place;                                   // 1 = best
    public float score;
    public string line;
    public bool madeUp;
}

/// <summary>Who stands where and why (docs/superpowers/specs/2026-12-26-podium-show-design.md). No scene, no saving.</summary>
public static class PodiumRules
{
    public const int Places = 5;
    private const float FullDay = 480f, HourlyPace = 0.8f, TopPace = 3f;

    /// <summary>Experience an ordinary worker of this job earns in an hour on the clock (measured on a 31-person day, 2026-12-26).</summary>
    public static float Normal(EmployeeRole role) => role switch
    {
        EmployeeRole.OrderSelector => 1.1f,
        EmployeeRole.ReachTruckOperator => 1.1f,
        EmployeeRole.DockStockerOperator => 0.6f,
        EmployeeRole.Receiver => 0.9f,
        EmployeeRole.Sanitation => 1f,
        EmployeeRole.Mechanic or EmployeeRole.RefrigerationTech => 1f,
        _ => 0.5f,
    };

    /// <summary>1 = an ordinary worker. At least two hours are counted, so nobody is a genius for ten minutes.</summary>
    public static float Pace(PodiumPerson p)
    {
        if (p.minutes <= 0) return 0f;
        if (GrowthService.ByTheHour(p.rec.role)) return HourlyPace;
        return Mathf.Min(TopPace, p.work / (Normal(p.rec.role) * Mathf.Max(p.minutes, 120) / 60f));
    }

    public static float Score(PodiumPerson p)
    {
        float s = (2f + 10f * Pace(p)) * Mathf.Min(1f, p.minutes / FullDay);
        foreach (var n in p.notes) s += PodiumLines.Points(n.text);
        return s;
    }

    public static bool CanStand(EmployeeRecord r) => r != null && !string.IsNullOrEmpty(r.employeeGuid) && r.injuryFate == InjuryFate.Recovers && r.role != EmployeeRole.TruckDriver;

    /// <summary>Best first; the same people always come out in the same order.</summary>
    public static List<PodiumPerson> Ranked(IEnumerable<PodiumPerson> all) => all.Where(p => p != null && CanStand(p.rec))
        .OrderByDescending(Score).ThenByDescending(p => p.minutes).ThenBy(p => p.rec.employeeName ?? "", StringComparer.OrdinalIgnoreCase).ThenBy(p => p.rec.employeeGuid, StringComparer.Ordinal).ToList();

    /// <summary>The podium, last place first (the order of the show). <paramref name="used"/> = made-up lines told before; it is added to.</summary>
    public static List<PodiumPlace> Build(IEnumerable<PodiumPerson> all, System.Random rng, HashSet<int> used)
    {
        var list = new List<PodiumPlace>();
        var told = new HashSet<int>();
        int place = 0;
        foreach (var p in Ranked(all).Take(Places))
        {
            var one = new PodiumPlace { who = p, place = ++place, score = Score(p) };
            one.line = PodiumLines.Story(p);
            if (one.line == null && place >= 4 && !GoodNumbers(p))
            {
                int j = PickJoke(place, rng, used, told);
                one.line = PodiumLines.Fill(PodiumLines.Jokes[j], p.rec);
                one.madeUp = true;
            }
            one.line ??= PodiumLines.Facts(p);
            list.Add(one);
        }
        list.Reverse();
        return list;
    }

    /// <summary>Enough real work to be worth saying out loud.</summary>
    public static bool GoodNumbers(PodiumPerson p) => p.minutes >= 60 && p.cases + p.pallets > 0 && Pace(p) >= 1f;

    /// <summary>A line nobody heard since the others were all used. The last one is about fifth place only.</summary>
    public static int PickJoke(int place, System.Random rng, HashSet<int> used, HashSet<int> told)
    {
        List<int> Free() => Enumerable.Range(0, PodiumLines.Jokes.Length).Where(i => !used.Contains(i) && !told.Contains(i) && (i != PodiumLines.FifthOnly || place == 5)).ToList();
        var free = Free();
        if (free.Count == 0) { used.Clear(); free = Free(); }
        int j = free[rng.Next(free.Count)];
        used.Add(j); told.Add(j);
        return j;
    }

    /// <summary>Does this one boo that one? Everybody has a limit of their own for everybody else, always the same.</summary>
    public static bool Boos(string watcherGuid, EmployeeRecord star)
    {
        float liked = star.hr != null && star.hr.likeRolled ? star.hr.liked : 50f;
        uint h = 2166136261u;
        foreach (char c in watcherGuid + star.employeeGuid) { h ^= c; h *= 16777619u; }
        return liked < 15f + (h >> 8) % 36;
    }
}
