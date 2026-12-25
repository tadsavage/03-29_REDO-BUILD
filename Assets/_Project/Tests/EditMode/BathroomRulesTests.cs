using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GameCore.Tests
{
    /// <summary>Bathrooms (2026-12-24): prices, the pieces of each size, and the puddle.</summary>
    public class BathroomRulesTests
    {
        static readonly RoomType[] Baths = { RoomType.DingyBathroom, RoomType.ModernBathroom, RoomType.ExecutiveBathroom };

        [TestCase(RoomType.DingyBathroom, 8000)]
        [TestCase(RoomType.ModernBathroom, 32000)]
        [TestCase(RoomType.ExecutiveBathroom, 128000)]
        public void EachTier_CostsFourTimesTheLast(RoomType t, int price) => Assert.AreEqual(price, RoomRules.StartingPrice(t));

        [Test]
        public void SavedNumbers_DoNotMove()
        {
            Assert.AreEqual(3, (int)RoomType.DingyBathroom);
            Assert.AreEqual(5, (int)RoomType.ExecutiveBathroom);
            Assert.AreEqual(BathroomTier.Executive, RoomRules.TierOf(RoomType.ExecutiveBathroom));
            Assert.IsNull(RoomRules.TierOf(RoomType.BreakRoom));
        }

        [Test]
        public void Bigger_MeansMoreStalls_EightAtMost()
        {
            int Stalls(int w, int h) => RoomRules.Comes(RoomType.DingyBathroom, w, h).Count(id => id == RoomRules.StallId);
            Assert.AreEqual(2, Stalls(5, 5));
            Assert.AreEqual(3, Stalls(7, 5));
            Assert.AreEqual(8, Stalls(30, 30));
        }

        [Test]
        public void EveryPieceTurnsBackIntoItsItem()
        {
            foreach (var t in Baths)
            {
                Assert.AreEqual(t, RoomRules.TypeOfItem(RoomRules.ItemOf(t)));
                Assert.IsTrue(RoomRules.IsStructure(RoomRules.DoorFor(t)) && RoomRules.IsDoor(RoomRules.DoorFor(t)));
                Assert.IsTrue(RoomRules.IsStructure(RoomRules.StructureFor(t, RoomRules.TeeId)));
                Assert.AreNotEqual(RoomRules.WallId, RoomRules.StructureFor(t, RoomRules.WallId));
                Assert.AreEqual(0, RoomRules.MoraleBonus(t, 20, 20));
            }
            Assert.AreEqual(RoomRules.WallId, RoomRules.StructureFor(RoomType.BuyerOffice, RoomRules.WallId));
        }

        // Whatever size and wherever the door: there has to be a way to put everything in.
        [Test]
        public void EverySize_HasRoomForWhatItComesWith()
        {
            foreach (var t in Baths)
            {
                var (sw, sh) = RoomRules.SmallestSize(t);
                foreach (var (w, h) in new[] { (sw, sh), (sw + 1, sh), (sw + 2, sh), (sw + 5, sh), (sw + 3, sh + 3), (sw + 12, sh) })
                {
                    var room = new RectInt(0, 0, w, h);
                    foreach (var door in new[] { new Vector2Int(1, 0), new Vector2Int(w / 2, 0), new Vector2Int(0, h / 2) })
                        Assert.IsTrue(Fill(room, door, t, RoomRules.Comes(t, w, h), new List<(int, Vector2Int, int)>()), $"{t} {w}x{h}, door {door}");
                }
            }
        }

        static bool Fill(RectInt room, Vector2Int door, RoomType t, int[] comes, List<(int, Vector2Int, int)> put)
        {
            foreach (int id in comes)
            {
                bool done = false;
                foreach (var c in room.allPositionsWithin)
                {
                    if (RoomRules.IsWall(room, c)) continue;
                    int turns = RoomRules.IsWallPiece(id) ? RoomRules.WallTurns(room, door, id, c, 0) : 0;
                    if (turns < 0) continue;
                    put.Add((id, c, turns));
                    if (RoomRules.LayoutAllowed(room, door, put, t)) { done = true; break; }
                    put.RemoveAt(put.Count - 1);
                }
                if (!done) return false;
            }
            return true;
        }

        [Test]
        public void AStall_NeedsAWallBehind_AndAWayToItsFront()
        {
            var room = new RectInt(0, 0, 5, 5); var door = new Vector2Int(2, 0);
            Assert.IsTrue(RoomRules.LayoutAllowed(room, door, new[] { (RoomRules.StallId, new Vector2Int(1, 3), 2) }, RoomType.DingyBathroom));
            Assert.IsFalse(RoomRules.LayoutAllowed(room, door, new[] { (RoomRules.StallId, new Vector2Int(2, 2), 2) }, RoomType.DingyBathroom));
            Assert.IsFalse(RoomRules.LayoutAllowed(room, door, new[] { (RoomRules.StallId, new Vector2Int(1, 3), 2), (RoomRules.SinkId, new Vector2Int(1, 2), 1) },
                RoomType.DingyBathroom), "the sink stands in front of the stall");
        }

        [Test]
        public void Windows_NeverInABathroomWall()
        {
            var office = new RectInt(0, 0, 5, 5); var bath = new RectInt(4, 0, 5, 5);
            var want = RoomRules.WindowSquares(new[] { office }, _ => true, new[] { bath });
            Assert.IsTrue(want.Contains(new Vector2Int(0, 2)));
            Assert.IsFalse(want.Any(c => RoomRules.IsWall(bath, c)));
        }

        // ── the puddle ──────────────────────────────────────────────────────────────────────────────────────

        static Mess Leak(int seed) => new Mess { seed = seed, leaking = true, cells = new List<Vector2Int> { Vector2Int.zero } };

        [Test]
        public void Spread_GoesThroughTheDoor_NeverThroughAWall_AndStops()
        {
            // A 3x3 room with one way out at (1, 2).
            bool Open(Vector2Int c) => (Mathf.Abs(c.x) <= 1 && Mathf.Abs(c.y) <= 1) || c == new Vector2Int(1, 2) || c.y > 2;
            for (int seed = 0; seed < 20; seed++)
            {
                var m = Leak(seed);
                while (BathroomRules.Spread(m, Open) is { } next) { Assert.IsTrue(Open(next)); m.cells.Add(next); }
                Assert.AreEqual(BathroomRules.MaxCells, m.cells.Count);
                Assert.AreEqual(m.cells.Count, m.cells.Distinct().Count());
                Assert.IsTrue(m.cells.Contains(new Vector2Int(1, 2)), "it runs out of the door");
            }
        }

        [Test]
        public void Spread_ShutIn_StaysIn()
        {
            var m = Leak(3);
            Assert.IsNull(BathroomRules.Spread(m, _ => false));
        }

        [Test]
        public void Outline_CoversItsSquares_AndFacesUp()
        {
            var cells = new List<Vector2Int> { new(4, 4), new(5, 4), new(5, 5) };
            var v = new List<Vector2>(); var t = new List<int>();
            BathroomRules.Outline(cells, new[] { 1f, 1f, 1f }, 7, v, t);
            Assert.Greater(t.Count, 0);
            float area = 0f;
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector2 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                float twice = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                Assert.LessOrEqual(twice, 1e-5f, "clockwise seen from above");
                area -= twice / 2f;
            }
            Assert.That(area, Is.InRange(2.5f, 5.5f));
            foreach (var p in v) Assert.IsTrue(cells.Any(c => (p - (Vector2)c).magnitude < 1.05f));
        }

        [Test]
        public void SteppingInIt_IsCappedPerDay()
        {
            float had = 0f;
            for (int i = 0; i < 20; i++) had += -(BathroomRules.StepFun + BathroomRules.StepAppreciated) * BathroomRules.StepShare(had);
            Assert.AreEqual(BathroomRules.StepCap, had, 0.01f);
        }

        [Test]
        public void NoBathroom_ThreeDaysWarning()
        {
            Assert.AreEqual(3, BathroomRules.DaysLeft(5, 5));
            Assert.AreEqual(1, BathroomRules.DaysLeft(5, 7));
            Assert.AreEqual(0, BathroomRules.DaysLeft(5, 8));
        }

        [Test]
        public void NobodyHired_NobodyAsks()
        {
            var s = new SanitationState { warnedDay = 1 };   // an older save that already warned an empty building
            for (int i = 0; i < 500; i++) BathroomRules.Holding(s, true, false, false, 1, 4);
            Assert.AreEqual(0, s.warnedDay);
        }

        [Test]
        public void CrewAsks_AfterAnHourOnSite()
        {
            var s = new SanitationState();
            for (int i = 0; i < 300; i++) BathroomRules.Holding(s, true, true, false, 1, 1);   // hired, still at home
            Assert.AreEqual(0, s.warnedDay);
            for (int i = 0; i < 59; i++) BathroomRules.Holding(s, true, true, true, 1, 2);
            Assert.AreEqual(0, s.warnedDay);
            BathroomRules.Holding(s, true, true, true, 1, 2);
            Assert.AreEqual(2, s.warnedDay);
            BathroomRules.Holding(s, true, true, false, 1, 3);   // gone home: the days keep running
            Assert.AreEqual(2, s.warnedDay);
            BathroomRules.Holding(s, false, true, true, 1, 3);
            Assert.AreEqual(0, s.warnedDay);
        }

        [Test]
        public void Morale_NoneIsWorseThanDingy_IsWorseThanModern_IsWorseThanExecutive()
        {
            float Sum((float a, float b) x) => x.a + x.b;
            Assert.Less(Sum(BathroomRules.Bush), Sum(BathroomRules.Feel(BathroomTier.Dingy)));
            Assert.Less(Sum(BathroomRules.Feel(BathroomTier.Dingy)), Sum(BathroomRules.Feel(BathroomTier.Modern)));
            Assert.Less(Sum(BathroomRules.Feel(BathroomTier.Modern)), Sum(BathroomRules.Feel(BathroomTier.Executive)));
        }
    }
}
