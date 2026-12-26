using System.Collections.Generic;
using UnityEngine;

namespace GameCore.Building.Roof
{
    /// <summary>
    /// Builds the low-poly roof geometry, one grid cell at a time, into a <see cref="MeshParts"/> that becomes a
    /// single mesh with five submeshes (membrane, seam lines, coping, insulation, steel). Look (Mr Savage's reference):
    ///   - white membrane deck with thin seam lines (panels 2 cells x 1 cell),
    ///   - a chunky grey coping cap on top of every wall that borders the roof (so the walls read as a parapet),
    ///   - where the roof ends WITHOUT a wall, the cut is shown: membrane, yellow insulation, ribbed steel deck and
    ///     a steel I-beam along the edge.
    /// Flat shading (every face has its own vertices), vertices relative to <c>origin</c> (the chunk's position).
    /// Building cells separately and together gives the same vertices, so the animated per-cell panels and the
    /// merged chunk meshes are identical (no pop when they swap).
    /// </summary>
    public sealed class RoofMeshBuilder
    {
        public const int SubMembrane = 0, SubSeam = 1, SubCoping = 2, SubInsulation = 3, SubSteel = 4, SubCount = 5;

        // Layer thicknesses (metres), top down.
        public const float MembraneThick = 0.05f, InsulationThick = 0.16f, SteelThick = 0.05f;
        public const float RibDepth = 0.09f, RibsPerCell = 4f, RibReach = 0.9f;
        public const float BeamHeight = 0.34f, BeamFlange = 0.2f, BeamPlate = 0.035f, BeamWeb = 0.035f, BeamInset = 0.35f;
        public const float SeamWidth = 0.035f, SeamLift = 0.006f;
        public const float CopingHeight = 0.32f, CopingThick = 1.98f, CopingBevel = 0.07f, CopingJoint = 0.035f, CopingSink = 0.04f;

        private readonly float _cs;
        private readonly Vector3 _origin;
        private readonly float _deckY;     // local deck top
        private readonly float _wallTopY;  // local wall top

        public RoofMeshBuilder(float cellSize, Vector3 origin, float deckY, float wallTopY)
        {
            _cs = cellSize;
            _origin = origin;
            _deckY = deckY - origin.y;
            _wallTopY = wallTopY - origin.y;
        }

        // ---------------------------------------------------------------- deck

        public void AddCell(Vector2Int cell, bool[,] roof, bool[,] walls, MeshParts into, IReadOnlyList<Rect> openings = null)
        {
            float gx0 = cell.x * _cs, gx1 = gx0 + _cs;
            float gz0 = cell.y * _cs, gz1 = gz0 + _cs;
            float top = _deckY;

            // Membrane top (cut around any skylight openings overlapping this cell).
            AddHorizontalRect(SubMembrane, new Rect(gx0, gz0, _cs, _cs), top, openings, into);

            // Seam lines on shared edges: every cell boundary along Z, every second along X (2 x 1 panels).
            if (cell.x % 2 == 0 && Get(roof, cell.x - 1, cell.y))
                AddHorizontalRect(SubSeam, new Rect(gx0 - SeamWidth * 0.5f, gz0, SeamWidth, _cs), top + SeamLift, openings, into);
            if (Get(roof, cell.x, cell.y - 1))
                AddHorizontalRect(SubSeam, new Rect(gx0, gz0 - SeamWidth * 0.5f, _cs, SeamWidth), top + SeamLift, openings, into);

            // Wall edges close the inside of the parapet; open edges show the roof's cut.
            for (int side = 0; side < 4; side++)
            {
                var n = cell + Dir(side);
                if (Get(roof, n.x, n.y)) continue;
                if (Get(walls, n.x, n.y)) AddParapetFace(cell, side, into);
                else AddSection(cell, side, into);
            }
        }

        private void AddHorizontalRect(int sub, Rect area, float y, IReadOnlyList<Rect> openings, MeshParts into)
        {
            if (openings == null || openings.Count == 0 || !OverlapsAny(area, openings))
            {
                EmitHorizontalQuad(sub, area, y, into);
                return;
            }

            var pieces = SubtractOpenings(area, openings);
            for (int i = 0; i < pieces.Count; i++)
                EmitHorizontalQuad(sub, pieces[i], y, into);
        }

