using System.Collections.Generic;
using System.Linq;
using GameCore.Building.Roof;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;

/// <summary>
/// Mr Savage's ladder up the outside of the building (2026-12-25): from the ground over the edge onto the roof, for whoever has to work on a cooling unit.
/// Not a grid object, like the cooling units: a wall's square and a side of it. Saved in <see cref="CoolingState"/>.ladders.
/// </summary>
public static class RoofLadders
{
    public const string MoneyLine = "Roof Ladders";
    /// <summary>From the middle of the wall to the rails: half the cap on the wall, and a hand's breadth.</summary>
    public const float RailsOut = 1.13f, StandOut = 0.42f, CapHalf = 0.99f;
    /// <summary>The prefab was made for this height from the ground to the roof.</summary>
    public const float MadeFor = 9.21f;
    const float GraceSeconds = 6f;
    static readonly Vector2Int[] Sides = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

    static readonly Dictionary<int, RoofLadder> s_views = new();
    static readonly Dictionary<int, float> s_since = new();

    public static List<RoofLadderRecord> All => CoolingService.State.ladders;
    public static IEnumerable<RoofLadder> Views => s_views.Values;
    public static RoofLadderRecord Get(int id) => All.Find(l => l.id == id);
    public static RoofLadder ViewOf(int id) => s_views.TryGetValue(id, out var v) ? v : null;
    public static Vector2Int Dir(int side) => Sides[side & 3];

    public static void Clear() { foreach (var v in s_views.Values) if (v != null) Object.Destroy(v.gameObject); s_views.Clear(); s_since.Clear(); }
    public static void Restore() { Clear(); foreach (var l in All) MakeView(l); }

    static void MakeView(RoofLadderRecord l) { var v = RoofLadder.Create(l); if (v != null) s_views[l.id] = v; }

    // ── where it may stand ───────────────────────────────────────────────────────────────────────────────

    public static string Problem(Vector2Int wall, int side, int ignoreId = 0)
    {
        var roof = RoofService.Instance; var grid = roof != null ? roof.Grid : null;
        if (grid == null || !roof.HasWallAt(wall)) return "It goes on an outside wall";
        Vector2Int outer = wall + Dir(side), inner = wall - Dir(side);
        if (!roof.HasRoofAt(inner)) return "There is no roof behind this wall";
        if (roof.HasRoofAt(outer) || roof.HasWallAt(outer) || CoolingService.RoomAt(outer) != null) return "It goes on the outside of the building";
        foreach (var o in grid.GetObjectsInCell(wall) ?? new())
            if (o.data != null && o.data.objName != null && o.data.objName.IndexOf("Door", System.StringComparison.OrdinalIgnoreCase) >= 0) return "Not on a door";
        foreach (var o in grid.GetObjectsInCell(outer) ?? new())
            if (!o.isBuffer && o.instance != null && o.instance.activeInHierarchy && GameCore.Actors.MachineClearance.IsSolidData(o.data)) return "Something is in the way";
        foreach (var l in All) if (l.id != ignoreId && l.x == wall.x && l.y == wall.y) return "There is a ladder here already";
        return null;
    }

    /// <summary>Where the rails stand, turned to the wall, and how much of the made height it needs here.</summary>
    public static (Vector3 at, Quaternion turned, float scale) Pose(Vector2Int wall, int side)
    {
        var roof = RoofService.Instance; var grid = roof.Grid;
        var d = Dir(side); var o = new Vector3(d.x, 0f, d.y);
        var at = grid.GetCellCenter(wall) + o * RailsOut;
        at.y = Mathf.Max(grid.Origin.y, PlacementFinalizer.GetFloorTopY(grid, wall + d));
        return (at, Quaternion.LookRotation(-o), (roof.DeckWorldY - at.y) / MadeFor);
    }

    public static float CapY => RoofService.Instance.DeckWorldY + 1.18f;

    /// <summary>The ways of one ladder: where one stands at its foot and at its top, on the wall's cap, and the first square of roof.</summary>
    public static (Vector3 foot, Vector3 top, Vector3 cap, Vector2Int roofCell, Vector3 face) Climb(RoofLadderRecord l)
    {
        var wall = new Vector2Int(l.x, l.y); var (at, turned, _) = Pose(wall, l.side);
        Vector3 face = turned * Vector3.forward, foot = at - face * StandOut, top = foot, cap = at + face * (RailsOut - CapHalf + 0.35f);
        top.y = cap.y = CapY;
        return (foot, top, cap, wall - Dir(l.side), face);
    }

    /// <summary>The wall square under the mouse and the side of it that is seen. Prefers a side where a ladder may stand.</summary>
    public static bool Aim(Ray ray, int ignoreId, out Vector2Int wall, out int side, out string problem)
    {
        wall = default; side = 0; problem = null;
        var roof = RoofService.Instance; var grid = roof != null ? roof.Grid : null;
        if (grid == null) return false;
        float top = CapY;
        for (float s = ray.origin.y > top && ray.direction.y < -0.001f ? (top - ray.origin.y) / ray.direction.y : 0f; s < 200f; s += 0.2f)
        {
            var p = ray.GetPoint(s);
            if (p.y < grid.Origin.y) return false;
            var c = grid.WorldToCell(p);
            if (!roof.HasWallAt(c)) continue;
            wall = c;
            float best = float.MinValue;
            for (int k = 0; k < 4; k++)
            {
                var d = Dir(k); float seen = -(d.x * ray.direction.x + d.y * ray.direction.z);
                string why = Problem(c, k, ignoreId);
                float score = seen + (why == null && seen > -0.3f ? 10f : 0f);
                if (score > best) { best = score; side = k; problem = why; }
            }
            return true;
        }
        return false;
    }

