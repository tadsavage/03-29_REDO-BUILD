using System;
using UnityEngine;

/// <summary>The three kinds of trash. Saved as a number: add new ones at the end.</summary>
public enum TrashKind { Plastic, Wood, Garbage }

/// <summary>How many pieces of each kind are in a can, a dumpster or the bin of a Sanitation Jack.</summary>
[Serializable]
public class TrashLoad
{
    public int plastic, wood, garbage;

    public int Total => plastic + wood + garbage;

    public int Of(TrashKind k) => k == TrashKind.Plastic ? plastic : k == TrashKind.Wood ? wood : garbage;

    public void Add(TrashKind k, int n)
    {
        if (k == TrashKind.Plastic) plastic += n;
        else if (k == TrashKind.Wood) wood += n;
        else garbage += n;
    }

    /// <summary>The kind there is most of; a tie goes garbage, plastic, wood.</summary>
    public TrashKind Most()
    {
        var best = TrashKind.Garbage;
        if (plastic > Of(best)) best = TrashKind.Plastic;
        if (wood > Of(best)) best = TrashKind.Wood;
        return best;
    }
}

/// <summary>Every number and decision about litter (sanitation part 1). Knows nothing about the scene.</summary>
public static class LitterRules
{
    public const int JackCapacity = 20, DumpsterCapacity = 40, CanCapacity = 10, BagSize = 10;
    public const int MaxOnFloor = 150, AlertAt = 40;
    public const float CanRange = 20f;             // a can this close gets used
    public const float NearRadius = 8f;            // pieces this close bother somebody
    public const int NearCount = 3;
    public const float MaxHitPerDay = 4f;
    public const float TripChance = 0.005f;
    public const float BoardChance = 0.04f;        // a pallet set down loses a board
    public const int PickupHour = 5, PickupMinimum = DumpsterCapacity / 2;
    public const int GarbagePickupCost = 60, PlasticPrice = 2, WoodPrice = 3;

    /// <summary>Pieces of garbage one person has to get rid of in an hour.</summary>
    public static float DropsPerHour(float morale) => Mathf.Lerp(1.8f, 0.5f, morale / 100f);

    public static float Habit(string strength, string weakness)
    {
        float h = 1f;
        if (strength == "Tidy" || strength == "Organized") h *= 0.3f;
        if (weakness == "Disorganized" || weakness == "Cuts Corners") h *= 2.5f;
        return h;
    }

    /// <summary>Chance that a piece lands on the floor when no can is in reach.</summary>
    public static float FloorChance(float morale, float habit) => Mathf.Clamp01(Mathf.Lerp(0.9f, 0.15f, morale / 100f) * habit);

    /// <summary>Moves up to <paramref name="most"/> pieces of one kind; what does not fit stays. Returns how many moved.</summary>
    public static int Move(TrashLoad from, TrashLoad to, TrashKind kind, int capacity, int most)
    {
        int n = Mathf.Max(0, Mathf.Min(Mathf.Min(from.Of(kind), most), capacity - to.Total));
        from.Add(kind, -n);
        to.Add(kind, n);
        return n;
    }

    /// <summary>The 05:00 pickup of one dumpster. Under half full it is left alone; a garbage dumpster always costs.</summary>
    public static (int cost, int income) Pickup(TrashKind dumpster, TrashLoad load)
    {
        if (load.Total < PickupMinimum) return (0, 0);
        if (dumpster == TrashKind.Garbage) return (GarbagePickupCost, 0);
        return (0, load.Of(dumpster) * (dumpster == TrashKind.Plastic ? PlasticPrice : WoodPrice));
    }

    /// <summary>Feeling points an hour beside litter costs (half Safe, half Appreciated).</summary>
    public static float HourHit(int piecesNear, float lostToday) =>
        piecesNear < NearCount ? 0f : Mathf.Max(0f, Mathf.Min(1f, MaxHitPerDay - lostToday));
}
