using System.Collections.Generic;
using GameCore.Building.Roof;
using NUnit.Framework;
using UnityEngine;

public class RoofShadeRulesTests
{
    static float Area(List<Rect> r) { float a = 0f; foreach (var x in r) a += x.width * x.height; return a; }

    [Test]
    public void NoHoles_TheCellStaysWhole()
    {
        var into = new List<Rect>();
        RoofShadeRules.Cut(new Rect(0, 0, 2, 2), new List<Rect>(), into);
        Assert.AreEqual(1, into.Count);
        Assert.AreEqual(4f, Area(into), 1e-4f);
    }

    [Test]
    public void HoleInTheMiddle_LeavesEverythingElse_AndNothingInTheHole()
    {
        var into = new List<Rect>();
        var hole = new Rect(0.5f, 0.5f, 1f, 1f);
        RoofShadeRules.Cut(new Rect(0, 0, 2, 2), new List<Rect> { hole }, into);
        Assert.AreEqual(3f, Area(into), 1e-4f);
        foreach (var r in into) Assert.IsFalse(r.Overlaps(hole));
    }

    [Test]
    public void TwoHoles_BothAreCut()
    {
        var into = new List<Rect>();
        RoofShadeRules.Cut(new Rect(0, 0, 4, 1), new List<Rect> { new(0, 0, 1, 1), new(3, -1, 2, 3) }, into);
        Assert.AreEqual(2f, Area(into), 1e-4f);
    }

    [Test]
    public void HoleElsewhere_ChangesNothing()
    {
        var into = new List<Rect>();
        RoofShadeRules.Cut(new Rect(0, 0, 1, 1), new List<Rect> { new(5, 5, 1, 1) }, into);
        Assert.AreEqual(1f, Area(into), 1e-4f);
    }

    [Test]
    public void ShaftCone_IsTwiceAsWideAtTheFloor()
    {
        Assert.AreEqual(2f, GameCore.Building.Roof.Skylight.WidthAt(0f), 0.001f);
        Assert.AreEqual(1f, GameCore.Building.Roof.Skylight.WidthAt(1f), 0.001f);
    }

    [Test]
    public void ShaftFade_ReachesTheFloor_AndIsSoftAtBothEnds()
    {
        Assert.Greater(Skylight.ShaftFade(0.15f), 0.6f);   // near the floor it still shows
        Assert.Greater(Skylight.ShaftFade(0.9f), 0.9f);
        Assert.AreEqual(0f, Skylight.ShaftFade(0f), 1e-4f);
        Assert.AreEqual(0f, Skylight.ShaftFade(1f), 1e-4f);
    }
}
