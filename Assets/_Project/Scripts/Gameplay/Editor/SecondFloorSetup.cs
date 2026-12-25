#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Second Floor > Build Pieces (2026-12-24): the deck square, the two stairs, their items and their place in the build menu. Re-runnable, assets are
/// updated in place. Icons: Art/Tools/floor_icons.py and stair_icons.py. Save Main.unity afterwards.
/// </summary>
public static class SecondFloorSetup
{
    const string Dir = "Assets/_Project/Models/SecondFloor", Looks = "Assets/_Project/Resources/SecondFloor";
    const string SoDir = "Assets/_Project/ScriptableObjects/PrefabSOs", RegistryPath = "Assets/_Project/ScriptableObjects/Obj Data Registry.asset";
    const string Icons = "Assets/_Project/Resources/UI/Icons/BuildItemsDrawn";
    const float Cell = 1.325f;

    [MenuItem("Tools/Second Floor/Build Pieces")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(Dir);
        Directory.CreateDirectory(Looks);
        Colour("DeckRail", new Color(0.95f, 0.70f, 0.06f), 0.25f);
        Colour("DeckBeam", new Color(0.24f, 0.27f, 0.32f), 0.2f);
        Deck();
        Industrial();
        Spiral();
        AssetDatabase.SaveAssets();
        Debug.LogWarning("[SecondFloorSetup] Built the second floor pieces.");
    }

    static void Deck()
    {
        var root = new GameObject("SecondFloorDeck");
        root.AddComponent<MeshFilter>().sharedMesh = DeckMesh();
        root.AddComponent<MeshRenderer>().sharedMaterial = DeckMaterial();
        Finish(root, SecondFloorRules.DeckId, "Second Floor Deck", SecondFloorRules.DeckPrice, "item_1002_second_floor_deck", so =>
        {
            so.category = "Floor"; so.GL_Line = "Floor"; so.isFloor = true; so.ignorePlacementRules = true;
            so.footprint = Vector2Int.one; so.objHeight = SecondFloorRules.Thickness;
        }, new Bounds(Vector3.zero, new Vector3(Cell, SecondFloorRules.Thickness, Cell)));
    }

    // ── stairs (Mr Savage's models) ──────────────────────────────────
    // Both are laid out as SecondFloorRules has them at turn 0, with the pivot on the floor in the middle of the root square.
    const float Half = Cell * 0.5f, Rise = SecondFloorRules.Rise, Rail = 1.05f;

    static void Industrial()
    {
        // The landing's open left edge on the exit squares' edge, its far edge on the squares' far edge.
        const float left = -2.5f * Cell, far = 6.5f * Cell;
        var root = Stair("IndustrialStair", "Stairs_Industrial", new Vector3(left + 2.61f, -0.021f, far - 4.58f), 1f);
        float z0 = -0.56f, z1 = 5.87f, a = -0.16f, b = 1.74f, right = left + 5.16f;
        var walk = new Shape();
        const float half = 0.13f;   // half a step: through the middle of the treads, not over their edges
        walk.Quad(new Vector3(a, -half, z0), new Vector3(b, -half, z0), new Vector3(b, Rise - half, z1), new Vector3(a, Rise - half, z1));
        walk.Quad(new Vector3(left, Rise, z1), new Vector3(right, Rise, z1), new Vector3(right, Rise, far), new Vector3(left, Rise, far));
        float mid = 5.5f * Cell;
        var gates = new[]
        {
            Gate(root, new Vector3(left + 0.03f, Rise, z1 + 0.05f), new Vector3(left + 0.03f, Rise, mid)),
            Gate(root, new Vector3(left + 0.03f, Rise, mid), new Vector3(left + 0.03f, Rise, far - 0.05f)),
        };
        FinishStair(root, walk, gates, SecondFloorRules.IndustrialId, "Industrial Stair", "item_1003_industrial_stair",
            new Bounds(new Vector3(Half, 1.4f, 2f * Cell), new Vector3(2f * Cell, 2.8f, 5f * Cell)),
            new Bounds(new Vector3(-0.5f * Cell, Rise, 5.5f * Cell), new Vector3(4f * Cell, 1.6f, 2f * Cell)));
    }

