using System.Collections.Generic;
using GameCore.Building.Roof;
using UnityEngine;

/// <summary>
/// A name plate over the door of every room and a dingy billboard on the inside of every wall longer than 30 squares (Mr Savage, 2027-01-02):
/// safety, theft, bad motivation. Worked out from what stands there, never saved and free. They hang on the wall piece itself, so they move, sink
/// and go with it. Rules: <see cref="SignRules"/>. Pictures: python Art/Tools/wall_signs.py.
/// </summary>
public class WallSigns : MonoBehaviour
{
    /// <summary>The name of a sign's own pieces: the rust painter (TugLook) leaves them alone, they are dirty enough.</summary>
    public const string Part = "WallSignPart";
    private const float WallFace = 0.16f;                    // half a wall's thickness between its foot and its top ledge (0.9 to 7.0 m)
    private const float BoardHigh = 5.45f, BoardTall = 2.55f; // middle of a billboard over the floor, and its height
    private static readonly Color Frame = new(0.30f, 0.20f, 0.14f);

    private static readonly Color Bright = new(1.3f, 1.3f, 1.3f);   // Good and Ultra darken the finished picture, and it is dim up there

    private sealed class Board { public GameObject Go; public Renderer Wall; public Renderer[] Mine; }

    private static WallSigns s_instance;
    private static Material s_frame;
    private static readonly Dictionary<string, Material> s_pictures = new();
    private readonly Dictionary<string, Transform> _rooms = new();
    private readonly Dictionary<string, Board> _boards = new();
    private readonly Dictionary<Vector2Int, PlacedObject> _plain = new();
    private float _next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_frame = null; s_pictures.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("WallSigns");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<WallSigns>();
    }

    private void Update()
    {
        if (Time.unscaledTime < _next || PlacementSystem.IsLoading || RoomDropIn.Playing) return;
        _next = Time.unscaledTime + 2f;
        Rooms();
        Boards();
    }

    /// <summary>A billboard is not shown where its wall is see-through, or once it has sunk into the floor with the lowered walls.</summary>
    private void LateUpdate()
    {
        foreach (var b in _boards.Values)
        {
            if (b.Go == null || b.Wall == null) continue;
            var m = b.Wall.sharedMaterial;
            bool show = b.Wall.enabled && !b.Wall.forceRenderingOff && m != null && m.renderQueue <= 2500 && b.Go.transform.position.y > 1.5f;
            foreach (var r in b.Mine) if (r != null && r.forceRenderingOff == show) r.forceRenderingOff = !show;
        }
    }

    // ---- name plates ----

    private void Rooms()
    {
        foreach (var id in new List<string>(_rooms.Keys))
            if (_rooms[id] == null || RoomService.Get(id) == null || !_rooms[id].gameObject.activeInHierarchy) { if (_rooms[id] != null) Destroy(_rooms[id].gameObject); _rooms.Remove(id); }
        bool upstairs = false;
        foreach (var r in RoomService.All)
        {
            if (_rooms.ContainsKey(r.id)) continue;
            var sign = OverDoor(r);
            if (sign == null) continue;
            _rooms[r.id] = sign; upstairs |= r.level == 1;
        }
        if (upstairs) FloorView.Refresh();   // from the ground view nothing of the second floor is drawn, its signs neither
    }

    private static Transform OverDoor(RoomRecord r)
    {
        var grid = SceneLookup.On(r.level);
        if (grid == null) return null;
        RoomRecord.Piece door = null;
        foreach (var p in r.pieces) if (RoomRules.IsDoor(p.id)) door = p;
        var wall = door != null ? RoomService.Find(grid, door) : null;
        if (wall == null || !wall.gameObject.activeInHierarchy) return null;
        var outward = door.x == r.x ? Vector3.left : door.x == r.x + r.w - 1 ? Vector3.right : door.y == r.y ? Vector3.back : Vector3.forward;
        var type = (RoomType)r.type;
        // Over the door frame; a bathroom already has its little toilet sign there; the shop's shutter is 4.2 m high and three squares wide.
        (float high, float wide) = type == RoomType.MaintenanceShop ? (4.95f, 2.9f) : RoomRules.TierOf(type) != null ? (3.0f, 1.7f) : (2.6f, 1.7f);
        var dir = wall.transform.InverseTransformDirection(outward);
        return Make(wall.transform, "RoomSign", dir * (WallFace + 0.05f) + Vector3.up * high, dir, wide, wide / 3.5f, 0.03f, SignRules.RoomPicture(type)).transform;
    }

    // ---- billboards ----

    private void Boards()
    {
        var roof = RoofService.Instance;
        var want = new Dictionary<string, (PlacedObject wall, SignRules.Run run, int side, string poster)>();
        if (roof != null && roof.Built && roof.Walls != null)
        {
            _plain.Clear();
            foreach (var po in PlacedObjectRegistry.All)
                if (po != null && po.data != null && po.level == 0 && po.data.id == TugWarehousePlan.Wall && po.gameObject.activeInHierarchy) _plain[new Vector2Int(po.gridX, po.gridY)] = po;
            var hanging = new List<string>();
            foreach (var run in SignRules.LongRuns(roof.Walls))
            {
                // Plain wall, with a roof in front of it and not inside an office or a bathroom.
                bool Free(int i, int side) => _plain.ContainsKey(Cell(run, i, 0)) && roof.HasRoofAt(Cell(run, i, side)) && !InRoom(Cell(run, i, side));
                // Racks in front hide it: such a place only when the whole wall is like that.
                bool Seen(int i, int side) { if (!Free(i, side)) return false; for (int k = 1; k <= 3; k++) if (Rack(roof.Grid, Cell(run, i, side * k))) return false; return true; }
                if (!SignRules.Spot(run, Seen, out int first, out int s) && !SignRules.Spot(run, Free, out first, out s)) continue;
                string poster = SignRules.Poster(run, hanging); hanging.Add(poster);
                want[$"{run.AlongX} {run.Line} {first} {s} {poster}"] = (_plain[Cell(run, first + 1, 0)], run, s, poster);
            }
        }
        foreach (var key in new List<string>(_boards.Keys))
        {
            var b = _boards[key];
            if (b.Go != null && want.TryGetValue(key, out var w) && b.Go.transform.parent == w.wall.transform) continue;
            if (b.Go != null) Destroy(b.Go);
            _boards.Remove(key);
        }
        foreach (var (key, w) in want)
        {
            if (_boards.ContainsKey(key)) continue;
            float cell = roof.Grid.CellSize;
            Vector3 along = w.run.AlongX ? Vector3.right : Vector3.forward, outward = (w.run.AlongX ? Vector3.forward : Vector3.right) * w.side;
            var t = w.wall.transform; var dir = t.InverseTransformDirection(outward);
            var at = t.InverseTransformDirection(along) * (cell * 0.5f) + dir * (WallFace + 0.05f) + Vector3.up * BoardHigh;   // the middle of four pieces = half a square past the second
            var go = Make(t, "Billboard " + w.poster, at, dir, cell * SignRules.BoardCells - 0.2f, BoardTall, 0.10f, w.poster);
            _boards[key] = new Board { Go = go, Wall = t.GetComponentInChildren<MeshRenderer>(), Mine = go.GetComponentsInChildren<Renderer>() };
        }
    }

    private static Vector2Int Cell(SignRules.Run run, int i, int side) => run.AlongX ? new Vector2Int(i, run.Line + side) : new Vector2Int(run.Line + side, i);

    private static bool Rack(PlacementGrid grid, Vector2Int cell)
    {
        var here = grid.IsInsideGrid(cell) ? grid.GetObjectsInCell(cell) : null;
        if (here != null) foreach (var e in here) if (!e.isBuffer && e.data != null && e.data.category == "Racking" && (e.instance == null || e.instance.activeInHierarchy)) return true;
        return false;
    }

    private static bool InRoom(Vector2Int cell)
    {
        foreach (var r in RoomService.All) if (r.level == 0 && cell.x >= r.x && cell.y >= r.y && cell.x < r.x + r.w && cell.y < r.y + r.h) return true;
        return false;
    }

    // ---- what they are made of ----

    /// <summary><paramref name="facing"/> = away from the wall, in the parent's own directions.</summary>
    private static GameObject Make(Transform on, string name, Vector3 at, Vector3 facing, float wide, float tall, float thick, string picture)
    {
        var go = new GameObject(name) { layer = on.gameObject.layer };
        CoolingUnit.NotFloor(go);   // nobody walks on it, and it must never close a doorway
        go.transform.SetParent(on, false);
        go.transform.localPosition = at; go.transform.localRotation = Quaternion.LookRotation(-facing);
        void Add(PrimitiveType kind, Vector3 pos, Vector3 size, Material m)
        {
            var p = GameObject.CreatePrimitive(kind); Destroy(p.GetComponent<Collider>());
            p.name = Part; p.layer = go.layer; p.transform.SetParent(go.transform, false); p.transform.localPosition = pos; p.transform.localScale = size;
            var r = p.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        float rim = thick * 0.8f;
        Add(PrimitiveType.Cube, Vector3.zero, new Vector3(wide + rim, tall + rim, thick), FrameMaterial());
        Add(PrimitiveType.Quad, new Vector3(0f, 0f, -thick * 0.5f - 0.004f), new Vector3(wide, tall, 1f), Picture(picture));
        return go;
    }

    private static Material FrameMaterial()
    {
        if (s_frame == null) { s_frame = new Material(Resources.Load<Material>("Fire/SignPlate")) { name = "WallSignFrame" }; s_frame.SetColor("_BaseColor", Frame); }
        return s_frame;
    }

    /// <summary>One material a picture, shared by every sign that shows it.</summary>
    private static Material Picture(string name)
    {
        if (s_pictures.TryGetValue(name, out var m) && m != null) return m;
        var tex = Resources.Load<Texture2D>("Signs/" + name);
        if (tex == null) Debug.LogWarning($"[WallSigns] Resources/Signs/{name} is missing: run python Art/Tools/wall_signs.py");
        m = new Material(Resources.Load<Material>("Fire/NoSmokingSign")) { name = "WallSign " + name };
        m.SetTexture("_BaseMap", tex); m.SetFloat("_Smoothness", 0.05f); m.SetColor("_BaseColor", Bright);
        return s_pictures[name] = m;
    }
}
