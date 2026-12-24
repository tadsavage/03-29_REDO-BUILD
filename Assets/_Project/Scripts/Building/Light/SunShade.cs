using System.Collections.Generic;
using GameCore.Building.Roof;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Keeps the sun out of roofed buildings (Mr Savage, 2026-12-24): one shadow-only mesh (<see cref="ShadeMesh"/>), whatever the ROOF button, the
/// zoom or the wall height show. Also knows every window and door in the walls, which <see cref="LightShafts"/> uses for its beams.
/// </summary>
public class SunShade : MonoBehaviour
{
    public static SunShade Instance { get; private set; }

    /// <summary>Wall openings next to a roof, in world space.</summary>
    public readonly List<WallOpening> Openings = new();
    public float FloorWorldY { get; private set; }
    /// <summary>Goes up whenever the shade was built again.</summary>
    public int Version { get; private set; }

    /// <summary>Door openings (metres from the piece's middle, height), by item number: Rollup Door and ShippingDoor. Their panels cast their own shadow.</summary>
    static readonly Dictionary<int, Rect> Doors = new() { { 60, new Rect(-1.3f, 0f, 2.6f, 4.2f) }, { 63, new Rect(-1.3f, 0f, 2.6f, 2.5f) } };
    static readonly Dictionary<int, Rect?> s_glass = new();

