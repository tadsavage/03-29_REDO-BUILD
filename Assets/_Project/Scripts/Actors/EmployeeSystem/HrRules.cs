using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What somebody can be written up for. Saved as numbers: append only.</summary>
public enum Infraction { Late, NoShow, Reckless, HurtCoworker, Inaccurate, Slacking, Harassment, Fighting, Theft }

/// <summary>The steps of the ladder. Saved as numbers: append only.</summary>
public enum HrStep { None, Verbal, Written, WrittenTwo, Final, Termination }

public enum HrMood { Sorry, Sad, Angry, Funny, Blaming, Crying }

/// <summary>One sheet in somebody's HR file (2026-12-23).</summary>
[Serializable]
public class WriteUp
{
    public int day, minute;            // when it happened
    public Infraction what;
    public HrStep step;                // set when the meeting ends
    public string detail;              // "28 minutes late for the 08:00 shift."
    public string comment;             // in their own words
    public string hrName, by;          // who signed for the company, who saw it
    public HrMood mood;
    public bool open = true;           // still has to see HR
    public bool letOff;                // the boss tore it up
    public bool sentHome;              // HR was not there: went home over it once
    public bool soft;                  // a Smooth Talker: ends a step lower
}

/// <summary>Saved on <see cref="EmployeeRecord.hr"/>.</summary>
[Serializable]
public class HrFile
{
    public HrStep step;                // where they stand now
    public int stepDay;                // the day of the last write-up or step off
    public List<WriteUp> sheets = new();
    public long rolledShift = -1;      // the shift start that was already rolled for late / no-show
    public long lateShift = -1;        // a late or missed shift that has not come to light yet
    public int lateMinutes;            // -1 = not coming
    public List<string> saidNo = new();   // guids of people who turned them down, one entry per time
    public bool likeRolled;
    public float liked;                // likability 0-100
}

public enum BossCall { Sign, LetOff, Harder }

/// <summary>
/// The numbers behind HR, write-ups and likability, with no scene in them (docs/superpowers/specs/2026-12-23-hr-discipline-romance-design.md,
/// approved by Mr Savage). Tested and simulated by HrRulesTests. The game side is <see cref="HrService"/>.
/// </summary>
public static class HrRules
{
    public const float SeeMeters = 15f;
    public const int CleanDays = 14, ScaredDays = 7;
    public const float ScaredFactor = 0.4f;         // written up in the last week: far more careful
    public const int GapMinutes = 60;               // between two meetings
    public const int WaitDays = 2;                  // HR never there: the paper is signed on the floor after this long

    // ── coming in ─────────────────────────────────────────────────────────────────────────────────────────

    public static float LateChance(float morale, float fatigue, bool scared) =>
        (0.008f + 0.06f * Mathf.InverseLerp(50f, 10f, morale) + 0.03f * Mathf.InverseLerp(50f, 100f, fatigue)) * (scared ? ScaredFactor : 1f);

    public static float NoShowChance(float morale, float fatigue, bool scared) =>
        (0.0015f + 0.02f * Mathf.InverseLerp(45f, 10f, morale) + 0.005f * Mathf.InverseLerp(70f, 100f, fatigue)) * (scared ? ScaredFactor : 1f);

    /// <summary>12 to 90 minutes; at most 30 when nobody else can do their job.</summary>
    public static int LateMinutes(float roll, bool alone) => Mathf.RoundToInt(Mathf.Lerp(12f, alone ? 30f : 90f, roll * roll));

    /// <param name="factor">Level and traits (TraitEffects.Late); 0 = always there. However bad it gets, both together stay under <see cref="TraitRules.MostPerShift"/>.</param>
    /// <summary>0 = on time, -1 = not coming, else minutes late. Nobody stays away who is the only one for the job.</summary>
    public static int RollShift(float morale, float fatigue, bool scared, bool alone, float extraNoShow, float roll, float size, float factor = 1f)
    {
        if (factor <= 0f) return 0;
        float gone = alone ? 0f : Mathf.Min(TraitRules.MostPerShift, NoShowChance(morale, fatigue, scared) * factor + extraNoShow);
        if (roll < gone) return -1;
        return roll < Mathf.Min(Mathf.Max(gone, TraitRules.MostPerShift), gone + LateChance(morale, fatigue, scared) * factor) ? LateMinutes(size, alone) : 0;
    }