    // ── come and go (called by the commands) ─────────────────────────────────────────────────────────────

    public static RoofLadderRecord New(Vector2Int wall, int side) => new() { id = CoolingService.State.nextId++, x = wall.x, y = wall.y, side = side };
    public static void Add(RoofLadderRecord l) { All.Add(l); MakeView(l); }
    public static void Remove(RoofLadderRecord l)
    {
        All.Remove(l);
        if (s_views.TryGetValue(l.id, out var v)) { if (v != null) Object.Destroy(v.gameObject); s_views.Remove(l.id); }
        s_since.Remove(l.id);
    }
    public static void Moved(RoofLadderRecord l) => ViewOf(l.id)?.Seat();

    /// <summary>No use waiting for it: no building behind it any more, the building now goes on past it, or a door or another ladder took its wall.
    /// A wall or roof that is only open for now is not lost (Mr Savage, 2026-12-27).</summary>
    public static bool Lost(bool buildingBehind, bool outside, bool taken) => !buildingBehind || !outside || taken;

    /// <summary>While its wall or the roof behind it is open a ladder waits, hidden, like the units. Lost for good = sold, but not while the player has something in hand.</summary>
    public static void Check(bool busy)
    {
        for (int i = All.Count - 1; i >= 0; i--)
        {
            var l = All[i]; var wall = new Vector2Int(l.x, l.y);
            string why = Problem(wall, l.side, l.id); bool stands = why == null || why == "Something is in the way";
            var view = ViewOf(l.id);
            if (view != null && view.Stands != stands) { view.Stands = stands; if (stands) view.Seat(); }
            var roof = RoofService.Instance; Vector2Int outer = wall + Dir(l.side), inner = wall - Dir(l.side);
            if (stands || !Lost(roof.HasFloorAt(inner) || roof.HasRoofAt(inner), !roof.HasRoofAt(outer) && !roof.HasWallAt(outer) && CoolingService.RoomAt(outer) == null,
                    why == "Not on a door" || why == "There is a ladder here already")) { s_since.Remove(l.id); continue; }
            if (busy || !s_since.TryGetValue(l.id, out float since)) { s_since[l.id] = Time.unscaledTime; continue; }
            if (Time.unscaledTime - since < GraceSeconds || !ServiceLocator.TryGet<MoneyService>(out var money) || money == null) continue;
            int pays = money.CalculateRefund(CoolingRules.LadderPrice);
            Remove(l);
            money.Refund(pays, MoneyLine);
            SystemsLogWindow.LogWarning($"A roof ladder had no outside wall left to stand on and was sold for ${pays:N0}.");
        }
    }

    // ── up there ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Roof or the top of a wall, and no unit standing on it.</summary>
    public static bool Free(Vector2Int c)
    {
        var roof = RoofService.Instance;
        if (!roof.HasRoofAt(c) && !roof.HasWallAt(c)) return false;
        foreach (var u in CoolingService.Units) if (CoolingService.Footprint(u).Contains(c)) return false;
        return true;
    }

    /// <summary>How high the roof is here: the caps on the walls stand out over their squares.</summary>
    public static float HeightAt(Vector3 p)
    {
        var roof = RoofService.Instance; const float o = 0.33f;
        foreach (var d in Sides) if (roof.HasWallAt(roof.Grid.WorldToCell(p + new Vector3(d.x * o, 0f, d.y * o)))) return CapY;
        return roof.HasWallAt(roof.Grid.WorldToCell(p)) ? CapY : roof.DeckWorldY;
    }

    public static Vector3 OnRoof(Vector2Int c) { var p = RoofService.Instance.Grid.GetCellCenter(c); p.y = HeightAt(p); return p; }

    /// <summary>The nearest places to work at a unit (stand, look at), round it: electric box, back, back, other end.</summary>
    public static List<(Vector3 at, Vector3 look)> WorkSpots(CoolingUnitRecord u)
    {
        var (mid, turned) = CoolingUnit.Pose(CoolingService.Footprint(u), u.turns);
        var list = new List<(Vector3, Vector3)>();
        foreach (var (x, z, lx, lz) in new[] { (3.15f, 0.5f, 2.4f, 0.5f), (1.1f, 2.5f, 1.1f, 1.7f), (-1.1f, 2.5f, -1.1f, 1.7f), (-3.0f, 0.5f, -2.2f, 0.5f), (0f, -2.35f, 0f, -1.5f) })
        {
            Vector3 at = mid + turned * new Vector3(x, 0f, z), look = mid + turned * new Vector3(lx, 0.8f, lz);
            if (!Free(RoofService.Instance.Grid.WorldToCell(at))) continue;
            at.y = HeightAt(at); list.Add((at, look));
        }
        return list.Where(s => s.Item1.y < CapY - 0.1f).DefaultIfEmpty(list.FirstOrDefault()).Where(s => s != default).ToList();
    }

