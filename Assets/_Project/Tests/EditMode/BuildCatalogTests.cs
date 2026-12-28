using System.Linq;
using NUnit.Framework;
using GameCore.Hud;

namespace GameCore.Tests
{
    /// <summary>Build catalogue groups (HUD phase 3, 2026-12-21): the scene's category lists regrouped the way a player thinks.</summary>
    public class BuildCatalogTests
    {
        [TestCase("Racking", "Full Bay Orange 80\"", "racking")]
        [TestCase("Walls", "ShippingDoor", "docks")]
        [TestCase("Walls", "Rollup Door", "docks")]
        [TestCase("Walls", "ManDoor", "docks")]
        [TestCase("Walls", "Wall", "walls")]
        [TestCase("Barriers", "Exit Stairs", "docks")]
        [TestCase("Barriers", "Concrete Steps", "docks")]
        [TestCase("Barriers", "Barrier1sq", "safety")]
        [TestCase("Floors", "Ship Lane", "floors")]
        [TestCase("Grounds", "Grass1", "grounds")]
        [TestCase("Grounds 2.0", "Concrete Slab", "grounds")]
        [TestCase("Grounds 2.0", "Curb", "parking")]
        [TestCase("Parking", "Asphalt (4x4)", "parking")]
        [TestCase("Vehicles", "ReachTruck", "equipment")]
        [TestCase("Inventory", "A Chep", "pallets")]
        [TestCase("Offices", "Break Room", "breakroom")]
        [TestCase("Flavor", "Vending Machine (Red)", "breakroom")]
        [TestCase("Flavor", "Water Cooler", "breakroom")]
        [TestCase("Flavor", "Extinguisher", "safety")]
        [TestCase("Flavor", "Trash Can", "sanitation")]
        [TestCase("Flavor", "Garbage Can", "sanitation")]
        [TestCase("Flavor", "Plastic Dumpster", "sanitation")]
        [TestCase("Flavor", "Wood Dumpster", "sanitation")]
        [TestCase("Flavor", "Garbage Dumpster", "sanitation")]
        [TestCase("Vehicles", "Sanitation Jack", "equipment")]
        [TestCase("Flavor", "Fir Tree", "decor")]
        [TestCase("Flavor", "Light Wall", "decor")]
        [TestCase("Loss Prevention", "Guard Shack", "safety")]
        [TestCase("Waypoints", "Boss WP", "waypoints")]
        [TestCase("Something New", "Mystery Item", "decor")]
        [TestCase(null, null, "decor")]
        public void GroupFor_MapsItems(string source, string name, string expected)
        {
            Assert.AreEqual(expected, BuildCatalog.GroupFor(source, name));
        }

        [Test]
        public void Groups_AreUniqueAndOrdered()
        {
            var ids = BuildCatalog.Groups.Select(g => g.Id).ToArray();
            CollectionAssert.AllItemsAreUnique(ids);
            CollectionAssert.AreEqual(new[] { "racking", "docks", "walls", "floors", "grounds", "parking", "equipment", "pallets",
                                              "breakroom", "safety", "sanitation", "decor", "waypoints" }, ids);
        }

        [Test]
        public void OnlyWaypoints_IsDevOnly()
        {
            CollectionAssert.AreEqual(new[] { "waypoints" }, BuildCatalog.Groups.Where(g => g.DevOnly).Select(g => g.Id).ToArray());
        }

        [Test]
        public void EveryGroupFor_ResultIsAKnownGroup()
        {
            foreach (var src in new[] { "Racking", "Walls", "Barriers", "Floors", "Grounds", "Grounds 2.0", "Parking", "Vehicles",
                                        "Inventory", "Offices", "Flavor", "Loss Prevention", "Waypoints", "Other" })
                Assert.IsNotNull(BuildCatalog.Find(BuildCatalog.GroupFor(src, "x")), src);
        }
    }
}
