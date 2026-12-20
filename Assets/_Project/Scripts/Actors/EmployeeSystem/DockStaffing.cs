using System.Collections.Generic;
using System.Text;
using GameCore.Inventory;
using UnityEngine;

/// <summary>
/// "Who is on the dock at that time?" - the ONE answer the Scheduler's crew strip, its booking warning, the Buyer and HAL 9000 all
/// read (Tad, 2026-12-19). Counts the crew whose shift (Shift Manager, key 5) covers a dock block:
///  - INBOUND (a delivery): Receivers check it in, Dock Stockers offload it.
///  - OUTBOUND (a pickup, recurring or bulk): Order Selectors / Reach Truck operators pick it, Dock Stockers load it.
/// A job is UNSTAFFED when one of its roles has nobody on shift. Otherwise the crew is weighed against the IDEAL crew for the trailers
/// already booked in that half hour (<see cref="IdealFor"/>, see LevelFor): room to spare, FULL, STRETCHED (short of the ideal),
/// SWAMPED (under half of it).
/// Someone with no schedule yet works around the clock (<see cref="ShiftClock.ShouldBeWorking"/>), so they count everywhere.
/// While shifts are switched off (HAL 9000 playing) everyone on the payroll counts.
/// </summary>
public static class DockStaffing
{
    public enum Job { Inbound, Outbound }
    /// <summary>Worst first (code compares with &lt;).</summary>
    public enum Level { Unstaffed, Swamped, Stretched, Full, Staffed }

    public struct Crew
    {
        public int Receivers, DockStockers, Selectors, ReachTrucks;
        /// <summary>Not dock roles: shown on the Scheduler's crew card only.</summary>
        public int Buyers, Security;
        public int Pickers => Selectors + ReachTrucks;
    }

    public static Job JobFor(AppointmentKind kind) => kind == AppointmentKind.Inbound ? Job.Inbound : Job.Outbound;

    // ── counting ──────────────────────────────────────────────────────────────────────────────────

