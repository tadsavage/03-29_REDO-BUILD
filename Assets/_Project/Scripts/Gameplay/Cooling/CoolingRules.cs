using System;
using System.Collections.Generic;

public enum CoolingStage { Running, Servicing, Broken, Repairing, Replacing }   // append only: saved as int
public enum CoolingEvent { None, BrokeDown, Serviced, Repaired, Replaced }

/// <summary>One cooling unit as saved: the lowest corner square of its footprint, its quarter turns, and its state.</summary>
[Serializable]
public class CoolingUnitRecord
{
    public int id, x, y, turns, stage;
    public bool finished;                                // broken beyond repair
    public float hoursLeft = CoolingRules.ServiceHours;  // running hours to maintenance; below 0 = overdue
    public float workMinutes;                            // the tech is done in this many game minutes of work
    public bool off;                                     // the player's switch
    public int order;                                    // the CoolingStage a tech is coming for, 0 = nobody is
    public bool outside;                                 // the company's tech, paid in advance; else one of our own
    public long due;                                     // the company's van sets off for us from this game minute on

    public CoolingStage Stage { get => (CoolingStage)stage; set => stage = (int)value; }
    public bool Working => Stage == CoolingStage.Running;
    /// <summary>Not broken, nobody works on it, and switched on.</summary>
    public bool On => Working && !off;
    public bool Overdue => Working && hoursLeft < 0f;
}

/// <summary>A room's climate as saved. Rooms follow from the walls, so it is found again by one of its squares.</summary>
[Serializable] public class CoolingRoomRecord { public int x, y; public float temp, setpoint; }
/// <summary>A ladder up an outside wall: the wall's square and which side of it the ladder is on (0 = +X, 1 = +Z, 2 = -X, 3 = -Z).</summary>
[Serializable] public class RoofLadderRecord { public int id, x, y, side; }
[Serializable] public class PalletCold { public string id; public float credit; }

[Serializable]
public class CoolingState
{
    public List<CoolingUnitRecord> units = new();
    public List<CoolingRoomRecord> rooms = new();
    public List<PalletCold> cold = new();
    public List<RoofLadderRecord> ladders = new();
    public int nextId = 1, day;
    public float kwhToday, costToday, owed;
}

/// <summary>
/// Every number and decision of the ammonia cooling (Mr Savage, 2026-12-24). Pure, tested. Runtime: <see cref="CoolingService"/>.
/// Design: docs/superpowers/specs/2026-12-24-ammonia-cooling-design.md
/// </summary>
public static class CoolingRules
{
    public const int ItemId = 985, Price = 75000;
    public const int Length = 4, Depth = 3;              // squares on the roof

    // -25 F = ice cream, -10 = frozen groceries, 34 to 36 = perishables (Mr Savage, 2026-12-25).
    public const float Outside = 75f, MinSet = -25f, MaxSet = 60f, StartSet = 36f, SetStep = 1f;
    public const float SquaresPerUnit = 400f, CoolingPerHour = 12f, WarmingPerHour = 6f, Freezing = 32f;

    public const float FullKw = 220f, PricePerKwh = 0.42f;

    public const float ServiceHours = 240f, ServiceSoonHours = 24f, ServiceMinutes = 60f;
    public const float RepairMinutes = 180f, ReplaceMinutes = 360f;
    public const int ServicePrice = 3000, RepairPrice = 20000;
    public const float BreakdownPerDay = 0.10f, FinishedShare = 0.30f;

    /// <summary>A unit that is behind on its maintenance cools half as well for the same power. Mr Savage: the player is not told.</summary>
    public const float NeglectedStrength = 0.5f;

    // The company's tech is paid in advance; our own only needs the parts. Coming for nothing costs the price of a visit.
    public const int VisitPrice = ServicePrice, OwnServiceParts = 500, OwnRepairParts = 6000;
    public const int VisitMin = 60, VisitMax = 150;     // game minutes until the van sets off
    public const float LadderWaitSeconds = 60f;         // real seconds he waits for a way up
    public const int LadderId = 1016, LadderPrice = 4500;

    /// <summary>At this temperature stock keeps twice as long; from <see cref="NoGain"/> up it keeps no longer than outside.</summary>
    public const float FullCold = 36f, NoGain = 60f;

