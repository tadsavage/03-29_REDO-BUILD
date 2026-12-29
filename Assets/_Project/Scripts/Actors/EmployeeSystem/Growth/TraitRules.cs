using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What became of a trait that life wanted to hand out.</summary>
public enum TraitChange { Nothing, Added, Flipped }

/// <summary>
/// Every name, text and number of the traits, without any scene (docs/superpowers/specs/2026-12-26-employee-skills-round2-design.md, approved by Mr Savage).
/// A new pair = one value at the end of <see cref="TraitPair"/> + one line in <see cref="Book"/> + two lines in ApplicantPitch + where it works (<see cref="TraitEffects"/>).
/// A text may only say what really happens.
/// </summary>
public static class TraitRules
{
    public sealed class Entry
    {
        public readonly string icon, good, goodText, bad, badText; public readonly bool rare;
        public Entry(string icon, string good, string goodText, string bad, string badText, bool rare = false) { this.icon = icon; this.good = good; this.goodText = goodText; this.bad = bad; this.badText = badText; this.rare = rare; }
    }

    /// <summary>In the order of <see cref="TraitPair"/>.</summary>
    public static readonly Entry[] Book =
    {
        new("moon", "Overtime Vampire", "Happy to stay late: overtime lifts morale.", "Hates Overtime", "Overtime hurts twice as much. May refuse and go home."),
        new("loop", "Shift Anchor", "Any hours, any day, no complaints.", "Creature of Habit", "Odd shifts and moving start times hurt twice as much."),
        new("face", "Upbeat", "Good days count more, bad days less.", "Grumpy", "Bad days count more, good days less."),
        new("battery", "Tireless", "Gets tired 25% slower.", "Tires Easily", "Gets tired 25% faster."),
        new("shield", "Thick Skinned", "Morale knocks hurt 40% less.", "Sensitive", "Morale knocks hurt 40% more."),
        new("house", "Homebody", "Glad to be sent home early.", "Needs the Hours", "Hates being sent home early: rent is due."),
        new("book", "Fast Learner", "Gains 50% more experience.", "Thick as a Pallet", "Gains 25% less experience."),
        new("clock", "Human Timeclock", "Never late, never a no-show.", "Always Late", "Late three times as often. The bus, the dog, the moon."),
        new("hat", "Safety First", "Accident risk fills 25% slower.", "Cuts Corners", "Risk fills 25% faster and litters, but works 4% faster."),
        new("eye", "Detail Oriented", "Half the mistakes.", "Butterfingers", "Twice the mistakes."),
        new("coin", "Company Man", "Praise counts double. Asks for raises half as often.", "Always Broke", "Asks for a raise twice as often."),
        new("snow", "Human Thermometer", "The freezer does not tire them.", "Always Cold", "Cold rooms tire them 50% more. Has opinions about the thermostat."),
        new("stink", "Iron Stomach", "Rot and floods? Keeps eating the sandwich.", "Weak Stomach", "Turns green twice as fast."),
        new("shake", "Peacemaker", "Fights near them fizzle out half the time.", "Hothead", "Twice as likely to swing first."),
        new("talk", "Smooth Talker", "Better luck in HR and in love.", "No Filter", "Says it out loud. Morale around them drops a little."),
        new("donut", "Snack Smuggler", "Brings donuts once a week: +2 morale for everybody.", "Snack Thief", "Somebody's lunch is gone. Again. -1 morale for one person a day."),
        new("mic", "Breakroom Comedian", "Breaks with them lift Fun. Terrible jokes.", "Drama Queen", "Breaks with them lower Appreciated. Heard something about you."),
        new("broom", "Neat Freak", "Never clogs a toilet and hardly drops trash. Wipes the seat, too.", "Slob", "Clogs toilets twice as often and litters. Leaves it for you."),
        new("bag", "Honest", "Never steals, and tells you who does.", "Sticky Fingers", "A case goes missing now and then."),
        new("rat", "Rat Whisperer", "Not scared, and catches one now and then.", "Scared of Rats", "Sees a rat, screams, gone for ten minutes."),
        new("loo", "Iron Bladder", "Half as many restroom trips.", "Tiny Bladder", "Twice as many restroom trips."),
        new("phone", "Head Down", "Slacks off half as often.", "Phone Zombie", "Slacks off twice as often. It was one video."),
        new("dice", "Lucky", "Accidents come out one size smaller.", "Cursed", "The vending machine jams on them every other time."),
        new("wrench", "Forklift Whisperer", "Machines take almost no damage under them.", "Poltergeist", "Machines wear out 50% faster under them.", true),
        new("cup", "Local Legend", "Everybody near them gains 20% more experience.", "Main Character", "Stops twice a shift to tell the story. All of it.", true),
        new("coffee", "Golden Thermos", "Coffee always works at full strength.", "Decaf", "Coffee does nothing. Nobody has told them.", true),
        new("bone", "Unbreakable", "Cannot be badly hurt.", "Walking OSHA Violation", "Risk fills 50% faster. The hat is on backwards.", true),
    };

    public static Entry Of(TraitPair p) => Book[Mathf.Clamp((int)p, 0, Book.Length - 1)];
    public static string Name(TraitPair p, bool good) => good ? Of(p).good : Of(p).bad;
    public static string Text(TraitPair p, bool good) => good ? Of(p).goodText : Of(p).badText;
    public static bool Rare(TraitPair p) => Of(p).rare;

    // ── who has what ──────────────────────────────────────────────────────────────────────────────────────

    public const int Most = 5;

