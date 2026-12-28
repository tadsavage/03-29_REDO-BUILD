using GameCore.Inventory;
using NUnit.Framework;

public class ReputationTests
{
    [TestCase(1, 0)] [TestCase(12, 0)] [TestCase(300, 0)] [TestCase(0, 0)]
    public void PleasingASupplierEarnsNoReputation(int delta, int expected) => Assert.AreEqual(expected, ReputationService.FromPartnership(delta));

    [Test]
    public void SupplierDriversEarnALittle()
    {
        Assert.Greater(ReputationService.DriverGain(false), 0);
        Assert.AreEqual(0, ReputationService.DriverGain(true), "he was kept waiting");
        Assert.Less(2 * ReputationService.DriverGain(false), ReputationService.PerfectOrderGain, "customers count for more");
    }

    [TestCase(-10, -5)] [TestCase(-20, -10)]
    public void LettingASupplierDownStillCosts(int delta, int expected) => Assert.AreEqual(expected, ReputationService.FromPartnership(delta));
}
