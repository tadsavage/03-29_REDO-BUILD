using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>How a supervisor leads. Every pair has a good and a bad side. Saved as numbers: append only.</summary>
public enum LeadPair { Teaching, Fairness, Temper, Backbone, Attention, Example }

[Serializable]
public class LeadTrait { public LeadPair pair; public bool good; }

/// <summary>Saved on a supervisor's <see cref="EmployeeRecord.lead"/>. Rolled the first time it is looked at.</summary>
[Serializable]
public class Leadership
{
    public bool rolled;
    public List<LeadTrait> traits = new();
    public LeadFocus focus;                 // what the player asked them to care about (step 3)
    // trouble (step 4), read through SupervisorTrouble. Days are game days, 0 = never.
    public List<BossComplaint> complaints = new();
    public int growthPair = -1;             // the LeadPair the player works on with them, and how far it is (0-100)
    public float growth;
    public int answerDay, courseDay, complaintDay, prankDay, turnedDay;
    public int bestUntilDay;                // warned: on best behaviour before this day
    public bool onBest;                     // ... which switches their bad sides off
    // what they are worth (ShiftCallService): warnings before a shift ended with work left, and what went out because of them
    public int warnings, savedOrders, savedMoney;
}

/// <summary>What one worker thinks of one supervisor, 0-100 each. Saved on the worker's <see cref="EmployeeRecord.bossOpinions"/>.</summary>
[Serializable]
public class BossOpinion
{
    public string boss;
    public float respect, fear;
    public float grudge;                    // 0-100 (step 4): complaints, pranks and in the end quitting
    public int complainedDay, hotDays;      // hotDays = midnights in a row with more than they can take
    public float turn;                      // how far this supervisor is with turning them around
    public int hours;                       // worked together today
}

/// <summary>
/// The numbers behind supervisors (docs/superpowers/specs/2026-12-24-supervisors-design.md, approved by Mr Savage), with no scene in them. Tested by SupervisorRulesTests.
/// Respect makes people work a little faster and lasts after the supervisor walks off. Fear only works while they are watched, and costs safety and fun.
/// The game side is <see cref="SupervisorService"/>.
/// </summary>
public static class SupervisorRules
{
    public const float StartRespect = 45f, StartFear = 20f;
    public const float Respected = 62f, Feared = 55f, Disliked = 32f;
    public const float PerHour = 1.2f;              // an hour on the same floor moves an opinion this far toward where it belongs
    public const int RespectLasts = 60, SlackAfter = 45;   // game minutes after the supervisor was last in sight

    public static readonly LeadPair[] AllPairs = (LeadPair[])Enum.GetValues(typeof(LeadPair));

    // ── traits ────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Two traits from two pairs. A level 1 applicant gets a good one 38% of the time, a level 5 one 70%. roll = numbers 0..1.</summary>
    public static void Roll(Leadership l, int skillLevel, Func<float> roll)
    {
        l.traits.Clear();
        int a = Mathf.Min(AllPairs.Length - 1, (int)(roll() * AllPairs.Length));
        int b = Mathf.Min(AllPairs.Length - 2, (int)(roll() * (AllPairs.Length - 1)));
        if (b >= a) b++;
        float good = GoodChance(skillLevel);
        l.traits.Add(new LeadTrait { pair = AllPairs[a], good = roll() < good });
        l.traits.Add(new LeadTrait { pair = AllPairs[b], good = roll() < good });
        l.rolled = true;
    }

    public static float GoodChance(int skillLevel) => 0.30f + 0.08f * Mathf.Clamp(skillLevel, 1, 5);

    public static bool Has(Leadership l, LeadPair p, bool good)
    {
        if (!good && l != null && l.onBest) return false;      // warned: for a few days nobody notices
        if (l?.traits != null) foreach (var t in l.traits) if (t != null && t.pair == p && t.good == good) return true;
        return false;
    }

    private static int Side(Leadership l, LeadPair p) => Has(l, p, true) ? 1 : Has(l, p, false) ? -1 : 0;
    private static float Pick(Leadership l, LeadPair p, float good, float bad) { int s = Side(l, p); return s > 0 ? good : s < 0 ? bad : 0f; }

