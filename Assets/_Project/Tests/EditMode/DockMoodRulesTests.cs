using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Hud;
using GameCore.Inventory;
using NUnit.Framework;

public class DockMoodRulesTests
{
    [TestCase(40000, 0)] [TestCase(39999, 1)] [TestCase(25000, 1)] [TestCase(24999, 2)] [TestCase(15000, 2)] [TestCase(14999, 3)] [TestCase(-500, 3)]
    public void HeatFollowsTheCash(int cash, int level) => Assert.AreEqual(level, DockMoodRules.Heat(cash, 0));

    [Test] public void HeatDoesNotFlickerOnTheLine()
    {
        Assert.AreEqual(1, DockMoodRules.Heat(40500, 1));
        Assert.AreEqual(0, DockMoodRules.Heat(42000, 1));
        Assert.AreEqual(3, DockMoodRules.Heat(16000, 3));
        Assert.AreEqual(2, DockMoodRules.Heat(17000, 3));
        Assert.AreEqual(0, DockMoodRules.Heat(90000, 3));
    }

    [TestCase(-1f, 0)] [TestCase(45f, 0)] [TestCase(44.9f, 1)] [TestCase(25f, 1)] [TestCase(24.9f, 2)] [TestCase(0f, 2)]
    public void SmokeFollowsMoraleAndNoCrewMeansNoSmoke(float morale, int level) => Assert.AreEqual(level, DockMoodRules.Smoke(morale, 0));

    [Test] public void SmokeNeedsAMarginToClear()
    {
        Assert.AreEqual(1, DockMoodRules.Smoke(47f, 1));
        Assert.AreEqual(0, DockMoodRules.Smoke(48f, 1));
        Assert.AreEqual(2, DockMoodRules.Smoke(27f, 2));
    }

    [TestCase(19999, 0)] [TestCase(20000, 1)] [TestCase(35000, 2)] [TestCase(50000, 3)] [TestCase(400000, 3)]
    public void BiggerPaydaysGetABiggerShow(int amount, int tier) => Assert.AreEqual(tier, DockMoodRules.Jackpot(amount));

    [Test] public void OnlyOrderMoneyCounts()
    {
        Assert.IsTrue(DockMoodRules.IsPayday(FinanceCategory.CasePick));
        Assert.IsTrue(DockMoodRules.IsPayday(FinanceCategory.Handling));
        foreach (var no in new[] { "Debug", "Income", "Bot Bailout", "Refund", null }) Assert.IsFalse(DockMoodRules.IsPayday(no));
    }

    [Test] public void MoneyLandingTogetherIsOnePayday()
    {
        var p = new PaydayCounter();
        p.Add(15000, 10f); p.Add(6000, 10.4f);
        Assert.AreEqual(0, p.Take(11f));
        Assert.AreEqual(21000, p.Take(12f));
        Assert.AreEqual(0, p.Take(20f));
        p.Add(9000, 21f); p.Clear();
        Assert.AreEqual(0, p.Take(30f));
    }

    static OrderData Shipped(int day, bool late = false) => new OrderData("o", "c", "n", 1, 1, 1) { Status = OrderData.OrderStatus.Shipped, ClosedDayNumber = day, HasBeenFined = late };

    [Test] public void APerfectDayCountsThatDaysOrders()
    {
        var none = new List<OrderData>();
        Assert.AreEqual(2, DockMoodRules.PerfectOrders(new[] { Shipped(3), Shipped(3), Shipped(2, true) }, none, 3));
        Assert.AreEqual(0, DockMoodRules.PerfectOrders(new[] { Shipped(3), Shipped(3, true) }, none, 3));
        Assert.AreEqual(0, DockMoodRules.PerfectOrders(new[] { Shipped(3) }, new[] { new OrderData("o", "c", "n", 1, 1, 1) { HasBeenFined = true } }, 3));
        Assert.AreEqual(0, DockMoodRules.PerfectOrders(none, none, 3));
    }

    [Test] public void AfterMidnightItIsStillTheNightBefore()
    {
        Assert.AreEqual(4, DockMoodRules.NightOfDay(4, 22));
        Assert.AreEqual(4, DockMoodRules.NightOfDay(5, 2));
        Assert.IsTrue(DockMoodRules.IsNight(20)); Assert.IsTrue(DockMoodRules.IsNight(4)); Assert.IsFalse(DockMoodRules.IsNight(5));
    }
}
