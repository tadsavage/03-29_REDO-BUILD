#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tools > Skylights > Build Skylights (2026-12-24): the three low-poly skylights, their items (ids 1002-1004) and places in the build menu, and the
/// materials of the roof's shade and the light beams. Re-runnable, assets are updated in place. Save Main.unity afterwards.
/// </summary>
public static class SkylightSetup
{
    const string Dir = "Assets/_Project/Models/Skylights", Prefabs = "Assets/_Project/Resources/Prefabs", Light = "Assets/_Project/Resources/Light";
    const string Items = "Assets/_Project/ScriptableObjects/PrefabSOs", RegistryPath = "Assets/_Project/ScriptableObjects/Obj Data Registry.asset";
    const float Cell = 1.325f, Curb = 0.30f, Sink = 0.28f;

    class Shape
    {
        readonly List<Vector3> _v = new(); readonly List<int> _t = new();

        /// <summary>Its own corners per face, so the shading is flat; turned to look <paramref name="outward"/>.</summary>
        public void Face(Vector3 outward, params Vector3[] ring)
        {
            for (int i = 2; i < ring.Length; i++)
            {
                Vector3 a = ring[0], b = ring[i - 1], c = ring[i];
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-10f) continue;
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f) (b, c) = (c, b);
                int n = _v.Count; _v.Add(a); _v.Add(b); _v.Add(c); _t.Add(n); _t.Add(n + 1); _t.Add(n + 2);
            }
        }

        /// <summary>A square bar from a to b.</summary>
        public void Bar(Vector3 a, Vector3 b, float width, float height)
        {
            var dir = (b - a).normalized; var side = Vector3.Cross(Vector3.up, dir).normalized * (width * 0.5f); var up = Vector3.up * (height * 0.5f);
            Face(Vector3.up, a - side + up, a + side + up, b + side + up, b - side + up); Face(Vector3.down, a - side - up, a + side - up, b + side - up, b - side - up);
            Face(side, a + side - up, a + side + up, b + side + up, b + side - up); Face(-side, a - side - up, a - side + up, b - side + up, b - side - up);
            Face(-dir, a - side - up, a + side - up, a + side + up, a - side + up); Face(dir, b - side - up, b + side - up, b + side + up, b - side + up);
        }

        public Mesh Save(string name)
        {
            string path = $"{Dir}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = mesh == null;
            if (fresh) mesh = new Mesh();
            mesh.Clear(); mesh.name = name;
            mesh.SetVertices(_v); mesh.SetTriangles(_t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }

    // ── the shape: a curb round the hole, bars and a faceted dome of glass ───────────────────────────────

    static (Mesh frame, Mesh glass) Model(SkylightSize size)
    {
        var q = SkylightRules.Squares(size);
        float hx = q.x * Cell * 0.5f - 0.02f, hz = q.y * Cell * 0.5f - 0.02f, t = SkylightRules.FrameWidth - 0.02f, rise = 0.20f + 0.13f * Mathf.Min(q.x, q.y);
        var frame = new Shape(); var glass = new Shape();
        foreach (int s in new[] { -1, 1 })
        {   // inside of the curb goes down through the deck, so the edge of the hole is never seen
            float y = (Curb - Sink) * 0.5f, h = Curb + Sink;
            frame.Bar(new Vector3(-hx, y, s * (hz - t * 0.5f)), new Vector3(hx, y, s * (hz - t * 0.5f)), t, h);
            frame.Bar(new Vector3(s * (hx - t * 0.5f), y, -hz + t), new Vector3(s * (hx - t * 0.5f), y, hz - t), t, h);
        }

        float ix = hx - t, iz = hz - t; int nx = q.x * 2, nz = q.y * 2;
        Vector3 P(int i, int k)
        {
            float u = i * 2f / nx - 1f, v = k * 2f / nz - 1f;
            return new Vector3(u * ix, Curb - 0.03f + rise * (1f - u * u * u * u) * (1f - v * v * v * v), v * iz);
        }
        for (int i = 0; i < nx; i++)
            for (int k = 0; k < nz; k++)
            {
                glass.Face(Vector3.up, P(i, k), P(i, k + 1), P(i + 1, k + 1)); glass.Face(Vector3.up, P(i, k), P(i + 1, k + 1), P(i + 1, k));
            }
        // Bars on the glass, one per square; the small one is a single pane.
        for (int i = 2; i < nx; i += 2) for (int k = 0; k < nz; k++) frame.Bar(P(i, k), P(i, k + 1), 0.055f, 0.07f);
        for (int k = 2; k < nz; k += 2) for (int i = 0; i < nx; i++) frame.Bar(P(i, k), P(i + 1, k), 0.055f, 0.07f);
        return (frame.Save($"Skylight{size}Frame"), glass.Save($"Skylight{size}Glass"));
    }

    [MenuItem("Tools/Skylights/Build Skylights")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(Dir); Directory.CreateDirectory(Light);
        var frameMat = Mat($"{Dir}/SkylightFrame.mat", "Universal Render Pipeline/Lit", m => { m.SetColor("_BaseColor", new Color(0.80f, 0.83f, 0.86f)); m.SetFloat("_Smoothness", 0.25f); });
        string glassPath = $"{Dir}/SkylightGlass.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(glassPath) == null) AssetDatabase.CopyAsset("Assets/_Project/ScriptableObjects/Materials/AA_GS_Glass_BlueGray.mat", glassPath);
        var glassMat = AssetDatabase.LoadAssetAtPath<Material>(glassPath);
        glassMat.SetColor("_BaseColor", new Color(0.66f, 0.86f, 0.98f, 0.38f)); EditorUtility.SetDirty(glassMat);

        Mat($"{Light}/SunShade.mat", "Universal Render Pipeline/Lit", m => { m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; });
        Mat($"{Light}/LightShaft.mat", "Warehouse/LightShaft", m => { m.SetFloat("_Density", 0.11f); m.SetFloat("_Patch", 0.22f); });
        var dot = Dot();
        Mat($"{Light}/BeamDust.mat", "Universal Render Pipeline/Particles/Unlit", m =>
        {
            m.SetTexture("_BaseMap", dot); m.SetColor("_BaseColor", new Color(2.2f, 1.9f, 1.4f, 1f)); m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.Zero); m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3045;
        });

        var registry = AssetDatabase.LoadAssetAtPath<ObjDataRegistry>(RegistryPath);
        var made = new List<ObjDataSO>();
        foreach (var size in SkylightRules.All)
        {
            var (frame, glass) = Model(size);
            var root = new GameObject("Skylight" + size);
            Part(root.transform, "Frame", frame, frameMat, true); Part(root.transform, "Glass", glass, glassMat, false);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/Skylight{size}.prefab");
            Object.DestroyImmediate(root);

            string path = $"{Items}/Skylight{size}.asset";
            var so = AssetDatabase.LoadAssetAtPath<ObjDataSO>(path); bool fresh = so == null;
            if (fresh) so = ScriptableObject.CreateInstance<ObjDataSO>();
            so.id = SkylightRules.ItemId(size); so.objName = SkylightRules.Name(size); so.cost = SkylightRules.Price(size); so.hourlyCost = 0;
            so.category = "Roof"; so.GL_Line = "Walls"; so.prefab = prefab; so.footprint = SkylightRules.Squares(size); so.objHeight = 1f;
            if (fresh) AssetDatabase.CreateAsset(so, path); else EditorUtility.SetDirty(so);
            if (!registry.buttonSOs.Contains(so)) { registry.buttonSOs.Add(so); EditorUtility.SetDirty(registry); }
            made.Add(so);
        }
        AssetDatabase.SaveAssets();
        AddToMenu(made);
    }

    static void Part(Transform root, string name, Mesh mesh, Material mat, bool shadow)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = 2 };
        go.transform.SetParent(root, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
    }

    static Material Mat(string path, string shader, System.Action<Material> set)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
        set(m); EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D Dot()
    {
        string path = $"{Light}/BeamDot.png";
        if (!File.Exists(path))
        {
            const int n = 32; var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int x = 0; x < n; x++) for (int y = 0; y < n; y++)
            {
                float d = new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f, a = Mathf.Clamp01(1f - d);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void AddToMenu(List<ObjDataSO> made)
    {
        var menu = Object.FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
        if (menu == null) { Debug.LogError("[SkylightSetup] No BuildMenuUI in the open scene: open Main.unity and run again."); return; }
        var s = new SerializedObject(menu); var cats = s.FindProperty("categories");
        for (int i = 0; i < cats.arraySize; i++)
        {
            var cat = cats.GetArrayElementAtIndex(i);
            if (cat.FindPropertyRelative("displayName").stringValue != "Walls") continue;
            var list = cat.FindPropertyRelative("items"); bool changed = false;
            foreach (var so in made)
            {
                bool known = false;
                for (int k = 0; k < list.arraySize; k++) known |= list.GetArrayElementAtIndex(k).objectReferenceValue == so;
                if (known) continue;
                list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = so; changed = true;
            }
            if (changed) { s.ApplyModifiedProperties(); EditorSceneManager.MarkSceneDirty(menu.gameObject.scene); }
            return;
        }
        Debug.LogError("[SkylightSetup] No Walls list in the build menu.");
    }
}
#endif