    public static string Name(LeadPair p, bool good) => p switch
    {
        LeadPair.Teaching => good ? "Mentor" : "Know-It-All",
        LeadPair.Fairness => good ? "Fair" : "Plays Favorites",
        LeadPair.Temper => good ? "Cool Head" : "Hothead",
        LeadPair.Backbone => good ? "Straight Talker" : "Pushover",
        LeadPair.Attention => good ? "Eagle Eye" : "Always On The Phone",
        _ => good ? "Leads By Example" : "Clipboard Hero",
    };

    public static string Description(LeadPair p, bool good) => p switch
    {
        LeadPair.Teaching => good ? "Explains things. People make fewer mistakes with them around, and respect them for it."
                                  : "Explains things nobody asked about. Hard to respect.",
        LeadPair.Fairness => good ? "Same rules for everybody. The crew respects that."
                                  : "A few people get away with everything. The rest notice.",
        LeadPair.Temper => good ? "Never raises their voice. Nobody is afraid of them, and that is fine."
                                : "Yells in front of everyone. People fear them, and work fast only while they watch.",
        LeadPair.Backbone => good ? "Says it once, says it to your face. Respected."
                                  : "Hates conflict. Lets most small things slide, and the crew knows it.",
        LeadPair.Attention => good ? "Spots trouble from across the building."
                                   : "Sees only what happens right behind the phone.",
        _ => good ? "Never asks for anything they would not do themselves. People work harder for them."
                  : "Points at things with a pen. Has not lifted a box in years.",
    };

    public static string Describe(Leadership l)
    {
        if (l?.traits == null || l.traits.Count == 0) return "";
        var s = new List<string>();
        foreach (var t in l.traits) s.Add(Name(t.pair, t.good));
        return string.Join("  ·  ", s);
    }

    // ── what a worker ends up thinking ────────────────────────────────────────────────────────────────────

    /// <summary>Where respect settles. click -1..1 = how the two get along, favourite = one of the pets of somebody who plays favorites.</summary>
    public static float RespectTarget(Leadership l, int bossLevel, bool upbeat, bool grumpy, bool favourite, float click)
    {
        float r = StartRespect + (Mathf.Clamp(bossLevel, 1, 5) - 3) * 2f + click * 8f + (upbeat ? 6f : 0f) - (grumpy ? 6f : 0f);
        r += Pick(l, LeadPair.Teaching, 12f, -10f) + Pick(l, LeadPair.Temper, 8f, -10f) + Pick(l, LeadPair.Backbone, 9f, -9f)
           + Pick(l, LeadPair.Attention, 4f, -10f) + Pick(l, LeadPair.Example, 15f, -9f);
        r += Has(l, LeadPair.Fairness, false) ? (favourite ? 14f : -15f) : Pick(l, LeadPair.Fairness, 12f, 0f);
        return Mathf.Clamp(r, 0f, 100f);
    }

    public static float FearTarget(Leadership l, bool sensitive, bool thickSkinned, bool favourite, bool writtenUp)
    {
        float f = StartFear + (sensitive ? 14f : 0f) - (thickSkinned ? 12f : 0f) + (writtenUp ? 10f : 0f) - (favourite ? 10f : 0f);
        f += Pick(l, LeadPair.Teaching, -4f, 3f) + Pick(l, LeadPair.Temper, -10f, 34f) + Pick(l, LeadPair.Backbone, 5f, -14f)
           + Pick(l, LeadPair.Attention, 10f, -8f) + Pick(l, LeadPair.Fairness, -3f, 5f);
        return Mathf.Clamp(f, 0f, 100f);
    }

    public static void Toward(BossOpinion o, float respect, float fear, float hours = 1f)
    {
        o.respect = Mathf.Clamp(Mathf.MoveTowards(o.respect, respect, PerHour * hours), 0f, 100f);
        o.fear = Mathf.Clamp(Mathf.MoveTowards(o.fear, fear, PerHour * hours), 0f, 100f);
    }

