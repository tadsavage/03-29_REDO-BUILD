using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Parking > Build Parking Kit (Tad, 2026-12-10). Makes the Synty "Road_Parking_01..06" tiles placeable in the yard, and the
/// employee car:
///  - 6 placeable prefabs (Assets/_Project/Prefabs/Parking/Parking_0N.prefab): the Synty tile re-pivoted to the grid's first-cell
///    centre and scaled 1.06 so it fills whole 1.325 m cells (10 m -> 8 cells), laid on top of the paving at y 1.062. Each carries one
///    <see cref="ParkingStall"/> child per painted bay (centre + drive-in direction) which cars use to park.
///  - an ObjDataSO per tile (category "Parking", ids 950-955), registry entries, and a "Parking" tab on the build bar.
///  - Assets/_Project/Resources/Prefabs/EmployeeCar.prefab: the Synty car (scaled 0.8) with an EmployeeCar component and its own copy of
///    the WHITE body material, so EmployeeCar.Setup can tint it per employee through _BaseColor.
/// Re-runnable: assets are updated in place (same ids and GUIDs).
/// </summary>
public static class ParkingSetup
{
    const string SrcDir = "Assets/Synty/PolygonGeneric/Prefabs/Environment";
    const string CarSrc = "Assets/Synty/PolygonMapsPlaza/Prefabs/SM_Prop_Veh_Car_01.prefab";
    const string CarWhiteMat = "Assets/Synty/PolygonMapsPlaza/Materials/Vehicle_White_01.mat";
    const string Root = "Assets/_Project/Models/Parking";
    const string MeshDir = Root + "/Meshes";
    const string MatDir = Root + "/Materials";
    const string PrefabDir = "Assets/_Project/Prefabs/Parking";
    const string CarPrefabPath = "Assets/_Project/Resources/Prefabs/EmployeeCar.prefab";
    const string SoDir = "Assets/_Project/ScriptableObjects/PrefabSOs";
    const string IconDir = "Assets/_Project/Sprites/Icons/ItemThimbnails";
    const string RegistryPath = "Assets/_Project/ScriptableObjects/Obj Data Registry.asset";
    const string CategoryIcon = "Assets/_Project/Sprites/Icons/Category Icons/Grounds2.png";
    const string CategoryId = "Parking";

    const float Cell = 1.325f;
    const float TileScale = 1.06f;                         // 10 m -> 10.6 m = 8 cells
    const float DecalY = 1.05f + 0.012f;                   // top of the paving + a hair so the lines never z-fight
    static readonly Vector3 PivotShift = new Vector3(10f * TileScale - Cell * 0.5f, 0f, -Cell * 0.5f);   // Synty x -10..0, z 0..10 -> cell 0 centre at the origin

    struct Bay { public float x, z, width, depth; public int dir; }   // Synty-local; dir -1 = drive in toward -x (open end on +x), +1 = toward +x

    enum Kind { Stalls, Blank, Curb }
    enum CurbShape { Straight, OuterCorner, InnerCorner, End, EndRight }

    struct Piece
    {
        public int n, id; public string name; public int cellsX, cellsZ; public Bay[] bays;
        public Kind kind; public CurbShape curb; public string asset;
    }

    // ── blank asphalt + curbs (Mr Savage, 2026-12-17) ────────────────────────────────────────────────
    // Blank tiles reuse the plain asphalt of Synty Road_Small_02 (2.5 m quad, scaled 1.06 = 2 cells), one quad per cell carrying a
    // quarter of that texture rect, so the asphalt grain is the same size as on the stall pieces. Synty has no RAISED curb (its
    // sidewalks are flat), so a curb piece = one asphalt cell + a 15 cm concrete curb (bevelled road side) built here, coloured from the
    // same atlas' grey swatches. Curbs run along the cell's near (-Z) edge; rotate to put them on another side.
    const string BlankSrc = SrcDir + "/SM_Gen_Env_Road_Small_02.prefab";
    static readonly Rect AsphaltUv = new Rect(0.035f, 0.733f, 0.232f, 0.232f);   // Road_Small_02's rect = 2 x 2 cells
    static readonly Vector2 CurbTopUv = new Vector2(0.097f, 0.005f);              // atlas swatch: light grey (sidewalk top)
    static readonly Vector2 CurbSideUv = new Vector2(0.117f, 0.005f);             // atlas swatch: mid grey
    const float CurbH = 0.15f, CurbW = 0.20f, CurbBevel = 0.03f, CurbRamp = 0.35f;

