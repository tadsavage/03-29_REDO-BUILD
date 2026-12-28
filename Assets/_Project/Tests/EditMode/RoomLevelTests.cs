using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GameCore.Tests
{
    public class RoomLevelTests
    {
        readonly List<GameObject> _made = new();

        static RoomRecord Room(string id, int level, int x = 2) => new()
        {
            id = id, type = (int)RoomType.BuyerOffice, x = x, y = 2, w = 6, h = 6, level = level,
            pieces = { new RoomRecord.Piece(RoomRules.WallId, x, 4, 0) },
        };

        PlacementGrid Grid(int level)
        {
            var go = new GameObject("grid"); _made.Add(go);
            var g = go.AddComponent<PlacementGrid>();
            g.Width = g.Height = 20; g.Level = level;
            g.InitializeGrid();
            return g;
        }

        [TearDown]
        public void Clear()
        {
            foreach (var r in new List<RoomRecord>(RoomService.All)) RoomService.Forget(r);
            foreach (var g in _made) Object.DestroyImmediate(g);
            _made.Clear();
            SecondFloor.Deck.Clear();
        }

        [Test]
        public void SameSquares_OnTwoFloors_AreTwoRooms()
        {
            RoomService.Add(Room("down", 0), Grid(0));
            RoomService.Add(Room("up", 1), Grid(1));
            Assert.AreEqual("down", RoomService.At(new Vector2Int(4, 4)).id);
            Assert.AreEqual("up", RoomService.At(new Vector2Int(4, 4), 1).id);
            Assert.IsFalse(RoomService.HoldsUpAnother(RoomService.Get("down")));
            Assert.IsFalse(RoomService.HoldsUpAnother(RoomService.Get("up")));
        }

        [Test]
        public void WallHeights()
        {
            var down = Room("down", 0);
            Assert.AreEqual(RoomWallHeight.Full, RoomService.WallHeightFor(down));
            SecondFloor.Deck.Add(new Vector2Int(7, 7));   // a deck that only reaches the wall lowers that square, not the room
            Assert.AreEqual(RoomWallHeight.Full, RoomService.WallHeightFor(down));
            SecondFloor.Deck.Add(new Vector2Int(6, 6));   // one square over the room's own floor is enough
            Assert.AreEqual(SecondFloorRules.UnderWall, RoomService.WallHeightFor(down));
            Assert.AreEqual(SecondFloorRules.UpperWall, RoomService.WallHeightFor(Room("up", 1)));
        }

        [Test]
        public void CutWall_HasOneTop_AndNothingPressedFlat()
        {
            // a wall of 9 m with a ledge half way up
            var m = new Mesh
            {
                vertices = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 9, 0), new Vector3(0, 6, 0), new Vector3(1, 6, 0), new Vector3(1, 6, 1), new Vector3(0, 9, 0), new Vector3(1, 9, 0), new Vector3(1, 9, 1) },
                triangles = new[] { 0, 2, 1, 3, 5, 4, 6, 8, 7 },
            };
            var cut = RoomWallHeight.Cut(m, 3.3f);
            Assert.AreEqual(3.3f, cut.bounds.max.y, 0.001f);
            Assert.AreEqual(new[] { 0, 2, 1, 6, 8, 7 }, cut.triangles);
            Object.DestroyImmediate(cut); Object.DestroyImmediate(m);
        }

        [Test]
        public void LowerWall_KeepsItsDoor_AndGrowsBack()
        {
            var root = new GameObject("wall"); _made.Add(root);
            Transform Box(string name, float y, float tall)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = name; g.transform.SetParent(root.transform, false);
                g.transform.localPosition = new Vector3(0f, y, 0f); g.transform.localScale = new Vector3(1f, tall, 0.3f);
                return g.transform;
            }
            var glass = Box("Glass", 2.25f, 4.5f); var rail = Box("Rail", 4.5f, 0.12f); var header = Box("Header", 2.2f, 0.1f); var top = Box("Upper", 6.75f, 4.5f);
            Assert.IsTrue(RoomWallHeight.Fit(root, 3.3f));
            Assert.AreEqual(3.28f, glass.GetComponent<Renderer>().bounds.max.y, 0.001f);   // just under the rail's top, or the two flicker
            Assert.AreEqual(0f, glass.GetComponent<Renderer>().bounds.min.y, 0.001f);
            Assert.AreEqual(3.3f, rail.GetComponent<Renderer>().bounds.max.y, 0.001f);
            Assert.AreEqual(0.1f, header.localScale.y, 0.001f);
            Assert.IsFalse(top.GetComponent<Renderer>().enabled);
            Assert.IsFalse(RoomWallHeight.Fit(root, 3.3f));
            Assert.IsTrue(RoomWallHeight.Fit(root, RoomWallHeight.Full));
            Assert.AreEqual(4.5f, glass.localScale.y, 0.001f);
            Assert.AreEqual(4.5f, rail.localPosition.y, 0.001f);
            Assert.IsTrue(top.GetComponent<Renderer>().enabled);
        }
    }
}
