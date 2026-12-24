using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What the player asked a supervisor to care about. Saved as a number on <see cref="Leadership.focus"/>: append only.</summary>
public enum LeadFocus { Everything, Push, Teach, Safety, Morale }

/// <summary>What supervisors have done for one worker. Saved on <see cref="EmployeeRecord.taught"/>.</summary>
[Serializable]
public class Taught
{
    public int praiseDay = -1, lessonDay = -1, lessons;
    public long coachedUntil = -1;          // fewer mistakes until this game minute
}

/// <summary>What a supervisor starts by themselves.</summary>
public enum OwnIdea { Nothing, Praise, Lesson }

/// <summary>
/// The numbers behind coaching, praise, lessons, the focus of a supervisor and what skill is worth (step 3 of docs/superpowers/specs/2026-12-24-supervisors-design.md),
/// with no scene in them. Tested by CoachRulesTests. The game side is <see cref="SupervisorCoaching"/>.
/// </summary>
public static class CoachRules
{
    public const int LessonMinutes = 30, OwnPatience = 20, CoachedMinutes = 480, LessonQueueMinutes = 240;
    public const float CoachSkill = 0.3f, CoachedMistakes = 0.5f, ExpertSkill = 90f;
    public const float SkillSlow = 0.88f, SkillFast = 1.12f, SkillNormal = 45f;
    public const int PraiseJobs = 4, MostCoffees = 2;

    public static readonly LeadFocus[] AllFocus = (LeadFocus[])Enum.GetValues(typeof(LeadFocus));

    private static float Side(Leadership l, LeadPair p, float good, float bad) => SupervisorRules.Has(l, p, true) ? good : SupervisorRules.Has(l, p, false) ? bad : 0f;

    // ── skill ─────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>How fast somebody's hands are: picking, receiving, working the forks. Not driving, not walking.</summary>
    public static float SkillPace(float skill)
    {
        skill = Mathf.Clamp(skill, 0f, 100f);
        return skill < SkillNormal ? Mathf.Lerp(SkillSlow, 1f, skill / SkillNormal) : Mathf.Lerp(1f, SkillFast, (skill - SkillNormal) / (100f - SkillNormal));
    }

    /// <summary>Skill points from a whole lesson. A normal day of work gives 0.5.</summary>
    public static float LessonGain(float skill, float fatigue, Leadership l, float bossSkill, TalkReaction how) =>
        1.6f * Mathf.Lerp(1.3f, 0.35f, Mathf.Clamp01(skill / 100f)) * (1f + Side(l, LeadPair.Teaching, 0.5f, -0.4f)) * Mathf.Lerp(0.8f, 1.2f, Mathf.Clamp01(bossSkill / 100f))
        * how switch { TalkReaction.Glad => 1.25f, TalkReaction.Fine => 1f, _ => 0.5f } * (fatigue >= 80f ? 0.6f : 1f);

    // ── what they do by themselves ────────────────────────────────────────────────────────────────────────

    /// <summary>The chance a small thing they catch turns into showing how it is done, instead of a telling-off.</summary>
    public static float CoachChance(Leadership l, LeadFocus f) =>
        Mathf.Clamp(0.35f + Side(l, LeadPair.Teaching, 0.35f, 0.05f) + Side(l, LeadPair.Temper, 0.10f, -0.35f) + Side(l, LeadPair.Example, 0.10f, -0.10f)
            + f switch { LeadFocus.Teach => 0.30f, LeadFocus.Safety => 0.10f, LeadFocus.Push => -0.25f, _ => 0f }, 0f, 0.95f);

    /// <summary>Game minutes between two ideas of their own.</summary>
    public static float Gap(Leadership l, LeadFocus f) =>
        f switch { LeadFocus.Teach or LeadFocus.Morale => 55f, LeadFocus.Push => 100f, _ => 75f } * (1f + Side(l, LeadPair.Attention, -0.2f, 0.5f));

    public static (float praise, float lesson, float nothing) Weights(Leadership l, LeadFocus f)
    {
        float praise = 1f + Side(l, LeadPair.Example, 0.3f, 0f) + Side(l, LeadPair.Temper, 0.2f, -0.7f) + Side(l, LeadPair.Backbone, 0f, 0.4f) + (f == LeadFocus.Morale ? 2.5f : 0f);
        float lesson = 0.6f + Side(l, LeadPair.Teaching, 0.8f, 0.4f) + Side(l, LeadPair.Example, 0.2f, -0.3f) + (f == LeadFocus.Teach ? 2.5f : 0f);
        if (f == LeadFocus.Push) { praise *= 0.4f; lesson = 0f; }
        return (praise, lesson, f is LeadFocus.Push or LeadFocus.Safety ? 2f : 0.8f);
    }

    public static OwnIdea Idea(Leadership l, LeadFocus f, float roll)
    {
        var (praise, lesson, nothing) = Weights(l, f);
        float x = Mathf.Clamp01(roll) * (praise + lesson + nothing);
        return x < praise ? OwnIdea.Praise : x < praise + lesson ? OwnIdea.Lesson : OwnIdea.Nothing;
    }

    /// <summary>Somebody at this accident risk is sent for a coffee. Over 100 = never notices.</summary>
    public static float CoffeeAt(Leadership l, LeadFocus f) =>
        SupervisorRules.Has(l, LeadPair.Attention, false) && f != LeadFocus.Safety ? 101f : f == LeadFocus.Safety ? 60f : f == LeadFocus.Push ? 90f : 80f;

    /// <summary>Worth a word: a few jobs done today, and not fewer than others in the same job.</summary>
    public static bool DeservesPraise(int jobsToday, float average) => jobsToday >= PraiseJobs && jobsToday >= average;

    // ── the focus ─────────────────────────────────────────────────────────────────────────────────────────

    public static float FocusPace(LeadFocus f) => f == LeadFocus.Push ? 1.03f : 1f;
    public static float FocusRisk(LeadFocus f) => f == LeadFocus.Safety ? 0.75f : f == LeadFocus.Push ? 1.10f : 1f;
    public static float FocusFear(LeadFocus f) => f == LeadFocus.Push ? 6f : f == LeadFocus.Morale ? -6f : 0f;

    /// <summary>An hour with them around: (Safe, Fun).</summary>
    public static (float safe, float fun) FocusHour(LeadFocus f) =>
        f switch { LeadFocus.Push => (0f, -0.3f), LeadFocus.Safety => (0.4f, 0f), LeadFocus.Morale => (0f, 0.4f), _ => (0f, 0f) };

    public static string Name(LeadFocus f) => f switch
    {
        LeadFocus.Push => "Push the pace", LeadFocus.Teach => "Teach", LeadFocus.Safety => "Safety", LeadFocus.Morale => "Morale", _ => "A bit of everything",
    };

    public static string Description(LeadFocus f) => f switch
    {
        LeadFocus.Push => "People work 3% faster in sight. No lessons, little praise, a bit more risk and less fun.",
        LeadFocus.Teach => "Lessons and coaching first. Each lesson takes one person off the floor for half an hour.",
        LeadFocus.Safety => "Accident risk builds 25% slower in sight. Sends tired people for a coffee early.",
        LeadFocus.Morale => "Praises good work more often. People have more fun and are less afraid.",
        _ => "Some praise, a lesson now and then, coffee for whoever is worn out.",
    };
}
