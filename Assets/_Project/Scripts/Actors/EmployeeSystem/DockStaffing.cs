using System.Collections.Generic;
using System.Text;
using GameCore.Inventory;
using UnityEngine;

/// <summary>
/// "Who is on the dock at that time?" - the ONE answer the Scheduler's crew strip, its booking warning, the Buyer and HAL 9000 all
/// read (Tad, 2026-12-19). Counts the crew whose shift (Shift Manager, key 5) covers a dock block:
///  - INBOUND (a delivery): Receivers check it in, Dock Stockers offload it.
///  - OUTBOUND (a pickup, recurring or bulk): Order Selectors / Reach Truck operators pick it, Dock Stockers load it.
/// A job is UNSTAFFED when one of its roles has nobody on shift, THIN when a role has exactly one person, otherwise STAFFED.
/// Someone with no schedule yet works around the clock (<see cref="ShiftClock.ShouldBeWorking"/>), so they count everywhere.
/// While shifts are switched off (HAL 9000 playing) everyone on the payroll counts.
/// </summary>
public static class DockStaffing
{
    public enum Job { Inbound, Outbound }
    public enum Level { Unstaffed, Thin, Staffed }

    public struct Crew
    {
        public int Receivers, DockStockers, Selectors, ReachTrucks;
        public int Pickers => Selectors + ReachTrucks;
    }

    public static Job JobFor(AppointmentKind kind) => kind == AppointmentKind.Inbound ? Job.Inbound : Job.Outbound;

    // ── counting ──────────────────────────────────────────────────────────────────────────────────

