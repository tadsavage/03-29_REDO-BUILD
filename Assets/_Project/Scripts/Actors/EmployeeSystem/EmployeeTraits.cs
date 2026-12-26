using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A trait pair: every trait has a good side and a bad side, and a person holds one side of a pair. Saved as numbers: append only.
/// The first six are from 2026-12-10; names, texts, icons and numbers of all of them: <see cref="TraitRules"/>.</summary>
public enum TraitPair
{
    Overtime, Habit, Outlook, Stamina, Skin, Hours,
    Learning, Clock, Safety, Care, Pay, Cold, Stomach, Fists, Talk, Snacks, Jokes, Tidy, Honesty, Rats, Bladder, Phone, Luck,
    Machines, Fame, Coffee, Bones,   // rare: only the wheel has these
}

[Serializable]
public class TraitSlot
{
    public TraitPair pair;
    public bool good;
}

/// <summary>
/// Who somebody is (Tad, 2026-12-10: "don't call them modifiers, they're traits"; reworked 2026-12-26). Two or three when they apply, five at most. The bonus wheel
/// (<see cref="TraitWheel"/>) and what happens to them (<see cref="TraitLife"/>) change them; mood no longer does. People from older saves keep their three.
/// </summary>
public static class EmployeeTraits
{
    public static string Name(TraitPair p, bool good) => TraitRules.Name(p, good);
    public static string Description(TraitPair p, bool good) => TraitRules.Text(p, good);
    public static string Name(TraitSlot s) => s == null ? "" : Name(s.pair, s.good);

    /// <summary>For somebody who works here: traits when they have none yet, and their first day.</summary>
    public static void EnsureRolled(EmployeeRecord r)
    {
        if (r == null) return;
        if (r.hireGameDay < 0) r.hireGameDay = GameWeek.Today;
        EnsureTraits(r);
    }

    /// <summary>Also for applicants.</summary>
    public static void EnsureTraits(EmployeeRecord r)
    {
        if (r == null) return;
        if (r.traitsRolled && TraitRules.Clean(r.traits)) return;
        r.traits = TraitRules.Roll(SurveyService.HiringScore, () => UnityEngine.Random.value);
        r.safety = TraitRules.Safety(r.safety, Has(r, TraitPair.Safety, true), Has(r, TraitPair.Safety, false));
        if (!r.traitsRolled)
        {
            float p = UnityEngine.Random.value;
            r.shiftPreference = p < 0.55f ? ShiftPreference.Days : p < 0.85f ? ShiftPreference.Nights : ShiftPreference.Either;
            r.moodBalance = UnityEngine.Random.Range(-10f, 10f);
        }
        r.traitsRolled = true;
    }

    public static bool Has(EmployeeRecord r, TraitPair p, bool good)
    {
        if (r?.traits == null) return false;
        foreach (var t in r.traits) if (t != null && t.pair == p && t.good == good) return true;
        return false;
    }

    /// <summary>+1 is happy with overtime, -1 hates it, 0 neither.</summary>
    public static int OvertimeAttitude(EmployeeRecord r) =>
        Has(r, TraitPair.Overtime, true) ? 1 : Has(r, TraitPair.Overtime, false) ? -1 : 0;

    /// <summary>Multiplier on schedule-shape morale hits (off-preference shifts, moving start times): Shift Anchor 0, Creature of Habit 2.</summary>
    public static float HabitFactor(EmployeeRecord r) =>
        Has(r, TraitPair.Habit, true) ? 0f : Has(r, TraitPair.Habit, false) ? 2f : 1f;

    public static float MoodGainFactor(EmployeeRecord r) =>
        Has(r, TraitPair.Outlook, true) ? 1.5f : Has(r, TraitPair.Outlook, false) ? 0.5f : 1f;

    public static float MoodLossFactor(EmployeeRecord r) =>
        Has(r, TraitPair.Outlook, true) ? 0.5f : Has(r, TraitPair.Outlook, false) ? 1.5f : 1f;

    public static float FatigueFactor(EmployeeRecord r) =>
        Has(r, TraitPair.Stamina, true) ? 0.75f : Has(r, TraitPair.Stamina, false) ? 1.25f : 1f;

    public static float MoraleLossFactor(EmployeeRecord r) =>
        Has(r, TraitPair.Skin, true) ? 0.6f : Has(r, TraitPair.Skin, false) ? 1.4f : 1f;

    /// <summary>Extra morale when sent home early: Homebody +3, Needs the Hours -4.</summary>
    public static float SendHomeBonus(EmployeeRecord r) =>
        Has(r, TraitPair.Hours, true) ? 3f : Has(r, TraitPair.Hours, false) ? -4f : 0f;
}
