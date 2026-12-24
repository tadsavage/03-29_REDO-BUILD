#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Rooms > Build Office Pieces (2026-12-23): the wall, corner and door a drag-out office is made of. Glass below,
/// and above half height the warehouse wall's own upper half (its mesh cut at the middle), so tops and faces are flush.
/// They are ordinary wall placeables (ids 965-967, 973), and the furniture (968-972); none are on the build bar. Re-runnable: assets are updated in place.
/// </summary>
public static class RoomPieceBuilder
{
    const string Walls = "Assets/_Project/Prefabs/Walls/";
    const string OutDir = "Assets/_Project/Prefabs/Rooms";
    const string SoDir = "Assets/_Project/ScriptableObjects/PrefabSOs/";
    const string RegistryPath = "Assets/_Project/ScriptableObjects/Obj Data Registry.asset";
    const float Cell = 1.325f, Half = 4.5f, Face = 0.32f, Trim = 0.36f;

    static Material _glass, _frame;

    [MenuItem("Tools/Rooms/Build Office Pieces")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(OutDir);
        _glass = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Prefabs/BackOffice/OfficeGlass.mat");
        _frame = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Prefabs/BackOffice/OfficeFrame.mat");
        Piece(965, "Office Wall", "OfficeWall", "Wall", "Wall", WallBelow);
        Piece(966, "Office Corner", "OfficeCorner", "Corner", "Corner", CornerBelow);
        Piece(967, "Office Door", "OfficeDoor", "Wall", "Wall", DoorBelow);
        Piece(973, "Office T", "OfficeT", "T-Wall", "T-Wall", TeeBelow);
        Furniture();
        AssetDatabase.SaveAssets();
        Debug.LogWarning("[RoomPieceBuilder] Built the office walls and furniture.");
    }

