using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Tools > Fire: the engine out of Art/Tools/fire_truck.py's FBX, the flames, soot and sign materials (2026-12-26), and test fires in Play.</summary>
public static class FireSetup
{
    private const string Models = "Assets/_Project/Models/FireTruck/", Out = "Assets/_Project/Resources/Fire/";
    private const string People = "Assets/polyperfect/Low Poly Animated People/- Prefabs/";
    private static readonly Dictionary<string, string> Colours = new()
    {
        ["Fire_Red"] = "C4161C", ["Fire_Dark"] = "2B2E34", ["Fire_Glass"] = "6FC3E8", ["Fire_Chrome"] = "C9CFD6", ["Fire_White"] = "F4F2EA", ["Fire_Gold"] = "F2B632", ["Fire_Tyre"] = "1B1C1F",
        ["Fire_Shutter"] = "A7ADB5", ["Fire_Hose"] = "CDB36B", ["Fire_LampRed"] = "E8392B", ["Fire_LampBlue"] = "2F6BE8", ["Fire_Head"] = "FFF0B8",
    };

    [MenuItem("Tools/Fire/Build Fire Pieces")]
    public static void Build()
    {
        foreach (var c in Colours) Paint(Models + c.Key + ".mat", c.Value, c.Key is "Fire_Glass" or "Fire_Chrome" or "Fire_Red" ? 0.6f : 0.25f, c.Key.StartsWith("Fire_Lamp"));
        Truck();

        var flames = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonGeneric/Prefabs/FX/FX_Fire_Card_01.prefab"));
        PrefabUtility.UnpackPrefabInstance(flames, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (var p in flames.GetComponentsInChildren<ParticleSystem>(true)) { var m = p.main; m.scalingMode = ParticleSystemScalingMode.Hierarchy; }
        foreach (var l in flames.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
        foreach (var a in flames.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(a);
        foreach (var c in flames.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        // Synty's own material only adds light and fades near floors and walls: invisible in a bright building. Ours is solid.
        string sheet = Out + "FlameFrames.png";
        if (AssetImporter.GetAtPath(sheet) is TextureImporter ti && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; ti.SaveAndReimport(); }
        var fire = AssetDatabase.LoadAssetAtPath<Material>(Out + "Flame.mat");
        if (fire == null) { fire = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(fire, Out + "Flame.mat"); }
        fire.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(sheet)); fire.SetColor("_BaseColor", new Color(2.2f, 2f, 1.9f, 1f));
        fire.SetFloat("_Surface", 1f); fire.SetFloat("_Blend", 0f); fire.SetFloat("_SrcBlend", 5f); fire.SetFloat("_DstBlend", 10f); fire.SetFloat("_ZWrite", 0f); fire.SetFloat("_Cull", 0f);
        fire.SetOverrideTag("RenderType", "Transparent"); fire.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); fire.renderQueue = 3050;   // over the smoke behind it
        EditorUtility.SetDirty(fire);
        foreach (var p in flames.GetComponentsInChildren<ParticleSystem>(true))
        {
            var m = p.main;
            if (p.name.Contains("Embers")) { m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f); continue; }
            p.GetComponent<ParticleSystemRenderer>().sharedMaterial = fire;
            m.startSize = p.name.Contains("Spread") ? new ParticleSystem.MinMaxCurve(0.9f, 1.4f) : new ParticleSystem.MinMaxCurve(2.1f);
        }
        PrefabUtility.SaveAsPrefabAsset(flames, Out + "Flames.prefab");
        Object.DestroyImmediate(flames);

        var soot = AssetDatabase.LoadAssetAtPath<Material>(Out + "Soot.mat");
        if (soot == null) { soot = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Resources/Bathrooms/Sewage.mat")); AssetDatabase.CreateAsset(soot, Out + "Soot.mat"); }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Out + "Soot.png");
        soot.SetTexture("_BaseMap", tex); soot.mainTexture = tex; soot.SetFloat("_Smoothness", 0.05f); EditorUtility.SetDirty(soot);
        Paint(Out + "SignPlate.mat", "F7F5EE", 0.2f, false);
        Paint(Out + "NoSmokingSign.mat", "FFFFFF", 0.2f, false).SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Out + "NoSmoking.png"));
        AssetDatabase.SaveAssets();
    }

