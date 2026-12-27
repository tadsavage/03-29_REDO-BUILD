using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameCore.Building.Roof
{
    /// <summary>
    /// What keeps the sun out of the building (2026-12-25): one flat mesh at deck height that is only ever a shadow. It is apart from the
    /// drawn roof, so the inside stays roofed while the roof is see-through, switched off or left out of the view. Skylights cut openings in
    /// it, and the real sun comes through those: only while the roof is shown (Mr Savage, 2026-12-27: roof off = no light effect either).
    /// Its twin is the underside: the drawn roof has a top only, so without it the roof was gone for anybody looking up from inside.
    /// </summary>
    public class RoofShade : MonoBehaviour
    {
        const float UndersideDrop = 0.04f;   // under the deck
        MeshRenderer _mr, _under;
        Mesh _mesh, _underMesh;
        bool _open;
        /// <summary>The ceiling as seen from inside. WallSeeThrough ghosts it with the roof.</summary>
        public Renderer Underside => _under;
        int _roofVersion = -1, _holeHash;
        float _next;
        readonly List<Rect> _holes = new(), _left = new();

        void LateUpdate()
        {
            var roof = RoofService.Instance;
            if (roof == null || !roof.Built || roof.Grid == null) return;
            bool open = roof.Visible;
            if (_under != null) _under.enabled = open;
            bool look = roof.Version != _roofVersion || open != _open;
            if (!look && Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;

            _holes.Clear();
            Skylights.Openings(_holes);
            int hash = 17;
            foreach (var h in _holes) hash = hash * 31 + h.GetHashCode();
            if (!look && hash == _holeHash) return;
            _roofVersion = roof.Version; _holeHash = hash; _open = open;
            Build(roof);
            BuildUnderside(roof);
        }

        static readonly List<Rect> NoHoles = new();

        void BuildUnderside(RoofService roof)
        {
            if (_under == null)
            {
                var go = new GameObject("RoofUnderside") { layer = 2 };
                go.transform.SetParent(transform, false);
                CoolingUnit.NotFloor(go);
                _underMesh = new Mesh { name = "RoofUnderside", indexFormat = IndexFormat.UInt32 };
                go.AddComponent<MeshFilter>().sharedMesh = _underMesh;
                _under = go.AddComponent<MeshRenderer>();
                _under.sharedMaterial = Resources.Load<Material>("Materials/Roof/RoofSteel");
                _under.shadowCastingMode = ShadowCastingMode.Off;
                _under.receiveShadows = false;
            }
            var grid = roof.Grid; float cs = grid.CellSize; var o = grid.Origin;
            _under.transform.position = new Vector3(o.x, roof.DeckWorldY - UndersideDrop, o.z);
            var verts = new List<Vector3>(); var tris = new List<int>();
            for (int x = 0; x < grid.Width; x++)
                for (int y = 0; y < grid.Height; y++)
                {
                    if (!roof.HasRoofAt(new Vector2Int(x, y))) continue;
                    _left.Clear();
                    RoofShadeRules.Cut(new Rect(x * cs, y * cs, cs, cs), _holes, _left);
                    foreach (var r in _left)
                    {
                        int n = verts.Count;
                        verts.Add(new Vector3(r.xMin, 0f, r.yMin)); verts.Add(new Vector3(r.xMin, 0f, r.yMax));
                        verts.Add(new Vector3(r.xMax, 0f, r.yMax)); verts.Add(new Vector3(r.xMax, 0f, r.yMin));
                        tris.Add(n); tris.Add(n + 2); tris.Add(n + 1); tris.Add(n); tris.Add(n + 3); tris.Add(n + 2);   // seen from below only
                    }
                }
            _underMesh.Clear();
            _underMesh.SetVertices(verts);
            _underMesh.SetTriangles(tris, 0);
            _underMesh.RecalculateNormals();
            _underMesh.RecalculateBounds();
            _under.enabled = _open;
        }

        void Build(RoofService roof)
        {
            if (_mr == null)
            {
                var go = new GameObject("RoofShade") { layer = 2 };
                go.transform.SetParent(transform, false);
                CoolingUnit.NotFloor(go);
                _mesh = new Mesh { name = "RoofShade", indexFormat = IndexFormat.UInt32 };
                go.AddComponent<MeshFilter>().sharedMesh = _mesh;
                _mr = go.AddComponent<MeshRenderer>();
                _mr.sharedMaterial = Resources.Load<Material>("Materials/Roof/RoofSteel");
                _mr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                _mr.receiveShadows = false;
            }

            var grid = roof.Grid; float cs = grid.CellSize; var o = grid.Origin;
            _mr.transform.position = new Vector3(o.x, roof.DeckWorldY, o.z);
            var verts = new List<Vector3>(); var tris = new List<int>();
            for (int x = 0; x < grid.Width; x++)
                for (int y = 0; y < grid.Height; y++)
                {
                    if (!Covered(roof, x, y)) continue;
                    _left.Clear();
                    RoofShadeRules.Cut(new Rect(x * cs, y * cs, cs, cs), _open ? _holes : NoHoles, _left);
                    foreach (var r in _left)
                    {
                        int n = verts.Count;
                        verts.Add(new Vector3(r.xMin, 0f, r.yMin)); verts.Add(new Vector3(r.xMin, 0f, r.yMax));
                        verts.Add(new Vector3(r.xMax, 0f, r.yMax)); verts.Add(new Vector3(r.xMax, 0f, r.yMin));
                        tris.Add(n); tris.Add(n + 1); tris.Add(n + 2); tris.Add(n); tris.Add(n + 2); tris.Add(n + 3);
                        tris.Add(n); tris.Add(n + 2); tris.Add(n + 1); tris.Add(n); tris.Add(n + 3); tris.Add(n + 2);   // and from below
                    }
                }
            _mesh.Clear();
            _mesh.SetVertices(verts);
            _mesh.SetTriangles(tris, 0);
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
            _mr.enabled = verts.Count > 0;
        }

        // The deck, and the wall squares around it, so that no sun gets in through the parapet.
        static bool Covered(RoofService roof, int x, int y)
        {
            if (roof.HasRoofAt(new Vector2Int(x, y))) return true;
            if (!roof.HasWallAt(new Vector2Int(x, y))) return false;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (roof.HasRoofAt(new Vector2Int(x + dx, y + dy))) return true;
            return false;
        }

        void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_underMesh != null) Destroy(_underMesh);
        }
    }
}