    // ── on the floor, per hour worked ─────────────────────────────────────────────────────────────────────

    /// <summary>A wrong case, a wrong label. Only on paper: stock and orders are not touched.</summary>
    public static float MistakeChance(float morale, float fatigue, int level, bool scared) =>
        (0.006f + 0.012f * Mathf.InverseLerp(60f, 100f, fatigue) + 0.012f * Mathf.InverseLerp(45f, 10f, morale)) * GrowthRules.Mistakes(level) * (scared ? ScaredFactor : 1f);

    /// <summary>Wanders off between two jobs for a while.</summary>
    public static float SlackChance(float morale, bool scared) => (0.002f + 0.03f * Mathf.InverseLerp(50f, 15f, morale)) * (scared ? ScaredFactor : 1f);
    public const int SlackMinutes = 12;

    /// <summary>A supervisor who sees somebody work with a high risk gauge says something about it.</summary>
    public static float RecklessChance(float risk, bool scared) => (risk >= AccidentRules.Red ? 0.12f : risk >= AccidentRules.Amber ? 0.05f : 0f) * (scared ? ScaredFactor : 1f);

    /// <summary>Turned down this often by the same person and still trying: that is no longer flirting.</summary>
    public const int NoMeansNo = 2;

    // ── the ladder ────────────────────────────────────────────────────────────────────────────────────────

    public static HrStep StartsAt(Infraction i) => i switch
    {
        Infraction.NoShow or Infraction.HurtCoworker or Infraction.Harassment => HrStep.Written,
        Infraction.Fighting or Infraction.Theft => HrStep.Final,
        _ => HrStep.Verbal,
    };

    /// <summary>One step up from where they stand, but never softer than this infraction deserves.</summary>
    public static HrStep Next(HrStep now, Infraction i) => (HrStep)Mathf.Min((int)HrStep.Termination, Mathf.Max((int)StartsAt(i), (int)now + 1));

    /// <summary>The step a sheet leads to; a soft one a step less, but never less than a verbal warning.</summary>
    public static HrStep Next(HrStep now, Infraction i, bool soft) => soft ? (HrStep)Mathf.Max((int)HrStep.Verbal, (int)Next(now, i) - 1) : Next(now, i);

    public static HrStep Harder(HrStep s) => (HrStep)Mathf.Min((int)HrStep.Termination, (int)s + 1);

    /// <summary>Two clean weeks take one step off. True when it did.</summary>
    public static bool Forgive(HrFile f, int day)
    {
        if (f.step == HrStep.None || f.step == HrStep.Termination || day - f.stepDay < CleanDays) return false;
        f.step--; f.stepDay = day;
        return true;
    }

    public static bool Scared(HrFile f, int day)
    {
        if (f != null)
            for (int i = f.sheets.Count - 1; i >= 0; i--)
                if (!f.sheets[i].open && !f.sheets[i].letOff && day - f.sheets[i].day <= ScaredDays) return true;
        return false;
    }

    public static string Name(HrStep s) => s switch
    {
        HrStep.Verbal => "Verbal warning", HrStep.Written => "Written warning", HrStep.WrittenTwo => "Written warning, level 2",
        HrStep.Final => "Final warning", HrStep.Termination => "Termination", _ => "Clean",
    };

    public static string Name(Infraction i) => i switch
    {
        Infraction.Late => "Late for work", Infraction.NoShow => "No call, no show", Infraction.Reckless => "Unsafe work", Infraction.HurtCoworker => "Hurt a coworker",
        Infraction.Inaccurate => "Careless mistake", Infraction.Slacking => "Slacking off", Infraction.Harassment => "Sexual harassment", Infraction.Theft => "Stealing", _ => "Fighting",
    };

