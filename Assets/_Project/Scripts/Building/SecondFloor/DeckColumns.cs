using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

/// <summary>
/// The concrete columns that carry the second floor (2026-12-24): yellow up to five feet, white above. Worked out from the deck and from what
/// stands under it, never saved: put something on a column's square and the column moves over. People and machines go round them, clicks go
/// through them. Drawn from both floors, because they stand on the ground.
/// </summary>
public class DeckColumns : MonoBehaviour
{
    const float Often = 1f, Chamfer = 0.05f, BaseWidth = 0.6f, BaseHeight = 0.08f, Texture = 1.5f;

    static readonly Dictionary<Vector2Int, Vector3> s_standing = new();   // square -> foot of its column
    Dictionary<Vector2Int, Vector2Int> _placed = new();
    readonly List<NavMeshObstacle> _solid = new();
    readonly HashSet<Vector2Int> _keepClear = new();
    readonly List<Vector3> _v = new(), _n = new();
    readonly List<Vector2> _uv = new();
    readonly List<int> _yellow = new(), _white = new(), _bare = new();
    MeshFilter _look;
    float _next;
    bool _dirty;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => s_standing.Clear();

    void Awake()
    {
        var go = new GameObject("Columns");
        go.transform.SetParent(transform, false);
        _look = go.AddComponent<MeshFilter>();
        go.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;
        go.AddComponent<MeshRenderer>().sharedMaterials = new[]
        {
            Resources.Load<Material>("SecondFloor/ColumnYellow"), Resources.Load<Material>("SecondFloor/ColumnWhite"), Resources.Load<Material>("SecondFloor/ColumnConcrete")
        };
        SecondFloor.Changed += MarkDirty;
    }

    void OnDestroy() => SecondFloor.Changed -= MarkDirty;
    void MarkDirty() => _dirty = true;

    void LateUpdate()
    {
        if (!_dirty && (Time.unscaledTime < _next || !SecondFloor.Exists)) return;
        _dirty = false;
        _next = Time.unscaledTime + Often;   // things under the deck come and go without telling us
        CollectKeepClear();
        var now = DeckColumnRules.Place(SecondFloor.Deck, Free);
        if (Same(now)) return;
        _placed = now;
        Build();
    }

    bool Same(Dictionary<Vector2Int, Vector2Int> now)
    {
        if (now.Count != _placed.Count) return false;
        foreach (var (c, push) in now) if (!_placed.TryGetValue(c, out var old) || old != push) return false;
        return true;
    }

    // ── where one may stand ──────────────────────────────────────────

    // Ways in and out: the foot of a stair, and in front of a door.
    void CollectKeepClear()
    {
        _keepClear.Clear();
        foreach (var s in SecondFloorStair.All)
            if (s.Placed.data != null) _keepClear.UnionWith(s.Foot);
        foreach (var r in RoomService.All)
            if (r.level == 0 && r.pieces.Find(p => RoomRules.IsDoor(p.id)) is { } door) 
                foreach (var d in RoomRules.DoorCells((RoomType)r.type, r.Rect, door.Cell)) _keepClear.Add(RoomRules.Outside(r.Rect, d));
    }

    bool Free(Vector2Int c)
    {
        var grid = SceneLookup.Grid;
        if (grid == null || _keepClear.Contains(c) || DockApron.ContainsCell(c) || !SecondFloor.IsBareFloor(c) || BesideDoor(grid, c) || InAisle(grid, c)) return false;
        return PalletJackParkingSpot.StationWithin(grid.GetCellCenter(c), grid.CellSize * 2f) == null;
    }

    static bool BesideDoor(PlacementGrid grid, Vector2Int c)
    {
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                if (Has(grid, c + new Vector2Int(x, y), d => d.objName != null && d.objName.Contains("Door"))) return true;
        return false;
    }

    // Machines need the whole width between two racks.
    static bool InAisle(PlacementGrid grid, Vector2Int c) => Between(grid, c, Vector2Int.right) || Between(grid, c, Vector2Int.up);

    static bool Between(PlacementGrid grid, Vector2Int c, Vector2Int way)
    {
        bool Rack(int sign)
        {
            for (int i = 1; i <= 4; i++) if (Has(grid, c + way * (i * sign), d => d.category == "Racking")) return true;
            return false;
        }
        return Rack(1) && Rack(-1);
    }

    static bool Has(PlacementGrid grid, Vector2Int c, System.Predicate<ObjDataSO> wanted)
    {
        var list = grid.GetObjectsInCell(c);
        if (list == null) return false;
        foreach (var e in list) if (!e.isBuffer && e.data != null && e.instance != null && e.instance.activeSelf && wanted(e.data)) return true;
        return false;
    }

