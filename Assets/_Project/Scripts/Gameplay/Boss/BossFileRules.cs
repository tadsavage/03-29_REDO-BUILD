using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The boss's own record (Mr Savage, 2026-12-30): counted from what the player really does. Saved in SaveData.bossFile.</summary>
[Serializable]
public class BossRecord
{
    public int lastIncidentDay;          // 0 = never crashed
    public int incidents;
    public int propertyDamage;           // dollars
    public int forkliftsKilled;
    public int firesStarted;
    public int caughtUnwashed;
    public int pizzasBought;
    public int peopleFired;
    public float metresDriven;
    public List<string> titles = new List<string>();   // earned, oldest first
    public int bestStreak;                             // most days in a row without a crash
    public List<BossDay> days = new List<BossDay>();   // how things stood on each day, oldest first
}

/// <summary>One day of the trend charts.</summary>
[Serializable]
public class BossDay { public int day, respect, fear; public float morale, metres; }

/// <summary>What the titles and the two made-up feelings are worked out from. A new title = one line in <see cref="Titles"/>.</summary>
public struct BossFacts
{
    public BossRecord record;
    public int day, reputation;
    public float crewMorale;             // 0-100, 50 with no crew
    public bool vetHelmet;
}

public static class BossFileRules
{
    public const int MaxShown = 5;
    public const float DollarsPerDamagePoint = 36f;   // a dead reach truck = $3,600, what Crownson charges

    public readonly struct Title
    {
        public readonly string id, name, why;
        public readonly Func<BossFacts, bool> earned;
        public readonly bool keeps;      // false = lost again when it stops being true
        public Title(string id, string name, string why, Func<BossFacts, bool> earned, bool keeps = true)
        { this.id = id; this.name = name; this.why = why; this.earned = earned; this.keeps = keeps; }
    }

    public static readonly Title[] Titles =
    {
        new Title("new_boss", "The New Guy In Charge", "Showed up.", f => true),
        new Title("viking", "Viking", "Unlocked the 24-hour helmet.", f => f.vetHelmet),
        new Title("lead_foot", "Lead Foot", "Hit something with a forklift.", f => f.record.incidents >= 1),
        new Title("lawsuit", "Walking Lawsuit", "$2,000 of property damage.", f => f.record.propertyDamage >= 2000),
        new Title("forklift_killer", "Forklift Assassin", "Blew up a forklift.", f => f.record.forkliftsKilled >= 1),
        new Title("fire", "Fire Starter", "Set the place on fire.", f => f.record.firesStarted >= 1),
        new Title("germ", "Patient Zero", "Seen leaving the bathroom unwashed.", f => f.record.caughtUnwashed >= 1),
        new Title("pizza", "Pizza Pal", "Bought the crew a pizza.", f => f.record.pizzasBought >= 1),
        new Title("pizza5", "Pizza Czar", "Five pizza parties.", f => f.record.pizzasBought >= 5),
        new Title("axe", "The Axe", "Fired three people.", f => f.record.peopleFired >= 3),
        new Title("old_hand", "Lifer", "30 days as boss.", f => f.day >= 30),
        new Title("beloved", "Beloved Leader", "Respect 75 or better.", f => Respect(f) >= 75),
        new Title("dreaded", "The Dreaded", "Fear 60 or better.", f => Fear(f) >= 60),
        new Title("safety", "Safety Officer", "A clean week.", f => f.day >= 8 && DaysSinceIncident(f) >= 7, keeps: false),
    };

    public const int DaysKept = 60;

    /// <summary>Writes down how things stand on this day; the last word of the day counts.</summary>
    public static void Note(BossFacts f, int day)
    {
        var days = f.record.days ??= new List<BossDay>();
        int at = days.Count;   // yesterday may be written after today's first entry: keep them in order
        while (at > 0 && days[at - 1].day > day) at--;
        var d = at > 0 && days[at - 1].day == day ? days[at - 1] : null;
        if (d == null) { days.Insert(at, d = new BossDay { day = day }); if (days.Count > DaysKept) days.RemoveAt(0); }
        d.respect = Respect(f); d.fear = Fear(f); d.morale = f.crewMorale; d.metres = f.record.metresDriven;
        f.record.bestStreak = Mathf.Max(f.record.bestStreak, DaysSinceIncident(f));
    }

    /// <summary>The boss's own performance review.</summary>
    public static (string letter, Color color) Grade(BossFacts f)
    {
        float v = Respect(f) * 0.4f + f.crewMorale * 0.35f + Mathf.Clamp(f.reputation, 0, 300) / 3f * 0.25f - f.record.incidents;
        return v >= 85f ? ("A+", new Color32(120, 224, 140, 255)) : v >= 70f ? ("A", new Color32(96, 204, 122, 255)) : v >= 55f ? ("B", new Color32(92, 174, 226, 255))
            : v >= 40f ? ("C", new Color32(246, 200, 76, 255)) : v >= 25f ? ("D", new Color32(240, 140, 40, 255)) : ("F", new Color32(236, 92, 80, 255));
    }

    /// <summary>0 = harmless, 100 = call a lawyer.</summary>
    public static int Threat(BossFacts f) => Mathf.Clamp(f.record.propertyDamage / 250 + f.record.forkliftsKilled * 12 + f.record.firesStarted * 10
        + f.record.incidents * 2 + f.record.peopleFired * 4 + f.record.caughtUnwashed * 4, 0, 100);

    public static int DaysSinceIncident(BossFacts f) =>
        Mathf.Max(0, f.record.lastIncidentDay <= 0 ? f.day - 1 : f.day - f.record.lastIncidentDay);

    public static int Respect(BossFacts f) => Mathf.Clamp(Mathf.RoundToInt(
        50f + (f.crewMorale - 50f) * 0.6f + Mathf.Min(f.reputation, 300) / 10f + Mathf.Min(f.record.pizzasBought, 5) * 2f
        - f.record.caughtUnwashed * 3f - f.record.incidents), 0, 100);

    public static int Fear(BossFacts f) => Mathf.Clamp(
        5 + f.record.peopleFired * 10 + f.record.forkliftsKilled * 8 + f.record.incidents * 2 + f.record.firesStarted * 5, 0, 100);

    /// <summary>Adds what has just been earned (newest last) and takes away what was only on loan.</summary>
    public static void Update(BossFacts f)
    {
        var have = f.record.titles ??= new List<string>();
        foreach (var t in Titles)
        {
            bool has = have.Contains(t.id), now = t.earned(f);
            if (now && !has) have.Add(t.id);
            else if (!now && has && !t.keeps) have.Remove(t.id);
        }
    }

    /// <summary>The newest first, at most <see cref="MaxShown"/>.</summary>
    public static List<Title> Shown(BossRecord r)
    {
        var list = new List<Title>();
        for (int i = (r.titles?.Count ?? 0) - 1; i >= 0 && list.Count < MaxShown; i--)
            foreach (var t in Titles)
                if (t.id == r.titles[i]) { list.Add(t); break; }
        return list;
    }
}