    // ── temperature ──────────────────────────────────────────────────────────────────────────────────────

    public static float Strength(CoolingUnitRecord u) => !u.On ? 0f : u.Overdue ? NeglectedStrength : 1f;

    /// <summary>How many degrees the running units can take off this room. <paramref name="running"/> = their strengths added up.</summary>
    public static float Power(int squares, float running) => (Outside - MinSet) * running * SquaresPerUnit / Math.Max(1, squares);

    /// <summary>The coldest this room can get with this many running units.</summary>
    public static float LowestTemp(int squares, float running) => Outside - Math.Min(Outside - MinSet, Power(squares, running));

    public static float Step(float temp, float setpoint, int squares, float running, float minutes)
    {
        float goal = running > 0 ? Math.Max(setpoint, LowestTemp(squares, running)) : Outside;
        float most = (goal < temp ? CoolingPerHour : WarmingPerHour) * minutes / 60f;
        return Math.Abs(goal - temp) <= most ? goal : temp + Math.Sign(goal - temp) * most;
    }

    /// <summary>How hard each running unit works, 0 to 1: flat out until the room is at its setpoint, then just enough to hold it.</summary>
    public static float Effort(float temp, float setpoint, int squares, float running)
    {
        if (running <= 0 || temp < setpoint - 0.05f) return 0f;   // colder than asked for: they wait
        if (temp > setpoint + 0.05f) return 1f;
        return Math.Min(1f, (Outside - setpoint) / Power(squares, running));
    }

    public static float ClampSet(float f) => Math.Max(MinSet, Math.Min(MaxSet, f));

    // ── what cold does to stock ──────────────────────────────────────────────────────────────────────────

    /// <summary>0 = no gain, 1 = keeps twice as long, 1.5 = deep frozen (0 F and below), four times as long.</summary>
    public static float Coldness(float temp) => temp < Freezing ? 1f + 0.5f * Math.Min(1f, (Freezing - temp) / Freezing)
        : Math.Max(0f, Math.Min(1f, (NoGain - temp) / (NoGain - FullCold)));

    /// <summary>How icy a room looks: 0 above freezing, a first touch at 32 F, everything at -10 F.</summary>
    public static float Frost(float temp) => temp > Freezing + 0.5f ? 0f : 0.25f + 0.75f * Math.Max(0f, Math.Min(1f, (Freezing - temp) / 42f));

    public static float LastsTimes(float temp) => 1f / (1f - 0.5f * Coldness(temp));

    /// <summary>Counts time in the cold; returns how many days the code date moves back now. A day is given once half of it is earned (a bit
    /// earlier, so that it is there before midnight): that way 3 days become exactly 6.</summary>
    public static int AddCold(ref float credit, float coldness, float hours)
    {
        credit += 0.5f * coldness * hours / 24f;
        int days = 0;
        while (credit >= 0.47f) { credit -= 1f; days++; }
        return days;
    }

    // ── maintenance and breakdowns ───────────────────────────────────────────────────────────────────────

    public static float BreakdownChance(float minutes) => 1f - (float)Math.Pow(1f - BreakdownPerDay, minutes / 1440f);

    /// <summary>Runs one unit for some minutes. <paramref name="roll"/> gives 0..1. Work only goes on while a tech is at it (<paramref name="attended"/>).</summary>
    public static CoolingEvent StepUnit(CoolingUnitRecord u, bool running, float minutes, Func<float> roll, bool attended = true)
    {
        switch (u.Stage)
        {
            case CoolingStage.Running:
                if (!running) return CoolingEvent.None;
                u.hoursLeft -= minutes / 60f;
                if (u.hoursLeft >= 0f || roll() >= BreakdownChance(minutes)) return CoolingEvent.None;
                u.Stage = CoolingStage.Broken;
                u.finished = roll() < FinishedShare;
                return CoolingEvent.BrokeDown;
            case CoolingStage.Broken: return CoolingEvent.None;
            default:
                if (!attended) return CoolingEvent.None;
                u.workMinutes -= minutes;
                if (u.workMinutes > 0f) return CoolingEvent.None;
                var done = u.Stage == CoolingStage.Servicing ? CoolingEvent.Serviced : u.Stage == CoolingStage.Repairing ? CoolingEvent.Repaired : CoolingEvent.Replaced;
                u.Stage = CoolingStage.Running;
                u.workMinutes = 0f; u.finished = false; u.hoursLeft = ServiceHours; u.order = 0; u.outside = false; u.due = 0;
                return done;
        }
    }

