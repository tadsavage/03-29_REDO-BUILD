using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Things you place or move fall 8 feet, slam down, bounce and settle, with a thud and dust.
/// Only the PICTURE falls: the real object stands in its final place from the first frame with its renderers switched off, and this draws
/// its meshes higher up. So saving, stacking, the NavMesh and undo never see anything in mid-air.
/// </summary>
[DefaultExecutionOrder(5000)]   // after everything that places or swaps objects this frame
public class PlacementDrop : MonoBehaviour
{
    const int MaxFalling = 220;      // more than this at once (HAL building, huge floors) simply appear

    static PlacementDrop s_live;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => s_live = null;

    struct Request { public GameObject go; public ObjDataSO data; public Vector2Int cell; public Vector2Int[] offsets; }

    struct Part { public MeshRenderer r; public Mesh mesh; public Material[] mats; public RenderParams rp; }

    class Drop
    {
        public GameObject go;
        public DropWeight weight;
        public float time, tiltMax;
        public Vector3 tiltAxis;
        public Bounds box;
        public bool falls, quiet;
        public int touches, batch;
        public readonly List<Part> parts = new();
        public readonly List<Renderer> hidden = new();
    }

    readonly List<Request> _asked = new();
    readonly List<Drop> _drops = new();

    /// <summary>Call right after the object stands where it belongs. The fall starts at the end of this frame.</summary>
    public static void Play(GameObject go, ObjDataSO data, Vector2Int cell, Vector2Int[] offsets)
    {
        if (go == null || data == null || !Application.isPlaying) return;
        if (s_live == null) s_live = new GameObject("PlacementDrop").AddComponent<PlacementDrop>();
        s_live._asked.Add(new Request { go = go, data = data, cell = cell, offsets = offsets });
    }

    public static DropWeight WeightOf(ObjDataSO d)
    {
        switch (d.category)
        {
            case "Racking": case "Vehicles": case "Barrier": return DropWeight.Metal;
            case "Foundation": case "Walls": case "Offices": return DropWeight.Heavy;
        }
        if (d.objName != null && d.objName.StartsWith("Foundation")) return DropWeight.Heavy;
        return DropWeight.Light;
    }

