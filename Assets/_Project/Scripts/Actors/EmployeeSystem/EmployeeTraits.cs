using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A trait pair: every trait has a good side and a bad side, and a person holds one side of a pair.</summary>
public enum TraitPair { Overtime, Habit, Outlook, Stamina, Skin, Hours }

[Serializable]
public class TraitSlot
{
    public TraitPair pair;
    public bool good;
}

/// <summary>
/// Employee traits (Tad, 2026-12-10: "don't call them modifiers, they're traits"). Three per person, usually one good and
/// two bad. The MIDDLE one wavers with morale (good side at 60+, bad below 40). Good mood plus tenure slowly turns bad outer
/// traits good; at least one outer trait always stays bad. Numbers: Docs/Shifts_Morale_Traits_Design.md.
/// </summary>
public static class EmployeeTraits
{
    public const int WaveringSlot = 1;
    public const float WaverGoodAt = 60f;
    public const float WaverBadBelow = 40f;
    public const float GrowthMoodAt = 30f;
    public const int GrowthTenureDays = 10;
    public const float GrowthChancePerDay = 0.05f;

    private static readonly TraitPair[] AllPairs = (TraitPair[])Enum.GetValues(typeof(TraitPair));

    public static string Name(TraitPair p, bool good) => p switch
    {
        TraitPair.Overtime => good ? "Loves Overtime" : "Hates Overtime",
        TraitPair.Habit => good ? "Flexible" : "Creature of Habit",
        TraitPair.Outlook => good ? "Upbeat" : "Grumpy",
        TraitPair.Stamina => good ? "Tireless" : "Tires Easily",
        TraitPair.Skin => good ? "Thick Skinned" : "Sensitive",
        TraitPair.Hours => good ? "Homebody" : "Needs the Hours",
        _ => p.ToString(),
    };

    public static string Description(TraitPair p, bool good) => p switch
    {
        TraitPair.Overtime => good ? "Happy to stay late. Asking for overtime lifts their morale (up to 4 h)."
                                   : "Asking for overtime hurts twice as much, and they may refuse and go home.",
        TraitPair.Habit => good ? "Does not mind shifts outside their preferred hours or start times that move around."
                                : "Shifts outside their preferred hours and start times that move around hurt twice as much.",
        TraitPair.Outlook => good ? "Good days lift their mood more, bad days drag it less."
                                  : "Bad days drag their mood more, good days lift it less.",
        TraitPair.Stamina => good ? "Gets tired 25% slower." : "Gets tired 25% faster.",
        TraitPair.Skin => good ? "Morale knocks hurt 40% less." : "Morale knocks hurt 40% more.",
        TraitPair.Hours => good ? "Glad to be sent home early (+3 morale)." : "Hates being sent home early (-4 morale): they need the pay.",
        _ => "",
    };

    public static string Name(TraitSlot s) => s == null ? "" : Name(s.pair, s.good);

    /// <summary>Rolls traits and a shift preference the first time a record is seen (new hire or an older save).</summary>
    public static void EnsureRolled(EmployeeRecord r)
    {
        if (r == null) return;
        if (r.hireGameDay < 0) r.hireGameDay = GameWeek.Today;
        if (r.traitsRolled && r.traits != null && r.traits.Count == 3) return;

        r.traits = new List<TraitSlot>();
        var pool = new List<TraitPair>(AllPairs);
        for (int i = 0; i < 3; i++)
        {
            int k = UnityEngine.Random.Range(0, pool.Count);
            r.traits.Add(new TraitSlot { pair = pool[k] });
            pool.RemoveAt(k);
        }

        // 65% one good + two bad, 20% two good + one bad, 15% three bad. Good ones land on random slots.
        float roll = UnityEngine.Random.value;
        int goods = roll < 0.15f ? 0 : roll < 0.80f ? 1 : 2;
        var order = new List<int> { 0, 1, 2 };
        for (int i = 0; i < goods; i++)
        {
            int k = UnityEngine.Random.Range(0, order.Count);
            r.traits[order[k]].good = true;
            order.RemoveAt(k);
        }
        // The wavering middle trait starts on the side the current morale points to.
        if (r.morale >= WaverGoodAt) r.traits[WaveringSlot].good = true;
        else if (r.morale < WaverBadBelow) r.traits[WaveringSlot].good = false;

        float p = UnityEngine.Random.value;
        r.shiftPreference = p < 0.55f ? ShiftPreference.Days : p < 0.85f ? ShiftPreference.Nights : ShiftPreference.Either;
        r.moodBalance = UnityEngine.Random.Range(-10f, 10f);
        r.traitsRolled = true;
    }

