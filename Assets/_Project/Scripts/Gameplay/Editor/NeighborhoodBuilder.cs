using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the Synty neighborhood around the warehouse lot (Tad, 2026-12-07): streets on a 5 m lattice,
/// curbed sidewalks, street lights, trees, parked cars, industrial blocks next to the lot, a mixed
/// town ring, a dense skyline ring, clouds and the Synty sky. A road runs from the south edge of the
/// map up the middle avenue to the guard shack's gate.
///
/// Layout (world metres, lot = the 150 m yard plane at +-75):
///   ring roads at |z| = 80 / 150 / 220 and x = 7.24 +- 85/90, 7.24 +- 155/145, 7.24 +- 225/215 (x lines are
///   shifted so the middle avenue lines up with the guard shack at x 7.24); avenues x = 7.24 and z = 0 out to the
///   map edge. Industrial blocks inside ring B, mixed town to ring C, skyline blocks beyond.
///
/// Roads and sidewalks (thousands of tiles) are merged into a few meshes saved in
/// Assets/_Project/Environment/Neighborhood/NeighborhoodGround.asset. Buildings, trees, lamps and props are plain
/// (unpacked) static copies so they can be moved by hand. Everything is on the "Scenery" layer with no
/// colliders; the three NavMesh surfaces are set to ignore that layer.
/// </summary>
public static class NeighborhoodBuilder
{
    const string Root = "Neighborhood";
    const string OutDir = "Assets/_Project/Environment/Neighborhood";
    const string PrefabPath = OutDir + "/Neighborhood.prefab";
    const string GroundAssetPath = OutDir + "/NeighborhoodGround.asset";
    const string S = "Assets/Synty/";

    // ── Lattice ──────────────────────────────────────────────────────────────
    const float Cell = 5f;
    const float AvenueX = 7.24f;                 // guard shack centre x (cell 55, rot 180, save slot 2)
    const float OX = AvenueX - 335f;             // x lattice origin: 7.24 falls on a cell boundary +-5
    const float OZ = -335f;
    const int N = 134;                           // 670 m square
    const float RoadY = 0.02f;                   // road surface (yard plane is at 0, Neighborhood_Plane at -0.15)
    const float WalkTop = 0.12f;                 // sidewalk top
    const float GrassY = -0.15f;
    const float LotHalf = 75f;                   // YardGroundPlane: 150 m square
    const float DrivewayEndZ = -15f;             // just past the guard shack's gate arms
    const int Seed = 20261207;
    const int TrafficCars = 6;

    enum C : byte { Free, Road, Walk, Lot }
    static C[,] _cell;
    static bool[,] _h, _v;                       // road cell belongs to an along-X / along-Z road

    struct Line { public bool alongX; public float c, a, b; public Line(bool ax, float c, float a, float b) { alongX = ax; this.c = c; this.a = a; this.b = b; } }
    static readonly List<Line> Lines = new List<Line>();

    static System.Random _rng;
    static Transform _root, _bld, _trees, _props, _lamps, _sky, _clouds, _groundTmp;
    static readonly List<Rect> _occupied = new List<Rect>();
    static readonly List<Vector3> _lampHeads = new List<Vector3>();
    static readonly List<Vector3> _bulbs = new List<Vector3>();
    static readonly List<Quaternion> _bulbRot = new List<Quaternion>();
    static readonly Dictionary<GameObject, Bounds> _localBounds = new Dictionary<GameObject, Bounds>();
    static int _sceneryLayer;

    static float X(int i) => OX + (i + 0.5f) * Cell;
    static float Z(int j) => OZ + (j + 0.5f) * Cell;
    static int I(float x) => Mathf.FloorToInt((x - OX) / Cell);
    static int J(float z) => Mathf.FloorToInt((z - OZ) / Cell);
    static bool In(int i, int j) => i >= 0 && j >= 0 && i < N && j < N;

