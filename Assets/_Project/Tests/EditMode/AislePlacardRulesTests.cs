using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Rack = AislePlacardRules.Rack;

public class AislePlacardRulesTests
{
    // A bay 2.65 m long whose row runs along x, with its middle at (x, z).
    static Rack Bay(int aisle, float x, float z, float faceZ, float travelX) => new Rack
    {
        Aisle = aisle, Facing = new Vector2(0f, faceZ), Travel = new Vector2(travelX, 0f),
        Min = new Vector2(x - 1.35f, z - 0.62f), Max = new Vector2(x + 1.35f, z + 0.62f), Floor = 0f, Top = 2f
    };

    static List<Rack> Row(int aisle, float z, float faceZ, float travelX, float from = 0f, int bays = 3) =>
        Enumerable.Range(0, bays).Select(i => Bay(aisle, from + i * 2.65f, z, faceZ, travelX)).ToList();

    [TestCase(1f)]
    [TestCase(-1f)]
    public void ArrowIsUpWhereTravelGoesInAndDownWhereItComesOut(float travel)
    {
        var plan = AislePlacardRules.Plan(Row(1, 0f, 1f, travel));
        Assert.AreEqual(2, plan.Count);
        foreach (var p in plan)
        {
            Assert.AreEqual(p.Ahead, Vector3.Dot(p.Outward, new Vector3(travel, 0f, 0f)) < 0f);
            Assert.AreEqual(p.Outward.x > 0f ? 2 * 2.65f + 1.35f : -1.35f, p.Position.x, 0.001f);
        }
    }

    [Test]
    public void ARowAlongZWorksTheSame()
    {
        var bay = new Rack { Aisle = 4, Facing = Vector2.right, Travel = Vector2.up, Min = new Vector2(-0.6f, 0f), Max = new Vector2(0.6f, 2.7f), Top = 2f };
        var plan = AislePlacardRules.Plan(new[] { bay });
        Assert.AreEqual(2.7f, plan.Single(p => !p.Ahead).Position.z, 0.001f);
        Assert.AreEqual(0f, plan.Single(p => p.Ahead).Position.z, 0.001f);
    }

    [Test]
    public void BackToBackRowsEachShowTheirOwnAisle()
    {
        var racks = Row(1, 0f, -1f, 1f);
        racks.AddRange(Row(2, 1.325f, 1f, -1f));
        var plan = AislePlacardRules.Plan(racks);
        Assert.AreEqual(2, plan.Count(p => p.Aisle == 1));
        Assert.AreEqual(2, plan.Count(p => p.Aisle == 2));
        // Opposite directions: at the same end one arrow points up and the other down.
        Assert.AreEqual(1, plan.Count(p => p.Outward.x < 0f && p.Ahead));
    }

    [Test]
    public void BothSidesOfOneAisleGetPlacards()
    {
        var racks = Row(1, 0f, 1f, 1f);
        racks.AddRange(Row(1, 5.3f, -1f, 1f));
        Assert.AreEqual(4, AislePlacardRules.Plan(racks).Count);
    }

    [Test]
    public void NoPlacardWhereAnotherRackStandsAgainstTheEnd()
    {
        var racks = Row(1, 0f, 1f, 1f);
        racks.AddRange(Row(2, 0f, 1f, 1f, 3 * 2.65f));
        var plan = AislePlacardRules.Plan(racks);
        Assert.AreEqual(1, plan.Count(p => p.Aisle == 1));
        Assert.AreEqual(1, plan.Count(p => p.Aisle == 2));
    }

    [Test]
    public void AWayThroughMakesTwoSections()
    {
        var racks = Row(1, 0f, 1f, 1f);
        racks.AddRange(Row(1, 0f, 1f, 1f, 4 * 2.65f));
        Assert.AreEqual(4, AislePlacardRules.Plan(racks).Count);
    }

    [Test]
    public void RacksWithoutAnAisleGetNone() => Assert.IsEmpty(AislePlacardRules.Plan(Row(-1, 0f, 1f, 1f)));

    [Test]
    public void OnlyTheRackOnTheFloorCarriesThePlacard()
    {
        var racks = Row(1, 0f, 1f, 1f);
        foreach (var r in Row(1, 0f, 1f, 1f)) { var upper = r; upper.Floor = 2f; upper.Top = 4f; racks.Insert(0, upper); }
        var plan = AislePlacardRules.Plan(racks);
        Assert.AreEqual(2, plan.Count);
        Assert.IsTrue(plan.All(p => p.Position.y < 2f));
    }

    [TestCase(1.22f)]
    [TestCase(2f)]
    public void HangsBetweenTheFloorAndTheFirstLevel(float top)
    {
        var bay = Bay(1, 0f, 0f, 1f, 1f);
        bay.Top = top;
        foreach (var p in AislePlacardRules.Plan(new[] { bay }))
        {
            Assert.Less(p.Position.y + AislePlacardRules.Height * 0.5f, top);
            Assert.Greater(p.Position.y - AislePlacardRules.Height * 0.5f, 0f);
        }
    }
}
