using NUnit.Framework;
using UnityEngine;

namespace GameCore.Tests
{
    /// <summary>What may stand under the second floor and what may go on it (2026-12-24).</summary>
    public class DeckRulesTests
    {
        static ObjDataSO Item(int id, string category, float height, float offset = 0f, bool door = false)
        {
            var d = ScriptableObject.CreateInstance<ObjDataSO>();
            d.id = id; d.objName = category; d.category = category; d.objHeight = height; d.worldYOffset = offset; d.replacesWalls = door;
            return d;
        }

        static bool Under(ObjDataSO d) { bool may = SecondFloor.MayStandUnder(d); Object.DestroyImmediate(d); return may; }
        static bool Up(ObjDataSO d) { bool may = SecondFloor.MayStandUpstairs(d); Object.DestroyImmediate(d); return may; }

        [Test] public void Under_Pallet_Yes() => Assert.IsTrue(Under(Item(1, "Inventory", 0.165f)));
        [Test] public void Under_VendingMachine_Yes() => Assert.IsTrue(Under(Item(80, "Flavor", 2f)));
        [Test] public void Under_OfficeWall_Yes_ItGetsLower() => Assert.IsTrue(Under(Item(RoomRules.WallId, "Walls", 9f)));
        [Test] public void Under_Rack_No() => Assert.IsFalse(Under(Item(50, "Racking", 2f)));
        [Test] public void Under_BuildingWall_No() => Assert.IsFalse(Under(Item(82, "Walls", 9f)));
        [Test] public void Under_DockDoor_No() => Assert.IsFalse(Under(Item(63, "Walls", 9f, 0f, true)));
        [Test] public void Under_HighLight_No() => Assert.IsFalse(Under(Item(70, "Lights", 0.3f, 5f)));
        [Test] public void Under_Stair_No() => Assert.IsFalse(Under(Item(SecondFloorRules.SpiralId, "Barrier", 1f)));

        static bool Carries(string name, string category, bool floor)
        {
            var d = Item(5, category, 0.1f); d.objName = name; d.isFloor = floor;
            bool may = SecondFloor.MayCarryStair(d); Object.DestroyImmediate(d); return may;
        }

        [Test] public void Stair_OnFloorTile_Yes() => Assert.IsTrue(Carries("Floor Tile", "Floor", true));
        [Test] public void Stair_OnStagingLane_No() => Assert.IsFalse(Carries("Ship Lane", "Floor", true));
        [Test] public void Stair_OnBench_No() => Assert.IsFalse(Carries("Bench", "Flavor", false));

        [Test] public void Upstairs_Room_Yes() => Assert.IsTrue(Up(Item(RoomRules.ItemOf(RoomType.BreakRoom), "Offices", 3f)));
        [Test] public void Upstairs_Plant_Yes() => Assert.IsTrue(Up(Item(RoomRules.PlantId, "Office Furniture", 1f)));
        [Test] public void Upstairs_VendingMachine_Yes() => Assert.IsTrue(Up(Item(80, "Flavor", 2f)));
        [Test] public void Upstairs_Rack_No() => Assert.IsFalse(Up(Item(50, "Racking", 2f)));
        [Test] public void Upstairs_Forklift_No() => Assert.IsFalse(Up(Item(60, "Vehicles", 2f)));
        [Test] public void Upstairs_Pallet_No() => Assert.IsFalse(Up(Item(1, "Inventory", 0.2f)));
    }
}
