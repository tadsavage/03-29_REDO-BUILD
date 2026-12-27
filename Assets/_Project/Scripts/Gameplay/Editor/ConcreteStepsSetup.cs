#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Grounds 2.0 > Build Concrete Steps (2026-12-27): mesh, walking surface, material, icon, prefab and item (id 1019) of the concrete steps,
/// and their place in the Barriers list beside the Exit Stairs. Re-runnable. Run it with Main.unity open and save the scene afterwards.
/// </summary>
public static class ConcreteStepsSetup
{
    const string Dir = "Assets/_Project/Models/ConcreteSteps", SoPath = "Assets/_Project/ScriptableObjects/PrefabSOs/ConcreteSteps.asset";
    const string RegistryPath = "Assets/_Project/ScriptableObjects/Obj Data Registry.asset";
    const string IconPath = "Assets/_Project/Resources/UI/Icons/BuildItemsDrawn/item_1019_concrete_steps.png";
    const float Cell = ConcreteSteps.Cell, Rise = ConcreteSteps.Rise, Half = Cell * 0.5f, Low = -1.5f * Cell, Bevel = 0.025f;
    const int Steps = ConcreteSteps.Steps;
    const float Tread = 2f * Cell / Steps, Riser = Rise / Steps;

    [MenuItem("Tools/Grounds 2.0/Build Concrete Steps")]
    public static void BuildAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[ConcreteStepsSetup] Stop Play mode first."); return; }
        Directory.CreateDirectory(Dir);
        var root = new GameObject("ConcreteSteps");
        root.AddComponent<MeshFilter>().sharedMesh = Body();
        root.AddComponent<MeshRenderer>().sharedMaterial = Concrete();
        var box = root.AddComponent<BoxCollider>();
        box.isTrigger = true; box.center = new Vector3(0f, Rise * 0.5f, -Half); box.size = new Vector3(Cell, Rise, 2f * Cell);
        var placed = root.AddComponent<PlacedObject>();
        var building = root.AddComponent<BuildingData>();
        root.AddComponent<BuildingHighlighter>();
        Ref(root.AddComponent<ConcreteSteps>(), "walk", Walk());

        var so = AssetDatabase.LoadAssetAtPath<ObjDataSO>(SoPath);
        bool fresh = so == null;
        if (fresh) so = ScriptableObject.CreateInstance<ObjDataSO>();
        so.id = 1019; so.objName = "Concrete Steps"; so.cost = 1200; so.hourlyCost = 0; so.category = "Barrier"; so.GL_Line = "Barriers";
        so.pathfindingClear = true; so.navArea = 0; so.allowedAgents = AgentType.Human | AgentType.Rat;
        so.CanUseStairs = false;   // that flag is the metal exit stairs, whose climb is hard-coded
        so.objHeight = Rise; so.footprint = new Vector2Int(1, 2);
        so.customShapeOffsets = new[] { new Vector2Int(0, 0), new Vector2Int(0, -1) };
        so.icon = Icon(root);
        if (fresh) AssetDatabase.CreateAsset(so, SoPath);
        Ref(placed, "data", so);
        Ref(building, "objDataSO", so);
        so.prefab = PrefabUtility.SaveAsPrefabAsset(root, Dir + "/ConcreteSteps.prefab");
        Object.DestroyImmediate(root);
        EditorUtility.SetDirty(so);

