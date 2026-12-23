#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Back Office > Build Buyer Office + Offices Category (Tad, 2026-12-12). Builds everything the Buyer needs to have somewhere to work:
///  - Assets/_Project/Prefabs/BackOffice/BuyerOffice.prefab: a placeable glass office, 5 x 3 cells (6.6 x 4 m), from Synty shop props plus a few
///    primitives: glass walls and a glass door on the front, desk with monitor / keyboard / mouse / tower, her chair, plants, water cooler, rug.
///    Components: PlacedObject, BuildingData, BuildingHighlighter, <see cref="BuyerOffice"/> (markers "BuyerSeat" and "BuyerDoor").
///    Origin = centre of the floor, the door side faces -Z.
///  - an ObjDataSO (id 942, $50,000, category "Offices") and its registry entry.
///  - an "Offices" category on the build bar (button icon Offices.png) holding the Break Room and the Buyer's Office; the Break Room
///    moves out of Flavor. Later offices (maintenance shop, EMT, training, HR, supervisor, manager, boss, bathrooms) join this category.
/// Re-runnable: assets are updated in place. Save the scene (Ctrl+S) afterwards to keep the build-bar button.
/// </summary>
public static class BackOfficeSetup
{
    const string Shops = "Assets/Synty/PolygonShops/Prefabs/Props/";
    const string Envs = "Assets/Synty/PolygonShops/Prefabs/Environments/";
    const string Chair = "Assets/_Project/Prefabs/Flavor/Computer Chair.prefab";
    const string OutDir = "Assets/_Project/Prefabs/BackOffice";
    const string PrefabPath = OutDir + "/BuyerOffice.prefab";
    const string SoPath = "Assets/_Project/ScriptableObjects/PrefabSOs/BuyerOffice.asset";
    const string BreakSoPath = "Assets/_Project/ScriptableObjects/PrefabSOs/Breakroom.asset";
    const string TemplateSoPath = "Assets/_Project/ScriptableObjects/PrefabSOs/Vending_machine_blue.asset";
    const string RegistryPath = "Assets/_Project/ScriptableObjects/Obj Data Registry.asset";
    const string IconPath = "Assets/_Project/ScriptableObjects/Icons/BuyerOffice.png";
    const string CategoryIconPath = "Assets/_Project/Sprites/Icons/Category Icons/Offices.png";
    public const string CategoryId = "Offices";
    const int OfficeId = 942;
    const int Cost = 50000;            // for now; balance later
    const int HourlyCost = 10;         // lights, coffee, the computer
    const int CellsX = 5, CellsZ = 3;
    const float Cell = 1.325f;

    [MenuItem("Tools/Back Office/Build Buyer Office + Offices Category")]
    public static void BuildAll()
    {
        var prefab = Build();
        var so = BuildSO(prefab);
        SeatSetup.AddSeats(SeatSetup.OfficePrefab, buyerOnly: true);   // her office chair: sit-able, Buyer only
        var breakSo = AssetDatabase.LoadAssetAtPath<ObjDataSO>(BreakSoPath);
        if (breakSo != null) { breakSo.category = CategoryId; EditorUtility.SetDirty(breakSo); }
        else Debug.LogWarning("[BackOfficeSetup] No Break Room asset found (run Tools > Breakroom > Build Breakroom); the Offices tab gets the Buyer's Office only.");
        AssetDatabase.SaveAssets();
        AddCategory(so, breakSo);
        Debug.LogWarning("[BackOfficeSetup] Built the Buyer's Office and the Offices category. Save the scene (Ctrl+S) to keep the new build-bar button.");
    }