    // ── in the meeting ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>How they take it. Good morale = sorry or joking, bad morale = angry, blaming or tears.</summary>
    public static HrMood Mood(float morale, bool touchy, bool thick, bool upbeat, bool grumpy, float roll)
    {
        float low = Mathf.InverseLerp(65f, 20f, morale);
        float sorry = 3f * (1f - low) + 0.4f, funny = 1.6f * (1f - low) + 0.5f + (upbeat ? 1.2f : 0f) + (thick ? 0.6f : 0f);
        float sad = 0.7f + low * 0.6f, angry = 0.3f + 2.6f * low + (grumpy ? 1.4f : 0f), blame = 0.6f + 1.4f * low + (grumpy ? 0.4f : 0f), cry = 0.15f + 0.4f * low + (touchy ? 1.2f : 0f);
        if (thick) { sad *= 0.4f; cry = 0f; }
        roll *= sorry + funny + sad + angry + blame + cry;
        if ((roll -= sorry) < 0f) return HrMood.Sorry;
        if ((roll -= funny) < 0f) return HrMood.Funny;
        if ((roll -= sad) < 0f) return HrMood.Sad;
        if ((roll -= angry) < 0f) return HrMood.Angry;
        return (roll -= blame) < 0f ? HrMood.Blaming : HrMood.Crying;
    }

    public static float QuitAtDeskChance(float morale, HrMood mood) => morale >= 25f ? 0f : (morale < 15f ? 0.4f : 0.2f) * (mood == HrMood.Angry ? 1.5f : mood == HrMood.Sorry ? 0.3f : 1f);

    /// <summary>What the paper does to them: (Appreciated, mood meter).</summary>
    public static (float appreciated, float mood) Sting(HrStep s, BossCall call) =>
        call == BossCall.LetOff ? (8f, 3f) : (-(2f + (int)s * 1.5f) * (call == BossCall.Harder ? 2f : 1f), -(2f + (int)s * 2.5f));

    /// <summary>What everybody else who was written up lately feels about a favourite.</summary>
    public const float FavouriteHit = -4f, TooHardHit = -1.5f;

    // ── likability ────────────────────────────────────────────────────────────────────────────────────────

    public static float RollLiked(bool upbeat, bool grumpy, bool touchy, float a, float b) =>
        Mathf.Clamp(52f + (upbeat ? 14f : 0f) - (grumpy ? 14f : 0f) - (touchy ? 4f : 0f) + (a + b - 1f) * 34f, 8f, 95f);

    public static float LikedChange(Infraction i) => i switch
    {
        Infraction.NoShow => -4f, Infraction.HurtCoworker => -12f, Infraction.Harassment => -14f, Infraction.Fighting => -6f, Infraction.Theft => -10f, Infraction.Slacking => -3f, Infraction.Late => -1f, _ => 0f,
    };

    /// <summary>Per day: cheerful people are easier to like, sour ones wear everybody out.</summary>
    public static float LikedDaily(float morale) => morale >= 70f ? 0.7f : morale < 30f ? -0.7f : 0f;

    public enum Crowd { Cheers, Watches, Angry, Protests }
    public static Crowd CrowdFor(float liked) => liked < 35f ? Crowd.Cheers : liked <= 65f ? Crowd.Watches : liked <= 85f ? Crowd.Angry : Crowd.Protests;
    public static (float morale, float fun) CrowdEffect(Crowd c) => c switch { Crowd.Cheers => (3f, 5f), Crowd.Angry => (-4f, -6f), Crowd.Protests => (-7f, -10f), _ => (0f, 0f) };

    public static string LikedWord(float v) => v < 20f ? "Can't stand them" : v < 35f ? "Unpopular" : v <= 65f ? "Gets along" : v <= 85f ? "Popular" : "Everybody's favorite";
}
