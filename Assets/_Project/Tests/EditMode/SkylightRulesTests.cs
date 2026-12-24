using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class SkylightRulesTests
{
    [TestCase(SkylightSize.Small, 1002, 2500, 1, 1)]
    [TestCase(SkylightSize.Medium, 1003, 5000, 2, 2)]
    [TestCase(SkylightSize.Large, 1004, 12500, 4, 3)]
    public void SizesAndPricesAreTheAgreedOnes(SkylightSize s, int item, int price, int w, int d)
    {
        Assert.AreEqual(item, SkylightRules.ItemId(s));
        Assert.AreEqual(price, SkylightRules.Price(s));
        Assert.AreEqual(new Vector2Int(w, d), SkylightRules.Squares(s));
        Assert.AreEqual(s, SkylightRules.OfItem(item));
    }

    [Test] public void OtherItemsAreNoSkylight() { Assert.IsNull(SkylightRules.OfItem(985)); Assert.IsNull(SkylightRules.OfItem(0)); }

    [Test] public void AQuarterTurnSwapsTheSides()
    {
        Assert.AreEqual(new RectInt(5, 6, 4, 3), SkylightRules.Footprint(SkylightSize.Large, 5, 6, 0));
        Assert.AreEqual(new RectInt(5, 6, 3, 4), SkylightRules.Footprint(SkylightSize.Large, 5, 6, 3));
    }

    static readonly RectInt Roof = new(2, 2, 10, 10), Ring = new(1, 1, 12, 12);
    static string Try(RectInt r, RectInt? skylight = null, RectInt? cooler = null) =>
        SkylightRules.Problem(r, c => Roof.Contains(c), c => Ring.Contains(c) && !Roof.Contains(c),
            skylight is { } s ? new List<RectInt> { s } : new List<RectInt>(), cooler is { } k ? new List<RectInt> { k } : new List<RectInt>());

    [Test] public void ItFitsAnywhereInsideTheRoofUpToTheWall()
    {
        Assert.IsNull(Try(new RectInt(2, 2, 4, 3)));
        Assert.IsNull(Try(new RectInt(8, 9, 4, 3)));
    }

    [Test] public void NeverOnAWallOrPastTheRoof()
    {
        Assert.AreEqual("Not on top of a wall", Try(new RectInt(9, 5, 4, 3)));
        Assert.AreEqual("It goes on the roof", Try(new RectInt(20, 20, 1, 1)));
    }

    [Test] public void NeverOnTopOfSomethingElse()
    {
        Assert.AreEqual("Another skylight is in the way", Try(new RectInt(4, 4, 2, 2), skylight: new RectInt(5, 5, 1, 1)));
        Assert.AreEqual("A cooling unit is in the way", Try(new RectInt(4, 4, 2, 2), cooler: new RectInt(5, 5, 4, 3)));
        Assert.IsNull(Try(new RectInt(4, 4, 2, 2), skylight: new RectInt(6, 4, 2, 2)), "side by side is fine");
    }
}
