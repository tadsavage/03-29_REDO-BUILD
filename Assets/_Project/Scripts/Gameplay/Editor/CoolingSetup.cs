#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Cooling > Build Cooling Unit (2026-12-24): the low-poly ammonia unit after Mr Savage's two pictures, its item (id 985) and its place in
/// the build menu. Re-runnable, assets are updated in place. Colours and labels: python Art/Tools/cooling_atlas.py. Save Main.unity afterwards.
/// </summary>
public static class CoolingSetup
{
    const string Dir = "Assets/_Project/Models/Cooling", PrefabPath = "Assets/_Project/Resources/Prefabs/CoolingUnit.prefab";
    const string SoPath = "Assets/_Project/ScriptableObjects/PrefabSOs/CoolingUnit.asset", RegistryPath = "Assets/_Project/ScriptableObjects/Obj Data Registry.asset";

    enum Swatch { Body, Base, Frame, Slat, Gap, Blade, Shroud, Hub, Box, Yellow, Black, PipeYellow, PipeBlue, Post, Inside, White }

    // ── mesh writer: every face has its own corners, so the shading is flat ──────────────────────────────

    class Shape
    {
        readonly List<Vector3> _v = new(); readonly List<Vector2> _uv = new(); readonly List<int> _t = new();

        static Vector2 Uv(Swatch s) => new((((int)s % 8) + 0.5f) / 8f, 1f - (((int)s / 8) + 0.5f) / 8f);

        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f) { (b, c) = (c, b); (ub, uc) = (uc, ub); }
            int n = _v.Count; _v.Add(a); _v.Add(b); _v.Add(c); _uv.Add(ua); _uv.Add(ub); _uv.Add(uc); _t.Add(n); _t.Add(n + 1); _t.Add(n + 2);
        }

        public void Face(Swatch s, Vector3 outward, params Vector3[] ring) { var u = Uv(s); for (int i = 2; i < ring.Length; i++) Tri(ring[0], ring[i - 1], ring[i], u, u, u, outward); }

        /// <summary>A label: corners bottom left, bottom right, top right, top left as read.</summary>
        public void Picture(Rect uv, Vector3 outward, Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl)
        {
            Vector2 a = new(uv.xMin, uv.yMin), b = new(uv.xMax, uv.yMin), c = new(uv.xMax, uv.yMax), d = new(uv.xMin, uv.yMax);
            Tri(bl, br, tr, a, b, c, outward); Tri(bl, tr, tl, a, c, d, outward);
        }

        public void Block(Swatch s, Vector3 min, Vector3 max)
        {
            Vector3 P(int x, int y, int z) => new(x == 0 ? min.x : max.x, y == 0 ? min.y : max.y, z == 0 ? min.z : max.z);
            Face(s, Vector3.left, P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1)); Face(s, Vector3.right, P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1));
            Face(s, Vector3.down, P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1)); Face(s, Vector3.up, P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1));
            Face(s, Vector3.back, P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0)); Face(s, Vector3.forward, P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1));
        }

        static Vector3[] Ring(Vector3 at, Vector3 axis, float radius, int n, float turn)
        {
            var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.forward : Vector3.up).normalized; var up = Vector3.Cross(side, axis).normalized;
            var ring = new Vector3[n];
            for (int i = 0; i < n; i++) { float a = (i + turn) / n * Mathf.PI * 2f; ring[i] = at + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius; }
            return ring;
        }

        public void Pipe(Swatch s, Vector3 from, Vector3 to, float radius, int n, bool caps = true, bool inward = false)
        {
            var axis = (to - from).normalized; Vector3[] a = Ring(from, axis, radius, n, 0.5f), b = Ring(to, axis, radius, n, 0.5f);
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; var mid = (a[i] + a[j]) * 0.5f - from; Face(s, inward ? -mid : mid, a[i], a[j], b[j], b[i]); }
            if (caps) { Face(s, -axis, a); Face(s, axis, b); }
        }

        /// <summary>The flat ring on top of a round shroud.</summary>
        public void Rim(Swatch s, Vector3 at, float outer, float inner, int n)
        {
            Vector3[] a = Ring(at, Vector3.up, outer, n, 0.5f), b = Ring(at, Vector3.up, inner, n, 0.5f);
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; Face(s, Vector3.up, a[i], a[j], b[j], b[i]); }
        }

        public Mesh Save(string name)
        {
            string path = $"{Dir}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = mesh == null;
            if (fresh) mesh = new Mesh();
            mesh.Clear(); mesh.name = name;
            mesh.SetVertices(_v); mesh.SetUVs(0, _uv); mesh.SetTriangles(_t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }

    // ── the unit: 4 x 3 squares (5.3 x 4.0 m), its front toward -Z ───────────────────────────────────────

    const float X = 2.3f, Z0 = -0.72f, Z1 = 1.8f, Top = 2.3f, FanRadius = 0.92f;
    static readonly Vector3 FanA = new(-1.12f, 0f, 0.54f), FanB = new(1.12f, 0f, 0.54f);

    static Mesh Body()
    {
        var m = new Shape();
        foreach (float x in new[] { -X + 0.05f, X - 0.35f })
            foreach (float z in new[] { Z0 + 0.05f, Z1 - 0.35f }) m.Block(Swatch.Base, new Vector3(x, 0f, z), new Vector3(x + 0.3f, 0.22f, z + 0.3f));
        m.Block(Swatch.Base, new Vector3(-X - 0.06f, 0.22f, Z0 - 0.06f), new Vector3(X + 0.06f, 0.48f, Z1 + 0.06f));
        m.Block(Swatch.Body, new Vector3(-X, 0.48f, Z0), new Vector3(X, Top, Z1));

        // Fans: a round shroud with a dark floor, the blades are their own objects.
        foreach (var f in new[] { FanA, FanB })
        {
            var low = f + Vector3.up * Top; var high = f + Vector3.up * (Top + 0.42f);
            m.Pipe(Swatch.Shroud, low, high, FanRadius + 0.13f, 12, caps: false);
            m.Pipe(Swatch.Inside, low, high, FanRadius, 12, caps: false, inward: true);
            m.Rim(Swatch.Slat, high, FanRadius + 0.13f, FanRadius, 12);
            m.Rim(Swatch.Inside, low + Vector3.up * 0.01f, FanRadius, 0.001f, 12);
        }

        // Louvres, front and back.
        foreach (bool front in new[] { true, false })
            foreach (float x in new[] { -1.14f, 1.14f })
            {
                float z = front ? Z0 : Z1, o = front ? -1f : 1f;
                void Slab(Swatch s, float x0, float x1, float y0, float y1, float d0, float d1) =>
                    m.Block(s, new Vector3(x0, y0, Mathf.Min(z + o * d0, z + o * d1)), new Vector3(x1, y1, Mathf.Max(z + o * d0, z + o * d1)));
                Slab(Swatch.Gap, x - 0.86f, x + 0.86f, 1.02f, 2.12f, 0f, 0.015f);
                Slab(Swatch.Frame, x - 0.95f, x + 0.95f, 2.08f, 2.18f, 0f, 0.09f); Slab(Swatch.Frame, x - 0.95f, x + 0.95f, 0.96f, 1.06f, 0f, 0.09f);
                Slab(Swatch.Frame, x - 0.95f, x - 0.85f, 1.06f, 2.08f, 0f, 0.09f); Slab(Swatch.Frame, x + 0.85f, x + 0.95f, 1.06f, 2.08f, 0f, 0.09f);
                for (int i = 0; i < 5; i++)
                {   // a slat leans out at the bottom
                    float y = 1.10f + i * 0.196f; Vector3 A(float px, float py, float d) => new(px, py, z + o * d);
                    float a = x - 0.85f, b = x + 0.85f;
                    m.Face(Swatch.Slat, new Vector3(0f, 0.5f, o), A(a, y, 0.09f), A(b, y, 0.09f), A(b, y + 0.13f, 0.02f), A(a, y + 0.13f, 0.02f));
                    m.Face(Swatch.Gap, Vector3.down, A(a, y, 0.09f), A(b, y, 0.09f), A(b, y, 0.01f), A(a, y, 0.01f));
                }
            }

        // Electric box on the right end, with the sign and two conduits into the roof.
        m.Block(Swatch.Box, new Vector3(X, 0.95f, 0.1f), new Vector3(X + 0.24f, 1.95f, 0.95f));
        m.Block(Swatch.Frame, new Vector3(X + 0.24f, 1.02f, 0.17f), new Vector3(X + 0.262f, 1.88f, 0.88f));
        float sx = X + 0.27f, cz = 0.525f, cy = 1.36f;
        Vector3 S(float z, float y) => new(sx, cy + y, cz + z);
        m.Face(Swatch.Black, Vector3.right, S(-0.31f, -0.17f), S(0.31f, -0.17f), S(0f, 0.37f));
        sx += 0.004f; m.Face(Swatch.Yellow, Vector3.right, S(-0.24f, -0.13f), S(0.24f, -0.13f), S(0f, 0.285f));
        sx += 0.004f; m.Face(Swatch.Black, Vector3.right, S(0.03f, 0.19f), S(-0.07f, 0.02f), S(0.01f, 0.02f)); m.Face(Swatch.Black, Vector3.right, S(-0.03f, -0.10f), S(0.07f, 0.05f), S(-0.01f, 0.05f));
        m.Pipe(Swatch.Post, new Vector3(X + 0.14f, 0f, 0.32f), new Vector3(X + 0.14f, 0.96f, 0.32f), 0.05f, 6); m.Pipe(Swatch.Post, new Vector3(X + 0.14f, 0f, 0.72f), new Vector3(X + 0.14f, 0.96f, 0.72f), 0.05f, 6);

        // Two pipes along the front on brackets: out of the unit at one end, into the roof at the other.
        Run(m, Swatch.PipeYellow, 0.80f, -1.12f, new Rect(0f, 0.5f, 1f, 0.25f)); Run(m, Swatch.PipeBlue, 0.38f, -1.46f, new Rect(0f, 0.25f, 1f, 0.25f));
        foreach (float x in new[] { -1.55f, 1.5f })
        {
            m.Block(Swatch.Post, new Vector3(x - 0.17f, 0f, -1.46f), new Vector3(x + 0.17f, 0.05f, -1.12f));
            m.Block(Swatch.Post, new Vector3(x - 0.05f, 0.05f, -1.34f), new Vector3(x + 0.05f, 0.62f, -1.24f));
            m.Block(Swatch.Post, new Vector3(x - 0.05f, 0.56f, -1.34f), new Vector3(x + 0.05f, 0.62f, -1.0f));
            m.Block(Swatch.Post, new Vector3(x - 0.05f, 0.14f, -1.62f), new Vector3(x + 0.05f, 0.20f, -1.24f));
        }
        return m.Save("CoolingUnitBody");
    }

    static void Run(Shape m, Swatch color, float y, float z, Rect label)
    {
        const float r = 0.17f, right = 2.05f, left = -2.05f;
        m.Pipe(color, new Vector3(left, y, z), new Vector3(right, y, z), r, 6);
        m.Pipe(color, new Vector3(right - r * 0.9f, y, z), new Vector3(right - r * 0.9f, y, Z0 + 0.05f), r * 0.92f, 6);
        m.Pipe(color, new Vector3(left + r * 0.9f, y, z), new Vector3(left + r * 0.9f, 0f, z), r * 0.92f, 6);
        foreach (float x in new[] { left + 0.42f, right - 0.42f }) m.Pipe(Swatch.Post, new Vector3(x - 0.04f, y, z), new Vector3(x + 0.04f, y, z), r + 0.045f, 6);

        // A white sleeve with the word across the front; readable from above because it leans back.
        m.Pipe(Swatch.White, new Vector3(-0.72f, y, z), new Vector3(0.72f, y, z), r + 0.03f, 6);
        float h = r + 0.05f;
        Vector3 L(float x, float up, float d) => new(x, y + up, z - d);
        m.Picture(label, new Vector3(0f, 0.6f, -1f), L(-0.68f, -0.06f, h + 0.02f), L(0.68f, -0.06f, h + 0.02f), L(0.68f, 0.25f, h * 0.55f), L(-0.68f, 0.25f, h * 0.55f));
        m.Face(Swatch.White, Vector3.forward, L(-0.72f, -0.08f, h), L(0.72f, -0.08f, h), L(0.72f, 0.27f, h * 0.5f), L(-0.72f, 0.27f, h * 0.5f));
    }

    static Mesh Fan()
    {
        var m = new Shape();
        m.Pipe(Swatch.Hub, new Vector3(0f, -0.09f, 0f), new Vector3(0f, 0.09f, 0f), 0.17f, 8);
        for (int i = 0; i < 5; i++)
        {
            var q = Quaternion.Euler(0f, i * 72f, 0f);
            Vector3 a = q * new Vector3(-0.09f, 0.05f, 0.12f), b = q * new Vector3(0.09f, -0.05f, 0.12f), c = q * new Vector3(0.27f, -0.08f, 0.85f), d = q * new Vector3(-0.17f, 0.08f, 0.85f);
            m.Face(Swatch.Slat, Vector3.up, a, b, c, d); m.Face(Swatch.Blade, Vector3.down, a, b, c, d);
        }
        return m.Save("CoolingUnitFan");
    }

    // ── assets ───────────────────────────────────────────────────────────────────────────────────────────

    [MenuItem("Tools/Cooling/Build Cooling Unit")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(Dir);
        var mat = Material();
        var root = new GameObject("CoolingUnit");
        Part(root.transform, "Body", Body(), mat, Vector3.zero);
        var fan = Fan();
        Part(root.transform, "FanA", fan, mat, FanA + Vector3.up * (Top + 0.24f)); Part(root.transform, "FanB", fan, mat, FanB + Vector3.up * (Top + 0.24f));
        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        var so = AssetDatabase.LoadAssetAtPath<ObjDataSO>(SoPath); bool fresh = so == null;
        if (fresh) so = ScriptableObject.CreateInstance<ObjDataSO>();
        so.id = CoolingRules.ItemId; so.objName = "Cooling Unit"; so.cost = CoolingRules.Price; so.hourlyCost = 0;
        so.category = "Vehicles"; so.GL_Line = "Maintenance"; so.prefab = prefab; so.footprint = new Vector2Int(CoolingRules.Length, CoolingRules.Depth); so.objHeight = 2.7f;
        if (fresh) AssetDatabase.CreateAsset(so, SoPath); else EditorUtility.SetDirty(so);
        var registry = AssetDatabase.LoadAssetAtPath<ObjDataRegistry>(RegistryPath);
        if (!registry.buttonSOs.Contains(so)) { registry.buttonSOs.Add(so); EditorUtility.SetDirty(registry); }
        AssetDatabase.SaveAssets();
        AddToMenu(so);
    }

    static void Part(Transform root, string name, Mesh mesh, Material mat, Vector3 at)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = 2 };
        go.transform.SetParent(root, false); go.transform.localPosition = at;
        go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    static Material Material()
    {
        string tex = Dir + "/CoolingAtlas.png", path = Dir + "/CoolingUnit.mat";
        AssetDatabase.ImportAsset(tex);
        if (AssetImporter.GetAtPath(tex) is TextureImporter ti && (ti.anisoLevel != 4 || ti.textureCompression != TextureImporterCompression.CompressedHQ))
        { ti.anisoLevel = 4; ti.maxTextureSize = 512; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport(); }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); mat.SetFloat("_Smoothness", 0.12f); mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void AddToMenu(ObjDataSO so)
    {
        var menu = Object.FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
        if (menu == null) { Debug.LogError("[CoolingSetup] No BuildMenuUI in the open scene: open Main.unity and run again."); return; }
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
        Debug.LogError("[CoolingSetup] No Vehicles list in the build menu.");
    }
}
#endif
