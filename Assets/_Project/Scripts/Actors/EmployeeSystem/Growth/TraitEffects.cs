using UnityEngine;

/// <summary>
/// The one place that turns the newer traits into factors (2026-12-26): what a trait touches multiplies by this. Numbers here, texts in <see cref="TraitRules"/>.
/// Everything is 1 (or false) in HAL blocks. The six pairs of 2026-12-10 are in <see cref="EmployeeTraits"/>; traits that DO something: <see cref="TraitLife"/>.
/// </summary>
public static class TraitEffects
{
    public const float LegendMeters = 10f, LegendShare = 0.20f;

    public static bool On(EmployeeRecord r, TraitPair p, bool good) => r != null && GrowthService.Active && EmployeeTraits.Has(r, p, good);
    private static float Of(EmployeeRecord r, TraitPair p, float good, float bad) => On(r, p, true) ? good : On(r, p, false) ? bad : 1f;

    // ── coming in, standing around, mistakes ──
    public static float Late(EmployeeRecord r) => GrowthService.Active ? TraitRules.Late(r.skillLevel) * Of(r, TraitPair.Clock, 0f, 3f) : 1f;
    public static float SlackPerHour(EmployeeRecord r, float chance) => GrowthService.Active ? Mathf.Min(TraitRules.MostPerHour, chance * TraitRules.Slack(r.skillLevel) * Of(r, TraitPair.Phone, 0.5f, 2f)) : chance;
    public static float Mistakes(EmployeeRecord r) => Of(r, TraitPair.Care, 0.5f, 2f);

    // ── work ──
    public static float Pace(EmployeeRecord r) => Of(r, TraitPair.Safety, 1f, 1.04f);
    public static float Wear(EmployeeRecord r) => Of(r, TraitPair.Machines, 0.1f, 1.5f);

    /// <summary>Their own head, and a Local Legend close by.</summary>
    public static float Learn(EmployeeRecord r)
    {
        float k = Of(r, TraitPair.Learning, 1.5f, 0.75f);
        if (!GrowthService.Active || EmployeeRegistry.Instance == null) return k;
        EmployeeIdentity me = null;
        foreach (var o in EmployeeRegistry.Instance.All)
        {
            if (o == null || o.Record == r || !On(o.Record, TraitPair.Fame, true) || !HrService.OnTheClock(o)) continue;
            me ??= EmployeeRegistry.Instance.GetByGuid(r.employeeGuid);
            if (me != null && SameFloor.Distance(me.transform.position, o.transform.position) <= LegendMeters) return k * (1f + LegendShare);
        }
        return k;
    }

    // ── body ──
    public static float Risk(EmployeeRecord r) => Of(r, TraitPair.Safety, 0.75f, 1.25f) * Of(r, TraitPair.Bones, 1f, 1.5f);
    public static AccidentSeverity Size(EmployeeRecord r, AccidentSeverity s) => TraitRules.Size(s, On(r, TraitPair.Luck, true), On(r, TraitPair.Bones, true));
    public static float Coffee(EmployeeRecord r, float relief) => On(r, TraitPair.Coffee, true) ? AccidentRules.CoffeeRelief(0) : On(r, TraitPair.Coffee, false) ? 0f : relief;
    /// <summary>What the hours in rooms under 36 F do to a day's tiredness: nothing at all for most people, those hours do not count for a Human Thermometer, half again for Always Cold.</summary>
    public static float Cold(EmployeeRecord r, int workedMinutes)
    {
        float share = workedMinutes <= 0 || r?.growth == null ? 0f : Mathf.Clamp01(r.growth.coldMinutes / workedMinutes);
        return share <= 0f ? 1f : Of(r, TraitPair.Cold, 1f - share, 1f + 0.5f * share);
    }
    public static float Stomach(EmployeeRecord r) => Of(r, TraitPair.Stomach, 0f, 2f);
    public static float RestroomGap(EmployeeRecord r) => Of(r, TraitPair.Bladder, 2f, 0.5f);
    /// <summary>How much litter they leave, 1 = normal (sanitation part 1).</summary>
    public static float Litter(EmployeeRecord r) => Of(r, TraitPair.Tidy, 0.3f, 2.5f) * Of(r, TraitPair.Safety, 1f, 2.5f);
    public static float Clogs(EmployeeRecord r) => Of(r, TraitPair.Tidy, 0f, 2f);

    // ── people and luck ──
    public static float RaiseGap(EmployeeRecord r) => Of(r, TraitPair.Pay, 2f, 0.5f);
    public static float Praise(EmployeeRecord r) => Of(r, TraitPair.Pay, 2f, 1f);
    public static float Love(EmployeeRecord r) => Of(r, TraitPair.Talk, 1.5f, 1f);
    public static float VendingSticks(EmployeeRecord r, float chance) => On(r, TraitPair.Luck, false) ? 0.5f : chance;
    /// <summary>Smooth Talker: one sheet in three ends a step lower than it should.</summary>
    public static bool TalksItDown(EmployeeRecord r) => On(r, TraitPair.Talk, true) && Random.value < 1f / 3f;
    /// <summary>A shouting match that a Hothead turns into a fist fight: together with the usual chance exactly twice as likely.</summary>
    public static bool SwingsFirst(params EmployeeIdentity[] who)
    {
        foreach (var e in who) if (e != null && On(e.Record, TraitPair.Fists, false)) return Random.value < RomanceRules.FistChance / (1f - RomanceRules.FistChance - RomanceRules.GunChance);
        return false;
    }
}
