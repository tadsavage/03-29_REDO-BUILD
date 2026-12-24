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
    public float workMinutes;                            // the mechanic is done in this many game minutes

    public CoolingStage Stage { get => (CoolingStage)stage; set => stage = (int)value; }
    public bool Working => Stage == CoolingStage.Running;
    public bool Overdue => Working && hoursLeft < 0f;
}

/// <summary>A room's climate as saved. Rooms follow from the walls, so it is found again by one of its squares.</summary>
[Serializable] public class CoolingRoomRecord { public int x, y; public float temp, setpoint; }
[Serializable] public class PalletCold { public string id; public float credit; }

[Serializable]
public class CoolingState
{
    public List<CoolingUnitRecord> units = new();
    public List<CoolingRoomRecord> rooms = new();
    public List<PalletCold> cold = new();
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

    public const float Outside = 75f, MinSet = 30f, MaxSet = 60f, StartSet = 36f, SetStep = 1f;
    public const float SquaresPerUnit = 400f, DegreesPerHour = 6f;

    public const float FullKw = 100f, PricePerKwh = 0.42f;

    public const float ServiceHours = 240f, ServiceSoonHours = 24f, ServiceMinutes = 120f;
    public const float RepairMinutes = 360f, ReplaceMinutes = 720f;
    public const int ServicePrice = 3000, RepairPrice = 20000;
    public const float BreakdownPerDay = 0.10f, FinishedShare = 0.30f;

    /// <summary>At this temperature stock keeps twice as long; from <see cref="NoGain"/> up it keeps no longer than outside.</summary>
    public const float FullCold = 36f, NoGain = 60f;

    // ── temperature ──────────────────────────────────────────────────────────────────────────────────────

    /// <summary>How many degrees the running units can take off this room.</summary>
    public static float Power(int squares, int running) => (Outside - MinSet) * running * SquaresPerUnit / Math.Max(1, squares);

    /// <summary>The coldest this room can get with this many running units.</summary>
    public static float LowestTemp(int squares, int running) => Outside - Math.Min(Outside - MinSet, Power(squares, running));

    public static float Step(float temp, float setpoint, int squares, int running, float minutes)
    {
        float goal = running > 0 ? Math.Max(setpoint, LowestTemp(squares, running)) : Outside;
        float most = DegreesPerHour * minutes / 60f;
        return Math.Abs(goal - temp) <= most ? goal : temp + Math.Sign(goal - temp) * most;
    }

    /// <summary>How hard each running unit works, 0 to 1: flat out until the room is at its setpoint, then just enough to hold it.</summary>
    public static float Effort(float temp, float setpoint, int squares, int running)
    {
        if (running <= 0 || temp < setpoint - 0.05f) return 0f;   // colder than asked for: they wait
        if (temp > setpoint + 0.05f) return 1f;
        return Math.Min(1f, (Outside - setpoint) / Power(squares, running));
    }

    public static float ClampSet(float f) => Math.Max(MinSet, Math.Min(MaxSet, f));

    // ── what cold does to stock ──────────────────────────────────────────────────────────────────────────

    /// <summary>0 = no gain, 1 = keeps twice as long.</summary>
    public static float Coldness(float temp) => Math.Max(0f, Math.Min(1f, (NoGain - temp) / (NoGain - FullCold)));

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

    /// <summary>Runs one unit for some minutes. <paramref name="roll"/> gives 0..1.</summary>
    public static CoolingEvent StepUnit(CoolingUnitRecord u, bool running, float minutes, Func<float> roll)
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
                u.workMinutes -= minutes;
                if (u.workMinutes > 0f) return CoolingEvent.None;
                var done = u.Stage == CoolingStage.Servicing ? CoolingEvent.Serviced : u.Stage == CoolingStage.Repairing ? CoolingEvent.Repaired : CoolingEvent.Replaced;
                u.Stage = CoolingStage.Running;
                u.workMinutes = 0f; u.finished = false; u.hoursLeft = ServiceHours;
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

    /// <summary>What selling pays. <paramref name="refund"/> = the normal sell-back. Broken = less the repair, finished = scrap.</summary>
    public static int SellValue(CoolingUnitRecord u, int refund) =>
        u.finished ? 0 : u.Stage == CoolingStage.Broken ? Math.Max(0, refund - RepairPrice) : refund;

    // ── words ────────────────────────────────────────────────────────────────────────────────────────────

    public static string Line(CoolingUnitRecord u)
    {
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
