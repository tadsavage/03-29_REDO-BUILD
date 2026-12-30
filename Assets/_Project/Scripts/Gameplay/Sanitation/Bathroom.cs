using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One drag-out bathroom that works (2026-12-24): its toilets, sinks and attendant, and the tiles on its walls and floor. Made and re-made by
/// <see cref="RoomService.Bind"/>; the pieces themselves are ordinary placed objects. Who uses it is up to <see cref="BathroomService"/>.
/// </summary>
public class Bathroom : MonoBehaviour
{
    public static readonly List<Bathroom> All = new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    public string RoomId { get; private set; }
    public BathroomTier Tier { get; private set; }
    public readonly List<BathroomStall> Stalls = new();
    public readonly List<BathroomSink> Sinks = new();
    public readonly List<BathroomUrinal> Urinals = new();
    public BathroomStand Stand { get; private set; }
    public Vector3 Out { get; private set; }        // the way out through the door
    public Vector3 DoorOutside { get; private set; }
    public Vector3 Middle { get; private set; }

    private const float WallHalf = 0.16f, TileTop = 1.95f;   // the tiles stay under the top of a lowered wall
    private GameObject _shell;

    private void OnEnable() => All.Add(this);
    private void OnDisable() => All.Remove(this);

    public static Bathroom Of(string room) { foreach (var b in All) if (b != null && b.RoomId == room) return b; return null; }

    /// <summary>The bathroom somebody at this spot is in, or null.</summary>
    public static Bathroom At(Vector3 at)
    {
        foreach (var b in All)
            if (b != null && at.x > b._low.x && at.x < b._high.x && at.z > b._low.z && at.z < b._high.z && Mathf.Abs(at.y - b.Middle.y) < 1.5f) return b;
        return null;
    }
    private Vector3 _low, _high;

    public BathroomStall StallAt(Vector2Int cell) { foreach (var s in Stalls) if (s != null && s.Cell == cell) return s; return null; }

    /// <summary>A toilet nobody is on and that works, nearest the door.</summary>
    public BathroomStall FreeStall()
    {
        BathroomStall best = null; float least = float.MaxValue;
        foreach (var s in Stalls)
        {
            if (s == null || s.Broken || s.User != null || s.Boss) continue;
            float d = (s.StandPoint - DoorOutside).sqrMagnitude;
            if (d < least) { least = d; best = s; }
        }
        return best;
    }
    public bool AnyWorking { get { foreach (var s in Stalls) if (s != null && !s.Broken) return true; return false; } }
    public BathroomSink FreeSink(Vector3 near)
    {
        BathroomSink best = null; float least = float.MaxValue;
        foreach (var s in Sinks)
        {
            if (s == null || s.User != null || s.Boss) continue;
            float d = (s.StandPoint - near).sqrMagnitude;
            if (d < least) { least = d; best = s; }
        }
        return best;
    }

