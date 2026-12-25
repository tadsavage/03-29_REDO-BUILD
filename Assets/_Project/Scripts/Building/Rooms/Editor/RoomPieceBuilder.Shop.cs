#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Tools > Rooms > Build Shop Pieces (2026-12-24): the maintenance shop's roll-up door (1006, 1007), repair bay with its winch (1008), workbench, tool
/// chest, parts shelf, welder, grease drum, tire rack, calendar (1009-1015) and the build item (1005). Its walls are the bathroom's (986-988).
/// Pictures and sounds first: python Art/Tools/shop_art.py and shop_calendars.py. Re-runnable, with Main.unity open.</summary>
public static partial class RoomPieceBuilder
{
    const string ShopDir = "Assets/_Project/Resources/Maintenance/";
    const float ShopOpening = 4.2f;   // a reach truck's mast is 4.07 m, a wall under a deck ends at 4.3
    static readonly Vector2Int[] Nine = { new(0, 0), new(-1, -1), new(0, -1), new(1, -1), new(-1, 0), new(1, 0), new(-1, 1), new(0, 1), new(1, 1) };

    [MenuItem("Tools/Rooms/Build Shop Pieces")]
    public static void BuildShop()
    {
        Directory.CreateDirectory(OutDir);
        ShopTex("Floor", 0.25f); See(ShopTex("Bay", 0.3f)); ShopTex("Shutter", 0.45f); ShopTex("Calendar", 0f);
        foreach (var m in new[] { "June", "August", "October", "December" }) ShopTex("Chen" + m, 0.2f);

        Piece(RoomRules.ShopDoorId, "Maintenance Shop Door", "ShopDoor", "Wall", "Wall", ShopDoorMiddle);
        Piece(RoomRules.ShopDoorSideId, "Maintenance Shop Side Door", "ShopDoorSide", "Wall", "Wall", ShopDoorSide);
        Furnish(RoomRules.BayId, "Repair Bay", "ShopBay", 0, true, false, ShopBay, Nine);
        Furnish(RoomRules.WorkbenchId, "Workbench", "ShopWorkbench", 0, true, false, Workbench, ThreeWide, true);
        Furnish(RoomRules.ToolChestId, "Tool Chest", "ShopToolChest", 0, true, false, ToolChest, fit: true);
        Furnish(RoomRules.PartsShelfId, "Parts Shelf", "ShopPartsShelf", 0, true, false, PartsShelf, fit: true);
        Furnish(RoomRules.WelderId, "Welder", "ShopWelder", 0, true, false, Welder, fit: true);
        Furnish(RoomRules.GreaseId, "Grease Drum", "ShopGrease", 0, true, false, GreaseDrum, fit: true);
        Furnish(RoomRules.TireRackId, "Tire Rack", "ShopTireRack", 0, true, false, TireRack, fit: true);
        Furnish(RoomRules.CalendarId, "PM Calendar", "ShopCalendar", 0, true, false, Calendar, fit: true);

        ShopTools(); MechanicVan();
        var so = Data(SoDir + "MaintenanceShop.asset", "Breakroom");
        so.name = "MaintenanceShop"; so.id = RoomRules.ShopItem; so.objName = RoomRules.TitleOf(RoomType.MaintenanceShop);
        so.cost = RoomRules.StartingPrice(RoomType.MaintenanceShop); so.hourlyCost = 0;
        so.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OutDir + "/ShopWorkbench.prefab");
        so.icon = Shot(OutDir + "/MaintenanceShopIcon.png", root =>
        {
            Transform Get(string file, Vector3 at) { var t = ((GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(OutDir + "/" + file + ".prefab"), root)).transform; t.localPosition = at; return t; }
            Get("ShopWorkbench", Vector3.zero);
            Get("ShopToolChest", new Vector3(1.0f, 0f, 1.0f)).localRotation = Quaternion.Euler(0f, -25f, 0f);
            Get("ShopGrease", new Vector3(-1.2f, 0f, 1.1f));
            Box(root, "Floor", new Vector3(0f, -0.05f, 0f), new Vector3(4f, 0.1f, 2.6f), AssetDatabase.LoadAssetAtPath<Material>(ShopDir + "Floor.mat"));
        });
        Register(so);
        AddToOffices(so);
        AssetDatabase.SaveAssets();
        Debug.LogWarning("[RoomPieceBuilder] Built the maintenance shop pieces.");
    }

    /// <summary>What a mechanic carries. The cart is pushed: its handle is at the back (-Z). The wrench stands on the bolt, grip up.</summary>
    static void ShopTools()
    {
        void Save(string name, System.Action<Transform> fill)
        {
            var root = new GameObject(name); fill(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, ShopDir + name + ".prefab"); Object.DestroyImmediate(root);
        }
        Save("ToolCart", r =>
        {
            foreach (float y in new[] { 0.20f, 0.80f }) { Box(r, "Tray" + y, new Vector3(0, y, 0), new Vector3(0.52f, 0.04f, 0.62f), Red); foreach (float x in new[] { -0.25f, 0.25f }) Box(r, "Rim" + y + x, new Vector3(x, y + 0.04f, 0), new Vector3(0.02f, 0.07f, 0.62f), Red); }
            foreach (float x in new[] { -0.24f, 0.24f }) foreach (float z in new[] { -0.29f, 0.29f }) { Box(r, "Post" + x + z, new Vector3(x, 0.5f, z), new Vector3(0.03f, 0.62f, 0.03f), Dark); Tube(r, "Wheel" + x + z, new Vector3(x, 0.07f, z), 0.13f, 0.04f, Vector3.right, Rubber); }
            foreach (float x in new[] { -0.22f, 0.22f }) Box(r, "Arm" + x, new Vector3(x, 0.92f, -0.33f), new Vector3(0.025f, 0.22f, 0.025f), Steel);
            Tube(r, "Handle", new Vector3(0, 1.02f, -0.35f), 0.035f, 0.5f, Vector3.right, Steel);
            Box(r, "Box", new Vector3(-0.05f, 0.92f, 0.12f), new Vector3(0.34f, 0.18f, 0.2f), Yellow); Box(r, "Can", new Vector3(0.17f, 0.91f, -0.14f), new Vector3(0.09f, 0.18f, 0.09f), Shop("Blue", 0.10f, 0.32f, 0.62f));
            Box(r, "Rag", new Vector3(-0.1f, 0.83f, -0.16f), new Vector3(0.2f, 0.03f, 0.16f), Shop("Rag", 0.62f, 0.22f, 0.16f, 0f)); Box(r, "Parts", new Vector3(0, 0.32f, 0), new Vector3(0.4f, 0.2f, 0.42f), Plank);
        });
        Save("Wrench", r =>
        {
            Box(r, "Grip", new Vector3(0, 0.22f, 0), new Vector3(0.04f, 0.36f, 0.018f), Steel); Tube(r, "Ring", Vector3.zero, 0.1f, 0.03f, Vector3.forward, Steel); Tube(r, "Bolt", Vector3.zero, 0.05f, 0.05f, Vector3.forward, Dark);
        });
    }

    /// <summary>The snack van in dark red with a mechanic in it.</summary>
    static void MechanicVan()
    {
        var man = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/polyperfect/Low Poly Animated People/- Prefabs/man_mechanic.prefab"));
        man.GetComponentInChildren<Animator>().runtimeAnimatorController = Upright;
        var vendor = PrefabUtility.SaveAsPrefabAsset(man, ShopDir + "MechanicMan.prefab"); Object.DestroyImmediate(man);
        PaintVan("MechanicVan", ShopDir, Shop("VanBody", 0.50f, 0.09f, 0.08f, 0.5f), Shop("VanStripe", 0.95f, 0.80f, 0.20f, 0.4f), new Color(0.98f, 0.86f, 0.30f), "FORK IT\nFIXED", vendor);
    }

    // ── small helpers ────────────────────────────────────────────────────────────────────────────────────

    static Material ShopTex(string name, float smooth)
    {
        string png = ShopDir + name + ".png", path = ShopDir + name + ".mat";
        if (AssetImporter.GetAtPath(png) is TextureImporter ti && (ti.maxTextureSize != 1024 || ti.anisoLevel != 4)) { ti.maxTextureSize = 1024; ti.anisoLevel = 4; ti.alphaIsTransparency = name == "Bay"; ti.SaveAndReimport(); }
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png)); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }
    static Material Shop(string name, float r, float g, float b, float smooth = 0.3f, float metal = 0f)
    {
        var m = Mat("Shop" + name, new Color(r, g, b)); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        return m;
    }
    static Material Steel => Shop("Steel", 0.56f, 0.58f, 0.60f, 0.6f, 0.5f);
    static Material Dark => Shop("Dark", 0.13f, 0.13f, 0.14f);
    static Material Red => Shop("Red", 0.72f, 0.10f, 0.08f, 0.6f);
    static Material Yellow => Shop("Yellow", 0.93f, 0.70f, 0.10f, 0.45f);
    static Material Rubber => Shop("Rubber", 0.07f, 0.07f, 0.075f, 0.15f);
    static Material Plank => Shop("Plank", 0.58f, 0.41f, 0.24f, 0.2f);

    static Transform Tube(Transform to, string name, Vector3 at, float wide, float length, Vector3 along, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(to, false); g.transform.localPosition = at; g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, along);
        g.transform.localScale = new Vector3(wide, length / 2f, wide); g.GetComponent<Renderer>().sharedMaterial = m;
        return g.transform;
    }
    static void Sheet(Transform to, string name, Vector3 at, Quaternion turn, Vector2 size, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Quad); g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(to, false); g.transform.localPosition = at; g.transform.localRotation = turn; g.transform.localScale = new Vector3(size.x, size.y, 1f);
        var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    static void Block(Transform to, Vector3 at, Vector3 size)
    {
        var b = Point(to, "Block", at, 0f).gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
        b.shape = UnityEngine.AI.NavMeshObstacleShape.Box; b.size = size; b.carving = true; b.carveOnlyStationary = true;
    }

    // ── the door ─────────────────────────────────────────────────────────────────────────────────────────

    static void Lintel(Transform root)
    {
        var wall = AssetDatabase.LoadAssetAtPath<GameObject>(Walls + "Wall.prefab").GetComponentInChildren<Renderer>().sharedMaterial;
        Box(root, "Over", new Vector3(0, (ShopOpening + Half) / 2, 0), new Vector3(Cell, Half - ShopOpening, Face), wall);
        root.Find("Over").GetComponent<MeshFilter>().sharedMesh = PlainWallCube();
    }

    static void ShopDoorMiddle(Transform root)
    {
        Lintel(root);
        float wide = 3 * Cell - 0.36f;
        var roll = Point(root, "Roll", new Vector3(0, ShopOpening, 0), 0f);
        Box(roll, "Shutter", new Vector3(0, -ShopOpening / 2, 0), new Vector3(wide, ShopOpening, 0.05f), AssetDatabase.LoadAssetAtPath<Material>(ShopDir + "Shutter.mat"));
        var door = root.gameObject.AddComponent<ShopDoor>();
        door.roll = roll;
        var from = AssetDatabase.LoadAssetAtPath<GameObject>(Walls + "Rollup-Door.prefab").GetComponentInChildren<RollupDoorController>(true);
        var s = new SerializedObject(from);
        door.openClip = s.FindProperty("openClip").objectReferenceValue as AudioClip; door.closeClip = s.FindProperty("closeClip").objectReferenceValue as AudioClip;
    }

    // Its outer end is +X; the piece on the other side is this one turned round.
    static void ShopDoorSide(Transform root)
    {
        Lintel(root);
        const float post = 0.18f; float x = (Cell - post) / 2;
        var wall = AssetDatabase.LoadAssetAtPath<GameObject>(Walls + "Wall.prefab").GetComponentInChildren<Renderer>().sharedMaterial;
        Box(root, "Jamb", new Vector3(x, Half / 2, 0), new Vector3(post, Half, Face), wall);
        root.Find("Jamb").GetComponent<MeshFilter>().sharedMesh = PlainWallCube();
        foreach (float z in new[] { -1f, 1f })   // striped posts so nobody drives into it
            for (int i = 0; i < 6; i++) Box(root, "Guard" + z + i, new Vector3(x - 0.02f, 0.11f + i * 0.2f, z * (Face / 2 + 0.04f)), new Vector3(0.12f, 0.2f, 0.08f), i % 2 == 0 ? Yellow : Dark);
        Block(root, new Vector3(x, 1f, 0), new Vector3(post, 2f, Face));
    }

    // ── what stands in it ────────────────────────────────────────────────────────────────────────────────
    // Machines come into the bay over its +Z side. Everything against a wall faces +Z with its back at z = Back.

    static void ShopBay(Transform r)
    {
        Sheet(r, "Paint", new Vector3(0, 0.022f, 0), Quaternion.Euler(90f, 0f, 0f), new Vector2(3 * Cell - 0.12f, 3 * Cell - 0.12f), AssetDatabase.LoadAssetAtPath<Material>(ShopDir + "Bay.mat"));
        const float side = 1.86f, top = 4.14f;   // over a reach truck's mast
        foreach (float x in new[] { -side, side })
        {
            Box(r, "Leg" + x, new Vector3(x, top / 2, -side), new Vector3(0.13f, top, 0.13f), Yellow);
            Box(r, "Foot" + x, new Vector3(x, 0.03f, -side), new Vector3(0.24f, 0.06f, 0.24f), Dark);
            Box(r, "Rail" + x, new Vector3(x, top, -0.35f), new Vector3(0.09f, 0.1f, 3.1f), Yellow);
            Block(r, new Vector3(x, 1f, -side), new Vector3(0.16f, 2f, 0.16f));
        }
        Box(r, "Back", new Vector3(0, top, -side), new Vector3(2 * side, 0.1f, 0.13f), Yellow);
        Box(r, "Trolley", new Vector3(0, top, -1.45f), new Vector3(2 * side, 0.09f, 0.1f), Steel);
        Box(r, "Hoist", new Vector3(0, top - 0.24f, -1.45f), new Vector3(0.34f, 0.36f, 0.26f), Red);
        for (int i = 0; i < 7; i++) Box(r, "Chain" + i, new Vector3(0, top - 0.48f - i * 0.11f, -1.45f), i % 2 == 0 ? new Vector3(0.05f, 0.1f, 0.02f) : new Vector3(0.02f, 0.1f, 0.05f), Steel);
        Box(r, "Hook", new Vector3(0, top - 1.28f, -1.45f), new Vector3(0.12f, 0.08f, 0.05f), Dark); Box(r, "HookTip", new Vector3(0.05f, top - 1.21f, -1.45f), new Vector3(0.03f, 0.1f, 0.05f), Dark);
    }

    static void Workbench(Transform r)
    {
        float z = Back + 0.38f; const float w = 3.5f;
        Box(r, "Top", new Vector3(0, 0.92f, z), new Vector3(w, 0.09f, 0.74f), Plank); Box(r, "Lower", new Vector3(0, 0.25f, z), new Vector3(w - 0.2f, 0.05f, 0.6f), Plank);
        foreach (float x in new[] { -1.65f, 0f, 1.65f }) foreach (float d in new[] { -0.3f, 0.3f }) Box(r, "Leg" + x + d, new Vector3(x, 0.44f, z + d), new Vector3(0.09f, 0.88f, 0.09f), Steel);
        Box(r, "Pegboard", new Vector3(0, 1.58f, Back + 0.03f), new Vector3(w, 1.05f, 0.04f), Shop("Peg", 0.46f, 0.50f, 0.54f));
        var grips = new[] { Red, Yellow, Shop("Blue", 0.10f, 0.32f, 0.62f), Dark };
        for (int i = 0; i < 9; i++)   // hammers, wrenches and drivers on their hooks
        {
            float x = -1.5f + i * 0.375f, h = 0.26f + i * 7 % 4 * 0.06f;
            Box(r, "Handle" + i, new Vector3(x, 1.72f - h / 2, Back + 0.07f), new Vector3(0.045f, h, 0.035f), grips[i % 4]);
            Box(r, "Head" + i, new Vector3(x, 1.75f, Back + 0.07f), i % 3 == 0 ? new Vector3(0.18f, 0.07f, 0.06f) : new Vector3(0.09f, 0.09f, 0.03f), Steel);
        }
        Box(r, "ViseBase", new Vector3(1.25f, 1.01f, z + 0.18f), new Vector3(0.2f, 0.09f, 0.24f), Shop("Blue", 0.10f, 0.32f, 0.62f));
        foreach (float d in new[] { -0.05f, 0.11f }) Box(r, "Jaw" + d, new Vector3(1.25f, 1.12f, z + 0.18f + d), new Vector3(0.24f, 0.14f, 0.06f), Steel);
        Tube(r, "Screw", new Vector3(1.25f, 1.06f, z + 0.38f), 0.04f, 0.2f, Vector3.forward, Steel); Tube(r, "Bar", new Vector3(1.25f, 1.06f, z + 0.47f), 0.025f, 0.24f, Vector3.right, Steel);
        Box(r, "Toolbox", new Vector3(-1.2f, 1.08f, z), new Vector3(0.5f, 0.22f, 0.26f), Red); Box(r, "Grip", new Vector3(-1.2f, 1.23f, z), new Vector3(0.28f, 0.03f, 0.04f), Dark);
        Box(r, "Motor", new Vector3(0.15f, 1.07f, z), new Vector3(0.36f, 0.2f, 0.3f), Steel); Tube(r, "Shaft", new Vector3(0.4f, 1.07f, z), 0.06f, 0.2f, Vector3.right, Dark);
        Box(r, "Rag", new Vector3(-0.5f, 0.975f, z + 0.15f), new Vector3(0.28f, 0.02f, 0.2f), Shop("Rag", 0.62f, 0.22f, 0.16f, 0f));
        for (int i = 0; i < 3; i++) Box(r, "Crate" + i, new Vector3(-1.1f + i * 1.05f, 0.40f, z), new Vector3(0.6f, 0.24f, 0.42f), grips[i]);
        Block(r, new Vector3(0, 0.6f, z), new Vector3(w, 1.2f, 0.76f));
    }

    static void ToolChest(Transform r)
    {
        float z = Back + 0.32f;
        Box(r, "Body", new Vector3(0, 0.66f, z), new Vector3(0.86f, 1.06f, 0.54f), Red); Box(r, "Lid", new Vector3(0, 1.21f, z), new Vector3(0.9f, 0.05f, 0.58f), Dark);
        float y = 0.2f;
        foreach (float h in new[] { 0.26f, 0.2f, 0.16f, 0.13f, 0.11f, 0.1f })
        {
            Box(r, "Drawer" + y, new Vector3(0, y + h / 2, z + 0.275f), new Vector3(0.8f, h - 0.02f, 0.02f), Shop("RedDark", 0.60f, 0.07f, 0.06f, 0.6f));
            Box(r, "Pull" + y, new Vector3(0, y + h - 0.045f, z + 0.295f), new Vector3(0.62f, 0.02f, 0.03f), Steel); y += h;
        }
        foreach (float x in new[] { -0.36f, 0.36f }) foreach (float d in new[] { -0.2f, 0.2f }) Tube(r, "Wheel" + x + d, new Vector3(x, 0.07f, z + d), 0.13f, 0.05f, Vector3.right, Rubber);
        Tube(r, "Side", new Vector3(0.48f, 0.98f, z), 0.03f, 0.42f, Vector3.forward, Steel);
        Box(r, "Wrench", new Vector3(-0.12f, 1.245f, z + 0.05f), new Vector3(0.34f, 0.02f, 0.05f), Steel); Box(r, "Can", new Vector3(0.28f, 1.32f, z - 0.05f), new Vector3(0.09f, 0.18f, 0.09f), Yellow);
        Block(r, new Vector3(0, 0.6f, z), new Vector3(0.95f, 1.2f, 0.6f));
        ChenCalendar(r, 1.50f, "June", "August");
    }

    static void PartsShelf(Transform r)
    {
        float z = Back + 0.27f; var colours = new[] { Plank, Shop("Blue", 0.10f, 0.32f, 0.62f), Yellow, Red, Steel, Dark };
        foreach (float x in new[] { -0.56f, 0.56f }) foreach (float d in new[] { -0.2f, 0.2f }) Box(r, "Post" + x + d, new Vector3(x, 1.02f, z + d), new Vector3(0.05f, 2.04f, 0.05f), Dark);
        for (int s = 0; s < 4; s++)
        {
            float y = 0.15f + s * 0.58f; Box(r, "Board" + s, new Vector3(0, y, z), new Vector3(1.16f, 0.04f, 0.46f), Steel);
            for (int i = 0; i < 3; i++)
            {
                float h = 0.2f + (s * 5 + i * 3) % 4 * 0.055f;
                Box(r, "Part" + s + i, new Vector3(-0.36f + i * 0.36f, y + 0.02f + h / 2, z + 0.02f), new Vector3(0.28f, h, 0.32f), colours[(s * 2 + i) % colours.Length]);
                Box(r, "Tag" + s + i, new Vector3(-0.36f + i * 0.36f, y + 0.02f + h / 2, z + 0.185f), new Vector3(0.13f, 0.08f, 0.01f), Shop("Tag", 0.94f, 0.92f, 0.84f, 0f));
            }
        }
        Block(r, new Vector3(0, 1f, z), new Vector3(1.2f, 2f, 0.5f));
    }

    static void Welder(Transform r)
    {
        float z = Back + 0.36f; var blue = Shop("Blue", 0.10f, 0.32f, 0.62f);
        Box(r, "Tray", new Vector3(0, 0.14f, z), new Vector3(1.0f, 0.05f, 0.6f), Dark);
        foreach (float x in new[] { -0.42f, 0.42f }) foreach (float d in new[] { -0.25f, 0.25f }) Tube(r, "Wheel" + x + d, new Vector3(x, 0.08f, z + d), 0.16f, 0.06f, Vector3.right, Rubber);
        Box(r, "Machine", new Vector3(-0.22f, 0.50f, z), new Vector3(0.48f, 0.66f, 0.5f), blue); Box(r, "Face", new Vector3(-0.22f, 0.66f, z + 0.255f), new Vector3(0.4f, 0.24f, 0.02f), Dark);
        for (int i = 0; i < 3; i++) Tube(r, "Dial" + i, new Vector3(-0.35f + i * 0.13f, 0.66f, z + 0.275f), 0.07f, 0.03f, Vector3.forward, i == 1 ? Red : Steel);
        foreach (var (x, m, h) in new[] { (0.16f, Shop("Green", 0.12f, 0.42f, 0.22f, 0.5f), 1.25f), (0.38f, Red, 1.1f) })
        { Tube(r, "Bottle" + x, new Vector3(x, 0.17f + h / 2, z - 0.05f), 0.2f, h, Vector3.up, m); Tube(r, "Valve" + x, new Vector3(x, 0.24f + h, z - 0.05f), 0.07f, 0.14f, Vector3.up, Steel); }
        Box(r, "Mask", new Vector3(-0.22f, 0.98f, z + 0.02f), new Vector3(0.24f, 0.3f, 0.18f), Dark); Box(r, "Glass", new Vector3(-0.22f, 1.02f, z + 0.115f), new Vector3(0.15f, 0.07f, 0.01f), Shop("Glass", 0.10f, 0.35f, 0.22f, 0.9f));
        for (int i = 0; i < 4; i++) Tube(r, "Hose" + i, new Vector3(0.05f, 0.35f + i * 0.04f, z + 0.27f), 0.26f - i * 0.02f, 0.03f, Vector3.forward, Rubber);
        Block(r, new Vector3(0, 0.6f, z), new Vector3(1.05f, 1.2f, 0.66f));
        ChenCalendar(r, 1.72f, "October");
    }

    static void GreaseDrum(Transform r)
    {
        float z = Back + 0.42f;
        var drum = ((GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonGeneric/Prefabs/Props/SM_Gen_Prop_Barrel_Metal_01.prefab"), r)).transform;
        drum.name = "Drum"; var b = Bounds(drum); drum.localScale *= 0.92f / b.size.y; Centre(drum, r.TransformPoint(new Vector3(0, 0.05f, z)));
        Box(r, "Pan", new Vector3(0, 0.025f, z), new Vector3(0.78f, 0.05f, 0.78f), Dark);
        Tube(r, "Pump", new Vector3(0, 1.14f, z), 0.09f, 0.4f, Vector3.up, Steel); Box(r, "Lever", new Vector3(0.16f, 1.33f, z), new Vector3(0.42f, 0.03f, 0.04f), Red);
        Tube(r, "Hose", new Vector3(-0.2f, 1.1f, z + 0.12f), 0.035f, 0.42f, new Vector3(1f, 0.4f, -0.3f), Rubber);
        Block(r, new Vector3(0, 0.6f, z), new Vector3(0.72f, 1.2f, 0.72f));
    }

    static void TireRack(Transform r)
    {
        float z = Back + 0.32f;
        foreach (float x in new[] { -0.58f, 0.58f }) foreach (float d in new[] { -0.22f, 0.22f }) Box(r, "Post" + x + d, new Vector3(x, 0.8f, z + d), new Vector3(0.05f, 1.6f, 0.05f), Yellow);
        for (int s = 0; s < 3; s++)
        {
            float y = 0.12f + s * 0.52f;
            foreach (float d in new[] { -0.14f, 0.14f }) Tube(r, "Bar" + s + d, new Vector3(0, y, z + d), 0.04f, 1.16f, Vector3.right, Steel);
            for (int i = 0; i < 4 - s % 2; i++)
            {
                float x = -0.42f + i * 0.26f, wide = 0.42f;
                Tube(r, "Tire" + s + i, new Vector3(x, y + 0.2f, z), wide, 0.17f, Vector3.right, Rubber); Tube(r, "Rim" + s + i, new Vector3(x, y + 0.2f, z), wide * 0.55f, 0.18f, Vector3.right, s == 1 ? Yellow : Steel);
            }
        }
        Block(r, new Vector3(0, 0.8f, z), new Vector3(1.22f, 1.6f, 0.5f));
        ChenCalendar(r, 1.72f, "December");
    }

    /// <summary>Colonel Chen's EASY GRIP Tools, on the wall over what stands there. Several months = the pieces of one shop share them out.</summary>
    static void ChenCalendar(Transform r, float bottom, params string[] months)
    {
        const float wide = 0.80f, high = wide * 1000f / 768f;
        float y = bottom + high / 2;
        Box(r, "CalendarBack", new Vector3(0, y, Back + 0.008f), new Vector3(wide + 0.03f, high + 0.03f, 0.012f), Dark);
        Tube(r, "CalendarNail", new Vector3(0, y + high / 2 + 0.03f, Back + 0.02f), 0.03f, 0.03f, Vector3.forward, Steel);
        var pages = System.Array.ConvertAll(months, m => AssetDatabase.LoadAssetAtPath<Material>(ShopDir + "Chen" + m + ".mat"));
        Sheet(r, "CalendarPage", new Vector3(0, y, Back + 0.018f), Quaternion.Euler(0f, 180f, 0f), new Vector2(wide, high), pages[0]);
        var c = r.gameObject.AddComponent<ToolCalendar>(); c.page = r.Find("CalendarPage").GetComponent<Renderer>(); c.months = pages;
    }

    static void Calendar(Transform r)
    {
        Box(r, "Board", new Vector3(0, 1.62f, Back + 0.012f), new Vector3(0.66f, 0.87f, 0.02f), Dark);
        Sheet(r, "Page", new Vector3(0, 1.62f, Back + 0.026f), Quaternion.Euler(0f, 180f, 0f), new Vector2(0.62f, 0.83f), AssetDatabase.LoadAssetAtPath<Material>(ShopDir + "Calendar.mat"));
        var g = new GameObject("Next", typeof(TMPro.TextMeshPro)); g.transform.SetParent(r, false);
        g.transform.localPosition = new Vector3(0, 1.275f, Back + 0.03f); g.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var t = g.GetComponent<TMPro.TextMeshPro>();
        t.font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Fonts/Plugins_Fonts/Grandstander/Grandstander-VariableFont_wght SDF.asset");
        t.rectTransform.sizeDelta = new Vector2(0.58f, 0.13f); t.alignment = TMPro.TextAlignmentOptions.Center; t.enableAutoSizing = true; t.fontSizeMin = 0.2f; t.fontSizeMax = 0.8f;
        t.color = new Color(0.62f, 0.10f, 0.09f); t.text = "NEXT PM";
    }
}
#endif
