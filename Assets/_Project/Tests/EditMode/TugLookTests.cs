using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Doing = TugDogRules.Doing;

public class TugLookTests
{
    static RectInt B => TugWarehousePlan.Building;
    static bool Edge(Vector2Int c) => B.Contains(c) && (c.x == B.xMin || c.y == B.yMin || c.x == B.xMax - 1 || c.y == B.yMax - 1);
    static bool Inside(Vector2Int c) => B.Contains(c) && !Edge(c);
    const int All = 90;

    [Test] public void OldRoofSitsOnTheBuildingAsTugLeftIt() => Assert.IsTrue(TugRoof.Fits(B, Edge, Inside, All, 0));

    [Test]
    public void OldRoofComesOffWhenTheBuildingChanges()
    {
        Assert.IsFalse(TugRoof.Fits(B, c => Edge(c) && c != new Vector2Int(B.xMin, 70), Inside, All, 0), "a wall is gone");
        Assert.IsFalse(TugRoof.Fits(B, Edge, c => Inside(c) || c == new Vector2Int(B.xMax, 70), All, 0), "built on");
        Assert.IsFalse(TugRoof.Fits(B, Edge, Inside, All, 1), "a unit on the roof");
        Assert.IsFalse(TugRoof.Fits(B, Edge, Inside, 10, 0), "somebody else's building in the same place");
    }

    [Test]
    public void InnerWallsDoNotTakeTheRoofOff() => Assert.IsTrue(TugRoof.Fits(B, c => Edge(c) || c.y == TugWarehousePlan.RoomsY && B.Contains(c), c => Inside(c) && c.y != TugWarehousePlan.RoomsY, All, 0));

    [Test]
    public void OnlyWallsFloorAndAsphaltAreOld()
    {
        Assert.IsTrue(TugLook.Marks(TugWarehousePlan.Wall, "Walls")); Assert.IsTrue(TugLook.Marks(959, "Parking")); Assert.IsTrue(TugLook.Marks(TugWarehousePlan.Foundation, "Grounds"));
        Assert.IsFalse(TugLook.Marks(TugWarehousePlan.DockDoor, "Walls"), "its number lives in the same field"); Assert.IsFalse(TugLook.Marks(TugWarehousePlan.Rack, "Racking"));
    }

    [Test]
    public void RoofCoversTheWallsAndPeaksInTheMiddle()
    {
        var m = TugRoof.Build(new Rect(0, 0, 21, 40), 10);
        Assert.Less(m.bounds.min.x, -0.5f); Assert.Greater(m.bounds.max.z, 40.5f); Assert.Less(m.bounds.min.y, 10f); Assert.AreEqual(10 + TugRoof.Rise, m.bounds.max.y, 0.3f);
        Assert.IsTrue(m.normals.All(n => n.sqrMagnitude > 0.9f));
    }

    [Test]
    public void DogBarksAtMostEveryTwentySeconds()
    {
        Assert.IsTrue(TugDogRules.MayBark(100, 79, 10, true)); Assert.IsFalse(TugDogRules.MayBark(100, 81, 10, true));
        Assert.IsFalse(TugDogRules.MayBark(100, 0, 10, false), "parked"); Assert.IsFalse(TugDogRules.MayBark(100, 0, 30, true), "far away");
        Assert.IsTrue(TugDogRules.MustDodge(3, true)); Assert.IsFalse(TugDogRules.MustDodge(3, false));
    }

    [Test]
    public void DogJumpsSidewaysNotAheadOfTheTruck()
    {
        Vector3 f = Vector3.forward, to = new(0.4f, 0, 15);   // right in the way of a truck at 10 m/s
        Assert.IsTrue(TugDogRules.MustDodge(TugDogRules.Off(to, f, 9.5f, 3, f * 10).magnitude, true), "sees it coming");
        Assert.IsFalse(TugDogRules.MustDodge(TugDogRules.Off(to, f, 9.5f, 3, -f * 10).magnitude, true), "it drives away");
        Assert.AreEqual(Vector3.right, TugDogRules.Aside(to, f)); Assert.AreEqual(Vector3.left, TugDogRules.Aside(new Vector3(-0.4f, 0, 15), f));
        Assert.AreEqual(0, TugDogRules.Off(new Vector3(0, 0, -8), f, 9.5f, 3, Vector3.zero).magnitude, 0.001f, "under the trailer");
        Assert.IsTrue(TugDogRules.StayPut(new Vector3(2, 0, -8), f, 9.5f, 3), "next to it"); Assert.IsTrue(TugDogRules.StayPut(new Vector3(2.7f, 0, 6), f, 9.5f, 3), "out of its path"); Assert.IsFalse(TugDogRules.StayPut(to, f, 9.5f, 3), "in the way");
    }

    [Test]
    public void TutorialEntryCountsOnce()
    {
        TugWarehouse.EnterNext = true;
        Assert.IsTrue(TugWarehouse.TakeEntry()); Assert.IsFalse(TugWarehouse.TakeEntry(), "the next game is an ordinary one");
    }

    [Test]
    public void DogSleepsAtNight()
    {
        for (int i = 0; i <= 10; i++) { Assert.AreEqual(Doing.Nap, TugDogRules.Next(23, i / 10f)); Assert.AreEqual(Doing.Nap, TugDogRules.Next(3, i / 10f)); }
        Assert.AreEqual(Doing.Walk, TugDogRules.Next(9, 0.9f));
    }

    [Test]
    public void YardThingsStandClearOfTheDoorAndTheBuilding()
    {
        foreach (var j in TugWarehousePlan.Junk) Assert.IsFalse(B.Contains(new Vector2Int(Mathf.RoundToInt(j.x), Mathf.RoundToInt(j.y))) || Mathf.Abs(j.x - TugWarehousePlan.DoorX) < 2.6f && j.y > 40 && j.y < 62, j.name);
        foreach (var w in TugWarehousePlan.Weeds())
        {
            var c = new Vector2Int(w.X, w.Y); bool wallFoot = w.Y == TugWarehousePlan.Front - 1 && Mathf.Abs(w.X - TugWarehousePlan.DoorX) > 3;   // through the cracks, never at the door
            Assert.IsFalse(B.Contains(c) || !wallFoot && TugWarehousePlan.Asphalt.Any(r => r.Contains(c)), "weed at " + c);
        }
        foreach (var s in TugWarehousePlan.DogSpots) Assert.IsFalse(B.Contains(new Vector2Int((int)s.x, (int)s.y)));
    }
}
