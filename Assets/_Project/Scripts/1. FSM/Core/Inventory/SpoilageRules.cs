using GameCore.Inventory;

/// <summary>
/// Code dates (Mr Savage, 2026-12-23): how long stock stays good, and the words for it. Pure, so it can be tested.
/// Runtime side: <see cref="SpoilageService"/>. The two numbers are the place where difficulty can come in later.
/// </summary>
public static class SpoilageRules
{
    /// <summary>A pallet lives this many days, rolled when it arrives (whole days, both ends included).</summary>
    public const int MinDays = 3, MaxDays = 7;

    /// <summary>Morale lost per game minute next to rot, the most one person loses to it in a day, and the extra for whoever hauls it out.</summary>
    public const float MoralePerMinute = 0.08f, MoraleMaxPerDay = 15f, HaulerMorale = 3f;
    public const float SmellMeters = 3.5f;

    /// <summary>Rot this many days old draws rats: chance per game hour, and how many at most.</summary>
    public const int RatsAfterDays = 1, MaxRotRats = 4;
    public const float RatChancePerHour = 0.2f;

    /// <summary>The last day the pallet is good. Arrives on day 5 and lives 3 days: good on 5, 6 and 7, rotten when day 8 starts.</summary>
    public static int LastGoodDay(int arrivalDay, int life) => arrivalDay + System.Math.Max(1, life) - 1;

    /// <summary>Good days left, today included. 1 = it rots tonight, 0 or less = past its date.</summary>
    public static int DaysLeft(int lastGoodDay, int today) => lastGoodDay - today + 1;

    /// <summary>The code date on the pallet's label. <paramref name="lastGoodDay"/> below 0 = no date yet.</summary>
    public static string CardLine(int lastGoodDay, int today, bool rotten)
    {
        if (rotten) return "ROTTEN";
        if (lastGoodDay < 0) return "No code date";
        int left = DaysLeft(lastGoodDay, today);
        return left <= 1 ? "Rots tonight" : $"Good for {left} days";
    }

    /// <summary>What the goods cost to buy: the loss when they are thrown out.</summary>
    public static int Loss(PalletMasterRecord record, SkuData sku) =>
        record == null || sku == null ? 0 : (int)System.Math.Round(record.Quantity * (double)sku.BuyValue);
}
