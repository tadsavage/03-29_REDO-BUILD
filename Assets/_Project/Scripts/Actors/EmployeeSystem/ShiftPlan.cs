using System;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;

/// <summary>Which half of the clock a worker would rather work. Separate from traits: everyone has one.</summary>
public enum ShiftPreference { Days, Nights, Either }

/// <summary>
/// One worker's weekly shift plan (Shift Manager, key 5): a start time per day of the week, Sun..Sat, or -1 for a day off.
/// An 8 h employee's block is 8.5 h on the clock and a 10 h employee's 10.5 h: the extra half hour is the unpaid lunch in
/// the middle. A night shift simply runs past midnight into the next day. See Docs/Shifts_Morale_Traits_Design.md.
/// </summary>
[Serializable]
public class ShiftPlan
{
    public const int EightHourBlock = 510;   // 8 h paid + 30 min lunch
    public const int TenHourBlock = 630;     // 10 h paid + 30 min lunch
    public const int Off = -1;

    public bool tenHour;
    public int[] start = { Off, Off, Off, Off, Off, Off, Off };

    public int LengthMinutes => tenHour ? TenHourBlock : EightHourBlock;
    public float PaidHoursPerShift => tenHour ? 10f : 8f;

    public int StartOn(int dayOfWeek)
    {
        Ensure();
        return dayOfWeek >= 0 && dayOfWeek < 7 ? start[dayOfWeek] : Off;
    }

    public void SetStart(int dayOfWeek, int minuteOfDay)
    {
        Ensure();
        if (dayOfWeek < 0 || dayOfWeek >= 7) return;
        start[dayOfWeek] = minuteOfDay < 0 ? Off : Mathf.Clamp(minuteOfDay, 0, 1439);
    }

    public int ShiftCount
    {
        get { Ensure(); int n = 0; foreach (int s in start) if (s >= 0) n++; return n; }
    }

    public bool HasAny => ShiftCount > 0;
    public float WeeklyPaidHours => ShiftCount * PaidHoursPerShift;

    /// <summary>Largest gap between the earliest and latest start time of the week, in minutes (night starts after
    /// midnight count as late, e.g. 01:00 reads as 25:00, so a 23:00 / 01:00 mix is a 2 h spread, not 22 h).</summary>
    public int StartSpreadMinutes
    {
        get
        {
            Ensure();
            int lo = int.MaxValue, hi = int.MinValue;
            bool nights = false;
            foreach (int s in start) if (s >= 0 && GameWeek.IsNightStart(s)) nights = true;
            foreach (int s in start)
            {
                if (s < 0) continue;
                int v = nights && s < 5 * 60 ? s + 1440 : s;
                lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v);
            }
            return lo == int.MaxValue ? 0 : hi - lo;
        }
    }

    public ShiftPlan Clone()
    {
        Ensure();
        return new ShiftPlan { tenHour = tenHour, start = (int[])start.Clone() };
    }

    public bool SameAs(ShiftPlan other)
    {
        if (other == null) return !HasAny;
        Ensure(); other.Ensure();
        if (HasAny && tenHour != other.tenHour) return false;
        for (int i = 0; i < 7; i++) if (start[i] != other.start[i]) return false;
        return true;
    }

    private void Ensure()
    {
        if (start != null && start.Length == 7) return;
        var fresh = new int[] { Off, Off, Off, Off, Off, Off, Off };
        if (start != null) for (int i = 0; i < Mathf.Min(7, start.Length); i++) fresh[i] = start[i];
        start = fresh;
    }
}

/// <summary>Week and clock helpers. Game day 1 is a Sunday.</summary>
public static class GameWeek
{
    public static readonly string[] Short = { "SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT" };
    public static readonly string[] Long = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };

    public const int NightStartsAt = 17 * 60;   // Tad: night shift officially starts at 5 PM
    public const int NightEndsAt = 5 * 60;      // a start before 05:00 is still the night crew

    /// <summary>0 = Sunday .. 6 = Saturday for a 1-based game day.</summary>
    public static int DayOfWeek(int day) => ((day - 1) % 7 + 7) % 7;

    static readonly string[] Abbrev = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };

    /// <summary>"Mon" for a 1-based game day.</summary>
    public static string Abbr(int day) => Abbrev[DayOfWeek(day)];

    /// <summary>The one way the game writes a calendar day: "Day 5, Fri". Every "Day N" in the UI goes through this.</summary>
    public static string Label(int day) => $"Day {day}, {Abbr(day)}";

    /// <summary>Same, in capitals for headers that are already upper-case: "DAY 5, FRI".</summary>
    public static string LabelCaps(int day) => $"DAY {day}, {Abbr(day).ToUpperInvariant()}";

    public static bool IsNightStart(int minuteOfDay) => minuteOfDay >= NightStartsAt || minuteOfDay < NightEndsAt;

    public static string Clock(int minuteOfDay)
    {
        minuteOfDay = ((minuteOfDay % 1440) + 1440) % 1440;
        return $"{minuteOfDay / 60:00}:{minuteOfDay % 60:00}";
    }

    public static SimulationTimeService Service()
    {
        ServiceLocator.TryGet(out SimulationTimeService t);
        return t;
    }

    public static int Today => Service()?.Day ?? 1;
    public static long NowMinute => Service()?.TotalMinutesElapsed ?? 0;
}

