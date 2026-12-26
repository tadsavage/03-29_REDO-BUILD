using UnityEngine;

/// <summary>
/// How fast a person works, from their morale and fatigue (Mr Savage, 2026-12-15: morale and fatigue must have a REAL effect on
/// the floor, not just numbers on a card). One multiplier, used for walking speed, animation speed and the hand-work timings
/// (reaching into a slot, setting a case down). Machines are not affected: their travel is the MHE code's business.
///
///   morale   0 -> x0.80,  50 -> x1.00,  100 -> x1.10
///   fatigue  up to 50 -> x1.00,  100 -> x0.75
///   result clamped to 0.60 .. 1.15
///
/// HAL's blocks always work at x1.00 (like breaks and shifts, so the step 1 gate keeps measuring the warehouse, not moods).
/// </summary>
public static class WorkPace
{
    public static bool Enabled = true;

    public const float MoraleFloor = 0.80f;   // pace at morale 0
    public const float MoraleTop = 1.10f;     // pace at morale 100
    public const float FatigueStart = 50f;    // fatigue below this costs nothing
    public const float FatigueFloor = 0.75f;  // pace at fatigue 100
    public const float Min = 0.60f, Max = 1.15f;

    /// <summary>The multiplier for this person right now (1 = normal).</summary>
    public static float For(EmployeeRecord r)
    {
        if (r == null || !Enabled || HalIsPlaying()) return 1f;
        float m = Mathf.Clamp(r.morale, 0f, 100f);
        float mt = m < 50f ? Mathf.Lerp(MoraleFloor, 1f, m / 50f) : Mathf.Lerp(1f, MoraleTop, (m - 50f) / 50f);
        float f = Mathf.Clamp(r.fatigue, 0f, 100f);
        float ft = f <= FatigueStart ? 1f : Mathf.Lerp(1f, FatigueFloor, (f - FatigueStart) / (100f - FatigueStart));
        float p = mt * ft * (JobTalkService.IsSulking(r) ? JobTalkRules.SulkPace : 1f) * SurveyService.PaceFactor(r) * RomanceService.PaceFactor(r) * SupervisorService.PaceFactor(r) * SupervisorTalks.PaceFactor(r) * TraitEffects.Pace(r);
        return float.IsNaN(p) ? 1f : Mathf.Clamp(p, Min, Max) * SkillActions.CrewPace(r);   // a good leader or a Hype Man gets more than the usual top out of people
    }

    public static float For(EmployeeIdentity e) => For(e != null ? e.Record : null) * (AccidentService.IsLimping(e) ? 0.55f : 1f);

    /// <summary>A wait that a pace of 1 would take <paramref name="seconds"/>: slower people take longer.</summary>
    public static float Scale(float seconds, EmployeeIdentity e) => seconds / (For(e) * Skill(e));

    /// <summary>The same for picking up and putting down cases.</summary>
    public static float ScaleCases(float seconds, EmployeeIdentity e) => Scale(seconds, e) / SkillEffects.Cases(e != null ? e.Record : null);

    /// <summary>What the level does to hand work: picking, receiving, working the forks. x0.85 at level 1, x1 at 5, x1.15 at 20, 1 in HAL blocks.</summary>
    public static float Skill(EmployeeRecord r) => r == null || !Enabled || HalIsPlaying() ? 1f : GrowthRules.HandPace(r.skillLevel);
    public static float Skill(EmployeeIdentity e) => Skill(e != null ? e.Record : null);

    /// <summary>"Work pace 87% (tired, fed up)" for cards. Null when pace is plain 100%.</summary>
    public static string Describe(EmployeeRecord r)
    {
        float p = For(r);
        int pct = Mathf.RoundToInt(p * 100f);
        if (pct == 100 || r == null) return null;
        var why = new System.Collections.Generic.List<string>();
        if (r.fatigue >= 85f) why.Add("exhausted"); else if (r.fatigue > FatigueStart + 10f) why.Add("tired");
        if (JobTalkService.IsSulking(r)) why.Add("sulking");
        if (SurveyService.PaceFactor(r) > 1f) why.Add("scared of you");
        if (r.morale <= 25f) why.Add("miserable"); else if (r.morale < 40f) why.Add("fed up");
        else if (r.morale >= 80f) why.Add("fired up"); else if (r.morale >= 65f) why.Add("happy");
        if (SkillActions.CrewPace(r) > 1f) why.Add("good company");
        string boss = SupervisorService.PaceWord(r);
        if (boss != null) why.Add(boss);
        if (SupervisorTalks.PaceFactor(r) > 1f) why.Add("got a talking-to");
        return why.Count > 0 ? $"Work pace {pct}% ({string.Join(", ", why)})" : $"Work pace {pct}%";
    }

    private static bool HalIsPlaying()
    {
        var bot = GameCore.Diagnostics.PlaytestBot.Instance;
        return bot != null && bot.Running && !bot.ObserveOnly;
    }
}
