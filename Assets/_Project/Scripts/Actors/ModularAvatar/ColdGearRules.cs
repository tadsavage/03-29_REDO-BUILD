using System;

/// <summary>Where a piece of clothing is worn. None = everyday clothes; a stocking cap is worn in both cold places. Saved as int in every part's .asset.</summary>
[Flags] public enum GearClimate { None = 0, Cooler = 1, Freezer = 2 }

/// <summary>What people wear in the cold (Mr Savage, 2026-12-25): cooler 36 to 55 F, freezer below that. Every number is here. Pure, tested.</summary>
public static class ColdGearRules
{
    public const float CoolerMax = 55f, FreezerMax = 36f;
    const float Slack = 2f;                                 // a room that hovers at its limit must not make people change all day

    /// <summary>Chance to wear it at all. In the freezer everybody has boots, gloves and something on the head.</summary>
    public const float CoolerBoots = 0.60f, CoolerGloves = 0.60f, CoolerHat = 0.45f, FreezerScarf = 0.40f;
    /// <summary>How often the bibs have the colour of the coat.</summary>
    public const float SameColour = 0.70f;
    /// <summary>Game minutes somebody keeps the gear on after coming out, so a driver going in and out does not change at every door.</summary>
    public const float KeepOnMinutes = 20f;

    public static GearClimate For(float temp, GearClimate now)
    {
        if (temp < FreezerMax - Slack || (now == GearClimate.Freezer && temp < FreezerMax)) return GearClimate.Freezer;
        if (temp <= CoolerMax || (now == GearClimate.Cooler && temp <= CoolerMax + Slack)) return GearClimate.Cooler;
        return GearClimate.None;
    }

    /// <summary>What to wear now: colder gear at once, warmer clothes only after a while.</summary>
    public static GearClimate Next(GearClimate worn, GearClimate needed, float minutesSinceNeeded) =>
        needed >= worn || minutesSinceNeeded >= KeepOnMinutes ? needed : worn;

    /// <summary>Where a new part from Blender is worn, by its name. The AOD can change it.</summary>
    public static GearClimate FromName(string variant)
    {
        bool Starts(string s) => variant != null && variant.StartsWith(s, StringComparison.OrdinalIgnoreCase);
        if (Starts("Freezer") || Starts("Balaclava") || Starts("Scarf")) return GearClimate.Freezer;
        if (Starts("Cooler")) return GearClimate.Cooler;
        return Starts("Beanie") ? GearClimate.Cooler | GearClimate.Freezer : GearClimate.None;
    }

    /// <summary>"FreezerParka-Navy" -> "Navy".</summary>
    public static string Colour(string variant) { int i = variant?.LastIndexOf('-') ?? -1; return i < 0 ? "" : variant.Substring(i + 1); }

    /// <summary>The bib that is part of this top has to go on in the same colour below.</summary>
    public static bool IsBibOver(string variant) => variant != null && variant.StartsWith("FreezerBibOver", StringComparison.OrdinalIgnoreCase);
    public static bool IsMask(string variant) => variant != null && variant.StartsWith("Balaclava", StringComparison.OrdinalIgnoreCase);
    public static bool IsKnitCap(string variant) => variant != null && variant.StartsWith("Beanie", StringComparison.OrdinalIgnoreCase);

    /// <summary>The guards' own coats, with the badge: nobody else wears them, and guards wear nothing else.</summary>
    public static bool IsGuards(string variant) => variant != null && variant.EndsWith("-Guard", StringComparison.OrdinalIgnoreCase);

    /// <summary>One-piece staff models: which set of own head / hat / hands (Resources/ColdGear) belongs to the everyday mesh. Null = this model cannot change.</summary>
    public static string StaffKey(string meshObject)
    {
        int i = meshObject?.IndexOf('_') ?? -1;
        return i < 0 || !(meshObject.StartsWith("man_") || meshObject.StartsWith("woman_")) ? null : meshObject.Substring(i + 1) switch
        {
            "construction_worker" => "Worker", "mechanic" => "Mechanic", "police" => "Guard", "reporter" => "Office", "business" => "Boss", "casual" => "Clerk", _ => null
        };
    }
    /// <summary>In the cooler a hard hat, ball cap or guard's cap stays on; in the freezer it makes way for something warm.</summary>
    public static bool KeepsOwnHat(string staffKey, GearClimate climate) => climate == GearClimate.Cooler && (staffKey is "Worker" or "Mechanic" or "Guard");

    /// <summary>Bare feet or stockings: nobody walks into the cold like that.</summary>
    public static bool NeedsShoes(string feetName) => string.IsNullOrEmpty(feetName) ||
        feetName.IndexOf("_Body", StringComparison.OrdinalIgnoreCase) >= 0 || feetName.IndexOf("Stocking", StringComparison.OrdinalIgnoreCase) >= 0 ||
        feetName.IndexOf("Sock", StringComparison.OrdinalIgnoreCase) >= 0;
}
