using NUnit.Framework;

public class WarehouseGrimeTests
{
    [Test] public void DirtyWhenUnknownCleanWhenRespected()
    {
        Assert.AreEqual(0f, WarehouseGrime.Clean(0)); Assert.AreEqual(0.5f, WarehouseGrime.Clean(150), .001f);
        Assert.AreEqual(1f, WarehouseGrime.Clean(300)); Assert.AreEqual(1f, WarehouseGrime.Clean(1000)); Assert.AreEqual(0f, WarehouseGrime.Clean(-5));
    }

    [TestCase(49, 0.47f)] [TestCase(106, 0.505f)] [TestCase(63, 1.45f)]
    public void DirtLiesBesideADoorNeverInIt(int id, float open)
    {
        var feet = WarehouseDirt.Feet(id);
        Assert.AreEqual(4, feet.Length, "left and right, outside and inside");
        foreach (var f in feet) { Assert.Less(f.From, f.To); Assert.IsTrue(f.To < -open || f.From > open); }
    }

    [Test] public void EveryWallWithALedgeGathersDirt()
    {
        foreach (int id in new[] { 82, 17, 66, 919, 102, 103, 104, 105, 986, 987, 988 }) Assert.IsNotEmpty(WarehouseDirt.Feet(id), id.ToString());
        Assert.IsEmpty(WarehouseDirt.Feet(965), "office glass goes down to the floor");
    }

    [Test] public void LanesBarriersAndRoofFixturesAreDirtyToo()
    {
        foreach (int id in new[] { 32, 33, 35 }) Assert.AreEqual(5, TugLook.FloorLook(id), "lines on the floor " + id);
        Assert.AreEqual(2, TugLook.FloorLook(34)); Assert.AreEqual(4, TugLook.FloorLook(9), "the guard round a rollup door"); Assert.AreEqual(4, TugLook.FloorLook(920));
        Assert.AreEqual(-1, TugLook.FloorLook(50), "machines have dirt of their own");
        Assert.AreEqual(-1, TugLook.PartLook("Charging", false, 0f, false, true, false, 2000), "a lamp that happens to be off");
        Assert.Greater(WarehouseDirt.FixtureWorn("Skylight _ frosted blue glass"), WarehouseDirt.FixtureWorn("CoolingUnit"));
        Assert.Less(WarehouseDirt.FixtureWorn("RoofCoping"), WarehouseDirt.FixtureWorn("CoolingUnit"));
    }

    [Test] public void DoorPartsGetTheirOwnRust()
    {
        const int wall = 1, leaf = 4;
        Assert.AreEqual(wall, TugLook.PartLook("ShippingDoor(Clone)", true, 9f, true, true, false, 2000));
        Assert.AreEqual(wall, TugLook.PartLook("Over", false, 2.35f, true, true, false, 2000));
        Assert.AreEqual(leaf, TugLook.PartLook("Jamb", false, 4.5f, false, true, false, 2000), "an office's metal frame");
        Assert.AreEqual(leaf, TugLook.PartLook("Door.001", false, 2.5f, true, true, false, 2000));
        Assert.AreEqual(-1, TugLook.PartLook("GreenLight-EXT", false, 0.3f, true, true, true, 2450));
        Assert.AreEqual(-1, TugLook.PartLook("DoorNumber", false, 0.6f, true, true, false, 2000), "it has to be read");
        Assert.AreEqual(-1, TugLook.PartLook("Glass", false, 4.5f, false, true, false, 3000)); Assert.AreEqual(-1, TugLook.PartLook("Text_Front", false, 1f, true, false, false, 3000));
    }
}