    /// <summary>Is this point inside a column? For machines, whose scripted moves do not look at the NavMesh.</summary>
    public static bool Covers(Vector3 p, PlacementGrid grid)
    {
        if (s_standing.Count == 0 || !s_standing.TryGetValue(grid.WorldToCell(p), out var foot)) return false;
        const float half = DeckColumnRules.Width * 0.5f;
        return p.y < SecondFloor.HeadHeight && Mathf.Abs(p.x - foot.x) <= half && Mathf.Abs(p.z - foot.z) <= half;
    }

    // ── the picture ──────────────────────────────────────────────────

    void Build()
    {
        s_standing.Clear();
        var grid = SceneLookup.Grid;
        int n = 0;
        if (grid != null)
            foreach (var (c, push) in _placed)
            {
                // The foot plate ends just inside the deck's edge.
                float shift = grid.CellSize * 0.5f - BaseWidth * 0.5f - 0.02f;
                var foot = grid.GetCellCenter(c) + new Vector3(push.x, 0f, push.y) * shift;
                foot.y = SecondFloor.GroundTop;
                s_standing[c] = foot;
                float top = SecondFloorRules.Rise - SecondFloorRules.Thickness;
                Prism(foot, BaseWidth, 0f, BaseHeight, _bare, true);
                Prism(foot, DeckColumnRules.Width, BaseHeight, DeckColumnRules.YellowTop, _yellow, false);
                Prism(foot, DeckColumnRules.Width, DeckColumnRules.YellowTop, top, _white, true);
                Block(n++, foot);
            }
        for (; n < _solid.Count; n++) _solid[n].gameObject.SetActive(false);

        // A new mesh every time: one that gets more materials after it was first drawn keeps being drawn the old way.
        if (_look.sharedMesh != null) Destroy(_look.sharedMesh);
        var mesh = new Mesh { name = "DeckColumns", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(_v); mesh.SetNormals(_n); mesh.SetUVs(0, _uv);
        mesh.subMeshCount = 3;
        mesh.SetTriangles(_yellow, 0); mesh.SetTriangles(_white, 1); mesh.SetTriangles(_bare, 2);
        mesh.RecalculateBounds();
        _look.sharedMesh = mesh;
        _v.Clear(); _n.Clear(); _uv.Clear(); _yellow.Clear(); _white.Clear(); _bare.Clear();
    }

    // Low, so it does not cut a hole in the floor above.
    void Block(int i, Vector3 foot)
    {
        if (i == _solid.Count)
        {
            var go = new GameObject("ColumnSolid");
            go.transform.SetParent(transform, false);
            var o = go.AddComponent<NavMeshObstacle>();
            o.shape = NavMeshObstacleShape.Box;
            o.size = new Vector3(DeckColumnRules.Width, 1.5f, DeckColumnRules.Width);
            o.center = Vector3.up * 0.75f;
            o.carving = true;
            _solid.Add(o);
        }
        _solid[i].transform.position = foot;
        _solid[i].gameObject.SetActive(true);
    }

    /// <summary>A square post with its four edges cut off, from one height to another above the foot.</summary>
    void Prism(Vector3 foot, float width, float from, float to, List<int> tris, bool lid)
    {
        float h = width * 0.5f, k = h - Chamfer;
        // Clockwise seen from above.
        var ring = new[] { new Vector2(-k, h), new Vector2(k, h), new Vector2(h, k), new Vector2(h, -k), new Vector2(k, -h), new Vector2(-k, -h), new Vector2(-h, -k), new Vector2(-h, k) };
        float along = foot.x * 0.37f + foot.z * 0.61f;   // no two columns show the same piece of concrete
        for (int i = 0; i < 8; i++)
        {
            Vector2 a = ring[i], b = ring[(i + 1) % 8], d = b - a;
            var normal = new Vector3(-d.y, 0f, d.x).normalized;
            int at = _v.Count;
            _v.Add(foot + new Vector3(a.x, from, a.y)); _v.Add(foot + new Vector3(a.x, to, a.y));
            _v.Add(foot + new Vector3(b.x, to, b.y)); _v.Add(foot + new Vector3(b.x, from, b.y));
            for (int j = 0; j < 4; j++) _n.Add(normal);
            float end = along + d.magnitude;
            _uv.Add(new Vector2(along, from) / Texture); _uv.Add(new Vector2(along, to) / Texture);
            _uv.Add(new Vector2(end, to) / Texture); _uv.Add(new Vector2(end, from) / Texture);
            along = end;
            tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2);
        }
        if (!lid) return;
        int first = _v.Count;
        foreach (var p in ring) { _v.Add(foot + new Vector3(p.x, to, p.y)); _n.Add(Vector3.up); _uv.Add(p / Texture); }
        for (int i = 2; i < 8; i++) { tris.Add(first); tris.Add(first + i - 1); tris.Add(first + i); }
    }
}
