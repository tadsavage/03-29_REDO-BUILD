using System.Collections.Generic;

namespace GameCore.Hud
{
    public sealed class BuildGroup
    {
        public string Id, Label;
        public bool DevOnly;
    }

    /// <summary>
    /// The build catalogue's categories (HUD phase 3, 2026-12-21). The scene's build lists (<c>BuildMenuUI.categories</c>)
    /// grew with the code ("Flavor", "Grounds 2.0", walls that are really dock doors); this regroups their items the way a
    /// player would look for them. Display only: no item data changes. An item from a list this table does not know lands
    /// in Decor, so a new scene list is never lost.
    /// </summary>
    public static class BuildCatalog
    {
        public static readonly IReadOnlyList<BuildGroup> Groups = new[]
        {
            new BuildGroup { Id = "racking",   Label = "Racking" },
            new BuildGroup { Id = "docks",     Label = "Docks & doors" },
            new BuildGroup { Id = "walls",     Label = "Walls" },
            new BuildGroup { Id = "floors",    Label = "Floors" },
            new BuildGroup { Id = "grounds",   Label = "Grounds" },
            new BuildGroup { Id = "parking",   Label = "Parking" },
            new BuildGroup { Id = "equipment", Label = "Equipment" },
            new BuildGroup { Id = "pallets",   Label = "Pallets & cases" },
            new BuildGroup { Id = "breakroom", Label = "Break room & offices" },
            new BuildGroup { Id = "safety",    Label = "Safety" },
            new BuildGroup { Id = "sanitation", Label = "Sanitation" },
            new BuildGroup { Id = "decor",     Label = "Decor" },
            new BuildGroup { Id = "waypoints", Label = "Waypoints", DevOnly = true },
        };

        // Whole scene lists -> group.
        private static readonly Dictionary<string, string> BySource = new Dictionary<string, string>
        {
            { "Racking", "racking" }, { "Walls", "walls" }, { "Floors", "floors" }, { "Grounds", "grounds" },
            { "Grounds 2.0", "grounds" }, { "Parking", "parking" }, { "Vehicles", "equipment" }, { "Inventory", "pallets" },
            { "Offices", "breakroom" }, { "Barriers", "safety" }, { "Loss Prevention", "safety" }, { "Flavor", "decor" },
            { "Waypoints", "waypoints" },
        };

        // Single items that belong somewhere other than their list, by item name.
        private static readonly Dictionary<string, string> ByName = new Dictionary<string, string>
        {
            { "ShippingDoor", "docks" }, { "Rollup Door", "docks" }, { "ManDoor", "docks" }, { "Exit Stairs", "docks" }, { "Concrete Steps", "docks" },
            { "Vending Machine (Blue)", "breakroom" }, { "Vending Machine (Red)", "breakroom" }, { "Bench1", "breakroom" },
            { "Bench2", "breakroom" }, { "Computer Chair", "breakroom" }, { "Filing Cabinet", "breakroom" },
            { "Water Cooler", "breakroom" }, { "Work Station", "breakroom" },
            { "Second Floor Deck", "breakroom" }, { "Industrial Stair", "breakroom" }, { "Spiral Stair", "breakroom" },
            { "Extinguisher", "safety" },
            { "Trash Can", "sanitation" }, { "Garbage Can", "sanitation" }, { "Plastic Dumpster", "sanitation" }, { "Wood Dumpster", "sanitation" }, { "Garbage Dumpster", "sanitation" },
        };

        /// <summary>The group an item from scene list <paramref name="sourceCategory"/> is shown in.</summary>
        public static string GroupFor(string sourceCategory, string objName)
        {
            if (sourceCategory == "Grounds 2.0" && objName == "Curb") return "parking";
            if (objName != null && ByName.TryGetValue(objName, out var g)) return g;
            if (sourceCategory != null && BySource.TryGetValue(sourceCategory, out g)) return g;
            return "decor";
        }

        public static BuildGroup Find(string id)
        {
            foreach (var g in Groups) if (g.Id == id) return g;
            return null;
        }
    }
}
