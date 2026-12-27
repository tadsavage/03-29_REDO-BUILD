using System.Collections.Generic;
using GameCore.Building.Roof;
using NUnit.Framework;
using UnityEngine;

public class RoofShadeRulesTests
{
    static float Area(List<Rect> r) { float a = 0f; foreach (var x in r) a += x.width * x.height; return a; }

    [Test]
    public void AnOpenBuilding_KeepsItsSkylights()
    {
        Assert.IsFalse(Skylights.Lost(floor: true, wall: false), "a wall is out for a moment");
        Assert.IsTrue(Skylights.Lost(floor: false, wall: false), "the building is gone");
        Assert.IsFalse(Skylights.Lost(floor: true, wall: true), "a room was built under it");
    }

    [Test]
    public void AnOpenBuilding_KeepsItsLadders()
    {
        Assert.IsFalse(RoofLadders.Lost(buildingBehind: true, outside: true, taken: false), "its wall or roof is out for a moment");
        Assert.IsTrue(RoofLadders.Lost(buildingBehind: false, outside: true, taken: false), "the building is gone");
        Assert.IsTrue(RoofLadders.Lost(buildingBehind: true, outside: false, taken: false), "the building was extended past it");
        Assert.IsTrue(RoofLadders.Lost(buildingBehind: true, outside: true, taken: true), "a door went in there");
    }

    [Test]
    public void RegularRoof_GhostsCloseUp_ButNotFromInside()
    {
        Assert.IsTrue(WallSeeThrough.RoofGhosted(false, 20f, 24f, 30f, false));
        Assert.IsFalse(WallSeeThrough.RoofGhosted(false, 27f, 24f, 30f, false), "between the two it stays what it was");
        Assert.IsTrue(WallSeeThrough.RoofGhosted(true, 27f, 24f, 30f, false));
        Assert.IsFalse(WallSeeThrough.RoofGhosted(true, 30f, 24f, 30f, false));
        Assert.IsFalse(WallSeeThrough.RoofGhosted(false, 9f, 24f, 30f, true), "the camera is inside");
        Assert.IsFalse(WallSeeThrough.RoofGhosted(true, 9f, 24f, 30f, true), "it went in through the see-through roof");
    }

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
    public void ShaftCone_IsThreeTimesAsWideAtTheFloor()
    {
        Assert.AreEqual(3f, GameCore.Building.Roof.Skylight.WidthAt(0f), 0.001f);
        Assert.AreEqual(1f, GameCore.Building.Roof.Skylight.WidthAt(1f), 0.001f);
    }

    [Test]
    public void Light_FullInAFreezer_LessInAChiller_HalfElsewhere()
    {
        Assert.AreEqual(1f, Skylight.StrengthIn(GearClimate.Freezer), 1e-4f);
        Assert.AreEqual(0.75f, Skylight.StrengthIn(GearClimate.Cooler), 1e-4f);
        Assert.AreEqual(0.5f, Skylight.StrengthIn(GearClimate.None), 1e-4f);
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