        var registry = AssetDatabase.LoadAssetAtPath<ObjDataRegistry>(RegistryPath);
        if (!registry.buttonSOs.Contains(so)) { registry.buttonSOs.Add(so); EditorUtility.SetDirty(registry); }
        AssetDatabase.SaveAssets();
        AddToMenu(so);
    }

    // ── shapes ───────────────────────────────────────────────────────────────────────────────────────

    static readonly List<Vector3> V = new(); static readonly List<Vector2> U = new(); static readonly List<int> T = new();

    /// <summary>Four corners in order round the face; it is turned to look along <paramref name="outward"/>. Texture: one picture every 2 m.</summary>
    static void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
    {
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f) (b, d) = (d, b);
        int i = V.Count;
        foreach (var p in new[] { a, b, c, d })
        {
            V.Add(p);
            U.Add((Mathf.Abs(outward.x) > 0.5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y + p.z)) * 0.5f);
        }
        T.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
    }

    static Mesh Body()
    {
        V.Clear(); U.Clear(); T.Clear();
        for (int k = 0; k < Steps; k++)
        {
            float z0 = Low + k * Tread, z1 = z0 + Tread, y0 = k * Riser, y1 = y0 + Riser;
            Vector3 L(float y, float z) => new(-Half, y, z);
            Vector3 R(float y, float z) => new(Half, y, z);
            Face(L(y0, z0), L(y1 - Bevel, z0), R(y1 - Bevel, z0), R(y0, z0), Vector3.back);
            Face(L(y1 - Bevel, z0), L(y1, z0 + Bevel), R(y1, z0 + Bevel), R(y1 - Bevel, z0), new Vector3(0f, 0.7f, -0.7f));
            Face(L(y1, z0 + Bevel), L(y1, z1), R(y1, z1), R(y1, z0 + Bevel), Vector3.up);
            foreach (float x in new[] { -Half, Half })
            {
                var o = new Vector3(Mathf.Sign(x), 0f, 0f);
                Face(new(x, 0f, z0), new(x, y1 - Bevel, z0), new(x, y1 - Bevel, z1), new(x, 0f, z1), o);
                Face(new(x, y1 - Bevel, z0), new(x, y1, z0 + Bevel), new(x, y1, z1), new(x, y1 - Bevel, z1), o);
            }
        }
        Face(new(-Half, 0f, Half), new(-Half, Rise, Half), new(Half, Rise, Half), new(Half, 0f, Half), Vector3.forward);
        return Save("ConcreteStepsBody");
    }

    /// <summary>What people walk on: a ramp through the middle of the treads, level over the top one.</summary>
    static Mesh Walk()
    {
        V.Clear(); U.Clear(); T.Clear();
        float bottom = Riser * 0.5f, z = Half - Tread * 0.5f, end = Half + 0.05f;
        Face(new(-Half, bottom, Low), new(-Half, Rise, z), new(Half, Rise, z), new(Half, bottom, Low), Vector3.up);
        Face(new(-Half, Rise, z), new(-Half, Rise, end), new(Half, Rise, end), new(Half, Rise, z), Vector3.up);
        return Save("ConcreteStepsWalk");
    }

    static Mesh Save(string name)
    {
        string path = $"{Dir}/{name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh = mesh == null;
        if (fresh) mesh = new Mesh();
        mesh.Clear();
        mesh.name = name;
        mesh.SetVertices(V); mesh.SetUVs(0, U); mesh.SetTriangles(T, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>Poured concrete: fine grain, soft stains, a few pin holes. Tiles, so flights side by side match.</summary>
    static Material Concrete()
    {
        const int N = 256;
        string png = Dir + "/ConcreteSteps.png", mat = Dir + "/ConcreteSteps.mat";
        var tex = new Texture2D(N, N, TextureFormat.RGB24, false);
        var rnd = new System.Random(7);
        float Cloud(int x, int y, int f)   // value noise that wraps at the picture's edge
        {
            float H(int i, int j) { int n = ((i % f + f) % f) * 374761 + ((j % f + f) % f) * 668265 + f * 9176; n = (n ^ (n >> 13)) * 1274126177; return ((n ^ (n >> 16)) & 1023) / 1023f; }
            float u = x * f / (float)N, v = y * f / (float)N; int i0 = (int)u, j0 = (int)v;
            float a = Mathf.SmoothStep(0f, 1f, u - i0), b = Mathf.SmoothStep(0f, 1f, v - j0);
            return Mathf.Lerp(Mathf.Lerp(H(i0, j0), H(i0 + 1, j0), a), Mathf.Lerp(H(i0, j0 + 1), H(i0 + 1, j0 + 1), a), b) - 0.5f;
        }
        for (int x = 0; x < N; x++)
            for (int y = 0; y < N; y++)
            {
                float c = 0.60f + Cloud(x, y, 4) * 0.07f + Cloud(x, y, 13) * 0.05f + ((float)rnd.NextDouble() - 0.5f) * 0.035f;
                if (rnd.Next(900) == 0) c -= 0.14f;
                tex.SetPixel(x, y, new Color(c, c * 0.985f, c * 0.95f));
            }
        File.WriteAllBytes(png, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(png);
        var m = AssetDatabase.LoadAssetAtPath<Material>(mat);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, mat); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
        m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.1f); m.SetFloat("_Metallic", 0f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ── icon, item, menu ─────────────────────────────────────────────────────────────────────────────

    /// <summary>A photo of the steps from the front corner, with a clear background.</summary>
    static Texture2D Icon(GameObject steps)
    {
        const int N = 256;
        var home = steps.transform.position;
        steps.transform.position = new Vector3(0f, 900f, 0f);
        var sun = new GameObject("__IconLight").AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.1f; sun.shadows = LightShadows.None; sun.transform.rotation = Quaternion.Euler(55f, 25f, 0f);
        var cam = new GameObject("__IconCam").AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 1.5f; cam.aspect = 1f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 60f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.transform.rotation = Quaternion.Euler(30f, 40f, 0f);
        cam.transform.position = steps.GetComponent<Renderer>().bounds.center - cam.transform.forward * 20f;
        var rt = new RenderTexture(N, N, 24); cam.targetTexture = rt;
        var shot = new Texture2D(N, N, TextureFormat.RGBA32, false);
        Color[] Shoot(Color back)
        {
            cam.backgroundColor = back; cam.Render(); RenderTexture.active = rt;
            shot.ReadPixels(new Rect(0, 0, N, N), 0, 0); RenderTexture.active = null;
            return shot.GetPixels();
        }
        var px = Shoot(Color.magenta); var other = Shoot(Color.green);   // what changes with the background is background
        for (int i = 0; i < px.Length; i++)
            if (Mathf.Abs(px[i].r - other[i].r) + Mathf.Abs(px[i].g - other[i].g) > 0.2f) px[i] = Color.clear;
            else px[i] = new Color(Mathf.Pow(px[i].r, 0.6f), Mathf.Pow(px[i].g, 0.6f), Mathf.Pow(px[i].b, 0.6f));   // lifted, to stand out on the dark card
        shot.SetPixels(px);
        File.WriteAllBytes(IconPath, shot.EncodeToPNG());
        cam.targetTexture = null; rt.Release();
        Object.DestroyImmediate(rt); Object.DestroyImmediate(shot); Object.DestroyImmediate(cam.gameObject); Object.DestroyImmediate(sun.gameObject);
        steps.transform.position = home;
        AssetDatabase.ImportAsset(IconPath);
        var imp = (TextureImporter)AssetImporter.GetAtPath(IconPath);
        imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
    }

    static void Ref(Object on, string field, Object value)
    {
        var s = new SerializedObject(on);
        s.FindProperty(field).objectReferenceValue = value;
        s.ApplyModifiedPropertiesWithoutUndo();
    }

    static void AddToMenu(ObjDataSO so)
    {
        var menu = Object.FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
        if (menu == null) { Debug.LogError("[ConcreteStepsSetup] No BuildMenuUI in the open scene: open Main.unity and run again."); return; }
        var s = new SerializedObject(menu); var cats = s.FindProperty("categories");
        for (int i = 0; i < cats.arraySize; i++)
        {
            var list = cats.GetArrayElementAtIndex(i).FindPropertyRelative("items");
            int after = -1;
            for (int k = 0; k < list.arraySize; k++)
            {
                var item = list.GetArrayElementAtIndex(k).objectReferenceValue as ObjDataSO;
                if (item == so) return;
                if (item != null && item.id == 65) after = k;   // the exit stairs
            }
            if (after < 0) continue;
            list.InsertArrayElementAtIndex(after + 1);
            list.GetArrayElementAtIndex(after + 1).objectReferenceValue = so;
            s.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
            return;
        }
        Debug.LogError("[ConcreteStepsSetup] No list with the Exit Stairs in the build menu.");
    }
}
#endif
