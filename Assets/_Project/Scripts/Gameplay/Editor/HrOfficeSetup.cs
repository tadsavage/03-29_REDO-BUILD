#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Back Office > Build HR Office (2026-12-23). Same size and walls as the Buyer's Office (5 x 3 cells), but the desk stands across the room: HR behind it
/// looking at the door, a chair in front of it for whoever is in trouble, filing cabinets with everybody's file, tissues. Id 943, category "Offices".
/// Re-runnable. Save the scene afterwards to keep the build menu entry.
/// </summary>
public static class HrOfficeSetup
{
    const string PrefabPath = "Assets/_Project/Prefabs/BackOffice/HrOffice.prefab";
    const string SoPath = "Assets/_Project/ScriptableObjects/PrefabSOs/HrOffice.asset";
    const string BuyerSoPath = "Assets/_Project/ScriptableObjects/PrefabSOs/BuyerOffice.asset";
    const string IconPath = "Assets/_Project/ScriptableObjects/Icons/HrOffice.png";
    const string Cabinet = "Assets/_Project/Prefabs/Flavor/Filing Cabinet.prefab";
    const string VisitorChair = "Assets/Synty/PolygonShops/Prefabs/Props/SM_Prop_Shop_Chair_01.prefab";

    [MenuItem("Tools/Back Office/Build HR Office")]
    public static void BuildAll()
    {
        var prefab = Build();
        SeatSetup.AddSeats(PrefabPath, buyerOnly: false);
        OneSeatPerChair();
        var so = BackOfficeSetup.MakeOfficeSO(SoPath, BuyerSoPath, PrefabPath, prefab, 943, "HrOffice", "HR Office", 40000, 8, IconPath);
        AssetDatabase.SaveAssets();
        AddToMenu(so);
    }

    static GameObject Build()
    {
        const string Shops = "Assets/Synty/PolygonShops/Prefabs/Props/", Envs = "Assets/Synty/PolygonShops/Prefabs/Environments/";
        var root = BackOfficeSetup.GlassRoom("HrOffice", out float W, out float D, new Color(0.42f, 0.24f, 0.28f, 1f), "HrRug");
        const float deskZ = 0.45f, top = 0.78f;
        BackOfficeSetup.Spawn(Shops + "SM_Prop_Shop_Desk_03.prefab", root, "Desk", new Vector3(0, 0, deskZ), 0f);
        BackOfficeSetup.Spawn(Shops + "SM_Prop_Computer_Monitor_03.prefab", root, "Monitor", new Vector3(-0.55f, top, deskZ - 0.05f), 25f);
        BackOfficeSetup.Spawn(Shops + "SM_Prop_Computer_Keyboard_01.prefab", root, "Keyboard", new Vector3(-0.05f, top, deskZ + 0.2f), 0f);
        BackOfficeSetup.Spawn(Shops + "SM_Prop_Computer_Mouse_01.prefab", root, "Mouse", new Vector3(-0.4f, top, deskZ + 0.22f), 0f);
        BackOfficeSetup.Spawn("Assets/_Project/Prefabs/Flavor/Computer Chair.prefab", root, "Chair", new Vector3(0f, 0, deskZ + 0.85f), 0f);
        Centre(root, "Chair", new Vector3(0f, 0, deskZ + 0.85f));
        BackOfficeSetup.Spawn(VisitorChair, root, "VisitorChair", new Vector3(0f, 0, deskZ - 0.95f), 0f);
        Centre(root, "VisitorChair", new Vector3(0f, 0, deskZ - 0.95f));
        BackOfficeSetup.Spawn(Cabinet, root, "CabinetA", new Vector3(-W / 2 + 0.5f, 0, D / 2 - 0.45f), 180f);
        BackOfficeSetup.Spawn(Cabinet, root, "CabinetB", new Vector3(-W / 2 + 1.15f, 0, D / 2 - 0.45f), 180f);
        BackOfficeSetup.Spawn(Envs + "SM_Env_Plant_05.prefab", root, "PlantBack", new Vector3(W / 2 - 0.45f, 0, D / 2 - 0.45f), 60f);
        var white = BackOfficeSetup.MakeMaterial("OfficeCooler", new Color(0.88f, 0.9f, 0.93f, 1f), false);
        var blue = BackOfficeSetup.MakeMaterial("HrTissueBox", new Color(0.35f, 0.62f, 0.80f, 1f), false);
        BackOfficeSetup.Prim(root, PrimitiveType.Cube, "TissueBox", new Vector3(0.5f, top + 0.05f, deskZ - 0.1f), new Vector3(0.22f, 0.09f, 0.12f), blue);
        BackOfficeSetup.Prim(root, PrimitiveType.Cube, "Tissue", new Vector3(0.5f, top + 0.12f, deskZ - 0.1f), new Vector3(0.08f, 0.07f, 0.02f), white);
        BackOfficeSetup.Prim(root, PrimitiveType.Cube, "Paper", new Vector3(0.2f, top + 0.012f, deskZ - 0.12f), new Vector3(0.21f, 0.012f, 0.29f), white);
        Mark(root, "BuyerSeat", new Vector3(0.75f, 0, deskZ + 0.85f), 180f);
        Mark(root, "BuyerDoor", new Vector3(0, 0, -D / 2 - 0.6f), 0f);
        Mark(root, "VisitorSpot", new Vector3(0.8f, 0, deskZ - 1.05f), 0f);
        root.AddComponent<HrOffice>();
        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return saved;
    }

    /// <summary>The chair models are not centred on their pivot: put what you see where it belongs.</summary>
    static void Centre(GameObject root, string name, Vector3 at)
    {
        var t = root.transform.Find(name);
        var rs = t.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        t.position += new Vector3(at.x - b.center.x, 0f, at.z - b.center.z);
    }

    /// <summary>A chair of two parts (base, seat) got a Seat on each: only the highest one is for sitting.</summary>
    static void OneSeatPerChair()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        foreach (var name in new[] { "Chair", "VisitorChair" })
        {
            Seat top = null;
            foreach (var s in root.transform.Find(name).GetComponentsInChildren<Seat>(true)) if (top == null || s.SeatPoint.y > top.SeatPoint.y) top = s;
            foreach (var s in root.transform.Find(name).GetComponentsInChildren<Seat>(true)) if (s != top) Object.DestroyImmediate(s);
        }
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static void Mark(GameObject root, string name, Vector3 at, float yaw)
    {
        var m = new GameObject(name);
        m.transform.SetParent(root.transform, false);
        m.transform.localPosition = at; m.transform.localRotation = Quaternion.Euler(0, yaw, 0);
    }

    static void AddToMenu(ObjDataSO so)
    {
        var menu = Object.FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
        if (menu == null) { Debug.LogError("[HrOfficeSetup] No BuildMenuUI in the open scene - open Main.unity and run again."); return; }
        var s = new SerializedObject(menu);
        var cats = s.FindProperty("categories");
        for (int i = 0; i < cats.arraySize; i++)
        {
            var cat = cats.GetArrayElementAtIndex(i);
            if (cat.FindPropertyRelative("id").stringValue != BackOfficeSetup.CategoryId) continue;
            var list = cat.FindPropertyRelative("items");
            for (int k = 0; k < list.arraySize; k++) if (list.GetArrayElementAtIndex(k).objectReferenceValue == so) return;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = so;
            s.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
            return;
        }
        Debug.LogError("[HrOfficeSetup] No Offices category: run Build Buyer Office + Offices Category first.");
    }
}
#endif