    public static void Change(BossOpinion o, float respect, float fear)
    {
        o.respect = Mathf.Clamp(o.respect + respect, 0f, 100f);
        o.fear = Mathf.Clamp(o.fear + fear, 0f, 100f);
        TroubleRules.AddGrudge(o, TroubleRules.GrudgeFor(respect));
    }

    /// <summary>Being told off, seen from the person it happens to: (respect, fear).</summary>
    public static (float respect, float fear) ToldOff(Leadership l) =>
        Has(l, LeadPair.Temper, false) ? (-6f, 12f) : Has(l, LeadPair.Temper, true) || Has(l, LeadPair.Fairness, true) ? (1f, 3f) : (-1f, 5f);

    /// <summary>Getting away with it: nice, but nobody respects it.</summary>
    public static (float respect, float fear) LetGo => (-1.5f, -4f);

    /// <summary>The chance this supervisor looks away from a SMALL thing.</summary>
    public static float LetGoChance(Leadership l, bool favourite) =>
        favourite && Has(l, LeadPair.Fairness, false) ? 0.9f : Has(l, LeadPair.Backbone, false) ? 0.6f : 0f;

    // ── what it does to the work ──────────────────────────────────────────────────────────────────────────

    public static float SightMeters(Leadership l) => HrRules.SeeMeters * Pick(l, LeadPair.Attention, 1.5f, 0.55f) switch { 0f => 1f, var x => x };

    private static float RespectPace(BossOpinion o, bool example) =>
        o.respect >= 50f ? Mathf.InverseLerp(50f, 90f, o.respect) * (example ? 0.08f : 0.05f) : -0.04f * Mathf.InverseLerp(Disliked, 5f, o.respect);

    /// <summary>Pace while the supervisor is in sight. No opinion = 1.</summary>
    public static float NearPace(BossOpinion o, bool example) =>
        o == null ? 1f : 1f + RespectPace(o, example) + 0.10f * Mathf.InverseLerp(35f, 90f, o.fear);

    /// <summary>Pace this many game minutes after the supervisor was last in sight: respect fades slowly, fear is gone at once.</summary>
    public static float AfterPace(BossOpinion o, bool example, float minutes) =>
        o == null || minutes >= RespectLasts ? 1f : 1f + RespectPace(o, example) * (1f - minutes / RespectLasts);

    /// <summary>On the chance to wander off. Watched = nobody dares; feared and gone = "finally".</summary>
    public static float SlackFactor(BossOpinion o, bool inSight, float minutesGone)
    {
        if (o == null) return 1f;
        if (inSight) return 0.25f;
        if (o.respect >= Respected && minutesGone < RespectLasts) return 0.5f;
        return o.fear >= Feared && minutesGone < SlackAfter ? 2f : 1f;
    }

    public static float MistakeFactor(BossOpinion o, bool mentor, bool inSight) => o == null || !inSight ? 1f : (mentor ? 0.6f : 1f) * (o.fear >= Feared ? 1.3f : 1f);

    /// <summary>On how fast the accident risk fills: people who hurry because they are scared get hurt.</summary>
    public static float RiskFactor(BossOpinion o, bool inSight) => o == null || !inSight ? 1f : 1f + 0.25f * Mathf.InverseLerp(Feared, 90f, o.fear);

    /// <summary>An hour in which they had this supervisor around: (Appreciated, Safe, Fun).</summary>
    public static (float appreciated, float safe, float fun) HourFeels(BossOpinion o) =>
        o == null ? (0f, 0f, 0f) : (o.respect >= Respected ? 0.6f : o.respect < Disliked ? -0.4f : 0f, o.fear >= Feared ? -0.6f : 0f, o.fear >= Feared ? -0.4f : 0f);

    public static string OpinionWord(float respect, float fear) =>
        respect >= Respected ? (fear >= Feared ? "Tough but respected" : "Looks up to them")
        : fear >= Feared ? (respect < Disliked ? "Hates and fears them" : "Scared of them")
        : respect < Disliked ? "No respect at all" : respect < StartRespect ? "Not impressed" : "They're all right";
}
