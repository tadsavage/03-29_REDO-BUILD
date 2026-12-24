using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GameCore.Tests
{
    /// <summary>Vending machines (2026-12-24): junk earns, good food pleases.</summary>
    public class VendingRulesTests
    {
        private static int[] All(params int[] p) { var w = new int[VendingRules.Slots]; for (int i = 0; i < w.Length; i++) w[i] = p[i % p.Length]; return w; }

        private static VendingMachineState Full(int[] want)
        {
            var m = VendingRules.Starter();
            for (int i = 0; i < want.Length; i++) { m.slots[i].product = want[i]; m.slots[i].count = VendingRules.PerSlot; }
            return m;
        }

        [Test]
        public void Products_IdsMatchPlaces_AndJunkEarnsMost()
        {
            for (int i = 0; i < VendingRules.Products.Length; i++) Assert.AreEqual(i, VendingRules.Products[i].Id);
            foreach (var p in VendingRules.Products)
            {
                if (p.Class == VendingClass.Junk) Assert.AreEqual(5, p.Profit, p.Name);
                if (p.Class == VendingClass.Middle) Assert.That(p.Profit, Is.InRange(3, 4), p.Name);
                if (p.Class == VendingClass.Good) Assert.AreEqual(1, p.Profit, p.Name);
            }
        }

        [Test]
        public void Enjoy_FavouriteHelps_SameAgainGetsOld()
        {
            var junk = VendingRules.Find(0); var good = VendingRules.Find(8);
            Assert.Less(VendingRules.Enjoy(junk, false, 0), 0f);
            Assert.Greater(VendingRules.Enjoy(junk, true, 0), 0f);
            Assert.Greater(VendingRules.Enjoy(good, false, 0), VendingRules.Enjoy(good, false, 2));
            Assert.AreEqual(VendingRules.Enjoy(good, false, 3), VendingRules.Enjoy(good, false, 30));
        }

        [Test]
        public void Capped_NeverPassesFourADay()
        {
            var t = new VendingTaste();
            float sum = 0f;
            for (int i = 0; i < 5; i++) sum += VendingRules.Capped(t, 3f);
            Assert.AreEqual(4f, sum, 0.001f);
            VendingRules.NewDay(t, 2);
            Assert.AreEqual(-3f, VendingRules.Capped(t, -3f), 0.001f);
        }

        [Test]
        public void PickSlot_SkipsEmptySlots()
        {
            var m = Full(All(0));
            foreach (var s in m.slots) s.count = 0;
            var t = new VendingTaste();
            Assert.AreEqual(-1, VendingRules.PickSlot(m, t, 0, 0.5f));
            m.slots[3].count = 1;
            for (float r = 0f; r <= 1f; r += 0.1f) Assert.AreEqual(3, VendingRules.PickSlot(m, t, 0, r));
        }

        [Test]
        public void Order_PaysOnlyForWhatIsMissing_AndSwapsOldStock()
        {
            var m = Full(All(0));
            m.slots[0].count = 2;                 // 10 missing at $1
            var want = All(0); want[1] = 8;       // 12 sandwiches at $6, the 12 bars go out
            Assert.AreEqual(10 + 72, VendingRules.StockCost(m, want));
            VendingRules.PlaceOrder(m, want, 100);
            Assert.AreEqual(82, m.paid);
            m.slots[0].count = 0;                 // two more sold while waiting
            for (int i = 0; i < VendingRules.Slots; i++) VendingRules.Fill(m, i);
            Assert.AreEqual(10, m.slots[0].count);
            Assert.AreEqual(8, m.slots[1].product);
            Assert.AreEqual(12, m.slots[1].count);
            for (int i = 0; i < VendingRules.Slots; i++) VendingRules.Fill(m, i);   // a second time brings nothing more
            Assert.AreEqual(10, m.slots[0].count);
            VendingRules.CloseOrder(m);
            Assert.IsFalse(m.ordered);
        }

        [Test]
        public void Clean_FixesBadSaves()
        {
            Assert.IsFalse(VendingRules.Clean(null));
            Assert.IsFalse(VendingRules.Clean(new VendingMachineState()));
            var m = VendingRules.Starter();
            m.slots[0].product = 99; m.slots[1].count = 500; m.ordered = true;
            Assert.IsTrue(VendingRules.Clean(m));
            Assert.AreEqual(0, m.slots[0].count);
            Assert.AreEqual(VendingRules.PerSlot, m.slots[1].count);
            Assert.IsFalse(m.ordered);
        }

        [Test]
        public void Favourites_AreSpreadOut()
        {
            var seen = new HashSet<int>();
            for (int i = 0; i < 200; i++) seen.Add(VendingRules.Favourite("emp-" + i));
            Assert.AreEqual(VendingRules.Products.Length, seen.Count);
        }

        /// <summary>20 people, three breaks a day, a machine that never runs dry.</summary>
        private static (float perDay, float fun) Simulate(int[] want)
        {
            var rnd = new Random(7);
            var m = Full(want);
            var tastes = new VendingTaste[20]; var feel = new FeelingState[20];
            for (int i = 0; i < 20; i++) { tastes[i] = new VendingTaste { guid = "p" + i }; feel[i] = new FeelingState { ready = true, fun = 35f, appreciated = 30f, safe = 50f, schedule = 50f }; }
            int profit = 0; const int days = 14;
            for (int d = 1; d <= days; d++)
            {
                for (int b = 0; b < 3; b++)
                    for (int i = 0; i < 20; i++)
                    {
                        var t = tastes[i]; int fav = VendingRules.Favourite(t.guid);
                        VendingRules.NewDay(t, d);
                        if (rnd.NextDouble() > VendingRules.BuyChance(m, t, fav)) continue;
                        int s = VendingRules.PickSlot(m, t, fav, (float)rnd.NextDouble());
                        var p = VendingRules.Find(m.slots[s].product);
                        float v = VendingRules.Capped(t, VendingRules.Enjoy(p, p.Id == fav, VendingRules.RepeatsOf(t, p.Id)));
                        VendingRules.Bought(t, p.Id);
                        MoraleRules.Add(feel[i], Feeling.Fun, v);
                        MoraleRules.Add(feel[i], Feeling.Appreciated, v * VendingRules.AppreciatedShare);
                        profit += p.Profit;
                    }
                foreach (var f in feel) MoraleRules.EndOfDay(f, new FeelingDay { worked = true, scheduled = true, breakRoom = true, shiftsPerWeek = 5, weeklyHours = 40 });
            }
            float fun = 0f; foreach (var f in feel) fun += f.fun / 20f;
            return (profit / (float)days, fun);
        }

        [Test]
        public void TwoWeeks_JunkEarns_GoodPleases()
        {
            var junk = Simulate(All(0, 1, 2, 3)); var good = Simulate(All(8, 9, 10, 11));
            System.Console.WriteLine($"junk ${junk.perDay:0}/day fun {junk.fun:0.0}; good ${good.perDay:0}/day fun {good.fun:0.0}");
            Assert.That(junk.perDay, Is.InRange(150f, 260f));
            Assert.That(good.perDay, Is.InRange(25f, 70f));
            Assert.Less(junk.fun, 32f);
            Assert.Greater(good.fun, 42f);
        }
    }
}
