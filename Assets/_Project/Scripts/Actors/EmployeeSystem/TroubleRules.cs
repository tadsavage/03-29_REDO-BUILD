using System;
using UnityEngine;

/// <summary>One worker's complaint about a supervisor. Saved on <see cref="Leadership.complaints"/> until the player answers it.</summary>
[Serializable]
public class BossComplaint { public string guid, name, text; public int day; }

/// <summary>What the player does about a supervisor, once a day.</summary>
public enum BossAnswer { Talk, Course, Warn, Back, Thank }

public enum Prank { Sign, Cushion }

/// <summary>
/// The numbers behind trouble with supervisors (step 4 of docs/superpowers/specs/2026-12-24-supervisors-design.md), with no scene in them: grudges, complaints, pranks,
/// quitting over a boss, turning somebody around, working on a supervisor and breaking up fights. Tested by TroubleRulesTests. The game side is <see cref="SupervisorTrouble"/>.
/// </summary>
public static class TroubleRules
{
    public const float ComplainAt = 40f, PrankAt = 50f, WantsOutAt = 70f;
    public const float ComplaintChance = 0.15f, ComplaintRelief = 10f, PrankChance = 0.12f, PrankRelief = 12f;
    public const int ComplainAgainDays = 4, AnswerDays = 3, MostOpen = 6, HotDays = 2;
    public const int CourseCost = 1500, CourseGapDays = 7, WarnDays = 3;
    public const int SignMinutes = 60;
    public const float TurnNeeds = 5f, TurnRespect = SupervisorRules.Respected, TurnLost = 50f;
    public const int TurnGapDays = 4;
    public const float RaiseRelief = 30f;

    private static float Side(Leadership l, LeadPair p, float good, float bad) => SupervisorRules.Has(l, p, true) ? good : SupervisorRules.Has(l, p, false) ? bad : 0f;

    // ── grudges ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>An hour on the same shift. The angrier they are, the slower it still grows.</summary>
    public static float GrudgeHour(float respect, float fear, bool pet, float grudge = 0f)
    {
        if (pet) return -3f;
        float g = (respect < SupervisorRules.Disliked ? 1.2f : 0f) + (fear >= SupervisorRules.Feared ? 0.6f : 0f);
        return g > 0f ? g * (1f - Mathf.Clamp01(grudge / 100f)) : respect >= SupervisorRules.StartRespect ? -1.5f : -0.4f;
    }

    /// <summary>Whatever costs respect is remembered, whatever earns it makes up for something.</summary>
    public static float GrudgeFor(float respectChange) => -2f * respectChange;

    public static void AddGrudge(BossOpinion o, float by) { if (o != null) o.grudge = Mathf.Clamp(o.grudge + by, 0f, 100f); }

    public static bool WantsOut(BossOpinion o) => o != null && o.hotDays >= HotDays;

    /// <summary>One midnight. True on the night they have had enough.</summary>
    public static bool Midnight(BossOpinion o)
    {
        bool was = WantsOut(o);
        o.hotDays = o.grudge >= WantsOutAt ? o.hotDays + 1 : 0;
        return WantsOut(o) && !was;
    }

    // ── complaints and pranks ─────────────────────────────────────────────────────────────────────────────

    /// <summary>roll 0..1, once an hour on the clock. A scared person thinks twice.</summary>
    public static bool Complains(BossOpinion o, int day, bool hadOneToday, int open, float roll) =>
        o.grudge >= ComplainAt && !hadOneToday && open < MostOpen && (o.complainedDay == 0 || day - o.complainedDay >= ComplainAgainDays)
        && roll < ComplaintChance * (o.fear >= SupervisorRules.Feared ? 0.6f : 1f);

    public static bool Pranks(BossOpinion o, bool hadOneToday, float roll) =>
        o.grudge >= PrankAt && !hadOneToday && roll < PrankChance * (o.fear >= SupervisorRules.Feared ? 0.6f : 1f);

    public static float CaughtChance(Leadership l) => 0.15f + Side(l, LeadPair.Attention, 0.25f, -0.12f);