    // ── Prefabs ──────────────────────────────────────────────────────────────
    static GameObject P(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(S + path + ".prefab");
    static GameObject RoadHalf => P("PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Road_Half_01");
    static GameObject RoadSmall => P("PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Road_Small_01");
    static GameObject Crossing => P("PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Road_Crossing_01");
    static GameObject Walk => P("PolygonShops/Prefabs/Environments/SM_Env_Sidewalk_Straight_02");
    static GameObject StreetLight => P("PolygonShops/Prefabs/Props/SM_Prop_Streetlight_01");
    static GameObject ParkLight => P("PolygonMapsPlaza/Prefabs/SM_Prop_Light_Post_01");
    static GameObject Car => P("PolygonMapsPlaza/Prefabs/SM_Prop_Veh_Car_01");
    static GameObject Parking => P("PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Road_Parking_01");

    static GameObject[] List(params string[] p) => p.Select(P).Where(g => g != null).ToArray();
    static GameObject[] Industrial => List(
        "SimpleBuildings/Prefabs/factory_large_green", "SimpleBuildings/Prefabs/factory_large_red", "SimpleBuildings/Prefabs/factory_large_tan",
        "SimpleBuildings/Prefabs/factory_large_corner_green", "SimpleBuildings/Prefabs/factory_large_corner_red", "SimpleBuildings/Prefabs/factory_large_corner_tan",
        "SimpleBuildings/Prefabs/factory_large_single_green", "SimpleBuildings/Prefabs/factory_large_single_red", "SimpleBuildings/Prefabs/factory_large_single_tan",
        "SimpleBuildings/Prefabs/factory_medium_green", "SimpleBuildings/Prefabs/factory_medium_red", "SimpleBuildings/Prefabs/factory_medium_tan",
        "SimpleBuildings/Prefabs/factory_small_green", "SimpleBuildings/Prefabs/factory_small_red", "SimpleBuildings/Prefabs/factory_small_tan");
    static GameObject[] Town => List(
        "SimpleBuildings/Prefabs/shop_classic_blue", "SimpleBuildings/Prefabs/shop_classic_green", "SimpleBuildings/Prefabs/shop_classic_red",
        "SimpleBuildings/Prefabs/burger_shop_base", "SimpleBuildings/Prefabs/donut_shop", "SimpleBuildings/Prefabs/icecream_shop",
        "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_01", "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_02",
        "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_03", "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_04",
        "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_05", "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_06");
    static GameObject[] Civic => List(
        "SimpleBuildings/Prefabs/fire_station", "SimpleBuildings/Prefabs/police_station", "SimpleBuildings/Prefabs/church",
        "SimpleBuildings/Prefabs/town_hall_red", "SimpleBuildings/Prefabs/town_hall_tan");
    static GameObject[] Skyline => List(
        "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_01", "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_02",
        "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_03", "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_04",
        "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_05", "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_06",
        "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_07", "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_08",
        "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_09", "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_10",
        "PolygonGeneric/Prefabs/Building/SM_Gen_Bld_Background_11");
    static GameObject[] StreetTrees => List("PolygonShops/Prefabs/Environments/SM_Env_Tree_01", "PolygonShops/Prefabs/Environments/SM_Env_Tree_02",
        "PolygonShops/Prefabs/Environments/SM_Env_Tree_03", "PolygonShops/Prefabs/Environments/SM_Env_Tree_04");
    static GameObject[] YardTrees => List("PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Tree_01", "PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Tree_02",
        "PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Tree_03", "PolygonShops/Prefabs/Environments/SM_Generic_Tree_01",
        "PolygonShops/Prefabs/Environments/SM_Generic_Tree_02", "PolygonShops/Prefabs/Environments/SM_Generic_Tree_03");
    static GameObject[] Bushes => List("PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Bush_01", "PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Bush_02",
        "PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Bush_Large_01", "PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Shrub_01");
    static GameObject[] Clouds => List("PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Cloud_01", "PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Cloud_02",
        "PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Cloud_03");

    // ── Entry points ─────────────────────────────────────────────────────────
    [MenuItem("Tools/Neighborhood/Build Neighborhood")]
    public static void BuildMenu() => Build(true);

    [MenuItem("Tools/Neighborhood/Remove Neighborhood")]
    public static void Remove()
    {
        foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == Root) Object.DestroyImmediate(go);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    public static string Build(bool saveScene)
    {
        if (EditorApplication.isPlaying) return "Stop Play first.";
        var sw = System.Diagnostics.Stopwatch.StartNew();
        _rng = new System.Random(Seed);
        _dome = null; _domeRoot = null; _horizon = null;
        _occupied.Clear(); _lampHeads.Clear(); _bulbs.Clear(); _bulbRot.Clear(); _localBounds.Clear();
        _sceneryLayer = EnsureLayer("Scenery");
        ExcludeLayerFromNavMesh(_sceneryLayer);
        Remove();
        System.IO.Directory.CreateDirectory(OutDir);

        var rootGo = new GameObject(Root);
        _root = rootGo.transform;
        _bld = Child("Buildings"); _trees = Child("Trees"); _props = Child("Props"); _lamps = Child("StreetLights");
        _sky = Child("Sky"); _clouds = new GameObject("Clouds").transform; _clouds.SetParent(_sky, false);
        _groundTmp = new GameObject("__groundTmp").transform;

        BuildLattice();
        PlaceRoads();
        PlaceSidewalks();
        PlaceStreetFurniture();
        FillBlocks();
        PlaceSky();

        int groundTiles = _groundTmp.childCount;
        var groundMeshes = MergeGround();
        var bulbRenderer = BuildBulbs();

        var sky = rootGo.AddComponent<NeighborhoodSky>();
        sky.Configure(_dome, _horizon, bulbRenderer, _lampHeads.ToArray(), _clouds);

        // A few cars that drive the street grid (NeighborhoodTraffic moves them at runtime).
        var traffic = Child("Traffic");
        var trafficCars = new List<Transform>();
        for (int k = 0; k < TrafficCars; k++) trafficCars.Add(Put(Car, traffic, new Vector3(AvenueX + k * 6f, 0f, 80f), 90f, RoadY, false));
        var lineData = Lines.Select(l => new Vector4(l.alongX ? 1f : 0f, l.c, l.a, l.b)).ToArray();
        var trafficComp = rootGo.AddComponent<NeighborhoodTraffic>();
        trafficComp.Configure(lineData, trafficCars.ToArray());
        var trafficSo = new SerializedObject(trafficComp);
        trafficSo.FindProperty("carPrefab").objectReferenceValue = Car;
        trafficSo.FindProperty("bodyMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Synty/PolygonMapsPlaza/Materials/Vehicle_White_01.mat");
        trafficSo.ApplyModifiedPropertiesWithoutUndo();

        foreach (var t in rootGo.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = _sceneryLayer;
            bool moves = t.IsChildOf(_clouds) || t.IsChildOf(traffic) || (_domeRoot != null && t.IsChildOf(_domeRoot));
            if (!moves && t != _root)
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        }

        GrassPlane();

        var prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(rootGo, PrefabPath, InteractionMode.AutomatedAction);
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        if (saveScene) EditorSceneManager.SaveScene(scene);

        int rend = rootGo.GetComponentsInChildren<Renderer>(true).Length;
        return $"Neighborhood built in {sw.Elapsed.TotalSeconds:F1}s: {_bld.childCount} buildings, {_trees.childCount} trees, {_lamps.childCount} street lights, " +
               $"{_props.childCount} props, {groundTiles} road/sidewalk tiles merged into {groundMeshes} meshes, {rend} renderers total. Prefab: {PrefabPath}";
    }

    static Transform Child(string n) { var t = new GameObject(n).transform; t.SetParent(_root, false); return t; }

    // ── Layer + NavMesh ──────────────────────────────────────────────────────
    static int EnsureLayer(string name)
    {
        int l = LayerMask.NameToLayer(name);
        if (l >= 0) return l;
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        for (int i = 8; i < 32; i++)
        {
            var p = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(p.stringValue) && i != 29) // 29 = GraphicsPresetManager's DoF volume layer
            {
                p.stringValue = name;
                tm.ApplyModifiedProperties();
                return i;
            }
        }
        Debug.LogWarning("[Neighborhood] No free layer for Scenery - using Default.");
        return 0;
    }

