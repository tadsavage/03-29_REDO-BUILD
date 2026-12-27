using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>What the avatar creator may offer: the AOD's own parts, minus what is locked, NSFW (while Dirty Dev is off), bare skin or a guard's uniform.</summary>
public static class ManagerCatalog
{
    /// <summary>One section of the wardrobe: the assembler's slot keys that share it.</summary>
    public static readonly (string title, string[] keys)[] Wardrobe =
    {
        ("HEADWEAR", new[] { "hat.hardhat", "hat.cap", "hat.knit" }),
        ("TOPS", new[] { "torso", "vest" }),
        ("BOTTOMS", new[] { "legs" }),
        ("FOOTWEAR", new[] { "feet" }),
        ("EQUIPMENT", new[] { "hands", "neck", "waist", "face" }),
    };

    private static readonly string[] Hats = { "hat.hardhat", "hat.cap", "hat.knit" };
    private static Dictionary<string, AvatarItemData> _extras;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reload() => _extras = null;

    public static AvatarItemData Extra(string partObjectName)
    {
        if (_extras == null)
        {
            _extras = new Dictionary<string, AvatarItemData>();
            foreach (var d in Resources.LoadAll<AvatarItemData>(AvatarItemData.ResourceFolder))
                if (!string.IsNullOrEmpty(d.partObjectName)) _extras[d.partObjectName] = d;
        }
        return partObjectName != null && _extras.TryGetValue(partObjectName, out var e) ? e : null;
    }

    public static bool IsUnlocked(IAvatarPart p) { var e = Extra(p.ObjectName); return e == null || e.IsUnlocked; }

    public static bool IsHat(string key) => Array.IndexOf(Hats, key) >= 0;

    /// <summary>Everything to show for a slot, locked items included (the tile shows the lock).</summary>
    public static List<IAvatarPart> Items(AvatarPartLibrary lib, string gender, string key)
    {
        var (slot, matches) = ModularAvatarAssembler.OverrideCategoryInfo(key);
        return lib.VariantsFor(gender, slot)   // leaves NSFW parts out unless Dirty Dev is on
            .Where(p => matches(p) && lib.PrefabFor(p) != null && !ColdGearRules.IsGuards(p.Variant) && !p.Variant.EndsWith("_OLD", StringComparison.OrdinalIgnoreCase) && (slot == "head" || !IsBare(p)))
            .GroupBy(p => p.ObjectName).Select(g => g.First()).ToList();
    }

    private static bool IsBare(IAvatarPart p) => ModularAvatarAssembler.IsBodyDefault(p) || string.Equals(p.Variant, "Reg", StringComparison.OrdinalIgnoreCase);

    /// <summary>May this slot be left empty? An empty top or bottom is a naked manager, so only with Dirty Dev on.</summary>
    public static bool MayBeEmpty(string key) => key != "head" && ((key != "torso" && key != "legs") || DirtyDev.Enabled);

    /// <summary>"FreezerParka-Navy" -> "Freezer Parka Navy".</summary>
    public static string NameOf(IAvatarPart p)
    {
        var e = Extra(p.ObjectName);
        if (e != null && !string.IsNullOrEmpty(e.displayName)) return e.displayName;
        string v = string.Join(" ", p.Variant.Split('_').Where(s => !s.Equals("NSFW", StringComparison.OrdinalIgnoreCase))).Replace('-', ' ');
        if (v.StartsWith("Reg ")) v = "Regular " + v.Substring(4);
        return System.Text.RegularExpressions.Regex.Replace(v, "(?<=[a-z])(?=[A-Z])", " ").Trim();
    }

    /// <summary>What the assembler is told for each slot. A part that is gone, locked or hidden is replaced, so nobody ends up without trousers.</summary>
    public static Dictionary<string, string> Resolve(AvatarPartLibrary lib, ManagerProfile p)
    {
        var parts = new Dictionary<string, string>();
        bool hat = false;
        foreach (var key in ModularAvatarAssembler.EditableOverrideKeys)
        {
            string wanted = p.Get(key)?.part ?? "";
            var usable = Items(lib, p.gender, key).Where(IsUnlocked).ToList();
            bool ok = wanted.Length > 0 && usable.Any(i => i.ObjectName == wanted);
            if (!ok) wanted = MayBeEmpty(key) || usable.Count == 0 ? "" : usable[0].ObjectName;
            if (IsHat(key) && wanted.Length > 0) { if (hat) wanted = ""; hat = true; }   // one head, one hat
            parts[key] = wanted;
        }
        return parts;
    }

    /// <summary>A first look to start from: everyday clothes, no hat.</summary>
    public static void Dress(AvatarPartLibrary lib, ManagerProfile p)
    {
        p.worn.Clear();
        foreach (var key in new[] { "head", "hair", "torso", "legs", "feet" })
        {
            var usable = Items(lib, p.gender, key).Where(IsUnlocked).ToList();
            if (usable.Count == 0) continue;
            string like = key switch { "head" => "LowPoly", "torso" => "Tshirt", "legs" => "Jeans", "feet" => "Boots", _ => "" };
            var pick = usable.FirstOrDefault(i => i.WornIn == GearClimate.None && i.Variant.IndexOf(like, StringComparison.OrdinalIgnoreCase) >= 0)
                       ?? usable.FirstOrDefault(i => i.WornIn == GearClimate.None) ?? usable[0];
            p.Set(key, pick.ObjectName, -1);
        }
    }

    /// <summary>Scrambles the look, never the name or the ID. Same rules as the screen.</summary>
    public static void Randomize(AvatarPartLibrary lib, ManagerProfile p, System.Random rng)
    {
        p.gender = rng.Next(2) == 0 ? "male" : "female";
        p.body = (ManagerBody)rng.Next(Enum.GetValues(typeof(ManagerBody)).Length);
        p.heightCm = Mathf.Round(Mathf.Lerp(ManagerProfile.MinHeightCm, ManagerProfile.MaxHeightCm, (float)rng.NextDouble()));
        p.skin = rng.Next(ManagerPalette.Skin.Length);
        p.browColor = rng.Next(ManagerPalette.Hair.Length);
        p.worn.Clear();
        string hatKey = rng.Next(2) == 0 ? Hats[rng.Next(Hats.Length)] : null;
        foreach (var key in ModularAvatarAssembler.EditableOverrideKeys)
        {
            if (IsHat(key) && key != hatKey) continue;
            var usable = Items(lib, p.gender, key).Where(IsUnlocked).ToList();
            if (usable.Count == 0) continue;
            double wear = key switch { "head" or "torso" or "legs" or "feet" => 1, "hair" => 0.95, "vest" => 0.5, "face" => 0.1, _ => IsHat(key) ? 1 : 0.35 };
            if (rng.NextDouble() > wear) continue;
            int color = key != "head" && key != "hair" && rng.Next(2) == 0 ? -1 : key == "head" ? -1 : key == "hair" ? rng.Next(ManagerPalette.Hair.Length) : rng.Next(-1, ManagerPalette.Cloth.Length);
            p.Set(key, usable[rng.Next(usable.Count)].ObjectName, color);
        }
        if (p.Get("hair") is { } hair && rng.NextDouble() < 0.85) p.browColor = hair.color;   // mostly the hair's own colour
    }
}
