using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GameCore.Tests
{
    /// <summary>Two building grids (2026-12-24): the ground floor and the second floor stand apart, and old saves mean the ground floor.</summary>
    public class SecondFloorGridTests
    {
        static readonly Vector2Int Cell = new Vector2Int(2, 3);
        readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void Clean()
        {
            foreach (var o in _made)
            {
                if (o is GameObject g && g.TryGetComponent<PlacedObject>(out var p)) PlacedObjectRegistry.Unregister(p);
                Object.DestroyImmediate(o);
            }
            _made.Clear();
        }

        PlacementGrid Grid(int level, float baseY)
        {
            var go = new GameObject("TestGrid" + level); _made.Add(go);
            var g = go.AddComponent<PlacementGrid>();
            g.Width = g.Height = 10; g.Level = level; g.BaseY = baseY;
            g.InitializeGrid();
            return g;
        }

        ObjDataSO Floor()
        {
            var d = ScriptableObject.CreateInstance<ObjDataSO>(); _made.Add(d);
            d.objName = "Test floor"; d.category = "Floor"; d.isFloor = true; d.objHeight = 0.25f;
            return d;
        }

        PlacedObject Piece(PlacementGrid grid, ObjDataSO data, int level)
        {
            var go = new GameObject("Piece" + level); _made.Add(go);
            go.transform.position = grid.GetCellCenter(Cell);
            var p = go.AddComponent<PlacedObject>();
            p.Initialize(data, Cell.x, Cell.y, 0);
            p.level = level;
            PlacedObjectRegistry.Register(p);
            return p;
        }

        [Test]
        public void Upstairs_StandsOnItsBase()
        {
            var g = Grid(1, 5.5f); var p = Piece(g, Floor(), 1);
            g.AddStackObject(Cell, p.gameObject, p.data);
            Assert.AreEqual(5.625f, p.transform.position.y, 0.001f);
        }

        [Test]
        public void Ground_IsUnchanged()
        {
            var g = Grid(0, 0f); var p = Piece(g, Floor(), 0);
            g.AddStackObject(Cell, p.gameObject, p.data);
            Assert.AreEqual(0.125f, p.transform.position.y, 0.001f);
        }

        [Test]
        public void EmptySquareUpstairs_HasItsBaseAsFloor() => Assert.AreEqual(5.5f, PlacementFinalizer.GetFloorTopY(Grid(1, 5.5f), Cell), 0.001f);

        [Test]
        public void Rebuild_TakesOnlyItsOwnLevel()
        {
            var ground = Grid(0, 0f); var upper = Grid(1, 5.5f); var data = Floor();
            var a = Piece(ground, data, 0); var b = Piece(upper, data, 1);
            ground.RebuildFromRegistry(); upper.RebuildFromRegistry();
            Assert.AreEqual(1, ground.GetObjectsInCell(Cell).Count);
            Assert.AreSame(a.gameObject, ground.GetObjectsInCell(Cell)[0].instance);
            Assert.AreEqual(1, upper.GetObjectsInCell(Cell).Count);
            Assert.AreSame(b.gameObject, upper.GetObjectsInCell(Cell)[0].instance);
        }

        [Test]
        public void OldSaves_MeanTheGroundFloor()
        {
            Assert.AreEqual(0, JsonUtility.FromJson<SavedObject>("{\"id\":5,\"x\":1,\"y\":2}").level);
            Assert.AreEqual(0, JsonUtility.FromJson<RoomRecord>("{\"id\":\"a\",\"x\":1}").level);
        }

        [Test]
        public void TheGrid_IsNeverTheUpperOne()
        {
            var upper = Grid(1, 5.5f);
            Assert.AreNotSame(upper, SceneLookup.Grid);
            Assert.AreSame(upper, SceneLookup.On(1));
        }
    }
}
