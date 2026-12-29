using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class RoofPoolsTests
{
    private const float Cell = 1.325f;
    private static bool[,] Roof(int w, int h) { var m = new bool[w + 10, h + 10]; for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) m[x + 5, y + 5] = true; return m; }

    [Test] public void AboutOneForEveryHundredSquares()
    {
        Assert.AreEqual(0, RoofPools.Wanted(6)); Assert.AreEqual(1, RoofPools.Wanted(30)); Assert.AreEqual(2, RoofPools.Wanted(220)); Assert.AreEqual(RoofPools.Most, RoofPools.Wanted(9000));
        Assert.AreEqual(2, RoofPools.Place(Roof(10, 22), new List<RectInt>(), Cell).Count);
    }

    [Test] public void WaterStaysOnFreeRoof()
    {
        var roof = Roof(12, 30); var taken = new List<RectInt> { new RectInt(9, 12, 3, 4), new RectInt(6, 25, 4, 3) };
        var pools = RoofPools.Place(roof, taken, Cell);
        Assert.IsNotEmpty(pools);
        foreach (var p in pools)
            for (int i = 0; i < 90; i++)
            {
                float a = i * 4f * Mathf.Deg2Rad, reach = RoofPools.Reach(p.Seed, a), t = p.Turn * Mathf.Deg2Rad;
                Assert.That(reach, Is.InRange(0.3f, 1f));
                float x = Mathf.Cos(a) * p.Length / 2f * reach, y = Mathf.Sin(a) * p.Width / 2f * reach;
                var at = (p.At + new Vector2(x * Mathf.Cos(t) - y * Mathf.Sin(t), x * Mathf.Sin(t) + y * Mathf.Cos(t))) / Cell;
                var c = new Vector2Int(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y));
                Assert.IsTrue(roof[c.x, c.y]); foreach (var r in taken) Assert.IsFalse(r.Contains(c));
            }
    }

    [Test] public void SameRoofSamePools()
    {
        var a = RoofPools.Place(Roof(14, 20), new List<RectInt>(), Cell); var b = RoofPools.Place(Roof(14, 20), new List<RectInt>(), Cell);
        Assert.AreEqual(a.Count, b.Count); for (int i = 0; i < a.Count; i++) { Assert.AreEqual(a[i].At, b[i].At); Assert.AreEqual(a[i].Turn, b[i].Turn); }
    }

    [Test] public void NoRoomNoWater() => Assert.IsEmpty(RoofPools.Place(Roof(2, 20), new List<RectInt>(), Cell));
}
