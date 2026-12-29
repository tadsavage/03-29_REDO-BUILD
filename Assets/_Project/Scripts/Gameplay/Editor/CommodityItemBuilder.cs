using System.Collections.Generic;
using System.Linq;
using GameCore.Gameplay.Cases;
using GameCore.Inventory;
using UnityEditor;
using UnityEngine;

/// <summary>Tools > Commodities > Build Items: makes / updates the item files and the vendors of produce, frozen, meat and luxury from
/// <see cref="CommodityCatalog"/>, then paints their cases. Groceries and grocery vendors are never touched. Safe to run again.
/// Pictures first: python Art/Tools/commodity_icons.py.</summary>
public static class CommodityItemBuilder
{
    private const string Skus = "Assets/_Project/Resources/Resource_SOs/SKUs/", Vendors = "Assets/_Project/ScriptableObjects/Vendors/",
                         Pics = "Assets/_Project/Resources/UI/Icons/";

    /// <summary>file, name, commodity, size of house, smallest order in dollars, pitch, the items they do NOT carry (someone else does).</summary>
    public static readonly (string file, string name, Commodity kind, VendorTier tier, int least, string pitch, int[] without)[] Houses =
    {
        ("SunnyAcres", "Sunny Acres Produce", Commodity.Produce, VendorTier.Staples, 1000, "Out of the ground this morning, on your dock tomorrow. Mind the dirt.", new[] { 401671, 401784, 400569 }),
        ("OrchardLane", "Orchard Lane Fruit", Commodity.Produce, VendorTier.Household, 1500, "Fruit only. We do not speak of vegetables.", new[] { 400118, 400344, 400457, 401126, 401239, 401342, 401568, 401897 }),
        ("GreenGate", "Green Gate Growers", Commodity.Produce, VendorTier.Household, 1500, "Greens, roots and the odd very large melon.", new[] { 400672, 400785, 400898, 401013, 401455, 401671, 401784 }),
        ("PolarPantry", "Polar Pantry Foods", Commodity.Frozen, VendorTier.Staples, 1500, "If it arrives soft, that was the driver.", new int[0]),
        ("Frostline", "Frostline Distributors", Commodity.Frozen, VendorTier.Household, 2500, "Frozen solid since the last power cut.", new[] { 500127, 500893, 501006 }),
        ("ButcherBlock", "Butcher Block Packing", Commodity.Meat, VendorTier.Staples, 3000, "We cut it, you chill it. Quickly, please.", new int[0]),
        ("PrairieStar", "Prairie Star Meats", Commodity.Meat, VendorTier.Household, 4000, "Beef, pork and very few questions.", new[] { 600454, 600679, 600782 }),
        ("GildedFork", "Gilded Fork Imports", Commodity.Luxury, VendorTier.Specialty, 5000, "Things you cannot pronounce at prices you cannot repeat.", new int[0]),
        ("CrownCellar", "Crown & Cellar", Commodity.Luxury, VendorTier.Specialty, 5000, "Bottles and jars for people with a boat.", new[] { 700119, 700232, 700458 }),
    };

    [MenuItem("Tools/Commodities/Build Items")]
    public static void Menu() => Debug.LogWarning(Build(true));

    public static string Build(bool paint)
    {
        foreach (var i in CommodityCatalog.Items) Picture($"{Pics}Products/{i.Picture}.png");
        foreach (var h in Houses) Picture($"{Pics}Vendors/{VendorPicture(h.file)}.png");

        var bySku = new Dictionary<int, SkuData>(); int missing = 0;
        foreach (var i in CommodityCatalog.Items)
        {
            string path = $"{Skus}SKU_{i.Number}.asset";
            var sku = AssetDatabase.LoadAssetAtPath<SkuData>(path);
            if (sku == null) { sku = ScriptableObject.CreateInstance<SkuData>(); AssetDatabase.CreateAsset(sku, path); }
            var so = new SerializedObject(sku); var size = i.Size;
            so.FindProperty("_itemNumber").intValue = i.Number;
            so.FindProperty("_itemDescription").stringValue = i.Name;
            so.FindProperty("_caseWidth").floatValue = size.x; so.FindProperty("_caseHeight").floatValue = size.y; so.FindProperty("_caseLength").floatValue = size.z;
            so.FindProperty("_csWeight").floatValue = i.Lb;
            so.FindProperty("_storageArea").enumValueIndex = (int)CommodityRules.Area(i.Kind);
            so.FindProperty("_commodity").enumValueIndex = (int)i.Kind;
            so.FindProperty("_buyValue").floatValue = i.Buy; so.FindProperty("_sellValue").floatValue = i.Sell;
            so.FindProperty("_ti").intValue = CommodityCatalog.Ti(size); so.FindProperty("_hi").intValue = i.Hi;
            so.FindProperty("_shelfLifeDays").intValue = -1;          // SpoilageService dates them by commodity
            var pic = AssetDatabase.LoadAssetAtPath<Sprite>($"{Pics}Products/{i.Picture}.png");
            if (pic == null) missing++; else so.FindProperty("_icon").objectReferenceValue = pic;
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(sku);
            bySku[i.Number] = sku;
        }

        var registry = AssetDatabase.LoadAssetAtPath<VendorRegistry>("Assets/_Project/Resources/Resource_SOs/VendorRegistry.asset");
        foreach (var h in Houses)
        {
            string path = $"{Vendors}Vendor_{h.file}.asset";
            var v = AssetDatabase.LoadAssetAtPath<VendorData>(path);
            if (v == null) { v = ScriptableObject.CreateInstance<VendorData>(); AssetDatabase.CreateAsset(v, path); }
            var so = new SerializedObject(v);
            so.FindProperty("_displayName").stringValue = h.name; so.FindProperty("_pitch").stringValue = h.pitch;
            so.FindProperty("_tier").enumValueIndex = (int)h.tier; so.FindProperty("_minimumOrderDollars").intValue = h.least;
            so.FindProperty("_icon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>($"{Pics}Vendors/{VendorPicture(h.file)}.png");
            var goods = CommodityCatalog.Items.Where(i => i.Kind == h.kind && !h.without.Contains(i.Number)).ToList();
            var list = so.FindProperty("_catalogue"); list.arraySize = goods.Count;
            for (int k = 0; k < goods.Count; k++)
            {
                list.GetArrayElementAtIndex(k).FindPropertyRelative("sku").objectReferenceValue = bySku[goods[k].Number];
                list.GetArrayElementAtIndex(k).FindPropertyRelative("rarity").enumValueIndex = 0;
            }
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(v);
            if (!registry.vendors.Contains(v)) registry.vendors.Add(v);
        }
        EditorUtility.SetDirty(registry);
        AssetDatabase.SaveAssets();
        return $"{bySku.Count} items ({missing} without a picture), {Houses.Length} vendors. " + (paint ? CaseArtBuilder.Rebuild(true, false, true) : "");
    }

    private static string VendorPicture(string file) => "vendor_" + string.Concat(file.Select((c, i) => (i > 0 && char.IsUpper(c) ? "_" : "") + char.ToLowerInvariant(c)));

    private static void Picture(string path)
    {
        AssetDatabase.ImportAsset(path);
        if (AssetImporter.GetAtPath(path) is not TextureImporter imp || (imp.textureType == TextureImporterType.Sprite && imp.spriteImportMode == SpriteImportMode.Single)) return;
        imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single; imp.mipmapEnabled = false; imp.alphaIsTransparency = true;
        imp.SaveAndReimport();
    }
}
