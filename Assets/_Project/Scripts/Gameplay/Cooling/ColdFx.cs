using System.Collections.Generic;
using GameCore.Building.Roof;
using GameCore.Hud;
using UnityEngine;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

/// <summary>
/// What a frozen room looks like (2026-12-25): frost on the floor, ice in the corners and along the walls, icicles on the racks, crystals twinkling in the
/// air, breath from people's mouths, and ice round the edges of the screen when the camera is in there. How much: <see cref="CoolingRules.Frost"/>.
/// Nothing is saved; the meshes are made again when a room, its racks or its cold (in quarters) change.
/// </summary>
public class ColdFx : MonoBehaviour
{
    const float WallFace = 0.20f, NearFocus = 15f;      // a wall is thicker than its square
    const int MaxRackIcicles = 9000;

    class Look { public string key; public GameObject low, high; public readonly List<Mesh> meshes = new(); }

    static ColdFx s_instance;
    readonly Dictionary<int, Look> _looks = new();
    readonly List<(CoolingRoom room, List<Vector2Int> cells)> _frozen = new();
    readonly Dictionary<EmployeeIdentity, (Transform head, float next)> _breath = new();
    Material _frost, _ice; ParticleSystem _sparkles, _puffs; ColdScreen _screen;
    float _tick, _owed;
    FreeLookCamera _cam;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => s_instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("ColdFx"); DontDestroyOnLoad(go); CoolingUnit.NotFloor(go);
        s_instance = go.AddComponent<ColdFx>();
        s_instance._frost = Resources.Load<Material>("Cold/Frost"); s_instance._ice = Resources.Load<Material>("Cold/Ice");
        s_instance._sparkles = Air(go.transform, "Sparkles", Resources.Load<Material>("Cold/Sparkle"), true);
        s_instance._puffs = Air(go.transform, "Breath", Resources.Load<Material>("Cold/Breath"), false);
    }

    static ParticleSystem Air(Transform parent, string name, Material mat, bool twinkle)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = twinkle ? 260 : 200; main.loop = true;
        var emit = ps.emission; emit.enabled = false; var shape = ps.shape; shape.enabled = false;
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, twinkle
            ? new AnimationCurve(new(0f, 0f), new(0.12f, 0.9f), new(0.22f, 0.12f), new(0.38f, 1f), new(0.5f, 0.1f), new(0.66f, 0.8f), new(0.78f, 0.15f), new(0.88f, 0.7f), new(1f, 0f))
            : new AnimationCurve(new(0f, 0.25f), new(1f, 1f)));
        if (!twinkle)
        {
            var fade = ps.colorOverLifetime; fade.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.5f, 0.12f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
        }
        var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    // ── every now and then: which rooms, and their meshes ────────────────────────────────────────────────

    void Rooms()
    {
        _frozen.Clear();
        var roof = RoofService.Instance;
        var seen = new HashSet<int>();
        if (roof != null && roof.Grid != null && roof.Built && roof.Walls != null && CoolingService.Active)
        {
            bool cold = false;
            foreach (var r in CoolingService.Rooms) cold |= CoolingRules.Frost(r.temp) > 0f;
            if (cold)
            {
                var cells = new Dictionary<CoolingRoom, List<Vector2Int>>();
                int w = roof.Walls.GetLength(0), h = roof.Walls.GetLength(1);
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < h; y++)
                    {
                        var c = new Vector2Int(x, y); var r = CoolingService.RoomAt(c);
                        if (r == null || CoolingRules.Frost(r.temp) <= 0f) continue;
                        if (!cells.TryGetValue(r, out var list)) cells[r] = list = new();
                        list.Add(c);
                    }
                foreach (var (r, list) in cells) _frozen.Add((r, list));
            }
        }
        bool built = false;
        foreach (var (room, cells) in _frozen)
        {
            int id = room.anchor.x * 1000 + room.anchor.y; seen.Add(id);
            var racks = Racks(cells);
            string key = $"{Mathf.RoundToInt(CoolingRules.Frost(room.temp) * 4f)}|{cells.Count}|{racks.Count}|{CoolingService.RoomsVersion}|{RackSum(racks)}";
            _looks.TryGetValue(id, out var look);
            if (built || look != null && look.key == key) continue;
            built = true;                                   // one room at a time
            if (look == null) _looks[id] = look = new Look();
            look.key = key; Make(look, room, cells, racks);
        }
        foreach (var id in new List<int>(_looks.Keys))
            if (!seen.Contains(id)) { Drop(_looks[id]); _looks.Remove(id); }
        bool up = RoofLadder.WallsUp;
        foreach (var l in _looks.Values) if (l.high != null && l.high.activeSelf != up) l.high.SetActive(up);
    }

    static void Drop(Look l) { if (l.low != null) Destroy(l.low); if (l.high != null) Destroy(l.high); foreach (var m in l.meshes) Destroy(m); l.meshes.Clear(); }

    static List<GameObject> Racks(List<Vector2Int> cells)
    {
        var seen = new HashSet<GameObject>(); var grid = RoofService.Instance.Grid; var result = new List<GameObject>();
        foreach (var c in cells)
            if (grid.GetObjectsInCell(c) is { } here)
                foreach (var o in here)
                    if (o.data != null && o.data.category == "Racking" && !o.isBuffer && o.instance != null && o.instance.activeInHierarchy && seen.Add(o.instance)) result.Add(o.instance);
        return result;
    }
    static int RackSum(List<GameObject> racks) { int n = 0; foreach (var r in racks) { var p = r.transform.position; n = n * 31 + Mathf.RoundToInt(p.x * 7f + p.y * 13f + p.z * 101f); } return n; }

    // ── meshes ───────────────────────────────────────────────────────────────────────────────────────────

    class Sheet
    {
        public readonly List<Vector3> v = new(); public readonly List<Vector2> uv = new(); public readonly List<Color> c = new(); public readonly List<int> t = new();

        /// <summary>Four corners in order, alpha at each; the picture lies in the world, so it goes on from square to square.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, float aa, float ab, float ad, float ae, Vector3 outward, float scale = 0.28f)
        {
            int n = v.Count;
            foreach (var p in new[] { a, b, d, e }) { v.Add(p); uv.Add(Mathf.Abs(outward.y) > 0.5f ? new Vector2(p.x, p.z) * scale : new Vector2((p.x + p.z) * scale, p.y * scale)); }
            c.Add(new Color(1f, 1f, 1f, aa)); c.Add(new Color(1f, 1f, 1f, ab)); c.Add(new Color(1f, 1f, 1f, ad)); c.Add(new Color(1f, 1f, 1f, ae));
            if (Vector3.Dot(Vector3.Cross(b - a, d - a), outward) > 0f) t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 }); else t.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
        }

        void Tri(Vector3 a, Vector3 b, Vector3 d) { int n = v.Count; v.Add(a); v.Add(b); v.Add(d); uv.Add(default); uv.Add(default); uv.Add(default); c.Add(Color.white); c.Add(Color.white); c.Add(Color.white); t.Add(n); t.Add(n + 1); t.Add(n + 2); }

        /// <summary>Four thin sides that meet in a point: an icicle (tip below) or a lump of ice (tip above).</summary>
        public void Spike(Vector3 at, Vector3 tip, float r, float turn)
        {
            var ring = new Vector3[4]; var axis = tip - at; var side = Vector3.Cross(axis, Quaternion.Euler(0f, turn, 0f) * Vector3.forward).normalized; if (side == Vector3.zero) side = Vector3.right;
            var up = Vector3.Cross(axis.normalized, side);
            for (int i = 0; i < 4; i++) { float a = i * Mathf.PI * 0.5f; ring[i] = at + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * r; }
            for (int i = 0; i < 4; i++) { Vector3 a = ring[i], b = ring[(i + 1) % 4]; if (Vector3.Dot(Vector3.Cross(b - a, tip - a), (a + b) * 0.5f - at) < 0f) (a, b) = (b, a); Tri(a, b, tip); }
        }

        public Mesh Make(string name)
        {
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }

    static GameObject Piece(string name, Mesh mesh, Material mat, Transform parent)
    {
        var go = new GameObject(name) { layer = 2 }; go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    void Make(Look look, CoolingRoom room, List<Vector2Int> cells, List<GameObject> racks)
    {
        Drop(look);
        var roof = RoofService.Instance; var grid = roof.Grid; float cs = grid.CellSize, frost = Mathf.Max(0.25f, Mathf.RoundToInt(CoolingRules.Frost(room.temp) * 4f) / 4f), deck = roof.DeckWorldY;
        var rng = new System.Random(room.anchor.x * 71 + room.anchor.y); float F(float a = 0f, float b = 1f) => a + (b - a) * (float)rng.NextDouble();
        Sheet floor = new(), walls = new(), high = new(), low = new(), ice = new();
        bool Wall(int x, int y) => roof.HasWallAt(new Vector2Int(x, y));

        foreach (var c in cells)
        {
            var mid = grid.GetCellCenter(c); mid.y = PlacementFinalizer.GetFloorTopY(grid, c) + 0.025f;
            // Thicker toward the walls, thin and patchy in the middle where people walk.
            float A(float ox, float oz)
            {
                float near = 0f; Vector2 p = new(c.x + ox, c.y + oz);
                for (int dx = -2; dx <= 2; dx++) for (int dy = -2; dy <= 2; dy++) if (Wall(c.x + dx, c.y + dy)) near = Mathf.Max(near, 1f - Mathf.Clamp01((Mathf.Max(Mathf.Abs(p.x - c.x - dx), Mathf.Abs(p.y - c.y - dy)) - 0.5f) / 2f));
                float patch = Mathf.PerlinNoise(p.x * 0.31f + 40f, p.y * 0.31f + 40f);
                return Mathf.Clamp01((near * 0.65f + Mathf.Clamp01(patch * 1.7f - 0.55f + frost * 0.35f) * 0.6f) * (0.3f + 0.7f * frost));
            }
            float h = cs * 0.5f;
            floor.Quad(mid + new Vector3(-h, 0f, -h), mid + new Vector3(-h, 0f, h), mid + new Vector3(h, 0f, h), mid + new Vector3(h, 0f, -h), A(-0.5f, -0.5f), A(-0.5f, 0.5f), A(0.5f, 0.5f), A(0.5f, -0.5f), Vector3.up);

            foreach (var d in new[] { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down })
            {
                if (!Wall(c.x + d.x, c.y + d.y)) continue;
                Vector3 o = new(d.x, 0f, d.y), side = new(d.y, 0f, d.x); float ground = mid.y;
                Vector3 face = mid + o * (h - WallFace - 0.015f); face.y = 0f; Vector3 l = face - side * h, r = face + side * h;
                float reach = 0.35f + 1.1f * frost, a = 0.35f + 0.6f * frost, top = deck + 0.05f;
                Vector3 Y(Vector3 p, float y) => new(p.x, y, p.z);
                low.Quad(Y(l, ground), Y(r, ground), Y(r, ground + reach * F(0.6f, 1.2f)), Y(l, ground + reach * F(0.6f, 1.2f)), a, a, 0f, 0f, -o);
                walls.Quad(Y(l, top), Y(r, top), Y(r, top - reach * F(0.8f, 1.6f)), Y(l, top - reach * F(0.8f, 1.6f)), a, a, 0f, 0f, -o);
                bool corner = Wall(c.x + Mathf.RoundToInt(side.x), c.y + Mathf.RoundToInt(side.z)) || Wall(c.x - Mathf.RoundToInt(side.x), c.y - Mathf.RoundToInt(side.z));
                int hang = Mathf.RoundToInt((corner ? 7f : 3f) * frost + F());
                for (int i = 0; i < hang; i++)
                {
                    var p = Y(face + side * F(-h, h) - o * F(0.02f, corner ? 0.35f : 0.14f), top - 0.1f); float len = F(0.25f, 1f) * (corner ? 1.7f : 1f) * (0.35f + frost);
                    high.Spike(p, p + Vector3.down * len, 0.025f + len * 0.055f, F(0f, 90f));
                }
                int lumps = Mathf.RoundToInt((corner ? 5f : 1.2f) * frost * F(0.4f, 1.4f));
                for (int i = 0; i < lumps; i++)
                {
                    var p = Y(face + side * F(-h, h) - o * F(0f, corner ? 0.3f : 0.08f), ground - 0.05f); float up = F(0.12f, 0.5f) * (corner ? 1.7f : 1f) * (0.4f + frost);
                    ice.Spike(p, p + Vector3.up * up + side * F(-0.12f, 0.12f) + o * 0.05f, up * F(0.4f, 0.75f), F(0f, 90f));
                }
            }
        }

        // From the long beams of every rack level.
        float each = Mathf.Min(1f, MaxRackIcicles / Mathf.Max(1f, racks.Count * 14f));
        foreach (var rack in racks)
        {
            var box = rack.GetComponentInChildren<BoxCollider>(); if (box == null) continue;
            var t = box.transform; Vector3 half = box.size * 0.5f;
            // A pivot may lie on its side (Blender): the local axis that is up in the world.
            Vector3 up = t.InverseTransformDirection(Vector3.up); int yi = Mathf.Abs(up.x) > 0.7f ? 0 : Mathf.Abs(up.y) > 0.7f ? 1 : 2; int li = -1, wi = -1;
            for (int k = 0; k < 3; k++) if (k != yi) { if (li < 0) li = k; else wi = k; }
            if (box.size[li] * Mathf.Abs(t.lossyScale[li]) < box.size[wi] * Mathf.Abs(t.lossyScale[wi])) (li, wi) = (wi, li);
            for (int s = -1; s <= 1; s += 2)
            {
                int n = Mathf.RoundToInt((2f + 5f * frost) * each * F(0.6f, 1.3f));
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = box.center; p[li] += half[li] * F(-0.92f, 0.92f); p[wi] += half[wi] * s * 0.93f; p[yi] += half[yi] * Mathf.Sign(up[yi]);
                    var at = t.TransformPoint(p) + Vector3.down * 0.13f; float len = F(0.08f, 0.30f) * (0.5f + 1.1f * frost) * (F() < 0.12f ? 1.8f : 1f);
                    ice.Spike(at, at + Vector3.down * len, 0.012f + len * 0.05f, F(0f, 90f));
                }
            }
        }

        look.low = new GameObject("Cold room " + room.number); look.low.transform.SetParent(transform, false);
        look.high = new GameObject("Cold room top " + room.number); look.high.transform.SetParent(transform, false);
        void Add(Sheet sheet, string name, Material mat, GameObject under) { if (sheet.v.Count == 0) return; var m = sheet.Make(name); look.meshes.Add(m); Piece(name, m, mat, under.transform); }
        Add(floor, "Frost floor", _frost, look.low); Add(low, "Frost wall foot", _frost, look.low); Add(ice, "Ice", _ice, look.low);
        Add(walls, "Frost wall top", _frost, look.high); Add(high, "Icicles", _ice, look.high);
        look.high.SetActive(RoofLadder.WallsUp);
    }

    // ── every frame: what floats, breath and the edges of the screen ─────────────────────────────────────

    void Update()
    {
        _tick -= Time.unscaledDeltaTime;
        if (_tick <= 0f) { _tick = 1f; Rooms(); }
        var cam = Camera.main;
        if (_cam == null && cam != null) _cam = cam.GetComponentInParent<FreeLookCamera>() ?? FindAnyObjectByType<FreeLookCamera>();
        float edge = 0f;
        if (_frozen.Count > 0 && cam != null && RoofService.Instance is { } roof && roof.Grid != null)
        {
            var at = cam.transform.position;
            if (CoolingService.RoomAt(roof.Grid.WorldToCell(at)) is { } inside) edge = CoolingRules.Frost(inside.temp) * Mathf.Clamp01((roof.DeckWorldY + 1.5f - at.y) / 3f);
            if (Time.timeScale > 0f) { Twinkle(roof); Breath(at); }
        }
        if (edge > 0f || _screen != null) (_screen ??= ColdScreen.Create())?.Show(edge);
    }

    void Twinkle(RoofService roof)
    {
        var focus = _cam != null ? _cam.FocalPoint : Vector3.zero; focus.y = Mathf.Min(focus.y, roof.DeckWorldY - 3f);
        _owed = Mathf.Min(_owed + Time.deltaTime * 75f, 12f);
        while (_owed >= 1f)
        {
            _owed -= 1f;
            var flat = Random.insideUnitCircle * NearFocus; var p = focus + new Vector3(flat.x, 0f, flat.y); p.y = roof.Grid.Origin.y + Random.Range(1.4f, 8f);
            if (CoolingService.RoomAt(roof.Grid.WorldToCell(p)) is not { } r || Random.value > CoolingRules.Frost(r.temp)) continue;
            _sparkles.Emit(new ParticleSystem.EmitParams
            {
                position = p, velocity = new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.22f, -0.05f), Random.Range(-0.12f, 0.12f)), startLifetime = Random.Range(2.2f, 4.5f),
                startSize = Random.Range(0.07f, 0.2f), rotation = Random.Range(0f, 90f), startColor = Color.Lerp(new Color(0.65f, 0.88f, 1f), Color.white, Random.value),
            }, 1);
        }
    }

    void Breath(Vector3 eye)
    {
        var staff = EmployeeRegistry.Instance; if (staff == null) return;
        foreach (var e in staff.All)
        {
            if (e == null || (e.transform.position - eye).sqrMagnitude > 55f * 55f) continue;
            if (_breath.TryGetValue(e, out var b) && Time.time < b.next) continue;
            if (CoolingService.RoomAt(RoofService.Instance.Grid.WorldToCell(e.transform.position)) is not { } r || CoolingRules.Frost(r.temp) <= 0f || CoolingTechs.IsOnRoof(e.transform)) { _breath[e] = (b.head, Time.time + 1f); continue; }
            if (b.head == null)
                foreach (var a in e.GetComponentsInChildren<Animator>())
                    if (a.isHuman && a.GetComponentInChildren<SkinnedMeshRenderer>() is { enabled: true } && a.GetBoneTransform(HumanBodyBones.Head) is { } h) b.head = h;
            _breath[e] = (b.head, Time.time + Random.Range(2.3f, 3.6f));
            if (b.head == null) continue;
            float frost = CoolingRules.Frost(r.temp); Vector3 ahead = e.transform.forward, mouth = b.head.position + ahead * 0.17f + Vector3.up * 0.03f;
            for (int i = 0; i < 5; i++)
                _puffs.Emit(new ParticleSystem.EmitParams { position = mouth + ahead * (i * 0.03f), velocity = ahead * Random.Range(0.35f, 0.75f) + Vector3.up * Random.Range(0.05f, 0.25f) + Random.insideUnitSphere * 0.08f,
                    startLifetime = Random.Range(1.0f, 1.9f), startSize = Random.Range(0.3f, 0.55f) * (0.7f + 0.5f * frost), rotation = Random.Range(0f, 360f), startColor = Color.white }, 1);
        }
        if (_breath.Count > 300) _breath.Clear();
    }
}