    static void Spiral()
    {
        const float edge = 1.5f * Cell, inner = 0.35f, outer = 1.7f;
        var root = Stair("SpiralStair", "Stairs_Spiral", Vector3.zero, 0.983f);

        // His stair ends in the air: a quarter plate at the top takes people to the deck, railed where the hole is.
        var plate = new GameObject("Plate");
        plate.transform.SetParent(root.transform, false);
        plate.AddComponent<MeshFilter>().sharedMesh = Boxes("SpiralPlate", (new Vector3(0f, Rise - 0.1f, 0f), new Vector3(edge, Rise, edge)));
        plate.AddComponent<MeshRenderer>().sharedMaterial = Colour("StairPlate", new Color(0.86f, 0.88f, 0.90f), 0.3f);
        Gate(root, new Vector3(0.03f, Rise, 0.28f), new Vector3(0.03f, Rise, edge)).name = "Rail";

        // One turn to the left, from the first tread's height to the last one's: a slope through the middle of the treads.
        var walk = new Shape();
        const int steps = 48;
        Vector3 At(int i, float r)
        {
            float turn = i * Mathf.PI * 2f / steps;
            return new Vector3(Mathf.Cos(turn) * r, Mathf.Lerp(0.17f, 4.55f, i / (float)steps), Mathf.Sin(turn) * r);
        }
        for (int i = 0; i < steps; i++) walk.Quad(At(i, inner), At(i, outer), At(i + 1, outer), At(i + 1, inner));
        walk.Quad(new Vector3(0f, Rise, 0f), new Vector3(edge, Rise, 0f), new Vector3(edge, Rise, edge), new Vector3(0f, Rise, edge));
        var gates = new[]
        {
            Gate(root, new Vector3(edge - 0.03f, Rise, 0f), new Vector3(edge - 0.03f, Rise, edge)),
            Gate(root, new Vector3(0f, Rise, edge - 0.03f), new Vector3(edge, Rise, edge - 0.03f)),
        };
        FinishStair(root, walk, gates, SecondFloorRules.SpiralId, "Spiral Stair", "item_1004_spiral_stair",
            new Bounds(new Vector3(0f, 2.9f, 0f), new Vector3(3f * Cell, 5.8f, 3f * Cell)));
    }

    static GameObject Stair(string name, string model, Vector3 at, float tall)
    {
        var root = new GameObject(name);
        var body = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Models/{model}.fbx"), root.transform);
        body.name = "Model";
        body.transform.localPosition = at;
        body.transform.localRotation = Quaternion.identity;
        body.transform.localScale = new Vector3(1f, tall, 1f);
        var paint = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/ScriptableObjects/Materials/AA_LowPolyCommon.mat");
        foreach (var r in body.GetComponentsInChildren<Renderer>())
        {
            var all = r.sharedMaterials;
            for (int i = 0; i < all.Length; i++) all[i] = paint;
            r.sharedMaterials = all;
        }
        return root;
    }

    static void FinishStair(GameObject root, Shape walk, GameObject[] gates, int id, string title, string icon, params Bounds[] clicks)
    {
        var v = walk.V.ToArray();
        var mesh = Save($"{Dir}/{root.name}Walk.asset", v, null, new Vector2[v.Length], walk.T.ToArray());
        for (int i = 1; i < clicks.Length; i++)
        {
            var box = root.AddComponent<BoxCollider>();
            box.isTrigger = true; box.center = clicks[i].center; box.size = clicks[i].size;
        }
        if (!root.TryGetComponent<PlacedObject>(out _)) root.AddComponent<PlacedObject>();
        var stair = root.AddComponent<SecondFloorStair>();
        Ref(stair, "walk", mesh);
        var s = new SerializedObject(stair);
        var list = s.FindProperty("gates");
        list.arraySize = gates.Length;
        for (int i = 0; i < gates.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = gates[i];
        s.ApplyModifiedPropertiesWithoutUndo();
        Finish(root, id, title, SecondFloorRules.StairPrice(id), icon, so =>
        {
            so.category = "Barrier"; so.GL_Line = "Barriers"; so.CanUseStairs = false;   // that flag is the small dock steps, whose climb is hard-coded
            so.customShapeOffsets = SecondFloorRules.StairSquares(id, Vector2Int.zero, 0);
            so.objHeight = 6f;
        }, clicks[0]);
    }

    /// <summary>A piece of yellow railing between two points on the floor up there.</summary>
    static GameObject Gate(GameObject root, Vector3 from, Vector3 to)
    {
        var go = new GameObject("Gate" + root.transform.childCount);
        go.transform.SetParent(root.transform, false);
        const float w = 0.025f;
        var side = new Vector3(w, 0f, w);
        var parts = new System.Collections.Generic.List<(Vector3, Vector3)>();
        foreach (float y in new[] { 0.55f, Rail - w }) parts.Add((from + Vector3.up * (y - w) - side, to + Vector3.up * (y + w) + side));
        foreach (var p in new[] { from, to }) parts.Add((p - side * 1.2f, p + side * 1.2f + Vector3.up * Rail));
        go.AddComponent<MeshFilter>().sharedMesh = Boxes(root.name + go.name, parts.ToArray());
        go.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Looks + "/DeckRail.mat");
        return go;
    }