    static void ExcludeLayerFromNavMesh(int layer)
    {
        if (layer == 0) return;
        foreach (var s in Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            int mask = s.layerMask.value & ~(1 << layer);
            if (mask == s.layerMask.value) continue;
            Undo.RecordObject(s, "Exclude Scenery from NavMesh");
            s.layerMask = mask;
            EditorUtility.SetDirty(s);
        }
    }

    // ── Lattice ──────────────────────────────────────────────────────────────
    static void BuildLattice()
    {
        _cell = new C[N, N]; _h = new bool[N, N]; _v = new bool[N, N];
        float xaW = AvenueX - 85f, xaE = AvenueX + 75f;      // -77.76 / 82.24  (ring A, around the yard plane)
        float xbW = AvenueX - 155f, xbE = AvenueX + 145f;    // -147.76 / 152.24
        float xcW = AvenueX - 225f, xcE = AvenueX + 215f;    // -217.76 / 222.24
        float xdW = AvenueX - 295f, xdE = AvenueX + 285f;    // -287.76 / 292.24

        // A full street grid: every ring road runs edge to edge, so all blocks are rectangles. Only the two
        // avenues stop at the lot (the south one becomes the driveway to the guard shack).
        const float far = 400f;
        Lines.Clear();
        foreach (float z in new[] { 80f, 150f, 220f, 290f })
        {
            Lines.Add(new Line(true, z, -far, far));
            Lines.Add(new Line(true, -z, -far, far));
        }
        foreach (float x in new[] { xaW, xaE, xbW, xbE, xcW, xcE, xdW, xdE })
            Lines.Add(new Line(false, x, -far, far));
        Lines.Add(new Line(true, 0f, xaE, far));                    // east avenue
        Lines.Add(new Line(true, 0f, -far, xaW));                   // west avenue
        Lines.Add(new Line(false, AvenueX, 80f, far));              // north avenue
        Lines.Add(new Line(false, AvenueX, -far, DrivewayEndZ - 7.5f)); // south avenue + driveway to the guard shack

        for (int i = 0; i < N; i++)
            for (int j = 0; j < N; j++)
                if (Mathf.Abs(X(i)) < LotHalf && Mathf.Abs(Z(j)) < LotHalf) _cell[i, j] = C.Lot;

        foreach (var l in Lines)
            foreach (var (i, j) in LineCells(l))
            {
                _cell[i, j] = C.Road;
                if (l.alongX) _h[i, j] = true; else _v[i, j] = true;
            }
    }

    static IEnumerable<(int, int)> LineCells(Line l)
    {
        for (int i = 0; i < N; i++)
            for (int j = 0; j < N; j++)
            {
                float along = l.alongX ? X(i) : Z(j), across = l.alongX ? Z(j) : X(i);
                if (Mathf.Abs(across - l.c) < 5f && along >= l.a - 5f && along <= l.b + 5f) yield return (i, j);
            }
    }

    static bool IsRoad(int i, int j) => In(i, j) && _cell[i, j] == C.Road;
    static bool IsJunction(int i, int j) => In(i, j) && _h[i, j] && _v[i, j];
    static bool InsideLot(float x, float z) => Mathf.Abs(x) < LotHalf && Mathf.Abs(z) < LotHalf;

    // ── Roads ────────────────────────────────────────────────────────────────
    static void PlaceRoads()
    {
        // Junctions: one 5 m plain asphalt tile per junction cell.
        for (int i = 0; i < N; i++)
            for (int j = 0; j < N; j++)
                if (IsJunction(i, j)) Flat(RoadSmall, new Vector3(X(i), RoadY, Z(j)), 0f, RoadY);

        foreach (var l in Lines)
        {
            // Walk the line one 5 m row at a time (two cells across).
            var rows = new SortedDictionary<int, List<(int, int)>>();
            foreach (var (i, j) in LineCells(l))
            {
                int k = l.alongX ? i : j;
                if (!rows.TryGetValue(k, out var r)) rows[k] = r = new List<(int, int)>();
                r.Add((i, j));
            }
            foreach (var kv in rows)
            {
                var cells = kv.Value;
                if (cells.Any(c => IsJunction(c.Item1, c.Item2))) continue;
                float along = l.alongX ? X(kv.Key) : Z(kv.Key);
                Vector3 centre = l.alongX ? new Vector3(along, RoadY, l.c) : new Vector3(l.c, RoadY, along);
                float yaw = l.alongX ? 0f : 90f;

                if (NextToBigJunction(l, kv.Key))
                {
                    Vector3 side = l.alongX ? Vector3.forward : Vector3.right;
                    Flat(Crossing, centre + side * 2.5f, yaw, RoadY);
                    Flat(Crossing, centre - side * 2.5f, yaw, RoadY);
                    continue;
                }
                var t = Flat(RoadHalf, centre, yaw, RoadY);
                // Inside the yard the driveway is widened to 13 m: the trucks' lanes are +-4.25 m off the shack's centre.
                if (!l.alongX && InsideLot(centre.x, centre.z)) { t.localScale = new Vector3(1f, 1f, 1.3f); Recentre(t, centre, RoadY); }
            }
        }
    }

