using System;
using System.Collections.Generic;
using System.Linq;
using GameCore.Labor;

public enum AwardKind { Worker, Pallets, Cases, Hero }
public enum CompanyRecord { Jobs, Pallets, Cases, Minutes, Score }

/// <summary>One award in somebody's Staff File.</summary>
[Serializable] public class PersonalAward { public int day; public AwardKind kind; public string text; }

/// <summary>One award of one day.</summary>
[Serializable] public class DayAward { public int day; public AwardKind kind; public string guid, name, text; public EmployeeRole role; }

/// <summary>The most anybody ever did in one day here.</summary>
[Serializable] public class RecordEntry { public CompanyRecord kind; public float value; public int day; public string guid, name; public EmployeeRole role; }

[Serializable]
public class AwardBook
{
    public List<DayAward> days = new();         // oldest first
    public List<RecordEntry> records = new();
    public int newDay = -1;                     // awards of this day have not been looked at yet
}

/// <summary>Who gets what at midnight. No scene. Only true things end up here: the podium's made-up lines never do.</summary>
public static class AwardRules
{
    public const int KeepDays = 60, MinMinutes = 120, MinPallets = 3, MinCases = 10;
    public const float HeroPoints = 8f;

    public static string Title(AwardKind k) => k switch { AwardKind.Worker => "Worker of the Day", AwardKind.Pallets => "Most Pallets", AwardKind.Cases => "Most Cases", _ => "Hero of the Day" };
    public static string Title(CompanyRecord k) => k switch { CompanyRecord.Jobs => "Most jobs", CompanyRecord.Pallets => "Most pallets moved", CompanyRecord.Cases => "Most cases picked", CompanyRecord.Minutes => "Longest day", _ => "Best day's score" };
    public static string Show(CompanyRecord k, float v) => k == CompanyRecord.Minutes ? PodiumLines.Hours((int)v) : k == CompanyRecord.Score ? $"{v:0.0}" : $"{v:N0}";

    public static float Value(CompanyRecord k, PodiumPerson p) => k switch
    { CompanyRecord.Jobs => p.jobs, CompanyRecord.Pallets => p.pallets, CompanyRecord.Cases => p.cases, CompanyRecord.Minutes => p.minutes, _ => PodiumRules.Score(p) };

    /// <summary>The day's awards, best first.</summary>
    public static List<DayAward> Of(int day, IEnumerable<PodiumPerson> crew)
    {
        var list = new List<DayAward>();
        var all = PodiumRules.Ranked(crew);
        void Give(AwardKind k, PodiumPerson p, string text) => list.Add(new DayAward { day = day, kind = k, guid = p.rec.employeeGuid, name = p.rec.employeeName, role = p.rec.role, text = text });

        var best = all.FirstOrDefault(p => p.minutes >= MinMinutes && p.work > 0f && PodiumRules.Score(p) > 0f);
        if (best != null) Give(AwardKind.Worker, best, PodiumLines.Story(best) ?? PodiumLines.Facts(best));
        var pallets = all.Where(p => p.pallets >= MinPallets).OrderByDescending(p => p.pallets).FirstOrDefault();
        if (pallets != null) Give(AwardKind.Pallets, pallets, $"{pallets.pallets:N0} pallets moved.");
        var cases = all.Where(p => p.cases >= MinCases).OrderByDescending(p => p.cases).FirstOrDefault();
        if (cases != null) Give(AwardKind.Cases, cases, $"{cases.cases:N0} cases picked.");
        float Deed(PodiumPerson p) => p.notes.Count == 0 ? 0f : p.notes.Max(n => PodiumLines.Points(n.text));
        var hero = all.Where(p => Deed(p) >= HeroPoints).OrderByDescending(Deed).FirstOrDefault();
        if (hero != null) Give(AwardKind.Hero, hero, PodiumLines.Story(hero));
        return list;
    }

    /// <summary>Writes the day into the book; returns the records that fell. The first time a number exists it is a record too.</summary>
    public static List<RecordEntry> Enter(AwardBook book, int day, List<DayAward> awards, IEnumerable<PodiumPerson> crew)
    {
        book.days.RemoveAll(a => a.day == day || a.day <= day - KeepDays);      // a day can only end once
        book.days.AddRange(awards);
        var fallen = new List<RecordEntry>();
        var all = PodiumRules.Ranked(crew);
        foreach (CompanyRecord k in Enum.GetValues(typeof(CompanyRecord)))
        {
            var top = all.OrderByDescending(p => Value(k, p)).FirstOrDefault();
            if (top == null || Value(k, top) <= 0f) continue;
            var old = book.records.Find(r => r.kind == k);
            if (old != null && old.value >= Value(k, top)) continue;
            if (old != null) book.records.Remove(old);
            var now = new RecordEntry { kind = k, value = Value(k, top), day = day, guid = top.rec.employeeGuid, name = top.rec.employeeName, role = top.rec.role };
            book.records.Add(now); fallen.Add(now);
        }
        book.records.Sort((a, b) => a.kind.CompareTo(b.kind));
        return fallen;
    }
}
