using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>The second floor's edge: a steel beam under it and a yellow railing on it, open where a stair arrives. Worked out from the deck
/// squares whenever they change, never saved, and no part of it can be clicked or walked on.</summary>
public class DeckLook : MonoBehaviour
{
    const float RailTop = 1.05f, RailMiddle = 0.55f, Bar = 0.05f, Post = 0.06f, BeamDepth = 0.2f;

    MeshRenderer _rails, _beams;
    readonly List<Vector3> _v = new(), _n = new();
    readonly List<int> _t = new();
    bool _shown = true;

    static readonly Vector2Int[] Sides = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    void Awake()
    {
        _rails = Part("Railings", "SecondFloor/DeckRail");
        _beams = Part("Beams", "SecondFloor/DeckBeam");
        SecondFloor.Changed += Rebuild;
    }

    void OnDestroy() => SecondFloor.Changed -= Rebuild;

    MeshRenderer Part(string name, string material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        go.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = Resources.Load<Material>(material);
        return r;
    }

    void LateUpdate()
    {
        if (_shown == FloorView.DeckShown) return;
        _shown = FloorView.DeckShown;
        _rails.forceRenderingOff = _beams.forceRenderingOff = !_shown;
    }

    void Rebuild()
    {
        var grid = SceneLookup.Upper;
        float cell = grid != null ? grid.CellSize : 1f, half = cell * 0.5f;

        var posts = new HashSet<Vector2Int>();
        if (grid != null)
            foreach (var (c, side) in SecondFloorRules.Railings(SecondFloor.Deck, SecondFloor.Exits, SecondFloor.StairCells))
            {
                Vector3 outward = new(side.x, 0f, side.y), along = new(side.y, 0f, -side.x);
                var mid = Surface(grid, c) + outward * (half - Post * 0.5f);
                Vector3 size = new Vector3(Mathf.Abs(along.x), 0f, Mathf.Abs(along.z)) * cell + new Vector3(Mathf.Abs(outward.x), 0f, Mathf.Abs(outward.z)) * Bar;
                Box(mid + Vector3.up * (RailTop - Bar * 0.5f), size + Vector3.up * Bar);
                Box(mid + Vector3.up * RailMiddle, size + Vector3.up * Bar);
                Box(mid + Vector3.up * 0.07f, size + Vector3.up * 0.14f - new Vector3(Mathf.Abs(outward.x), 0f, Mathf.Abs(outward.z)) * 0.03f);
                foreach (float end in new[] { -1f, 1f })
                {
                    // Named after the corner of the square, so two sides that meet there share one post.
                    var corner = c * 2 + side + new Vector2Int(Mathf.RoundToInt(along.x * end), Mathf.RoundToInt(along.z * end));
                    var foot = Surface(grid, c) + (outward + along * end) * half - outward * (Post * 0.5f);
                    if (posts.Add(corner)) Box(foot + Vector3.up * (RailTop * 0.5f), new Vector3(Post, RailTop, Post));
                }
            }
        Fill(_rails);

        if (grid != null)
            foreach (var c in SecondFloor.Deck)
                foreach (var side in Sides)
                {
                    if (SecondFloor.Deck.Contains(c + side)) continue;
                    var at = Surface(grid, c) + new Vector3(side.x, 0f, side.y) * (half - 0.08f) + Vector3.down * (SecondFloorRules.Thickness + BeamDepth * 0.5f);
                    Box(at, new Vector3(side.x != 0 ? 0.16f : cell, BeamDepth, side.y != 0 ? 0.16f : cell));
                }
        Fill(_beams);
    }

    static Vector3 Surface(PlacementGrid grid, Vector2Int c) { var p = grid.GetCellCenter(c); p.y = SecondFloor.Top; return p; }

    void Box(Vector3 at, Vector3 size)
    {
        var h = size * 0.5f;
        for (int axis = 0; axis < 3; axis++)
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 n = default, a = default, b = default;
                n[axis] = s; a[(axis + 1) % 3] = 1f; b[(axis + 2) % 3] = 1f;
                if (s < 0) (a, b) = (b, a);
                int i = _v.Count;
                var mid = at + Vector3.Scale(n, h); a = Vector3.Scale(a, h); b = Vector3.Scale(b, h);
                _v.Add(mid - a - b); _v.Add(mid + a - b); _v.Add(mid + a + b); _v.Add(mid - a + b);
                for (int k = 0; k < 4; k++) _n.Add(n);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }
    }

    void Fill(MeshRenderer r)
    {
        var mesh = r.GetComponent<MeshFilter>().sharedMesh;
        mesh.Clear();
        mesh.SetVertices(_v); mesh.SetNormals(_n); mesh.SetTriangles(_t, 0);
        mesh.RecalculateBounds();
        _v.Clear(); _n.Clear(); _t.Clear();
    }
}