    /// <summary>What the unit needs now: the job, its price and how long it takes. Price 0 = nothing can be done now.</summary>
    public static (CoolingStage job, int price, float minutes) Job(CoolingUnitRecord u) => u.Stage switch
    {
        CoolingStage.Running => (CoolingStage.Servicing, ServicePrice, ServiceMinutes),
        CoolingStage.Broken when u.finished => (CoolingStage.Replacing, Price, ReplaceMinutes),
        CoolingStage.Broken => (CoolingStage.Repairing, RepairPrice, RepairMinutes),
        _ => (u.Stage, 0, 0f),
    };

    public static void StartJob(CoolingUnitRecord u) { var (job, price, minutes) = Job(u); if (price > 0) { u.Stage = job; u.workMinutes = minutes; } }

    /// <summary>What our own tech needs for it. 0 = not a job for one man with a toolbox: a new unit comes from the company.</summary>
    public static int OwnParts(CoolingUnitRecord u) => u.Stage == CoolingStage.Broken ? (u.finished ? 0 : OwnRepairParts) : u.Working ? OwnServiceParts : 0;

    /// <summary>Paid to the company for work that has not begun.</summary>
    public static int PaidAhead(CoolingUnitRecord u) => u.order != 0 && u.outside && (u.Working || u.Stage == CoolingStage.Broken) ? PriceOf((CoolingStage)u.order) : 0;
    public static int PriceOf(CoolingStage job) => job == CoolingStage.Servicing ? ServicePrice : job == CoolingStage.Repairing ? RepairPrice : job == CoolingStage.Replacing ? Price : 0;

    /// <summary>What comes back when the tech could not get up: everything but the visit.</summary>
    public static int RefundWithoutLadder(CoolingUnitRecord u, bool payVisit) => Math.Max(0, PaidAhead(u) - (payVisit ? VisitPrice : 0));

    /// <summary>The work was left half done and nobody comes back for it.</summary>
    public static void Undone(CoolingUnitRecord u)
    {
        u.Stage = u.Stage == CoolingStage.Servicing ? CoolingStage.Running : u.Stage == CoolingStage.Running ? CoolingStage.Running : CoolingStage.Broken;
        u.workMinutes = 0f; Cancel(u);
    }

    public static void Cancel(CoolingUnitRecord u) { u.order = 0; u.outside = false; u.due = 0; }

    /// <summary>What selling pays. <paramref name="refund"/> = the normal sell-back. Broken = less the repair, finished = scrap. A tech who is not here yet is paid back.</summary>
    public static int SellValue(CoolingUnitRecord u, int refund) =>
        (u.finished ? 0 : u.Stage == CoolingStage.Broken ? Math.Max(0, refund - RepairPrice) : refund) + PaidAhead(u);

    // ── words ────────────────────────────────────────────────────────────────────────────────────────────

    public static string Line(CoolingUnitRecord u)
    {
        if (u.order != 0 && (u.Working || u.Stage == CoolingStage.Broken)) return u.Working ? "tech is coming" : "BROKEN, tech is coming";
        switch (u.Stage)
        {
            case CoolingStage.Running: return u.hoursLeft >= 0f ? $"maintenance in {Math.Ceiling(u.hoursLeft):0} h" : $"OVERDUE {Math.Ceiling(-u.hoursLeft):0} h";
            case CoolingStage.Broken: return u.finished ? "BEYOND REPAIR" : "BROKEN DOWN";
            default:
                string what = u.Stage == CoolingStage.Servicing ? "maintenance" : u.Stage == CoolingStage.Repairing ? "repair" : "new unit";
                int m = (int)Math.Ceiling(u.workMinutes);
                return m >= 60 ? $"{what}, {m / 60} h {m % 60:00} min left" : $"{what}, {m} min left";
        }
    }
}
