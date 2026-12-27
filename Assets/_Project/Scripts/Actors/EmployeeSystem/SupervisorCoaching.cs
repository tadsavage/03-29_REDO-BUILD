using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// What supervisors do for people without being told (2026-12-24, step 3): show somebody how it is done instead of writing them up, praise good work, give a lesson,
/// send whoever is worn out for a coffee. How often and what depends on their traits and the focus the player gave them. HrService asks before every walk.
/// The talking itself is <see cref="SupervisorTalks"/>, the numbers <see cref="CoachRules"/>. Off in HAL blocks.
/// </summary>
public static class SupervisorCoaching
{
    public const string FocusPrefix = "Focus: ";

    private static readonly Dictionary<string, long> s_nextIdea = new();

    public static void Clear() => s_nextIdea.Clear();

    public static Taught Of(EmployeeRecord r) => r == null ? null : r.taught ??= new Taught();

    // ── the focus ─────────────────────────────────────────────────────────────────────────────────────────

    public static LeadFocus Focus(EmployeeRecord boss) => boss?.lead != null ? boss.lead.focus : LeadFocus.Everything;

    public static void SetFocus(EmployeeRecord boss, LeadFocus f)
    {
        var l = SupervisorService.TraitsOf(boss);
        if (l == null || l.focus == f) return;
        l.focus = f;
        s_nextIdea.Remove(boss.employeeGuid);
        SystemsLogWindow.Log($"{boss.employeeName} now looks after: {CoachRules.Name(f).ToLowerInvariant()}.");
        UIToast.Show($"{boss.employeeName}: {CoachRules.Name(f)}. {CoachRules.Description(f)}", 5f);
    }

    /// <summary>The five choices for a supervisor's Actions menu, without the one in force.</summary>
    public static void AddFocusActions(EmployeeRecord boss, List<string> choices)
    {
        if (SupervisorService.TraitsOf(boss) == null || !SupervisorService.Active) return;
        foreach (var f in CoachRules.AllFocus) if (f != Focus(boss)) choices.Add(FocusPrefix + CoachRules.Name(f));
    }

    public static bool TryFocus(string action, EmployeeIdentity e)
    {
        if (action == null || !action.StartsWith(FocusPrefix)) return false;
        foreach (var f in CoachRules.AllFocus) if (e != null && action == FocusPrefix + CoachRules.Name(f)) SetFocus(e.Record, f);
        return true;
    }

    // ── on the floor ──────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Caught with something small: this one shows them how it is done, and there is no paper. False = the usual telling-off.</summary>
    public static bool Coaches(EmployeeIdentity boss, EmployeeIdentity e, Infraction what)
    {
        if (HrRules.StartsAt(what) != HrStep.Verbal) return false;
        if (Random.value >= CoachRules.CoachChance(SupervisorService.TraitsOf(boss.Record), Focus(boss.Record))) return false;
        return SupervisorTalks.StartOwn(boss, e, TalkKind.Coach, what == Infraction.Reckless);
    }

    /// <summary>Before each walk: something better to do than walking? True = they are on it.</summary>
    public static bool Next(EmployeeIdentity boss, long now)
    {
        var l = SupervisorService.TraitsOf(boss.Record);
        var f = Focus(boss.Record);
        if (l == null) return false;
        SendTiredOnes(boss, l, f);
        string id = boss.Record.employeeGuid;
        if (!s_nextIdea.TryGetValue(id, out long at)) { s_nextIdea[id] = now + (long)(CoachRules.Gap(l, f) * Random.Range(0.3f, 0.8f)); return false; }
        if (now < at) return false;
        s_nextIdea[id] = now + (long)(CoachRules.Gap(l, f) * Random.Range(0.7f, 1.3f));
        switch (CoachRules.Idea(l, f, Random.value))
        {
            case OwnIdea.Praise: { var who = ToPraise(boss); return who != null && SupervisorTalks.StartOwn(boss, who, TalkKind.Praise); }
            case OwnIdea.Lesson: { var who = ToTeach(boss, now); return who != null && SupervisorTalks.StartOwn(boss, who, TalkKind.Train); }
            default: return false;
        }
    }

