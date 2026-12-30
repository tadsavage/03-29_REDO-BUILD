using System.Collections.Generic;
#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Tools > Rooms > Build Bathroom Pieces (2026-12-24): walls 986-988, doors 989-991, toilets 992-994, sinks 995-997, the attendant's stand
/// 998 and the three build items 999-1001, out of the Synty shop props. Pictures and sounds first: python Art/Tools/bathroom_art.py. Re-runnable.</summary>
public static partial class RoomPieceBuilder
{
    const string Props = "Assets/Synty/PolygonShops/Prefabs/Props/SM_Prop_", BathDir = "Assets/_Project/Resources/Bathrooms/";
    static readonly string[] Tiers = { "Dingy", "Modern", "Executive" };

    [MenuItem("Tools/Rooms/Build Bathroom Pieces")]
    public static void BuildBathrooms()
    {
        Directory.CreateDirectory(OutDir);
        foreach (var t in Tiers) { Tex("Wall" + t, t == "Modern" ? 0.75f : t == "Executive" ? 0.7f : 0.15f); Tex("Floor" + t, t == "Executive" ? 0.7f : t == "Modern" ? 0.5f : 0.1f); }
        See(Tex("Graffiti", 0f)); See(Tex("Footprint", 0.4f)).enableInstancing = true; Tex("Sewage", 0.85f);

        Piece(RoomRules.BathWallId, "Bath Solid Wall", "BathWall", "Wall", "Wall", _ => { }, 0, true);
        Piece(RoomRules.BathCornerId, "Bath Solid Corner", "BathCorner", "Corner", "Corner", _ => { }, 0, true);
        Piece(RoomRules.BathTeeId, "Bath Solid T", "BathT", "T-Wall", "T-Wall", _ => { }, 0, true);
        int[] upkeep = { 1, 4, 30 };
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            Piece(RoomRules.BathDoorId + i, Tiers[i] + " Bathroom Door", Tiers[i] + "BathroomDoor", "Wall", "Wall", r => BathDoor(r, k), upkeep[i]);
            Furnish(RoomRules.StallId + i, Tiers[i] + " Toilet", "Bath" + Tiers[i] + "Stall", 0, true, false, r => Stall(r, k), fit: true);
            Furnish(RoomRules.SinkId + i, Tiers[i] + " Sink", "Bath" + Tiers[i] + "Sink", 0, true, false, r => Sink(r, k), fit: true);
        }
        Furnish(RoomRules.StandId, "Attendant's Stand", "BathStand", 0, true, false, AttendantStand, fit: true);
        BathTools();
        for (int i = 0; i < 3; i++) BathItem(i);
        PlumberVan();
        AssetDatabase.SaveAssets();
        Debug.LogWarning("[RoomPieceBuilder] Built the bathroom pieces.");
    }

    // ── materials ────────────────────────────────────────────────────────────────────────────────────────

    static Material Tex(string name, float smooth)
    {
        string png = BathDir + name + ".png", path = BathDir + name + ".mat";
        if (AssetImporter.GetAtPath(png) is TextureImporter ti && (ti.maxTextureSize != 1024 || ti.anisoLevel != 4 || !ti.alphaIsTransparency))
        { ti.maxTextureSize = 1024; ti.anisoLevel = 4; ti.alphaIsTransparency = true; ti.SaveAndReimport(); }
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png)); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material See(Material m)
    {
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return m;
    }

    static Material Shiny(string name, Color c, float smooth, float metal = 0f)
    {
        var m = Mat("Bath" + name, c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        return m;
    }
    /// <summary>The props' own colours with a tint over them: yellowed and gray, white, or a warm white.</summary>
    static Material Fixture(int tier)
    {
        var m = Shiny("Fixture" + Tiers[tier], tier == 0 ? new Color(0.66f, 0.62f, 0.44f) : tier == 1 ? new Color(1.15f, 1.17f, 1.2f) : new Color(1.2f, 1.16f, 1.05f), tier == 0 ? 0.2f : 0.75f);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Synty/PolygonShops/Textures/PolygonShops_Texture_01_A.png"));
        return m;
    }
    static Material Panel(int tier) => tier == 0 ? Shiny("PanelDingy", new Color(0.36f, 0.42f, 0.33f), 0.15f)
        : tier == 1 ? Shiny("PanelModern", new Color(0.55f, 0.78f, 0.82f), 0.7f) : Shiny("PanelExecutive", new Color(0.50f, 0.25f, 0.13f), 0.45f);
    static Material Brass => Shiny("Brass", new Color(0.83f, 0.62f, 0.25f), 0.75f, 0.6f);
    static Material Water => Shiny("Water", new Color(0.62f, 0.85f, 0.95f), 0.95f);

    static Transform Prop(string name, Transform to, Vector3 at, Material m, float yaw = 0f)
    {
        var t = ((GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Props + name + ".prefab"), to)).transform;
        t.name = name; t.localPosition = at; t.localRotation = Quaternion.Euler(0f, yaw, 0f);
        foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(_ => m).ToArray();
        return t;
    }
    static Transform Point(Transform to, string name, Vector3 at, float yaw)
    {
        var t = new GameObject(name).transform;
        t.SetParent(to, false); t.localPosition = at; t.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return t;
    }
    static GameObject Part(Transform to, string name, Vector3 at, Vector3 size, Material m) { Box(to, name, at, size, m); return to.Find(name).gameObject; }

    // ── pieces ───────────────────────────────────────────────────────────────────────────────────────────
    // BathWall's lower wainscot ledge protrudes to z=-1.006m (0.16m past the upper wall face Back=-1.165m).
    // Floor-standing and low parts sit at BathBack so they never clip the ledge; high wall-mounted parts (mirror, soap, button, shelves) stay at Back.
    const float BathBack = -1.005f;

    static void Stall(Transform r, int tier)
    {
        var fix = Fixture(tier); var panel = Panel(tier);
        var cabin = Prop("Toilet_Stall_01", r, new Vector3(-0.625f, 0f, BathBack), panel);
        var stall = r.gameObject.AddComponent<BathroomStall>();
        stall.hinge = cabin.GetComponentsInChildren<Transform>().First(t => t.name.Contains("Door"));
        stall.openAngle = -82f;   // outward
        if (tier == 0) { stall.openAngle = -60f; }
        var bowl = Prop("Toilet_Seat_01", r, new Vector3(0f, 0f, BathBack), fix);
        Prop("Toilet_Paper_01", r, new Vector3(0.6f, 0.85f, BathBack + 0.55f), fix, -90f);
        Prop("Toilet_Button_01", r, new Vector3(0f, 1.15f, Back + 0.04f), tier == 2 ? Brass : fix);
        // both sides are solid, the way in is free
        foreach (float x in new[] { -0.6f, 0.6f })
        {
            var side = Point(r, "Side", new Vector3(x, 1f, BathBack + 0.75f), 0f).gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            side.shape = UnityEngine.AI.NavMeshObstacleShape.Box; side.size = new Vector3(0.04f, 2f, 1.4f); side.carving = true; side.carveOnlyStationary = true;
        }
        stall.seat = Point(r, "Seat", new Vector3(0f, 0.02f, BathBack + 0.42f), 0f).gameObject.AddComponent<Seat>();
        stall.seat.SetBaked(new Vector3(0f, 0.49f, 0f), Vector3.forward);
        stall.stand = Point(r, "Stand", new Vector3(0f, 0f, BathBack + 1.08f), 180f);
        stall.overflow = Part(r, "Overflow", new Vector3(0f, 0.475f, BathBack + 0.42f), new Vector3(0.34f, 0.05f, 0.4f), AssetDatabase.LoadAssetAtPath<Material>(BathDir + "Sewage.mat"));
        stall.sign = Part(r, "OutOfOrder", new Vector3(-0.05f, 2.02f, BathBack + 1.56f), new Vector3(0.62f, 0.26f, 0.015f), Shiny("Sign", new Color(0.95f, 0.75f, 0.1f), 0.2f));
        if (tier == 0)
        {
            Part(r, "Rust", new Vector3(0.1f, 0.07f, BathBack + 0.3f), new Vector3(0.3f, 0.02f, 0.2f), Shiny("Rust", new Color(0.36f, 0.20f, 0.09f), 0.1f));
            var paper = Shiny("Litter", new Color(0.80f, 0.77f, 0.66f), 0f);
            Part(r, "Litter1", new Vector3(0.35f, 0.02f, BathBack + 0.95f), new Vector3(0.12f, 0.03f, 0.1f), paper); Part(r, "Litter2", new Vector3(-0.38f, 0.015f, BathBack + 0.7f), new Vector3(0.16f, 0.02f, 0.11f), paper);
        }
        if (tier == 2)   // the bidet: a wand, its panel and a towel
        {
            Part(r, "Wand", new Vector3(0.2f, 0.53f, BathBack + 0.24f), new Vector3(0.05f, 0.05f, 0.3f), Brass);
            Part(r, "Controls", new Vector3(0.31f, 0.52f, BathBack + 0.42f), new Vector3(0.1f, 0.07f, 0.34f), Shiny("Black", new Color(0.05f, 0.05f, 0.06f), 0.8f));
            for (int i = 0; i < 3; i++) Part(r, "Knob" + i, new Vector3(0.31f, 0.565f, BathBack + 0.32f + i * 0.1f), new Vector3(0.05f, 0.03f, 0.05f), i == 1 ? Water : Brass);
            Part(r, "Towel", new Vector3(-0.55f, 1.1f, BathBack + 0.5f), new Vector3(0.05f, 0.45f, 0.3f), Shiny("Towel", new Color(0.93f, 0.90f, 0.82f), 0f));
        }
    }

    static void Sink(Transform r, int tier)
    {
        var fix = Fixture(tier);
        Prop("Toilet_Sink_Single_01", r, new Vector3(0f, 0.82f, BathBack), fix);
        Prop("Soap_Dispenser_01", r, new Vector3(0.48f, 1.15f, Back), fix);
        var glass = tier == 0 ? Shiny("MirrorDingy", new Color(0.42f, 0.45f, 0.40f), 0.45f) : Shiny("Mirror", new Color(0.72f, 0.82f, 0.88f), 0.95f, 0.5f);
        Part(r, "Mirror", new Vector3(0f, 1.68f, Back + 0.02f), new Vector3(0.7f, 0.8f, 0.02f), glass);
        var rim = tier == 0 ? Panel(0) : tier == 1 ? Shiny("Chrome", new Color(0.75f, 0.78f, 0.8f), 0.85f, 0.6f) : Brass;
        foreach (var (at, size, n) in new[] { (new Vector3(0f, 2.1f, 0.02f), new Vector3(0.78f, 0.05f, 0.04f), "Top"), (new Vector3(0f, 1.26f, 0.02f), new Vector3(0.78f, 0.05f, 0.04f), "Bottom"),
                     (new Vector3(-0.37f, 1.68f, 0.02f), new Vector3(0.05f, 0.84f, 0.04f), "Left"), (new Vector3(0.37f, 1.68f, 0.02f), new Vector3(0.05f, 0.84f, 0.04f), "Right") })
            Part(r, "Rim" + n, at + Vector3.forward * Back, size, rim);
        var sink = r.gameObject.AddComponent<BathroomSink>();
        sink.stand = Point(r, "Stand", new Vector3(0f, 0f, BathBack + 0.80f), 180f);   // hands reach the tap from here
        sink.tap = Point(r, "Tap", new Vector3(0f, 1.02f, BathBack + 0.33f), 0f);
        sink.water = Part(r, "Running", new Vector3(0f, 0.98f, BathBack + 0.27f), new Vector3(0.035f, 0.26f, 0.035f), Water);
        var block = Point(r, "Block", new Vector3(0f, 0.6f, BathBack + 0.26f), 0f).gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
        block.shape = UnityEngine.AI.NavMeshObstacleShape.Box; block.size = new Vector3(0.7f, 1.1f, 0.5f); block.carving = true; block.carveOnlyStationary = true;
    }

    const string Controllers = "Assets/polyperfect/Low Poly Animated People/- Animator Controllers/Scenes/";
    static RuntimeAnimatorController Upright => AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Controllers + "Controller Overide 2.overrideController");   // 3 squats when it stands still

    static void AttendantStand(Transform r)
    {
        var wood = Panel(2); var red = Shiny("Leather", new Color(0.45f, 0.06f, 0.07f), 0.55f);
        Part(r, "Step", new Vector3(-0.28f, 0.08f, BathBack + 0.5f), new Vector3(0.72f, 0.16f, 1f), wood);
        Part(r, "Base", new Vector3(-0.28f, 0.36f, BathBack + 0.3f), new Vector3(0.62f, 0.42f, 0.56f), wood);
        Part(r, "Cushion", new Vector3(-0.28f, 0.60f, BathBack + 0.32f), new Vector3(0.52f, 0.07f, 0.52f), red);
        Part(r, "Back", new Vector3(-0.28f, 1.02f, BathBack + 0.06f), new Vector3(0.56f, 0.82f, 0.1f), red);
        foreach (float x in new[] { -0.57f, 0.01f }) Part(r, "Arm" + x, new Vector3(x, 0.80f, BathBack + 0.3f), new Vector3(0.07f, 0.06f, 0.5f), Brass);
        Part(r, "Shelf", new Vector3(0.36f, 1.35f, Back + 0.1f), new Vector3(0.52f, 0.03f, 0.2f), wood); Part(r, "Shelf2", new Vector3(0.36f, 1.68f, Back + 0.1f), new Vector3(0.52f, 0.03f, 0.2f), wood);
        var cans = new[] { new Color(0.2f, 0.65f, 0.35f), new Color(0.6f, 0.4f, 0.8f), new Color(0.2f, 0.55f, 0.85f), new Color(0.95f, 0.75f, 0.2f), new Color(0.9f, 0.35f, 0.45f) };
        for (int i = 0; i < 10; i++)
        {
            var at = new Vector3(0.16f + i % 5 * 0.1f, 1.46f + i / 5 * 0.33f, Back + 0.1f);
            Part(r, "Can" + i, at, new Vector3(0.06f, 0.19f, 0.06f), Shiny("Can" + i % 5, cans[i % 5], 0.6f)); Part(r, "Cap" + i, at + Vector3.up * 0.115f, new Vector3(0.04f, 0.04f, 0.04f), Brass);
        }
        var s = r.gameObject.AddComponent<BathroomStand>();
        s.chair = Point(r, "Seat", new Vector3(-0.28f, 0f, BathBack + 0.36f), 0f).gameObject.AddComponent<Seat>();
        s.chair.SetBaked(new Vector3(0f, 0.64f, 0f), Vector3.forward);
        s.customer = Point(r, "Customer", new Vector3(-0.28f, 0f, 0.05f + (BathBack - Back)), 0f);
        s.attendant = Point(r, "Attendant", new Vector3(0.36f, 0f, BathBack + 0.5f), 0f);
        s.shine = Point(r, "Shine", new Vector3(-0.28f, 0f, BathBack + 1.62f), 180f);
        s.shoes = Point(r, "Shoes", new Vector3(-0.28f, 0.28f, BathBack + 0.92f), 0f);
        s.person = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/polyperfect/Low Poly Animated People/- Prefabs/man_butler.prefab");
        s.upright = Upright; s.crouched = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Controllers + "Controller Overide 3.overrideController");
        if (s.person == null || s.upright == null || s.crouched == null) Debug.LogError("[RoomPieceBuilder] No attendant.");
        var block = Point(r, "Block", new Vector3(0f, 0.6f, BathBack + 0.4f), 0f).gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
        block.shape = UnityEngine.AI.NavMeshObstacleShape.Box; block.size = new Vector3(1.25f, 1.2f, 0.75f); block.carving = true; block.carveOnlyStationary = true;
    }

    /// <summary>A cube in the building wall's own colour: the wall material is a palette, so an ordinary cube shows every colour of it.</summary>
    static Mesh PlainWallCube()
    {
        const string path = OutDir + "/BathWallCube.asset";
        var wall = AssetDatabase.LoadAssetAtPath<GameObject>(Walls + "Wall.prefab").GetComponentInChildren<MeshFilter>().sharedMesh;
        var v = wall.vertices; var uv = wall.uv; var t = wall.triangles; var best = Vector2.zero; float most = -1f;
        for (int i = 0; i < t.Length; i += 3)
        {
            float area = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).magnitude;
            if (area > most) { most = area; best = (uv[t[i]] + uv[t[i + 1]] + uv[t[i + 2]]) / 3f; }
        }
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool isNew = mesh == null;
        var cube = Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
        cube.name = "BathWallCube"; cube.uv = Enumerable.Repeat(best, cube.vertexCount).ToArray();
        if (isNew) { AssetDatabase.CreateAsset(cube, path); return cube; }
        EditorUtility.CopySerialized(cube, mesh); Object.DestroyImmediate(cube); return mesh;
    }

    // +Z is the inside of the room; a leaf that stands open, and a wall above it.
    static void BathDoor(Transform root, int tier)
    {
        const float post = 0.15f, height = 2.15f;
        float gap = Cell - 2 * post;
        var wall = AssetDatabase.LoadAssetAtPath<GameObject>(Walls + "Wall.prefab").GetComponentInChildren<Renderer>().sharedMaterial;
        var trim = tier == 0 ? Shiny("TrimDingy", new Color(0.30f, 0.29f, 0.25f), 0.1f) : tier == 1 ? Shiny("Chrome", new Color(0.75f, 0.78f, 0.8f), 0.85f, 0.6f) : Brass;
        foreach (var x in new[] { -1f, 1f }) Box(root, "Jamb", new Vector3(x * (Cell - post) / 2, Half / 2, 0), new Vector3(post, Half, Face), wall);
        Box(root, "Over", new Vector3(0, (height + Half) / 2, 0), new Vector3(gap, Half - height, Face), wall);
        var plain = PlainWallCube();
        foreach (var f in root.GetComponentsInChildren<MeshFilter>()) if (f.name is "Jamb" or "Over") f.sharedMesh = plain;
        Box(root, "Header", new Vector3(0, height + 0.03f, 0), new Vector3(gap + 0.16f, 0.08f, Trim), trim);
        // 8 mm over the jamb's inner face: flush with it, the two faces fought and the wall showed through in ragged slivers.
        foreach (var x in new[] { -1f, 1f }) Box(root, "Frame", new Vector3(x * (gap / 2 + 0.032f), height / 2, 0), new Vector3(0.08f, height, Trim), trim);
        var hinge = Point(root, "DoorLeaf", new Vector3(-gap / 2, 0, 0), -80f);
        Box(hinge, "Leaf", new Vector3(gap / 2, height / 2, 0), new Vector3(gap, height - 0.04f, 0.05f), Panel(tier));
        Box(hinge, "Handle", new Vector3(gap - 0.1f, 1.05f, -0.05f), new Vector3(0.03f, 0.25f, 0.04f), trim);
        var sign = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonShops/Prefabs/Signs/SM_Sign_Toilet_01.prefab");
        if (sign == null) return;
        var s = ((GameObject)Object.Instantiate(sign, root)).transform;
        foreach (var c in s.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        var b = Bounds(s); s.localScale *= 0.45f / Mathf.Max(b.size.x, b.size.y);
        if (b.size.x < b.size.z) s.localRotation = Quaternion.Euler(0f, 90f, 0f) * s.localRotation;
        b = Bounds(s); s.position += root.TransformPoint(new Vector3(0f, height + 0.42f, -Face / 2 - 0.01f)) - new Vector3(b.center.x, b.center.y, b.max.z);
    }

    // ── tools and the build items ────────────────────────────────────────────────────────────────────────

    /// <summary>Stands on its business end, handle up: that is how <see cref="ToolHands"/> holds it.</summary>
    static void BathTools()
    {
        var fix = Fixture(1);
        void Save(string name, System.Action<Transform> fill)
        {
            var root = new GameObject(name); fill(root.transform);
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            Centre(root.transform.GetChild(0), Vector3.zero);
            PrefabUtility.SaveAsPrefabAsset(root, BathDir + name + ".prefab"); Object.DestroyImmediate(root);
        }
        Save("Mop", r => Prop("Mop_01", r, Vector3.zero, fix));
        Save("Bucket", r => Prop("Mop_Bucket_01", r, Vector3.zero, fix));
        Save("Plunger", r =>
        {
            Box(r, "Stick", new Vector3(0f, 0.38f, 0f), new Vector3(0.035f, 0.6f, 0.035f), Shiny("Stick", new Color(0.72f, 0.52f, 0.30f), 0.2f));
            foreach (var (y, w) in new[] { (0.02f, 0.17f), (0.06f, 0.13f), (0.10f, 0.08f) })
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder); c.transform.SetParent(r.GetChild(0), true);
                c.transform.position = new Vector3(0f, y, 0f); c.transform.rotation = Quaternion.identity; c.transform.localScale = new Vector3(w / 0.035f, 0.025f / 0.6f, w / 0.035f);
                c.GetComponent<Renderer>().sharedMaterial = Shiny("Rubber", new Color(0.70f, 0.13f, 0.08f), 0.4f);
            }
        });
    }

    static void PlumberVan()
    {
        var man = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/polyperfect/Low Poly Animated People/- Prefabs/man_plumber.prefab"));
        man.GetComponentInChildren<Animator>().runtimeAnimatorController = Upright;
        var vendor = PrefabUtility.SaveAsPrefabAsset(man, BathDir + "PlumberMan.prefab"); Object.DestroyImmediate(man);
        PaintVan("PlumberVan", BathDir, Shiny("VanBody", new Color(0.16f, 0.36f, 0.62f), 0.5f), Shiny("VanStripe", new Color(0.95f, 0.95f, 0.92f), 0.4f), new Color(0.10f, 0.26f, 0.52f), "PLUMB\nCRAZY", vendor);
    }

    /// <summary>The snack van in other colours, with another name on it and somebody else at the wheel.</summary>
    static void PaintVan(string name, string dir, Material body, Material stripe, Color letters, string sign, GameObject vendor)
    {
        var van = PrefabUtility.LoadPrefabContents("Assets/_Project/Resources/Vending/VendingVan.prefab");
        try
        {
            van.name = name;
            foreach (var r in van.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterials = r.sharedMaterials.Select(m => m == null ? m : m.name == "Van_Body" ? body : m.name is "Van_Stripe" or "Van_Teal" or "Van_Red" ? stripe : m).ToArray();
            Resign(van.transform, dir + name + "Body.asset", letters, sign);
            van.GetComponent<VendingVan>().vendor = vendor;
            PrefabUtility.SaveAsPrefabAsset(van, dir + name + ".prefab");
        }
        finally { PrefabUtility.UnloadPrefabContents(van); }
    }

    /// <summary>The snack company's raised letters come off the sides, another name goes on.</summary>
    static void Resign(Transform van, string path, Color letters, string sign)
    {
        var f = van.GetComponentsInChildren<MeshFilter>(true).First(x => x.name == "Body");
        var mesh = Object.Instantiate(f.sharedMesh); mesh.name = Path.GetFileNameWithoutExtension(path);
        var at = mesh.vertices.Select(p => van.InverseTransformPoint(f.transform.TransformPoint(p))).ToArray();
        for (int m = 0; m < mesh.subMeshCount; m++)
        {
            var t = mesh.GetTriangles(m); var keep = new List<int>();
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = at[t[i]], b = at[t[i + 1]], c = at[t[i + 2]];
                bool letter = Mathf.Min(Mathf.Abs(a.x), Mathf.Abs(b.x), Mathf.Abs(c.x)) > 0.88f && Mathf.Max(Mathf.Abs(a.x), Mathf.Abs(b.x), Mathf.Abs(c.x)) < 0.91f
                    && Mathf.Min(a.y, b.y, c.y) > 1.15f && Mathf.Max(a.y, b.y, c.y) < 1.9f && Vector3.Cross(b - a, c - a).magnitude < 0.1f;
                if (!letter) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
            }
            mesh.SetTriangles(keep, m);
        }
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old == null) AssetDatabase.CreateAsset(mesh, path); else { EditorUtility.CopySerialized(mesh, old); mesh = old; }
        f.sharedMesh = mesh;
        foreach (float x in new[] { -1f, 1f })
        {
            var g = new GameObject("Sign", typeof(TMPro.TextMeshPro)); g.transform.SetParent(van, false);
            g.transform.localPosition = new Vector3(x * 0.90f, 1.52f, -0.80f); g.transform.localRotation = Quaternion.LookRotation(Vector3.left * x);
            var text = g.GetComponent<TMPro.TextMeshPro>();
            text.font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Fonts/Plugins_Fonts/Grandstander/Grandstander-VariableFont_wght SDF.asset");
            text.rectTransform.sizeDelta = new Vector2(1.2f, 0.66f); text.alignment = TMPro.TextAlignmentOptions.Center;
            text.fontSize = 3.1f; text.fontStyle = TMPro.FontStyles.Bold; text.lineSpacing = -25f; text.color = letters; text.text = sign;
        }
    }

    static void BathItem(int tier)
    {
        var type = RoomType.DingyBathroom + tier; string file = Tiers[tier] + "Bathroom";
        var so = Data(SoDir + file + ".asset", "Breakroom");
        so.name = file; so.id = RoomRules.ItemOf(type); so.objName = RoomRules.TitleOf(type); so.cost = RoomRules.StartingPrice(type); so.hourlyCost = 0;
        so.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OutDir + "/Bath" + Tiers[tier] + "Stall.prefab");
        so.icon = BathIcon(tier, "Assets/_Project/Prefabs/Rooms/" + file + "Icon.png");
        Register(so);
        AddToOffices(so);
    }

    /// <summary>Onto the build menu's Offices list (needs Main.unity open).</summary>
    static void AddToOffices(ObjDataSO so)
    {
        var menu = Object.FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
        if (menu == null) { Debug.LogError("[RoomPieceBuilder] No BuildMenuUI in the open scene: open Main.unity and run again."); return; }
        var s = new SerializedObject(menu); var cats = s.FindProperty("categories");
        for (int i = 0; i < cats.arraySize; i++)
        {
            var cat = cats.GetArrayElementAtIndex(i);
            if (cat.FindPropertyRelative("displayName").stringValue != "Offices") continue;
            var list = cat.FindPropertyRelative("items");
            for (int k = 0; k < list.arraySize; k++) if (list.GetArrayElementAtIndex(k).objectReferenceValue == so) return;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = so;
            s.ApplyModifiedProperties();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
            return;
        }
        Debug.LogError("[RoomPieceBuilder] No Offices list in the build menu.");
    }

    /// <summary>A little corner of the room: a toilet and a sink on the tier's tiles.</summary>
    static Texture2D BathIcon(int tier, string path) => Shot(path, root =>
    {
            GameObject Get(string n, float x)
            {
                var g = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(OutDir + "/Bath" + Tiers[tier] + n + ".prefab"), root);
                g.transform.localPosition = new Vector3(x, 0f, 0f);
                foreach (var hide in new[] { "Overflow", "OutOfOrder", "Running" }) { var t = g.transform.Find(hide); if (t != null) t.gameObject.SetActive(false); }
                return g;
            }
            Get("Stall", -0.66f).transform.Find("Toilet_Stall_01").gameObject.SetActive(false);   // it would hide the toilet
            Get("Sink", 0.66f);
            Box(root, "Floor", new Vector3(0f, -0.05f, -0.2f), new Vector3(2.8f, 0.1f, 2.1f), AssetDatabase.LoadAssetAtPath<Material>(BathDir + "Floor" + Tiers[tier] + ".mat"));
            Box(root, "Wall", new Vector3(0f, 1.2f, Back - 0.06f), new Vector3(2.8f, 2.5f, 0.1f), AssetDatabase.LoadAssetAtPath<Material>(BathDir + "Wall" + Tiers[tier] + ".mat"));
    });

    /// <summary>A build menu picture of what <paramref name="fill"/> puts together.</summary>
    static Texture2D Shot(string path, System.Action<Transform> fill)
    {
        var pru = new PreviewRenderUtility();
        var root = new GameObject("Icon");
        try
        {
            fill(root.transform);
            pru.AddSingleGO(root);
            var b = Bounds(root.transform); var cam = pru.camera;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.fieldOfView = 30f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 100f;
            cam.transform.position = b.center + new Vector3(0.55f, 0.7f, 1f).normalized * (b.extents.magnitude / Mathf.Sin(15f * Mathf.Deg2Rad) * 0.9f);
            cam.transform.LookAt(b.center);
            pru.lights[0].intensity = 1.3f; pru.lights[0].transform.rotation = Quaternion.Euler(45f, 200f, 0f); pru.lights[1].intensity = 0.7f; pru.ambientColor = Color.gray;
            pru.BeginStaticPreview(new Rect(0, 0, 256, 256)); pru.Render(true);
            var tex = pru.EndStaticPreview();
            var px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++) if (px[i].r + px[i].g + px[i].b < 6) px[i] = new Color32(0, 0, 0, 0);   // the empty background
            var cut = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false); cut.SetPixels32(px);
            File.WriteAllBytes(path, cut.EncodeToPNG()); Object.DestroyImmediate(tex); Object.DestroyImmediate(cut);
        }
        finally { pru.Cleanup(); if (root != null) Object.DestroyImmediate(root); }
        AssetDatabase.ImportAsset(path);
        if (AssetImporter.GetAtPath(path) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.mipmapEnabled = false; ti.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
#endif