    static Mesh Boxes(string name, params (Vector3 lo, Vector3 hi)[] boxes)
    {
        var s = new Shape();
        foreach (var (a, b) in boxes)
        {
            Vector3 P(int x, int y, int z) => new(x == 0 ? a.x : b.x, y == 0 ? a.y : b.y, z == 0 ? a.z : b.z);
            s.Face(P(0, 1, 0), P(0, 1, 1), P(1, 1, 1), P(1, 1, 0)); s.Face(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1));
            s.Face(P(0, 0, 0), P(0, 1, 0), P(1, 1, 0), P(1, 0, 0)); s.Face(P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), P(0, 0, 1));
            s.Face(P(0, 0, 1), P(0, 1, 1), P(0, 1, 0), P(0, 0, 0)); s.Face(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1));
        }
        return Save($"{Dir}/{name}.asset", s.V.ToArray(), null, new Vector2[s.V.Count], s.T.ToArray());
    }

    class Shape
    {
        public readonly System.Collections.Generic.List<Vector3> V = new();
        public readonly System.Collections.Generic.List<int> T = new();
        /// <summary>Four corners, clockwise seen from the front.</summary>
        public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = V.Count;
            V.Add(a); V.Add(b); V.Add(c); V.Add(d);
            T.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        /// <summary>Four corners of something to walk on, in either order: it always faces up.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            if (Vector3.Cross(b - a, c - a).y > 0f) Face(a, b, c, d); else Face(a, d, c, b);
        }
    }

    // A slab with its pivot in the middle, as floors are stacked. The picture: the top is the left half, the steel underside the right.
    static Mesh DeckMesh()
    {
        float h = Cell * 0.5f, y = SecondFloorRules.Thickness * 0.5f;
        var v = new Vector3[24]; var uv = new Vector2[24]; var n = new Vector3[24]; var t = new int[36];
        var faces = new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        for (int f = 0; f < 6; f++)
        {
            Vector3 o = faces[f], a = Mathf.Abs(o.y) > 0f ? Vector3.right : Vector3.up, b = Vector3.Cross(o, a);
            for (int i = 0; i < 4; i++)
            {
                float sa = i == 1 || i == 2 ? 1f : -1f, sb = i >= 2 ? 1f : -1f;
                v[f * 4 + i] = Vector3.Scale(o + a * sa + b * sb, new Vector3(h, y, h));
                n[f * 4 + i] = o;
                uv[f * 4 + i] = f == 0 ? new Vector2(0.25f + sa * 0.234f, 0.5f + sb * 0.468f) : new Vector2(0.75f + sa * 0.1f, 0.5f + sb * 0.1f);
            }
            int k = f * 6, q = f * 4;
            t[k] = q; t[k + 1] = q + 1; t[k + 2] = q + 2; t[k + 3] = q; t[k + 4] = q + 2; t[k + 5] = q + 3;
        }
        return Save(Dir + "/SecondFloorDeck.asset", v, n, uv, t);
    }

    static Mesh Save(string path, Vector3[] v, Vector3[] n, Vector2[] uv, int[] t)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh = mesh == null;
        if (fresh) mesh = new Mesh();
        mesh.Clear();
        mesh.name = Path.GetFileNameWithoutExtension(path);
        mesh.vertices = v; mesh.uv = uv; mesh.triangles = t;
        if (n != null) mesh.normals = n; else mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static Material DeckMaterial()
    {
        const int size = 256;
        string png = Dir + "/SecondFloorDeck.png";
        var tex = new Texture2D(size * 2, size, TextureFormat.RGB24, false);
        for (int x = 0; x < size * 2; x++)
            for (int y = 0; y < size; y++)
            {
                if (x >= size) { tex.SetPixel(x, y, new Color(0.30f, 0.33f, 0.38f)); continue; }
                // One board panel a square: a thin dark joint all round, a soft lighter edge, a screw near each corner.
                int edge = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
                float c = 0.60f + (Mathf.PerlinNoise(x * 0.05f, y * 0.05f) - 0.5f) * 0.035f;
                if (edge < 11) c = 0.42f; else if (edge < 14) c += 0.05f;
                float sx = Mathf.Min(x, size - 1 - x) - 28, sy = Mathf.Min(y, size - 1 - y) - 28;
                if (sx * sx + sy * sy < 16f) c = 0.44f;
                tex.SetPixel(x, y, new Color(c, c * 0.985f, c * 0.95f));
            }
        File.WriteAllBytes(png, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(png);
        if (AssetImporter.GetAtPath(png) is TextureImporter ti && ti.anisoLevel != 4) { ti.anisoLevel = 4; ti.maxTextureSize = 512; ti.SaveAndReimport(); }
        var m = Colour("Deck", Color.white, 0.12f);
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
        return m;
    }

    static Material Colour(string name, Color c, float smooth)
    {
        string path = Looks + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>The parts every placeable has, its prefab, its item, its registry line and its card.</summary>
    static void Finish(GameObject root, int id, string title, int cost, string icon, System.Action<ObjDataSO> fill, Bounds click)
    {
        var box = root.AddComponent<BoxCollider>();
        box.isTrigger = true; box.center = click.center; box.size = click.size;
        if (!root.TryGetComponent<PlacedObject>(out var placed)) placed = root.AddComponent<PlacedObject>();
        var building = root.AddComponent<BuildingData>();
        root.AddComponent<BuildingHighlighter>();

        string soPath = $"{SoDir}/{root.name}.asset";
        var so = AssetDatabase.LoadAssetAtPath<ObjDataSO>(soPath);
        bool fresh = so == null;
        if (fresh) so = ScriptableObject.CreateInstance<ObjDataSO>();
        so.id = id; so.objName = title; so.cost = cost; so.hourlyCost = 0; so.pathfindingClear = true; so.navArea = 0;
        so.allowedAgents = AgentType.Human | AgentType.Rat;
        AssetDatabase.ImportAsset($"{Icons}/{icon}.png");
        so.icon = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Icons}/{icon}.png");
        fill(so);
        if (fresh) AssetDatabase.CreateAsset(so, soPath);

        Ref(placed, "data", so);
        Ref(building, "objDataSO", so);
        so.prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/{root.name}.prefab");
        Object.DestroyImmediate(root);
        EditorUtility.SetDirty(so);

        var registry = AssetDatabase.LoadAssetAtPath<ObjDataRegistry>(RegistryPath);
        if (!registry.buttonSOs.Contains(so)) { registry.buttonSOs.Add(so); EditorUtility.SetDirty(registry); }
        AddToMenu(so);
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
        if (menu == null) { Debug.LogError("[SecondFloorSetup] No BuildMenuUI in the open scene: open Main.unity and run again."); return; }
        var s = new SerializedObject(menu);
        var cats = s.FindProperty("categories");
        for (int i = 0; i < cats.arraySize; i++)
        {
            var cat = cats.GetArrayElementAtIndex(i);
            if (cat.FindPropertyRelative("displayName").stringValue != "Offices") continue;
            var list = cat.FindPropertyRelative("items");
            for (int k = 0; k < list.arraySize; k++) if (list.GetArrayElementAtIndex(k).objectReferenceValue == so) return;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = so;
            s.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
            return;
        }
        Debug.LogError("[SecondFloorSetup] No Offices list in the build menu.");
    }
}
#endif
