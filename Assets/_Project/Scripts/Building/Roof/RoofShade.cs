using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameCore.Building.Roof
{
    /// <summary>
    /// What keeps the sun out of the building (2026-12-25): one flat mesh at deck height that is only ever a shadow. It is apart from the
    /// drawn roof, so the inside stays roofed while the roof is see-through, switched off or left out of the view. Skylights cut openings in
    /// it, and the real sun comes through those.
    /// </summary>
    public class RoofShade : MonoBehaviour
    {
        MeshRenderer _mr;
        Mesh _mesh;
        int _roofVersion = -1, _holeHash;
        float _next;
        readonly List<Rect> _holes = new(), _left = new();

        void LateUpdate()
        {
            var roof = RoofService.Instance;
            if (roof == null || !roof.Built || roof.Grid == null) return;
            bool look = roof.Version != _roofVersion;
            if (!look && Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;

            _holes.Clear();
            Skylights.Openings(_holes);
            int hash = 17;
            foreach (var h in _holes) hash = hash * 31 + h.GetHashCode();
            if (!look && hash == _holeHash) return;
            _roofVersion = roof.Version; _holeHash = hash;
            Build(roof);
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
                    RoofShadeRules.Cut(new Rect(x * cs, y * cs, cs, cs), _holes, _left);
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
        }
    }
}