/// <summary>Where a worker stands against their plan at a given absolute game minute
/// (<see cref="SimulationTimeService.TotalMinutesElapsed"/>; day D starts at (D - 1) * 1440).</summary>
public static class ShiftClock
{
    /// <summary>The plan that rules game day <paramref name="day"/>: the confirmed change once its notice has run out.</summary>
    public static ShiftPlan PlanFor(EmployeeRecord r, int day)
    {
        if (r == null) return null;
        if (r.pendingEffectiveDay >= 0 && day >= r.pendingEffectiveDay && r.pendingShiftPlan != null) return r.pendingShiftPlan;
        return r.shiftPlan;
    }

    /// <summary>True once the person has any shift in their current or pending plan. Unscheduled people work around the clock.</summary>
    public static bool IsScheduled(EmployeeRecord r) =>
        r != null && ((r.shiftPlan != null && r.shiftPlan.HasAny) || (r.pendingEffectiveDay >= 0 && r.pendingShiftPlan != null && r.pendingShiftPlan.HasAny));

    /// <summary>The scheduled window that covers <paramref name="minute"/> (today's shift or yesterday's night shift running past midnight).</summary>
    public static bool ScheduledWindowAt(EmployeeRecord r, long minute, out long from, out long to)
    {
        from = to = -1;
        int day = (int)(minute / 1440) + 1;
        for (int d = day; d >= day - 1 && d >= 1; d--)
        {
            var plan = PlanFor(r, d);
            if (plan == null) continue;
            int s = plan.StartOn(GameWeek.DayOfWeek(d));
            if (s < 0) continue;
            long a = (long)(d - 1) * 1440 + s, b = a + plan.LengthMinutes;
            if (minute >= a && minute < b) { from = a; to = b; return true; }
        }
        return false;
    }

    /// <summary>The next scheduled window that starts after <paramref name="minute"/> (looks 8 days ahead).</summary>
    public static bool NextWindowAfter(EmployeeRecord r, long minute, out long from, out long to)
    {
        from = to = -1;
        int day = (int)(minute / 1440) + 1;
        for (int d = day; d <= day + 8; d++)
        {
            var plan = PlanFor(r, d);
            if (plan == null) continue;
            int s = plan.StartOn(GameWeek.DayOfWeek(d));
            if (s < 0) continue;
            long a = (long)(d - 1) * 1440 + s;
            if (a <= minute) continue;
            from = a; to = a + plan.LengthMinutes; return true;
        }
        return false;
    }

    public static bool InOvertime(EmployeeRecord r, long minute) =>
        r != null && r.overtimeUntilMinute > minute && minute >= r.overtimeFromMinute && !ScheduledWindowAt(r, minute, out _, out _);

    /// <summary>Should this person be at work at <paramref name="minute"/>? Unscheduled: always (the old behaviour).</summary>
    public static bool ShouldBeWorking(EmployeeRecord r, long minute)
    {
        if (r == null) return false;
        if (r.jobTalk != null && r.jobTalk.quitAtMinute > 0 && minute >= r.jobTalk.quitAtMinute) return false;   // quit: never again
        if (r.sentHomeUntilMinute > minute) return false;
        if (r.overtimeUntilMinute > minute && minute >= r.overtimeFromMinute) return true;
        if (!IsScheduled(r)) return true;
        return ScheduledWindowAt(r, minute, out _, out _);
    }

    /// <summary>"On shift until 14:30" / "Off - next shift Tue 06:00" / "Overtime until 18:30" for cards.</summary>
    public static string Describe(EmployeeRecord r, long minute)
    {
        if (r == null) return "";
        if (r.jobTalk != null && r.jobTalk.quitAtMinute > 0 && minute >= r.jobTalk.quitAtMinute) return "Quit";
        if (!IsScheduled(r)) return "No schedule (works around the clock)";
        if (r.sentHomeUntilMinute > minute && HrService.AwayWord(r) is string word) return word;
        if (r.sentHomeUntilMinute > minute) return $"Sent home until {GameWeek.Clock((int)(r.sentHomeUntilMinute % 1440))}";
        if (InOvertime(r, minute)) return $"Overtime until {GameWeek.Clock((int)(r.overtimeUntilMinute % 1440))}";
        if (ScheduledWindowAt(r, minute, out _, out long to))
        {
            long end = r.overtimeUntilMinute > to ? r.overtimeUntilMinute : to;
            return $"On shift until {GameWeek.Clock((int)(end % 1440))}";
        }
        if (NextWindowAfter(r, minute, out long nf, out _))
            return $"Off - next shift {GameWeek.Label((int)(nf / 1440) + 1)} {GameWeek.Clock((int)(nf % 1440))}";
        return "Off";
    }
}
