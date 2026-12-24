using UnityEngine;

/// <summary>
/// "Ask to Work OT" and "Send Home" from the Actions menus (Tad, 2026-12-10). Numbers: Docs/Shifts_Morale_Traits_Design.md.
///
/// ASK TO WORK OT opens <see cref="OvertimeAskModal"/> (2 / 4 / 6 hours). The morale hit grows fast with the hours
/// (-2 / -6 / -14, x1.5 below 40 morale). Loves Overtime is happy about 2-4 h; Hates Overtime takes double and may refuse
/// outright, clock out and go home, still taking the hit. Accepted overtime runs on from the end of today's shift (or
/// starts now if they are off), is paid 1.5x and tires double (<see cref="ShiftDutyService"/>, <see cref="EmployeeStatSystem"/>).
///
/// SEND HOME sends them home until their shift would have ended (unpaid). Most people shrug; a worn-down one (morale < 35)
/// is grateful (+4); a very happy one is a little put out (-1); Homebody +3, Needs the Hours -4.
///
/// With a supervisor on shift both are said in person (2026-12-24, <see cref="SupervisorTalks"/>); the ...Straight methods are the old way.
/// </summary>
public static class EmployeeOvertimeService
{
    public static readonly int[] HourChoices = { 2, 4, 6 };

    public const float LowMorale = 40f;
    public const float RefuseAnywayBelow = 25f;
    public const int UnscheduledSendHomeMinutes = 8 * 60;

    public static void AskToWorkOvertime(EmployeeIdentity identity)
    {
        if (identity?.Record == null) return;
        OvertimeAskModal.Show(identity);
    }

    /// <summary>The morale change if they accept <paramref name="hours"/> of overtime (also charged when they refuse).</summary>
    public static float MoraleFor(EmployeeRecord r, int hours)
    {
        if (r == null) return 0f;
        int attitude = EmployeeTraits.OvertimeAttitude(r);
        if (attitude > 0) return hours <= 2 ? 3f : hours <= 4 ? 2f : -2f;
        float hit = hours <= 2 ? 2f : hours <= 4 ? 6f : 14f;
        if (r.morale < LowMorale) hit *= 1.5f;
        if (attitude < 0) hit *= 2f;
        return -hit;
    }

    /// <summary>Chance (0..1) they say no.</summary>
    public static float RefuseChance(EmployeeRecord r, int hours)
    {
        if (r == null) return 0f;
        int attitude = EmployeeTraits.OvertimeAttitude(r);
        if (attitude > 0) return 0f;
        float p = 0f;
        if (attitude < 0) p = (hours <= 2 ? 0.25f : hours <= 4 ? 0.55f : 0.85f) + (r.morale < LowMorale ? 0.2f : 0f);
        if (r.morale < RefuseAnywayBelow) p = Mathf.Max(p, 0.30f);
        return Mathf.Clamp01(p);
    }

    /// <summary>Absolute game minute the overtime would start: the end of the shift (or overtime) they are on, else now.</summary>
    public static long OvertimeStart(EmployeeRecord r, long now)
    {
        if (r.overtimeUntilMinute > now && now >= r.overtimeFromMinute) return r.overtimeUntilMinute;
        if (ShiftClock.ScheduledWindowAt(r, now, out _, out long to)) return to;
        return now;
    }

    /// <summary>A supervisor on shift walks over and asks; without one they are asked on the spot.</summary>
    public static void Ask(EmployeeIdentity identity, int hours)
    {
        if (identity?.Record == null || hours <= 0) return;
        if (!SupervisorTalks.Order(identity, TalkKind.Overtime, hours)) AskStraight(identity, hours);
    }

    /// <summary>Asks for the overtime at once. Returns true if they accepted.</summary>
    public static bool AskStraight(EmployeeIdentity identity, int hours)
    {
        var r = identity?.Record;
        if (r == null || hours <= 0) return false;
        float morale = MoraleFor(r, hours);
        if (Random.value < RefuseChance(r, hours))
        {
            Refused(identity, hours, morale, EmployeeTraits.OvertimeAttitude(r) < 0 ? "they hate overtime" : "their morale is too low");
            return false;
        }
        Agreed(identity, hours, morale);
        return true;
    }