    /// <summary>One good, one bad, and half the applicants a third one that follows the survey score (-1 = no survey counts right now).</summary>
    public static List<TraitSlot> Roll(int score, Func<float> rnd)
    {
        var l = new List<TraitSlot>();
        l.Add(new TraitSlot { pair = Draw(l, null, false, rnd), good = true });
        l.Add(new TraitSlot { pair = Draw(l, null, false, rnd), good = false });
        if (rnd() < 0.5f) l.Add(new TraitSlot { pair = Draw(l, null, false, rnd), good = rnd() < ThirdGood(score) });
        return l;
    }

    public static float ThirdGood(int score) => score < 0 ? 0.5f : score < 40 ? 0.3f : score < 70 ? 0.5f : 0.7f;

    /// <summary>A pair they do not have; <paramref name="table"/> does not count as had.</summary>
    private static TraitPair Draw(List<TraitSlot> has, TraitSlot table, bool rare, Func<float> rnd)
    {
        var pool = new List<TraitPair>();
        for (int i = 0; i < Book.Length; i++)
            if (Book[i].rare == rare && !has.Exists(t => t != table && (int)t.pair == i)) pool.Add((TraitPair)i);
        if (pool.Count == 0) return Draw(has, table, !rare, rnd);   // somebody who has every rare one
        return pool[Mathf.Min(pool.Count - 1, (int)(rnd() * pool.Count))];
    }

    /// <summary>Takes out what cannot be (nothing there, a pair twice, more than five). False = nobody home: roll again.</summary>
    public static bool Clean(List<TraitSlot> l)
    {
        if (l == null) return false;
        var seen = new HashSet<TraitPair>();
        l.RemoveAll(t => t == null || (int)t.pair < 0 || (int)t.pair >= Book.Length || !seen.Add(t.pair));
        if (l.Count > Most) l.RemoveRange(Most, l.Count - Most);
        return l.Count > 0;
    }

    /// <summary>The careful / careless number of a new face may not contradict the trait.</summary>
    public static float Safety(float rolled, bool first, bool cuts) => first ? Mathf.Max(75f, rolled) : cuts ? Mathf.Min(39f, rolled) : rolled;

    // ── the wheel ─────────────────────────────────────────────────────────────────────────────────────────

    public const int SpinEvery = 5;
    public const float WheelGood = 0.55f, WheelRare = 0.10f;

    /// <summary>Spins for climbing from one level to another.</summary>
    public static int Spins(int from, int to) => Mathf.Max(0, Mathf.Min(to, GrowthRules.Top) / SpinEvery - Mathf.Max(0, from) / SpinEvery);

    /// <summary>What comes up when this trait is on the table. Never the very same trait again.</summary>
    public static TraitSlot Spin(List<TraitSlot> has, int table, Func<float> rnd)
    {
        var bet = has[table];
        for (int i = 0; ; i++)
        {
            float x = rnd();
            bool rare = x >= 1f - WheelRare, good = rare ? x >= 1f - WheelRare * 0.5f : x < WheelGood;
            var t = new TraitSlot { pair = Draw(has, bet, rare, rnd), good = good };
            if (t.pair != bet.pair || t.good != bet.good || i > 200) return t;
        }
    }

    // ── traits from life ──────────────────────────────────────────────────────────────────────────────────

    public const float LifeChance = 0.5f;
    public const int LifeDays = 7, OvertimeShifts = 10, RotDays = 5;

    public static bool LifeMay(int lastDay, int today, float roll) => (lastDay <= 0 || today - lastDay >= LifeDays) && roll < LifeChance;

    public static TraitChange Give(List<TraitSlot> l, TraitPair p, bool good)
    {
        var t = l.Find(x => x.pair == p);
        if (t != null) { if (t.good == good) return TraitChange.Nothing; t.good = good; return TraitChange.Flipped; }
        if (l.Count >= Most) return TraitChange.Nothing;
        l.Add(new TraitSlot { pair = p, good = good });
        return TraitChange.Added;
    }

    // ── rookie habits ─────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Coming late or not at all, and standing around: times this, by level.</summary>
    public static float Late(int level) => GrowthRules.Curve(level, 2.5f, 1f, 0.6f, 0.3f);
    public static float Slack(int level) => GrowthRules.Curve(level, 2f, 1f, 0.6f, 0.3f);

    /// <summary>Nothing bad ever gets likelier than this in one shift, and what that is per hour of eight.</summary>
    public const float MostPerShift = 0.35f;
    public static readonly float MostPerHour = 1f - Mathf.Pow(1f - MostPerShift, 1f / 8f);

    // ── theft ─────────────────────────────────────────────────────────────────────────────────────────────

    public const float StickyPerShift = 0.05f, RookiePerShift = 0.01f, SeenChance = 0.5f, SeenMeters = 15f;
    public const int TheftBelowLevel = 5, TheftAlertHour = 7;

    public static float TheftPerShift(int level, bool sticky, bool honest) => honest ? 0f : sticky ? StickyPerShift : level < TheftBelowLevel ? RookiePerShift : 0f;

    /// <summary>Known by name: somebody in charge stood close, or somebody honest was at work.</summary>
    public static bool Named(bool watched, bool honestAround, float a, float b) => (watched && a < SeenChance) || (honestAround && b < SeenChance);

    // ── accidents ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Lucky: one size smaller (a small one stays small). Unbreakable: nothing above medium.</summary>
    public static AccidentSeverity Size(AccidentSeverity s, bool lucky, bool unbreakable)
    {
        if (unbreakable && s > AccidentSeverity.Moderate) s = AccidentSeverity.Moderate;
        return lucky && s > AccidentSeverity.Minor ? s - 1 : s;
    }
}