    private static void SendTiredOnes(EmployeeIdentity boss, Leadership l, LeadFocus f)
    {
        float limit = CoachRules.CoffeeAt(l, f), sight = SupervisorService.Sight(boss);
        foreach (var e in SupervisorService.Around(boss, sight))
        {
            if (e.Record.accidentRisk < limit || e.Record.coffeesThisShift >= CoachRules.MostCoffees + AccidentService.ExtraCoffees(e.Record) || BreakService.IsOnBreak(e) || !HrService.Sees(boss, e, sight)) continue;
            if (!BreakService.SendOnBreak(e, BreakKind.Coffee, out _)) continue;
            string line = SupervisorTalkLines.GoRest[Random.Range(0, SupervisorTalkLines.GoRest.Length)];
            WorldSpeechBubbles.Show(boss.transform, string.Format(line, First(e.Record)), 4f);
            SupervisorRules.Change(SupervisorService.Opinion(e.Record, boss.Record), 1f, -1f);
            SystemsLogWindow.Log($"Supervisor {boss.Record.employeeName} sent {e.Record.employeeName} for a coffee: worn out.");
            return;
        }
    }

    private static string First(EmployeeRecord r) { var n = r.employeeName ?? ""; int i = n.IndexOf(' '); return i > 0 ? n.Substring(0, i) : n; }

    /// <summary>Did as much today as the others in the same job, or more.</summary>
    public static bool Deserves(EmployeeIdentity e)
    {
        float sum = 0f; int n = 0; var role = e.Record.role.Normalize();
        foreach (var o in EmployeeRegistry.Instance.All)
            if (o != null && o != e && o.Record != null && o.Record.role.Normalize() == role && HrService.OnTheClock(o)) { sum += EmployeeCareer.Of(o.Record).tasksToday; n++; }
        return CoachRules.DeservesPraise(EmployeeCareer.Of(e.Record).tasksToday, n == 0 ? 0f : sum / n);
    }

    private static bool Free(EmployeeIdentity e) => SupervisorTalks.CanTalkTo(e) && CrewStage.Available(e) && !SupervisorTalks.IsWanted(e);

    private static EmployeeIdentity ToPraise(EmployeeIdentity boss)
    {
        EmployeeIdentity best = null; float most = -1f; int day = GameWeek.Today;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (!Free(e) || Of(e.Record).praiseDay == day) continue;
            bool pet = SupervisorService.IsFavourite(e.Record, boss.Record);
            if (!pet && !Deserves(e)) continue;
            float x = EmployeeCareer.Of(e.Record).tasksToday + (pet ? 100f : 0f);
            if (x > most) { most = x; best = e; }
        }
        return best;
    }

    /// <summary>The one who needs it most, if the floor can miss them for half an hour.</summary>
    private static EmployeeIdentity ToTeach(EmployeeIdentity boss, long now)
    {
        EmployeeIdentity best = null; float least = GrowthRules.Top;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (!Free(e) || Of(e.Record).lessonDay == GameWeek.Today || e.Record.fatigue >= 80f || HrService.OnlyOneFor(e, now)) continue;
            long end = EmployeeOvertimeService.OvertimeStart(e.Record, now);
            if (end > now && end - now < CoachRules.LessonMinutes * 2) continue;
            float x = e.Record.skillLevel - (SupervisorService.IsFavourite(e.Record, boss.Record) ? 2f : 0f);
            if (e.Record.skillLevel >= GrowthRules.Top) continue;
            if (x < least) { least = x; best = e; }
        }
        return best;
    }

    // ── what stays ────────────────────────────────────────────────────────────────────────────────────────

    public static bool IsCoached(EmployeeRecord r) => r?.taught != null && GameWeek.NowMinute < r.taught.coachedUntil;
    public static float MistakeFactor(EmployeeRecord r) => IsCoached(r) ? CoachRules.CoachedMistakes : 1f;
}