    public static bool Has(EmployeeRecord r, TraitPair p, bool good)
    {
        if (r?.traits == null) return false;
        foreach (var t in r.traits) if (t != null && t.pair == p && t.good == good) return true;
        return false;
    }

    /// <summary>+1 loves overtime, -1 hates it, 0 neither.</summary>
    public static int OvertimeAttitude(EmployeeRecord r) =>
        Has(r, TraitPair.Overtime, true) ? 1 : Has(r, TraitPair.Overtime, false) ? -1 : 0;

    /// <summary>Multiplier on schedule-shape morale hits (off-preference shifts, moving start times): Flexible 0, Creature of Habit 2.</summary>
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

    /// <summary>The middle trait follows morale (hysteresis 40 / 60). Floats a note over the head when it flips.</summary>
    public static void UpdateWaver(EmployeeRecord r, EmployeeIdentity who)
    {
        if (r?.traits == null || r.traits.Count <= WaveringSlot) return;
        var slot = r.traits[WaveringSlot];
        bool want = slot.good;
        if (r.morale >= WaverGoodAt) want = true;
        else if (r.morale < WaverBadBelow) want = false;
        if (want == slot.good) return;
        slot.good = want;
        EmployeeMorale.Float(who, $"Now {Name(slot)}", want ? EmployeeMorale.UpColor : EmployeeMorale.DownColor);
        SystemsLogWindow.Log($"{r.employeeName} is {(want ? "in better spirits" : "in a slump")}: now {Name(slot)}.");
    }

    /// <summary>Once a game day: a happy long-timer may lose a bad trait, an unhappy one may lose a good one.
    /// At least one of the two outer traits always stays bad.</summary>
    public static void DailyGrowth(EmployeeRecord r, EmployeeIdentity who)
    {
        if (r?.traits == null || r.traits.Count != 3) return;
        int tenure = GameWeek.Today - r.hireGameDay;
        var outer = new List<TraitSlot> { r.traits[0], r.traits[2] };
        int badOuter = 0;
        foreach (var t in outer) if (!t.good) badOuter++;

        if (r.moodBalance >= GrowthMoodAt && tenure >= GrowthTenureDays && badOuter >= 2 && UnityEngine.Random.value < GrowthChancePerDay)
        {
            var t = outer[UnityEngine.Random.Range(0, 2)];
            t.good = true;
            EmployeeMorale.Float(who, $"New trait: {Name(t)}", EmployeeMorale.UpColor);
            SystemsLogWindow.Log($"{r.employeeName} has grown: no longer {Name(t.pair, false)}, now {Name(t)}.");
        }
        else if (r.moodBalance <= -GrowthMoodAt && badOuter < 2 && UnityEngine.Random.value < GrowthChancePerDay)
        {
            var goodOnes = outer.FindAll(x => x.good);
            if (goodOnes.Count == 0) return;
            var t = goodOnes[UnityEngine.Random.Range(0, goodOnes.Count)];
            t.good = false;
            EmployeeMorale.Float(who, $"New trait: {Name(t)}", EmployeeMorale.DownColor);
            SystemsLogWindow.LogWarning($"{r.employeeName} has soured: no longer {Name(t.pair, true)}, now {Name(t)}.");
        }
    }
}