    public static GameObject Build()
    {
        Directory.CreateDirectory(OutDir);
        var root = new GameObject("BuyerOffice");

        var glass = MakeMaterial("OfficeGlass", new Color(0.65f, 0.85f, 0.95f, 0.22f), true);
        var floorMat = MakeMaterial("OfficeRug", new Color(0.23f, 0.31f, 0.42f, 1f), false);
        var frameMat = MakeMaterial("OfficeFrame", new Color(0.15f, 0.17f, 0.2f, 1f), false);
        var coolerMat = MakeMaterial("OfficeCooler", new Color(0.88f, 0.9f, 0.93f, 1f), false);
        var bottleMat = MakeMaterial("OfficeBottle", new Color(0.35f, 0.65f, 0.95f, 0.55f), true);
        var slabMat = MakeMaterial("OfficeFloor", new Color(0.80f, 0.80f, 0.82f, 1f), false);

        float W = CellsX * Cell, D = CellsZ * Cell;
        const float H = 2.6f, T = 0.06f;

        // Floor slab (so the room reads as one unit on the warehouse floor) and the rug.
        Prim(root, PrimitiveType.Cube, "Floor", new Vector3(0, 0.005f, 0), new Vector3(W, 0.01f, D), slabMat);
        Prim(root, PrimitiveType.Cube, "Rug", new Vector3(0, 0.015f, 0.4f), new Vector3(3.6f, 0.01f, 2.2f), floorMat);
        // Entrance mat just outside the door. It is walkable ground (the nav mesh bakes it), so the Buyer can always reach her door even
        // when the office is set a cell back from the warehouse floor (2026-12-14: she walked round to the back and through the wall).
        Prim(root, PrimitiveType.Cube, "DoorMat", new Vector3(0, 0.02f, -D / 2 - 0.95f), new Vector3(2.6f, 0.01f, 1.9f), floorMat);

        // Glass walls: back, left, right solid glass; front = glass either side of a door gap.
        Prim(root, PrimitiveType.Cube, "GlassBack", new Vector3(0, H / 2, D / 2), new Vector3(W, H, T), glass);
        Prim(root, PrimitiveType.Cube, "GlassLeft", new Vector3(-W / 2, H / 2, 0), new Vector3(T, H, D), glass);
        Prim(root, PrimitiveType.Cube, "GlassRight", new Vector3(W / 2, H / 2, 0), new Vector3(T, H, D), glass);
        const float doorW = 1.0f;
        float sideW = (W - doorW) / 2f;
        Prim(root, PrimitiveType.Cube, "GlassFrontL", new Vector3(-(doorW / 2 + sideW / 2), H / 2, -D / 2), new Vector3(sideW, H, T), glass);
        Prim(root, PrimitiveType.Cube, "GlassFrontR", new Vector3(doorW / 2 + sideW / 2, H / 2, -D / 2), new Vector3(sideW, H, T), glass);
        // Door: a glass leaf (standing open) with a dark frame and handle.
        var door = new GameObject("GlassDoor");
        door.transform.SetParent(root.transform, false);
        door.transform.localPosition = new Vector3(-doorW / 2, 0, -D / 2);
        door.transform.localRotation = Quaternion.Euler(0, -80f, 0);
        Prim(door, PrimitiveType.Cube, "Leaf", new Vector3(doorW / 2, 1.05f, 0), new Vector3(doorW, 2.1f, 0.04f), glass);
        Prim(door, PrimitiveType.Cube, "Handle", new Vector3(doorW - 0.1f, 1.0f, -0.05f), new Vector3(0.03f, 0.25f, 0.03f), frameMat);
        Prim(root, PrimitiveType.Cube, "DoorHeader", new Vector3(0, 2.15f + (H - 2.15f) / 2, -D / 2), new Vector3(doorW, H - 2.15f, T), glass);
        foreach (var x in new[] { -W / 2, W / 2 })
            foreach (var z in new[] { -D / 2, D / 2 })
                Prim(root, PrimitiveType.Cube, "Post", new Vector3(x, H / 2, z), new Vector3(0.09f, H, 0.09f), frameMat);
        Prim(root, PrimitiveType.Cube, "TopRailBack", new Vector3(0, H, D / 2), new Vector3(W, 0.07f, 0.09f), frameMat);
        Prim(root, PrimitiveType.Cube, "TopRailFront", new Vector3(0, H, -D / 2), new Vector3(W, 0.07f, 0.09f), frameMat);

        // Desk against the back glass (she faces it from the front), monitor, keyboard, mouse, tower; her chair tucked in.
        float deskZ = D / 2 - 0.8f;
        Spawn(Shops + "SM_Prop_Shop_Desk_03.prefab", root, "Desk", new Vector3(0, 0, deskZ), 180f);
        float deskTop = 0.78f;
        Spawn(Shops + "SM_Prop_Computer_Monitor_03.prefab", root, "Monitor", new Vector3(0, deskTop, deskZ + 0.15f), 180f);
        Spawn(Shops + "SM_Prop_Computer_Keyboard_01.prefab", root, "Keyboard", new Vector3(0, deskTop, deskZ - 0.2f), 180f);
        Spawn(Shops + "SM_Prop_Computer_Mouse_01.prefab", root, "Mouse", new Vector3(0.35f, deskTop, deskZ - 0.2f), 180f);
        Spawn(Shops + "SM_Prop_Computer_Tower_01.prefab", root, "Tower", new Vector3(0.85f, 0, deskZ + 0.1f), 180f);
        Spawn(Chair, root, "Chair", new Vector3(0.55f, 0, deskZ - 0.65f), 200f);

        // Plants, water cooler, planter.
        Spawn(Envs + "SM_Env_Plant_03.prefab", root, "PlantBackLeft", new Vector3(-W / 2 + 0.45f, 0, D / 2 - 0.45f), 20f);
        Spawn(Envs + "SM_Env_Plant_05.prefab", root, "PlantFrontRight", new Vector3(W / 2 - 0.45f, 0, -D / 2 + 0.45f), 150f);
        Spawn(Shops + "SM_Prop_Planter_Plant_01.prefab", root, "PlantDesk", new Vector3(-0.8f, deskTop, deskZ + 0.1f), 0f);
        BuildCooler(root, new Vector3(-W / 2 + 0.5f, 0, -0.2f), coolerMat, bottleMat);

        var lightGo = new GameObject("OfficeLight");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0, 2.2f, 0.2f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point; light.range = 5.5f; light.intensity = 0.8f; light.color = new Color(1f, 0.96f, 0.88f);

        // Markers the Buyer uses (BuyerOffice): she stands beside her chair facing the desk; the mat is just outside the door.
        var seat = new GameObject("BuyerSeat");
        seat.transform.SetParent(root.transform, false);
        seat.transform.localPosition = new Vector3(-0.35f, 0, deskZ - 0.65f);
        seat.transform.localRotation = Quaternion.Euler(0, 0, 0);
        var mat = new GameObject("BuyerDoor");
        mat.transform.SetParent(root.transform, false);
        mat.transform.localPosition = new Vector3(0, 0, -D / 2 - 0.6f);

        // Placeable like every other building: click / hover trigger over the whole room, PlacedObject + BuildingData + highlighter.
        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, H * 0.5f, 0f);
        trigger.size = new Vector3(W, H, D);
        root.AddComponent<PlacedObject>();
        root.AddComponent<BuildingData>();
        root.AddComponent<BuildingHighlighter>();
        root.AddComponent<BuyerOffice>();

