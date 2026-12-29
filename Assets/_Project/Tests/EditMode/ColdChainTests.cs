using GameCore.Inventory;
using NUnit.Framework;

public class ColdChainTests
{
    [Test]
    public void TheRange_Is32To41()
    {
        Assert.AreEqual(0, ColdChain.Side(32f));
        Assert.AreEqual(0, ColdChain.Side(36f));
        Assert.AreEqual(0, ColdChain.Side(41f));
        Assert.AreEqual(1, ColdChain.Side(42f));
        Assert.AreEqual(-1, ColdChain.Side(31f));
    }

    [Test]
    public void TimeOutside_AddsUp_AndIsNotGivenBack()
    {
        float warm = 0f, cold = 0f;
        for (int i = 0; i < 12; i++) ColdChain.Count(75f, 1f / 6f, ref warm, ref cold);
        ColdChain.Count(36f, 10f, ref warm, ref cold);
        Assert.IsNull(ColdChain.Verdict(warm, cold));
        for (int i = 0; i < 12; i++) ColdChain.Count(75f, 1f / 6f, ref warm, ref cold);
        Assert.IsTrue(ColdChain.Rots(warm));
        StringAssert.Contains("too warm", ColdChain.Verdict(warm, cold));
    }

    [Test]
    public void TooCold_Freezes()
    {
        float warm = 0f, cold = 0f;
        ColdChain.Count(20f, ColdChain.Limit, ref warm, ref cold);
        Assert.IsTrue(ColdChain.Frozen(warm, cold));
        StringAssert.Contains("Freezer rot", ColdChain.Verdict(warm, cold));
    }
}
