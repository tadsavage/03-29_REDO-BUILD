using NUnit.Framework;

/// <summary>T-Wall.prefab joins west, east and south at rotation 0 (measured on the mesh), and +90 degrees turns north into east.</summary>
public class WallTeeRotationTests
{
    [TestCase(false, true, true, true, 0f)]    // nothing to the north
    [TestCase(true, false, true, true, 90f)]   // east
    [TestCase(true, true, false, true, 180f)]  // south
    [TestCase(true, true, true, false, 270f)]  // west
    public void StemPointsAtTheWallThatButtsIn(bool n, bool e, bool s, bool w, float expected) =>
        Assert.AreEqual(expected, WallConnectivityManager.TWallRotationForMissing(n, s, e, w));
}
