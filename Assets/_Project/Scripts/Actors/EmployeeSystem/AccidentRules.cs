using UnityEngine;

public enum AccidentSeverity { Minor, Moderate, Serious, LostLimb, Fatal }

/// <summary>
/// The numbers behind the RISK gauge (0-100) and accidents, with no scene in them so they can be tested.
/// Design: docs/superpowers/specs/2026-12-22-accidents-design.md (approved by Mr Savage 2026-12-22).
/// </summary>
public static class AccidentRules
{
    public const float MissedBreak = 5f, Break = 25f, LieDown = 50f, NightOff = 60f, CrewCareful = 30f;
    public const float Amber = 70f, Red = 90f;
    public const int CoffeeMinutes = 10, LieDownMinutes = 60;

    /// <summary>Risk one hour of work adds.</summary>
    public static float HourGain(float fatigue, float morale, float safety, bool onMachine, bool overtime)
    {
        float gain = 4f + Mathf.InverseLerp(50f, 100f, fatigue) * 8f;
        if (morale < 40f) gain += 2f;
        if (onMachine) gain += 1.5f;
        if (overtime) gain *= 1.5f;
        return gain * Mathf.Lerp(1.3f, 0.7f, Mathf.Clamp01(safety / 100f));
    }

    /// <summary>The safety stat (0-100, high = careful) is shown as a tag, not a bar (Mr Savage, 2026-12-22): it hardly ever moves.</summary>
    public const float CarelessBelow = 40f, CarefulFrom = 75f;
    public const string SafetyFirst = "Safety First", CutsCorners = "Cuts Corners";

    /// <summary>"Careless", "Careful" or null for the people in between.</summary>
    public static string CareTag(float safety) => safety < CarelessBelow ? "Careless" : safety >= CarefulFrom ? "Careful" : null;

    public const string CarelessTip = "Careless: their risk of an accident fills faster while they work.";
    public const string CarefulTip = "Careful: their risk of an accident fills slower while they work.";

    /// <summary>The safety an applicant really has: a "Safety First" person is always a careful one.</summary>
    public static float SafetyFor(string strength, float rolled) =>
        strength == SafetyFirst ? Mathf.Lerp(80f, 95f, Mathf.InverseLerp(20f, 95f, rolled)) : rolled;

    /// <summary>Chance of an accident in one hour of work at this risk.</summary>
    public static float ChancePerHour(float risk) =>
        risk >= 100f ? 0.25f : risk >= Red ? 0.10f : risk >= Amber ? 0.03f : 0f;

    /// <summary>One roll per hour worked. A clock jump of more than two hours (a night skipped) never rolls: no burst of accidents after it.</summary>
    public static bool HourWorked(ref int minutesSinceRoll, int minutesWorked, long clockStep)
    {
        if (clockStep > 120) { minutesSinceRoll = 0; return false; }
        minutesSinceRoll += minutesWorked;
        if (minutesSinceRoll < 60) return false;
        minutesSinceRoll %= 60;
        return true;
    }

    public static AccidentSeverity Pick(float roll01) =>
        roll01 < 0.6f ? AccidentSeverity.Minor : roll01 < 0.89f ? AccidentSeverity.Moderate : roll01 < 0.98f ? AccidentSeverity.Serious
        : roll01 < 0.995f ? AccidentSeverity.LostLimb : AccidentSeverity.Fatal;

    /// <summary>A lost limb: half of them never work again.</summary>
    public const float OutForGoodChance = 0.5f;

    /// <summary>Bad food in the break room: one roll per break, whatever the risk gauge says. A party means pizza.</summary>
    public static float FoodChance(bool party) => party ? 0.01f : 0.003f;
    public static AccidentSeverity PickFood(float roll01) => roll01 < 0.6f ? AccidentSeverity.Minor : AccidentSeverity.Moderate;

    public static (int days, int cost, float crewMorale) Outcome(AccidentSeverity s) => s switch
    {
        AccidentSeverity.Minor => (0, 500, -2f),
        AccidentSeverity.Moderate => (2, 2500, -4f),
        AccidentSeverity.Serious => (4, 10000, -8f),
        AccidentSeverity.LostLimb => (10, 25000, -12f),   // days only count for the half who come back
        _ => (1, 150000, -15f)
    };

    /// <summary>Risk a coffee takes off, given the cups already had this shift.</summary>
    public static float CoffeeRelief(int cupsThisShift, int extra = 0) => cupsThisShift <= 0 ? 15f : cupsThisShift <= 1 + extra ? 8f : 0f;
}