    static Piece[] ExtraPieces() => new[]
    {
        new Piece { id = 956, asset = "Parking_Blank_1x1", name = "Asphalt (1x1)",         cellsX = 1, cellsZ = 1, kind = Kind.Blank },
        new Piece { id = 957, asset = "Parking_Blank_2x2", name = "Asphalt (2x2)",         cellsX = 2, cellsZ = 2, kind = Kind.Blank },
        new Piece { id = 958, asset = "Parking_Blank_4x4", name = "Asphalt (4x4)",         cellsX = 4, cellsZ = 4, kind = Kind.Blank },
        new Piece { id = 959, asset = "Parking_Blank_8x8", name = "Asphalt (8x8)",         cellsX = 8, cellsZ = 8, kind = Kind.Blank },
        new Piece { id = 960, asset = "Parking_Curb",      name = "Curb",                  cellsX = 1, cellsZ = 1, kind = Kind.Curb, curb = CurbShape.Straight },
        new Piece { id = 961, asset = "Parking_CurbCorner",name = "Curb Corner (outside)", cellsX = 1, cellsZ = 1, kind = Kind.Curb, curb = CurbShape.OuterCorner },
        new Piece { id = 962, asset = "Parking_CurbInner", name = "Curb Corner (inside)",  cellsX = 1, cellsZ = 1, kind = Kind.Curb, curb = CurbShape.InnerCorner },
        new Piece { id = 963, asset = "Parking_CurbEnd",   name = "Curb End",              cellsX = 1, cellsZ = 1, kind = Kind.Curb, curb = CurbShape.End },
        new Piece { id = 1018, asset = "Parking_CurbEndRight", name = "Curb End (right)", cellsX = 1, cellsZ = 1, kind = Kind.Curb, curb = CurbShape.EndRight },
    };

    static Bay B(float x, float z, float w, float d, int dir) => new Bay { x = x, z = z, width = w, depth = d, dir = dir };

    static readonly float[] RowZ = { 1.715f, 5.015f, 8.345f };

    static Piece[] Pieces()
    {
        Bay[] row(int dir, float x) { var l = new List<Bay>(); foreach (var z in RowZ) l.Add(B(x, z, 3.3f, 6.25f, dir)); return l.ToArray(); }
        var both = new List<Bay>();
        foreach (var z in RowZ) { both.Add(B(-7.5f, z, 3.3f, 5f, +1)); both.Add(B(-2.5f, z, 3.3f, 5f, -1)); }
        return new[]
        {
            new Piece { n = 1, id = 950, name = "Parking Row x3 (A)",        cellsX = 8, cellsZ = 8, bays = row(-1, -6.875f) },
            new Piece { n = 2, id = 951, name = "Parking Row x3 (B)",        cellsX = 8, cellsZ = 8, bays = row(-1, -6.875f) },
            new Piece { n = 3, id = 952, name = "Parking Double Row x6",     cellsX = 8, cellsZ = 8, bays = both.ToArray() },
            new Piece { n = 4, id = 953, name = "Parking Bay x1 (Tall Lot)", cellsX = 8, cellsZ = 8, bays = new[] { B(-6.875f, 1.715f, 3.3f, 6.25f, -1) } },
            new Piece { n = 5, id = 954, name = "Parking Bay x1 (Low)",      cellsX = 8, cellsZ = 4, bays = new[] { B(-6.875f, 2.43f, 3.5f, 6.25f, -1) } },
            new Piece { n = 6, id = 955, name = "Parking Bay x1 (High)",     cellsX = 8, cellsZ = 4, bays = new[] { B(-6.875f, 3.24f, 3.5f, 6.25f, -1) } },
        };
    }

