using System.Collections.Generic;
using GameCore.Building.Roof;
using NUnit.Framework;
using UnityEngine;

namespace GameCore.Tests
{
    public class RoofDecorLayoutTests
    {
        const float Cell = 1.325f;

        static bool[,] Roof(int width, int height)
        {
            var roof = new bool[width, height];
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++) roof[x, y] = true;
            return roof;
        }

        [Test]
        public void ClustersAvoidRoofEdgesHolesAndCoolingFootprints()
        {
            var roof = Roof(60, 45);
            roof[25, 20] = false;
            var blocked = new List<RectInt> { new RectInt(15, 15, 8, 7) };
            var props = new[] { new RoofDecorLayout.Prop { size = new Vector2(3.2f, 0.7f), duct = true } };
            var clusters = RoofDecorLayout.Create(roof, blocked, props, Cell, 72831);
            Assert.Greater(clusters.Count, 3);
            var earlier = new List<RoofDecorLayout.Cluster>();
            foreach (var cluster in clusters)
            {
                Assert.IsTrue(RoofDecorLayout.Fits(roof, cluster.cells, blocked, earlier, Cell));
                Assert.That(cluster.count, Is.InRange(2, 4));
                earlier.Add(cluster);
            }
        }

        [Test]
        public void ClustersUseAlignedPositionsInsideTheirFootprint()
        {
            var props = new[] { new RoofDecorLayout.Prop { size = new Vector2(3.2f, 0.7f), duct = true } };
            var clusters = RoofDecorLayout.Create(Roof(60, 45), null, props, Cell, 42);
            Assert.Greater(clusters.Count, 0);
            foreach (var c in clusters)
                for (int i = 0; i < c.count; i++)
                {
                    var p = RoofDecorLayout.ItemOffset(c, i, Cell);
                    Assert.That(p.x - c.itemSize.x / 2f, Is.GreaterThanOrEqualTo(c.cells.xMin * Cell - 0.001f));
                    Assert.That(p.x + c.itemSize.x / 2f, Is.LessThanOrEqualTo(c.cells.xMax * Cell + 0.001f));
                    Assert.That(p.y - c.itemSize.y / 2f, Is.GreaterThanOrEqualTo(c.cells.yMin * Cell - 0.001f));
                    Assert.That(p.y + c.itemSize.y / 2f, Is.LessThanOrEqualTo(c.cells.yMax * Cell + 0.001f));
                    if (i == 0) continue;
                    var previous = RoofDecorLayout.ItemOffset(c, i - 1, Cell);
                    Assert.That(c.alongX ? p.y - previous.y : p.x - previous.x, Is.EqualTo(0f).Within(0.001f));
                }
        }

        [Test]
        public void RebuildWithSameInputsKeepsTheSameArrangement()
        {
            var props = new[]
            {
                new RoofDecorLayout.Prop { size = new Vector2(3f, 1f), duct = true },
                new RoofDecorLayout.Prop { size = new Vector2(1f, 1f) }
            };
            var a = RoofDecorLayout.Create(Roof(35, 40), null, props, Cell, 17);
            var b = RoofDecorLayout.Create(Roof(35, 40), null, props, Cell, 17);
            Assert.Greater(a.Count, 0);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].cells, b[i].cells);
                Assert.AreEqual(a[i].prop, b[i].prop);
                Assert.AreEqual(a[i].count, b[i].count);
                Assert.AreEqual(a[i].rotated, b[i].rotated);
            }
        }

        [Test]
        public void ClearanceIsMeasuredBetweenClusterEdges()
        {
            var roof = Roof(40, 40);
            var existing = new List<RoofDecorLayout.Cluster> { new RoofDecorLayout.Cluster { cells = new RectInt(5, 5, 3, 3) } };
            Assert.IsFalse(RoofDecorLayout.Fits(roof, new RectInt(13, 5, 2, 2), null, existing, Cell));
            Assert.IsTrue(RoofDecorLayout.Fits(roof, new RectInt(14, 5, 2, 2), null, existing, Cell));
        }

        [Test]
        public void ANewCoolingUnitDisplacesDecorFromItsFootprint()
        {
            var roof = Roof(40, 40);
            var props = new[] { new RoofDecorLayout.Prop { size = new Vector2(3f, 1f), duct = true } };
            var before = RoofDecorLayout.Create(roof, null, props, Cell, 17);
            Assert.Greater(before.Count, 0);
            var unit = before[0].cells;
            var after = RoofDecorLayout.Create(roof, new[] { unit }, props, Cell, 17);
            Assert.Greater(after.Count, 0);
            foreach (var cluster in after) Assert.IsFalse(cluster.cells.Overlaps(unit));
        }
    }
}