    void LateUpdate()
    {
        if (_asked.Count > 0) { StartAsked(); _asked.Clear(); }
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.04f);   // unscaled: you often build while paused
        for (int i = _drops.Count - 1; i >= 0; i--)
            if (!Step(_drops[i], dt)) { Show(_drops[i]); _drops.RemoveAt(i); }
    }

    void OnDestroy()
    {
        foreach (var d in _drops) Show(d);
        _drops.Clear();
    }

    void StartAsked()
    {
        float farthest = 0f;
        Vector2Int first = _asked[0].cell;
        foreach (var a in _asked) farthest = Mathf.Max(farthest, (a.cell - first).magnitude);

        var slabs = new Dictionary<Vector2Int, Vector2Int>();   // cell -> the slab that covers it
        foreach (var a in _asked)
            if (IsSlab(a.data) && a.offsets != null)
                foreach (var o in a.offsets) slabs[a.cell + o] = a.cell;

        foreach (var a in _asked)
        {
            var go = Standing(a);
            if (go == null) continue;
            Cancel(go);

            // The floor tiles that come with a slab ride down on it instead of landing by themselves.
            Vector2Int from = a.cell;
            bool rides = !IsSlab(a.data) && a.data.isFloor && slabs.TryGetValue(a.cell, out from);
            if (!rides) from = a.cell;

            var d = new Drop
            {
                go = go,
                weight = rides ? DropWeight.Heavy : WeightOf(a.data),
                time = -DropMotion.WaveDelay((from - first).magnitude, farthest),
                quiet = rides,
                batch = _asked.Count,
            };
            d.falls = !a.data.wallMounted && _drops.Count < MaxFalling;
            if (!Collect(d, a)) continue;
            if (!d.falls)
            {
                if (_drops.Count >= MaxFalling) continue;
                d.time += DropMotion.FallTime;      // hangs on a wall or is a person: no fall, straight to the thud
            }
            _drops.Add(d);
        }
    }

    static bool IsSlab(ObjDataSO d) => d.category == "Foundation" || d.category == "Grounds";

    /// <summary>A wall can be swapped for a corner or T piece in the same frame: then that piece is what falls.</summary>
    static GameObject Standing(Request a)
    {
        if (a.go != null && a.go.activeInHierarchy) return a.go;
        if (a.data.category != "Walls") return null;
        var grid = SceneLookup.Grid;
        var there = grid != null ? grid.GetObjectsInCell(a.cell) : null;
        if (there == null) return null;
        foreach (var e in there)
            if (e.instance != null && e.instance.activeInHierarchy && e.data != null && e.data.category == "Walls") return e.instance;
        return null;
    }

    static bool Collect(Drop d, Request a)
    {
        var lower = new HashSet<Renderer>();     // only the most detailed level is drawn while it falls
        foreach (var g in d.go.GetComponentsInChildren<LODGroup>())
        {
            var lods = g.GetLODs();
            for (int i = 1; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r != null) lower.Add(r);
            if (lods.Length > 0) foreach (var r in lods[0].renderers) if (r != null) lower.Remove(r);
        }

        bool any = false;
        foreach (var r in d.go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (r is SkinnedMeshRenderer) d.falls = false;
            d.hidden.Add(r);
            if (lower.Contains(r) || !(r is MeshRenderer mr) || !r.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
            if (!any) d.box = r.bounds; else d.box.Encapsulate(r.bounds);
            any = true;

            MaterialPropertyBlock block = null;
            if (r.HasPropertyBlock()) { block = new MaterialPropertyBlock(); r.GetPropertyBlock(block); }
            d.parts.Add(new Part
            {
                r = mr, mesh = mf.sharedMesh, mats = r.sharedMaterials,
                rp = new RenderParams
                {
                    layer = r.gameObject.layer, renderingLayerMask = r.renderingLayerMask, matProps = block,
                    shadowCastingMode = r.shadowCastingMode, receiveShadows = r.receiveShadows, lightProbeUsage = r.lightProbeUsage,
                },
            });
        }
        if (!any) d.box = new Bounds(d.go.transform.position, Vector3.one);

        // Dust belongs round the object's own cells, not round a dock door's truck lane.
        var grid = SceneLookup.Grid;
        if (grid != null && a.offsets != null && a.offsets.Length > 0 && !a.data.wallMounted)
        {
            var cells = new Bounds();
            int n = Mathf.Clamp(a.data.CoreFootprintCellCount, 1, a.offsets.Length);
            for (int i = 0; i < n; i++)
            {
                var one = new Bounds(grid.GetCellCenter(a.cell + a.offsets[i]), new Vector3(grid.CellSize, 0f, grid.CellSize));
                if (i == 0) cells = one; else cells.Encapsulate(one);
            }
            Vector3 lo = Vector3.Max(d.box.min, new Vector3(cells.min.x, d.box.min.y, cells.min.z));
            Vector3 hi = Vector3.Min(d.box.max, new Vector3(cells.max.x, d.box.max.y, cells.max.z));
            if (hi.x > lo.x && hi.z > lo.z) d.box.SetMinMax(lo, hi);
        }

        // Slabs and tree roots reach below the ground: the dust has to start on top of it.
        float ground = IsSlab(a.data) || a.data.wallMounted ? 0.05f : Mathf.Max(0.05f, d.go.transform.position.y);
        if (d.box.min.y < ground && d.box.max.y > ground) d.box.SetMinMax(new Vector3(d.box.min.x, ground, d.box.min.z), d.box.max);

        float wide = Mathf.Max(d.box.size.x, d.box.size.z, d.box.size.y * 0.6f, 0.5f);
        bool flat = a.data.isFloor || IsSlab(a.data);
        d.tiltMax = flat ? 0f : Mathf.Clamp(9f / wide, 1.2f, 8f);
        float turn = Random.value * Mathf.PI * 2f;
        d.tiltAxis = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));

        if (d.falls) foreach (var r in d.hidden) r.forceRenderingOff = true;
        return true;
    }

    static bool Step(Drop d, float dt)
    {
        if (d.go == null || !d.go.activeInHierarchy) return false;   // undone or picked up again
        d.time += dt;

        int touches = DropMotion.Touches(d.weight, d.time);
        while (d.touches < touches)
        {
            if (!d.quiet && d.touches < 3) PlacementFx.Land(d.box, d.weight, d.touches, d.batch);
            d.touches++;
        }
        if (d.touches > 3) return false;
        if (!d.falls || d.time < 0f) return true;

        float lift = DropMotion.Lift(d.weight, d.time);
        float squash = DropMotion.Squash(d.weight, d.time), grow = 1f + (1f - squash) * 0.45f;
        Vector3 foot = new Vector3(d.box.center.x, d.box.min.y, d.box.center.z);
        var move = Matrix4x4.Translate(foot + Vector3.up * lift)
                 * Matrix4x4.Rotate(Quaternion.AngleAxis(d.tiltMax * DropMotion.Tilt(d.weight, d.time), d.tiltAxis))
                 * Matrix4x4.Scale(new Vector3(grow, squash, grow))
                 * Matrix4x4.Translate(-foot);

        foreach (var p in d.parts)
        {
            if (p.r == null || !p.r.enabled || !p.r.gameObject.activeInHierarchy) continue;
            var at = move * p.r.localToWorldMatrix;
            var rp = p.rp;
            for (int s = 0; s < p.mats.Length; s++)
            {
                if (p.mats[s] == null) continue;
                rp.material = p.mats[s];
                Graphics.RenderMesh(rp, p.mesh, Mathf.Min(s, p.mesh.subMeshCount - 1), at);
            }
        }
        return true;
    }

    static void Show(Drop d)
    {
        foreach (var r in d.hidden) if (r != null) r.forceRenderingOff = false;
        d.hidden.Clear();
    }

    void Cancel(GameObject go)
    {
        for (int i = _drops.Count - 1; i >= 0; i--)
            if (_drops[i].go == go) { Show(_drops[i]); _drops.RemoveAt(i); }
    }
}