    static void Piece(int id, string title, string file, string shape, string copyOf, System.Action<Transform> below)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Walls + shape + ".prefab");
        var top = SaveMesh(file + "Top", CutAbove(source.GetComponentInChildren<MeshFilter>().sharedMesh, Half));

        string prefabPath = OutDir + "/" + file + ".prefab";
        AssetDatabase.DeleteAsset(prefabPath);
        AssetDatabase.CopyAsset(Walls + shape + ".prefab", prefabPath);
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        root.name = file;
        root.GetComponentInChildren<MeshFilter>().sharedMesh = top;
        below(root.transform);
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.layer;

        bool door = title == "Office Door";
        if (door && root.TryGetComponent<UnityEngine.AI.NavMeshObstacle>(out var block)) Object.DestroyImmediate(block);

        string soPath = SoDir + file + ".asset";
        var so = Data(soPath, copyOf);
        so.name = file; so.id = id; so.objName = title; so.cost = 0; so.hourlyCost = door ? 10 : 0; so.category = "Walls";   // the office's upkeep hangs on its door
        so.GL_Line = "Walls";
        so.canBeReplacedByDoor = false; so.replacesWalls = false;
        so.pathfindingClear = door; so.navArea = door ? 0 : 1;
        so.allowedAgents = AgentType.Human | AgentType.Rat;

        SetRef(root.GetComponent<BuildingData>(), "objDataSO", so);
        SetRef(root.GetComponent<PlacedObject>(), "data", so);
        so.prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        Register(so);
    }

    // ── furniture ────────────────────────────────────────────────────────────────────────────────────────
    // Each piece is centred on its square (the rug on four). At rotation 0 the chair faces +Z and the desk is what it faces.

    const string Office = "Assets/_Project/Prefabs/BackOffice/BuyerOffice.prefab";

    static void Furniture()
    {
        var office = PrefabUtility.LoadPrefabContents(Office);
        try
        {
            var from = office.transform;
            Furnish(968, "Office Chair", "OfficeChair", 0, true, false, r =>
            {
                var c = Take(from, "Chair", r);
                foreach (var t in new[] { typeof(BuildingHighlighter), typeof(BuildingData), typeof(PlacedObject), typeof(BoxCollider) })
                    foreach (var old in c.GetComponentsInChildren(t, true)) Object.DestroyImmediate(old);
                c.localRotation = Quaternion.Euler(0, 180f, 0) * c.localRotation;
                Centre(c, Vector3.zero);
            });
            Furnish(969, "Office Desk", "OfficeDesk", 0, false, false, r =>
            {
                // The office's own layout, turned round, with the desk pulled toward the chair.
                var middle = from.Find("Desk").localPosition; middle.z = 0.39f;
                var at = new Vector3(0, 0, -0.36f);
                foreach (var name in new[] { "Desk", "Monitor", "Keyboard", "Mouse", "Tower" })
                {
                    var c = Take(from, name, r);
                    var p = Quaternion.Euler(0, 180f, 0) * (c.localPosition - middle);
                    p.x = name == "Tower" ? 0.5f : p.x * 0.75f;
                    c.localPosition = p + at;
                    c.localRotation = Quaternion.Euler(0, 180f, 0) * c.localRotation;
                    if (name == "Desk") c.localScale = Vector3.Scale(c.localScale, new Vector3(0.75f, 1f, 1f));
                }
            });
            Furnish(970, "Office Plant", "OfficePlant", 150, false, false, r =>
            {
                var c = Take(from, "PlantDesk.2", r);
                var b = Bounds(c);
                c.localScale *= 1f / Mathf.Max(b.size.x, b.size.z);
                Centre(c, Vector3.zero);
            });
            Furnish(971, "Office Water Cooler", "OfficeCooler", 500, false, false, r => Centre(Take(from, "WaterCooler", r), Vector3.zero));
            Furnish(972, "Office Rug", "OfficeRug", 300, true, true, r =>
            {
                var rug = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Prefabs/BackOffice/OfficeRug.mat");
                Box(r, "Rug", new Vector3(Cell / 2, 0.012f, Cell / 2), new Vector3(2.4f, 0.014f, 2.4f), rug);
            });
        }
        finally { PrefabUtility.UnloadPrefabContents(office); }
    }

    static void Furnish(int id, string title, string file, int cost, bool walkThrough, bool rug, System.Action<Transform> fill)
    {
        var root = new GameObject(file);
        fill(root.transform);
        foreach (var col in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
        var box = root.AddComponent<BoxCollider>();
        box.isTrigger = true;
        float wide = rug ? Cell * 2 : 1.2f;
        float tall = rug ? 0.05f : Mathf.Max(0.3f, Bounds(root.transform).max.y);
        box.center = new Vector3(rug ? Cell / 2 : 0, tall / 2, rug ? Cell / 2 : 0);
        box.size = new Vector3(wide, tall, wide);
        root.AddComponent<PlacedObject>();
        root.AddComponent<BuildingData>();
        root.AddComponent<BuildingHighlighter>();

        string soPath = SoDir + file + ".asset", prefabPath = OutDir + "/" + file + ".prefab";
        var so = Data(soPath, "Vending_machine_blue");
        so.name = file; so.id = id; so.objName = title; so.cost = cost; so.hourlyCost = 0; so.category = "Office Furniture"; so.GL_Line = "Flavor";
        so.footprint = rug ? new Vector2Int(2, 2) : Vector2Int.one;
        so.customShapeOffsets = new Vector2Int[0]; so.bufferOffsets = new Vector2Int[0];
        so.canOverlapBufferCells = false; so.ignorePlacementRules = rug; so.pathfindingClear = walkThrough; so.navArea = walkThrough ? 0 : 1;
        so.objHeight = rug ? 0f : tall; so.worldYOffset = 0f; so.isStackable = false; so.isFloor = false;
        so.allowedAgents = AgentType.Human | AgentType.Rat;

        SetRef(root.GetComponent<BuildingData>(), "objDataSO", so);
        SetRef(root.GetComponent<PlacedObject>(), "data", so);
        so.prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        Register(so);
    }

    static Transform Take(Transform from, string name, Transform to)
    {
        var copy = Object.Instantiate(from.Find(name).gameObject, to);
        copy.name = name;
        return copy.transform;
    }

    static Bounds Bounds(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // Puts the middle of what is drawn over the point, feet on the floor.
    static void Centre(Transform t, Vector3 point)
    {
        var b = Bounds(t);
        t.position += new Vector3(point.x - b.center.x, point.y - b.min.y, point.z - b.center.z);
    }

    // ── assets ───────────────────────────────────────────────────────────────────────────────────────────

    static ObjDataSO Data(string path, string copyOf)
    {
        var so = AssetDatabase.LoadAssetAtPath<ObjDataSO>(path);
        if (so != null) return so;
        so = ScriptableObject.CreateInstance<ObjDataSO>();
        EditorUtility.CopySerialized(AssetDatabase.LoadAssetAtPath<ObjDataSO>(SoDir + copyOf + ".asset"), so);
        AssetDatabase.CreateAsset(so, path);
        return so;
    }

    static void Register(ObjDataSO so)
    {
        EditorUtility.SetDirty(so);
        var registry = AssetDatabase.LoadAssetAtPath<ObjDataRegistry>(RegistryPath);
        if (!registry.buttonSOs.Contains(so)) { registry.buttonSOs.Add(so); EditorUtility.SetDirty(registry); }
    }

    // ── below half height ────────────────────────────────────────────────────────────────────────────────

    static void WallBelow(Transform root)
    {
        Box(root, "Glass", new Vector3(0, Half / 2, 0), new Vector3(Cell, Half, Face), _glass);
        Rails(root, Vector3.zero, Cell, false);
        foreach (var x in new[] { -1f, 1f })
            Box(root, "Mullion", new Vector3(x * (Cell / 2 - 0.02f), Half / 2, 0), new Vector3(0.04f, Half, Trim), _frame);
    }

    // The corner joins its south and east neighbours at rotation 0.
    static void CornerBelow(Transform root)
    {
        float south = Cell / 2 + Face / 2, east = Cell / 2 - Face / 2;
        var southMid = new Vector3(0, 0, (Face / 2 - Cell / 2) / 2);
        var eastMid = new Vector3((Face / 2 + Cell / 2) / 2, 0, 0);
        Box(root, "GlassSouth", southMid + Vector3.up * Half / 2, new Vector3(Face, Half, south), _glass);
        Box(root, "GlassEast", eastMid + Vector3.up * Half / 2, new Vector3(east, Half, Face), _glass);
        Rails(root, southMid, south, true);
        Rails(root, eastMid, east, false);
        Box(root, "Post", new Vector3(0, Half / 2, 0), new Vector3(0.12f, Half, 0.12f), _frame);
        Box(root, "Mullion", new Vector3(0, Half / 2, -(Cell / 2 - 0.02f)), new Vector3(Trim, Half, 0.04f), _frame);
        Box(root, "Mullion", new Vector3(Cell / 2 - 0.02f, Half / 2, 0), new Vector3(0.04f, Half, Trim), _frame);
    }

    // Where another wall butts into an office wall. It joins west, east and south at rotation 0, like the T-Wall's mesh.
    static void TeeBelow(Transform root)
    {
        WallBelow(root);
        float south = Cell / 2 - Face / 2;
        var mid = new Vector3(0, 0, -(Face / 2 + Cell / 2) / 2);
        Box(root, "GlassSouth", mid + Vector3.up * Half / 2, new Vector3(Face, Half, south), _glass);
        Rails(root, mid, south, true);
        Box(root, "Mullion", new Vector3(0, Half / 2, -(Cell / 2 - 0.02f)), new Vector3(Trim, Half, 0.04f), _frame);
    }

    // +Z is the inside of the room: the leaf stands open that way. Nothing crosses the opening.
    static void DoorBelow(Transform root)
    {
        const float post = 0.15f, height = 2.15f;
        float gap = Cell - 2 * post;
        foreach (var x in new[] { -1f, 1f })
            Box(root, "Jamb", new Vector3(x * (Cell - post) / 2, Half / 2, 0), new Vector3(post, Half, Trim), _frame);
        Box(root, "Header", new Vector3(0, height + 0.05f, 0), new Vector3(gap, 0.1f, Trim), _frame);
        Box(root, "GlassOver", new Vector3(0, (height + 0.1f + Half) / 2, 0), new Vector3(gap, Half - height - 0.1f, Face), _glass);
        Box(root, "Rail", new Vector3(0, Half, 0), new Vector3(Cell, 0.12f, Trim), _frame);
        var hinge = new GameObject("GlassDoor").transform;
        hinge.SetParent(root, false);
        hinge.localPosition = new Vector3(-gap / 2, 0, 0);
        hinge.localRotation = Quaternion.Euler(0, -80f, 0);
        Box(hinge, "Leaf", new Vector3(gap / 2, height / 2, 0), new Vector3(gap, height, 0.04f), _glass);
        Box(hinge, "Handle", new Vector3(gap - 0.1f, 1.05f, -0.05f), new Vector3(0.03f, 0.25f, 0.03f), _frame);
    }

    static void Rails(Transform root, Vector3 at, float length, bool alongZ)
    {
        Vector3 Size(float h) => alongZ ? new Vector3(Trim, h, length) : new Vector3(length, h, Trim);
        Box(root, "Sill", at + Vector3.up * 0.05f, Size(0.1f), _frame);
        Box(root, "Rail", at + Vector3.up * Half, Size(0.12f), _frame);
    }

    static void Box(Transform parent, string name, Vector3 pos, Vector3 size, Material material)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(g.GetComponent<Collider>());
    }

    // ── the warehouse wall's upper half ──────────────────────────────────────────────────────────────────

    static Mesh CutAbove(Mesh source, float height)
    {
        var v = source.vertices; var n = source.normals; var uv = source.uv; var t = source.triangles;
        var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int i = 0; i < t.Length; i += 3)
        {
            var poly = new List<(Vector3 p, Vector3 n, Vector2 uv)>();
            for (int k = 0; k < 3; k++)
            {
                int a = t[i + k], b = t[i + (k + 1) % 3];
                bool aUp = v[a].y >= height, bUp = v[b].y >= height;
                if (aUp) poly.Add((v[a], n[a], uv[a]));
                if (aUp == bUp) continue;
                float f = (height - v[a].y) / (v[b].y - v[a].y);
                poly.Add((Vector3.Lerp(v[a], v[b], f), Vector3.Lerp(n[a], n[b], f).normalized, Vector2.Lerp(uv[a], uv[b], f)));
            }
            int first = verts.Count;
            foreach (var c in poly) { verts.Add(c.p); norms.Add(c.n); uvs.Add(c.uv); }
            for (int k = 2; k < poly.Count; k++) { tris.Add(first); tris.Add(first + k - 1); tris.Add(first + k); }
        }
        var mesh = new Mesh();
        mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh SaveMesh(string name, Mesh mesh)
    {
        string path = OutDir + "/" + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        mesh.name = name;
        if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        EditorUtility.CopySerialized(mesh, old);
        return old;
    }

    static void SetRef(Object target, string field, Object value)
    {
        var s = new SerializedObject(target);
        s.FindProperty(field).objectReferenceValue = value;
        s.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
