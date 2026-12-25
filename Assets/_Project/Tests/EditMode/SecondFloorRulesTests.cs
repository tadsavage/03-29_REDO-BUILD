using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GameCore.Tests
{
    /// <summary>The second floor (2026-12-24): which squares a stair takes, where railings go, and when a room upstairs can be reached.</summary>
    public class SecondFloorRulesTests
    {
        const int Industrial = SecondFloorRules.IndustrialId, Spiral = SecondFloorRules.SpiralId;
        static readonly Vector2Int[] None = new Vector2Int[0];
        static readonly RectInt Room = new RectInt(5, 5, 5, 5);
        static readonly Vector2Int Door = new Vector2Int(7, 5);   // leads out to (7,4)

        static HashSet<Vector2Int> Block(int x, int y, int w, int h)
        {
            var s = new HashSet<Vector2Int>();
            for (int i = 0; i < w; i++) for (int j = 0; j < h; j++) s.Add(new Vector2Int(x + i, y + j));
            return s;
        }

        [Test]
        public void Columns_StandOnEveryCorner_AndNoFurtherApartThanEightMetres()
        {
            var deck = Block(3, 4, 20, 14);
            var at = DeckColumnRules.Place(deck, _ => true);
            foreach (var corner in new[] { new Vector2Int(3, 4), new Vector2Int(22, 4), new Vector2Int(3, 17), new Vector2Int(22, 17) }) Assert.IsTrue(at.ContainsKey(corner));
            Assert.AreEqual(new Vector2Int(-1, -1), at[new Vector2Int(3, 4)]);
            Assert.AreEqual(5 * 4, at.Count);   // 19 squares = 4 steps, 13 squares = 3 steps
            foreach (var c in at.Keys)
                foreach (var way in new[] { Vector2Int.right, Vector2Int.up })
                    if (deck.Contains(c + way * DeckColumnRules.Spacing)) Assert.IsTrue(Enumerable.Range(1, DeckColumnRules.Spacing).Any(i => at.ContainsKey(c + way * i)), $"gap after {c}");
        }

        [Test]
        public void Columns_StepAside_AndNeverStandOnATakenSquare()
        {
            var deck = Block(0, 0, 13, 13);
            var taken = Block(5, 5, 3, 2); taken.Add(new Vector2Int(6, 0)); taken.Add(Vector2Int.zero);
            var at = DeckColumnRules.Place(deck, c => !taken.Contains(c));
            Assert.IsFalse(at.Keys.Any(taken.Contains));
            Assert.IsTrue(at.Keys.All(deck.Contains));
            Assert.AreEqual(9, at.Count);
            Assert.AreEqual(3, at.Keys.Count(c => c.y == 0));   // the edge ones stayed on the edge
        }

        [Test]
        public void Columns_OneSquareAndLShape()
        {
            Assert.AreEqual(1, DeckColumnRules.Place(Block(0, 0, 1, 1), _ => true).Count);
            Assert.AreEqual(0, DeckColumnRules.Place(new HashSet<Vector2Int>(), _ => true).Count);
            var l = Block(0, 0, 12, 5); l.UnionWith(Block(0, 5, 5, 7));
            var at = DeckColumnRules.Place(l, _ => true);
            foreach (var corner in new[] { Vector2Int.zero, new Vector2Int(11, 0), new Vector2Int(11, 4), new Vector2Int(4, 11), new Vector2Int(0, 11) }) Assert.IsTrue(at.ContainsKey(corner));
        }

        [Test]
        public void Industrial_TakesEighteenSquares() =>
            Assert.AreEqual(18, SecondFloorRules.StairSquares(Industrial, Vector2Int.zero, 0).Distinct().Count());

        [Test]
        public void Industrial_IsLeftToTheLeft_AndTurnsClockwise()
        {
            CollectionAssert.AreEquivalent(new[] { new Vector2Int(-3, 5), new Vector2Int(-3, 6) }, SecondFloorRules.StairExits(Industrial, Vector2Int.zero, 0));
            CollectionAssert.AreEquivalent(new[] { new Vector2Int(5, 3), new Vector2Int(6, 3) }, SecondFloorRules.StairExits(Industrial, Vector2Int.zero, 1));
        }

        [Test]
        public void Spiral_IsThreeByThree() =>
            Assert.AreEqual(9, SecondFloorRules.StairSquares(Spiral, Vector2Int.zero, 2).Distinct().Count());

        [TestCase(Industrial)]
        [TestCase(Spiral)]
        public void ExitsAndFoot_AreOutsideTheStair(int id)
        {
            var root = new Vector2Int(9, 9);
            for (int t = 0; t < 4; t++)
            {
                var own = SecondFloorRules.StairSquares(id, root, t);
                Assert.IsEmpty(own.Intersect(SecondFloorRules.StairExits(id, root, t)));
                Assert.IsEmpty(own.Intersect(SecondFloorRules.StairFoot(id, root, t)));
            }
        }

        [Test]
        public void Railings_RunRoundTheEdge() =>
            Assert.AreEqual(10, SecondFloorRules.Railings(Block(0, 0, 3, 2), new HashSet<Vector2Int>(), new HashSet<Vector2Int>()).Count);

        [Test]
        public void Railings_OpenAtTheStair()
        {
            var rails = SecondFloorRules.Railings(Block(0, 0, 3, 2), new HashSet<Vector2Int> { new Vector2Int(2, 0) }, new HashSet<Vector2Int> { new Vector2Int(3, 0) });
            Assert.AreEqual(9, rails.Count);
            Assert.IsFalse(rails.Contains((new Vector2Int(2, 0), Vector2Int.right)));
        }

        static int Quarters(Vector2Int c, HashSet<Vector2Int> deck, HashSet<Vector2Int> walled, HashSet<Vector2Int> beside = null, HashSet<Vector2Int> outdoors = null) =>
            SecondFloorRules.FloorQuarters(c, deck, walled, beside ?? new HashSet<Vector2Int>(), outdoors ?? new HashSet<Vector2Int>());

        [Test]
        public void OutsideWall_HasNoRailing_AndTheFloorEndsInTheMiddleOfIt()
        {
            // The far row of a 6 x 4 deck stands on the building's outside wall.
            var deck = Block(0, 0, 6, 4); var wall = Block(0, 3, 6, 1);
            var rails = SecondFloorRules.Railings(deck, new HashSet<Vector2Int>(), new HashSet<Vector2Int>(), wall, new HashSet<Vector2Int>());
            Assert.AreEqual(6 + 3 + 3, rails.Count);
            Assert.IsFalse(rails.Any(r => wall.Contains(r.cell)));
            Assert.AreEqual(SecondFloorRules.Quarter(0, 0) | SecondFloorRules.Quarter(1, 0), Quarters(new Vector2Int(2, 3), deck, wall));
            Assert.AreEqual(SecondFloorRules.WholeSquare, Quarters(new Vector2Int(2, 2), deck, wall));
        }

        [Test]
        public void OutsideCorners_KeepOnlyTheInsideQuarters()
        {
            var deck = Block(0, 0, 6, 4);
            var ring = new HashSet<Vector2Int>(deck.Where(c => c.x == 0 || c.x == 5 || c.y == 3));
            Assert.AreEqual(SecondFloorRules.Quarter(1, 0), Quarters(new Vector2Int(0, 3), deck, ring));
            // A corner that points into the building loses only the quarter outside.
            var l = Block(0, 0, 6, 3); l.UnionWith(Block(0, 3, 3, 3));
            Assert.AreEqual(SecondFloorRules.WholeSquare & ~SecondFloorRules.Quarter(1, 1), Quarters(new Vector2Int(2, 2), l, new HashSet<Vector2Int> { new Vector2Int(2, 2) }));
        }

        [Test]
        public void WallNextToTheDeck_GetsFloorUpToIt_DrawnOnce()
        {
            var deck = Block(0, 0, 3, 3); var none = new HashSet<Vector2Int>();
            var beside = Block(3, 0, 1, 4); beside.UnionWith(Block(0, 3, 4, 1));
            Assert.IsEmpty(SecondFloorRules.OpenSides(deck, none, beside).Where(o => o.side == Vector2Int.right || o.side == Vector2Int.up));
            int own = SecondFloorRules.WholeSquare;
            Assert.AreEqual(own | SecondFloorRules.Quarter(2, 0) | SecondFloorRules.Quarter(2, 1), Quarters(new Vector2Int(2, 1), deck, none, beside));
            Assert.AreEqual(own | SecondFloorRules.Quarter(2, 0) | SecondFloorRules.Quarter(2, 1) | SecondFloorRules.Quarter(0, 2) | SecondFloorRules.Quarter(1, 2) | SecondFloorRules.Quarter(2, 2),
                Quarters(new Vector2Int(2, 2), deck, none, beside));

            // The deck goes round the end of a wall at (1,1): no quarter of it twice.
            var round = Block(0, 0, 3, 3); round.Remove(new Vector2Int(1, 1));
            var end = new HashSet<Vector2Int> { new Vector2Int(1, 1) };
            int drawn = round.Sum(c => Enumerable.Range(0, 16).Count(b => (Quarters(c, round, none, end) & ~own & (1 << b)) != 0));
            Assert.AreEqual(4, drawn);
        }

        [Test]
        public void NobodyWalksThroughAWallOnTheDeck()
        {
            var deck = Block(0, 0, 12, 12); var rooms = new[] { (Room, Door) }; var stair = new[] { new Vector2Int(0, 0) };
            Assert.IsFalse(SecondFloorRules.AllServed(deck, stair, rooms, Block(0, 2, 12, 1)));
            Assert.IsTrue(SecondFloorRules.AllServed(deck, stair, rooms, Block(0, 2, 11, 1)));
        }

        [Test]
        public void Room_NeedsAStairOnTheDeck()
        {
            var deck = Block(0, 0, 12, 12);
            var rooms = new[] { (Room, Door) };
            Assert.IsFalse(SecondFloorRules.AllServed(deck, None, rooms));
            Assert.IsTrue(SecondFloorRules.AllServed(deck, new[] { new Vector2Int(0, 0) }, rooms));
            Assert.IsFalse(SecondFloorRules.AllServed(deck, new[] { new Vector2Int(40, 0) }, rooms));
        }

        [Test]
        public void Room_NeedsAllItsSquares()
        {
            var deck = Block(0, 0, 12, 12);
            deck.Remove(new Vector2Int(9, 9));
            Assert.IsFalse(SecondFloorRules.AllServed(deck, new[] { new Vector2Int(0, 0) }, new[] { (Room, Door) }));
        }

        [Test]
        public void WayIn_DoesNotCrossAnotherRoom()
        {
            var deck = Block(0, 0, 12, 12);
            var across = (new RectInt(0, 2, 12, 2), new Vector2Int(3, 2));   // from edge to edge
            Assert.IsFalse(SecondFloorRules.AllServed(deck, new[] { new Vector2Int(0, 0) }, new[] { (Room, Door), across }));
        }

        [Test]
        public void SellingAStair_IsFineWhileAnotherOneServes()
        {
            var deck = Block(0, 0, 12, 12);
            var rooms = new[] { (Room, Door) };
            Assert.IsTrue(SecondFloorRules.AllServed(deck, new[] { new Vector2Int(11, 0) }, rooms));
            Assert.IsFalse(SecondFloorRules.AllServed(deck, None, rooms));
            Assert.IsTrue(SecondFloorRules.AllServed(deck, None, new (RectInt, Vector2Int)[0]));
        }

        [Test]
        public void TwoExits_OneIsEnough()
        {
            var deck = Block(0, 0, 12, 12);
            var rooms = new[] { (Room, Door) };
            Assert.IsTrue(SecondFloorRules.AllServed(deck, new[] { new Vector2Int(11, 0), new Vector2Int(-1, 0) }, rooms));
            Assert.IsFalse(SecondFloorRules.AllServed(deck, new[] { new Vector2Int(-1, 0), new Vector2Int(-1, 1) }, rooms));
        }

        [Test]
        public void Stairs_TurnLikeEveryPlacedObject([Values(SecondFloorRules.IndustrialId, SecondFloorRules.SpiralId)] int id, [Values(0, 1, 2, 3)] int turns)
        {
            // After a load the grid asks the item for its squares, turned its own way.
            var so = ScriptableObject.CreateInstance<ObjDataSO>();
            so.customShapeOffsets = SecondFloorRules.StairSquares(id, Vector2Int.zero, 0);
            CollectionAssert.AreEquivalent(SecondFloorRules.StairSquares(id, Vector2Int.zero, turns), so.GetFootprintOffsets(-90f * turns));
            Object.DestroyImmediate(so);
        }

        [Test]
        public void OuterWall_GoesOnPastTheRoomUpstairs_OnlyWhereItIsStillWhole()
        {
            // A wall along y = 0 from x = 0 to 9, a room upstairs standing in its squares 3 to 6.
            var given = Block(3, 0, 4, 1);
            bool RunsUp(Vector2Int c) => c.y == 0 && c.x >= 0 && c.x <= 9;
            CollectionAssert.AreEqual(new[] { Vector2Int.left }, SecondFloorRules.GoesOn(new Vector2Int(3, 0), given, RunsUp));
            CollectionAssert.AreEqual(new[] { Vector2Int.right }, SecondFloorRules.GoesOn(new Vector2Int(6, 0), given, RunsUp));
            Assert.IsEmpty(SecondFloorRules.GoesOn(new Vector2Int(4, 0), given, RunsUp));
        }

        [Test]
        public void OuterWall_LowerAndUpperPartMeetAndReachTheTop()
        {
            Assert.Less(SecondFloorRules.OuterLower, SecondFloorRules.Rise);
            Assert.AreEqual(9f, SecondFloorRules.Rise + SecondFloorRules.OuterUpper, 0.001f);
        }

        [Test]
        public void WallArm_IsTheUpperHalfOnOneSide([Values(0, 1, 2, 3)] int turns, [Values] bool toMinus)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var wall = Object.Instantiate(box.GetComponent<MeshFilter>().sharedMesh);
            Object.DestroyImmediate(box);
            wall.vertices = wall.vertices.Select(p => new Vector3(p.x * 1.3f, (p.y + 0.5f) * 9f, p.z * 0.6f)).ToArray();
            wall.RecalculateBounds();
            var b = RoomWallHeight.Arm(wall, turns, toMinus, 4f).bounds;
            var way = Quaternion.Euler(0f, turns * 90f, 0f) * (toMinus ? Vector3.left : Vector3.right);
            Assert.AreEqual(4f, b.min.y, 0.001f);
            Assert.AreEqual(9f, b.max.y, 0.001f);
            Assert.AreEqual(0.4f, Vector3.Dot(b.center, way), 0.001f);   // from 0.15 to 0.65
            Assert.AreEqual(0.25f, Mathf.Abs(Vector3.Dot(b.extents, way)), 0.001f);
        }
    }
}
