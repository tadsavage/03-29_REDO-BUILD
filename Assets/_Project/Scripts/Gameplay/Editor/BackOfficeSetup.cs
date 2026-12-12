#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Back Office > Build Office Prefab: assembles the Buyer's little glass office (about 5 x 4 m) from the Synty shop props
/// plus a few primitives, and saves it as Assets/_Project/Prefabs/BackOffice/BuyerOffice.prefab.
/// Contents: glass walls with a glass door on the front, a desk with a monitor, keyboard, mouse and tower, her office chair, two
/// plants, a water cooler, a rug. Marker children: "BuyerSeat" (where she sits, facing the desk) and "BuyerDoor" (the door mat).
/// Origin = centre of the floor, front (door side) toward -Z. Placing it as a build-bar item is a separate step.
/// </summary>
public static class BackOfficeSetup
{
    const string Shops = "Assets/Synty/PolygonShops/Prefabs/Props/";
    const string Envs = "Assets/Synty/PolygonShops/Prefabs/Environments/";
    const string Chair = "Assets/_Project/Prefabs/Flavor/Computer Chair.prefab";
    const string OutDir = "Assets/_Project/Prefabs/BackOffice";

    [MenuItem("Tools/Back Office/Build Office Prefab")]
    public static void Build()
    {
        Directory.CreateDirectory(OutDir);
        var root = new GameObject("BuyerOffice");

        var glass = MakeMaterial("OfficeGlass", new Color(0.65f, 0.85f, 0.95f, 0.22f), true);
        var floorMat = MakeMaterial("OfficeRug", new Color(0.23f, 0.31f, 0.42f, 1f), false);
        var frameMat = MakeMaterial("OfficeFrame", new Color(0.15f, 0.17f, 0.2f, 1f), false);
        var coolerMat = MakeMaterial("OfficeCooler", new Color(0.88f, 0.9f, 0.93f, 1f), false);
        var bottleMat = MakeMaterial("OfficeBottle", new Color(0.35f, 0.65f, 0.95f, 0.55f), true);

        const float W = 5f, D = 4f, H = 2.6f, T = 0.06f;

        // Rug
        Prim(root, PrimitiveType.Cube, "Rug", new Vector3(0, 0.01f, 0.3f), new Vector3(3.2f, 0.02f, 2.2f), floorMat);

        // Glass walls: back, left, right solid glass; front = glass either side of a door gap.
        Prim(root, PrimitiveType.Cube, "GlassBack", new Vector3(0, H / 2, D / 2), new Vector3(W, H, T), glass);
        Prim(root, PrimitiveType.Cube, "GlassLeft", new Vector3(-W / 2, H / 2, 0), new Vector3(T, H, D), glass);
        Prim(root, PrimitiveType.Cube, "GlassRight", new Vector3(W / 2, H / 2, 0), new Vector3(T, H, D), glass);
        const float doorW = 1.0f;
        float sideW = (W - doorW) / 2f;
        Prim(root, PrimitiveType.Cube, "GlassFrontL", new Vector3(-(doorW / 2 + sideW / 2), H / 2, -D / 2), new Vector3(sideW, H, T), glass);
        Prim(root, PrimitiveType.Cube, "GlassFrontR", new Vector3(doorW / 2 + sideW / 2, H / 2, -D / 2), new Vector3(sideW, H, T), glass);
        // Door: a glass leaf (slightly open) with a dark frame and handle.
        var door = new GameObject("GlassDoor");
        door.transform.SetParent(root.transform, false);
        door.transform.localPosition = new Vector3(-doorW / 2, 0, -D / 2);
        door.transform.localRotation = Quaternion.Euler(0, -25f, 0);
        Prim(door, PrimitiveType.Cube, "Leaf", new Vector3(doorW / 2, 1.05f, 0), new Vector3(doorW, 2.1f, 0.04f), glass);
        Prim(door, PrimitiveType.Cube, "Handle", new Vector3(doorW - 0.1f, 1.0f, -0.05f), new Vector3(0.03f, 0.25f, 0.03f), frameMat);
        // Door header + corner posts + base rail.
        Prim(root, PrimitiveType.Cube, "DoorHeader", new Vector3(0, 2.15f + (H - 2.15f) / 2, -D / 2), new Vector3(doorW, H - 2.15f, T), glass);
        foreach (var x in new[] { -W / 2, W / 2 })
            foreach (var z in new[] { -D / 2, D / 2 })
                Prim(root, PrimitiveType.Cube, "Post", new Vector3(x, H / 2, z), new Vector3(0.09f, H, 0.09f), frameMat);
        Prim(root, PrimitiveType.Cube, "TopRailBack", new Vector3(0, H, D / 2), new Vector3(W, 0.07f, 0.09f), frameMat);
        Prim(root, PrimitiveType.Cube, "TopRailFront", new Vector3(0, H, -D / 2), new Vector3(W, 0.07f, 0.09f), frameMat);

        // Desk (against the back glass, she faces the door), monitor, keyboard, mouse, tower; chair behind it.
        var desk = Spawn(Shops + "SM_Prop_Shop_Desk_03.prefab", root, "Desk", new Vector3(0, 0, 1.2f), 180f);
        float deskTop = 0.78f;
        Spawn(Shops + "SM_Prop_Computer_Monitor_03.prefab", root, "Monitor", new Vector3(0, deskTop, 1.35f), 180f);
        Spawn(Shops + "SM_Prop_Computer_Keyboard_01.prefab", root, "Keyboard", new Vector3(0, deskTop, 1.0f), 180f);
        Spawn(Shops + "SM_Prop_Computer_Mouse_01.prefab", root, "Mouse", new Vector3(0.35f, deskTop, 1.0f), 180f);
        Spawn(Shops + "SM_Prop_Computer_Tower_01.prefab", root, "Tower", new Vector3(0.85f, 0, 1.3f), 180f);
        Spawn(Chair, root, "Chair", new Vector3(0, 0, 0.45f), 0f);

        // Plants, water cooler, planter by the door.
        Spawn(Envs + "SM_Env_Plant_03.prefab", root, "PlantBackLeft", new Vector3(-2.0f, 0, 1.6f), 20f);
        Spawn(Envs + "SM_Env_Plant_05.prefab", root, "PlantFrontRight", new Vector3(2.0f, 0, -1.5f), 150f);
        Spawn(Shops + "SM_Prop_Planter_Plant_01.prefab", root, "PlantDesk", new Vector3(-0.8f, deskTop, 1.3f), 0f);
        BuildCooler(root, new Vector3(-2.0f, 0, -0.3f), coolerMat, bottleMat);

        // Light so the little room reads from above.
        var lightGo = new GameObject("OfficeLight");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0, 2.2f, 0.2f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point; light.range = 5.5f; light.intensity = 0.8f; light.color = new Color(1f, 0.96f, 0.88f);

        // Markers for the future avatar.
        var seat = new GameObject("BuyerSeat");
        seat.transform.SetParent(root.transform, false);
        seat.transform.localPosition = new Vector3(0, 0, 0.45f);
        seat.transform.localRotation = Quaternion.Euler(0, 180f, 0);
        var mat = new GameObject("BuyerDoor");
        mat.transform.SetParent(root.transform, false);
        mat.transform.localPosition = new Vector3(0, 0, -D / 2 - 0.4f);

        string path = OutDir + "/BuyerOffice.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Debug.Log("[BackOfficeSetup] Saved " + path);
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

    static GameObject Prim(GameObject parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material m)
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

    static GameObject Spawn(string assetPath, GameObject parent, string name, Vector3 pos, float yaw)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null) { Debug.LogWarning("[BackOfficeSetup] Missing asset " + assetPath); return null; }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
        g.name = name;
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        return g;
    }

    static Material MakeMaterial(string name, Color color, bool transparent)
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
