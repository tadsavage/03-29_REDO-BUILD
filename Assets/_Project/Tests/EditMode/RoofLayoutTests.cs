using NUnit.Framework;
using GameCore.Building.Roof;

namespace GameCore.Tests
{
    public class RoofLayoutTests
    {
        // Rows are written top-to-bottom (highest y first). '#' wall, '.' foundation, 'g' no foundation.
        // Every '#' and '.' cell has foundation.
        private static (bool[,] walls, bool[,] found) Grid(params string[] rows)
        {
            int h = rows.Length, w = rows[0].Length;
            var walls = new bool[w, h];
            var found = new bool[w, h];
            for (int r = 0; r < h; r++)
            {
                int y = h - 1 - r;
                for (int x = 0; x < w; x++)
                {
                    char c = rows[r][x];
                    walls[x, y] = c == '#';
                    found[x, y] = c != 'g';
                }
            }
            return (walls, found);
        }

        private static int Count(bool[,] a)
        {
            int n = 0;
            foreach (bool b in a) if (b) n++;
            return n;
        }

        [Test]
        public void ClosedRectangle_FillsInterior()
        {
            var (w, f) = Grid(
                "........",
                ".######.",
                ".#....#.",
                ".#....#.",
                ".#....#.",
                ".######.",
                "........");
            var roof = RoofLayout.Compute(w, f);
            Assert.AreEqual(12, Count(roof));
            for (int x = 2; x <= 5; x++)
                for (int y = 2; y <= 4; y++)
                    Assert.IsTrue(roof[x, y], $"({x},{y})");
            Assert.IsFalse(roof[1, 1]);
            Assert.IsFalse(roof[0, 0]);
        }

        [Test]
        public void ClosedLBuilding_NotchNotRoofed()
        {
            var (w, f) = Grid(
                "..........",
                ".####.....",
                ".#..#.....",
                ".#..#####.",
                ".#......#.",
                ".########.",
                "..........");
            var roof = RoofLayout.Compute(w, f);
            Assert.IsTrue(roof[2, 4]);
            Assert.IsTrue(roof[6, 2]);
            Assert.IsFalse(roof[6, 4], "notch outside the L must stay open");
            Assert.IsFalse(roof[7, 5]);
        }

        // Base column x=0 (y=0..6), bottom arm y=0 x=0..10, top arm y=6 x=0..20.
        private static (bool[,], bool[,]) U(bool longArmOnTop)
        {
            var walls = new bool[24, 8];
            var found = new bool[24, 8];
            for (int x = 0; x < 24; x++) for (int y = 0; y < 8; y++) found[x, y] = true;
            for (int y = 0; y <= 6; y++) walls[0, y] = true;
            int top = longArmOnTop ? 20 : 10, bottom = longArmOnTop ? 10 : 20;
            for (int x = 0; x <= bottom; x++) walls[x, 0] = true;
            for (int x = 0; x <= top; x++) walls[x, 6] = true;
            return (walls, found);
        }

        [Test]
        public void UArms10And20_StaircaseMiddleRow15()
        {
            var (w, f) = U(true);
            var roof = RoofLayout.Compute(w, f);
            Assert.IsTrue(roof[15, 3]);
            Assert.IsFalse(roof[16, 3]);
            Assert.IsTrue(roof[1, 3]);
            Assert.IsTrue(roof[18, 5]);   // closing line at y=5 is x=18.3
            Assert.IsFalse(roof[19, 5]);
            Assert.IsFalse(roof[12, 1]);
        }

        [Test]
        public void UMirrored_SameShape()
        {
            var (w, f) = U(false);
            var roof = RoofLayout.Compute(w, f);
            Assert.IsTrue(roof[15, 3]);
            Assert.IsFalse(roof[16, 3]);
        }

        [Test]
        public void LOnly_NoRoof()
        {
            var (w, f) = Grid(
                "........",
                ".#......",
                ".#......",
                ".#......",
                ".######.",
                "........");
            Assert.AreEqual(0, Count(RoofLayout.Compute(w, f)));
        }

        [Test]
        public void StraightLine_NoRoof()
        {
            var (w, f) = Grid(
                "........",
                ".######.",
                "........");
            Assert.AreEqual(0, Count(RoofLayout.Compute(w, f)));
        }

        [Test]
        public void OneCellGap_Fills()
        {
            var (w, f) = Grid(
                ".....",
                ".#.#.",
                ".#.#.",
                ".#.#.",
                ".###.",
                ".....");
            var roof = RoofLayout.Compute(w, f);
            for (int y = 2; y <= 4; y++) Assert.IsTrue(roof[2, y], $"(2,{y})");
        }

        [Test]
        public void ClosingLineCrossesWall_NoRoof()
        {
            // U opening upward; a separate wall stub sits right where the closing line would run.
            var (w, f) = Grid(
                "...........",
                "...#.#.#...",
                "...#.....#.",
                "...#.....#.",
                "...#######.",
                "...........");
            var roof = RoofLayout.Compute(w, f);
            Assert.IsFalse(roof[6, 2]);
        }

        [Test]
        public void NoFoundation_NoRoof()
        {
            var (w, f) = Grid(
                "......",
                ".####.",
                ".#gg#.",
                ".####.",
                "......");
            Assert.AreEqual(0, Count(RoofLayout.Compute(w, f)));
        }

        [Test]
        public void MultiCellDoorInWall_StillCloses()
        {
            // The bottom side is a 5-cell door footprint; the caller marks every footprint cell as wall.
            var (w, f) = Grid(
                ".........",
                ".#######.",
                ".#.....#.",
                ".#######.",
                ".........");
            var roof = RoofLayout.Compute(w, f);
            Assert.AreEqual(5, Count(roof));
        }
    }
}
