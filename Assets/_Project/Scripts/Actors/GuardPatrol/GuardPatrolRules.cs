using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>How a guard goes about it, one per guard for life. Saved as a number: append only. None = not rolled yet.</summary>
public enum GuardStyle { None, TryHard, Slacker, Paranoid }

/// <summary>The things a patrolling guard gets up to.</summary>
public enum GuardBit { SpeedTrap, BollardSalute, Notepad, SneakySmoke, BreakRoomSniff, ClumsyNightstick, CartoonStealth, BadgeInspection, Confiscation }

/// <summary>When security last bothered this person, kept on their record.</summary>
[Serializable]
public class GuardHassle { public long lastMinute = -1; public int day = -1; public int today; }

/// <summary>The decisions of the guard patrol (2026-12-25), without any scene. The numbers are in <see cref="GuardBehaviorData"/>.</summary>
public static class GuardPatrolRules
{
    /// <summary>Kept on the record; rolled from the guid the first time somebody asks, so old saves get one too and it never changes.</summary>
    public static GuardStyle Style(EmployeeRecord r)
    {
        if (r == null) return GuardStyle.TryHard;
        if (r.guardStyle == GuardStyle.None) r.guardStyle = Roll(string.IsNullOrEmpty(r.employeeGuid) ? r.employeeName : r.employeeGuid);
        return r.guardStyle;
    }

    public static GuardStyle Roll(string guid)
    {
        uint h = 2166136261;
        foreach (char c in guid ?? "") h = (h ^ c) * 16777619;
        h ^= h >> 15;
        return (GuardStyle)(1 + (int)(h % 3));
    }

    public static string Name(GuardStyle s) => s switch { GuardStyle.TryHard => "Try-Hard", GuardStyle.Slacker => "Slacker", GuardStyle.Paranoid => "Paranoid", _ => "" };

    public static string Tip(GuardStyle s) => s switch
    {
        GuardStyle.TryHard => "On patrol: sets up speed traps, writes everybody up in a notepad and salutes the barriers.",
        GuardStyle.Slacker => "On patrol: smokes where nobody looks, hangs around the break room and drops the nightstick.",
        GuardStyle.Paranoid => "On patrol: tip-toes behind people, studies their badges and confiscates their drinks.",
        _ => "",
    };

    /// <summary>What to do next: mostly one of their own, never the same twice in a row if there is anything else. False = nothing is possible here.</summary>
    public static bool Pick(IReadOnlyList<GuardBit> own, IReadOnlyList<GuardBit> possible, GuardBit? last, float ownChance, float rollOwn, float roll, out GuardBit bit)
    {
        bit = default;
        if (possible == null || possible.Count == 0) return false;
        var mine = new List<GuardBit>(); var others = new List<GuardBit>();
        foreach (var b in possible)
        {
            if (b == last) continue;
            bool isMine = false;
            foreach (var o in own) if (o == b) isMine = true;
            (isMine ? mine : others).Add(b);
        }
        if (mine.Count + others.Count == 0) { bit = possible[0]; return true; }
        var from = mine.Count > 0 && (others.Count == 0 || rollOwn < ownChance) ? mine : others;
        bit = from[Mathf.Clamp((int)(roll * from.Count), 0, from.Count - 1)];
        return true;
    }

    /// <summary>Not too soon after the last time, and not too often in one day.</summary>
    public static bool CanHassle(GuardHassle h, long now, float hoursBetween, int perDay)
    {
        if (h == null || h.lastMinute < 0 || h.lastMinute > now) return perDay > 0;
        if (now - h.lastMinute < hoursBetween * 60f) return false;
        return h.day != (int)(now / 1440) || h.today < perDay;
    }

    public static void NoteHassle(GuardHassle h, long now)
    {
        int day = (int)(now / 1440);
        if (h.day != day) { h.day = day; h.today = 0; }
        h.today++; h.lastMinute = now;
    }

    public static float Mph(float metresPerSecond) => metresPerSecond * 2.23694f;

    /// <summary>What the guard shouts over the radar gun.</summary>
    public static string SpeedTicket(float mph, float limit) =>
        mph > limit ? $"{mph:0.0} in a {limit:0.#} zone! PULL IT OVER!" : $"{mph:0.0} miles an hour. Suspiciously legal.";
}