    private static readonly Dictionary<long, Crew> s_cache = new();
    private static float s_cacheTime = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_cache.Clear(); s_cacheTime = -10f; s_caseWork.Clear(); s_caseWorkTime = -10f; }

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
                case EmployeeRole.Buyer: c.Buyers++; break;
                case EmployeeRole.Security: c.Security++; break;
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

    // ── booked trailers ───────────────────────────────────────────────────────────────────────────

    /// <summary>One half hour: the crew on shift and the trailers already booked in it (Tad, 2026-12-19: "the crew strip should
    /// count trailers already booked too").</summary>
    public struct Slot
    {
        public Crew Crew;
        public int Inbound, Outbound;
        /// <summary>Pickups that still have case-pick (selector) work on them. A pre-booked recurring hold with no orders yet
        /// counts (recurring orders are case picks); a bulk trailer (full pallets only) does not.</summary>
        public int CaseOutbound;
        public int Total => Inbound + Outbound;
    }

    /// <summary>The crew a half hour SHOULD have for the trailers booked in it (Tad, 2026-12-19), each rounded up:
    /// a dock stocker per trailer, a reach truck per 2 trailers, 1.5 order selectors per pickup with case-pick work,
    /// a receiver per 2 deliveries.</summary>
    public struct Ideal
    {
        public int DockStockers, ReachTrucks, Selectors, Receivers;
    }

    public static Ideal IdealFor(Slot s) => new Ideal
    {
        DockStockers = s.Total,
        ReachTrucks = Mathf.CeilToInt(s.Total / 2f),
        Selectors = Mathf.CeilToInt(s.CaseOutbound * 1.5f - 0.0001f),
        Receivers = Mathf.CeilToInt(s.Inbound / 2f),
    };

    // Case work per appointment, cached like the crew (the strip asks for every half hour of every day shown).
    private static readonly Dictionary<string, bool> s_caseWork = new();
    private static float s_caseWorkTime = -10f;

    static bool HasCaseWork(DockAppointment a)
    {
        if (a.Kind == AppointmentKind.Bulk || a.Kind == AppointmentKind.Wholesale) return false;
        if (a.OrderIds == null || a.OrderIds.Count == 0) return true;
        if (Time.realtimeSinceStartup - s_caseWorkTime > 2f) { s_caseWork.Clear(); s_caseWorkTime = Time.realtimeSinceStartup; }
        if (a.Id != null && s_caseWork.TryGetValue(a.Id, out bool known)) return known;
        bool any = false;
        if (GameCore.Services.ServiceLocator.TryGet(out OrderService orders) && orders != null)
            foreach (var id in a.OrderIds)
            {
                OrderData o = null;
                foreach (var x in orders.ActiveOrders) if (x != null && x.OrderId == id) { o = x; break; }
                if (o != null && OrderPickEstimate.For(o).looseCases > 0) { any = true; break; }
            }
        if (a.Id != null) s_caseWork[a.Id] = any;
        return any;
    }

    /// <summary>The crew and the booked trailers at a dock block. <paramref name="ignoreId"/> leaves one appointment out (the one
    /// being moved, so it is not counted against its own new slot).</summary>
    public static Slot SlotAt(int day, int block, string ignoreId = null)
    {
        var s = new Slot { Crew = ForBlock(day, block) };
        if (GameCore.Services.ServiceLocator.TryGet(out DockScheduleService dock) && dock != null)
            foreach (var a in dock.GetBlock(day, block))
            {
                if (a == null || (ignoreId != null && a.Id == ignoreId)) continue;
                if (a.Kind == AppointmentKind.Inbound) s.Inbound++;
                else { s.Outbound++; if (HasCaseWork(a)) s.CaseOutbound++; }
            }
        return s;
    }

    // ── judging ───────────────────────────────────────────────────────────────────────────────────
    // The ideal-crew rule (Tad, 2026-12-19, IdealFor): a dock stocker per trailer, a reach truck per 2 trailers, 1.5 selectors per
    // pickup with case-pick work, a receiver per 2 deliveries. A job is weighed on the roles it uses:
    //  - a delivery: Receivers, Dock Stockers, Reach Trucks (putaway);
    //  - a pickup: Dock Stockers, Reach Trucks, and Selectors when it has case-pick work.
    // For each role the load is ideal / on shift; the scarcest role decides: up to 1 = fine (exactly 1 = FULL), over 1 = STRETCHED,
    // over 2 = SWAMPED. A role with nobody on shift but some needed counts as half a person (1 needed = stretched, 2+ = swamped).
    // UNSTAFFED is unchanged: nobody to check in / pick the job, or no dock stocker at all.

    public static Level LevelFor(Job job, Slot s, int extra = 0, bool extraCaseWork = true)
    {
        var c = s.Crew;
        int people = job == Job.Inbound ? c.Receivers : c.Pickers;
        if (people == 0 || c.DockStockers == 0) return Level.Unstaffed;
        if (job == Job.Inbound) s.Inbound += extra;
        else { s.Outbound += extra; if (extraCaseWork) s.CaseOutbound += extra; }
        var ideal = IdealFor(s);
        float load = Mathf.Max(Load(ideal.DockStockers, c.DockStockers), Load(ideal.ReachTrucks, c.ReachTrucks));
        load = Mathf.Max(load, job == Job.Inbound ? Load(ideal.Receivers, c.Receivers) : Load(ideal.Selectors, c.Selectors));
        if (load > 2f) return Level.Swamped;
        if (load > 1f) return Level.Stretched;
        if (load >= 1f) return Level.Full;
        return Level.Staffed;
    }

    static float Load(int needed, int onShift) => needed <= 0 ? 0f : needed / Mathf.Max(0.5f, onShift);

    /// <summary>Does a <paramref name="kind"/> trailer bring case-pick (selector) work? Pickups do, bulk / wholesale full-pallet loads
    /// do not.</summary>
    public static bool KindHasCaseWork(AppointmentKind kind) =>
        kind != AppointmentKind.Inbound && kind != AppointmentKind.Bulk && kind != AppointmentKind.Wholesale;

    /// <summary>Too many trailers for the crew, or nobody at all: what the warning popup, the Buyer and HAL avoid.</summary>
    public static bool IsOverbooked(Level l) => l <= Level.Stretched;

    /// <summary>The worst block of an appointment of <paramref name="span"/> blocks starting at <paramref name="block"/>, with
    /// <paramref name="extra"/> more trailers of this job (1 = "if I book this one too").</summary>
    public static Level Worst(Job job, int day, int block, int span, string ignoreId, int extra, out Slot worstSlot, bool extraCaseWork = true)
    {
        worstSlot = SlotAt(day, block, ignoreId);
        var worst = LevelFor(job, worstSlot, extra, extraCaseWork);
        for (int i = 1; i < Mathf.Max(1, span) && block + i < DockScheduleService.BlocksPerDay; i++)
        {
            var s = SlotAt(day, block + i, ignoreId);
            var l = LevelFor(job, s, extra, extraCaseWork);
            if (l < worst) { worst = l; worstSlot = s; }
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
        return LevelFor(job, new Slot { Crew = c }) != Level.Unstaffed;
    }

    /// <summary>The automatic bookers' rule (the Buyer, HAL 9000): may a <paramref name="kind"/> appointment go in this slot?
    /// Never where a role it needs has nobody on shift (unless nobody in that role is hired at all: waiting would wait for ever, so it
    /// books and says so in <paramref name="why"/>). A slot where this trailer would leave the crew STRETCHED (short of
    /// the ideal crew) is refused unless <paramref name="allowStretched"/>: the bookers look for a slot with crew to spare first, and take a
    /// stretched one only when there is none (<paramref name="busy"/> then says so).</summary>
    public static bool AutoBookAllowed(AppointmentKind kind, int day, int block, int span, string ignoreId, bool allowStretched,
                                       out string why, out bool busy)
    {
        var job = JobFor(kind);
        var level = Worst(job, day, block, span, ignoreId, 1, out var slot, KindHasCaseWork(kind));
        busy = level == Level.Stretched || level == Level.Swamped;
        string where = $"{DockScheduleService.BlockLabel(block)} on day {day}";
        if (level == Level.Unstaffed)
        {
            if (!AnyoneHiredFor(job)) { why = $"nobody is hired to {(job == Job.Inbound ? "unload a delivery" : "pick and load a pickup")} at all"; return true; }
            why = $"{where}: {Describe(job, slot.Crew)}";
            return false;
        }
        if (busy)
        {
            why = $"{where}: {Describe(job, slot.Crew)}, {Booked(slot)} already";
            return allowStretched;
        }
        why = null;
        return true;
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

    /// <summary>"3 deliveries + 1 pickup booked" / "nothing booked".</summary>
    public static string Booked(Slot s)
    {
        if (s.Total == 0) return "nothing booked";
        var parts = new List<string>();
        if (s.Inbound > 0) parts.Add(N(s.Inbound, "delivery", "deliveries"));
        if (s.Outbound > 0) parts.Add(N(s.Outbound, "pickup", "pickups"));
        return string.Join(" + ", parts) + " booked";
    }

    public static string LevelWord(Level l) => l switch
    {
        Level.Unstaffed => "NOBODY TO DO IT",
        Level.Swamped => "SWAMPED",
        Level.Stretched => "stretched",
        Level.Full => "full - no room for another",
        _ => "room to spare",
    };

    public static Color LevelColor(Level l) => l switch
    {
        Level.Unstaffed => new Color(0.93f, 0.30f, 0.27f),
        Level.Swamped => new Color(0.95f, 0.42f, 0.22f),
        Level.Stretched => new Color(0.98f, 0.62f, 0.20f),
        Level.Full => new Color(0.96f, 0.84f, 0.30f),
        _ => new Color(0.30f, 0.80f, 0.45f),
    };

    /// <summary>The cheeky booking warning (Scheduler popup) for a slot whose crew would be STRETCHED by one more trailer.</summary>
    public static string RoastBusy(Job job, Slot slot, string when, int seed)
    {
        var c = slot.Crew;
        string crewWords = job == Job.Inbound
            ? $"{N(c.Receivers, "receiver", "receivers")} and {N(c.DockStockers, "dock stocker", "dock stockers")}"
            : $"{N(c.Pickers, "selector", "selectors")} and {N(c.DockStockers, "dock stocker", "dock stockers")}";
        string booked = Booked(slot).Replace(" booked", "");
        string[] openers = { "Easy, tiger.", "Whoa there.", "Hmm. Counting heads...", "Boss, a word.", "Pump the brakes." };
        string[] middles =
        {
            $"At {when} you already have {booked} for {crewWords}. One more and somebody is crying in the break room.",
            $"{when}: {booked} already, and only {crewWords} on shift. This one waits in line at the door - and you pay for the wait.",
            $"{crewWords} at {when}, juggling {booked}. Add another and they'll need a third arm. Each.",
        };
        var rng = new System.Random(seed);
        return $"{openers[rng.Next(openers.Length)]} {middles[rng.Next(middles.Length)]}\n\nBook it anyway? (Or pick a quieter slot, or add crew in the Shift Manager.)";
    }

    /// <summary>The cheeky booking warning (Scheduler popup) for a slot nobody can work.</summary>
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
