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

        [Test]
        public void SkylightOpening_CutsCenteredHoleWithExactArea()
        {
            var (roof, walls) = Ring(false);
            var cell = new Vector2Int(2, 2);
            float cx = (cell.x + 0.5f) * Cell;
            float cz = (cell.y + 0.5f) * Cell;
            var hole = Rect.MinMaxRect(cx - 0.3f, cz - 0.2f, cx + 0.3f, cz + 0.2f);

            var parts = new RoofMeshBuilder.MeshParts();
            Builder().AddCell(cell, roof, walls, parts, new[] { hole });
            var mesh = parts.ToMesh();

            Assert.AreEqual(4 * 6, mesh.GetIndices(RoofMeshBuilder.SubMembrane).Length);
            float area = SubMeshArea(mesh, RoofMeshBuilder.SubMembrane);
            Assert.AreEqual(Cell * Cell - hole.width * hole.height, area, 1e-4f);
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void SkylightOpening_EdgeSpanningAndMultipleHolesPreserveRemainingArea()
        {
            var cellRect = new Rect(0f, 0f, Cell, Cell);
            var holes = new[]
            {
                Rect.MinMaxRect(-0.5f, 0.2f, 0.4f, 0.7f),   // spans left edge
                Rect.MinMaxRect(0.6f, 0.5f, 1.0f, 0.9f),    // inside cell
            };
            var strips = RoofMeshBuilder.SubtractOpenings(cellRect, holes);
            float total = 0f;
            foreach (var s in strips) total += s.width * s.height;
            float expected = cellRect.width * cellRect.height
                             - 0.4f * 0.5f
                             - 0.4f * 0.4f;
            Assert.AreEqual(expected, total, 1e-4f);
        }

        [Test]
        public void SkylightOpening_CoveringWholeCellProducesNoMembraneOrSeam()
        {
            var roof = new bool[4, 4];
            var walls = new bool[4, 4];
            roof[1, 1] = true;
            roof[2, 1] = true; // triggers seam on cell (2,1)
            var hole = Rect.MinMaxRect(1.5f * Cell, 0.5f * Cell, 3.5f * Cell, 2.5f * Cell);

            var parts = new RoofMeshBuilder.MeshParts();
            Builder().AddCell(new Vector2Int(2, 1), roof, walls, parts, new[] { hole });
            var mesh = parts.ToMesh();
            Assert.AreEqual(0, mesh.GetIndices(RoofMeshBuilder.SubMembrane).Length);
            Assert.AreEqual(0, mesh.GetIndices(RoofMeshBuilder.SubSeam).Length);
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void SkylightOpening_NonOverlappingLeavesCellUnchanged()
        {
            var (roof, walls) = Ring(false);
            var cell = new Vector2Int(2, 2);
            var farHole = new Rect(20f, 20f, 2f, 2f);

            var a = new RoofMeshBuilder.MeshParts(); Builder().AddCell(cell, roof, walls, a);
            var b = new RoofMeshBuilder.MeshParts(); Builder().AddCell(cell, roof, walls, b, new[] { farHole });
            Assert.AreEqual(a.VertexCount, b.VertexCount);
        }

        private static float SubMeshArea(Mesh mesh, int sub)
        {
            var tris = mesh.GetIndices(sub);
            var verts = mesh.vertices;
            float area = 0f;
            for (int i = 0; i < tris.Length; i += 3)
            {
                var ab = verts[tris[i + 1]] - verts[tris[i]];
                var ac = verts[tris[i + 2]] - verts[tris[i]];
                area += Vector3.Cross(ab, ac).magnitude * 0.5f;
            }
            return area;
        }
    }
}
