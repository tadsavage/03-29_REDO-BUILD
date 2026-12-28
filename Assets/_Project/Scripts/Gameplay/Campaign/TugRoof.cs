using System.Collections.Generic;
using GameCore.Building.Roof;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The pitched, rusty metal roof of Uncle Tug's warehouse (2026-12-27). It sits on top of the normal flat roof and follows it in everything:
/// the ROOF button, zooming in, lowered walls. It comes off for good reasons only: the building is no longer the one Tug left (a wall moved,
/// something built against it) or something stands on the flat roof (a cooling unit, a skylight). Then the normal roof is what you see.
/// Lives on the RoofService; also looks after the junk in the yard and Furgy.
/// </summary>
public class TugRoof : MonoBehaviour
{
    public const float Rise = 3.1f, Overhang = 0.78f, Edge = 0.22f, Lift = 0.24f;   // Lift: the walls have a wide cap that must stay under the slope
    public static TugRoof Instance { get; private set; }
    /// <summary>The old roof is on and drawn: the flat one below it need not be.</summary>
    public static bool Covers => Instance != null && Instance._drawn;
    public Renderer Renderer => _mr;

    private MeshRenderer _mr;
    private Mesh _mesh;
    private bool _drawn, _fits;
    private float _next;

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; if (_mesh != null) Destroy(_mesh); }

    private void LateUpdate()
    {
        var roof = RoofService.Instance;
        if (roof == null || !roof.Built || roof.Grid == null) return;
        if (Time.unscaledTime >= _next)
        {
            _next = Time.unscaledTime + 0.5f;
            int walls = TugLook.OldWalls;
            _fits = walls > 0 && Fits(TugWarehousePlan.Building, roof.HasWallAt, roof.HasRoofAt, walls, CoolingService.Units.Count + Skylights.All.Count);
            TugYard.Check(walls > 0);
        }
        bool draw = _fits && roof.Visible && !RoofService.ForceShown;
        if (draw && _mr == null) Make(roof);
        if (draw == _drawn) return;
        _drawn = draw;
        if (_mr != null) _mr.enabled = draw;
        roof.Redraw();
    }

    /// <summary>Fades and opens together with the flat roof below it.</summary>
    public static void SeeThroughWithRoof(HashSet<Renderer> ghosts)
    {
        if (!Covers || Instance._mr == null) return;
        foreach (var r in RoofService.Instance.ChunkRenderers) if (ghosts.Contains(r)) { ghosts.Add(Instance._mr); return; }
    }

    /// <summary>Still the building Tug left: walls all round, roof on every square inside, nothing built on to it, at least half of the walls old, nothing on the roof.</summary>
    public static bool Fits(RectInt b, System.Func<Vector2Int, bool> wall, System.Func<Vector2Int, bool> roof, int oldWalls, int onRoof)
    {
        if (onRoof > 0 || oldWalls * 2 < 2 * (b.width + b.height) - 4) return false;
        for (int x = b.xMin - 1; x <= b.xMax; x++)
            for (int y = b.yMin - 1; y <= b.yMax; y++)
            {
                var c = new Vector2Int(x, y);
                bool outside = !b.Contains(c), edge = !outside && (x == b.xMin || y == b.yMin || x == b.xMax - 1 || y == b.yMax - 1);
                if (outside ? roof(c) || wall(c) : edge ? !wall(c) : !roof(c) && !wall(c)) return false;
            }
        return true;
    }

    private void Make(RoofService roof)
    {
        var go = new GameObject("Tug's old roof") { layer = 2 };
        go.transform.SetParent(transform, false);
        CoolingUnit.NotFloor(go);
        var b = TugWarehousePlan.Building;
        var at = new Rect(TugLook.X(b.xMin) - 0.16f, TugLook.X(b.yMin) - 0.16f, (b.width - 1) * 1.325f + 0.32f, (b.height - 1) * 1.325f + 0.32f);
        go.AddComponent<MeshFilter>().sharedMesh = _mesh = Build(at, roof.WallTopWorldY);
        _mr = go.AddComponent<MeshRenderer>();
        _mr.sharedMaterials = new[] { Resources.Load<Material>("Campaign/Look/TugRoofMetal"), Resources.Load<Material>("Campaign/Look/TugRoofTrim") };
        _mr.shadowCastingMode = ShadowCastingMode.Off;   // RoofShade throws the shadow, as for every roof
    }

    /// <summary>Ridge along the long side. Submesh 0 = the metal (picture 16 m wide), 1 = edges, ridge cap, vents.</summary>
    public static Mesh Build(Rect r, float wallTop)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new[] { new List<int>(), new List<int>() };
        void Face(int sub, Vector2[] t, params Vector3[] p)
        {
            int at = v.Count; v.AddRange(p);
            for (int i = 0; i < p.Length; i++) uv.Add(t != null ? t[i] : new Vector2(0.03f, 0.03f));
            for (int i = 2; i < p.Length; i++) { tri[sub].Add(at); tri[sub].Add(at + i - 1); tri[sub].Add(at + i); }
        }
        float mid = r.center.x, half = r.width * 0.5f, ridge = wallTop + Rise, k = (Rise - Lift) / half;
        float z0 = r.yMin - Overhang, z1 = r.yMax + Overhang, len = Mathf.Sqrt(1 + k * k) * (half + Overhang);
        foreach (int s in new[] { -1, 1 })
        {
            float xe = mid + s * (half + Overhang), ye = ridge - k * (half + Overhang);
            Vector3 a = new(xe, ye, z0), b = new(xe, ye, z1), c = new(mid, ridge, z1), d = new(mid, ridge, z0), dn = Vector3.down * Edge;
            Vector2 U(float z, float dist) => new(z / 16f + (s > 0 ? 0.37f : 0), dist / 16f);
            Vector2[] top = { U(z0, 0), U(z1, 0), U(z1, len), U(z0, len) };
            if (s < 0) Face(0, top, a, b, c, d); else Face(0, new[] { top[1], top[0], top[3], top[2] }, b, a, d, c);
            if (s < 0) { Face(1, null, a + dn, d + dn, c + dn, b + dn); Face(1, null, a + dn, b + dn, b, a); Face(1, null, a, d, d + dn, a + dn); Face(1, null, b, b + dn, c + dn, c); }
            else { Face(1, null, b + dn, c + dn, d + dn, a + dn); Face(1, null, b + dn, a + dn, a, b); Face(1, null, a, a + dn, d + dn, d); Face(1, null, b, c, c + dn, b + dn); }
            // the cap over the ridge
            float w = 0.32f, up = 0.05f; Vector3 e0 = new(mid + s * w, ridge - k * w + up, z0 - 0.03f), e1 = new(mid + s * w, ridge - k * w + up, z1 + 0.03f), m0 = new(mid, ridge + up + 0.05f, z0 - 0.03f), m1 = new(mid, ridge + up + 0.05f, z1 + 0.03f);
            if (s < 0) Face(1, null, e0, e1, m1, m0); else Face(1, null, e1, e0, m0, m1);
        }
        // the two gables, in the same metal as the walls
        foreach (float z in new[] { r.yMin, r.yMax })
        {
            Vector3 a = new(r.xMin, wallTop - 0.1f, z), a1 = new(r.xMin, wallTop + Lift - 0.02f, z), b = new(mid, ridge - 0.02f, z), c1 = new(r.xMax, wallTop + Lift - 0.02f, z), c = new(r.xMax, wallTop - 0.1f, z);
            Vector2 U(Vector3 p) => new((p.x - r.xMin) / 16f, 0.2f + (p.y - wallTop) / 16f);
            if (z == r.yMin) Face(0, new[] { U(a), U(a1), U(b), U(c1), U(c) }, a, a1, b, c1, c); else Face(0, new[] { U(c), U(c1), U(b), U(a1), U(a) }, c, c1, b, a1, a);
        }
        // two small vents
        foreach (var (t, s) in new[] { (0.27f, 1), (0.66f, -1) })
        {
            float x = mid + s * half * 0.45f, y = ridge - k * half * 0.45f, z = Mathf.Lerp(r.yMin, r.yMax, t);
            Box(new Vector3(x, y + 0.25f, z), new Vector3(0.62f, 0.9f, 0.62f)); Box(new Vector3(x, y + 0.78f, z), new Vector3(0.95f, 0.16f, 0.95f));
        }
        void Box(Vector3 c, Vector3 size)
        {
            Vector3 h = size * 0.5f; Vector3 P(int x, int y, int z) => c + new Vector3(x * h.x, y * h.y, z * h.z);
            Face(1, null, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));
            Face(1, null, P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1)); Face(1, null, P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1));
            Face(1, null, P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1)); Face(1, null, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));
        }
        var mesh = new Mesh { name = "TugRoof", subMeshCount = 2 };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri[0], 0); mesh.SetTriangles(tri[1], 1); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }
}
