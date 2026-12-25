using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>The maintenance shop as a drag-out room (2026-12-24): size, price, its wide door, and a way for a machine into every bay.</summary>
public class ShopRoomTests
{
    const RoomType Shop = RoomType.MaintenanceShop;
    static readonly HashSet<Vector2Int> Empty = new();

    [TestCase(8, 8, true)] [TestCase(7, 9, false)] [TestCase(9, 7, false)] [TestCase(10, 8, true)]
    public void Fits(int w, int h, bool ok) => Assert.AreEqual(ok, RoomRules.Fits(Shop, w, h));

    [Test] public void Price() { Assert.AreEqual(30000, RoomRules.Price(Shop, 8, 8)); Assert.AreEqual(30000 + 16 * 200, RoomRules.Price(Shop, 10, 8)); }

    [TestCase(8, 8, 1)] [TestCase(8, 12, 1)] [TestCase(8, 13, 2)] [TestCase(12, 12, 3)] [TestCase(20, 20, 3)]
    public void Bays_OneMorePerFortySquares(int w, int h, int bays) => Assert.AreEqual(bays, RoomRules.Comes(Shop, w, h).Count(id => id == RoomRules.BayId));

    [Test] public void ComesWithEverything()
    {
        var comes = RoomRules.Comes(Shop, 8, 8);
        foreach (int id in new[] { RoomRules.WorkbenchId, RoomRules.PartsShelfId, RoomRules.WelderId, RoomRules.GreaseId, RoomRules.TireRackId, RoomRules.CalendarId })
            Assert.AreEqual(1, comes.Count(c => c == id), id.ToString());
        Assert.AreEqual(2, comes.Count(c => c == RoomRules.ToolChestId));
    }

    [Test] public void TheItemAndTheRoomBelongTogether()
    {
        Assert.AreEqual(Shop, RoomRules.TypeOfItem(RoomRules.ShopItem)); Assert.AreEqual(RoomRules.ShopItem, RoomRules.ItemOf(Shop));
        Assert.AreEqual(RoomRules.ShopDoorId, RoomRules.DoorFor(Shop)); Assert.IsTrue(RoomRules.IsDoor(RoomRules.ShopDoorId));
        Assert.IsTrue(RoomRules.IsStructure(RoomRules.ShopDoorSideId)); Assert.IsFalse(RoomRules.IsStructure(RoomRules.BayId));
        Assert.AreEqual(RoomRules.BathWallId, RoomRules.StructureFor(Shop, RoomRules.WallId));
        Assert.IsTrue(RoomRules.SolidWalls(Shop)); Assert.IsTrue(RoomRules.SolidWalls(RoomType.DingyBathroom)); Assert.IsFalse(RoomRules.SolidWalls(RoomType.HrOffice));
        Assert.IsTrue(RoomRules.GroundOnly(Shop)); Assert.IsFalse(RoomRules.GroundOnly(RoomType.BreakRoom));
        Assert.AreEqual(6, (int)Shop, "saved as a number"); Assert.AreEqual(0, RoomRules.MoraleBonus(Shop, 20, 20));
    }

    [Test] public void Door_IsThreeWide_AndKeepsOffTheCorners()
    {
        var room = new RectInt(0, 0, 8, 8);
        var cells = RoomRules.DoorCells(Shop, room, new Vector2Int(3, 0));
        Assert.AreEqual(new Vector2Int(3, 0), cells[0]);
        CollectionAssert.AreEquivalent(new[] { new Vector2Int(2, 0), new Vector2Int(3, 0), new Vector2Int(4, 0) }, cells);
        CollectionAssert.AreEquivalent(new[] { new Vector2Int(7, 3), new Vector2Int(7, 4), new Vector2Int(7, 5) }, RoomRules.DoorCells(Shop, room, new Vector2Int(7, 4)));
        Assert.AreEqual(1, RoomRules.DoorCells(RoomType.BreakRoom, room, new Vector2Int(3, 0)).Length);
        Assert.IsFalse(RoomRules.DoorAllowed(Shop, room, new Vector2Int(1, 0), _ => true));
        Assert.IsTrue(RoomRules.DoorAllowed(Shop, room, new Vector2Int(2, 0), _ => true));
        Assert.IsFalse(RoomRules.DoorAllowed(Shop, room, new Vector2Int(3, 0), c => c != new Vector2Int(4, -1)), "something stands in front of one side");
    }

    [Test] public void ANewRoom_KeepsOffAllThreeSquaresInFrontOfTheDoor()
    {
        var shop = new RectInt(0, 0, 8, 8); var door = new Vector2Int(3, 7);
        Assert.IsTrue(RoomRules.Clash(new RectInt(4, 8, 5, 5), shop, door, Shop));
        Assert.IsFalse(RoomRules.Clash(new RectInt(5, 8, 5, 5), shop, door, Shop));
    }

    [Test] public void DriveIn_NeedsThreeSquaresOfWidth()
    {
        var room = new RectInt(0, 0, 8, 8); var door = new Vector2Int(3, 0); var bay = new Vector2Int(3, 5);   // bay = its middle square
        Assert.IsTrue(RoomRules.CanDriveIn(room, door, bay, Empty));
        Assert.IsFalse(RoomRules.CanDriveIn(room, door, bay, new HashSet<Vector2Int> { new(3, 3) }));
        Assert.IsFalse(RoomRules.CanDriveIn(room, door, new Vector2Int(1, 5), Empty), "half of that bay is in the wall");
    }