        var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[BackOfficeSetup] Saved " + PrefabPath);
        return saved;
    }

    /// <summary>The empty glass room both offices use (5 x 3 cells, door side -Z), with light and everything that makes it placeable.</summary>
    internal static GameObject GlassRoom(string name, out float W, out float D, Color rug, string rugName)
    {
        var root = new GameObject(name);
        var glass = MakeMaterial("OfficeGlass", new Color(0.65f, 0.85f, 0.95f, 0.22f), true);
        var floorMat = MakeMaterial(rugName, rug, false);
        var frameMat = MakeMaterial("OfficeFrame", new Color(0.15f, 0.17f, 0.2f, 1f), false);
        var slabMat = MakeMaterial("OfficeFloor", new Color(0.80f, 0.80f, 0.82f, 1f), false);

        W = CellsX * Cell; D = CellsZ * Cell;
        const float H = 2.6f, T = 0.06f;

        // Floor slab (so the room reads as one unit on the warehouse floor) and the rug.
        Prim(root, PrimitiveType.Cube, "Floor", new Vector3(0, 0.005f, 0), new Vector3(W, 0.01f, D), slabMat);
        Prim(root, PrimitiveType.Cube, "Rug", new Vector3(0, 0.015f, 0.4f), new Vector3(3.6f, 0.01f, 2.2f), floorMat);
        // Entrance mat just outside the door. It is walkable ground (the nav mesh bakes it), so the Buyer can always reach her door even
        // when the office is set a cell back from the warehouse floor (2026-12-14: she walked round to the back and through the wall).
        Prim(root, PrimitiveType.Cube, "DoorMat", new Vector3(0, 0.02f, -D / 2 - 0.95f), new Vector3(2.6f, 0.01f, 1.9f), floorMat);

        // Glass walls: back, left, right solid glass; front = glass either side of a door gap.
        Prim(root, PrimitiveType.Cube, "GlassBack", new Vector3(0, H / 2, D / 2), new Vector3(W, H, T), glass);
        Prim(root, PrimitiveType.Cube, "GlassLeft", new Vector3(-W / 2, H / 2, 0), new Vector3(T, H, D), glass);
        Prim(root, PrimitiveType.Cube, "GlassRight", new Vector3(W / 2, H / 2, 0), new Vector3(T, H, D), glass);
        const float doorW = 1.0f;
        float sideW = (W - doorW) / 2f;
        Prim(root, PrimitiveType.Cube, "GlassFrontL", new Vector3(-(doorW / 2 + sideW / 2), H / 2, -D / 2), new Vector3(sideW, H, T), glass);
        Prim(root, PrimitiveType.Cube, "GlassFrontR", new Vector3(doorW / 2 + sideW / 2, H / 2, -D / 2), new Vector3(sideW, H, T), glass);
        // Door: a glass leaf (standing open) with a dark frame and handle.
        var door = new GameObject("GlassDoor");
        door.transform.SetParent(root.transform, false);
        door.transform.localPosition = new Vector3(-doorW / 2, 0, -D / 2);
        door.transform.localRotation = Quaternion.Euler(0, -80f, 0);
        Prim(door, PrimitiveType.Cube, "Leaf", new Vector3(doorW / 2, 1.05f, 0), new Vector3(doorW, 2.1f, 0.04f), glass);
        Prim(door, PrimitiveType.Cube, "Handle", new Vector3(doorW - 0.1f, 1.0f, -0.05f), new Vector3(0.03f, 0.25f, 0.03f), frameMat);
        Prim(root, PrimitiveType.Cube, "DoorHeader", new Vector3(0, 2.15f + (H - 2.15f) / 2, -D / 2), new Vector3(doorW, H - 2.15f, T), glass);
        foreach (var x in new[] { -W / 2, W / 2 })
            foreach (var z in new[] { -D / 2, D / 2 })
                Prim(root, PrimitiveType.Cube, "Post", new Vector3(x, H / 2, z), new Vector3(0.09f, H, 0.09f), frameMat);
        Prim(root, PrimitiveType.Cube, "TopRailBack", new Vector3(0, H, D / 2), new Vector3(W, 0.07f, 0.09f), frameMat);
        Prim(root, PrimitiveType.Cube, "TopRailFront", new Vector3(0, H, -D / 2), new Vector3(W, 0.07f, 0.09f), frameMat);


        var lightGo = new GameObject("OfficeLight");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0, 2.2f, 0.2f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point; light.range = 5.5f; light.intensity = 0.8f; light.color = new Color(1f, 0.96f, 0.88f);
        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, H * 0.5f, 0f);
        trigger.size = new Vector3(W, H, D);
        root.AddComponent<PlacedObject>();
        root.AddComponent<BuildingData>();
        root.AddComponent<BuildingHighlighter>();
        return root;
    }

    /// <summary>The build item of another office: a copy of the Buyer's (same size and rules) with its own prefab, name, price and picture.</summary>
    internal static ObjDataSO MakeOfficeSO(string path, string copyOf, string prefabPath, GameObject prefab, int id, string assetName, string title, int cost, int hourly, string icon)
    {
        var so = AssetDatabase.LoadAssetAtPath<ObjDataSO>(path);
        if (so == null)
        {
            so = ScriptableObject.CreateInstance<ObjDataSO>();
            EditorUtility.CopySerialized(AssetDatabase.LoadAssetAtPath<ObjDataSO>(copyOf), so);
            AssetDatabase.CreateAsset(so, path);
        }
        so.name = assetName; so.id = id; so.objName = title; so.cost = cost; so.hourlyCost = hourly; so.prefab = prefab;
        so.icon = RenderIcon(prefab, icon, new Color(0, 0, 0, 0));
        EditorUtility.SetDirty(so);
        var contents = PrefabUtility.LoadPrefabContents(prefabPath);
        SetRef(contents.GetComponent<BuildingData>(), "objDataSO", so);
        SetRef(contents.GetComponent<PlacedObject>(), "data", so);
        PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        PrefabUtility.UnloadPrefabContents(contents);
        var registry = AssetDatabase.LoadAssetAtPath<ObjDataRegistry>(RegistryPath);
        if (registry != null && !registry.buttonSOs.Contains(so)) { registry.buttonSOs.Add(so); EditorUtility.SetDirty(registry); }
        return so;
    }

    static ObjDataSO BuildSO(GameObject prefab)
    {
        var so = AssetDatabase.LoadAssetAtPath<ObjDataSO>(SoPath);
        if (so == null)
        {
            so = ScriptableObject.CreateInstance<ObjDataSO>();
            EditorUtility.CopySerialized(AssetDatabase.LoadAssetAtPath<ObjDataSO>(TemplateSoPath), so);
            AssetDatabase.CreateAsset(so, SoPath);
        }
        so.name = "BuyerOffice";
        so.id = OfficeId;
        so.objName = "Buyer's Office";
        so.cost = Cost;
        so.hourlyCost = HourlyCost;
        so.category = CategoryId;
        so.GL_Line = "Flavor";
        so.prefab = prefab;
        so.icon = RenderIcon(prefab, IconPath, new Color(0, 0, 0, 0));
        so.ignorePlacementRules = false;
        so.isFloor = false;
        so.isStackable = false;
        so.objHeight = 2.6f;
        so.worldYOffset = 0f;
        so.allowedAgents = AgentType.Human | AgentType.Rat;
        so.footprint = new Vector2Int(CellsX, CellsZ);
        var cells = new Vector2Int[CellsX * CellsZ];
        int i = 0;
        for (int x = -(CellsX / 2); x <= CellsX / 2; x++)
            for (int z = -(CellsZ / 2); z <= CellsZ / 2; z++)
                cells[i++] = new Vector2Int(x, z);
        so.customShapeOffsets = cells;
        so.bufferOffsets = new Vector2Int[0];
        EditorUtility.SetDirty(so);

        var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        SetRef(contents.GetComponent<BuildingData>(), "objDataSO", so);
        SetRef(contents.GetComponent<PlacedObject>(), "data", so);
        PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
        PrefabUtility.UnloadPrefabContents(contents);

        var registry = AssetDatabase.LoadAssetAtPath<ObjDataRegistry>(RegistryPath);
        if (registry != null && !registry.buttonSOs.Contains(so)) { registry.buttonSOs.Add(so); EditorUtility.SetDirty(registry); }
        return so;
    }

    static void SetRef(Object target, string field, Object value)
    {
        var s = new SerializedObject(target);
        s.FindProperty(field).objectReferenceValue = value;
        s.ApplyModifiedPropertiesWithoutUndo();
    }

    // ── build-bar category ────────────────────────────────────────────────────────────────────────────────

    static void AddCategory(ObjDataSO office, ObjDataSO breakRoom)
    {
        var menu = Object.FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
        if (menu == null) { Debug.LogError("[BackOfficeSetup] No BuildMenuUI in the open scene - open Main.unity and run again."); return; }
        var s = new SerializedObject(menu);
        var cats = s.FindProperty("categories");

        int found = -1, flavor = -1;
        for (int i = 0; i < cats.arraySize; i++)
        {
            string id = cats.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue;
            if (id == CategoryId) found = i;
            if (id == "Flavor") flavor = i;
        }

        // The Break Room leaves Flavor.
        if (flavor >= 0 && breakRoom != null)
        {
            var fl = cats.GetArrayElementAtIndex(flavor).FindPropertyRelative("items");
            for (int k = fl.arraySize - 1; k >= 0; k--)
                if (fl.GetArrayElementAtIndex(k).objectReferenceValue == breakRoom)
                {
                    fl.GetArrayElementAtIndex(k).objectReferenceValue = null;   // a non-null element is removed outright, a null one is removed by the second call
                    fl.DeleteArrayElementAtIndex(k);
                }
        }

        if (found < 0)
        {
            found = flavor >= 0 ? flavor + 1 : cats.arraySize;
            cats.InsertArrayElementAtIndex(Mathf.Min(found, cats.arraySize));
            if (found >= cats.arraySize) found = cats.arraySize - 1;
        }
        var cat = cats.GetArrayElementAtIndex(found);
        cat.FindPropertyRelative("id").stringValue = CategoryId;
        cat.FindPropertyRelative("displayName").stringValue = CategoryId;
        cat.FindPropertyRelative("icon").objectReferenceValue = MakeCategoryIcon(office.prefab);
        var list = cat.FindPropertyRelative("items");
        var items = new System.Collections.Generic.List<ObjDataSO>();
        if (breakRoom != null) items.Add(breakRoom);
        items.Add(office);
        for (int i = 0; i < list.arraySize; i++)   // the other offices stay on it
            if (list.GetArrayElementAtIndex(i).objectReferenceValue is ObjDataSO other && !items.Contains(other)) items.Add(other);
        list.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        s.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
    }

    /// <summary>The build-bar button picture: the office on a soft grey rounded square, like the other category icons.</summary>
    static Texture2D MakeCategoryIcon(GameObject prefab)
    {
        var grey = new Color(0.62f, 0.65f, 0.68f, 1f);
        var fg = RenderIcon(prefab, "Assets/_Project/ScriptableObjects/Icons/BuyerOffice_tmp.png", grey);   // opaque grey: same as the tile behind it
        const int size = 256;
        var bg = new Texture2D(size, size, TextureFormat.RGBA32, false);
        const float radius = 46f;
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // inside a rounded square with a 12 px margin
                float cx = Mathf.Clamp(x, 12 + radius, size - 12 - radius), cy = Mathf.Clamp(y, 12 + radius, size - 12 - radius);
                bool inside = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) <= radius;
                px[y * size + x] = inside ? grey : Color.clear;
            }
        bg.SetPixels(px);
        // Composite the office (scaled to 80 %) over it.
        var src = MakeReadable(fg);
        int inner = Mathf.RoundToInt(size * 0.80f), off = (size - inner) / 2;
        for (int y = 0; y < inner; y++)
            for (int x = 0; x < inner; x++)
            {
                var c = src.GetPixelBilinear(x / (float)inner, y / (float)inner);
                var b = bg.GetPixel(x + off, y + off);
                bg.SetPixel(x + off, y + off, b.a > 0.5f ? new Color(c.r, c.g, c.b, 1f) : b);
            }
        bg.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Application.dataPath, CategoryIconPath.Substring("Assets/".Length))));
        File.WriteAllBytes(Path.Combine(Application.dataPath, CategoryIconPath.Substring("Assets/".Length)), bg.EncodeToPNG());
        Object.DestroyImmediate(bg);
        Object.DestroyImmediate(src);
        AssetDatabase.DeleteAsset("Assets/_Project/ScriptableObjects/Icons/BuyerOffice_tmp.png");
        AssetDatabase.ImportAsset(CategoryIconPath);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(CategoryIconPath);
    }

    static Texture2D MakeReadable(Texture2D t)
    {
        var rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(t, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var r = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false);
        r.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0);
        r.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        return r;
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // A three-quarter view from above the open corner, on a transparent background.
    static Texture2D RenderIcon(GameObject prefab, string path, Color background)
    {
        const int size = 256;
        var pru = new PreviewRenderUtility();
        try
        {
            var go = pru.InstantiatePrefabInScene(prefab);
            var b = Bounds(go);
            var cam = pru.camera;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
            var dir = new Vector3(-0.7f, 1.0f, -1f).normalized;   // from the door side, above
            float dist = b.extents.magnitude / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.95f;
            cam.transform.position = b.center + dir * dist;
            cam.transform.LookAt(b.center);
            pru.lights[0].intensity = 1.3f;
            pru.lights[0].transform.rotation = Quaternion.Euler(50f, 150f, 0f);
            pru.lights[1].intensity = 0.8f;
            pru.ambientColor = new Color(0.45f, 0.45f, 0.45f);
            pru.BeginStaticPreview(new Rect(0, 0, size, size));
            pru.Render(true);
            var tex = pru.EndStaticPreview();
            var full = Path.Combine(Application.dataPath, path.Substring("Assets/".Length));
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        finally { pru.Cleanup(); }

        AssetDatabase.ImportAsset(path);
        if (AssetImporter.GetAtPath(path) is TextureImporter ti)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.maxTextureSize = 256;
            ti.isReadable = true;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void BuildCooler(GameObject root, Vector3 pos, Material body, Material bottle)
    {
        var c = new GameObject("WaterCooler");
        c.transform.SetParent(root.transform, false);
        c.transform.localPosition = pos;
        Prim(c, PrimitiveType.Cube, "Body", new Vector3(0, 0.5f, 0), new Vector3(0.36f, 1.0f, 0.36f), body);
        Prim(c, PrimitiveType.Cylinder, "Bottle", new Vector3(0, 1.3f, 0), new Vector3(0.32f, 0.3f, 0.32f), bottle);
        Prim(c, PrimitiveType.Cube, "Tap", new Vector3(0, 0.85f, -0.19f), new Vector3(0.1f, 0.06f, 0.04f), body);
    }

    internal static GameObject Prim(GameObject parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material m)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent.transform, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        if (m != null) g.GetComponent<Renderer>().sharedMaterial = m;
        var col = g.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        return g;
    }

    internal static GameObject Spawn(string assetPath, GameObject parent, string name, Vector3 pos, float yaw)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null) { Debug.LogWarning("[BackOfficeSetup] Missing asset " + assetPath); return null; }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
        g.name = name;
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        return g;
    }

    internal static Material MakeMaterial(string name, Color color, bool transparent)
    {
        string p = OutDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, p);
        }
        m.SetColor("_BaseColor", color);
        if (transparent)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetFloat("_ZWrite", 0f);
        }
        EditorUtility.SetDirty(m);
        return m;
    }
}
#endif