    public void Close()
    {
        BathroomService.Closed(this);
        MessService.RoomGone(RoomId);
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    public int Level { get; private set; }

    public void Bind(RoomRecord room, BathroomTier tier, PlacementGrid grid)
    {
        RoomId = room.id; Tier = tier; Level = room.level;
        name = "RoomBath " + tier;
        Stalls.Clear(); Sinks.Clear(); Stand = null;
        var rect = room.Rect;
        var door = room.pieces.Find(p => RoomRules.IsDoor(p.id));
        if (door == null) return;
        var inside = RoomRules.Inside(rect, door.Cell); var outside = RoomRules.Outside(rect, door.Cell);
        float floor = grid.GetCellCenter(inside).y + PlacementFinalizer.GetFloorTopY(grid, inside);
        Vector3 At(Vector2Int c) { var p = grid.GetCellCenter(c); p.y = floor; return p; }
        DoorOutside = At(outside); Out = (At(outside) - At(inside)).normalized;
        Middle = (At(new Vector2Int(rect.xMin, rect.yMin)) + At(new Vector2Int(rect.xMax - 1, rect.yMax - 1))) * 0.5f;
        transform.position = Middle;
        _low = At(new Vector2Int(rect.xMin, rect.yMin)); _high = At(new Vector2Int(rect.xMax - 1, rect.yMax - 1));   // the middle of the walls

        foreach (var p in room.pieces)
        {
            if (RoomRules.IsStructure(p.id) || RoomService.Find(grid, p) is not { } go) continue;
            if (go.TryGetComponent(out BathroomStall stall)) { stall.Cell = p.Cell; Stalls.Add(stall); }
            if (go.TryGetComponent(out BathroomSink sink)) Sinks.Add(sink);
            if (go.TryGetComponent(out BathroomStand stand)) { Stand = stand; stand.Staff(); }
        }
        if (_shell != null) Destroy(_shell);
        _shell = Tiles(rect, door.Cell, grid, At, room.id);
        AddStallGraffiti(_shell.transform);
        HangUrinals(room, rect, door.Cell, grid, At);
        MessService.RoomBound(this);
    }

    private static Material s_suzeMat;

    /// <summary>Somebody took a Sharpie to the left inner wall of the first stall (2026-12-29).</summary>
    private void AddStallGraffiti(Transform parent)
    {
        if (Stalls.Count == 0 || Stalls[0] == null) return;
        if (s_suzeMat == null)
        {
            var tex = Resources.Load<Texture2D>("Bathrooms/BigSuzeeeeGraffiti");
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (tex == null || sh == null) return;
            s_suzeMat = new Material(sh) { name = "BigSuzeeeeGraffiti" };
            s_suzeMat.SetTexture("_BaseMap", tex);
            s_suzeMat.SetColor("_BaseColor", Color.white);
            s_suzeMat.SetFloat("_Surface", 1f);
            s_suzeMat.SetFloat("_Blend", 0f);
            s_suzeMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            s_suzeMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            s_suzeMat.SetInt("_ZWrite", 0);
            s_suzeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            s_suzeMat.renderQueue = 3000;
        }
        var stall = Stalls[0].transform;
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "BigSuzeeeeGraffiti";
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(parent, true);
        // Inner left partition face of Bath*Stall is x = -0.522; sit 8 mm proud facing +X inward.
        go.transform.SetPositionAndRotation(
            stall.TransformPoint(new Vector3(-0.514f, 1.28f, -0.15f)),
            stall.rotation * Quaternion.Euler(0f, -90f, 0f));
        go.transform.localScale = new Vector3(0.62f, 0.62f, 1f);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = s_suzeMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    /// <summary>Urinals come with the room, on wall squares that are still free: one in a dingy bathroom, two in the others.</summary>
    private void HangUrinals(RoomRecord room, RectInt rect, Vector2Int door, PlacementGrid grid, System.Func<Vector2Int, Vector3> at)
    {
        foreach (var u in Urinals) if (u != null) { u.gameObject.SetActive(false); Destroy(u.gameObject); }
        Urinals.Clear();
        var taken = new HashSet<Vector2Int>();
        foreach (var p in room.pieces) if (!RoomRules.IsStructure(p.id)) taken.UnionWith(RoomRules.Cells(p.id, p.Cell, p.rot));
        foreach (var (cell, turns) in BathroomUrinal.Places(rect, door, (RoomType)room.type, taken.Contains, Tier == BathroomTier.Dingy ? 1 : 2))
            Urinals.Add(BathroomUrinal.Make(transform, at(cell), turns, Tier));
    }

    // ── tiles ─────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A skin on the inside of the walls and on the floor. It only faces inward, so from outside you still look into the room.</summary>
    private GameObject Tiles(RectInt rect, Vector2Int door, PlacementGrid grid, System.Func<Vector2Int, Vector3> at, string seed)
    {
        var root = new GameObject("Tiles");
        root.transform.SetParent(transform, true);
        root.transform.position = Vector3.zero;
        var wall = new Skin(); var floor = new Skin(); var paint = new Skin();
        var rng = new System.Random(ModularAvatarAssembler.StableSeed(seed));
        float cell = grid.CellSize, lift = 0.012f;
        foreach (var c in rect.allPositionsWithin)
        {
            if (RoomRules.IsWall(rect, c)) continue;
            var mid = at(c);
            // The floor runs on under the walls' faces: up to 0.5 m past the last square.
            float reach = cell * 0.5f, more = cell - WallHalf - 0.005f;
            float x0 = -(RoomRules.IsWall(rect, c + Vector2Int.left) ? more : reach), x1 = RoomRules.IsWall(rect, c + Vector2Int.right) ? more : reach;
            float z0 = -(RoomRules.IsWall(rect, c + Vector2Int.down) ? more : reach), z1 = RoomRules.IsWall(rect, c + Vector2Int.up) ? more : reach;
            floor.Quad(mid + new Vector3(x0, lift, z0), mid + new Vector3(x0, lift, z1), mid + new Vector3(x1, lift, z1), mid + new Vector3(x1, lift, z0), Vector3.up,
                       p => new Vector2(p.x, p.z));
            for (int t = 0; t < 4; t++)
            {
                var step = RoomRules.Front(t);
                var w = c + step;
                if (!RoomRules.IsWall(rect, w) || w == door) continue;
                var toWall = new Vector3(step.x, 0f, step.y); var side = new Vector3(step.y, 0f, -step.x);   // side = to the right, looking at the wall
                var foot = mid + toWall * more;
                float left = RoomRules.IsWall(rect, c - new Vector2Int(step.y, -step.x)) ? more : reach, right = RoomRules.IsWall(rect, c + new Vector2Int(step.y, -step.x)) ? more : reach;
                var up = Vector3.up * TileTop;
                Vector2 Uv(Vector3 p) => new(Vector3.Dot(p, side), p.y - mid.y);
                wall.Quad(foot - side * left, foot - side * left + up, foot + side * right + up, foot + side * right, -toWall, Uv);
                if (IsGlass(grid, w))   // it shares an office's glass wall: nobody looks in
                {
                    var far = foot + toWall * (2f * WallHalf + 0.01f);
                    wall.Quad(far + side * right, far + side * right + up, far - side * left + up, far - side * left, toWall, Uv);
                }
                if (Tier == BathroomTier.Dingy && rng.NextDouble() < 0.6)
                {
                    float s = 0.55f + (float)rng.NextDouble() * 0.4f, h = 0.7f + (float)rng.NextDouble() * 0.35f;
                    int pick = rng.Next(16);
                    var corner = new Vector2(pick % 4 * 0.25f, pick / 4 * 0.25f);
                    var o = foot - toWall * 0.006f + Vector3.up * h + side * ((float)rng.NextDouble() - 0.5f) * 0.4f;
                    Vector3 a = o - side * s / 2, b = a + Vector3.up * s, d = o + side * s / 2;
                    paint.Quad(a, b, d + Vector3.up * s, d, -toWall, p => corner + 0.25f * new Vector2(Vector3.Dot(p - a, side) / s, (p.y - a.y) / s));
                }
            }
        }
        wall.Make(root.transform, "WallTiles", Resources.Load<Material>("Bathrooms/Wall" + Tier));
        floor.Make(root.transform, "FloorTiles", Resources.Load<Material>("Bathrooms/Floor" + Tier));
        paint.Make(root.transform, "Graffiti", Resources.Load<Material>("Bathrooms/Graffiti"));
        return root;
    }

    private static bool IsGlass(PlacementGrid grid, Vector2Int c)
    {
        var list = grid.GetObjectsInCell(c);
        if (list != null)
            foreach (var e in list)
                if (e.instance != null && e.data != null && (e.data.id == RoomRules.WallId || e.data.id == RoomRules.TeeId || e.data.id == RoomRules.CornerId
                    || (RoomRules.IsDoor(e.data.id) && e.data.id < RoomRules.BathDoorId))) return true;
        return false;
    }

    private sealed class Skin
    {
        private readonly List<Vector3> _v = new(), _n = new(); private readonly List<Vector2> _uv = new(); private readonly List<int> _t = new();
        /// <summary>Corners clockwise as seen from the side it faces.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, System.Func<Vector3, Vector2> uv)
        {
            int i = _v.Count;
            foreach (var p in new[] { a, b, c, d }) { _v.Add(p); _n.Add(n); _uv.Add(uv(p)); }
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f;
            _t.AddRange(flip ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        public void Make(Transform parent, string name, Material m)
        {
            if (_v.Count == 0 || m == null) return;
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(OwnMesh));
            go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = "Bathroom" + name };
            mesh.SetVertices(_v); mesh.SetNormals(_n); mesh.SetUVs(0, _uv); mesh.SetTriangles(_t, 0); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}

/// <summary>A mesh made at runtime that goes with its object.</summary>
public class OwnMesh : MonoBehaviour
{
    private void OnDestroy() { if (TryGetComponent(out MeshFilter f) && f.sharedMesh != null) Destroy(f.sharedMesh); }
}
