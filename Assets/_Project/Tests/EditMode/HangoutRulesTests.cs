using System.Collections.Generic;
using NUnit.Framework;

namespace GameCore.Tests
{
    public class HangoutRulesTests
    {
        private static readonly HangoutSpot[] Everywhere = { HangoutSpot.BreakRoom, HangoutSpot.Outside, HangoutSpot.Chat, HangoutSpot.Bathroom, HangoutSpot.Wall };

        private static Dictionary<HangoutSpot, int> Count(bool smoker, HangoutSpot last)
        {
            var n = new Dictionary<HangoutSpot, int>();
            for (int i = 0; i < 1000; i++) { var s = HangoutRules.Pick(Everywhere, smoker, last, i / 1000f); n.TryGetValue(s, out int c); n[s] = c + 1; }
            return n;
        }

        [Test] public void SmokersMostlyGoOutside() { var n = Count(true, HangoutSpot.None); Assert.Greater(n[HangoutSpot.Outside], 500); }
        [Test] public void OthersMostlySitInTheBreakRoom() { var n = Count(false, HangoutSpot.None); Assert.Greater(n[HangoutSpot.BreakRoom], n[HangoutSpot.Outside]); Assert.Greater(n[HangoutSpot.BreakRoom], n[HangoutSpot.Chat]); }
        [Test] public void AWallOnlyWhenThereIsNothingElse()
        {
            Assert.IsFalse(Count(false, HangoutSpot.None).ContainsKey(HangoutSpot.Wall));
            Assert.AreEqual(HangoutSpot.Wall, HangoutRules.Pick(new[] { HangoutSpot.Wall }, true, HangoutSpot.None, 0.5f));
        }
        [Test] public void NotTheSameSpotAllDay() => Assert.Less(Count(true, HangoutSpot.Outside)[HangoutSpot.Outside], Count(true, HangoutSpot.None)[HangoutSpot.Outside]);
        [Test] public void NowhereToGoMeansNowhere() => Assert.AreEqual(HangoutSpot.None, HangoutRules.Pick(new HangoutSpot[0], true, HangoutSpot.None, 0.5f));
        [Test] public void TheHighestRollStillPicksSomething() => Assert.AreEqual(HangoutSpot.Bathroom, HangoutRules.Pick(Everywhere, true, HangoutSpot.None, 1f));
        [Test] public void NoSmokingInTheBathroomOrTheStock() { Assert.IsFalse(HangoutRules.MaySmoke(HangoutSpot.Bathroom)); Assert.IsFalse(HangoutRules.MaySmoke(HangoutSpot.Wall)); Assert.IsTrue(HangoutRules.MaySmoke(HangoutSpot.Outside)); }
    }
}