        private void EmitHorizontalQuad(int sub, Rect r, float y, MeshParts into)
        {
            float x0 = r.xMin - _origin.x, x1 = r.xMax - _origin.x;
            float z0 = r.yMin - _origin.z, z1 = r.yMax - _origin.z;
            into.Quad(sub, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0));
        }

        private static bool OverlapsAny(Rect area, IReadOnlyList<Rect> openings)
        {
            for (int i = 0; i < openings.Count; i++)
            {
                var o = openings[i];
                if (o.width > 1e-4f && o.height > 1e-4f && area.Overlaps(o)) return true;
            }
            return false;
        }

        /// <summary>Subtracts one or more axis-aligned opening rectangles (grid-local XZ) from <paramref name="area"/>,
        /// returning the surviving non-overlapping strip rectangles.</summary>
        public static List<Rect> SubtractOpenings(Rect area, IReadOnlyList<Rect> openings)
        {
            const float Eps = 1e-4f;
            var current = new List<Rect> { area };
            if (openings == null || openings.Count == 0) return current;

            var next = new List<Rect>();
            for (int i = 0; i < openings.Count; i++)
            {
                var hole = openings[i];
                if (hole.width <= Eps || hole.height <= Eps) continue;

                next.Clear();
                for (int j = 0; j < current.Count; j++)
                {
                    var r = current[j];
                    if (!r.Overlaps(hole))
                    {
                        next.Add(r);
                        continue;
                    }

                    // Bottom and top strips span full width of r.
                    if (hole.yMin > r.yMin + Eps)
                        next.Add(Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, hole.yMin));
                    if (r.yMax > hole.yMax + Eps)
                        next.Add(Rect.MinMaxRect(r.xMin, hole.yMax, r.xMax, r.yMax));

                    // Left and right strips span the clipped vertical band.
                    float midY0 = Mathf.Max(r.yMin, hole.yMin);
                    float midY1 = Mathf.Min(r.yMax, hole.yMax);
                    if (midY1 > midY0 + Eps)
                    {
                        if (hole.xMin > r.xMin + Eps)
                            next.Add(Rect.MinMaxRect(r.xMin, midY0, hole.xMin, midY1));
                        if (r.xMax > hole.xMax + Eps)
                            next.Add(Rect.MinMaxRect(hole.xMax, midY0, r.xMax, midY1));
                    }
                }
                (current, next) = (next, current);
                if (current.Count == 0) break;
            }
            return current;
        }

        private static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
        private static Vector2Int Dir(int side) => Dirs[side];

        private void AddParapetFace(Vector2Int cell, int side, MeshParts into)
        {
            float x0 = cell.x * _cs - _origin.x, z0 = cell.y * _cs - _origin.z;
            Vector3 a, b;
            switch (side)
            {
                case 0: a = new Vector3(x0 + _cs, 0, z0); b = new Vector3(x0 + _cs, 0, z0 + _cs); break;
                case 1: a = new Vector3(x0 + _cs, 0, z0 + _cs); b = new Vector3(x0, 0, z0 + _cs); break;
                case 2: a = new Vector3(x0, 0, z0 + _cs); b = new Vector3(x0, 0, z0); break;
                default: a = new Vector3(x0, 0, z0); b = new Vector3(x0 + _cs, 0, z0); break;
            }
            into.Quad(SubCoping, a + Vector3.up * _deckY, b + Vector3.up * _deckY,
                b + Vector3.up * _wallTopY, a + Vector3.up * _wallTopY);
        }

        /// <summary>The layered cut along one side of a cell (0 = +X, 1 = +Z, 2 = -X, 3 = -Z).</summary>
        private void AddSection(Vector2Int cell, int side, MeshParts into)
        {
            float x0 = cell.x * _cs - _origin.x, z0 = cell.y * _cs - _origin.z;

            // Edge frame: 'a'..'b' runs along the edge with up x along = outN, so quads (a_lo, a_hi, b_hi, b_lo)
            // face OUT of the roof (Unity front faces are clockwise).
            Vector3 a, b, outN;
            switch (side)
            {
                case 0: a = new Vector3(x0 + _cs, 0, z0); b = new Vector3(x0 + _cs, 0, z0 + _cs); outN = Vector3.right; break;
                case 1: a = new Vector3(x0 + _cs, 0, z0 + _cs); b = new Vector3(x0, 0, z0 + _cs); outN = Vector3.forward; break;
                case 2: a = new Vector3(x0, 0, z0 + _cs); b = new Vector3(x0, 0, z0); outN = Vector3.left; break;
                default: a = new Vector3(x0, 0, z0); b = new Vector3(x0 + _cs, 0, z0); outN = Vector3.back; break;
            }
            Vector3 along = (b - a).normalized;
            Vector3 inward = -outN;

            float yMem = _deckY - MembraneThick;
            float yIns = yMem - InsulationThick;
            float ySteel = yIns - SteelThick;

            // Flat layer faces on the edge (outward facing).
            into.Quad(SubMembrane, a + Vector3.up * yMem, a + Vector3.up * _deckY, b + Vector3.up * _deckY, b + Vector3.up * yMem);
            into.Quad(SubInsulation, a + Vector3.up * yIns, a + Vector3.up * yMem, b + Vector3.up * yMem, b + Vector3.up * yIns);
            into.Quad(SubSteel, a + Vector3.up * ySteel, a + Vector3.up * yIns, b + Vector3.up * yIns, b + Vector3.up * ySteel);

            // Ribs of the corrugated deck: small trapezoid prisms under the steel sheet, running inward from the edge.
            int ribs = Mathf.RoundToInt(RibsPerCell);
            float pitch = _cs / ribs;
            for (int i = 0; i < ribs; i++)
            {
                float c = (i + 0.5f) * pitch;
                Vector3 baseC = a + along * c;
                float wTop = pitch * 0.55f, wBot = pitch * 0.3f;
                AddTrapezoidPrism(into, SubSteel, baseC, along, inward, ySteel, ySteel - RibDepth, wTop, wBot, RibReach);
            }

            // I-beam under the edge, running along it.
            float beamTop = ySteel - RibDepth;
            float beamBot = beamTop - BeamHeight;
            Vector3 beamC = inward * BeamInset;
            AddBeamBox(into, a + beamC, b + beamC, inward, beamTop - BeamPlate, beamTop, BeamFlange);          // top flange
            AddBeamBox(into, a + beamC, b + beamC, inward, beamBot + BeamPlate, beamTop - BeamPlate, BeamWeb);  // web
            AddBeamBox(into, a + beamC, b + beamC, inward, beamBot, beamBot + BeamPlate, BeamFlange);          // bottom flange
        }

        private static void AddTrapezoidPrism(MeshParts into, int sub, Vector3 edgeCentre, Vector3 along, Vector3 inward,
                                              float yTop, float yBot, float wTop, float wBot, float reach)
        {
            // Profile in the (along, y) plane at the edge, extruded inward by 'reach'.
            Vector3 tl = edgeCentre - along * (wTop * 0.5f) + Vector3.up * yTop;
            Vector3 tr = edgeCentre + along * (wTop * 0.5f) + Vector3.up * yTop;
            Vector3 br = edgeCentre + along * (wBot * 0.5f) + Vector3.up * yBot;
            Vector3 bl = edgeCentre - along * (wBot * 0.5f) + Vector3.up * yBot;
            Vector3 d = inward * reach;
            into.Quad(sub, bl, tl, tr, br);                       // end face at the edge
            into.Quad(sub, bl + d, bl, br, br + d);               // bottom
            into.Quad(sub, tl + d, tl, bl, bl + d);               // left slope
            into.Quad(sub, br + d, br, tr, tr + d);               // right slope
        }

        private static void AddBeamBox(MeshParts into, Vector3 a, Vector3 b, Vector3 inward, float y0, float y1, float width)
        {
            Vector3 h = inward * (width * 0.5f);
            Vector3 A0 = a - h, A1 = a + h, B0 = b - h, B1 = b + h;
            Vector3 lo = Vector3.up * y0, hi = Vector3.up * y1;
            into.Quad(SubSteel, A0 + lo, A0 + hi, B0 + hi, B0 + lo);   // outer face
            into.Quad(SubSteel, B1 + lo, B1 + hi, A1 + hi, A1 + lo);   // inner face
            into.Quad(SubSteel, A0 + hi, A1 + hi, B1 + hi, B0 + hi);   // top
            into.Quad(SubSteel, B0 + lo, B1 + lo, A1 + lo, A0 + lo);   // bottom
        }

        // ---------------------------------------------------------------- coping

        /// <summary>Grey cap on top of a wall cell that borders the roof. Runs along the wall; square at corners/joints.
        /// A small joint gap between neighbouring caps so the run reads as segments, like the reference.</summary>
        public void AddCoping(Vector2Int wallCell, bool[,] roof, bool[,] walls, MeshParts into)
        {
            bool e = Get(walls, wallCell.x + 1, wallCell.y), w = Get(walls, wallCell.x - 1, wallCell.y);
            bool n = Get(walls, wallCell.x, wallCell.y + 1), s = Get(walls, wallCell.x, wallCell.y - 1);
            bool runX = (e || w) && !(n || s);
            bool runZ = (n || s) && !(e || w);

            float cx = (wallCell.x + 0.5f) * _cs - _origin.x;
            float cz = (wallCell.y + 0.5f) * _cs - _origin.z;
            float half = CopingThick * 0.5f;
            float halfRun = _cs * 0.5f - CopingJoint * 0.5f;

            float hx = runX ? halfRun : half;
            float hz = runZ ? halfRun : half;
            float y0 = _wallTopY - CopingSink, y1 = _wallTopY + CopingHeight;
            float b = CopingBevel;

            // Bottom box (straight sides) + bevelled top: a low-poly frustum on a block.
            float yMid = y1 - b;
            Vector3 c = new Vector3(cx, 0, cz);
            Vector3 p000 = c + new Vector3(-hx, y0, -hz), p100 = c + new Vector3(hx, y0, -hz);
            Vector3 p101 = c + new Vector3(hx, y0, hz), p001 = c + new Vector3(-hx, y0, hz);
            Vector3 m000 = c + new Vector3(-hx, yMid, -hz), m100 = c + new Vector3(hx, yMid, -hz);
            Vector3 m101 = c + new Vector3(hx, yMid, hz), m001 = c + new Vector3(-hx, yMid, hz);
            // Top inset only across the wall (along a run the joints stay square).
            float ix = runX ? 0f : b, iz = runZ ? 0f : b;
            Vector3 t000 = c + new Vector3(-hx + ix, y1, -hz + iz), t100 = c + new Vector3(hx - ix, y1, -hz + iz);
            Vector3 t101 = c + new Vector3(hx - ix, y1, hz - iz), t001 = c + new Vector3(-hx + ix, y1, hz - iz);

            // Sides.
            into.Quad(SubCoping, p000, m000, m100, p100);
            into.Quad(SubCoping, p100, m100, m101, p101);
            into.Quad(SubCoping, p101, m101, m001, p001);
            into.Quad(SubCoping, p001, m001, m000, p000);
            // Bevels.
            into.Quad(SubCoping, m000, t000, t100, m100);
            into.Quad(SubCoping, m100, t100, t101, m101);
            into.Quad(SubCoping, m101, t101, t001, m001);
            into.Quad(SubCoping, m001, t001, t000, m000);
            // Top.
            into.Quad(SubCoping, t000, t001, t101, t100);
        }

        private static bool Get(bool[,] a, int x, int y) =>
            x >= 0 && y >= 0 && x < a.GetLength(0) && y < a.GetLength(1) && a[x, y];

        // ---------------------------------------------------------------- mesh data

        public sealed class MeshParts
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Vector3> _n = new List<Vector3>();
            private readonly List<int>[] _tris = new List<int>[SubCount];

            public MeshParts() { for (int i = 0; i < SubCount; i++) _tris[i] = new List<int>(); }

            public bool IsEmpty => _v.Count == 0;
            public int VertexCount => _v.Count;

            /// <summary>Quad from four corners in clockwise order as seen from the front (Unity's front face).</summary>
            public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Vector3 nrm = Vector3.Cross(b - a, c - a);
                if (nrm.sqrMagnitude < 1e-12f) nrm = Vector3.Cross(c - a, d - a);
                nrm.Normalize();
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
                _n.Add(nrm); _n.Add(nrm); _n.Add(nrm); _n.Add(nrm);
                var t = _tris[sub];
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            public void Clear()
            {
                _v.Clear(); _n.Clear();
                foreach (var t in _tris) t.Clear();
            }

            public Mesh ToMesh(Mesh reuse = null)
            {
                var m = reuse != null ? reuse : new Mesh();
                m.Clear();
                m.name = "Roof";
                m.indexFormat = _v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                m.SetVertices(_v);
                m.SetNormals(_n);
                m.subMeshCount = SubCount;
                for (int i = 0; i < SubCount; i++) m.SetTriangles(_tris[i], i, false);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
