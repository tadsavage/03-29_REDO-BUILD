using System.Collections.Generic;
using GameCore.Hud;
using NUnit.Framework;

public class PaydayRulesTests
{
    static readonly PaydaySize[] All = { PaydaySize.Laugh, PaydaySize.Fair, PaydaySize.Rich, PaydaySize.Huge };

    [TestCase(-500, PaydaySize.Laugh)] [TestCase(0, PaydaySize.Laugh)] [TestCase(9999, PaydaySize.Laugh)]
    [TestCase(10000, PaydaySize.Fair)] [TestCase(14999, PaydaySize.Fair)]
    [TestCase(15000, PaydaySize.Rich)] [TestCase(29999, PaydaySize.Rich)]
    [TestCase(30000, PaydaySize.Huge)] [TestCase(250000, PaydaySize.Huge)]
    public void SizeFollowsTheMoney(int amount, PaydaySize size) => Assert.AreEqual(size, PaydayRules.Size(amount));

    [Test] public void TheNumberRunsUpAndEndsExactly()
    {
        foreach (var size in All)
        {
            int last = -1;
            for (float t = 0f; t < 3f; t += 0.05f) { int n = PaydayRules.Shown(31487, t, size); Assert.GreaterOrEqual(n, last); Assert.LessOrEqual(n, 31487); last = n; }
            Assert.AreEqual(31487, last);
        }
        Assert.AreEqual(0, PaydayRules.Shown(31487, 0f, PaydaySize.Huge));
        Assert.AreEqual(4200, PaydayRules.Shown(4200, 0f, PaydaySize.Laugh));
    }

    [Test] public void AQueueIsQuickerButTheNumberAlwaysFinishes()
    {
        foreach (var size in All)
        {
            Assert.Less(PaydayRules.Seconds(size, true), PaydayRules.Seconds(size, false));
            Assert.Greater(PaydayRules.Seconds(size, true), PaydayRules.CountSeconds(size) + 1.5f);
        }
    }

    [Test] public void NeverTheSameLineTwiceInARowAndEveryLineCanCome()
    {
        foreach (var size in All)
        {
            int n = PaydayRules.Lines(size).Length; var seen = new HashSet<int>();
            for (int last = -1; last < n; last++)
                for (float r = 0f; r <= 1f; r += 0.01f)
                {
                    int i = PaydayRules.NextLine(n, last, r);
                    Assert.That(i, Is.InRange(0, n - 1)); Assert.AreNotEqual(last, i); seen.Add(i);
                }
            Assert.AreEqual(n, seen.Count);
        }
    }

    [TestCase("OG1", "for order OG1")] [TestCase("OG1, OG2", "for orders OG1, OG2")] [TestCase("a, b, c, d", "for 4 orders")] [TestCase(null, "")]
    public void OrdersAreNamed(string orders, string text) => Assert.AreEqual(text, PaydayRules.For(orders));

    [TestCase(1234567, "$1,234,567")] [TestCase(0, "$0")] [TestCase(-250, "-$250")]
    public void MoneyIsWrittenOut(int amount, string text) => Assert.AreEqual(text, PaydayRules.Money(amount).Replace('.', ',').Replace('\u00a0', ','));
}
