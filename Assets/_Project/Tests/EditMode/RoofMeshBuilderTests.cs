using NUnit.Framework;
using UnityEngine;
using GameCore.Building.Roof;

namespace GameCore.Tests
{
    public class RoofMeshBuilderTests
    {
        private const float Cell = 1.325f, DeckY = 9.21f, WallTopY = 10.11f;

        // 5x5 grid, wall ring at the edge, one roof cell in the middle (2,2) unless opened.
        private static (bool[,] roof, bool[,] walls) Ring(bool openEast)
        {
            var roof = new bool[5, 5];
            var walls = new bool[5, 5];
            for (int i = 1; i <= 3; i++) { walls[1, i] = walls[3, i] = walls[i, 1] = walls[i, 3] = true; }
            roof[2, 2] = true;
            if (openEast) walls[3, 2] = false;
            return (roof, walls);
        }

        private static RoofMeshBuilder Builder() => new RoofMeshBuilder(Cell, Vector3.zero, DeckY, WallTopY);

        [Test]
        public void ClosedCell_HasMembraneButNoSection()
        {
            var (roof, walls) = Ring(false);
            var parts = new RoofMeshBuilder.MeshParts();
            Builder().AddCell(new Vector2Int(2, 2), roof, walls, parts);
            var mesh = parts.ToMesh();
            Assert.IsFalse(parts.IsEmpty);
            Assert.Greater(mesh.GetIndices(RoofMeshBuilder.SubMembrane).Length, 0);
            Assert.AreEqual(0, mesh.GetIndices(RoofMeshBuilder.SubInsulation).Length);
            Assert.AreEqual(0, mesh.GetIndices(RoofMeshBuilder.SubSteel).Length);
            Assert.AreEqual(WallTopY, mesh.bounds.max.y, 0.05f);
        }

        [TestCase(1, 0, -1f, 0f)]
        [TestCase(0, 1, 0f, -1f)]
        [TestCase(-1, 0, 1f, 0f)]
        [TestCase(0, -1, 0f, 1f)]
        public void WallEdge_HasInwardFacingParapet(int dx, int dz, float nx, float nz)
        {
            var roof = new bool[3, 3];
            var walls = new bool[3, 3];
            roof[1, 1] = true;
            walls[1 + dx, 1 + dz] = true;
            var parts = new RoofMeshBuilder.MeshParts();
            Builder().AddCell(new Vector2Int(1, 1), roof, walls, parts);
            var mesh = parts.ToMesh();
            var indices = mesh.GetIndices(RoofMeshBuilder.SubCoping);
            Assert.AreEqual(6, indices.Length);
            var vertices = mesh.vertices;
            var normal = Vector3.Cross(vertices[indices[1]] - vertices[indices[0]],
                                       vertices[indices[2]] - vertices[indices[0]]).normalized;
            Assert.That(Vector3.Dot(normal, new Vector3(nx, 0f, nz)), Is.GreaterThan(0.999f));
            foreach (var index in indices)
                Assert.That(vertices[index].y, Is.EqualTo(DeckY).Within(0.001f).Or.EqualTo(WallTopY).Within(0.001f));
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void OpenSide_ShowsLayeredSection()
        {
            var (roof, walls) = Ring(true);
            var parts = new RoofMeshBuilder.MeshParts();
            Builder().AddCell(new Vector2Int(2, 2), roof, walls, parts);
            var mesh = parts.ToMesh();
            Assert.Greater(mesh.GetIndices(RoofMeshBuilder.SubInsulation).Length, 0);
            Assert.Greater(mesh.GetIndices(RoofMeshBuilder.SubSteel).Length, 0);
        }

        [Test]
        public void Coping_SitsOnTheWallTop()
        {
            var (roof, walls) = Ring(false);
            var parts = new RoofMeshBuilder.MeshParts();
            Builder().AddCoping(new Vector2Int(1, 2), roof, walls, parts);
            var mesh = parts.ToMesh();
            Assert.Greater(mesh.GetIndices(RoofMeshBuilder.SubCoping).Length, 0);
            Assert.Greater(mesh.bounds.max.y, WallTopY);
            Assert.Less(mesh.bounds.min.y, WallTopY);
        }

        [Test]
        public void MergingCells_IsLossless()
        {
            var (roof, walls) = Ring(true);
            roof[3, 2] = true; // a second roof cell east of the first, open beyond it
            var b = Builder();
            var a = new RoofMeshBuilder.MeshParts(); b.AddCell(new Vector2Int(2, 2), roof, walls, a);
            var c = new RoofMeshBuilder.MeshParts(); b.AddCell(new Vector2Int(3, 2), roof, walls, c);
            var both = new RoofMeshBuilder.MeshParts();
            b.AddCell(new Vector2Int(2, 2), roof, walls, both);
            b.AddCell(new Vector2Int(3, 2), roof, walls, both);
            Assert.AreEqual(a.ToMesh().vertexCount + c.ToMesh().vertexCount, both.ToMesh().vertexCount);
        }
    }
}
