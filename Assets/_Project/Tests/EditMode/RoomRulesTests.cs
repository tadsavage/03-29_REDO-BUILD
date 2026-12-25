using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GameCore.Tests
{
    /// <summary>Drag-out rooms (2026-12-23): sizes, price, morale, and where the door and furniture may go. Sizes count the walls.</summary>
    public class RoomRulesTests
    {
        const RoomType Buyer = RoomType.BuyerOffice;
        static readonly RectInt Room = new RectInt(10, 20, 5, 5);   // walls on x 10/14 and y 20/24, inside 11..13 x 21..23

        [TestCase(4, 5, false)]
        [TestCase(5, 4, false)]
        [TestCase(5, 5, true)]
        [TestCase(7, 5, true)]
        public void Fits_NeedsFiveByFive(int w, int h, bool fits) => Assert.AreEqual(fits, RoomRules.Fits(Buyer, w, h));

        [Test]
        public void Price_IsBasePlusPerSquare()
        {
            Assert.AreEqual(47500, RoomRules.Price(Buyer, 5, 5));
            Assert.AreEqual(50000, RoomRules.Price(Buyer, 6, 5));
        }

        [TestCase(5, 5, 0)]
        [TestCase(6, 5, 1)]
        [TestCase(20, 20, 10)]
        public void MoraleBonus_OnePerThreeExtraSquares_AtMostTen(int w, int h, int bonus) => Assert.AreEqual(bonus, RoomRules.MoraleBonus(Buyer, w, h));

        static System.Func<Vector2Int, bool> WallsOf(params RectInt[] rooms) => c => System.Array.Exists(rooms, r => RoomRules.IsWall(r, c));

        [Test]
        public void Snap_TakesTheNeighboursWall() =>
            Assert.AreEqual(new RectInt(14, 20, 6, 5), RoomRules.Snap(new RectInt(15, 20, 5, 5), WallsOf(Room)));

        [Test]
        public void Snap_LeavesAGapOfOneSquare() =>
            Assert.AreEqual(new RectInt(16, 20, 5, 5), RoomRules.Snap(new RectInt(16, 20, 5, 5), WallsOf(Room)));

        [Test]
        public void Snap_LeavesARoomAlreadyOnTheWall() =>
            Assert.AreEqual(new RectInt(14, 20, 5, 5), RoomRules.Snap(new RectInt(14, 20, 5, 5), WallsOf(Room)));

        [Test]
        public void Snap_IgnoresAWallThatOnlyButtsIn() =>
            Assert.AreEqual(new RectInt(15, 20, 5, 5), RoomRules.Snap(new RectInt(15, 20, 5, 5), c => c.y == 22 && c.x <= 14));

        [Test]
        public void Arms_ASharedCornerGoesBothWays()
        {
            var next = new RectInt(14, 20, 5, 5);
            var (n, e, s, w) = RoomRules.Arms(new Vector2Int(14, 20), new[] { Room, next }, WallsOf(Room, next));
            Assert.AreEqual((true, true, false, true), (n, e, s, w));
        }

        [Test]
        public void Touching_CountsTheSquareNextDoorButNotTheDiagonal()
        {
            Assert.IsTrue(RoomRules.Touching(Room, c => c == new Vector2Int(15, 22)));
            Assert.IsFalse(RoomRules.Touching(Room, c => c == new Vector2Int(15, 25)));
        }

        [Test]
        public void Walls_AreTheOuterRing()
        {
            Assert.IsTrue(RoomRules.IsWall(Room, new Vector2Int(10, 22)));
            Assert.IsTrue(RoomRules.IsWall(Room, new Vector2Int(12, 24)));
            Assert.IsFalse(RoomRules.IsWall(Room, new Vector2Int(12, 22)));
            Assert.IsFalse(RoomRules.IsWall(Room, new Vector2Int(15, 22)));
            Assert.IsTrue(RoomRules.IsCorner(Room, new Vector2Int(14, 24)));
            Assert.IsFalse(RoomRules.IsCorner(Room, new Vector2Int(12, 24)));
        }

        [Test]
        public void Door_GoesOnAWall_NotACorner_WithFloorOnBothSides()
        {
            var door = new Vector2Int(12, 20);
            Assert.IsTrue(RoomRules.DoorAllowed(Room, door, _ => true));
            Assert.IsFalse(RoomRules.DoorAllowed(Room, new Vector2Int(10, 20), _ => true), "corner");
            Assert.IsFalse(RoomRules.DoorAllowed(Room, new Vector2Int(12, 22), _ => true), "not a wall");
            Assert.IsFalse(RoomRules.DoorAllowed(Room, door, c => c != new Vector2Int(12, 19)), "blocked outside");
            Assert.IsFalse(RoomRules.DoorAllowed(Room, door, c => c != new Vector2Int(12, 21)), "blocked inside");
        }

        [Test]
        public void InsideAndOutside_OfADoor()
        {
            Assert.AreEqual(new Vector2Int(12, 21), RoomRules.Inside(Room, new Vector2Int(12, 20)));
            Assert.AreEqual(new Vector2Int(13, 22), RoomRules.Inside(Room, new Vector2Int(14, 22)));
            Assert.AreEqual(new Vector2Int(15, 22), RoomRules.Outside(Room, new Vector2Int(14, 22)));
        }

        [Test]
        public void CanReach_FalseWhenTheRoomIsCutInTwo()
        {
            var from = new Vector2Int(12, 21);
            var to = new Vector2Int(12, 23);
            Assert.IsTrue(RoomRules.CanReach(Room, from, to, new HashSet<Vector2Int>()));
            var across = new HashSet<Vector2Int> { new(11, 22), new(12, 22), new(13, 22) };
            Assert.IsFalse(RoomRules.CanReach(Room, from, to, across));
            across.Remove(new Vector2Int(13, 22));
            Assert.IsTrue(RoomRules.CanReach(Room, from, to, across));
            Assert.IsFalse(RoomRules.CanReach(Room, from, new Vector2Int(12, 24), across), "a wall is not a place to stand");
        }

        // Which wall piece joins these neighbours (north, east, south, west), and how far it is turned.
        [TestCase(false, true, false, true, RoomRules.WallId, 0)]
        [TestCase(true, false, true, false, RoomRules.WallId, 1)]
        [TestCase(false, false, false, true, RoomRules.WallId, 0)]
        [TestCase(false, true, true, false, RoomRules.CornerId, 0)]
        [TestCase(false, false, true, true, RoomRules.CornerId, 1)]
        [TestCase(true, false, false, true, RoomRules.CornerId, 2)]
        [TestCase(true, true, false, false, RoomRules.CornerId, 3)]
        [TestCase(false, true, true, true, RoomRules.TeeId, 0)]
        [TestCase(true, false, true, true, RoomRules.TeeId, 1)]
        [TestCase(true, true, false, true, RoomRules.TeeId, 2)]
        [TestCase(true, true, true, false, RoomRules.TeeId, 3)]
        public void WallPiece_FollowsTheNeighbours(bool n, bool e, bool s, bool w, int id, int turns) =>
            Assert.AreEqual((id, turns), RoomRules.WallPiece(n, e, s, w));

        [TestCase(12, 20, 0)]
        [TestCase(10, 22, 1)]
        [TestCase(12, 24, 2)]
        [TestCase(14, 22, 3)]
        public void Door_FacesIntoTheRoom(int x, int y, int turns) => Assert.AreEqual(turns, RoomRules.DoorTurns(Room, new Vector2Int(x, y)));

        // "id:x,y,turns ..." in the 5 x 5 room at (10, 20) with its door at (12, 20). The chair faces its desk.
        [TestCase("968:12,23,2", true)]                                                    // chair, room left for the desk
        [TestCase("968:12,23,0", false)]                                                   // facing the wall
        [TestCase("968:12,23,2 969:12,22,2", true)]
        [TestCase("968:12,23,2 969:11,22,2", false)]                                       // desk not in front
        [TestCase("969:12,22,2", false)]                                                   // desk without a chair
        [TestCase("970:12,21,0", false)]                                                   // on the door's square
        [TestCase("970:10,22,0", false)]                                                   // in the wall
        [TestCase("970:11,22,0 971:11,22,0", false)]                                       // two on one square
        [TestCase("968:12,23,2 970:12,22,0", false)]                                       // plant where the desk goes
        [TestCase("968:12,23,2 969:12,22,2 970:11,23,0 970:11,21,0", true)]
        [TestCase("968:12,23,2 969:12,22,2 970:11,22,0 970:13,22,0", false)]               // nobody gets to the chair
        [TestCase("972:11,21,0 970:11,22,0", true)]                                        // things stand on a rug
        [TestCase("972:13,23,0", false)]                                                   // rug into the wall
        [TestCase("972:11,21,0 972:12,22,0", false)]                                       // rug on rug
        public void Layout_KeepsTheRoomWorking(string layout, bool allowed)
        {
            Assert.AreEqual(allowed, RoomRules.LayoutAllowed(Room, new Vector2Int(12, 20), Pieces(layout)));
        }

        // Against the 5 x 5 room at (10, 20) with its door at (12, 20): the square outside that door is (12, 19).
        [TestCase(14, 20, 5, 5, false)]                                                    // next to it, one wall shared
        [TestCase(10, 24, 5, 5, false)]                                                    // behind it, one wall shared
        [TestCase(20, 20, 5, 5, false)]
        [TestCase(11, 21, 5, 5, true)]                                                     // over a part of it
        [TestCase(8, 18, 9, 9, true)]                                                      // around it
        [TestCase(10, 15, 5, 5, true)]                                                     // its wall across the way out
        [TestCase(10, 14, 5, 7, true)]                                                     // the door would lead into it
        public void Clash_KeepsOfficesApart(int x, int y, int w, int h, bool clash) =>
            Assert.AreEqual(clash, RoomRules.Clash(new RectInt(x, y, w, h), Room, new Vector2Int(12, 20)));

        [Test]
        public void Clash_NothingInsideABigOffice() =>
            Assert.IsTrue(RoomRules.Clash(new RectInt(12, 22, 5, 5), new RectInt(10, 20, 10, 10), new Vector2Int(12, 20)));

        [TestCase(RoomType.HrOffice, 6, 6, true, 43000)]
        [TestCase(RoomType.HrOffice, 6, 5, false, 40000)]
        [TestCase(RoomType.BreakRoom, 7, 6, true, 32600)]
        [TestCase(RoomType.BreakRoom, 6, 7, true, 32600)]
        [TestCase(RoomType.BreakRoom, 6, 6, false, 30800)]
        public void OtherRooms_SizeAndPrice(RoomType type, int w, int h, bool fits, int price)
        {
            Assert.AreEqual(fits, RoomRules.Fits(type, w, h));
            Assert.AreEqual(price, RoomRules.Price(type, w, h));
        }

        [Test]
        public void BreakRoom_GivesNoMoraleBonus() => Assert.AreEqual(0, RoomRules.MoraleBonus(RoomType.BreakRoom, 20, 20));

        [Test]
        public void WallPieces_TurnTheirBackToAWall()
        {
            var room = new RectInt(10, 20, 7, 6);
            var door = new Vector2Int(13, 20);
            Assert.AreEqual(2, RoomRules.WallTurns(room, door, RoomRules.CounterId, new Vector2Int(13, 24), 0));
            Assert.AreEqual(-1, RoomRules.WallTurns(room, door, RoomRules.CabinetId, new Vector2Int(13, 22), 0), "no wall behind it");
            Assert.AreEqual(-1, RoomRules.WallTurns(room, door, RoomRules.CounterId, new Vector2Int(11, 24), 2), "too long for the corner");
        }

        // In a 6 x 6 HR office at (10, 20) with its door at (12, 20): the visitor sits across the desk from the chair.
        [TestCase("968:12,24,2 969:12,23,2 974:12,22,0", true)]
        [TestCase("968:12,24,2 969:12,23,2 974:12,22,2", false)]                           // visitor facing away
        [TestCase("968:12,24,2 969:12,23,2 970:12,22,0", false)]                           // plant in the visitor's place
        [TestCase("968:12,23,2", false)]                                                   // visitor would sit in the doorway
        [TestCase("968:12,24,2 969:12,23,2 974:12,22,0 975:11,21,1", true)]                // cabinet on the wall
        [TestCase("975:12,22,1", false)]                                                   // cabinet in the open
        public void HrLayout_KeepsAPlaceForTheVisitor(string layout, bool allowed) =>
            Assert.AreEqual(allowed, RoomRules.LayoutAllowed(new RectInt(10, 20, 6, 6), new Vector2Int(12, 20), Pieces(layout), RoomType.HrOffice));

        [TestCase("979:13,24,2 980:11,24,2 981:12,22,0 982:15,22,3 983:11,22,1 984:15,24,0", true)]
        [TestCase("979:13,24,2 981:13,23,0", false)]                                       // table into the counter
        [TestCase("980:11,24,2 970:11,23,0", false)]                                       // fridge door blocked
        public void BreakLayout_KeepsEverythingReachable(string layout, bool allowed) =>
            Assert.AreEqual(allowed, RoomRules.LayoutAllowed(new RectInt(10, 20, 7, 6), new Vector2Int(13, 20), Pieces(layout), RoomType.BreakRoom));

        static List<(int, Vector2Int, int)> Pieces(string layout)
        {
            var pieces = new List<(int, Vector2Int, int)>();
            foreach (var part in layout.Split(' '))
            {
                var id = part.Split(':');
                var n = id[1].Split(',');
                pieces.Add((int.Parse(id[0]), new Vector2Int(int.Parse(n[0]), int.Parse(n[1])), int.Parse(n[2])));
            }
            return pieces;
        }

        [TestCase(970, 150)]
        [TestCase(971, 500)]
        [TestCase(972, 300)]
        [TestCase(968, 2500)]
        public void Extras_HaveTheirPrice(int id, int price) => Assert.AreEqual(price, RoomRules.ExtraPrice(id));

        [TestCase(0, 0, 1)]
        [TestCase(1, 1, 0)]
        [TestCase(2, 0, -1)]
        [TestCase(3, -1, 0)]
        public void Desk_OnlyDirectlyInFrontOfItsChair(int turns, int fx, int fy)
        {
            var chair = new Vector2Int(12, 22);
            var front = new Vector2Int(fx, fy);
            var side = new Vector2Int(Mathf.Abs(fy), Mathf.Abs(fx));
            Assert.IsTrue(RoomRules.DeskAllowed(chair, turns, new[] { chair + front, chair + front + side }), "in front");
            Assert.IsTrue(RoomRules.DeskAllowed(chair, turns, new[] { chair + front - side, chair + front }), "slid over");
            Assert.IsFalse(RoomRules.DeskAllowed(chair, turns, new[] { chair - front, chair - front + side }), "behind");
            Assert.IsFalse(RoomRules.DeskAllowed(chair, turns, new[] { chair + side, chair + side * 2 }), "beside");
            Assert.IsFalse(RoomRules.DeskAllowed(chair, turns, new[] { chair + front, chair + front * 2 }), "end on");
        }
    }
}
