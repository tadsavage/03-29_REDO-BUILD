using System;
using System.Collections.Generic;

public enum PestContract { Never, Monthly, Weekly, Daily }

[Serializable]
public class PestRat { public int id; public long born; public string nest = ""; }

[Serializable]
public class PestNest { public string pallet; public float gnawed; }

/// <summary>Saved as SaveData.pests.</summary>
[Serializable]
public class PestState
{
    public List<PestRat> rats = new();
    public List<PestNest> nests = new();
    public List<string> ruined = new();          // pallets the rats ruined (brown, not green)
    public int nextId = 1;
    public long since = -1;                      // game hour the first rat came; -1 = none since the last clean sweep
    public long lastHour = -1;
    public int contract;                         // PestContract
    public long nextVisit = -1;                  // game hour; -1 = nobody booked
}

/// <summary>Every number of the infestation (2026-12-24). Pure, so it can be tested. Time is in game hours (day * 24 + hour).</summary>
public static class PestRules
{
    public const int Cap = 24;
    public const int NightFrom = 20, NightTo = 6, BreedHour = 2, VisitHour = 9;
    public const float RotChance = 0.04f, MessChance = 0.008f, MaxChance = 0.2f;   // per game hour, for a first rat
    public const float GnawPerHour = 1f / 36f, GnawPerAgeDay = 0.35f;               // part of a pallet, per rat
    public const int RatsPerNest = 3;
    public const float GrownDays = 6f, BabyScale = 0.8f, GrownScale = 2.8f;
    public const int VisitCost = 400, CallCost = 600;

    public static bool IsNight(int hourOfDay) => hourOfDay >= NightFrom || hourOfDay < NightTo;

    public static int DaysBetween(PestContract c) => c == PestContract.Daily ? 1 : c == PestContract.Weekly ? 7 : c == PestContract.Monthly ? 30 : 0;

    /// <summary>How much of the usual chance of a first rat is left with this contract.</summary>
    public static float Deterrent(PestContract c) => c == PestContract.Daily ? 0.1f : c == PestContract.Weekly ? 0.35f : c == PestContract.Monthly ? 0.7f : 1f;

    /// <summary>Chance per rat that one visit gets it. A phone call counts like a weekly visit.</summary>
    public static float CatchChance(PestContract c) => c == PestContract.Daily ? 0.85f : c == PestContract.Weekly ? 0.65f : c == PestContract.Monthly ? 0.5f : 0.65f;

    public static float ArrivalChance(int oldRot, int messes, PestContract c) =>
        Math.Min(MaxChance, oldRot * RotChance + messes * MessChance) * Deterrent(c);

    /// <summary>One rat breeds, then those two, then those four... up to the cap.</summary>
    public static int Births(int rats) => rats <= 0 ? 0 : Math.Min(rats, Cap - Math.Min(rats, Cap));

    public static float AgeDays(PestRat r, long hour) => Math.Max(0L, hour - r.born) / 24f;

    public static float Scale(float ageDays) => BabyScale + (GrownScale - BabyScale) * Math.Max(0f, Math.Min(1f, ageDays / GrownDays));

    /// <summary>What one rat gnaws off a pallet in an hour in the nest.</summary>
    public static float Gnaw(float ageDays) => GnawPerHour * (1f + GnawPerAgeDay * Math.Max(0f, Math.Min(GrownDays, ageDays)));

    public static void Add(PestState s, long hour)
    {
        if (s.rats.Count >= Cap) return;
        if (s.rats.Count == 0) s.since = hour;
        s.rats.Add(new PestRat { id = s.nextId++, born = hour });
    }

    public static bool Remove(PestState s, int id)
    {
        if (s.rats.RemoveAll(r => r.id == id) == 0) return false;
        if (s.rats.Count == 0) { s.since = -1; s.nests.Clear(); }
        return true;
    }

    public static void Breed(PestState s, long hour)
    {
        for (int i = Births(s.rats.Count); i > 0; i--) Add(s, hour);
    }

    /// <summary>Dawn: every rat picks a nest, a family of <see cref="RatsPerNest"/> to a pallet, pallets already gnawed first.
    /// <paramref name="pallets"/> = stock pallets they can live in, best first.</summary>
    public static void Settle(PestState s, IReadOnlyList<string> pallets)
    {
        s.nests.RemoveAll(n => !Contains(pallets, n.pallet));
        int need = (s.rats.Count + RatsPerNest - 1) / RatsPerNest;
        for (int i = 0; i < pallets.Count && s.nests.Count < need; i++)
            if (!s.nests.Exists(n => n.pallet == pallets[i])) s.nests.Add(new PestNest { pallet = pallets[i] });
        for (int i = 0; i < s.rats.Count; i++)
            s.rats[i].nest = s.nests.Count == 0 ? "" : s.nests[i / RatsPerNest % s.nests.Count].pallet;
    }

    /// <summary>One daytime hour of gnawing. Returns the pallets that are now ruined; they stop being nests.</summary>
    public static List<string> GnawHour(PestState s, long hour, Func<string, bool> canRuin = null)
    {
        var done = new List<string>();
        foreach (var r in s.rats)
        {
            var n = s.nests.Find(x => x.pallet == r.nest);
            if (n != null) n.gnawed += Gnaw(AgeDays(r, hour));
        }
        for (int i = s.nests.Count - 1; i >= 0; i--)
        {
            if (s.nests[i].gnawed < 1f || (canRuin != null && !canRuin(s.nests[i].pallet))) continue;   // in somebody's hands: later
            done.Add(s.nests[i].pallet);
            s.ruined.Add(s.nests[i].pallet);
            foreach (var r in s.rats) if (r.nest == s.nests[i].pallet) r.nest = "";
            s.nests.RemoveAt(i);
        }
        return done;
    }

    /// <summary>Who one visit catches. <paramref name="roll"/> returns 0..1.</summary>
    public static List<int> Caught(PestState s, float chance, Func<float> roll)
    {
        var ids = new List<int>();
        foreach (var r in s.rats) if (roll() < chance) ids.Add(r.id);
        if (ids.Count == 0 && s.rats.Count > 0) ids.Add(s.rats[0].id);   // he never leaves empty-handed
        return ids;
    }

    /// <summary>Game hour of the next contract visit: 09:00, this many days on.</summary>
    public static long NextVisit(long now, PestContract c)
    {
        int days = DaysBetween(c);
        if (days == 0) return -1;
        long today = now / 24 * 24 + VisitHour;
        return today > now && c == PestContract.Daily ? today : now / 24 * 24 + days * 24L + VisitHour;
    }

    private static bool Contains(IReadOnlyList<string> list, string id)
    {
        for (int i = 0; i < list.Count; i++) if (list[i] == id) return true;
        return false;
    }
}
