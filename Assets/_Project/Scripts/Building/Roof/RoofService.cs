using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GameCore.Building.Roof
{
    /// <summary>
    /// Owns the roof. The roof is DERIVED from the walls (never saved): every recompute snapshots the grid's wall and
    /// foundation cells and runs <see cref="RoofLayout.Compute"/>.
    ///
    /// At rest the roof is a set of chunk meshes (4 x 4 cells, one renderer each, five submeshes). While walls are
    /// being dragged, preview panels float over the cells that would get roof and ripple in from the walls. When the
    /// drag is committed they drop into place one by one (ripple order, small settle bounce, dust puff), the coping
    /// rises onto the walls, and when everything has landed the panels are merged into the chunks in the same frame
    /// (same vertices, so nothing visibly changes). Removed roof lifts away and shrinks.
    ///
    /// Three modes on the ROOF button (<see cref="RoofMode"/>). Regular: visible while the walls are fully raised, and
    /// WallSeeThrough fades it when zoomed in. Always on: solid at any zoom and wall height. Always off. Built roof
    /// chunks cast two-sided shadows so they block sunlight (with openings cut under skylights); previews and removals
    /// cast no shadows. Renderers have no colliders and sit on Ignore Raycast, so the roof never takes a click.
    /// </summary>
    public class RoofService : MonoBehaviour
    {
        public static RoofService Instance { get; private set; }

        public const int ChunkCells = 4;
        public const float DropHeight = 1.5f;
        public const float DropDuration = 0.34f;
        public const float RippleStep = 0.035f;
        public const float RippleMax = 0.45f;
        public const string ShowPrefKey = "Roof.Show";

        // ---------------------------------------------------------------- bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; _forceHidden = false; ForceShown = false; _showPref = -1; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureForScene();
        }

        private static void OnSceneLoaded(Scene s, LoadSceneMode m) => EnsureForScene();

        private static void EnsureForScene()
        {
            if (Instance != null) return;
            if (SceneLookup.Grid == null) return;   // menus etc.: no roof
            new GameObject("RoofService").AddComponent<RoofService>();
        }

        // ---------------------------------------------------------------- state

        private PlacementGrid _grid;
        private int _w, _h;
        private float _cs;
        private Transform _root;

        private bool[,] _walls, _found, _roof;           // committed state
        private float _deckY, _wallTopY;                 // relative to the grid origin
        private int _wallHash;

        private readonly Dictionary<Vector2Int, Chunk> _chunks = new Dictionary<Vector2Int, Chunk>();
        private readonly HashSet<Vector2Int> _animIn = new HashSet<Vector2Int>();        // roof cells still dropping
        private readonly HashSet<Vector2Int> _animCopingIn = new HashSet<Vector2Int>();  // coping still rising
        private readonly List<Panel> _panels = new List<Panel>();
        private readonly Dictionary<Vector2Int, Panel> _preview = new Dictionary<Vector2Int, Panel>();
        private readonly List<Rect> _skylightOpenings = new List<Rect>();

        private bool _dirty, _built;
        private int _previewHash;
        private float _nextConsistencyCheck;
        private float _lastTick;

        private Material[] _mats;
        private Material _previewMat;
        private ParticleSystem _dust;

        private static bool _forceHidden;
        private static int _showPref = -1;   // cached PlayerPrefs value (the HUD reads Mode every frame)

        private class Chunk
        {
            public GameObject go;
            public MeshFilter mf;
            public MeshRenderer mr;
            public Mesh mesh;
        }

        private class Panel
        {
            public GameObject go;
            public Mesh mesh;
            public Vector2Int cell;
            public bool coping, preview, removing;
            public float delay, t;
            public Vector3 restLocal;
            public Vector3 startLocal;   // removal starts here (rest, or wherever a live drop was)
            public bool landed;
        }

        // ---------------------------------------------------------------- public API

        /// <summary>Recompute at the end of this frame (a wall was placed, deleted, moved, undone or redone).</summary>
        public void MarkDirty() => _dirty = true;

        public bool IsDirty => _dirty;

        /// <summary>Roof the walls WOULD make if the drag were committed now: floating preview panels.</summary>
        public void Preview(IReadOnlyList<Vector2Int> pendingRoots, Vector2Int[] offsets)
        {
            if (!EnsureGrid() || !_built) return;

            int hash = 17;
            if (pendingRoots != null)
                foreach (var r in pendingRoots) hash = hash * 31 + r.x * 7919 + r.y;
            if (offsets != null) foreach (var o in offsets) hash = hash * 31 + o.x * 131 + o.y;
            if (hash == _previewHash) return;
            _previewHash = hash;

            var walls = (bool[,])_walls.Clone();
            if (pendingRoots != null && offsets != null)
                foreach (var r in pendingRoots)
                    foreach (var o in offsets)
                    {
                        var c = r + o;
                        if (c.x >= 0 && c.y >= 0 && c.x < _w && c.y < _h) walls[c.x, c.y] = true;
                    }

            var roof = RoofLayout.Compute(walls, _found);
            var dist = DistanceFromWalls(walls, roof);

            // Remove preview panels no longer wanted.
            var gone = new List<Vector2Int>();
            foreach (var kv in _preview)
                if (!roof[kv.Key.x, kv.Key.y] || _roof[kv.Key.x, kv.Key.y]) gone.Add(kv.Key);
            foreach (var c in gone) { DestroyPanel(_preview[c]); _preview.Remove(c); }

            // Add new ones, rippling in from the walls.
            var builder = Builder();
            for (int x = 0; x < _w; x++)
                for (int y = 0; y < _h; y++)
                {
                    if (!roof[x, y] || _roof[x, y]) continue;
                    var c = new Vector2Int(x, y);
                    if (_preview.ContainsKey(c)) continue;
                    var p = MakeCellPanel(builder, c, roof, walls, true);
                    p.delay = Mathf.Min(dist[x, y] * RippleStep, RippleMax);
                    p.go.transform.localScale = new Vector3(1f, 1f, 1f) * 0.001f;
                    _preview[c] = p;
                }
        }

        public void ClearPreview()
        {
            foreach (var p in _preview.Values) DestroyPanel(p);
            _preview.Clear();
            _previewHash = 0;
        }

        /// <summary>Updates rectangular skylight openings (grid-local XZ metres) cut out of the roof deck so real
        /// sunlight passes through. Rebuilds only chunks overlapping old or new openings.</summary>
        public void SetSkylightOpenings(IReadOnlyList<Rect> gridRects)
        {
            if (RectListsEqual(_skylightOpenings, gridRects)) return;
            var touched = new HashSet<Vector2Int>();
            if (_built && _cs > 0f)
            {
                MarkRectChunks(touched, _skylightOpenings);
                MarkRectChunks(touched, gridRects);
            }
            _skylightOpenings.Clear();
            if (gridRects != null)
            {
                for (int i = 0; i < gridRects.Count; i++)
                {
                    var r = gridRects[i];
                    if (r.width > 1e-4f && r.height > 1e-4f) _skylightOpenings.Add(r);
                }
            }
            if (_built && touched.Count > 0)
            {
                RebuildChunks(touched);
                ApplyVisibility();
            }
        }

        private static bool RectListsEqual(List<Rect> a, IReadOnlyList<Rect> b)
        {
            int countB = b == null ? 0 : b.Count;
            if (a.Count != countB) return false;
            for (int i = 0; i < countB; i++)
            {
                var ra = a[i]; var rb = b[i];
                if (Mathf.Abs(ra.xMin - rb.xMin) > 1e-3f || Mathf.Abs(ra.yMin - rb.yMin) > 1e-3f ||
                    Mathf.Abs(ra.xMax - rb.xMax) > 1e-3f || Mathf.Abs(ra.yMax - rb.yMax) > 1e-3f)
                    return false;
            }
            return true;
        }

        private void MarkRectChunks(HashSet<Vector2Int> chunks, IReadOnlyList<Rect> rects)
        {
            if (rects == null || _cs <= 0f) return;
            float chunkWorld = ChunkCells * _cs;
            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];
                int cx0 = Mathf.Max(0, Mathf.FloorToInt((r.xMin - RoofMeshBuilder.SeamWidth) / chunkWorld));
                int cx1 = Mathf.Min((_w - 1) / ChunkCells, Mathf.FloorToInt((r.xMax + RoofMeshBuilder.SeamWidth) / chunkWorld));
                int cy0 = Mathf.Max(0, Mathf.FloorToInt((r.yMin - RoofMeshBuilder.SeamWidth) / chunkWorld));
                int cy1 = Mathf.Min((_h - 1) / ChunkCells, Mathf.FloorToInt((r.yMax + RoofMeshBuilder.SeamWidth) / chunkWorld));
                for (int cx = cx0; cx <= cx1; cx++)
                    for (int cy = cy0; cy <= cy1; cy++)
                        chunks.Add(new Vector2Int(cx, cy));
            }
        }

        /// <summary>After a save loads: rebuild everything at once, no animation.</summary>
        public void RebuildInstant()
        {
            if (!EnsureGrid()) return;
            ClearPreview();
            foreach (var p in _panels) DestroyPanel(p);
            _panels.Clear();
            _animIn.Clear(); _animCopingIn.Clear();
            _skylightOpenings.Clear();
            var tops = new List<float>();
            Snapshot(out _walls, out _found, tops);
            ApplyHeights(tops);
            _roof = RoofLayout.Compute(_walls, _found);
            _wallHash = WallHash(_walls);
            foreach (var ch in _chunks.Values) { if (ch.go != null) Destroy(ch.go); if (ch.mesh != null) Destroy(ch.mesh); }
            _chunks.Clear();
            RebuildChunks(null);
            _built = true;
            _dirty = false;
            Version++;
            ApplyVisibility();
        }

        public bool HasRoofAt(Vector2Int cell) =>
            _roof != null && cell.x >= 0 && cell.y >= 0 && cell.x < _w && cell.y < _h && _roof[cell.x, cell.y];

        public IEnumerable<Renderer> ChunkRenderers
        {
            get { foreach (var ch in _chunks.Values) if (ch.mr != null) yield return ch.mr; }
        }

        /// <summary>Renderers of roof panels still dropping in (not the preview, not removals).</summary>
        public IEnumerable<Renderer> PanelRenderers
        {
            get
            {
                foreach (var p in _panels)
                    if (!p.removing && p.go != null) { var mr = p.go.GetComponent<MeshRenderer>(); if (mr != null) yield return mr; }
            }
        }

        public PlacementGrid Grid => _grid;

        // What stands on the roof (cooling units, 2026-12-24) needs the walls it was worked out from, and how high the deck is.
        public bool Built => _built;
        /// <summary>Goes up whenever the walls, the floor or the roof were worked out again.</summary>
        public int Version { get; private set; }
        public bool[,] Walls => _walls;
        public bool[,] Floor => _found;
        public float DeckWorldY => (_grid != null ? _grid.Origin.y : 0f) + _deckY;

        public bool HasWallAt(Vector2Int cell) =>
            _walls != null && cell.x >= 0 && cell.y >= 0 && cell.x < _w && cell.y < _h && _walls[cell.x, cell.y];

        public Renderer ChunkRendererAt(Vector2Int cell) =>
            _chunks.TryGetValue(new Vector2Int(cell.x / ChunkCells, cell.y / ChunkCells), out var ch) ? ch.mr : null;

        /// <summary>Something for the roof is on the mouse: show the roof whatever the ROOF button says.</summary>
        public static bool ForceShown;

        /// <summary>World-space bounds of every chunk (for the see-through corridor test).</summary>
        public IEnumerable<(Renderer r, Bounds b)> ChunkBounds
        {
            get { foreach (var ch in _chunks.Values) if (ch.mr != null) yield return (ch.mr, ch.mr.bounds); }
        }

        /// <summary>The player's ROOF button (saved). The numbers are the saved ones: 0 and 1 are the old off / on.</summary>
        public enum RoofMode { Off = 0, Regular = 1, AlwaysOn = 2 }

        public RoofMode Mode
        {
            get { if (_showPref < 0) _showPref = Mathf.Clamp(PlayerPrefs.GetInt(ShowPrefKey, 1), 0, 2); return (RoofMode)_showPref; }
            set { _showPref = (int)value; PlayerPrefs.SetInt(ShowPrefKey, _showPref); PlayerPrefs.Save(); ApplyVisibility(); }
        }

        /// <summary>One press of the ROOF button: regular, always on, always off, and round again.</summary>
        public static RoofMode Next(RoofMode m) =>
            m == RoofMode.Regular ? RoofMode.AlwaysOn : m == RoofMode.AlwaysOn ? RoofMode.Off : RoofMode.Regular;

        /// <summary>How far the camera's orbit centre goes up while the roof is always on: to the roof surface over the roof,
        /// easing to nothing over the first few squares outside, so trucks in the yard can still be looked at close up.</summary>
        public static float CameraLift(Vector3 focus)
        {
            const int Reach = 6;
            var s = Instance;
            if (s == null || !s._built || s.Mode != RoofMode.AlwaysOn || !s.Visible) return 0f;
            float up = s.DeckWorldY - focus.y;
            if (up <= 0f) return 0f;
            var at = (focus - s._grid.Origin) / s._cs;
            var c = new Vector2Int(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z));
            if (s.HasRoofAt(c)) return up;
            float near = Reach;
            for (int x = -Reach; x <= Reach; x++)
                for (int y = -Reach; y <= Reach; y++)
                {
                    var n = new Vector2Int(c.x + x, c.y + y);
                    if (!s.HasRoofAt(n)) continue;
                    float dx = Mathf.Max(0f, Mathf.Abs(at.x - n.x - 0.5f) - 0.5f), dy = Mathf.Max(0f, Mathf.Abs(at.z - n.y - 0.5f) - 0.5f);
                    near = Mathf.Min(near, Mathf.Sqrt(dx * dx + dy * dy));
                }
            return up * Mathf.SmoothStep(1f, 0f, near / Reach);
        }

        /// <summary>HAL playtest blocks hide the roof without touching the player's setting.</summary>
        public static bool ForceHidden
        {
            get => _forceHidden;
            set { _forceHidden = value; if (Instance != null) Instance.ApplyVisibility(); }
        }

        // The second floor view still wins over "always on": it is there to look under the roof.
        public bool Visible => !_forceHidden && !FloorView.DeckShown &&
                               (Mode == RoofMode.AlwaysOn || ((Mode == RoofMode.Regular || ForceShown) && WallsFullyRaised()));

        // ---------------------------------------------------------------- lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            gameObject.AddComponent<RoofDecor>();
            _mats = new[]
            {
                Resources.Load<Material>("Materials/Roof/RoofMembrane"),
                Resources.Load<Material>("Materials/Roof/RoofSeam"),
                Resources.Load<Material>("Materials/Roof/RoofCoping"),
                Resources.Load<Material>("Materials/Roof/RoofInsulation"),
                Resources.Load<Material>("Materials/Roof/RoofSteel"),
            };
            _previewMat = Resources.Load<Material>("Materials/Roof/RoofPreview");
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var ch in _chunks.Values) if (ch.mesh != null) Destroy(ch.mesh);
            _chunks.Clear();
            foreach (var p in _panels) DestroyPanel(p);
            _panels.Clear();
            foreach (var p in _preview.Values) DestroyPanel(p);
            _preview.Clear();
            if (_dust != null) { var pr = _dust.GetComponent<ParticleSystemRenderer>(); if (pr != null && pr.sharedMaterial != null) Destroy(pr.sharedMaterial); }
        }

        private void Start()
        {
            if (EnsureGrid()) RebuildInstant();
        }

        private bool _lastVisible = true;

        private void LateUpdate()
        {
            if (!EnsureGrid()) return;
            if (!_built) { RebuildInstant(); return; }

            // Safety net: walls changed through a path that did not call MarkDirty (HAL builds, moves, scripts).
            if (Time.unscaledTime >= _nextConsistencyCheck)
            {
                _nextConsistencyCheck = Time.unscaledTime + 1f;
                Snapshot(out var w, out _);
                if (WallHash(w) != _wallHash) _dirty = true;
            }

            if (_dirty) { _dirty = false; Recompute(); }

            bool vis = Visible;
            if (vis != _lastVisible) { _lastVisible = vis; ApplyVisibility(); }

            AnimatePreview();
            AnimatePanels();
        }

        // ---------------------------------------------------------------- recompute

        private void Recompute()
        {
            var tops = new List<float>();
            Snapshot(out var walls, out var found, tops);
            bool heightMoved = ApplyHeights(tops);
            var roof = RoofLayout.Compute(walls, found);

            var oldRoof = _roof; var oldWalls = _walls;
            _walls = walls; _found = found; _roof = roof;
            Version++;
            _wallHash = WallHash(walls);

            var touchedChunks = new HashSet<Vector2Int>();
            var dist = DistanceFromWalls(walls, roof);
            var builder = Builder();

            for (int x = 0; x < _w; x++)
                for (int y = 0; y < _h; y++)
                {
                    bool was = oldRoof[x, y], now = roof[x, y];
                    bool copingWas = NeedsCoping(oldWalls, oldRoof, x, y), copingNow = NeedsCoping(walls, roof, x, y);
                    bool wallChanged = oldWalls[x, y] != walls[x, y];
                    var c = new Vector2Int(x, y);

                    if (was != now || copingWas != copingNow || wallChanged)
                        MarkNeighbourhood(touchedChunks, c);

                    if (now && !was)
                    {
                        // Drop in: from the preview panel if there is one, else a fresh panel.
                        if (_preview.TryGetValue(c, out var pv)) { DestroyPanel(pv); _preview.Remove(c); }
                        var p = MakeCellPanel(builder, c, roof, walls, false);
                        p.delay = Mathf.Min(dist[x, y] * RippleStep, RippleMax);
                        p.go.transform.localPosition = p.restLocal + Vector3.up * DropHeight;
                        _panels.Add(p);
                        _animIn.Add(c);
                    }
                    else if (was && !now)
                    {
                        var p = MakeCellPanel(builder, c, oldRoof, oldWalls, false);
                        p.removing = true;
                        StartRemovalFromLiveDrop(p, c, false);
                        _panels.Add(p);
                    }

                    if (copingNow && !copingWas)
                    {
                        var p = MakeCopingPanel(builder, c, roof, walls);
                        p.delay = Mathf.Min(0.08f + NearestRoofDelay(dist, x, y), RippleMax);
                        p.go.transform.localPosition = p.restLocal + Vector3.down * (RoofMeshBuilder.CopingHeight + 0.15f);
                        _panels.Add(p);
                        _animCopingIn.Add(c);
                    }
                    else if (copingWas && !copingNow)
                    {
                        var p = MakeCopingPanel(builder, c, oldRoof, oldWalls);
                        p.removing = true;
                        StartRemovalFromLiveDrop(p, c, true);
                        _panels.Add(p);
                    }
                }

            ClearPreview();
            RebuildChunks(heightMoved ? null : touchedChunks);
            ApplyVisibility();
        }

        /// <summary>A cell (or coping) taken away while its drop is still running: end that drop at once and lift
        /// the removal from where the falling panel is now, so nothing keeps falling onto walls that are gone.</summary>
        private void StartRemovalFromLiveDrop(Panel removal, Vector2Int c, bool coping)
        {
            removal.startLocal = removal.restLocal;
            var anim = coping ? _animCopingIn : _animIn;
            if (!anim.Remove(c)) return;
            for (int i = _panels.Count - 1; i >= 0; i--)
            {
                var live = _panels[i];
                if (live.removing || live.coping != coping || live.cell != c) continue;
                if (live.go != null) removal.startLocal = live.go.transform.localPosition;
                DestroyPanel(live);
                _panels.RemoveAt(i);
            }
            if (removal.go != null) removal.go.transform.localPosition = removal.startLocal;
        }

        private float NearestRoofDelay(int[,] dist, int x, int y)
        {
            int best = int.MaxValue;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= _w || ny >= _h || !_roof[nx, ny]) continue;
                    best = Mathf.Min(best, dist[nx, ny]);
                }
            return best == int.MaxValue ? 0f : best * RippleStep;
        }

        private void MarkNeighbourhood(HashSet<Vector2Int> chunks, Vector2Int c)
        {
            // A change can alter a neighbour's exposed edges or coping shape, which may live in the next chunk.
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int nx = c.x + dx, ny = c.y + dy;
                    if (nx < 0 || ny < 0 || nx >= _w || ny >= _h) continue;
                    chunks.Add(new Vector2Int(nx / ChunkCells, ny / ChunkCells));
                }
        }

        private static bool NeedsCoping(bool[,] walls, bool[,] roof, int x, int y)
        {
            if (!walls[x, y]) return false;
            int w = walls.GetLength(0), h = walls.GetLength(1);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < w && ny < h && roof[nx, ny]) return true;
                }
            return false;
        }

        // ---------------------------------------------------------------- chunks

        private RoofMeshBuilder Builder() => new RoofMeshBuilder(_cs, Vector3.zero, _deckY, _wallTopY);

        /// <summary>Rebuild the given chunks (null = all). Cells and coping still animating in are left out; their
        /// panels fill the gap until they land.</summary>
        private void RebuildChunks(HashSet<Vector2Int> which)
        {
            var keys = new List<Vector2Int>();
            if (which == null)
            {
                for (int cx = 0; cx * ChunkCells < _w; cx++)
                    for (int cy = 0; cy * ChunkCells < _h; cy++) keys.Add(new Vector2Int(cx, cy));
            }
            else keys.AddRange(which);

            var parts = new RoofMeshBuilder.MeshParts();
            var chunkOpenings = new List<Rect>();
            foreach (var key in keys)
            {
                parts.Clear();
                chunkOpenings.Clear();
                var origin = new Vector3(key.x * ChunkCells * _cs, 0f, key.y * ChunkCells * _cs);
                int xEnd = Mathf.Min(_w, (key.x + 1) * ChunkCells);
                int yEnd = Mathf.Min(_h, (key.y + 1) * ChunkCells);
                var chunkRect = Rect.MinMaxRect(
                    key.x * ChunkCells * _cs - RoofMeshBuilder.SeamWidth,
                    key.y * ChunkCells * _cs - RoofMeshBuilder.SeamWidth,
                    xEnd * _cs + RoofMeshBuilder.SeamWidth,
                    yEnd * _cs + RoofMeshBuilder.SeamWidth);
                for (int i = 0; i < _skylightOpenings.Count; i++)
                    if (_skylightOpenings[i].Overlaps(chunkRect)) chunkOpenings.Add(_skylightOpenings[i]);

                var b = new RoofMeshBuilder(_cs, origin, _deckY, _wallTopY);
                var openingsArg = chunkOpenings.Count > 0 ? chunkOpenings : null;
                for (int x = key.x * ChunkCells; x < xEnd; x++)
                    for (int y = key.y * ChunkCells; y < yEnd; y++)
                    {
                        var c = new Vector2Int(x, y);
                        if (_roof[x, y] && !_animIn.Contains(c)) b.AddCell(c, _roof, _walls, parts, openingsArg);
                        if (NeedsCoping(_walls, _roof, x, y) && !_animCopingIn.Contains(c)) b.AddCoping(c, _roof, _walls, parts);
                    }

                _chunks.TryGetValue(key, out var ch);
                if (parts.IsEmpty)
                {
                    if (ch != null) { if (ch.go != null) Destroy(ch.go); if (ch.mesh != null) Destroy(ch.mesh); _chunks.Remove(key); }
                    continue;
                }
                if (ch == null)
                {
                    ch = new Chunk { go = new GameObject($"RoofChunk_{key.x}_{key.y}") };
                    ch.go.layer = 2; // Ignore Raycast
                    ch.go.transform.SetParent(_root, false);
                    ch.go.transform.localPosition = origin;
                    ch.mf = ch.go.AddComponent<MeshFilter>();
                    ch.mr = ch.go.AddComponent<MeshRenderer>();
                    ch.mr.sharedMaterials = _mats;
                    // Single-sided membrane quads need two-sided shadow casting to block sunlight reliably.
                    ch.mr.shadowCastingMode = ShadowCastingMode.TwoSided;
                    ch.mr.receiveShadows = true;
                    ch.mesh = new Mesh();
                    ch.mesh.MarkDynamic();
                    _chunks[key] = ch;
                }
                parts.ToMesh(ch.mesh);
                ch.mf.sharedMesh = ch.mesh;
                ch.mr.enabled = Visible;
            }
        }

        // ---------------------------------------------------------------- panels

        private Panel MakeCellPanel(RoofMeshBuilder unused, Vector2Int c, bool[,] roof, bool[,] walls, bool preview)
        {
            var origin = new Vector3(c.x * _cs, 0f, c.y * _cs);
            var b = new RoofMeshBuilder(_cs, origin, _deckY, _wallTopY);
            var parts = new RoofMeshBuilder.MeshParts();
            b.AddCell(c, roof, walls, parts, preview ? null : _skylightOpenings);
            return MakePanel(parts, origin, c, false, preview);
        }

        private Panel MakeCopingPanel(RoofMeshBuilder unused, Vector2Int c, bool[,] roof, bool[,] walls)
        {
            var origin = new Vector3(c.x * _cs, 0f, c.y * _cs);
            var b = new RoofMeshBuilder(_cs, origin, _deckY, _wallTopY);
            var parts = new RoofMeshBuilder.MeshParts();
            b.AddCoping(c, roof, walls, parts);
            return MakePanel(parts, origin, c, true, false);
        }

        private Panel MakePanel(RoofMeshBuilder.MeshParts parts, Vector3 origin, Vector2Int c, bool coping, bool preview)
        {
            var go = new GameObject(preview ? "RoofPreview" : coping ? "RoofCopingPanel" : "RoofPanel") { layer = 2 };
            go.transform.SetParent(_root, false);
            go.transform.localPosition = origin;
            var mesh = parts.ToMesh();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (preview)
            {
                var arr = new Material[RoofMeshBuilder.SubCount];
                for (int i = 0; i < arr.Length; i++) arr[i] = _previewMat;
                mr.sharedMaterials = arr;
                // Preview hovers where the drop will start.
                go.transform.localPosition = origin + Vector3.up * DropHeight;
            }
            else mr.sharedMaterials = _mats;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.enabled = preview || Visible;
            return new Panel { go = go, mesh = mesh, cell = c, coping = coping, preview = preview, restLocal = origin };
        }

        private void DestroyPanel(Panel p)
        {
            if (p == null) return;
            if (p.go != null) Destroy(p.go);
            if (p.mesh != null) Destroy(p.mesh);
        }

        private void AnimatePreview()
        {
            if (_preview.Count == 0) return;
            float dt = Time.unscaledDeltaTime;
            float bob = Mathf.Sin(Time.unscaledTime * 2.2f) * 0.06f;
            bool appeared = false;
            foreach (var p in _preview.Values)
            {
                if (p.go == null) continue;
                p.t += dt;
                float k = Mathf.Clamp01((p.t - p.delay) / 0.18f);
                if (k > 0f && !p.landed) { p.landed = true; appeared = true; }
                float s = Mathf.Max(0.001f, EaseOutBack(k));
                p.go.transform.localScale = new Vector3(s, 1f, s);
                p.go.transform.localPosition = p.restLocal + CentreShift(s) + Vector3.up * (DropHeight + bob);
            }
            if (appeared) Tick();
        }

        private void AnimatePanels()
        {
            if (_panels.Count == 0) return;
            float dt = Time.unscaledDeltaTime;
            bool anyLanding = false;
            var finishedChunks = new HashSet<Vector2Int>();

            for (int i = _panels.Count - 1; i >= 0; i--)
            {
                var p = _panels[i];
                if (p.go == null) { _panels.RemoveAt(i); continue; }
                p.t += dt;

                if (p.removing)
                {
                    float k = Mathf.Clamp01(p.t / 0.3f);
                    p.go.transform.localPosition = p.startLocal + Vector3.up * (0.5f * k);
                    float s = Mathf.Max(0.001f, 1f - k);
                    p.go.transform.localScale = new Vector3(s, s, s);
                    p.go.transform.localPosition += CentreShift(s);
                    if (k >= 1f) { DestroyPanel(p); _panels.RemoveAt(i); }
                    continue;
                }

                float u = Mathf.Clamp01((p.t - p.delay) / DropDuration);
                float e = EaseOutBack(u);
                if (p.coping)
                    p.go.transform.localPosition = p.restLocal + Vector3.down * ((RoofMeshBuilder.CopingHeight + 0.15f) * (1f - e));
                else
                    p.go.transform.localPosition = p.restLocal + Vector3.up * (DropHeight * (1f - e));

                if (u >= 1f && !p.landed)
                {
                    p.landed = true;
                    p.go.transform.localPosition = p.restLocal;
                    if (!p.coping) { anyLanding = true; Puff(p.cell); }
                }
            }

            if (anyLanding && Visible) Tick();

            // When EVERYTHING animating in has landed, merge into the chunks and drop the panels in one frame.
            bool allLanded = true;
            foreach (var p in _panels) if (!p.removing && !p.landed) { allLanded = false; break; }
            if (allLanded && (_animIn.Count > 0 || _animCopingIn.Count > 0))
            {
                foreach (var c in _animIn) MarkNeighbourhood(finishedChunks, c);
                foreach (var c in _animCopingIn) MarkNeighbourhood(finishedChunks, c);
                _animIn.Clear(); _animCopingIn.Clear();
                RebuildChunks(finishedChunks);
                for (int i = _panels.Count - 1; i >= 0; i--)
                    if (!_panels[i].removing) { DestroyPanel(_panels[i]); _panels.RemoveAt(i); }
            }
        }

        /// <summary>Panels are built with their origin at the cell corner; scaling them by s about the cell CENTRE
        /// needs this shift.</summary>
        private Vector3 CentreShift(float s) => new Vector3(_cs * 0.5f * (1f - s), 0f, _cs * 0.5f * (1f - s));

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.25f, c3 = c1 + 1f;
            float x = t - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        private void Tick()
        {
            if (Time.unscaledTime - _lastTick < 0.08f) return;
            _lastTick = Time.unscaledTime;
            AudioManager.Play("NewCell");
        }

        // ---------------------------------------------------------------- dust

        private void Puff(Vector2Int c)
        {
            if (!Visible) return;
            if (_dust == null) _dust = DustPuff.Make("RoofDust", transform);
            if (_dust == null) return;
            var world = _grid.Origin + new Vector3((c.x + 0.5f) * _cs, _deckY + 0.05f, (c.y + 0.5f) * _cs);
            var ep = new ParticleSystem.EmitParams { position = world, applyShapeToPosition = true };
            _dust.Emit(ep, 5);
        }

        // ---------------------------------------------------------------- visibility

        private static bool WallsFullyRaised()
        {
            var wv = WallVisibilityManager.Instance;
            return wv == null || wv.CurrentMode == WallVisibilityManager.WallVisibilityMode.Full;
        }

        private void ApplyVisibility()
        {
            bool vis = Visible;
            _lastVisible = vis;
            foreach (var ch in _chunks.Values) if (ch.mr != null) ch.mr.enabled = vis;
            foreach (var p in _panels) if (p.go != null) { var mr = p.go.GetComponent<MeshRenderer>(); if (mr != null) mr.enabled = vis; }
        }

        // ---------------------------------------------------------------- grid snapshot

        private bool EnsureGrid()
        {
            if (_grid != null) return true;
            _grid = SceneLookup.Grid;
            if (_grid == null) return false;
            _grid.EnsureInitialized();
            _w = _grid.Width; _h = _grid.Height; _cs = _grid.CellSize;
            _walls = new bool[_w, _h]; _found = new bool[_w, _h]; _roof = new bool[_w, _h];
            var rootGo = new GameObject("Roof") { layer = 2 };
            _root = rootGo.transform;
            _root.SetParent(transform, false);
            _root.position = _grid.Origin;
            return true;
        }

        private void Snapshot(out bool[,] walls, out bool[,] found, List<float> wallTops = null)
        {
            walls = new bool[_w, _h];
            found = new bool[_w, _h];
            for (int x = 0; x < _w; x++)
                for (int y = 0; y < _h; y++)
                {
                    var list = _grid.GetObjectsInCell(new Vector2Int(x, y));
                    if (list == null) continue;
                    foreach (var e in list)
                    {
                        if (e.isBuffer || e.data == null) continue;
                        if (e.instance != null && !e.instance.activeInHierarchy) continue;
                        if (e.data.category == "Walls")
                        {
                            walls[x, y] = true;
                            if (wallTops != null && e.data.objName == "Wall") wallTops.Add(_grid.GetStackHeight(new Vector2Int(x, y)));
                        }
                        else if (e.data.objName != null && e.data.objName.StartsWith("Foundation", System.StringComparison.Ordinal)) found[x, y] = true;
                    }
                }
        }

        /// <summary>Deck height from the real wall tops: the median of EVERY plain wall piece (one height for the whole
        /// roof). Returns true when it moved, so the caller rebuilds every chunk (no steps between chunks).</summary>
        private bool ApplyHeights(List<float> wallTops)
        {
            float wallTop = 1.06f + 0.05f + RoofCeiling.StandardWallHeight;
            if (wallTops.Count > 0) { wallTops.Sort(); wallTop = wallTops[wallTops.Count / 2]; }
            bool changed = Mathf.Abs(wallTop - _wallTopY) > 0.005f;
            _wallTopY = wallTop;
            _deckY = wallTop - RoofCeiling.ParapetHeight;
            return changed;
        }

        private static int WallHash(bool[,] walls)
        {
            unchecked
            {
                int h = 17;
                int w = walls.GetLength(0), hh = walls.GetLength(1);
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < hh; y++)
                        if (walls[x, y]) h = h * 31 + x * 9973 + y;
                return h;
            }
        }

        /// <summary>Steps from the nearest wall, over roof cells (for the ripple order).</summary>
        private int[,] DistanceFromWalls(bool[,] walls, bool[,] roof)
        {
            var d = new int[_w, _h];
            var q = new Queue<Vector2Int>();
            for (int x = 0; x < _w; x++)
                for (int y = 0; y < _h; y++)
                {
                    d[x, y] = int.MaxValue;
                    if (walls[x, y]) { d[x, y] = 0; q.Enqueue(new Vector2Int(x, y)); }
                }
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                foreach (var o in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                {
                    var n = c + o;
                    if (n.x < 0 || n.y < 0 || n.x >= _w || n.y >= _h || !roof[n.x, n.y] || d[n.x, n.y] != int.MaxValue) continue;
                    d[n.x, n.y] = d[c.x, c.y] + 1;
                    q.Enqueue(n);
                }
            }
            for (int x = 0; x < _w; x++) for (int y = 0; y < _h; y++) if (d[x, y] == int.MaxValue) d[x, y] = 0;
            return d;
        }
    }
}