    private static Material Paint(string path, string hex, float smooth, bool lamp)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
        if (lamp) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; m.SetColor("_EmissionColor", Color.black); }
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void Truck()
    {
        var root = new GameObject("FireTruck");
        var parts = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Models + "FireTruck.fbx"), root.transform);
        Transform A(string n) => parts.GetComponentsInChildren<Transform>().First(t => t.name == n);
        static Vector3 Mid(Transform t) => t.GetComponent<Renderer>().bounds.center;
        var front = Mid(A("Wheel_FA")) - Mid(A("Wheel_RA")); front.y = 0f;
        parts.transform.rotation = Quaternion.FromToRotation(front.normalized, Vector3.forward) * parts.transform.rotation;
        Transform left = A("LampLeft"), right = A("LampRight");
        var wheels = new List<Transform>();
        foreach (var t in parts.GetComponentsInChildren<Renderer>().Select(r => r.transform).ToArray())
        {
            if (t.name.StartsWith("Wheel_"))
            {
                var hub = new GameObject(t.name).transform; hub.SetParent(root.transform, false); hub.position = Mid(t); t.name = "Mesh"; t.SetParent(hub, true); wheels.Add(hub);
            }
            else t.SetParent(root.transform, true);
        }
        Object.DestroyImmediate(parts);
        foreach (var r in root.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = r.sharedMaterials.Select(m => AssetDatabase.LoadAssetAtPath<Material>(Models + (m != null ? m.name.Split('.')[0] : "Fire_Dark") + ".mat")).ToArray();

        root.AddComponent<EmployeeCar>();
        var siren = root.AddComponent<AudioSource>();
        siren.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SoundClips/AmbulanceSiren.wav");
        siren.loop = true; siren.playOnAwake = false; siren.pitch = 0.78f;          // the same siren, a bigger machine
        Light Glow(Transform lamp, Color c)
        {
            var g = new GameObject(lamp.name + "Light"); g.transform.SetParent(root.transform, false); g.transform.position = Mid(lamp) + Vector3.up * 0.3f;
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.range = 13f; l.intensity = 0f; l.shadows = LightShadows.None; return l;
        }
        var v = new SerializedObject(root.AddComponent<AmbulanceVehicle>());
        void Ref(string n, Object o) => v.FindProperty(n).objectReferenceValue = o;
        void List(string n, Object[] all) { var p = v.FindProperty(n); p.arraySize = all.Length; for (int i = 0; i < all.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = all[i]; }
        Ref("leftLamp", left.GetComponent<Renderer>()); Ref("rightLamp", right.GetComponent<Renderer>());
        Ref("leftLight", Glow(left, new Color(1f, 0.15f, 0.1f))); Ref("rightLight", Glow(right, new Color(0.15f, 0.35f, 1f))); Ref("siren", siren);
        List("wheels", wheels.ToArray());
        v.FindProperty("wheelRadius").floatValue = 0.53f;
        List("paramedics", new Object[] { AssetDatabase.LoadAssetAtPath<GameObject>(People + "man_fire.prefab"), AssetDatabase.LoadAssetAtPath<GameObject>(People + "woman_fire.prefab"), AssetDatabase.LoadAssetAtPath<GameObject>(People + "man_fire.prefab") });
        v.ApplyModifiedPropertiesWithoutUndo();
        if (wheels.Count != 4 || siren.clip == null) Debug.LogError($"[FireSetup] {wheels.Count} wheels, siren {siren.clip}.");
        PrefabUtility.SaveAsPrefabAsset(root, Out + "FireTruck.prefab");
        Object.DestroyImmediate(root);
    }

    // ── test fires, in Play ───────────────────────────────────────────────────────────────────────────────

    private const string Test = "Tools/Fire/Test in Play/";
    private static bool Say(bool ok) { if (!ok) Debug.LogWarning("[FireSetup] No fire: one burns already, or there is no such place in this warehouse."); return ok; }
    private static bool InRoom(RoomType type, FirePlace place)
    {
        var r = RoomService.All.FirstOrDefault(x => (RoomType)x.type == type);
        var p = r?.pieces.FirstOrDefault(x => !RoomRules.IsStructure(x.id) && FireRules.BuyBack(x.id, 0) > 300);
        return p != null && FireService.Start(place, p.Cell, r.level, 0, "Somebody");
    }
    [MenuItem(Test + "Break Room")] private static void BreakRoom() => Say(InRoom(RoomType.BreakRoom, FirePlace.BreakRoom));
    [MenuItem(Test + "Buyer's Office")] private static void Office() => Say(InRoom(RoomType.BuyerOffice, FirePlace.Office));
    [MenuItem(Test + "Maintenance Shop (chemicals)")] private static void Shop() => Say(RoomService.All.FirstOrDefault(x => (RoomType)x.type == RoomType.MaintenanceShop) is { } r && FireService.StartInShop(r));
    [MenuItem(Test + "Roof Condenser")] private static void Roof() => Say(CoolingService.Units.FirstOrDefault() is { } u && FireService.StartOnRoof(u));
    [MenuItem(Test + "Stock (rats)")] private static void Stock() => Say(FireService.StartInStock());
    [MenuItem(Test + "Somebody Smokes in an Office")]
    private static void Smoke() { if (!EmployeeRegistry.Instance.All.Any(e => e != null && e.Record != null && BreakService.IsFloorRole(e.Record.role) && OfficeSmoking.Begin(e))) Debug.LogWarning("[FireSetup] Nobody is free, or there is no office."); }
    [MenuItem(Test + "Break Room", true), MenuItem(Test + "Buyer's Office", true), MenuItem(Test + "Maintenance Shop (chemicals)", true), MenuItem(Test + "Roof Condenser", true), MenuItem(Test + "Stock (rats)", true), MenuItem(Test + "Somebody Smokes in an Office", true)]
    private static bool Playing() => Application.isPlaying;
}
