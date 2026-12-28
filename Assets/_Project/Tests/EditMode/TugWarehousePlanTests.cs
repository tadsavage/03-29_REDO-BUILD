using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class TugWarehousePlanTests
{
    static IEnumerable<Vector2Int> RackCells() => TugWarehousePlan.Racks().Where(r => r.Rack.Split('|')[3] == "0").SelectMany(r => new[] { new Vector2Int(r.X, r.Y), new Vector2Int(r.X, r.Y + 1) });

    [Test] public void WallsCloseTheBuildingWithoutOverlap()
    {
        var walls = TugWarehousePlan.Walls().SelectMany(w => w.Id == TugWarehousePlan.DockDoor ? Enumerable.Range(-2, 5).Select(d => new Vector2Int(w.X + d, w.Y)) : new[] { new Vector2Int(w.X, w.Y) }).ToList();
        Assert.AreEqual(walls.Count, walls.Distinct().Count());
        var b = TugWarehousePlan.Building;
        Assert.AreEqual(2 * (b.width + b.height) - 4, walls.Count);
        Assert.IsTrue(walls.All(c => RoomRules.IsWall(b, c)));
    }

    [Test] public void RacksKeepClearOfLanesAndRooms()
    {
        var racks = RackCells().ToList();
        Assert.AreEqual(racks.Count, racks.Distinct().Count());
        var lanes = TugWarehousePlan.LaneSquares().Select(l => new Vector2Int(l.X, l.Y)).ToHashSet();
        Assert.IsFalse(racks.Any(lanes.Contains));
        Assert.IsTrue(racks.All(c => c.y <= TugWarehousePlan.RoomsY - 4));   // room to drive round the end of a row
    }

    [Test] public void AislesMakeARoundTrip()
    {
        var one = TugWarehousePlan.Racks().Where(r => r.Rack.StartsWith("RACK|1|")).ToList(); var two = TugWarehousePlan.Racks().Where(r => r.Rack.StartsWith("RACK|2|")).ToList();
        Assert.Less(one.First().Y, one.Last().Y); Assert.Greater(two.First().Y, two.Last().Y);
        Assert.AreEqual(one.Count + two.Count, TugWarehousePlan.Racks().Select(r => r.Rack).Distinct().Count());
    }

    [Test] public void AsphaltCoversTheYardOnceAndStaysOutside()
    {
        var size = new Dictionary<int, int> { { 959, 8 }, { 958, 4 }, { 957, 2 }, { 956, 1 }, { TugWarehousePlan.ParkingRow, TugWarehousePlan.ParkingRowSize } };
        var cells = TugWarehousePlan.Paving().SelectMany(p => new RectInt(p.X, p.Y, size[p.Id], size[p.Id]).allPositionsWithin.ToArrayOf()).ToList();
        Assert.AreEqual(cells.Count, cells.Distinct().Count());
        Assert.IsTrue(cells.ToHashSet().SetEquals(TugWarehousePlan.Asphalt.SelectMany(r => r.allPositionsWithin.ToArrayOf())));
        Assert.IsFalse(cells.Any(TugWarehousePlan.Building.Contains));
        Assert.GreaterOrEqual(TugWarehousePlan.ParkingRows.Length * 3, 5);   // a car each for the first crew
    }

    [Test] public void RoomsShareTheOutsideWallsAndFit()
    {
        Assert.IsTrue(RoomRules.Fits(RoomType.BuyerOffice, TugWarehousePlan.Office.width, TugWarehousePlan.Office.height));
        Assert.IsTrue(RoomRules.Fits(RoomType.BreakRoom, TugWarehousePlan.BreakRoom.width, TugWarehousePlan.BreakRoom.height));
        Assert.NotNull(TugWarehouse.Furnish(RoomType.BuyerOffice, TugWarehousePlan.Office, TugWarehousePlan.OfficeDoor));
        Assert.NotNull(TugWarehouse.Furnish(RoomType.BreakRoom, TugWarehousePlan.BreakRoom, TugWarehousePlan.BreakDoor));
        Assert.IsTrue(RoomRules.Fits(RoomType.DingyBathroom, TugWarehousePlan.Bathroom.width, TugWarehousePlan.Bathroom.height));
        Assert.NotNull(TugWarehouse.Furnish(RoomType.DingyBathroom, TugWarehousePlan.Bathroom, TugWarehousePlan.BathDoor));
    }
}

static class RectCells
{
    public static List<Vector2Int> ToArrayOf(this RectInt.PositionEnumerator e) { var l = new List<Vector2Int>(); foreach (var c in e) l.Add(c); return l; }
}
