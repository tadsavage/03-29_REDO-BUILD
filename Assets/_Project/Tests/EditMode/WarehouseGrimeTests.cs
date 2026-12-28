using NUnit.Framework;

public class WarehouseGrimeTests
{
    [Test] public void DirtyWhenUnknownCleanWhenRespected()
    {
        Assert.AreEqual(0f, WarehouseGrime.Clean(0)); Assert.AreEqual(0.5f, WarehouseGrime.Clean(150), .001f);
        Assert.AreEqual(1f, WarehouseGrime.Clean(300)); Assert.AreEqual(1f, WarehouseGrime.Clean(1000)); Assert.AreEqual(0f, WarehouseGrime.Clean(-5));
    }
}