    [MenuItem("Tools/Parking/Build Parking Kit")]
    public static void BuildKit()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ParkingSetup] Stop Play mode first."); return; }
        Ensure(MeshDir); Ensure(MatDir); Ensure(PrefabDir); Ensure(Path.GetDirectoryName(CarPrefabPath).Replace('\\', '/'));

        BuildCar();

        var registry = AssetDatabase.LoadAssetAtPath<ObjDataRegistry>(RegistryPath);
        var built = new List<ObjDataSO>();
        var all = new List<Piece>(Pieces()); all.AddRange(ExtraPieces());
        foreach (var p in all)
        {
            var so = BuildPiece(p);
            if (so == null) continue;
            built.Add(so);
            if (registry != null && !registry.buttonSOs.Contains(so)) { registry.buttonSOs.Add(so); EditorUtility.SetDirty(registry); }
        }
        AssetDatabase.SaveAssets();
        AddCategoryToScene(built);
        Debug.LogWarning($"[ParkingSetup] Built the employee car and {built.Count} parking pieces. Save the scene (Ctrl+S) to keep the new Parking tab.");
    }

    // ── car ──────────────────────────────────────────────────────────────────────────────────────────

    static void BuildCar()
    {
        string matPath = MatDir + "/EmployeeCar_Paint.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(matPath) == null) AssetDatabase.CopyAsset(CarWhiteMat, matPath);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);

        var src = AssetDatabase.LoadAssetAtPath<GameObject>(CarSrc);
        if (src == null) { Debug.LogError("[ParkingSetup] Car model missing: " + CarSrc); return; }

        var root = new GameObject("EmployeeCar");
        var body = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(body, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        body.name = "Body";
        body.transform.SetParent(root.transform, false);
        body.transform.localScale = Vector3.one * 0.8f;
        foreach (var c in body.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        foreach (var r in body.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
        root.AddComponent<EmployeeCar>();

        PrefabUtility.SaveAsPrefabAsset(root, CarPrefabPath);
        Object.DestroyImmediate(root);
    }

    // ── parking pieces ───────────────────────────────────────────────────────────────────────────────

    static ObjDataSO BuildPiece(Piece p)
    {
        string srcPath = p.kind == Kind.Stalls ? $"{SrcDir}/SM_Gen_Env_Road_Parking_0{p.n}.prefab" : BlankSrc;
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(srcPath);
        if (src == null) { Debug.LogError("[ParkingSetup] Missing " + srcPath); return null; }
        var srcMf = src.GetComponentInChildren<MeshFilter>();
        var srcMr = src.GetComponentInChildren<MeshRenderer>();

        string asset = p.kind == Kind.Stalls ? $"Parking_0{p.n}" : p.asset;
        Mesh curbMesh = null;
        var mesh = p.kind == Kind.Stalls ? BuildMesh(srcMf.sharedMesh, asset) : BuildTileMesh(p, asset, out curbMesh);

        var templateSo = AssetDatabase.LoadAssetAtPath<ObjDataSO>(SoDir + "/g2_Curb.asset");
        var templatePrefab = templateSo != null ? templateSo.prefab : null;
        if (templatePrefab == null) { Debug.LogError("[ParkingSetup] Template g2_Curb is missing (run Tools > Grounds 2.0 > Build Kit)."); return null; }

        // ObjDataSO
        string soPath = $"{SoDir}/{asset}.asset";
        var so = AssetDatabase.LoadAssetAtPath<ObjDataSO>(soPath);
        if (so == null)
        {
            so = ScriptableObject.CreateInstance<ObjDataSO>();
            EditorUtility.CopySerialized(templateSo, so);
            AssetDatabase.CreateAsset(so, soPath);
        }
        so.name = asset; so.id = p.id; so.objName = p.name; so.cost = 0; so.hourlyCost = 0;
        so.category = CategoryId; so.GL_Line = "Groundskeeping";
        so.footprint = new Vector2Int(p.cellsX, p.cellsZ);
        var cells = new List<Vector2Int>();
        for (int x = 0; x < p.cellsX; x++) for (int z = 0; z < p.cellsZ; z++) cells.Add(new Vector2Int(x, z));
        so.customShapeOffsets = cells.ToArray();
        so.bufferOffsets = new Vector2Int[0];
        so.defaultFloorTile = null;
        // Walkable ground, not an obstacle: pathfindingClear makes BuildingData give the piece NO carving NavMeshObstacle (the
        // category "Parking" alone fell through to "standard blocking object" and carved a hole the size of the whole piece), and
        // MachineClearance does not treat it as solid. Curbs too: a 15 cm curb is stepped over by people; vehicles drive scripted routes.
        so.pathfindingClear = true; so.navArea = 0;
        // Blank asphalt and curbs are paving: they may go on a guard shack's gate road / a truck lane (reserved buffer cells).
        so.canOverlapBufferCells = p.kind != Kind.Stalls;

        // prefab
        var go = (GameObject)PrefabUtility.InstantiatePrefab(templatePrefab);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = asset;
        for (int i = go.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(go.transform.GetChild(i).gameObject);
        var obstacle = go.GetComponent<UnityEngine.AI.NavMeshObstacle>(); if (obstacle != null) Object.DestroyImmediate(obstacle);
        // The paint lives on a "Surface" child so ParkingPieceSnap can lay it on whatever ground is under the piece.
        var rootMf = go.GetComponent<MeshFilter>(); if (rootMf != null) Object.DestroyImmediate(rootMf);
        var rootMr = go.GetComponent<MeshRenderer>(); if (rootMr != null) Object.DestroyImmediate(rootMr);
        var surface = new GameObject("Surface");
        surface.transform.SetParent(go.transform, false);
        surface.transform.localPosition = new Vector3(0f, DecalY, 0f);
        var mf = surface.AddComponent<MeshFilter>();
        var mr = surface.AddComponent<MeshRenderer>();
        mf.sharedMesh = mesh; mr.sharedMaterials = srcMr.sharedMaterials;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (curbMesh != null)
        {
            var curb = new GameObject("Curb");                  // under the Surface, so ParkingPieceSnap moves it with the asphalt
            curb.transform.SetParent(surface.transform, false);
            curb.AddComponent<MeshFilter>().sharedMesh = curbMesh;
            var cr = curb.AddComponent<MeshRenderer>();
            cr.sharedMaterials = srcMr.sharedMaterials;
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        var box = go.GetComponent<BoxCollider>();
        if (box != null) { var b = mesh.bounds; box.center = new Vector3(b.center.x, DecalY - 0.15f, b.center.z); box.size = new Vector3(b.size.x, 0.3f, b.size.z); }

        SetRef(go.GetComponent<BuildingData>(), "objDataSO", so);
        SetRef(go.GetComponent<PlacedObject>(), "data", so);

        foreach (var s in go.GetComponentsInChildren<ParkingStall>()) Object.DestroyImmediate(s.gameObject);
        int k = 0;
        var stallTs = new List<Transform>();
        foreach (var bay in p.bays ?? new Bay[0])      // blank asphalt and curbs: no stalls, cars never park there
        {
            var st = new GameObject($"Stall_{++k}");
            st.transform.SetParent(go.transform, false);
            st.transform.localPosition = new Vector3(bay.x * TileScale, DecalY, bay.z * TileScale) + PivotShift;
            st.transform.localRotation = Quaternion.LookRotation(new Vector3(bay.dir, 0f, 0f), Vector3.up);
            var ps = st.AddComponent<ParkingStall>();
            ps.width = bay.width * TileScale; ps.depth = bay.depth * TileScale;
            stallTs.Add(st.transform);
        }
        var snap = go.GetComponent<ParkingPieceSnap>() ?? go.AddComponent<ParkingPieceSnap>();
        snap.Wire(surface.transform, stallTs.ToArray());

        so.icon = BuildIcon(go, asset, p.kind);
        so.prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{asset}.prefab");
        Object.DestroyImmediate(go);
        EditorUtility.SetDirty(so);
        return so;
    }

    static Mesh BuildMesh(Mesh source, string name)
    {
        string path = $"{MeshDir}/{name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create = mesh == null;
        if (create) mesh = new Mesh();
        mesh.Clear();
        mesh.name = name;
        var v = source.vertices;
        for (int i = 0; i < v.Length; i++) v[i] = new Vector3(v[i].x * TileScale, v[i].y, v[i].z * TileScale) + PivotShift;
        mesh.indexFormat = source.indexFormat;
        mesh.vertices = v;
        mesh.normals = source.normals;
        mesh.uv = source.uv;
        mesh.subMeshCount = source.subMeshCount;
        for (int s = 0; s < source.subMeshCount; s++) mesh.SetTriangles(source.GetTriangles(s), s);
        mesh.RecalculateBounds();
        if (create) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>A blank or curb piece, in the prefab's local space: cell (0,0) centred on the origin, cells run +X / +Z, asphalt at y 0
    /// (the "Surface" child sits at DecalY like the stall pieces, so ParkingPieceSnap lays all of them at the same height).</summary>
    static Mesh BuildTileMesh(Piece p, string name, out Mesh curbMesh)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        const float h = Cell * 0.5f;

        // asphalt: one quad per cell, each with the quarter of the 2x2-cell texture rect its cell parity picks
        for (int cx = 0; cx < p.cellsX; cx++)
            for (int cz = 0; cz < p.cellsZ; cz++)
            {
                float x0 = cx * Cell - h, z0 = cz * Cell - h;
                float u0 = AsphaltUv.x + (cx & 1) * AsphaltUv.width * 0.5f, v0 = AsphaltUv.y + (cz & 1) * AsphaltUv.height * 0.5f;
                float du = AsphaltUv.width * 0.5f, dv = AsphaltUv.height * 0.5f;
                Quad(v, uv, tri,
                    new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z0 + Cell), new Vector3(x0 + Cell, 0f, z0 + Cell), new Vector3(x0 + Cell, 0f, z0),
                    new Vector2(u0, v0), new Vector2(u0, v0 + dv), new Vector2(u0 + du, v0 + dv), new Vector2(u0 + du, v0), Vector3.up);
            }

        var asphalt = SaveMesh(name, v, uv, tri);
        curbMesh = null;
        if (p.kind == Kind.Curb)
        {
            // the curb is its own mesh (a "Curb" child of the Surface, shadows on): casting shadows from the asphalt too gave it acne
            v = new List<Vector3>(); uv = new List<Vector2>(); tri = new List<int>();
            var alongX = new Vector3(-h, 0f, -h);      // near (-Z) edge, curb body on +Z of it, running +X
            switch (p.curb)
            {
                case CurbShape.Straight:
                    Curb(v, uv, tri, alongX, Vector3.right, Vector3.forward, new[] { (0f, 1f), (Cell, 1f) }, true, true);
                    break;
                case CurbShape.OuterCorner:   // near edge + left (-X) edge, meeting in the corner
                    Curb(v, uv, tri, alongX, Vector3.right, Vector3.forward, new[] { (0f, 1f), (Cell, 1f) }, true, true);
                    Curb(v, uv, tri, new Vector3(-h, 0f, h), Vector3.back, Vector3.right, new[] { (0f, 1f), (Cell - CurbW, 1f) }, true, false);
                    break;
                case CurbShape.InnerCorner:   // the CurbW x CurbW block that joins two curbs meeting at an inside corner
                    Curb(v, uv, tri, alongX, Vector3.right, Vector3.forward, new[] { (0f, 1f), (CurbW, 1f) }, true, true);
                    break;
                case CurbShape.End:           // runs in from -X, ramps down to the asphalt before the +X side
                    Curb(v, uv, tri, alongX, Vector3.right, Vector3.forward, new[] { (0f, 1f), (Cell - CurbRamp - 0.1f, 1f), (Cell - 0.1f, 0.02f) }, true, true);
                    break;
                case CurbShape.EndRight:      // mirror image of End: runs in from +X, ramps down before the -X side (no turn of End gives this)
                    Curb(v, uv, tri, new Vector3(h, 0f, -h), Vector3.left, Vector3.forward, new[] { (0f, 1f), (Cell - CurbRamp - 0.1f, 1f), (Cell - 0.1f, 0.02f) }, true, true);
                    break;
            }
            curbMesh = SaveMesh(name + "_Curb", v, uv, tri);
        }
        return asphalt;
    }

    static Mesh SaveMesh(string name, List<Vector3> v, List<Vector2> uv, List<int> tri)
    {
        string path = $"{MeshDir}/{name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool create = mesh == null;
        if (create) mesh = new Mesh();
        mesh.Clear();
        mesh.name = name;
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        if (create) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>A curb extruded along <paramref name="dir"/> from <paramref name="start"/>; its body lies on the <paramref name="inward"/>
    /// side. Profile across it: back face at the edge, flat top, a bevel down to the road side. Each station = (distance along, height
    /// scale) so an end can ramp down. Faces are unshared, so normals come out flat.</summary>
    static void Curb(List<Vector3> v, List<Vector2> uv, List<int> tri, Vector3 start, Vector3 dir, Vector3 inward,
                     (float d, float s)[] stations, bool capStart, bool capEnd)
    {
        // profile points (across, up), walked from the back bottom over the top to the road-side bottom
        Vector2[] prof = { new Vector2(0f, 0f), new Vector2(0f, CurbH), new Vector2(CurbW - CurbBevel, CurbH), new Vector2(CurbW, CurbH - CurbBevel), new Vector2(CurbW, 0f) };
        Vector3 P(int i, int k) => start + dir * stations[k].d + inward * prof[i].x + Vector3.up * (prof[i].y * stations[k].s + 0.002f);

        for (int k = 0; k < stations.Length - 1; k++)
            for (int i = 0; i < prof.Length - 1; i++)
            {
                bool top = i == 1 || i == 2;
                Vector2 c = top ? CurbTopUv : CurbSideUv;
                // outward of each face: 0 back (away from the body), 1 top, 2 bevel, 3 road side
                Vector3 want = i == 0 ? -inward : i == 1 ? Vector3.up : i == 2 ? (Vector3.up + inward) : inward;
                var a = P(i, k); var b = P(i + 1, k); var e = P(i + 1, k + 1); var f = P(i, k + 1);
                Quad(v, uv, tri, a, b, e, f, c, c, c, c, want);
            }
        if (capStart) Cap(v, uv, tri, prof, k => P(k, 0), -dir);
        if (capEnd && stations[stations.Length - 1].s > 0.05f) Cap(v, uv, tri, prof, k => P(k, stations.Length - 1), dir);
    }

    static void Cap(List<Vector3> v, List<Vector2> uv, List<int> tri, Vector2[] prof, System.Func<int, Vector3> at, Vector3 outward)
    {
        int b = v.Count;
        for (int i = 0; i < prof.Length; i++) { v.Add(at(i)); uv.Add(CurbSideUv); }
        for (int i = 1; i < prof.Length - 1; i++)
        {
            Vector3 n = Vector3.Cross(v[b + i] - v[b], v[b + i + 1] - v[b]);
            if (Vector3.Dot(n, outward) >= 0f) { tri.Add(b); tri.Add(b + i); tri.Add(b + i + 1); }
            else { tri.Add(b); tri.Add(b + i + 1); tri.Add(b + i); }
        }
    }

    /// <summary>Quad a-b-c-d (a winding loop either way round): flipped if needed so its normal points along <paramref name="want"/>.</summary>
    static void Quad(List<Vector3> v, List<Vector2> uv, List<int> tri, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                     Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 want)
    {
        int i = v.Count;
        v.Add(a); v.Add(b); v.Add(c); v.Add(d); uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
        Vector3 n = Vector3.Cross(b - a, c - a);
        if (Vector3.Dot(n, want) >= 0f) { tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i); tri.Add(i + 2); tri.Add(i + 3); }
        else { tri.Add(i); tri.Add(i + 2); tri.Add(i + 1); tri.Add(i); tri.Add(i + 3); tri.Add(i + 2); }
    }

    /// <summary>Top-down thumbnail of the piece for the build menu.</summary>
    static Texture2D BuildIcon(GameObject prefabRoot, string name, Kind kind = Kind.Stalls)
    {
        string path = $"{IconDir}/{name}.png";
        var tmp = Object.Instantiate(prefabRoot);
        tmp.transform.position = new Vector3(0f, 900f, 0f);
        var rs = tmp.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);

        // Blank asphalt / curbs (Mr Savage, 2026-12-18): plain dark asphalt photographed from above read as an empty black square
        // on the dark menu card. Those get a key light, a lift of the dark tones and (curbs) a tilted view so the curb's height shows.
        bool bright = kind != Kind.Stalls;
        var bg = new Color(0.40f, 0.42f, 0.46f);
        var key = new Color(1f, 0f, 1f);                                       // keyed out after the lift, so the backdrop keeps its colour

        var camGo = new GameObject("__IconCam");
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.z) * (kind == Kind.Curb ? 1.25f : 1.08f);
        cam.transform.rotation = kind == Kind.Curb ? Quaternion.Euler(55f, 25f, 0f) : Quaternion.Euler(90f, 0f, 0f);
        cam.transform.position = b.center - cam.transform.forward * 50f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = bright ? key : bg;
        cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f; cam.aspect = 1f;
        GameObject lightGo = null;
        if (bright)
        {
            lightGo = new GameObject("__IconLight");
            var l = lightGo.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.4f; l.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
        }
        var rt = new RenderTexture(256, 256, 24);
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(256, 256, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); tex.Apply();
        RenderTexture.active = null;
        if (bright)
        {
            var px = tex.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                bool isKey = c.r > 0.8f && c.b > 0.8f && c.g < 0.2f;
                px[i] = isKey ? bg : new Color(Mathf.Pow(c.r, 0.55f), Mathf.Pow(c.g, 0.55f), Mathf.Pow(c.b, 0.55f));
            }
            tex.SetPixels(px); tex.Apply();
        }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex); Object.DestroyImmediate(camGo); Object.DestroyImmediate(tmp); rt.Release();
        if (lightGo != null) Object.DestroyImmediate(lightGo);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var template = AssetImporter.GetAtPath(IconDir + "/Grass1 Thumbnail.png") as TextureImporter;
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null && template != null)
        {
            var s = new TextureImporterSettings(); template.ReadTextureSettings(s); imp.SetTextureSettings(s);
            imp.textureCompression = template.textureCompression; imp.maxTextureSize = 256; imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ── helpers ──────────────────────────────────────────────────────────────────────────────────────

    static void Ensure(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        Directory.CreateDirectory(path);
        AssetDatabase.Refresh();
    }

    static void SetRef(Object target, string field, Object value)
    {
        if (target == null) return;
        var s = new SerializedObject(target);
        var p = s.FindProperty(field);
        if (p == null) return;
        p.objectReferenceValue = value;
        s.ApplyModifiedPropertiesWithoutUndo();
    }

    static void AddCategoryToScene(List<ObjDataSO> items)
    {
        var menu = Object.FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
        if (menu == null) { Debug.LogError("[ParkingSetup] No BuildMenuUI in the open scene - open Main.unity and run again."); return; }
        var s = new SerializedObject(menu);
        var cats = s.FindProperty("categories");
        int found = -1, after = -1;
        for (int i = 0; i < cats.arraySize; i++)
        {
            string id = cats.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue;
            if (id == CategoryId) found = i;
            if (id == "Grounds 2.0") after = i;
        }
        if (found < 0)
        {
            found = after >= 0 ? after + 1 : cats.arraySize;
            cats.InsertArrayElementAtIndex(Mathf.Min(found, cats.arraySize));
            if (found >= cats.arraySize) found = cats.arraySize - 1;
        }
        var cat = cats.GetArrayElementAtIndex(found);
        cat.FindPropertyRelative("id").stringValue = CategoryId;
        cat.FindPropertyRelative("displayName").stringValue = CategoryId;
        cat.FindPropertyRelative("icon").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(CategoryIcon);
        var list = cat.FindPropertyRelative("items");
        list.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        s.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
    }
}