    // A crosswalk on the row next to any junction with three or more arms.
    static bool NextToBigJunction(Line l, int k)
    {
        foreach (int d in new[] { -1, 1 })
        {
            int kk = k + d;
            int ia = l.alongX ? kk : I(l.c - 2.5f), ja = l.alongX ? J(l.c - 2.5f) : kk;
            if (!IsJunction(ia, ja)) continue;
            // Junction cell block: count arms by looking 2 rows out in the 4 directions from the junction centre.
            Vector2 jc = l.alongX ? new Vector2(X(kk) + d * 2.5f, l.c) : new Vector2(l.c, Z(kk) + d * 2.5f);
            int arms = 0;
            foreach (var dir in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
            {
                var p = jc + dir * 10f;
                if (IsRoad(I(p.x), J(p.y)) && !IsJunction(I(p.x), J(p.y))) arms++;
            }
            if (arms >= 3) return true;
        }
        return false;
    }

    // ── Sidewalks ────────────────────────────────────────────────────────────
    static void PlaceSidewalks()
    {
        for (int i = 0; i < N; i++)
            for (int j = 0; j < N; j++)
            {
                if (_cell[i, j] == C.Road) continue;
                float x = X(i), z = Z(j);
                if (Mathf.Abs(x) < 69f && Mathf.Abs(z) < 69f) continue;   // lot interior: the player's yard
                bool near = false;
                for (int di = -1; di <= 1 && !near; di++)
                    for (int dj = -1; dj <= 1 && !near; dj++)
                        if (IsRoad(i + di, j + dj)) near = true;
                if (!near) continue;
                _cell[i, j] = C.Walk;

                float yaw;
                if (IsRoad(i, j + 1)) yaw = 0f;
                else if (IsRoad(i + 1, j)) yaw = 90f;
                else if (IsRoad(i, j - 1)) yaw = 180f;
                else if (IsRoad(i - 1, j)) yaw = 270f;
                else yaw = IsRoad(i + 1, j + 1) || IsRoad(i + 1, j - 1) ? 90f : 270f;   // corner: diagonal only
                Slab(Walk, new Vector3(x, 0f, z), yaw, WalkTop);
            }
    }

    // ── Street lights, street trees, cars, benches ───────────────────────────
    static void PlaceStreetFurniture()
    {
        var lampLocal = LocalBounds(StreetLight);
        Vector3 head = new Vector3(0f, lampLocal.max.y - 0.35f, lampLocal.max.z - 0.45f);
        var bench = P("PolygonShops/Prefabs/Props/SM_Prop_Bench_01");
        var bin = P("PolygonShops/Prefabs/Props/SM_Prop_Rubbish_Bin_01");
        var busStop = P("PolygonMapsPlaza/Prefabs/SM_Prop_Bus_Stop_01");
        var streetTrees = StreetTrees;

        foreach (var l in Lines)
        {
            Vector3 dirAlong = l.alongX ? Vector3.right : Vector3.forward;
            Vector3 dirAcross = l.alongX ? Vector3.forward : Vector3.right;
            float len = l.b - l.a;
            foreach (int side in new[] { -1, 1 })
            {
                float phase = side > 0 ? 0f : 15f;
                for (float s = phase + 6f; s < len + 4f; s += 30f)
                {
                    // Lamp at the curb (0.7 m into the sidewalk), arm over the road.
                    Vector3 basePos = Pt(l, l.a + s, side * 5.7f);
                    if (WalkAt(basePos) && FarFromJunction(basePos, 9f))
                    {
                        float yaw = Yaw(-side * dirAcross);
                        var t = Put(StreetLight, _lamps, basePos, yaw, WalkTop, false);
                        var q = Quaternion.Euler(0f, yaw, 0f);
                        var h = t.position + q * head;
                        _lampHeads.Add(h);
                        _bulbs.Add(h + Vector3.down * 0.12f);
                        _bulbRot.Add(q);
                    }

                    // Street tree halfway between lamps, 3.4 m in from the curb.
                    Vector3 tp = Pt(l, l.a + s + 15f, side * 8.4f);
                    if (WalkAt(tp) && FarFromJunction(tp, 10f) && Roll(0.8f))
                        Put(Pick(streetTrees), _trees, tp, Rand(0, 360), WalkTop, false);

                    // Now and then a bench + bin facing the road, or a bus stop on the town rings.
                    Vector3 bp = Pt(l, l.a + s + 7.5f, side * 8.6f);
                    if (WalkAt(bp) && FarFromJunction(bp, 10f))
                    {
                        float faceRoad = Yaw(-side * dirAcross);
                        float r = Ring(bp);
                        if (r > 150f && r < 225f && Roll(0.07f)) Put(busStop, _props, bp, faceRoad, WalkTop, false);
                        else if (Roll(0.18f))
                        {
                            Put(bench, _props, bp, faceRoad, WalkTop, false);
                            Put(bin, _props, bp + dirAlong * 1.6f, faceRoad, WalkTop, false);
                        }
                    }
                }

                // Parked cars along the curb lane (not on the driveway, not near crossings).
                for (float s = 8f; s < len; s += 7.5f)
                {
                    Vector3 cp = Pt(l, l.a + s, side * 3.7f);
                    if (InsideLot(cp.x, cp.z) || !FarFromJunction(cp, 16f) || !Roll(0.22f)) continue;
                    if (!IsRoad(I(cp.x), J(cp.z))) continue;
                    // Drive on the right: a car on the +across side faces -along.
                    float yaw = Yaw(side > 0 ? -dirAlong : dirAlong);
                    Put(Car, _props, cp, yaw, RoadY, false);
                }
            }
        }
    }

    static Vector3 Pt(Line l, float along, float across) =>
        l.alongX ? new Vector3(along, 0f, l.c + across) : new Vector3(l.c + across, 0f, along);
    static bool WalkAt(Vector3 p) => In(I(p.x), J(p.z)) && _cell[I(p.x), J(p.z)] == C.Walk;
    static bool FarFromJunction(Vector3 p, float r)
    {
        int ri = Mathf.CeilToInt(r / Cell);
        int ci = I(p.x), cj = J(p.z);
        for (int di = -ri; di <= ri; di++)
            for (int dj = -ri; dj <= ri; dj++)
                if (IsJunction(ci + di, cj + dj) && new Vector2(X(ci + di) - p.x, Z(cj + dj) - p.z).magnitude < r) return false;
        return true;
    }
    static float Ring(Vector3 p) => Mathf.Max(Mathf.Abs(p.x - 2.24f), Mathf.Abs(p.z));

    // ── Blocks ───────────────────────────────────────────────────────────────
    static int[,] _region;
    static int _curRegion;

    static void FillBlocks()
    {
        _region = new int[N, N];
        var blocks = new List<(RectInt rect, int id, bool regular)>();
        int nextId = 1;
        for (int i = 0; i < N; i++)
            for (int j = 0; j < N; j++)
            {
                if (_region[i, j] != 0 || _cell[i, j] != C.Free) continue;
                int id = nextId++, cells = 0;
                int i0 = i, i1 = i, j0 = j, j1 = j;
                var stack = new Stack<(int, int)>();
                stack.Push((i, j)); _region[i, j] = id;
                while (stack.Count > 0)
                {
                    var (a, b) = stack.Pop();
                    cells++;
                    i0 = Mathf.Min(i0, a); i1 = Mathf.Max(i1, a); j0 = Mathf.Min(j0, b); j1 = Mathf.Max(j1, b);
                    foreach (var (da, db) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int na = a + da, nb = b + db;
                        if (In(na, nb) && _region[na, nb] == 0 && _cell[na, nb] == C.Free) { _region[na, nb] = id; stack.Push((na, nb)); }
                    }
                }
                var rect = new RectInt(i0, j0, i1 - i0 + 1, j1 - j0 + 1);
                blocks.Add((rect, id, cells >= rect.width * rect.height * 0.85f));   // corner sidewalk cells nibble a few cells off a real block
            }

        var civic = new Queue<GameObject>(Civic);
        int parks = 0;
        // Nearest blocks first so the civic buildings land close to the lot.
        foreach (var (b, id, regular) in blocks.OrderBy(x => Ring(new Vector3(X(x.rect.x) + x.rect.width * 2.5f, 0, Z(x.rect.y) + x.rect.height * 2.5f))))
        {
            _curRegion = id;
            var r = new Rect(OX + b.x * Cell, OZ + b.y * Cell, b.width * Cell, b.height * Cell);
            if (!regular)
            {
                // The L-shaped strips past the outer ring at the map edge: a dense skyline.
                DenseFill(r, Skyline);
                Scatter(r, YardTrees, 0.0008f);
                continue;
            }
            if (r.width < 12f || r.height < 12f) { Scatter(r, YardTrees, 0.003f); continue; }
            float ring = Ring(new Vector3(r.center.x, 0, r.center.y));

            if (ring < 150f)
            {
                Frontage(r, b, Industrial, 4f, 3f, 7f);
                ParkingLot(r);
                Scatter(r, YardTrees, 0.0012f);
                Scatter(r, Bushes, 0.001f);
            }
            else if (ring < 225f)
            {
                bool park = parks < 3 && r.width > 40f && r.height > 40f && Roll(0.25f);
                if (park) { parks++; Park(r); continue; }
                if (civic.Count > 0) Frontage(r, b, new[] { civic.Dequeue() }, 1.5f, 2f, 4f, true);
                Frontage(r, b, Town, 1.5f, 1.5f, 4f);
                Scatter(r, YardTrees, 0.002f);
            }
            else
            {
                Frontage(r, b, Skyline, 1f, 1.5f, 3f);
                DenseFill(r, Skyline);
                Scatter(r, YardTrees, 0.0012f);
            }
        }
    }

    static bool InRegion(float x, float z) => In(I(x), J(z)) && _cell[I(x), J(z)] == C.Free && _region[I(x), J(z)] == _curRegion;

    /// Buildings along every block side that faces a street, fronts toward the street.
    static void Frontage(Rect r, RectInt b, GameObject[] pool, float setback, float gapMin, float gapMax, bool single = false)
    {
        var sides = new List<(Vector2 a, Vector2 bEnd, Vector2 outward)>();
        if (Street(b.x, b.y + b.height, b.width, true)) sides.Add((new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), Vector2.up));
        if (Street(b.x, b.y - 1, b.width, true)) sides.Add((new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), Vector2.down));
        if (Street(b.x + b.width, b.y, b.height, false)) sides.Add((new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), Vector2.right));
        if (Street(b.x - 1, b.y, b.height, false)) sides.Add((new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), Vector2.left));
        Shuffle(sides);

        foreach (var (a, e, outward) in sides)
        {
            Vector2 along = (e - a).normalized;
            float len = (e - a).magnitude;
            float depthCap = (outward.x != 0 ? r.width : r.height) * 0.5f - 1f;
            float pos = Rand(1f, 4f);
            int misses = 0;
            while (pos < len - 4f && misses < 30)
            {
                var prefab = Pick(pool);
                var lb = LocalBounds(prefab);
                float w = lb.size.x, d = lb.size.z;
                if (w > len - pos - 1f || d > depthCap) { misses++; pos += misses % 6 == 0 ? 3f : 0f; continue; }
                Vector2 c2 = a + along * (pos + w * 0.5f) - outward * (setback + d * 0.5f);
                if (!TryPlace(prefab, _bld, new Vector3(c2.x, 0f, c2.y), Yaw(new Vector3(outward.x, 0, outward.y)), GrassY, 1.2f))
                { misses++; pos += 3f; continue; }
                if (single) return;
                pos += w + Rand(gapMin, gapMax);
            }
        }
    }

    static bool Street(int i, int j, int n, bool alongX)
    {
        int hits = 0;
        for (int k = 0; k < n; k++)
        {
            int a = alongX ? i + k : i, c = alongX ? j : j + k;
            if (In(a, c) && (_cell[a, c] == C.Walk || _cell[a, c] == C.Road)) hits++;
        }
        return hits > n / 2;
    }

    static void DenseFill(Rect r, GameObject[] pool)
    {
        for (float x = r.xMin + 8f; x < r.xMax - 6f; x += Rand(13f, 18f))
            for (float z = r.yMin + 8f; z < r.yMax - 6f; z += Rand(13f, 18f))
                if (Roll(0.8f))
                    TryPlace(Pick(pool), _bld, new Vector3(x + Rand(-2, 2), 0, z + Rand(-2, 2)), 90f * _rng.Next(4), GrassY, 1.5f);
    }

    static void ParkingLot(Rect r)
    {
        if (Parking == null || !Roll(0.6f)) return;
        // Find the largest free rectangle of 10 m pads around the block centre: try a 2x3 .. 1x2 grid.
        foreach (var (nx, nz) in new[] { (3, 2), (2, 3), (2, 2), (2, 1), (1, 2) })
        {
            float w = nx * 10f, h = nz * 10f;
            var c = r.center + new Vector2(Rand(-r.width * 0.15f, r.width * 0.15f), Rand(-r.height * 0.15f, r.height * 0.15f));
            var rect = new Rect(c.x - w / 2, c.y - h / 2, w, h);
            if (rect.xMin < r.xMin + 2 || rect.xMax > r.xMax - 2 || rect.yMin < r.yMin + 2 || rect.yMax > r.yMax - 2) continue;
            if (!InRegion(rect.xMin, rect.yMin) || !InRegion(rect.xMax, rect.yMax) || !InRegion(rect.xMin, rect.yMax) || !InRegion(rect.xMax, rect.yMin)) continue;
            if (_occupied.Any(o => o.Overlaps(Grow(rect, 1f)))) continue;
            _occupied.Add(rect);
            for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                {
                    var p = new Vector3(rect.xMin + 5 + ix * 10, 0, rect.yMin + 5 + iz * 10);
                    Flat(Parking, p, 0f, RoadY);
                    for (int k = -1; k <= 1; k += 2)
                        if (Roll(0.45f)) Put(Car, _props, p + new Vector3(k * 2.6f, 0, 0), Roll(0.5f) ? 0f : 180f, RoadY, false);
                }
            return;
        }
    }

    static void Park(Rect r)
    {
        var fountain = P("PolygonShops/Prefabs/Buildings/SM_Bld_Fountain_01");
        var bench = P("PolygonShops/Prefabs/Props/SM_Prop_Bench_01");
        if (fountain != null) TryPlace(fountain, _props, new Vector3(r.center.x, 0, r.center.y), 0f, GrassY, 2f);
        // Four lamp posts and benches around the fountain.
        for (int k = 0; k < 4; k++)
        {
            float ang = k * 90f + 45f;
            var dir = Quaternion.Euler(0, ang, 0) * Vector3.forward;
            var c = new Vector3(r.center.x, 0, r.center.y);
            var lp = Put(ParkLight, _lamps, c + dir * 11f, 0f, GrassY, false);
            var lb = LocalBounds(ParkLight);
            var h = lp.position + Vector3.up * (lb.max.y - 0.25f);
            _lampHeads.Add(h); _bulbs.Add(h); _bulbRot.Add(Quaternion.identity);
            Put(bench, _props, c + dir * 8f, ang + 180f, GrassY, false);
        }
        Scatter(r, YardTrees, 0.012f);
        Scatter(r, Bushes, 0.008f);
    }

    static void Scatter(Rect r, GameObject[] pool, float perSqM)
    {
        int n = Mathf.RoundToInt(r.width * r.height * perSqM);
        for (int k = 0; k < n; k++)
        {
            var p = new Vector3(Rand(r.xMin + 2, r.xMax - 2), 0, Rand(r.yMin + 2, r.yMax - 2));
            TryPlace(Pick(pool), _trees, p, Rand(0, 360), GrassY, 0.5f, footprintScale: 0.4f);
        }
    }

    // ── Sky ──────────────────────────────────────────────────────────────────
    static Renderer _dome;
    static Transform _domeRoot;
    static Color[] _horizon;

    static void PlaceSky()
    {
        var domePrefab = P("PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Skydome_01");
        if (domePrefab != null)
        {
            var t = Inst(domePrefab, _sky);
            t.name = "SkyDome";
            _domeRoot = t;
            t.position = new Vector3(0f, -20f, 0f);
            t.localScale = Vector3.one * 2.2f;      // ~510 m radius: outside the skyline ring, inside the 1200 m far clip
            NoShadows(t);
            _dome = t.GetComponentInChildren<Renderer>();
            _horizon = SampleHorizon(_dome.sharedMaterial.GetTexture("_Albedo_Map"), 0.16f, 64);
        }

        var skyline = P("PolygonGeneric/Prefabs/Environment/SM_Gen_Env_Skyline_01");
        if (skyline != null)
        {
            var t = Inst(skyline, _sky);
            t.position = new Vector3(2.24f, -0.2f, 0f);
            t.localScale = Vector3.one * 2.1f;
            NoShadows(t);
        }
        var clouds = Clouds;
        for (int k = 0; k < 26; k++)
        {
            float ang = Rand(0, 360), rad = Rand(90f, 420f);
            var p = new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad) * rad, Rand(95f, 150f), Mathf.Cos(ang * Mathf.Deg2Rad) * rad);
            var t = Inst(Pick(clouds), _clouds);
            t.position = p;
            t.rotation = Quaternion.Euler(0, Rand(0, 360), 0);
            t.localScale = Vector3.one * Rand(1.4f, 3f);
            NoShadows(t);
        }
    }

    // Reads the sky strip (not CPU-readable) through a blit: one colour per U step at height v.
    static Color[] SampleHorizon(Texture tex, float v, int n)
    {
        if (tex == null) return new Color[0];
        var rt = RenderTexture.GetTemporary(256, 128, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(tex, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var t = new Texture2D(256, 128, TextureFormat.RGBA32, false);
        t.ReadPixels(new Rect(0, 0, 256, 128), 0, 0);
        t.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        var c = new Color[n];
        for (int k = 0; k < n; k++) c[k] = t.GetPixelBilinear((k + 0.5f) / n, v);
        Object.DestroyImmediate(t);
        return c;
    }

    static void GrassPlane()
    {
        var plane = GameObject.Find("PlacementController/YardGroundPlane/Neighborhood_Plane");
        if (plane == null) return;
        const string matPath = OutDir + "/Neighborhood_Grass.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(0.36f, 0.50f, 0.24f));
            mat.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        var mr = plane.GetComponent<MeshRenderer>();
        Undo.RecordObject(mr, "Grass plane");
        mr.sharedMaterial = mat;
        EditorUtility.SetDirty(mr);

        // The yard itself is bare grass too (Tad, 2026-12-09): asphalt slabs get built over it later, at a meaty cost.
        var yard = GameObject.Find("PlacementController/YardGroundPlane");
        if (yard != null && yard.TryGetComponent(out MeshRenderer yr))
        {
            Undo.RecordObject(yr, "Yard grass");
            yr.sharedMaterial = mat;
            EditorUtility.SetDirty(yr);
        }
    }

    // ── Placement helpers ────────────────────────────────────────────────────
    static Transform Inst(GameObject prefab, Transform parent)
    {
        var go = (GameObject)Object.Instantiate(prefab, parent);
        go.name = prefab.name;
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var c in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
        foreach (var c in go.GetComponentsInChildren<UnityEngine.AI.NavMeshObstacle>(true)) Object.DestroyImmediate(c);
        foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(c);
        return go.transform;
    }

    static Bounds WorldBounds(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    /// Bounds of the prefab at yaw 0, relative to its pivot.
    static Bounds LocalBounds(GameObject prefab)
    {
        if (_localBounds.TryGetValue(prefab, out var b)) return b;
        var go = (GameObject)Object.Instantiate(prefab);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        b = WorldBounds(go.transform);
        Object.DestroyImmediate(go);
        _localBounds[prefab] = b;
        return b;
    }

    /// Places a prefab so its bounds centre sits on pos (x,z) and its lowest point on baseY.
    static Transform Put(GameObject prefab, Transform parent, Vector3 pos, float yaw, float baseY, bool centre = true)
    {
        var t = Inst(prefab, parent);
        t.SetPositionAndRotation(new Vector3(pos.x, 0, pos.z), Quaternion.Euler(0, yaw, 0));
        var b = WorldBounds(t);
        Vector3 shift = new Vector3(centre ? pos.x - b.center.x : 0f, baseY - b.min.y, centre ? pos.z - b.center.z : 0f);
        t.position += shift;
        return t;
    }

    static bool TryPlace(GameObject prefab, Transform parent, Vector3 pos, float yaw, float baseY, float pad, float footprintScale = 1f)
    {
        var lb = LocalBounds(prefab);
        Vector3 size = Quaternion.Euler(0, yaw, 0) * lb.size;
        float sx = Mathf.Abs(size.x) * footprintScale, sz = Mathf.Abs(size.z) * footprintScale;
        var rect = new Rect(pos.x - sx / 2, pos.z - sz / 2, sx, sz);
        // Stay inside free block cells (never on a sidewalk, road or the lot).
        for (float x = rect.xMin; x <= rect.xMax + 0.01f; x += Mathf.Max(1f, rect.width / 4))
            for (float z = rect.yMin; z <= rect.yMax + 0.01f; z += Mathf.Max(1f, rect.height / 4))
                if (!InRegion(x, z)) return false;
        var grown = Grow(rect, pad);
        foreach (var o in _occupied) if (o.Overlaps(grown)) return false;
        _occupied.Add(rect);
        var t = Put(prefab, parent, pos, yaw, baseY);
        if (footprintScale < 1f) { t.rotation *= Quaternion.identity; t.localScale = Vector3.one * Rand(0.85f, 1.25f); }
        return true;
    }

    static Rect Grow(Rect r, float p) => new Rect(r.xMin - p, r.yMin - p, r.width + 2 * p, r.height + 2 * p);

    /// Flat ground tile: bounds centre on pos, surface at y.
    static Transform Flat(GameObject prefab, Vector3 pos, float yaw, float y)
    {
        var t = Inst(prefab, _groundTmp);
        t.rotation = Quaternion.Euler(0, yaw, 0);
        Recentre(t, pos, y);
        return t;
    }

    static void Recentre(Transform t, Vector3 pos, float y)
    {
        t.position = Vector3.zero;
        var b = WorldBounds(t);
        t.position = new Vector3(pos.x - b.center.x, y - b.max.y, pos.z - b.center.z);
    }

    /// Sidewalk slab: top at topY.
    static void Slab(GameObject prefab, Vector3 pos, float yaw, float topY) => Recentre(Flat(prefab, pos, yaw, topY), pos, topY);

    static void NoShadows(Transform t)
    {
        foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    static float Yaw(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
    static float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
    static bool Roll(float p) => _rng.NextDouble() < p;
    static T Pick<T>(IList<T> l) => l[_rng.Next(l.Count)];
    static void Shuffle<T>(IList<T> l) { for (int i = l.Count - 1; i > 0; i--) { int k = _rng.Next(i + 1); (l[i], l[k]) = (l[k], l[i]); } }

    // ── Merge road / sidewalk tiles ──────────────────────────────────────────
    static int MergeGround()
    {
        var old = AssetDatabase.LoadAssetAtPath<Object>(GroundAssetPath);
        if (old != null) AssetDatabase.DeleteAsset(GroundAssetPath);

        const float chunk = 120f;
        var groups = new Dictionary<(Material, int, int), List<CombineInstance>>();
        foreach (var mf in _groundTmp.GetComponentsInChildren<MeshFilter>(true))
        {
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || mf.sharedMesh == null) continue;
            var c = mr.bounds.center;
            int cx = Mathf.FloorToInt(c.x / chunk), cz = Mathf.FloorToInt(c.z / chunk);
            var mats = mr.sharedMaterials;
            for (int s = 0; s < mf.sharedMesh.subMeshCount && s < mats.Length; s++)
            {
                var key = (mats[s], cx, cz);
                if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = mf.transform.localToWorldMatrix });
            }
        }

        var groundRoot = Child("Ground");
        Mesh first = null;
        int n = 0;
        foreach (var kv in groups)
        {
            var mesh = new Mesh { name = $"Ground_{kv.Key.Item1.name}_{kv.Key.Item2}_{kv.Key.Item3}", indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(kv.Value.ToArray(), true, true);
            mesh.RecalculateBounds();
            if (first == null) { AssetDatabase.CreateAsset(mesh, GroundAssetPath); first = mesh; }
            else AssetDatabase.AddObjectToAsset(mesh, first);

            var go = new GameObject(mesh.name);
            go.transform.SetParent(groundRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = kv.Key.Item1;
            r.shadowCastingMode = ShadowCastingMode.Off;
            n++;
        }
        AssetDatabase.SaveAssets();
        Object.DestroyImmediate(_groundTmp.gameObject);
        return n;
    }

    // One mesh of small glowing panes under the lamp heads.
    static Renderer BuildBulbs()
    {
        if (_bulbs.Count == 0) return null;
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var cubeMesh = cube.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(cube);
        var ci = new CombineInstance[_bulbs.Count];
        for (int k = 0; k < _bulbs.Count; k++)
            ci[k] = new CombineInstance { mesh = cubeMesh, transform = Matrix4x4.TRS(_bulbs[k], _bulbRot[k], new Vector3(0.35f, 0.08f, 0.55f)) };
        var mesh = new Mesh { name = "StreetLightBulbs", indexFormat = IndexFormat.UInt32 };
        mesh.CombineMeshes(ci, true, true);
        AssetDatabase.AddObjectToAsset(mesh, AssetDatabase.LoadAssetAtPath<Mesh>(GroundAssetPath));

        const string matPath = OutDir + "/Neighborhood_Bulb.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", new Color(1f, 0.93f, 0.8f));
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            AssetDatabase.CreateAsset(mat, matPath);
        }
        var go = new GameObject("Bulbs");
        go.transform.SetParent(_lamps, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        AssetDatabase.SaveAssets();
        return r;
    }
}