    private static readonly Dictionary<long, Crew> s_cache = new();
    private static float s_cacheTime = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_cache.Clear(); s_cacheTime = -10f; }

    /// <summary>Absolute game minute in the middle of a dock block (day D starts at (D - 1) * 1440).</summary>
    public static long MinuteOf(int day, int block) =>
        (long)(day - 1) * 1440 + block * DockScheduleService.BlockMinutes + DockScheduleService.BlockMinutes / 2;

    /// <summary>The dock crew on shift at an absolute game minute. Cached for a second (the Scheduler asks ~250 times per build).</summary>
    public static Crew At(long minute)
    {
        if (Time.realtimeSinceStartup - s_cacheTime > 1f) { s_cache.Clear(); s_cacheTime = Time.realtimeSinceStartup; }
        if (s_cache.TryGetValue(minute, out var cached)) return cached;

        var c = new Crew();
        bool shiftsOn = ShiftDutyService.Active;
        foreach (var r in Payroll())
        {
            if (shiftsOn && !ShiftClock.ShouldBeWorking(r, minute)) continue;
            switch (r.role.Normalize())
            {
                case EmployeeRole.Receiver: c.Receivers++; break;
                case EmployeeRole.DockStockerOperator: c.DockStockers++; break;
                case EmployeeRole.OrderSelector: c.Selectors++; break;
                case EmployeeRole.ReachTruckOperator: c.ReachTrucks++; break;
            }
        }
        s_cache[minute] = c;
        return c;
    }

    public static Crew ForBlock(int day, int block) => At(MinuteOf(day, block));

    /// <summary>Everyone on the payroll who can work at all (active, not injured), one record per person.</summary>
    private static IEnumerable<EmployeeRecord> Payroll()
    {
        if (EmployeeRegistry.Instance == null) yield break;
        var seen = new HashSet<string>();
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || e.SystemManaged || !e.name.StartsWith("Employee_")) continue;
            var r = e.Record;
            if (!r.IsAvailableForWork) continue;
            if (!string.IsNullOrEmpty(r.employeeGuid) && !seen.Add(r.employeeGuid)) continue;
            yield return r;
        }
    }

    // ── judging ───────────────────────────────────────────────────────────────────────────────────

    public static Level LevelFor(Job job, Crew c)
    {
        int a = job == Job.Inbound ? c.Receivers : c.Pickers;
        int b = c.DockStockers;
        if (a == 0 || b == 0) return Level.Unstaffed;
        if (a == 1 || b == 1) return Level.Thin;
        return Level.Staffed;
    }

    /// <summary>The worst block of an appointment of <paramref name="span"/> blocks starting at <paramref name="block"/>.</summary>
    public static Level Worst(Job job, int day, int block, int span, out Crew worstCrew)
    {
        worstCrew = ForBlock(day, block);
        var worst = LevelFor(job, worstCrew);
        for (int i = 1; i < Mathf.Max(1, span) && block + i < DockScheduleService.BlocksPerDay; i++)
        {
            var c = ForBlock(day, block + i);
            var l = LevelFor(job, c);
            if (l < worst) { worst = l; worstCrew = c; }
        }
        return worst;
    }

    /// <summary>True when somebody in every role this job needs is on the payroll at all (on shift or not). When false, no slot
    /// will ever be staffed until someone is hired, so an automatic booker must not wait for one.</summary>
    public static bool AnyoneHiredFor(Job job)
    {
        var c = new Crew();
        foreach (var r in Payroll())
            switch (r.role.Normalize())
            {
                case EmployeeRole.Receiver: c.Receivers++; break;
                case EmployeeRole.DockStockerOperator: c.DockStockers++; break;
                case EmployeeRole.OrderSelector: c.Selectors++; break;
                case EmployeeRole.ReachTruckOperator: c.ReachTrucks++; break;
            }
        return LevelFor(job, c) != Level.Unstaffed;
    }

    /// <summary>The automatic bookers' rule (the Buyer, HAL 9000): may a <paramref name="kind"/> appointment go in this slot?
    /// No when a role it needs has nobody on shift for any of its blocks - unless nobody in that role is hired at all, in which case
    /// waiting would wait for ever, so it books and says so in <paramref name="why"/>.</summary>
    public static bool AutoBookAllowed(AppointmentKind kind, int day, int block, int span, out string why)
    {
        var job = JobFor(kind);
        if (Worst(job, day, block, span, out var crew) != Level.Unstaffed) { why = null; return true; }
        if (!AnyoneHiredFor(job)) { why = $"nobody is hired to {(job == Job.Inbound ? "unload a delivery" : "pick and load a pickup")} at all"; return true; }
        why = $"{DockScheduleService.BlockLabel(block)} on day {day}: {Describe(job, crew)}";
        return false;
    }

    // ── words ─────────────────────────────────────────────────────────────────────────────────────

    static string N(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";

    /// <summary>"2 receivers on shift, 0 dock stockers" for a job.</summary>
    public static string Describe(Job job, Crew c) => job == Job.Inbound
        ? $"{N(c.Receivers, "receiver", "receivers")} on shift, {N(c.DockStockers, "dock stocker", "dock stockers")}"
        : $"{N(c.Selectors, "selector", "selectors")}{(c.ReachTrucks > 0 ? $" + {N(c.ReachTrucks, "reach truck driver", "reach truck drivers")}" : "")} on shift, {N(c.DockStockers, "dock stocker", "dock stockers")} to load";

    /// <summary>Who is missing, in plain words ("no dock stockers"), or null.</summary>
    public static string Missing(Job job, Crew c)
    {
        var parts = new List<string>();
        if (job == Job.Inbound && c.Receivers == 0) parts.Add("no receivers");
        if (job == Job.Outbound && c.Pickers == 0) parts.Add("no selectors");
        if (c.DockStockers == 0) parts.Add("no dock stockers");
        return parts.Count == 0 ? null : string.Join(" and ", parts);
    }

    public static string LevelWord(Level l) => l switch
    {
        Level.Unstaffed => "NOBODY TO DO IT",
        Level.Thin => "skeleton crew",
        _ => "crewed up",
    };

    public static Color LevelColor(Level l) => l switch
    {
        Level.Unstaffed => new Color(0.93f, 0.30f, 0.27f),
        Level.Thin => new Color(0.98f, 0.72f, 0.22f),
        _ => new Color(0.30f, 0.80f, 0.45f),
    };

    /// <summary>The cheeky booking warning (Scheduler popup). <paramref name="what"/> is "this delivery" / "this pickup".</summary>
    public static string Roast(Job job, Crew crew, string when, int seed)
    {
        string missing = Missing(job, crew) ?? "nobody";
        string[] openers =
        {
            "Bold move, boss.",
            "Ooh. Interesting choice.",
            "Hold the forklift!",
            "Quick reality check...",
            "Tug, buddy. Pal. Friend.",
        };
        string[] middles = job == Job.Inbound
            ? new[]
            {
                $"At {when} there are {missing} on shift. The driver will back in, honk, and watch the paint dry.",
                $"You're booking a delivery for {when}, when there are {missing} in the building. Who's unloading it, the rats?",
                $"{when}: {missing}. The trailer will just sit at the door looking sad. And billing you for it.",
            }
            : new[]
            {
                $"At {when} there are {missing} on shift. That trailer is going to leave as empty as it came.",
                $"You're booking a pickup for {when}, when there are {missing} around. Are you picking it yourself?",
                $"{when}: {missing}. The customer's driver will wait, sulk, and you'll pay the late fee.",
            };
        var rng = new System.Random(seed);
        var sb = new StringBuilder();
        sb.Append(openers[rng.Next(openers.Length)]).Append(' ');
        sb.Append(middles[rng.Next(middles.Length)]);
        sb.Append("\n\nBook it anyway? (Or fix the shifts in the Shift Manager first.)");
        return sb.ToString();
    }
}
