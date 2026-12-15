#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Breakroom > Build Breakroom. One re-runnable pass that turns the Blender break room model into a placeable:
/// prefab (model centred on the pivot, colliders, PlacedObject / BuildingData / BuildingHighlighter), ObjDataSO,
/// registry entry, Flavor build-menu slot and a rendered menu icon.
///
/// Footprint: the room is 7.6 x 5.6 m. Cells are 1.325 m, so it takes 7 x 5 cells (9.3 x 6.6 m), laid out CENTRED on
/// the root cell (offsets -3..3, -2..2). PlacementFinalizer puts the prefab's pivot on the root cell's centre and the
/// footprint offsets rotate about that same cell, so the room turns about its own middle and always matches its cells.
/// </summary>
public static class BreakroomSetup
{
    const string ModelPath = "Assets/_Project/Models/BlenderFiles/MHE/Breakroom_Compilation.blend";
    const string PrefabPath = "Assets/_Project/Prefabs/Flavor/Breakroom.prefab";
    const string SoPath = "Assets/_Project/ScriptableObjects/PrefabSOs/Breakroom.asset";
    const string TemplateSoPath = "Assets/_Project/ScriptableObjects/PrefabSOs/Vending_machine_blue.asset";
    const string RegistryPath = "Assets/_Project/ScriptableObjects/Obj Data Registry.asset";
    const string IconPath = "Assets/_Project/ScriptableObjects/Icons/Breakroom.png";
    const int BreakroomId = 941;
    const int Cost = 16000;
    const int HourlyCost = 4;          // coffee, snacks, lights
    const int CellsX = 7, CellsZ = 5;  // 7.6 x 5.6 m room on 1.325 m cells
    const float RoomHeight = 3f;
    const float FloorLift = 0.01f;     // the room's slab top is at y 0: lift it so it does not z-fight the warehouse floor

    [MenuItem("Tools/Breakroom/Build Breakroom")]
    public static void Build()
    {
        var prefab = BuildPrefab();
        var so = BuildSO(prefab);
        SeatSetup.AddSeats(PrefabPath, buyerOnly: false);   // the chairs: workers on break sit in them
        AddTimeClock();
        AddToMenu(so);
        AssetDatabase.SaveAssets();
        Debug.LogWarning("[Breakroom] Built. Save the scene (Ctrl+S) to keep the build-menu entry.");
    }

    // ── time clock (2026-12-15) ──────────────────────────────────────────────────────────────────────
    // A punch clock on the OUTSIDE of the right wall (as you face the open front), near the front corner. The line runs along the
    // wall toward the back. The look is a placeholder box built at runtime by TimeClock.
    const float ClockZ = -2.2f, StandOut = 0.65f;