    /// <summary>From one point on the roof to another, null when there is no way.</summary>
    public static List<Vector3> Way(Vector3 from, Vector3 to)
    {
        var grid = RoofService.Instance.Grid;
        var cells = RoofPath.Find(Free, grid.WorldToCell(from), grid.WorldToCell(to));
        if (cells == null) return null;
        var way = cells.ConvertAll(OnRoof);
        way[way.Count - 1] = to;
        return way;
    }

    /// <summary>The nearest ladder from which this unit can be reached.</summary>
    public static RoofLadderRecord To(CoolingUnitRecord u, Vector3 from, System.Func<Vector3, bool> foot = null)
    {
        if (RoofService.Instance == null || RoofService.Instance.Grid == null || All.Count == 0) return null;
        var spots = WorkSpots(u);
        if (spots.Count == 0) return null;
        foreach (var l in All.OrderBy(l => (Climb(l).foot - from).sqrMagnitude))
        {
            if (Problem(new Vector2Int(l.x, l.y), l.side, l.id) is { } why && why != "Something is in the way") continue;
            var (at, _, _, cell, _) = Climb(l);
            if (!spots.Any(s => Way(OnRoof(cell), s.at) != null)) continue;
            if (foot == null || foot(at)) return l;
        }
        return null;
    }
}

/// <summary>What one ladder looks like. Seen while its wall stands at full height.</summary>
public class RoofLadder : MonoBehaviour
{
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static GameObject s_prefab;
    public static GameObject Prefab => s_prefab != null ? s_prefab : s_prefab = Resources.Load<GameObject>("Prefabs/RoofLadder");

    public RoofLadderRecord Record { get; private set; }
    public bool Carried;
    /// <summary>Its wall and the roof behind it are there. If not it waits, hidden.</summary>
    public bool Stands = true;
    Renderer[] _renderers; Bounds _box; bool _shown = true, _hot; int _hotFrame = -10;
    MaterialPropertyBlock _tint;
    public Renderer[] Renderers => _renderers;

    public static RoofLadder Create(RoofLadderRecord l)
    {
        if (Prefab == null) { Debug.LogWarning("[Cooling] Resources/Prefabs/RoofLadder is missing: run Tools > Cooling > Build Cooling Unit"); return null; }
        var go = Instantiate(Prefab); go.name = "RoofLadder " + l.id; CoolingUnit.NotFloor(go);
        var v = go.AddComponent<RoofLadder>();
        v.Record = l; v._renderers = go.GetComponentsInChildren<Renderer>(true);
        v._box = go.GetComponentInChildren<MeshFilter>().sharedMesh.bounds; v._box.Expand(new Vector3(0.5f, 0f, 0.3f));
        v.Seat();
        return v;
    }

    public void Seat()
    {
        var roof = GameCore.Building.Roof.RoofService.Instance;
        if (roof == null || roof.Grid == null || !roof.Built) return;
        var (at, turned, scale) = RoofLadders.Pose(new Vector2Int(Record.x, Record.y), Record.side);
        transform.SetPositionAndRotation(at, turned); transform.localScale = new Vector3(1f, scale, 1f);
    }

    public static bool WallsUp => WallVisibilityManager.Instance == null || WallVisibilityManager.Instance.CurrentMode == WallVisibilityManager.WallVisibilityMode.Full;

    void Update()
    {
        bool on = WallsUp && Stands && !Carried;
        if (on != _shown) { _shown = on; foreach (var r in _renderers) r.enabled = on; }
        bool hot = Time.frameCount - _hotFrame <= 1;
        if (hot == _hot) return;
        _hot = hot; _tint ??= new MaterialPropertyBlock(); _tint.SetColor(BaseColor, new Color(1f, 0.35f, 0.3f));
        foreach (var r in _renderers) r.SetPropertyBlock(hot ? _tint : null);
    }

    public void Highlight() => _hotFrame = Time.frameCount;

    public static RoofLadder UnderMouse()
    {
        var cam = Camera.main;
        if (cam == null || UnityEngine.InputSystem.Mouse.current == null || RoofLadders.All.Count == 0) return null;
        var ray = cam.ScreenPointToRay(UnityEngine.InputSystem.Mouse.current.position.ReadValue());
        RoofLadder best = null; float near = float.MaxValue;
        foreach (var v in RoofLadders.Views)
        {
            if (v == null || !v._shown) continue;
            var local = new Ray(v.transform.InverseTransformPoint(ray.origin), v.transform.InverseTransformDirection(ray.direction));
            if (!v._box.IntersectRay(local, out float d) || d >= near) continue;
            // Seen from inside, the wall is in front of it.
            if (Vector3.Dot(ray.direction, v.transform.forward) < 0f && ray.direction.y > -0.8f) continue;
            near = d; best = v;
        }
        return best;
    }
}