    /// <summary>They said no, clock out and go home.</summary>
    internal static void Refused(EmployeeIdentity identity, int hours, float morale, string why)
    {
        var r = identity.Record;
        EmployeeMorale.Change(identity, morale, $"asked for {hours} h overtime (refused)");
        EmployeeMorale.Float(identity, "Refused overtime!", EmployeeMorale.DownColor);
        SendHomeNow(r, GameWeek.NowMinute);
        SystemsLogWindow.LogWarning($"{r.employeeName} refused {hours} h of overtime ({why}) and went home.");
        UIToast.Show($"{r.employeeName} refused overtime and went home.", 2.5f);
    }

    /// <summary>They stay: from the end of today's shift, or from now.</summary>
    internal static void Agreed(EmployeeIdentity identity, int hours, float morale)
    {
        var r = identity.Record;
        long now = GameWeek.NowMinute;
        long from = OvertimeStart(r, now);
        if (!(r.overtimeUntilMinute > now && now >= r.overtimeFromMinute)) r.overtimeFromMinute = from;
        r.overtimeUntilMinute = from + hours * 60L;
        r.sentHomeUntilMinute = -1;
        EmployeeMorale.Change(identity, morale, $"asked for {hours} h overtime");
        string until = GameWeek.Clock((int)(r.overtimeUntilMinute % 1440));
        SystemsLogWindow.Log($"{r.employeeName} agreed to {hours} h of overtime (until {until}, paid 1.5x).");
        UIToast.Show($"{r.employeeName} will work overtime until {until}.", 2.5f);
    }

    public static void SendHome(EmployeeIdentity identity)
    {
        var r = identity?.Record;
        if (r == null) return;
        if (!ShiftClock.ShouldBeWorking(r, GameWeek.NowMinute))
        {
            UIToast.Show($"{r.employeeName} is not on the clock.", 2f);
            return;
        }
        if (!SupervisorTalks.Order(identity, TalkKind.SendHome)) SendHomeStraight(identity);
    }

    internal static void SendHomeStraight(EmployeeIdentity identity) => GoesHome(identity, 0f);

    /// <summary>Off they go. <paramref name="extra"/> = morale from how they were told.</summary>
    internal static void GoesHome(EmployeeIdentity identity, float extra)
    {
        var r = identity.Record;
        long now = GameWeek.NowMinute;
        float delta = extra + (r.morale < 35f ? 4f : r.morale > 75f ? -1f : 0f);
        delta += EmployeeTraits.SendHomeBonus(r);
        SendHomeNow(r, now);
        if (delta > 0f) EmployeeFeelings.Add(r, Feeling.Appreciated, 6f);   // "you noticed I was done for"
        if (!Mathf.Approximately(delta, 0f)) EmployeeMorale.Change(identity, delta, "sent home early");
        else EmployeeMorale.Float(identity, "Heading home", new Color(0.85f, 0.90f, 0.95f));
        string back = GameWeek.Clock((int)(r.sentHomeUntilMinute % 1440));
        SystemsLogWindow.Log($"{r.employeeName} was sent home early (unpaid; back on the clock at {back} or their next shift).");
        UIToast.Show($"{r.employeeName} sent home early.", 2f);
    }

    /// <summary>Off until the end of the shift or overtime they are on (unscheduled: 8 h); any asked overtime is dropped.</summary>
    internal static void SendHomeNow(EmployeeRecord r, long now)
    {
        long until = now + UnscheduledSendHomeMinutes;
        if (ShiftClock.ScheduledWindowAt(r, now, out _, out long to)) until = to;
        else if (ShiftClock.IsScheduled(r)) until = now + 1;
        if (r.overtimeUntilMinute > until) until = r.overtimeUntilMinute;
        r.overtimeFromMinute = -1;
        r.overtimeUntilMinute = -1;
        r.sentHomeUntilMinute = until;
    }
}
