using UnityEngine;

/// <summary>
/// The five feelings in the running game (2026-12-23): reads the person's wage, week and traits, and feeds <see cref="MoraleRules"/>.
/// Events elsewhere call <see cref="Add(EmployeeRecord, Feeling, float)"/>. Off in HAL blocks, like breaks and accidents: there morale keeps the
/// old rule (drift toward 50).
/// </summary>
public static class EmployeeFeelings
{
    public static bool Active => AccidentService.Active;

    public static readonly Feeling[] All = { Feeling.Safe, Feeling.Paid, Feeling.Schedule, Feeling.Appreciated, Feeling.Fun };

    public static FeelingState Of(EmployeeRecord r)
    {
        if (r == null) return null;
        r.feelings ??= new FeelingState();
        if (!r.feelings.ready) MoraleRules.Fill(r.feelings, r.morale, Paid(r));
        return r.feelings;
    }

    public static float GoingRate(EmployeeRecord r)
    {
        var (min, max) = EmployeeGenerator.GetWageRange(r.role);
        return MoraleRules.GoingRate(min, max, r.skillLevel);
    }

    public static float Paid(EmployeeRecord r) => r == null ? MoraleRules.PaidAtMarket : MoraleRules.Paid(r.hourlyWage, GoingRate(r));

    public static float Get(EmployeeRecord r, Feeling f) => r == null ? 0f
        : f == Feeling.Appreciated ? Mathf.Min(100f, Of(r).appreciated + RoomService.MoraleBonus(r))
        : MoraleRules.Get(Of(r), f, Paid(r));

    public static void Add(EmployeeRecord r, Feeling f, float amount)
    {
        if (r == null || !Active) return;
        MoraleRules.Add(Of(r), f, amount < 0f ? amount * EmployeeTraits.MoraleLossFactor(r) : amount);
    }

    public static void Add(EmployeeIdentity e, Feeling f, float amount) => Add(e != null ? e.Record : null, f, amount);

