using System.Collections.Generic;
using NUnit.Framework;

namespace GameCore.Tests
{
    /// <summary>Rodents (2026-12-24): one, two, four... and a pallet gnawed through.</summary>
    public class PestRulesTests
    {
        private static PestState With(int rats, long hour = 100)
        {
            var s = new PestState();
            for (int i = 0; i < rats; i++) PestRules.Add(s, hour);
            return s;
        }

        [Test]
        public void Breeding_DoublesEachNight_UpToTheCap()
        {
            var s = With(1);
            var seen = new List<int> { s.rats.Count };
            for (int night = 0; night < 6; night++) { PestRules.Breed(s, 100 + night * 24); seen.Add(s.rats.Count); }
            CollectionAssert.AreEqual(new[] { 1, 2, 4, 8, 16, 24, 24 }, seen);
        }

        [Test]
        public void Arrival_NeedsDirt_AndAContractLowersIt()
        {
            Assert.AreEqual(0f, PestRules.ArrivalChance(0, 0, PestContract.Never));
            float none = PestRules.ArrivalChance(3, 0, PestContract.Never);
            Assert.Greater(none, PestRules.ArrivalChance(3, 0, PestContract.Monthly));
            Assert.Greater(PestRules.ArrivalChance(3, 0, PestContract.Weekly), PestRules.ArrivalChance(3, 0, PestContract.Daily));
        }

        [Test]
        public void OlderRats_AreBigger_AndGnawFaster()
        {
            Assert.Greater(PestRules.Scale(4f), PestRules.Scale(0f));
            Assert.Greater(PestRules.Gnaw(4f), PestRules.Gnaw(0f));
            Assert.AreEqual(PestRules.GrownScale, PestRules.Scale(100f), 0.001f);
        }

        [Test]
        public void Nest_IsRuinedInTime_AndIsNotANestAfter()
        {
            var s = With(3);
            PestRules.Settle(s, new[] { "A", "B" });
            Assert.AreEqual(1, s.nests.Count);
            int hours = 0;
            while (s.ruined.Count == 0 && hours < 100) PestRules.GnawHour(s, 100 + ++hours);
            Assert.That(hours, Is.InRange(6, 14));
            CollectionAssert.AreEqual(new[] { "A" }, s.ruined);
            Assert.AreEqual(0, s.nests.Count);
            Assert.AreEqual("", s.rats[0].nest);
        }

        [Test]
        public void FullColony_SpreadsOverEightPallets()
        {
            var s = With(PestRules.Cap);
            var pallets = new List<string>();
            for (int i = 0; i < 20; i++) pallets.Add("P" + i);
            PestRules.Settle(s, pallets);
            Assert.AreEqual(8, s.nests.Count);
        }

        [Test]
        public void Visit_AlwaysCatchesOne_AndTheLastRatResetsTheClock()
        {
            var s = With(1);
            var got = PestRules.Caught(s, 0.5f, () => 0.99f);
            Assert.AreEqual(1, got.Count);
            PestRules.Remove(s, got[0]);
            Assert.AreEqual(0, s.rats.Count);
            Assert.AreEqual(-1, s.since);
        }

        [Test]
        public void Visits_ComeAtNine_ByTheContract()
        {
            Assert.AreEqual(-1, PestRules.NextVisit(30, PestContract.Never));
            Assert.AreEqual(33, PestRules.NextVisit(30, PestContract.Daily));    // day 1, 06:00 -> the same day at 09:00
            Assert.AreEqual(57, PestRules.NextVisit(40, PestContract.Daily));
            Assert.AreEqual(24 + 7 * 24 + 9, PestRules.NextVisit(30, PestContract.Weekly));
        }
    }
}
