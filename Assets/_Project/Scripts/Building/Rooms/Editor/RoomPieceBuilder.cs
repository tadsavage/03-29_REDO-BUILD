#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Rooms > Build Office Pieces (2026-12-23): the wall, corner and door a drag-out office is made of. Glass below,
/// and above half height the warehouse wall's own upper half (its mesh cut at the middle), so tops and faces are flush.
/// They are ordinary wall placeables (ids 965-967, 973, a door per room type 977-978), and the furniture (968-972, 974-976, 979-984); none are
/// on the build bar. Re-runnable: assets are updated in place.
/// </summary>
public static partial class RoomPieceBuilder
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
        Piece(967, "Office Door", "OfficeDoor", "Wall", "Wall", DoorBelow, 10);
        Piece(977, "HR Office Door", "HrOfficeDoor", "Wall", "Wall", DoorBelow, 8);
        Piece(978, "Break Room Door", "BreakRoomDoor", "Wall", "Wall", DoorBelow, 4);
        Piece(973, "Office T", "OfficeT", "T-Wall", "T-Wall", TeeBelow);
        Furniture();
        HrFurniture();
        BreakFurniture();
        AssetDatabase.SaveAssets();
        Debug.LogWarning("[RoomPieceBuilder] Built the office walls and furniture.");
    }

    static void Piece(int id, string title, string file, string shape, string copyOf, System.Action<Transform> below, int hourly = 0, bool whole = false)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Walls + shape + ".prefab");
        var top = whole ? null : SaveMesh(file + "Top", CutAbove(source.GetComponentInChildren<MeshFilter>().sharedMesh, Half));

        string prefabPath = OutDir + "/" + file + ".prefab";
        AssetDatabase.DeleteAsset(prefabPath);
        AssetDatabase.CopyAsset(Walls + shape + ".prefab", prefabPath);
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        root.name = file;
        if (!whole) root.GetComponentInChildren<MeshFilter>().sharedMesh = top;
        below(root.transform);
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.layer;

        bool door = title.EndsWith("Door");
        if (door && root.TryGetComponent<UnityEngine.AI.NavMeshObstacle>(out var block)) Object.DestroyImmediate(block);

        string soPath = SoDir + file + ".asset";
        var so = Data(soPath, copyOf);
        so.name = file; so.id = id; so.objName = title; so.cost = 0; so.hourlyCost = door ? hourly : 0; so.category = "Walls";   // the room's upkeep hangs on its door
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

    static void Furnish(int id, string title, string file, int cost, bool walkThrough, bool rug, System.Action<Transform> fill,
                        Vector2Int[] squares = null, bool fit = false)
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
        if (fit)   // pieces that are not one centred square: click what you see
        {
            var seen = Bounds(root.transform);
            box.center = seen.center; box.size = seen.size;
        }
        if (squares == Nine) { box.center = new Vector3(0, 0.03f, 0); box.size = new Vector3(Cell * 3 - 0.1f, 0.06f, Cell * 3 - 0.1f); }   // click its floor: a machine may stand on it
        root.AddComponent<PlacedObject>();
        root.AddComponent<BuildingData>();
        root.AddComponent<BuildingHighlighter>();

        string soPath = SoDir + file + ".asset", prefabPath = OutDir + "/" + file + ".prefab";
        var so = Data(soPath, "Vending_machine_blue");
        so.name = file; so.id = id; so.objName = title; so.cost = cost; so.hourlyCost = 0; so.category = "Office Furniture"; so.GL_Line = "Flavor";
        bool many = rug || squares != null;
        so.footprint = squares == Four || rug ? new Vector2Int(2, 2) : squares == ThreeWide ? new Vector2Int(3, 1) : squares == Nine ? new Vector2Int(3, 3) : Vector2Int.one;
        so.customShapeOffsets = squares ?? (many ? Four : One); so.bufferOffsets = new Vector2Int[0];
        so.canOverlapBufferCells = false; so.ignorePlacementRules = rug; so.pathfindingClear = walkThrough; so.navArea = walkThrough ? 0 : 1;
        so.objHeight = rug ? 0f : tall; so.worldYOffset = 0f; so.isStackable = false; so.isFloor = false;
        so.allowedAgents = AgentType.Human | AgentType.Rat;

        SetRef(root.GetComponent<BuildingData>(), "objDataSO", so);
        SetRef(root.GetComponent<PlacedObject>(), "data", so);
        so.prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        Register(so);
    }

    // ── HR office and break room ─────────────────────────────────────────────────────────────────────────
    // A wall piece faces +Z with its back on the face of the wall in the square behind it (z = Back).

    const string HrPrefab = "Assets/_Project/Prefabs/BackOffice/HrOffice.prefab";
    const string Breakroom = "Assets/_Project/Prefabs/Flavor/Breakroom.prefab";
    const string Flavor = "Assets/_Project/Prefabs/Flavor/";
    const float Back = Face / 2 - Cell;

    static readonly Vector2Int[] One = new Vector2Int[0];
    static readonly Vector2Int[] ThreeWide = { new(-1, 0), new(0, 0), new(1, 0) };
    static readonly Vector2Int[] Four = { new(0, 0), new(1, 0), new(0, 1), new(1, 1) };

    static void HrFurniture()
    {
        var office = PrefabUtility.LoadPrefabContents(HrPrefab);
        try
        {
            Furnish(974, "Visitor Chair", "VisitorChair", 0, true, false, r =>
            {
                var c = Take(office.transform, "VisitorChair", r);
                Centre(c, Vector3.zero);
            });
        }
        finally { PrefabUtility.UnloadPrefabContents(office); }
        Furnish(975, "Filing Cabinet", "RoomCabinet", 0, true, false, r => Solid(AgainstWall(Turned(Model(Flavor + "Filing Cabinet.prefab", r), 180f))), fit: true);   // the model's drawers face -Z
        Furnish(976, "Vending Machine", "RoomVending", 0, true, false, r => Solid(AgainstWall(Model(Flavor + "Vending_machine_blue.prefab", r))), fit: true);
    }

    static void BreakFurniture()
    {
        var room = PrefabUtility.LoadPrefabContents(Breakroom);
        try
        {
            var model = room.transform;
            // The counter, its sink, the coffee maker and the cabinet over it: on the back wall of the model, turned to face +Z.
            Furnish(979, "Kitchen Counter", "RoomCounter", 0, true, false, r =>
            {
                var counter = Bounds(Deep(model, "Cabinet_Breakroom"));
                var pivot = new Vector3(counter.center.x, FloorTop, counter.max.z);
                foreach (var name in new[] { "Cabinet_Breakroom", "Sink_Breakroom", "Coffee_Machine", "Coffee_Urn", "Cabinet_BrkRm_Wall", "Mug_Brn" })
                    Move(Copy(model, name, r), pivot, 180f, new Vector3(0, 0, Back));
                Solid(r.Find("Cabinet_Breakroom"));
            }, ThreeWide, true);
            Furnish(980, "Fridge", "RoomFridge", 0, true, false, r => Solid(AgainstWall(Turned(Copy(model, "Fridge", r), 180f))), fit: true);
            Furnish(981, "Break Table", "RoomTable", 0, true, false, r =>
            {
                var middle = new Vector3(Cell / 2, 0, Cell / 2);
                var table = Bounds(Deep(model, "Table_BrkRm"));
                var pivot = new Vector3(table.center.x, FloorTop, table.center.z);
                foreach (var name in new[] { "Table_BrkRm", "Cup_Blue", "Cup_Grn", "Cup_Red", "Cup_Wht" })
                    Move(Copy(model, name, r), pivot, 0f, middle);
                Solid(r.Find("Table_BrkRm"));
                // Six of the same chair round it, each turned to face the table (its seat knows which way it faces now).
                for (int i = 0; i < 6; i++)
                {
                    var chair = Copy(model, "Chair_Brk4", r);
                    chair.name = "Chair_" + (i + 1);
                    Centre(chair, Vector3.zero);
                    var out_ = Quaternion.Euler(0, 30f + i * 60f, 0) * Vector3.forward;
                    var faces = chair.GetComponent<Seat>().Forward;
                    chair.RotateAround(Vector3.zero, Vector3.up, Vector3.SignedAngle(faces, -out_, Vector3.up));
                    Centre(chair, middle + out_ * 1.02f);
                }
            }, Four, true);
            // The board and what is pinned to it: on the left wall of the model, turned to face +Z.
            Furnish(983, "Bulletin Board", "RoomBoard", 0, true, false, r =>
            {
                var board = Bounds(Deep(model, "Bulletin_Board"));
                var pivot = new Vector3(board.min.x, FloorTop, board.center.z);
                foreach (var name in new[] { "Bulletin_Board", "Post1", "Post2", "Post3", "Post4", "Post5", "Post6", "Post7", "Post8" })
                    Move(Copy(model, name, r), pivot, -90f, new Vector3(0, 0, Back + 0.005f));
            }, fit: true);
            Furnish(984, "Trash Bin", "RoomBin", 0, false, false, r => Centre(Copy(model, "Garbage_Brk", r), Vector3.zero), fit: true);
        }
        finally { PrefabUtility.UnloadPrefabContents(room); }
        TimeClockPiece();
    }

    const float FloorTop = 0.01f;   // the break room model's floor in its prefab

    static void TimeClockPiece()
    {
        var body = Mat("ClockBody", new Color(0.30f, 0.32f, 0.35f));
        var screen = Mat("ClockScreen", new Color(0.08f, 0.10f, 0.12f));
        var red = Mat("ClockRed", new Color(1f, 0.08f, 0.05f));
        Furnish(982, "Time Clock", "RoomClock", 0, true, false, r =>
        {
            var visual = new GameObject("Clock").transform;
            visual.SetParent(r, false);
            visual.localPosition = new Vector3(0, 0, Back + 0.004f);
            // The same placeholder box TimeClock draws on a fixed break room.
            ClockPart(visual, "ClockBody", new Vector3(0f, 1.18f, 0.07f), new Vector3(0.30f, 0.40f, 0.14f), body);
            ClockPart(visual, "ClockScreen", new Vector3(0f, 1.26f, 0.142f), new Vector3(0.20f, 0.09f, 0.01f), screen);
            ClockPart(visual, "ClockSlot", new Vector3(0f, 1.10f, 0.142f), new Vector3(0.16f, 0.025f, 0.01f), screen);
            ClockPart(visual, "ClockLight", new Vector3(0.10f, 1.34f, 0.15f), new Vector3(0.035f, 0.035f, 0.025f), red);
            var stand = new GameObject("Stand").transform;
            stand.SetParent(r, false);
            stand.localPosition = new Vector3(0, 0, Back + 0.65f);
            stand.localRotation = Quaternion.LookRotation(Vector3.right);   // the line runs along the wall
            r.gameObject.AddComponent<TimeClock>().mounts = new[] { new TimeClock.Mount { visual = visual, stand = stand } };
        }, fit: true);
    }

    static void ClockPart(Transform parent, string name, Vector3 pos, Vector3 size, Material material)
    {
        (pos, size) = TimeClock.Scaled(pos, size);
        Box(parent, name, pos, size, material);
    }

    static Material Mat(string name, Color c)
    {
        string path = OutDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Transform Deep(Transform root, string name)
    {
        var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
        if (t == null) throw new System.Exception("[RoomPieceBuilder] " + root.name + " has no " + name);
        return t;
    }

    // A copy of one mesh of the model, standing where it stands there, without anything that belonged to the whole room.
    static Transform Copy(Transform from, string name, Transform to)
    {
        var source = Deep(from, name);
        var copy = Object.Instantiate(source.gameObject, source.position, source.rotation).transform;
        copy.name = name;
        copy.localScale = source.lossyScale;
        for (int i = copy.childCount - 1; i >= 0; i--) Object.DestroyImmediate(copy.GetChild(i).gameObject);
        foreach (var d in copy.GetComponents<WallMountedDecor>()) Object.DestroyImmediate(d);
        copy.SetParent(to, true);
        return copy;
    }

    static Transform Model(string prefab, Transform to)
    {
        var copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefab), to).transform;
        copy.position = Vector3.zero;
        foreach (var t in new[] { typeof(BuildingHighlighter), typeof(BuildingData), typeof(PlacedObject), typeof(UnityEngine.AI.NavMeshObstacle) })
            foreach (var old in copy.GetComponentsInChildren(t, true)) Object.DestroyImmediate(old);
        return copy;
    }

    static void Move(Transform t, Vector3 pivot, float yaw, Vector3 to)
    {
        var turn = Quaternion.Euler(0, yaw, 0);
        t.position = turn * (t.position - pivot) + to;
        t.rotation = turn * t.rotation;
    }

    static Transform Turned(Transform t, float yaw)
    {
        t.RotateAround(t.position, Vector3.up, yaw);
        return t;
    }

    static Transform AgainstWall(Transform t)
    {
        var b = Bounds(t);
        t.position += new Vector3(-b.center.x, -b.min.y, Back - b.min.z);
        return t;
    }

    // People walk round it: a carving box the size of what is drawn (the piece's own square is left open).
    static void Solid(Transform t)
    {
        foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            var b = mf.sharedMesh.bounds;
            var block = mf.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            block.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            block.center = b.center; block.size = b.size;
            block.carving = true; block.carveOnlyStationary = true;
            return;   // the body is the first mesh
        }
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
