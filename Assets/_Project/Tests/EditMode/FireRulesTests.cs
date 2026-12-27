using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GameCore.Tests
{
    /// <summary>Fires (2026-12-26): how they start, spread and end, who fights them and what they cost.</summary>
    public class FireRulesTests
    {
        static FireState Lit(int x = 0, int y = 0, float fuel = 10f) { var s = new FireState { burning = true, seen = true }; FireRules.Light(s, new Vector2Int(x, y), fuel); return s; }
        static void Run(FireState s, System.Func<Vector2Int, float> fuel, System.Func<float> roll, int minutes, List<Vector2Int> ruined = null)
        { for (int i = 0; i < minutes; i++) FireRules.Step(s, fuel, roll, ruined ?? new List<Vector2Int>(), new List<Vector2Int>()); }

        [Test]
        public void SpreadsToWhatBurns_NeverThroughAWall()
        {
            var s = Lit();
            Run(s, c => c.x > 0 ? -1f : c.x == -1 && c.y == 0 ? 10f : 0f, () => 0.05f, 3);   // 5%: enough for fuel, not for bare floor
            Assert.IsTrue(FireRules.Burning(s, new Vector2Int(-1, 0)));
            Assert.AreEqual(2, s.squares.Count);
            Run(s, c => c.x > 0 ? -1f : 10f, () => 0f, 6);
            Assert.IsFalse(s.squares.Any(q => q.x > 0));
        }

        [Test]
        public void RunsFasterOverARoomsFloor_ThanTheOpenHall()
        {
            int Size(float floor)
            {
                var rng = new System.Random(4); int sum = 0;
                for (int i = 0; i < 300; i++) { var s = Lit(fuel: 14f); Run(s, c => Mathf.Abs(c.x) > 3 || Mathf.Abs(c.y) > 3 ? -1f : floor, () => (float)rng.NextDouble(), 14); sum += s.squares.Count + s.burnt.Count; }
                return sum;
            }
            Assert.Greater(Size(FireRules.RoomFloor), Size(0f) * 1.3f);
        }

        [Test]
        public void BurnsOutByItself_AndNeverLightsTheSameSquareTwice()
        {
            var s = Lit(fuel: 10f);
            Run(s, _ => 0f, () => 1f, 10);
            Assert.AreEqual(0, s.squares.Count);
            Assert.AreEqual(1, s.burnt.Count);
            FireRules.Light(s, new Vector2Int(1, 0), 10f);
            Run(s, _ => 10f, () => 0f, 4);
            Assert.IsFalse(FireRules.Burning(s, Vector2Int.zero));
        }

        [Test]
        public void ContentsAreLostAtHalfTime_OnceOnly()
        {
            var s = Lit(fuel: 10f); var ruined = new List<Vector2Int>();
            Run(s, _ => 0f, () => 1f, 4, ruined);
            Assert.AreEqual(0, ruined.Count);
            Assert.IsFalse(FireRules.PutOut(Lit(fuel: 10f), Vector2Int.zero), "put out early: saved");
            Run(s, _ => 0f, () => 1f, 3, ruined);
            Assert.AreEqual(1, ruined.Count);
            Assert.IsTrue(FireRules.PutOut(s, Vector2Int.zero), "too late");
        }

        [Test]
        public void NeverBurnsTheWholeBuilding()
        {
            var s = Lit(fuel: 20f);
            for (int i = 0; i < 200; i++) { Run(s, _ => 20f, () => 0f, 1); Assert.LessOrEqual(s.squares.Count, FireRules.MostBurning); }
            Assert.LessOrEqual(s.burnt.Count, FireRules.MostBurnt);
            Assert.AreEqual(0, s.squares.Count);
        }

        [Test]
        public void NotInTheFirstDays_NotTwoAtOnce_NotRightAfterOne()
        {
            Assert.IsFalse(FireRules.MayStart(5, -99, false));
            Assert.IsTrue(FireRules.MayStart(6, -99, false));
            Assert.IsFalse(FireRules.MayStart(6, -99, true));
            Assert.IsFalse(FireRules.MayStart(10, 7, false));
            Assert.IsTrue(FireRules.MayStart(11, 7, false));
        }

        [Test]
        public void TheCall_AfterFiveMinutes_AtOnceForChemicalsAndTheRoof()
        {
            var s = Lit(); s.since = 100;
            Assert.IsFalse(FireRules.Calls(s, 104));
            Assert.IsTrue(FireRules.Calls(s, 105));
            s.chemical = true; Assert.IsTrue(FireRules.Calls(s, 101));
            s.chemical = false; s.place = (int)FirePlace.Roof; Assert.IsTrue(FireRules.Calls(s, 101));
            s.Help = FireHelp.Called; Assert.IsFalse(FireRules.Calls(s, 200));
        }

        [Test]
        public void Fees() { Assert.AreEqual(1200, FireRules.Fee(false)); Assert.AreEqual(10000, FireRules.Fee(true)); Assert.AreEqual(500, FireRules.AmbulanceTrip); }

        [Test]
        public void WhoFights_WhoFilms()
        {
            Assert.IsTrue(FireRules.Fights(60f, 60f));
            Assert.IsFalse(FireRules.Fights(60f, 30f));
            Assert.IsFalse(FireRules.Fights(30f, 90f));
            Assert.IsTrue(FireRules.Films(20f, 60f));
            for (int m = 0; m <= 100; m += 5) for (int k = 0; k <= 100; k += 5) Assert.IsFalse(FireRules.Fights(m, k) && FireRules.Films(m, k));
        }

        [Test]
        public void AnExtinguisherIsFullAgainTheNextMorning()
        {
            var e = new SpentExtinguisher { day = 8 };
            Assert.IsTrue(FireRules.IsSpent(e, 8, 23));
            Assert.IsTrue(FireRules.IsSpent(e, 9, 3));
            Assert.IsFalse(FireRules.IsSpent(e, 9, 6));
            Assert.IsFalse(FireRules.IsSpent(e, 10, 1));
        }

        [Test]
        public void OnlyContentsBurn()
        {
            foreach (int id in new[] { RoomRules.WallId, RoomRules.CornerId, RoomRules.TeeId, RoomRules.DoorId, RoomRules.BathWallId, RoomRules.ClockId, RoomRules.BayId, RoomRules.ToolChestId })
                Assert.AreEqual(0f, FireRules.FuelOf(id, "Office Furniture"), id.ToString());
            Assert.AreEqual(0f, FireRules.FuelOf(52, "Racking"));
            Assert.Greater(FireRules.FuelOf(RoomRules.TableId, "Office Furniture"), 0f);
            Assert.Greater(FireRules.FuelOf(1, "Inventory"), 0f);
            Assert.IsTrue(FireRules.IsChemical(RoomRules.GreaseId));
        }

        [Test]
        public void TheTwoCallsTakeTurns_ThreeOrFourRounds()
        {
            var t = new Intercom.Turns(3); var said = new List<int>();
            while (!t.Done) said.Add(t.Next());
            CollectionAssert.AreEqual(new[] { 0, 1, 0, 1, 0, 1 }, said);
            Assert.AreEqual(3, FireRules.CallRounds(0.1f)); Assert.AreEqual(4, FireRules.CallRounds(0.9f));
        }

        // The odds, measured: a decent crew about once a month, a careless and miserable one about every ten days.
        static float DaysPerFire(float care, bool overdue, int broken, int rats)
        {
            var rng = new System.Random(7); int day = 0, last = -99, fires = 0; const int Days = 60000;
            for (day = 1; day <= Days; day++)
            {
                float p = 8 * FireRules.PerCigarette * care + 24f * (2f * FireRules.UnitHour(overdue, false) + FireRules.ShopHour(broken) + FireRules.RatHour(rats));
                if (FireRules.MayStart(day, last, false) && rng.NextDouble() < p) { fires++; last = day; }
            }
            return Days / (float)fires;
        }

        [Test]
        public void Odds()
        {
            float decent = DaysPerFire(FireRules.Carelessness(60f, 60f, 40f), false, 0, 0), bad = DaysPerFire(FireRules.Carelessness(30f, 25f, 80f), true, 2, 6);
            TestContext.WriteLine($"decent {decent:0.0} days, bad {bad:0.0} days");
            Assert.That(decent, Is.InRange(25f, 45f));
            Assert.That(bad, Is.InRange(8f, 16f));
        }
    }
}
