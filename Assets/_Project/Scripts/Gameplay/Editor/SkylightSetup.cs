#if UNITY_EDITOR
using System.IO;
using GameCore.Building.Roof;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Roof > Build Skylight (2026-12-25): the skylight prefab (the gable one of the roof accessories), its item (id 1017) in the Equipment
/// list, its icon, and the textures and materials of the light under it, made as the title screen's are. Run it with Main.unity open.
/// </summary>
public static class SkylightSetup
{
    const string Dir = "Assets/_Project/Resources/Skylight", PrefabPath = "Assets/_Project/Resources/Prefabs/Skylight.prefab";
    const string SoPath = "Assets/_Project/ScriptableObjects/PrefabSOs/Skylight.asset", RegistryPath = "Assets/_Project/ScriptableObjects/Obj Data Registry.asset";

    [MenuItem("Tools/Roof/Build Skylight")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(Dir);
        var set = Resources.Load<GameObject>("Prefabs/RoofAccessories");
        var source = set != null ? set.transform.Find("09 Skylight | gable") : null;
        if (source == null) { Debug.LogError("[SkylightSetup] No gable skylight in Resources/Prefabs/RoofAccessories: run Tools > Roof > Build Roof Accessories."); return; }
        var root = Object.Instantiate(source.gameObject);
        root.name = "Skylight";
        Object.DestroyImmediate(root.GetComponent<RoofDecorProp>());
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        var shaft = Texture("ShaftFade", 64, 128, (u, v) =>
        {
            float edge = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 2.2f);
            return edge * Skylight.ShaftFade(v);
        });
        var dot = Texture("SoftDot", 64, 64, (u, v) =>
        {
            float a = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f);
            return a * a;
        });
        var pool = Texture("Pool", 64, 64, (u, v) => Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.6f) * Mathf.Pow(Mathf.Sin(Mathf.PI * v), 1.6f));
        Additive("SkyShaft", shaft);
        Additive("SkyPool", pool);
        Additive("SkyDust", dot);

        var so = AssetDatabase.LoadAssetAtPath<ObjDataSO>(SoPath); bool fresh = so == null;
        if (fresh) so = ScriptableObject.CreateInstance<ObjDataSO>();
        so.id = Skylights.ItemId; so.objName = "Skylight"; so.cost = Skylights.Price; so.hourlyCost = 0;
        so.category = "Vehicles"; so.GL_Line = "Maintenance"; so.prefab = prefab; so.objHeight = 0.6f;
        so.footprint = new Vector2Int(Skylights.Length, Skylights.Depth);
        so.icon = Icon();
        if (fresh) AssetDatabase.CreateAsset(so, SoPath); else EditorUtility.SetDirty(so);
        var registry = AssetDatabase.LoadAssetAtPath<ObjDataRegistry>(RegistryPath);
        if (!registry.buttonSOs.Contains(so)) { registry.buttonSOs.Add(so); EditorUtility.SetDirty(registry); }
        AssetDatabase.SaveAssets();
        AddToMenu(so);
    }

    static Texture2D Texture(string name, int w, int h, System.Func<float, float, float> alpha)
    {
        var path = Dir + "/" + name + ".png";
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha((x + 0.5f) / w, (y + 0.5f) / h))));
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapMode = TextureWrapMode.Clamp; imp.alphaIsTransparency = true; imp.mipmapEnabled = false;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void Additive(string name, Texture2D tex)
    {
        var path = Dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
    }

    // A flat drawing: a grey frame, four sloped panes and the light coming out of them.
    static Texture2D Icon()
    {
        const int N = 128;
        var path = Dir + "/SkylightIcon.png";
        var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
        for (int x = 0; x < N; x++)
            for (int y = 0; y < N; y++)
            {
                var c = new Color(0, 0, 0, 0);
                if (y < 60 && y > 8 && Mathf.Abs(x - 64) < 34 + (60 - y) * 0.4f) c = new Color(1f, 0.86f, 0.45f, Mathf.Lerp(0.25f, 0.95f, (y - 8) / 52f));
                if (y >= 60 && y < 74 && x >= 16 && x < 112) c = new Color(0.38f, 0.42f, 0.48f);
                float roof = 108f - Mathf.Abs(x - 64) * 0.55f;
                if (y >= 74 && y < roof && x >= 20 && x < 108)
                    c = y > roof - 5 || (x - 20) % 22 < 3 || y < 79 ? new Color(0.55f, 0.6f, 0.66f) : new Color(0.55f, 0.82f, 0.95f);
                t.SetPixel(x, y, c);
            }
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.alphaIsTransparency = true; imp.mipmapEnabled = false;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void AddToMenu(ObjDataSO so)
    {
        var menu = Object.FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
        if (menu == null) { Debug.LogError("[SkylightSetup] No BuildMenuUI in the open scene: open Main.unity and run again."); return; }
        var s = new SerializedObject(menu); var cats = s.FindProperty("categories");
        for (int i = 0; i < cats.arraySize; i++)
        {
            var cat = cats.GetArrayElementAtIndex(i);
            if (cat.FindPropertyRelative("displayName").stringValue != "Vehicles") continue;
            var list = cat.FindPropertyRelative("items");
            for (int k = 0; k < list.arraySize; k++) if (list.GetArrayElementAtIndex(k).objectReferenceValue == so) return;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = so;
            s.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
            return;
        }
        Debug.LogError("[SkylightSetup] No Vehicles list in the build menu.");
    }
}
#endif