    /// <summary>Everyone on the books hears about an accident, at work or at home.</summary>
    public static void AccidentHappened(AccidentSeverity sev)
    {
        if (!Active || EmployeeRegistry.Instance == null) return;
        float hit = sev switch
        {
            AccidentSeverity.Minor => 4f,
            AccidentSeverity.Moderate => 10f,
            AccidentSeverity.Serious => 20f,
            AccidentSeverity.LostLimb => 30f,
            _ => 40f,
        };
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || e.SystemManaged) continue;
            Add(e.Record, Feeling.Safe, -hit);
            if (sev == AccidentSeverity.Fatal) Add(e.Record, Feeling.Fun, -15f);
            Of(e.Record).daysSinceAccident = 0;
        }
    }

    /// <summary>Where this person's morale is heading.</summary>
    public static float Target(EmployeeRecord r)
    {
        int outlook = EmployeeTraits.Has(r, TraitPair.Outlook, true) ? 1 : EmployeeTraits.Has(r, TraitPair.Outlook, false) ? -1 : 0;
        float roomy = Get(r, Feeling.Appreciated) - Of(r).appreciated;   // on top while they have the office, never stored
        return Mathf.Clamp(MoraleRules.Target(Of(r), Paid(r), outlook, r.moodBalance) + roomy / All.Length, 0f, 100f);
    }

    /// <summary>Game midnight, before the day's minutes are reset.</summary>
    public static void EndOfDay(EmployeeRecord r)
    {
        if (r == null || !Active) return;
        MoraleRules.EndOfDay(Of(r), DayOf(r));
    }

    private static FeelingDay DayOf(EmployeeRecord r)
    {
        var plan = r.shiftPlan;
        bool scheduled = ShiftClock.IsScheduled(r);
        var d = new FeelingDay
        {
            worked = r.minutesWorkedToday >= 60,
            scheduled = scheduled,
            breakRoom = BreakRoom.All.Count > 0,
            homebody = EmployeeTraits.Has(r, TraitPair.Hours, true),
            habitFactor = EmployeeTraits.HabitFactor(r),
            overtimeHours = scheduled ? r.overtimeMinutesToday / 60f : 0f,
            overtimeAttitude = EmployeeTraits.OvertimeAttitude(r),
            risk = r.accidentRisk,
        };
        if (plan == null || !plan.HasAny) { d.weeklyHours = 40f; return d; }
        d.shiftsPerWeek = plan.ShiftCount;
        d.weeklyHours = plan.WeeklyPaidHours;
        d.startSpreadMinutes = plan.StartSpreadMinutes;
        int off = 0;
        for (int i = 0; i < 7; i++)
        {
            int s = plan.StartOn(i);
            if (s < 0) { if (plan.StartOn((i + 1) % 7) < 0) d.twoDaysOffTogether = true; }
            else if (ShiftDutyService.OffPreferenceCost(r, s) > 0f) off++;
        }
        if (off * 2 > plan.ShiftCount) d.offPreference = d.habitFactor;   // most of the week is on the wrong half of the clock
        return d;
    }

    // ── words for the cards ───────────────────────────────────────────────────────────────────────────────

    public static string Name(Feeling f) => f == Feeling.Paid ? "Paid fairly" : f.ToString();

    /// <summary>One line on what drives this feeling, for the tooltip and the card.</summary>
    public static string Why(EmployeeRecord r, Feeling f)
    {
        float v = Get(r, f);
        switch (f)
        {
            case Feeling.Paid:
                float rate = GoingRate(r);
                if (r.hourlyWage <= 0f) return "No hourly wage.";
                if (r.hourlyWage >= rate) return $"Earns ${r.hourlyWage:0.00} an hour, " + (r.hourlyWage < rate * 1.04f ? "the going rate and not a cent more." : $"above the going rate of ${rate:0.00}.");
                return $"Earns ${r.hourlyWage:0.00} an hour. The going rate for a level {Mathf.Clamp(r.skillLevel, 1, GrowthRules.Top)} {r.role.DisplayName()} is ${rate:0.00}.";
            case Feeling.Safe:
                int days = Of(r).daysSinceAccident;
                return r.accidentRisk >= MoraleRules.HighRisk ? "Worn out and one slip away from an accident."
                    : v < 45f ? "Accidents or missed breaks are on their mind."
                    : days >= MoraleRules.SafeStreakDays ? $"{days} days without an accident." : "Accidents and missed breaks lower this. Quiet days raise it.";
            case Feeling.Schedule:
                var d = DayOf(r);
                if (!d.scheduled) return "Has no schedule and works around the clock.";
                if (d.shiftsPerWeek >= 6) return $"Works {d.shiftsPerWeek} days a week.";
                if (d.offPreference > 0f) return $"Would rather work {(r.shiftPreference == ShiftPreference.Nights ? "nights" : "days")}.";
                if (d.startSpreadMinutes > 120 && d.habitFactor > 0f) return "Start times jump around too much.";
                if (d.weeklyHours < 40f && !d.homebody) return "Does not get a full 40 hours.";
                return v < 45f ? "Too much overtime lately." : "Their hours suit them.";
            case Feeling.Appreciated:
                int office = RoomService.MoraleBonus(r);
                return (v < 35f ? "Nobody has done anything nice for them lately." : "Fades a little every day unless you show you care.")
                    + (office > 0 ? $" Roomy office: +{office}." : "");
            default:
                return BreakRoom.All.Count == 0 ? "There is no break room." : v < 45f ? "Just another day at work." : "Orders out on time and good company.";
        }
    }

    public static Feeling Worst(EmployeeRecord r)
    {
        var worst = Feeling.Safe;
        foreach (var f in All) if (Get(r, f) < Get(r, worst)) worst = f;
        return worst;
    }

    /// <summary>"Morale is heading down to 41. Biggest gripe: Paid fairly. Earns $14.10 ..." Null in HAL blocks.</summary>
    public static string Describe(EmployeeRecord r)
    {
        if (r == null || !Active) return null;
        float t = Target(r);
        string where = Mathf.Abs(t - r.morale) < 3f ? "Morale is steady" : t > r.morale ? $"Morale is heading up to {t:0}" : $"Morale is heading down to {t:0}";
        var w = Worst(r);
        string talk = JobTalkService.Describe(r);
        if (talk != null) where = $"{talk} {where}";
        return Get(r, w) >= 55f ? $"{where}. No real complaints." : $"{where}. Biggest gripe: {Why(r, w)}";
    }

    public static Color ColorFor(float v) => v < 35f ? EmployeeMorale.DownColor : v < 55f ? new Color(1f, 0.72f, 0.25f) : EmployeeMorale.UpColor;
}