    // ── the player and the supervisor ─────────────────────────────────────────────────────────────────────

    /// <summary>The bad side they have, or null.</summary>
    public static LeadTrait Weakness(Leadership l, LeadPair? wanted = null)
    {
        if (l?.traits != null) foreach (var t in l.traits) if (t != null && !t.good && (wanted == null || t.pair == wanted)) return t;
        return null;
    }

    public static float TalkGain(int level) => 25f + 3f * Mathf.Clamp(level, 1, 5);
    public const float CourseGain = 60f;

    /// <summary>Works on one weakness. At 100 it is gone, three times in ten turned into its good side. Null = not there yet. roll 0..1.</summary>
    public static LeadTrait Grow(Leadership l, LeadPair pair, float by, float roll)
    {
        var t = Weakness(l, pair);
        if (t == null) return null;
        if (l.growthPair != (int)pair) { l.growthPair = (int)pair; l.growth = 0f; }   // something else now: starts over
        l.growth += by;
        if (l.growth < 100f) return null;
        l.growth = 0f; l.growthPair = -1;
        if (roll < 0.3f) t.good = true; else l.traits.Remove(t);
        return t;
    }

    public static bool CanAnswer(Leadership l, int day) => l.answerDay != day;
    public static bool CanCourse(Leadership l, int day) => l.courseDay == 0 || day - l.courseDay >= CourseGapDays;

    /// <summary>What an answer does to the supervisor (Appreciated) and to somebody who complained (Appreciated, grudge, respect, fear).</summary>
    public static (float boss, float worker, float grudge, float respect, float fear) Effect(BossAnswer a) => a switch
    {
        BossAnswer.Talk => (1f, 3f, -12f, 0f, 0f),
        BossAnswer.Course => (3f, 4f, -15f, 0f, 0f),
        BossAnswer.Warn => (-10f, 5f, -20f, 0f, -3f),
        BossAnswer.Back => (6f, -8f, 10f, -2f, 3f),
        _ => (6f, 0f, 0f, 0f, 0f),
    };
    public const float IgnoredAppreciated = -6f, IgnoredGrudge = 10f;

    // ── turning somebody around ───────────────────────────────────────────────────────────────────────────

    /// <summary>Somebody who could use a good boss: unhappy, in trouble with HR or looking around.</summary>
    public static bool IsTroubled(float morale, HrStep step, int jobStage) => morale < 45f || step >= HrStep.Verbal || jobStage >= 1;

    /// <summary>What a day with this supervisor is worth, of <see cref="TurnNeeds"/>. 0 = this one does not reach people.</summary>
    public static float TurnDay(Leadership l, LeadFocus f)
    {
        float d = Side(l, LeadPair.Teaching, 0.8f, 0f) + Side(l, LeadPair.Example, 0.8f, 0f) + Side(l, LeadPair.Temper, 0.5f, 0f) + Side(l, LeadPair.Fairness, 0.4f, 0f) + Side(l, LeadPair.Backbone, 0.4f, 0f);
        return d <= 0f ? 0f : 0.5f + d + (f is LeadFocus.Morale or LeadFocus.Teach ? 0.4f : 0f);
    }

    /// <summary>One midnight. True = they have turned around.</summary>
    public static bool Turn(BossOpinion o, bool troubled, bool together, float dayWorth)
    {
        if (o.respect < TurnLost) { o.turn = 0f; return false; }
        if (!together || dayWorth <= 0f || o.respect < TurnRespect || (o.turn <= 0f && !troubled)) return false;
        o.turn += dayWorth;
        if (o.turn < TurnNeeds) return false;
        o.turn = 0f;
        return true;
    }

    // ── fights ────────────────────────────────────────────────────────────────────────────────────────────

    public static float StopFightChance(Leadership l) =>
        Mathf.Clamp(0.65f + Side(l, LeadPair.Temper, 0.25f, 0.10f) + Side(l, LeadPair.Backbone, 0.15f, -0.35f) + Side(l, LeadPair.Example, 0.10f, -0.10f), 0.05f, 0.97f);
    public const float CatchesOneChance = 0.5f;
}
