using System;
using System.Linq;
using GameCore.Hud;
using NUnit.Framework;

public class DockMoodLinesTests
{
    [Test] public void EveryEffectHasAHeadlineAndSeveralJokes()
    {
        foreach (DockCause c in Enum.GetValues(typeof(DockCause)))
        {
            if (c == DockCause.None) continue;
            for (int level = 1; level <= 3; level++)
            {
                Assert.IsNotEmpty(DockMoodLines.Title(c, level), $"{c}");
                var q = DockMoodLines.Quips(c, level);
                Assert.GreaterOrEqual(q.Count, 3, $"{c} {level}");
                Assert.IsTrue(q.All(s => !string.IsNullOrWhiteSpace(s)));
                Assert.AreEqual(q.Count, q.Distinct().Count());
            }
        }
    }

    [Test] public void TheHeadlineNamesTheRealCause()
    {
        for (int level = 1; level <= 3; level++) StringAssert.IsMatch("CASH|BROKE", DockMoodLines.Title(DockCause.Cash, level));
        StringAssert.IsMatch("MORALE", DockMoodLines.Title(DockCause.Morale, 1));
        StringAssert.IsMatch("CREW", DockMoodLines.Title(DockCause.Morale, 2));
    }

    /// <summary>The numbers in the tooltip have to be the ones at which the effect really stops.</summary>
    [Test] public void TheLimitsInTheTextAreTheRealOnes()
    {
        StringAssert.Contains("$17,000", DockMoodLines.CashFact(8200, 3));
        Assert.AreEqual(3, DockMoodRules.Heat(16999, 3)); Assert.AreEqual(2, DockMoodRules.Heat(17000, 3));
        StringAssert.Contains("$27,000", DockMoodLines.CashFact(20000, 2));
        Assert.AreEqual(1, DockMoodRules.Heat(27000, 2));
        StringAssert.Contains("$42,000", DockMoodLines.CashFact(30000, 1));
        Assert.AreEqual(0, DockMoodRules.Heat(42000, 1));
        StringAssert.Contains("28", DockMoodLines.MoraleFact(12f, 2));
        Assert.AreEqual(1, DockMoodRules.Smoke(28f, 2));
        StringAssert.Contains("48", DockMoodLines.MoraleFact(38f, 1));
        Assert.AreEqual(0, DockMoodRules.Smoke(48f, 1));
    }

    [TestCase(8200, "$8,200")] [TestCase(-500, "-$500")] [TestCase(0, "$0")]
    public void MoneyReadsLikeMoney(int v, string text) => Assert.AreEqual(text, DockMoodLines.Money(v));

    [Test] public void EveryFeelingHasItsOwnAdvice()
    {
        var all = Enum.GetValues(typeof(Feeling)).Cast<Feeling>().Select(DockMoodLines.Gripe).ToList();
        Assert.AreEqual(all.Count, all.Distinct().Count());
    }
}
