using NUnit.Framework;

public class SpoilageRulesTests
{
    [Test] public void ThreeDaysFromDayFiveIsGoodUntilDaySeven() => Assert.AreEqual(7, SpoilageRules.LastGoodDay(5, 3));

    [TestCase(7, 5, 3)]
    [TestCase(7, 7, 1)]
    [TestCase(7, 8, 0)]
    public void DaysLeftCountsToday(int last, int today, int left) => Assert.AreEqual(left, SpoilageRules.DaysLeft(last, today));

    [TestCase(-1, 5, false, "No code date")]
    [TestCase(7, 5, false, "Good for 3 days")]
    [TestCase(7, 7, false, "Rots tonight")]
    [TestCase(7, 8, true, "ROTTEN")]
    public void CardWords(int last, int today, bool rotten, string words) => Assert.AreEqual(words, SpoilageRules.CardLine(last, today, rotten));
}