    /// <summary>In by the door, turning on the way when it has to, and always in through the open side of the bay.</summary>
    [Test] public void DriveRoute_EndsThroughTheFrontOfTheBay()
    {
        var room = new RectInt(0, 0, 12, 12); var door = new Vector2Int(5, 0);
        CollectionAssert.AreEqual(new[] { new Vector2Int(5, 2), new Vector2Int(5, 9) }, RoomRules.DriveRoute(room, door, new Vector2Int(5, 9), 2, Empty));
        var side = RoomRules.DriveRoute(room, door, new Vector2Int(9, 7), 3, Empty);
        CollectionAssert.AreEqual(new[] { new Vector2Int(5, 2), new Vector2Int(5, 7), new Vector2Int(9, 7) }, side);
        Assert.IsNull(RoomRules.DriveRoute(room, door, new Vector2Int(9, 7), 1, Empty), "its open side faces the wall");
    }

    /// <summary>Straight in when it can be, whatever else would work too.</summary>
    [Test] public void ABay_OpensToTheWayWithTheFewestTurns()
    {
        var room = new RectInt(0, 0, 8, 8); var door = new Vector2Int(4, 0);
        Assert.AreEqual(2, RoomRules.BayTurns(room, door, new Vector2Int(4, 5), Empty));
        Assert.AreEqual(3, RoomRules.BayTurns(new RectInt(0, 0, 12, 12), new Vector2Int(5, 0), new Vector2Int(9, 7), new HashSet<Vector2Int> { new(9, 4) }));
        Assert.AreEqual(-1, RoomRules.BayTurns(room, door, new Vector2Int(1, 5), Empty));
    }

    [Test] public void ABay_MayNotCloseOffAnother()
    {
        var room = new RectInt(0, 0, 8, 13); var door = new Vector2Int(3, 0);
        var far = (RoomRules.BayId, new Vector2Int(3, 10), 2);
        Assert.IsTrue(RoomRules.LayoutAllowed(room, door, new[] { far }, Shop));
        Assert.IsFalse(RoomRules.LayoutAllowed(room, door, new[] { far, (RoomRules.BayId, new Vector2Int(3, 6), 2) }, Shop));
    }

    [Test] public void NothingStandsInTheDoorway_OrLeansOnIt()
    {
        var room = new RectInt(0, 0, 8, 8); var door = new Vector2Int(3, 0);
        foreach (int x in new[] { 2, 3, 4 }) Assert.IsFalse(RoomRules.LayoutAllowed(room, door, new[] { (RoomRules.ToolChestId, new Vector2Int(x, 1), 0) }, Shop), "x " + x);
        Assert.IsTrue(RoomRules.LayoutAllowed(room, door, new[] { (RoomRules.ToolChestId, new Vector2Int(5, 1), 0) }, Shop));
    }

    [TestCase(8, 8)] [TestCase(8, 13)] [TestCase(12, 12)] [TestCase(16, 8)] [TestCase(9, 8)] [TestCase(30, 30)]
    public void ALayoutExists_ForEverySize(int w, int h)
    {
        var room = new RectInt(0, 0, w, h);
        foreach (var door in new[] { new Vector2Int(2, 0), new Vector2Int(w / 2, 0), new Vector2Int(0, h / 2), new Vector2Int(w - 1, h - 3) })
            Assert.IsTrue(Fill(room, door, RoomRules.Comes(Shop, w, h), new List<(int, Vector2Int, int)>()), $"door {door}");
    }

    // Tries every spot for the big pieces (bays, workbench); the small ones go where they fit first.
    static bool Fill(RectInt room, Vector2Int door, int[] comes, List<(int, Vector2Int, int)> put)
    {
        if (put.Count == comes.Length) return true;
        int id = comes[put.Count];
        foreach (var c in room.allPositionsWithin)
        {
            if (RoomRules.IsWall(room, c)) continue;
            for (int turns = 0; turns < 4; turns++)
            {
                put.Add((id, c, turns));
                int had = put.Count;
                if (RoomRules.LayoutAllowed(room, door, put, Shop))
                {
                    if (Fill(room, door, comes, put)) return true;
                    if (id != RoomRules.BayId && id != RoomRules.WorkbenchId) { put.RemoveRange(had - 1, put.Count - had + 1); return false; }
                }
                put.RemoveRange(had - 1, put.Count - had + 1);
            }
        }
        return false;
    }

    // ── no machine waits in a room ──

    [TestCase(RoomType.MaintenanceShop, 5, 4, true)]     // inside
    [TestCase(RoomType.MaintenanceShop, 3, -1, true)]    // right in front of the door
    [TestCase(RoomType.MaintenanceShop, 5, -5, true)]    // two aside, the last square in front
    [TestCase(RoomType.MaintenanceShop, 3, -6, false)]
    [TestCase(RoomType.MaintenanceShop, 6, -2, false)]   // beside the way
    [TestCase(RoomType.MaintenanceShop, 3, 9, false)]    // behind the room
    [TestCase(RoomType.BreakRoom, 5, 4, true)]
    [TestCase(RoomType.BreakRoom, 3, -1, false)]
    public void NoMachineParks_InARoom_OrInFrontOfAShop(RoomType t, int x, int y, bool no) =>
        Assert.AreEqual(no, RoomRules.NoParking(t, new RectInt(0, 0, 8, 8), new Vector2Int(3, 0), new Vector2Int(x, y)));
}
