using System.Collections.Generic;
using GameCore.Hud;
using NUnit.Framework;

namespace GameCore.Tests
{
    /// <summary>Where the left side dock puts its open widgets (2026-12-22).</summary>
    public class SideDockLayoutTests
    {
        static SideDockLayout.Item I(float pref, float min, float desired = -1f) => new SideDockLayout.Item { Pref = pref, Min = min, Desired = desired };

        static void AssertNoOverlap(List<SideDockLayout.Item> items, float available, float gap)
        {
            float y = 0f;
            foreach (var i in items)
            {
                Assert.GreaterOrEqual(i.Y, y - 0.01f);
                y = i.Y + i.H + gap;
            }
            Assert.LessOrEqual(y - gap, available + 0.01f);
        }

        [Test]
        public void Packs_FromTheTop()
        {
            var a = new List<SideDockLayout.Item> { I(100, 80), I(200, 120) };
            SideDockLayout.Solve(900, 8, a);
            Assert.AreEqual(0f, a[0].Y); Assert.AreEqual(108f, a[1].Y); Assert.AreEqual(200f, a[1].H);
        }

        [Test]
        public void ParkedWidget_KeepsItsHeight_AndPushesTheNext()
        {
            var a = new List<SideDockLayout.Item> { I(100, 80), I(200, 120, 300), I(100, 80) };
            SideDockLayout.Solve(900, 8, a);
            Assert.AreEqual(300f, a[1].Y); Assert.AreEqual(508f, a[2].Y);
        }

        [Test]
        public void ParkedTooLow_IsPushedBackUp()
        {
            var a = new List<SideDockLayout.Item> { I(100, 80), I(200, 120, 850), I(100, 80) };
            SideDockLayout.Solve(900, 8, a);
            AssertNoOverlap(a, 900, 8);
        }

        [Test]
        public void TooTall_ShrinksTowardsTheMinimum()
        {
            var a = new List<SideDockLayout.Item> { I(300, 100), I(300, 100), I(300, 300) };
            SideDockLayout.Solve(716, 8, a);
            Assert.AreEqual(200f, a[0].H, 0.01f); Assert.AreEqual(300f, a[2].H, 0.01f);
            AssertNoOverlap(a, 716, 8);
        }

        [Test]
        public void Fits_UsesTheMinimums()
        {
            var a = new List<SideDockLayout.Item> { I(300, 100), I(300, 100) };
            Assert.IsTrue(SideDockLayout.Fits(208, 8, a));
            Assert.IsFalse(SideDockLayout.Fits(200, 8, a));
        }

        [Test]
        public void IndexFor_CountsTheMiddlesAbove()
        {
            var a = new List<SideDockLayout.Item> { new SideDockLayout.Item { Y = 0, H = 100 }, new SideDockLayout.Item { Y = 108, H = 100 } };
            Assert.AreEqual(0, SideDockLayout.IndexFor(40, a));
            Assert.AreEqual(1, SideDockLayout.IndexFor(60, a));
            Assert.AreEqual(2, SideDockLayout.IndexFor(200, a));
        }
    }
}
