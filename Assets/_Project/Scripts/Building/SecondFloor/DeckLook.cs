using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>The second floor's edge: a steel beam under it and a yellow railing on it, open where a stair arrives. Against a wall that runs up
/// past it there is neither: only floor, up to that wall. Worked out from the deck squares and the walls, never saved, and no part of it can be
/// clicked or walked on.</summary>
public class DeckLook : MonoBehaviour
{
    const float RailTop = 1.05f, RailMiddle = 0.55f, Bar = 0.05f, Post = 0.06f, BeamDepth = 0.2f;

    MeshRenderer _rails, _beams;
    readonly List<Vector3> _v = new(), _n = new();
    readonly List<int> _t = new();
    static readonly Dictionary<int, Mesh> s_floors = new();
    bool _shown = true;
    int _walls = -1;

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
        // The roof counts every change to the building's walls.
        var roof = GameCore.Building.Roof.RoofService.Instance;
        if (roof != null && roof.Version != _walls) { _walls = roof.Version; SecondFloor.WallsChanged(); if (SecondFloor.Exists) RoomService.FitHeights(); }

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
            foreach (var (c, side) in SecondFloorRules.Railings(SecondFloor.Deck, SecondFloor.Exits, SecondFloor.StairCells, SecondFloor.Walled, SecondFloor.Beside))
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
            foreach (var (c, side) in SecondFloorRules.OpenSides(SecondFloor.Deck, SecondFloor.Walled, SecondFloor.Beside))
                {
                    var at = Surface(grid, c) + new Vector3(side.x, 0f, side.y) * (half - 0.08f) + Vector3.down * (SecondFloorRules.Thickness + BeamDepth * 0.5f);
                    Box(at, new Vector3(side.x != 0 ? 0.16f : cell, BeamDepth, side.y != 0 ? 0.16f : cell));
                }
        Fill(_beams);
        if (grid != null) CutFloors(grid);
    }

    // ── the floor itself ─────────────────────────────────────────────

    static void CutFloors(PlacementGrid grid)
    {
        foreach (var c in SecondFloor.Deck)
        {
            int quarters = SecondFloorRules.FloorQuarters(c, SecondFloor.Deck, SecondFloor.Walled, SecondFloor.Beside, SecondFloor.Outdoors);
            foreach (var e in grid.GetObjectsInCell(c))
            {
                if (e.data == null || e.data.id != SecondFloorRules.DeckId || e.instance == null || !e.instance.TryGetComponent<MeshFilter>(out var filter)) continue;
                var mesh = quarters == SecondFloorRules.WholeSquare ? e.data.prefab.GetComponent<MeshFilter>().sharedMesh : Floor(quarters, grid.CellSize);
                if (filter.sharedMesh != mesh) filter.sharedMesh = mesh;
            }
        }
    }

    /// <summary>A deck square made of these quarters, painted like the whole one: its panel on top, plain steel on the sides and below.</summary>
    static Mesh Floor(int quarters, float cell)
    {
        if (s_floors.TryGetValue(quarters, out var made) && made != null) return made;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        float half = cell * 0.5f, top = SecondFloorRules.Thickness * 0.5f;

        // Corners clockwise, seen from the side the normal points to.
        void Face(Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(normal); uv.Add(new Vector2(k == 0 || k == 3 ? 0.65f : 0.85f, k < 2 ? 0.6f : 0.4f)); }
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        bool Has(int x, int y) => x >= -1 && x <= 2 && y >= -1 && y <= 2 && (quarters & SecondFloorRules.Quarter(x, y)) != 0;
        for (int x = -1; x <= 2; x++)
            for (int y = -1; y <= 2; y++)
            {
                if (!Has(x, y)) continue;
                float x0 = (x - 1) * half, x1 = x * half, z0 = (y - 1) * half, z1 = y * half;
                int first = v.Count;
                Face(Vector3.up, new(x0, top, z1), new(x1, top, z1), new(x1, top, z0), new(x0, top, z0));
                // The panel's picture runs on from square to square.
                float u0 = 0.02f + ((x + 2) % 2) * 0.23f, u1 = u0 + 0.23f, w0 = 0.97f - ((y + 2) % 2) * 0.47f, w1 = w0 - 0.47f;
                uv[first] = new(u0, w1); uv[first + 1] = new(u1, w1); uv[first + 2] = new(u1, w0); uv[first + 3] = new(u0, w0);
                Face(Vector3.down, new(x0, -top, z0), new(x1, -top, z0), new(x1, -top, z1), new(x0, -top, z1));
                if (!Has(x + 1, y)) Face(Vector3.right, new(x1, top, z0), new(x1, top, z1), new(x1, -top, z1), new(x1, -top, z0));
                if (!Has(x - 1, y)) Face(Vector3.left, new(x0, top, z1), new(x0, top, z0), new(x0, -top, z0), new(x0, -top, z1));
                if (!Has(x, y + 1)) Face(Vector3.forward, new(x1, top, z1), new(x0, top, z1), new(x0, -top, z1), new(x1, -top, z1));
                if (!Has(x, y - 1)) Face(Vector3.back, new(x0, top, z0), new(x1, top, z0), new(x1, -top, z0), new(x0, -top, z0));
            }
        var mesh = new Mesh { name = "Deck " + quarters };
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();
        return s_floors[quarters] = mesh;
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
