using GameCore.Labor;
using NUnit.Framework;

public class GrowthRulesTests
{
    [Test] public void WhatTheNextLevelCosts()
    {
        Assert.AreEqual(70, GrowthRules.Need(1)); Assert.AreEqual(120, GrowthRules.Need(2)); Assert.AreEqual(180, GrowthRules.Need(4)); Assert.AreEqual(240, GrowthRules.Need(6)); Assert.AreEqual(0, GrowthRules.Need(20));
        int total = 0; for (int l = 1; l < 5; l++) total += GrowthRules.Need(l);
        Assert.AreEqual(520, total);
    }

    [Test] public void OneBigAwardCanBeTwoLevels()
    {
        var g = new EmployeeGrowth(); int lv = 1;
        Assert.AreEqual(2, GrowthRules.Add(g, ref lv, 195)); Assert.AreEqual(3, lv); Assert.AreEqual(5, g.xp);
        lv = 20; g.xp = 0;
        Assert.AreEqual(0, GrowthRules.Add(g, ref lv, 999)); Assert.AreEqual(0, g.xp); Assert.AreEqual(20, lv);
        lv = 19; g.xp = 0;
        Assert.AreEqual(1, GrowthRules.Add(g, ref lv, 9999)); Assert.AreEqual(0, g.xp); Assert.AreEqual(20, lv);
    }

    [Test] public void EverybodyLevelsInAThreeDayDemo()
    {
        Assert.GreaterOrEqual(3 * 8 * GrowthRules.PerHour, GrowthRules.Need(1));                               // showing up is enough
        Assert.Greater(2 * (8 * GrowthRules.PerHour + GrowthRules.JobsADay), GrowthRules.Need(1));             // the hardest worker: day two
        Assert.Less(8 * GrowthRules.PerHour + GrowthRules.JobsADay, GrowthRules.Need(1));                      // and nobody on day one
    }

    [Test] public void WorkCountsUpToTwelveADayAndStragglersCatchUp()
    {
        Assert.AreEqual(8f, GrowthRules.Counted(0f, 8f)); Assert.AreEqual(4f, GrowthRules.Counted(8f, 8f)); Assert.AreEqual(0f, GrowthRules.Counted(12f, 8f));
        Assert.AreEqual(1.5f, GrowthRules.Behind(1, 1.4f)); Assert.AreEqual(1f, GrowthRules.Behind(2, 1.4f)); Assert.AreEqual(1f, GrowthRules.Behind(3, 3f));
    }

    [Test] public void RookiesAndVeterans()
    {
        Assert.AreEqual(.85f, GrowthRules.HandPace(1), .001f); Assert.AreEqual(1f, GrowthRules.HandPace(5), .001f);
        Assert.AreEqual(1.08f, GrowthRules.HandPace(10), .001f); Assert.AreEqual(1.15f, GrowthRules.HandPace(20), .001f);
        Assert.AreEqual(.85f, GrowthRules.HandPace(-3), .001f); Assert.AreEqual(1.15f, GrowthRules.HandPace(99), .001f);
        Assert.AreEqual(1.6f, GrowthRules.Mistakes(1), .001f); Assert.AreEqual(1f, GrowthRules.Mistakes(5), .001f); Assert.AreEqual(.4f, GrowthRules.Mistakes(20), .001f);
        Assert.AreEqual(1.3f, GrowthRules.Risk(1), .001f); Assert.AreEqual(.7f, GrowthRules.Risk(20), .001f);
        Assert.AreEqual(1.25f, GrowthRules.WageShare(20), .001f);
        Assert.AreEqual(10f, GrowthRules.LessonXp(1), .01f); Assert.AreEqual(4f, GrowthRules.LessonXp(20), .01f);
        for (int l = 2; l <= 20; l++) { Assert.Greater(GrowthRules.HandPace(l), GrowthRules.HandPace(l - 1)); Assert.Less(GrowthRules.Risk(l), GrowthRules.Risk(l - 1)); }
    }

    [Test] public void TheOldSkillNumberFollowsTheLevel()
    {
        Assert.AreEqual(0f, GrowthRules.SkillNumber(1, 0)); Assert.AreEqual(100f, GrowthRules.SkillNumber(20, 0));
        Assert.Greater(GrowthRules.SkillNumber(3, 10), GrowthRules.SkillNumber(3, 0));
    }

    [Test] public void AJobInTheQueue()
    {
        Assert.AreEqual(8, GrowthRules.TaskXp(WorkTaskType.OrderSelect)); Assert.AreEqual(1, GrowthRules.TaskXp(WorkTaskType.Putaway)); Assert.AreEqual(0, GrowthRules.TaskXp(WorkTaskType.ChargeMHE));
    }

    [Test] public void SkillsAreFactors()
    {
        var r = new EmployeeRecord(); r.growth = new EmployeeGrowth();
        Assert.AreEqual(1f, SkillEffects.UpBy(r, "sel.pedal_down", .05f)); Assert.AreEqual(1f, SkillEffects.UpBy(null, "sel.pedal_down", .05f));
        r.growth.skills.Add(new SkillRank { id = "sel.pedal_down", n = 1 });
        Assert.AreEqual(1.05f, SkillEffects.UpBy(r, "sel.pedal_down", .05f), .0001f); Assert.AreEqual(.95f, SkillEffects.DownBy(r, "sel.pedal_down", .05f), .0001f);
        r.growth.skills[0].n = 3;
        Assert.AreEqual(1.15f, SkillEffects.UpBy(r, "sel.pedal_down", .05f), .0001f);
    }

    [Test] public void AStampedOrderGivesBackOnlyWhatWasPaid()
    {
        var s = new GameCore.Inventory.ShipmentData("v", "Vendor", 1, 0);
        s.LineItems.Add(new GameCore.Inventory.ShipmentLineItem("a", 40, 100, -1)); s.LineItems.Add(new GameCore.Inventory.ShipmentLineItem("b", 60, 100, -1));
        Assert.AreEqual(10000, s.TotalCost); Assert.AreEqual(4000, s.Paid(4000));
        s.Discount = s.TotalCost / 100;
        Assert.AreEqual(9900, s.Paid(s.TotalCost)); Assert.AreEqual(3960, s.Paid(4000));
    }
}