    readonly List<Vector3> _verts = new(); readonly List<int> _tris = new();
    readonly HashSet<Vector2Int> _openCells = new();
    MeshRenderer _renderer;
    Mesh _mesh;
    int _roofVersion = -1, _skylights = -1, _walls;
    float _nextLook;
    UniversalRenderPipelineAsset _pipe;                   // whose shadow range is stretched, and what it was
    float _range;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; s_glass.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("SunShade");
        DontDestroyOnLoad(go);
        // Only a shadow: without this the bake takes it for a floor on the roof, and machines are sent up there.
        var walk = go.AddComponent<Unity.AI.Navigation.NavMeshModifier>(); walk.ignoreFromBuild = true; walk.applyToChildren = true;
        Instance = go.AddComponent<SunShade>();
        go.AddComponent<LightShafts>();
    }

    void Awake()
    {
        _mesh = new Mesh { name = "SunShade" };
        _mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
        _renderer = gameObject.AddComponent<MeshRenderer>();
        _renderer.sharedMaterial = Resources.Load<Material>("Light/SunShade");
        _renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        _renderer.receiveShadows = false;
        _renderer.enabled = false;
    }

    void OnDisable() => GiveBackRange();

    void OnDestroy() { if (_mesh != null) Destroy(_mesh); if (Instance == this) Instance = null; }

    void LateUpdate()
    {
        var roof = RoofService.Instance;
        if (roof == null || !roof.Built || roof.Grid == null) { _renderer.enabled = false; _roofVersion = -1; GiveBackRange(); return; }
        Reach();
        // A wall swapped for a window leaves the roof as it was, so the pieces themselves are looked at once a second.
        bool changed = roof.Version != _roofVersion || SkylightService.Version != _skylights;
        if (!changed && Time.unscaledTime < _nextLook) return;
        _nextLook = Time.unscaledTime + 1f;
        int walls = WallHash();
        if (!changed && walls == _walls) return;
        (_roofVersion, _skylights, _walls) = (roof.Version, SkylightService.Version, walls);
        Rebuild(roof);
    }

    /// <summary>
    /// Past the preset's shadow range (35 m on Toaster) a roofed floor would lie in full sun again, so the range follows what the camera sees of the
    /// building. The preset's own value is always the least, and it is put back on leaving.
    /// </summary>
    void Reach()
    {
        var pipe = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
        if (pipe != _pipe) { GiveBackRange(); _pipe = pipe; if (pipe != null) _range = pipe.shadowDistance; }
        var cam = Camera.main;
        if (pipe == null || cam == null || !_renderer.enabled) return;
        Vector3 eye = cam.transform.position, box = _renderer.bounds.extents, at = _renderer.bounds.center - eye;
        // The farthest corner of the building, or of the floor on the screen if that is nearer.
        float building = new Vector3(Mathf.Abs(at.x) + box.x, Mathf.Abs(at.y) + box.y, Mathf.Abs(at.z) + box.z).magnitude, seen = 0f;
        for (int i = 0; i < 4; i++)
        {
            var ray = cam.ViewportPointToRay(new Vector3(i & 1, i >> 1, 0f));
            seen = Mathf.Max(seen, ray.direction.y < -0.02f ? (eye.y - FloorWorldY) / -ray.direction.y : float.MaxValue);
        }
        float want = Mathf.Clamp(Mathf.Ceil(Mathf.Min(building, seen) * 1.12f / 5f) * 5f, _range, Mathf.Max(_range, FarthestRange));
        if (!Mathf.Approximately(pipe.shadowDistance, want)) pipe.shadowDistance = want;
    }

    const float FarthestRange = 110f;

    void GiveBackRange() { if (_pipe != null) _pipe.shadowDistance = _range; _pipe = null; }

    /// <summary>With the walls lowered the door panels are down in the floor and shade nothing, so the shade closes the doors itself.</summary>
    static bool DoorsUp => WallVisibilityManager.Instance == null || WallVisibilityManager.Instance.CurrentMode == WallVisibilityManager.WallVisibilityMode.Full;

    static int WallHash()
    {
        int h = DoorsUp ? 1 : 0;
        foreach (var p in PlacedObjectRegistry.All)
            if (p != null && p.data != null && p.data.category == "Walls") unchecked { h += (p.data.id * 7919 + p.gridX * 131 + p.gridY) * 31 + p.rotation * 17; }
        return h;
    }

    void Rebuild(RoofService roof)
    {
        Version++;
        var grid = roof.Grid;
        float wallTop = roof.DeckWorldY + RoofCeiling.ParapetHeight - grid.Origin.y, floor = wallTop - RoofCeiling.StandardWallHeight;
        FloorWorldY = floor + grid.Origin.y;
        FindOpenings(roof);
        var local = Openings.ConvertAll(o => { o.a -= grid.Origin; o.b -= grid.Origin; o.a.y = o.b.y = 0f; return o; });
        ShadeMesh.Build(roof.RoofCells, roof.Walls, roof.Holes, _openCells, local, grid.CellSize, wallTop - RoofCeiling.ParapetHeight, wallTop, floor, _verts, _tris);
        transform.position = grid.Origin;
        _mesh.Clear();
        _mesh.indexFormat = _verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        _mesh.SetVertices(_verts);
        _mesh.SetTriangles(_tris, 0);
        _mesh.RecalculateNormals();
        _mesh.RecalculateBounds();
        _renderer.enabled = _tris.Count > 0;
    }

    void FindOpenings(RoofService roof)
    {
        Openings.Clear(); _openCells.Clear();
        var grid = roof.Grid;
        foreach (var p in PlacedObjectRegistry.All)
        {
            if (p == null || p.data == null || p.data.category != "Walls" || OpeningOf(p.data) is not { } hole) continue;
            if (!DoorsUp && Doors.ContainsKey(p.data.id)) continue;
            // Pieces an even number of squares wide have their pivot on the first one.
            int n = Mathf.Max(1, p.data.footprint.x);
            float length = n * grid.CellSize, middle = n % 2 == 0 ? grid.CellSize * 0.5f : 0f;
            Vector3 along = p.transform.rotation * Vector3.right, at = p.transform.position;
            at.y = FloorWorldY;
            Vector3 a = at + along * (middle - length * 0.5f), b = a + along * length;
            bool roofed = false;
            for (int i = 0; i < n; i++)
            {
                var c = grid.WorldToCell(a + along * ((i + 0.5f) * grid.CellSize));
                if (!roof.HasWallAt(c)) continue;
                _openCells.Add(c);
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) roofed |= roof.HasRoofAt(new Vector2Int(c.x + dx, c.y + dy));
            }
            if (roofed) Openings.Add(new WallOpening { a = a, b = b, glass = !Doors.ContainsKey(p.data.id), hole = new Rect(hole.x - (middle - length * 0.5f), hole.y, hole.width, hole.height) });
        }
    }

    /// <summary>Where light gets through this wall piece (metres from its pivot), or null for a solid one. Glass is read from the prefab.</summary>
    static Rect? OpeningOf(ObjDataSO data)
    {
        if (Doors.TryGetValue(data.id, out var door)) return door;
        if (s_glass.TryGetValue(data.id, out var known)) return known;
        Rect? found = null;
        if (data.prefab != null)
        {
            var box = new Bounds(); bool any = false;
            var root = data.prefab.transform;
            foreach (var r in data.prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || r.name == "Leaf" || r.sharedMaterial == null || r.sharedMaterial.renderQueue < 3000) continue;
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var m = root.worldToLocalMatrix * r.transform.localToWorldMatrix; var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    if (any) box.Encapsulate(corner); else { box = new Bounds(corner, Vector3.zero); any = true; }
                }
            }
            // Corners and T pieces have glass in two directions: they count as solid.
            if (any && box.size.z < 0.6f) found = Rect.MinMaxRect(box.min.x, Mathf.Max(0f, box.min.y), box.max.x, box.max.y);
        }
        return s_glass[data.id] = found;
    }
}
