using System.Linq;
using GameCore.TitleMenu;
using NUnit.Framework;

public class MainMenuFlowTests
{
    private static string[] Open(bool profile, bool save) =>
        MainMenuFlowController.Rows(profile).Where(id => MainMenuFlowController.IsOpen(id, profile, save)).ToArray();

    [TestCase(false)]
    [TestCase(true)]   // old saves do not open anything before there is a manager
    public void WithoutAManagerOnlyFourThingsWork(bool save) =>
        CollectionAssert.AreEquivalent(new[] { "btn-avatar", "btn-settings", "btn-credits", "btn-quit" }, Open(false, save));

    [Test]
    public void WithoutSavesThereIsNothingToGoBackTo() => CollectionAssert.AreEquivalent(
        new[] { "btn-new", "btn-sandbox", "btn-tutorial", "btn-avatar", "btn-settings", "btn-credits", "btn-quit" }, Open(true, false));

    [Test]
    public void WithBothEverythingWorks() => Assert.AreEqual(9, Open(true, true).Length);

    [Test]
    public void PatrolCrossesWaitsAndComesBack()
    {
        // 20 m at 2 m/s = 10 s across, 10 s wait
        WarehouseAmbientPatrol.At(5f, 10f, 2f, 10f, out float x, out bool right, out bool moving);
        Assert.AreEqual(0f, x, 0.01f); Assert.IsTrue(right); Assert.IsTrue(moving);
        WarehouseAmbientPatrol.At(15f, 10f, 2f, 10f, out _, out _, out moving);
        Assert.IsFalse(moving);
        WarehouseAmbientPatrol.At(22f, 10f, 2f, 10f, out x, out right, out moving);
        Assert.AreEqual(6f, x, 0.01f); Assert.IsFalse(right); Assert.IsTrue(moving);
        WarehouseAmbientPatrol.At(45f, 10f, 2f, 10f, out x, out right, out moving);
        Assert.AreEqual(0f, x, 0.01f); Assert.IsTrue(right);
    }
}