/// <summary>Ice round the edges of the screen, under every button and never in the way of the mouse.</summary>
public sealed class ColdScreen
{
    readonly VisualElement _ice; float _shown;
    ColdScreen(VisualElement ice) => _ice = ice;

    public static ColdScreen Create()
    {
        var panel = SharedPanelSettings.Find(); var tex = Resources.Load<Texture2D>("Cold/ScreenIce");
        if (panel == null || tex == null) return null;
        var go = new GameObject("ColdScreen"); go.SetActive(false); Object.DontDestroyOnLoad(go);
        var doc = go.AddComponent<UIDocument>(); doc.panelSettings = panel; doc.sortingOrder = BuildModeTint.SortingOrder - 1; go.SetActive(true);
        var root = doc.rootVisualElement; root.pickingMode = PickingMode.Ignore;
        var ice = new VisualElement { name = "ColdScreenIce", pickingMode = PickingMode.Ignore };
        ice.style.position = Position.Absolute; ice.style.left = ice.style.right = ice.style.top = ice.style.bottom = 0;
        ice.style.backgroundImage = new StyleBackground(tex); ice.style.backgroundSize = new BackgroundSize(new Length(100, LengthUnit.Percent), new Length(100, LengthUnit.Percent));
        ice.style.opacity = 0f; ice.style.display = DisplayStyle.None;
        root.Add(ice);
        return new ColdScreen(ice);
    }

    public void Show(float amount)
    {
        float to = Mathf.MoveTowards(_shown, amount, Time.unscaledDeltaTime * 0.9f);
        if (Mathf.Approximately(to, _shown)) return;
        _shown = to; _ice.style.opacity = to; _ice.style.display = to > 0.005f ? DisplayStyle.Flex : DisplayStyle.None;
        float grow = Mathf.Lerp(1.35f, 1f, to); _ice.style.scale = new Scale(new Vector2(grow, grow));      // it creeps in
    }
}