    [MenuItem("Tools/Breakroom/Add Time Clock")]
    public static void AddTimeClock()
    {
        var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var old = contents.transform.Find("TimeClock");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("TimeClock");
            root.transform.SetParent(contents.transform, false);
            var tc = root.AddComponent<TimeClock>();
            var mounts = new System.Collections.Generic.List<TimeClock.Mount>();
            // The right wall as you face the open front (Mr Savage): its outside face first; its inside face when the outside is blocked.
            var wall = contents.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name == "Wall_RIght");
            if (wall == null) { Debug.LogError("[Breakroom] No Wall_RIght"); return; }
            foreach (bool outside in new[] { true, false })
            {
                var wb = wall.bounds;   // prefab contents sit at the origin, so world = room space
                float face = outside ? wb.max.x : wb.min.x;
                float outSign = outside ? 1f : -1f;

                var visual = new GameObject(outside ? "Clock_Outside" : "Clock_Inside").transform;
                visual.SetParent(root.transform, false);
                visual.localPosition = new Vector3(face + outSign * 0.004f, 0f, ClockZ);
                visual.localRotation = Quaternion.Euler(0f, outside ? 90f : -90f, 0f);   // local +Z = out of the wall
                // The box itself is built by TimeClock.Awake (placeholder). Hidden with the wall when the wall is lowered.
                var d = visual.gameObject.AddComponent<WallMountedDecor>();
                d.wall = wall.transform;
                d.group = 900;

                var stand = new GameObject(outside ? "Stand_Outside" : "Stand_Inside").transform;
                stand.SetParent(root.transform, false);
                stand.localPosition = new Vector3(face + outSign * StandOut, FloorLift, ClockZ);
                stand.localRotation = Quaternion.LookRotation(Vector3.forward);   // the line runs toward the back wall
                mounts.Add(new TimeClock.Mount { visual = visual, stand = stand });
            }
            tc.mounts = mounts.ToArray();
            PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            Debug.LogWarning($"[Breakroom] Time clock added ({mounts.Count} mounts).");
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
    }

    static GameObject BuildPrefab()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null) { Debug.LogError("[Breakroom] Missing model " + ModelPath); return null; }

        var root = new GameObject("Breakroom");
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        PrefabUtility.UnpackPrefabInstance(visual, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        visual.name = "Model";
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;

        // The .blend carries a 40 x 40 m ground plane (Mesh_0) under the room: not part of the room.
        foreach (var mf in visual.GetComponentsInChildren<MeshFilter>(true).ToList())
        {
            var r = mf.GetComponent<Renderer>();
            if (r != null && r.bounds.size.x > 20f && r.bounds.size.z > 20f) Object.DestroyImmediate(mf.gameObject);
        }

        // Centre the room on the pivot (in XZ) and sit its floor slab on the pivot's height.
        var b = Bounds(visual);
        var floor = FloorSlab(visual);
        float floorTop = floor != null ? floor.bounds.max.y : b.min.y;
        visual.transform.localPosition = new Vector3(-b.center.x, FloorLift - floorTop, -b.center.z);
        b = Bounds(visual);

        // Nothing in the room needs its own collider; strip any the importer made.
        foreach (var c in visual.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        // Walls (thin, tall meshes) get solid colliders so the room is physically closed on those sides, and go on the
        // Walls layer so the wall toggle (WallVisibilityManager) slides them down and WallSeeThrough treats them as walls.
        int wallsLayer = LayerMask.NameToLayer("Walls");
        var walls = new System.Collections.Generic.List<Renderer>();
        foreach (var r in visual.GetComponentsInChildren<MeshRenderer>(true))
        {
            var s = r.bounds.size;
            bool tallThin = s.y > 2.5f && (s.x < 0.3f || s.z < 0.3f) && Mathf.Max(s.x, s.z) > 3f;
            if (!tallThin) continue;
            var box = r.gameObject.AddComponent<BoxCollider>();
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) { box.center = mf.sharedMesh.bounds.center; box.size = mf.sharedMesh.bounds.size; }
            if (wallsLayer >= 0) r.gameObject.layer = wallsLayer;
            walls.Add(r);
        }

        MarkWallMountedDecor(visual, walls);

        // Root trigger = the click / hover / highlight target (same pattern as the guard shack and benches).
        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, RoomHeight * 0.5f, 0f);
        trigger.size = new Vector3(b.size.x, RoomHeight, b.size.z);

        root.AddComponent<PlacedObject>();
        root.AddComponent<BuildingData>();
        root.AddComponent<BuildingHighlighter>();
        BuildBreakSpots(root, visual, b);
        root.AddComponent<BreakRoom>();

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // Things hung on a wall (window, upper cabinets, clock, notice boards) are hidden while that wall is lowered below them,
    // instead of floating in the air. An item = the pieces that touch each other, so a window goes as a whole.
    //   anchor:   flat on the wall (within 0.1 m of it) and starting 1.2 m or more above the floor;
    //   attached: starting 1.3 m or more up, within 0.5 m of the wall, touching an anchor (cabinet doors, pins on a board).
    // Countertop things (coffee maker, tap, microwave) start lower and are never touched.
    const float AnchorMinHeight = 1.2f, AnchorMaxGap = 0.1f;
    const float AttachedMinHeight = 1.3f, AttachedMaxGap = 0.5f;

    static void MarkWallMountedDecor(GameObject visual, System.Collections.Generic.List<Renderer> walls)
    {
        var all = visual.GetComponentsInChildren<MeshRenderer>(true).Where(r => !walls.Contains(r)).ToList();
        Renderer NearestWall(Renderer r) => walls.OrderBy(w => Gap(r.bounds, w.bounds)).FirstOrDefault();

        var wallOf = new System.Collections.Generic.Dictionary<Renderer, Renderer>();
        foreach (var r in all)
        {
            var w = NearestWall(r);
            if (w != null && r.bounds.min.y >= AnchorMinHeight && Gap(r.bounds, w.bounds) <= AnchorMaxGap) wallOf[r] = w;
        }
        bool grew = true;
        while (grew)
        {
            grew = false;
            foreach (var r in all)
            {
                if (wallOf.ContainsKey(r) || r.bounds.min.y < AttachedMinHeight) continue;
                var w = NearestWall(r);
                if (w == null || Gap(r.bounds, w.bounds) > AttachedMaxGap) continue;
                var touching = wallOf.Keys.FirstOrDefault(m => Touch(m.bounds, r.bounds));
                if (touching == null) continue;
                wallOf[r] = wallOf[touching];
                grew = true;
            }
        }

        // Group = pieces that touch, on the same wall.
        var members = wallOf.Keys.ToList();
        var group = new System.Collections.Generic.Dictionary<Renderer, int>();
        int next = 0;
        foreach (var seed in members)
        {
            if (group.ContainsKey(seed)) continue;
            var stack = new System.Collections.Generic.Stack<Renderer>();
            stack.Push(seed); group[seed] = next;
            while (stack.Count > 0)
            {
                var a = stack.Pop();
                foreach (var b in members)
                    if (!group.ContainsKey(b) && wallOf[b] == wallOf[a] && Touch(a.bounds, b.bounds)) { group[b] = next; stack.Push(b); }
            }
            next++;
        }

        foreach (var kv in wallOf)
        {
            var d = kv.Key.gameObject.AddComponent<WallMountedDecor>();
            d.wall = kv.Value.transform;
            d.group = group[kv.Key];
        }
    }

    static bool Touch(Bounds a, Bounds b)
    {
        a.Expand(0.02f);
        return a.Intersects(b);
    }

    // Largest per-axis gap between two boxes (0 when they touch or overlap).
    static float Gap(Bounds a, Bounds b)
    {
        float gx = Mathf.Max(0f, Mathf.Max(a.min.x - b.max.x, b.min.x - a.max.x));
        float gz = Mathf.Max(0f, Mathf.Max(a.min.z - b.max.z, b.min.z - a.max.z));
        return Mathf.Max(gx, gz);
    }

    // Where workers on break stand (BreakRoom / BreakService): a grid over the floor, keeping only points clear of every piece of furniture
    // and wall at body height, each turned toward the middle of the room.
    const float SpotStep = 0.75f, SpotEdgeInset = 0.45f, SpotClearance = 0.4f;

    static void BuildBreakSpots(GameObject root, GameObject visual, Bounds room)
    {
        var parent = new GameObject("BreakSpots").transform;
        parent.SetParent(root.transform, false);
        var floor = FloorSlab(visual);
        var blockers = visual.GetComponentsInChildren<MeshRenderer>(true)
            .Where(r => r != floor && r.bounds.min.y < 1.8f && r.bounds.size.y > 0.06f)   // the rug and floor slab are walked on
            .Select(r => r.bounds).ToList();
        Vector3 middle = new Vector3(room.center.x, 0f, room.center.z);
        int n = 0;
        for (float x = room.min.x + SpotEdgeInset; x <= room.max.x - SpotEdgeInset; x += SpotStep)
            for (float z = room.min.z + SpotEdgeInset; z <= room.max.z - SpotEdgeInset; z += SpotStep)
            {
                var p = new Vector3(x, FloorLift, z);
                bool clear = true;
                foreach (var bl in blockers)
                {
                    var e = bl; e.Expand(new Vector3(SpotClearance * 2f, 0f, SpotClearance * 2f));
                    if (p.x > e.min.x && p.x < e.max.x && p.z > e.min.z && p.z < e.max.z) { clear = false; break; }
                }
                if (!clear) continue;
                var spot = new GameObject("Spot_" + (++n)).transform;
                spot.SetParent(parent, false);
                spot.localPosition = p;
                Vector3 look = middle - new Vector3(p.x, 0f, p.z);
                spot.localRotation = look.sqrMagnitude > 0.04f ? Quaternion.LookRotation(look) : Quaternion.identity;
            }
        if (n == 0) Debug.LogError("[Breakroom] No clear floor for break spots - workers will have nowhere to stand.");
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // The floor slab = the widest low, flat renderer.
    static Renderer FloorSlab(GameObject go)
    {
        return go.GetComponentsInChildren<Renderer>(true)
            .Where(r => r.bounds.size.y < 0.3f && r.bounds.min.y < 0.2f)
            .OrderByDescending(r => r.bounds.size.x * r.bounds.size.z)
            .FirstOrDefault();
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
        so.name = "Breakroom";
        so.id = BreakroomId;
        so.objName = "Break Room";
        so.cost = Cost;
        so.hourlyCost = HourlyCost;
        so.category = "Offices";   // moved out of Flavor 2026-12-12 (Tools > Back Office builds the Offices tab)
        so.GL_Line = "Flavor";
        so.prefab = prefab;
        so.icon = RenderIcon(prefab);
        so.ignorePlacementRules = false;
        so.isFloor = false;
        so.isStackable = false;
        so.objHeight = RoomHeight;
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

        // Point the prefab's own components at the data (BuildingData / PlacedObject carry it like every other placeable).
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

    // A three-quarter view from above the open corner, on a transparent background.
    static Texture2D RenderIcon(GameObject prefab)
    {
        const int size = 256;
        var pru = new PreviewRenderUtility();
        try
        {
            var go = pru.InstantiatePrefabInScene(prefab);
            var b = Bounds(go);
            var cam = pru.camera;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
            var dir = new Vector3(-0.8f, 1.1f, 1f).normalized; // the walls are on -Z and +X: look in from the open corner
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

            var dirPath = Path.GetDirectoryName(Path.Combine(Application.dataPath, IconPath.Substring("Assets/".Length)));
            Directory.CreateDirectory(dirPath);
            File.WriteAllBytes(Path.Combine(Application.dataPath, IconPath.Substring("Assets/".Length)), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        finally { pru.Cleanup(); }

        AssetDatabase.ImportAsset(IconPath);
        if (AssetImporter.GetAtPath(IconPath) is TextureImporter ti)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.maxTextureSize = 256;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
    }

    static void AddToMenu(ObjDataSO so)
    {
        var menu = Object.FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
        if (menu == null) { Debug.LogError("[Breakroom] No BuildMenuUI in the open scene - open Main.unity and run again."); return; }
        var s = new SerializedObject(menu);
        var cats = s.FindProperty("categories");
        for (int i = 0; i < cats.arraySize; i++)
        {
            var cat = cats.GetArrayElementAtIndex(i);
            string catId = cat.FindPropertyRelative("id").stringValue;
            if (catId != "Offices" && !(catId == "Flavor" && !HasCategory(cats, "Offices"))) continue;
            var list = cat.FindPropertyRelative("items");
            for (int k = 0; k < list.arraySize; k++) if (list.GetArrayElementAtIndex(k).objectReferenceValue == so) return;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = so;
            s.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
            return;
        }
        Debug.LogError("[Breakroom] No 'Offices' or 'Flavor' category on the BuildMenuUI.");
    }

    static bool HasCategory(SerializedProperty cats, string id)
    {
        for (int i = 0; i < cats.arraySize; i++)
            if (cats.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue == id) return true;
        return false;
    }
}
#endif
