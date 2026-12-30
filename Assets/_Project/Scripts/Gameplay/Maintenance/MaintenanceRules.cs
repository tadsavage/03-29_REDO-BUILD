using System.Collections.Generic;
using UnityEngine;

public enum MachineKind { PalletJack, DockStocker, ReachTruck }

/// <summary>Saved as numbers: append only.</summary>
public enum MachineState { Working, Finishing, Broken, Limping, InBay, FixedOnSite, OutsideOrdered }

public enum FixJob { Repair, Pm }

public enum MachineAlert { None, Broken, Worn, PmLate }

/// <summary>The maintenance shop (2026-12-24): every number and decision, no scene access. Design: docs/superpowers/specs/2026-12-24-maintenance-shop-design.md.</summary>
public static class MaintenanceRules
{
    public const float WearPerHour = 0.8f, Amber = 60f, Red = 85f, Broken = 100f, LimpSpeed = 0.5f, StartDamageMax = 30f;
    /// <summary>Game minutes: getting a dead machine limping, a PM, and how long the outside mechanic takes to arrive.</summary>
    public const int LimpMinutes = 10, PmMinutes = 60, DefaultPmDays = 7;
    public static readonly int[] PmChoices = { 0, 3, 7, 14 };

    public static float Wear(float damage, float drivenMinutes) => Mathf.Clamp(damage + WearPerHour * drivenMinutes / 60f, 0f, Broken);

    /// <summary>How dirty and rusty a machine looks, 0 to 1. Clean again the moment it is fixed; one that is late for its PM looks neglected.</summary>
    public static float Grime(float damage, bool pmDue) => Mathf.Max(Mathf.Clamp01((damage - 15f) / (Red - 15f)), pmDue ? 0.5f : 0f);

    /// <summary>Puffs of smoke a second off the battery: thin from Worn on, thick once it is dead.</summary>
    public static float SmokeRate(float damage) => damage >= Broken ? 22f : damage >= Red ? 13f : damage >= Amber ? 5f : 0f;

    public static int Parts(MachineKind k, FixJob job) => job == FixJob.Pm
        ? k switch { MachineKind.PalletJack => 50, MachineKind.DockStocker => 100, _ => 150 }
        : k switch { MachineKind.PalletJack => 150, MachineKind.DockStocker => 600, _ => 1200 };

    public static int OutsidePrice(MachineKind k) => Parts(k, FixJob.Repair) * 3;

    // ── repairs by the damage, and Crownson (2026-12-30) ─────────────────────────────────────────────────

    /// <summary>Parts for a repair: the share of a whole one that the damage is, a tenth at least.</summary>
    public static int RepairParts(MachineKind k, float damage) => Mathf.RoundToInt(Parts(k, FixJob.Repair) * Mathf.Clamp(damage, 10f, Broken) / Broken);
    public static int CrownsonPrice(MachineKind k, float damage) => RepairParts(k, damage) * 3;

    /// <summary>Game minutes Crownson takes to get here, and his hour of work for every 10% of damage.</summary>
    public const int CrownsonArrives = 24 * 60;
    public static int CrownsonMinutes(float damage) => Mathf.Max(1, Mathf.CeilToInt(Mathf.Clamp(damage, 0f, Broken) / 10f - 0.001f)) * 60;

    /// <summary>What is wrong with it, by the life left (80, 60, 40, 20, 10%). Words only for now.</summary>
    public static List<string> Faults(float damage, bool forksOff)
    {
        var list = new List<string>();
        if (damage >= 20f) list.Add("horn is dead");
        if (damage >= 40f) list.Add("steering pulls");
        if (damage >= 60f) list.Add("mast will not lift");
        if (damage >= 80f) list.Add("drive motor is failing");
        if (forksOff) list.Add("forks snapped off");
        else if (damage >= 90f) list.Add("forks will not reach out");
        return list;
    }

    /// <summary>Game minutes of work. Fixed where it stands takes twice as long as in a bay.</summary>
    public static int BayMinutes(MachineKind k, FixJob job, int level, bool onSite)
    {
        int work = job == FixJob.Pm ? PmMinutes : k switch { MachineKind.PalletJack => 60, MachineKind.DockStocker => 120, _ => 180 };
        return Mathf.RoundToInt(work * (onSite ? 2 : 1) / GrowthRules.HandPace(level));
    }

    public static bool PmDue(int pmDays, long lastPm, long now) => pmDays > 0 && now - lastPm >= pmDays * 1440L;

    /// <summary>A PM never takes a machine from its work, nor the last working one of its kind while there is work for it.</summary>
    public static bool MayTakeForPm(bool busy, bool carrying, int otherWorkingOfKind, bool workWaiting) =>
        !busy && !carrying && (otherWorkingOfKind > 0 || !workWaiting);

    /// <summary>Whose turn it is, lowest first: the player's choice, one that somebody is stuck behind, any other broken one, a PM. -1 = nothing to do for a mechanic.</summary>
    public static int Turn(bool playersChoice, MachineState s, bool holdingUp, bool pmDue) => s switch
    {
        MachineState.Broken => playersChoice ? 0 : holdingUp ? 1 : 2,
        MachineState.Working => pmDue ? 3 : -1,
        _ => -1
    };

    /// <summary>A broken machine that is in other people's way: somebody waits behind it, or it stands in an aisle or on a staging lane.</summary>
    public static bool InTheWay(bool holdingUp, bool inAisle, bool onLane) => holdingUp || inAisle || onLane;

    /// <summary>Work on it was broken off: only a PM and it can go on working, or it still does not run.</summary>
    public static MachineState Unfinished(float damage) => damage >= Broken ? MachineState.Broken : MachineState.Working;

    /// <summary>What the player hears about it: the worst thing only, and nothing while it is being taken care of.</summary>
    public static MachineAlert AlertFor(MachineState s, float damage, int pmDays, long lastPm, long now) => s switch
    {
        MachineState.Broken => MachineAlert.Broken,
        MachineState.Working => damage >= Red ? MachineAlert.Worn : PmDue(pmDays, lastPm, now - 1440) ? MachineAlert.PmLate : MachineAlert.None,
        _ => MachineAlert.None
    };

    /// <summary>A loaded machine never parks: it finishes first.</summary>
    public static MachineState OnBroken(bool busy, bool carrying) => busy || carrying ? MachineState.Finishing : MachineState.Broken;

    /// <summary>A repair under way starts again after a load; an ordered outside mechanic still comes.</summary>
    public static MachineState AfterLoad(MachineState saved) =>
        saved is MachineState.Limping or MachineState.InBay or MachineState.FixedOnSite ? MachineState.Broken : saved;

    /// <summary>Machines out of a save from before the shop: 0 to 30, so they do not all come due together.</summary>
    public static float StartDamage(float roll01) => Mathf.Clamp01(roll01) * StartDamageMax;
}
