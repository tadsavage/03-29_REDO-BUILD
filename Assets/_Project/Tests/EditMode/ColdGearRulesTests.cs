using NUnit.Framework;

public class ColdGearRulesTests
{
    [TestCase(75f, GearClimate.None)] [TestCase(60f, GearClimate.None)] [TestCase(55f, GearClimate.Cooler)] [TestCase(36f, GearClimate.Cooler)]
    [TestCase(33f, GearClimate.Freezer)] [TestCase(-10f, GearClimate.Freezer)]
    public void TheRoomDecides(float temp, GearClimate wanted) => Assert.AreEqual(wanted, ColdGearRules.For(temp, GearClimate.None));

    [Test] public void ARoomAtItsLimitDoesNotMakePeopleChangeAllDay()
    {
        Assert.AreEqual(GearClimate.Cooler, ColdGearRules.For(35.5f, GearClimate.Cooler));
        Assert.AreEqual(GearClimate.Freezer, ColdGearRules.For(35.5f, GearClimate.Freezer));
        Assert.AreEqual(GearClimate.Cooler, ColdGearRules.For(36f, GearClimate.Freezer));
        Assert.AreEqual(GearClimate.Cooler, ColdGearRules.For(56f, GearClimate.Cooler));
        Assert.AreEqual(GearClimate.None, ColdGearRules.For(56f, GearClimate.None));
    }

    [Test] public void ColderGearAtOnceWarmerClothesLater()
    {
        Assert.AreEqual(GearClimate.Freezer, ColdGearRules.Next(GearClimate.Cooler, GearClimate.Freezer, 0f));
        Assert.AreEqual(GearClimate.Cooler, ColdGearRules.Next(GearClimate.None, GearClimate.Cooler, 0f));
        Assert.AreEqual(GearClimate.Freezer, ColdGearRules.Next(GearClimate.Freezer, GearClimate.None, 19f));
        Assert.AreEqual(GearClimate.None, ColdGearRules.Next(GearClimate.Freezer, GearClimate.None, 20f));
    }

    [Test] public void NamesSayWhereAPartIsWorn()
    {
        Assert.AreEqual(GearClimate.Freezer, ColdGearRules.FromName("FreezerParka-Navy"));
        Assert.AreEqual(GearClimate.Freezer, ColdGearRules.FromName("BalaclavaThreeHole-Navy"));
        Assert.AreEqual(GearClimate.Cooler, ColdGearRules.FromName("CoolerJeans-Blue"));
        Assert.AreEqual(GearClimate.Cooler | GearClimate.Freezer, ColdGearRules.FromName("Beanie-Navy"));
        Assert.AreEqual(GearClimate.None, ColdGearRules.FromName("HardhatRed"));
        Assert.AreEqual("Navy", ColdGearRules.Colour("FreezerParka-Navy"));
        Assert.AreEqual("", ColdGearRules.Colour("Body"));
    }

    [TestCase("man_police", "Guard")] [TestCase("woman_construction_worker", "Worker")] [TestCase("woman_business", "Boss")]
    [TestCase("man_paramedic", null)] [TestCase("Male_Torso_Body", null)] [TestCase(null, null)]
    public void StaffModelsAreKnownByTheirMesh(string mesh, string key) => Assert.AreEqual(key, ColdGearRules.StaffKey(mesh));

    [Test] public void AGuardStaysRecognisable()
    {
        Assert.IsTrue(ColdGearRules.IsGuards("FreezerParka-Guard"));
        Assert.IsFalse(ColdGearRules.IsGuards("FreezerParka-Navy"));
        Assert.AreEqual(GearClimate.Cooler, ColdGearRules.FromName("CoolerJacket-Guard"));
        Assert.IsTrue(ColdGearRules.KeepsOwnHat("Guard", GearClimate.Cooler));
        Assert.IsFalse(ColdGearRules.KeepsOwnHat("Guard", GearClimate.Freezer));
        Assert.IsFalse(ColdGearRules.KeepsOwnHat("Office", GearClimate.Cooler));
    }

    [TestCase("Female_Feet_StockingsGray", true)] [TestCase("Male_Feet_Body", true)] [TestCase(null, true)] [TestCase("Male_Feet_Boots_Tan", false)]
    public void NobodyGoesInBarefoot(string feet, bool needs) => Assert.AreEqual(needs, ColdGearRules.NeedsShoes(feet));
}
