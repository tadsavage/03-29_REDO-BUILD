using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GameCore.Gameplay.Cases;
using GameCore.Inventory;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Tools > Cases > Rebuild All Cases: paints every item's case into one shared texture and puts it on the
/// existing case prefabs. Sizes, prefab links and saves are not touched. Cases with a texture of their own
/// (made in the item creator) are left alone.</summary>
public static class CaseArtBuilder
{
    private const string Dir = "Assets/_Project/Resources/Cases/";
    private const string TexPath = Dir + "CaseAtlas.png", MatPath = Dir + "CaseAtlas.mat";
    private const string MeshDir = "Assets/_Project/Prefabs/Inventory/Cases/Meshes/";
    private const int Size = 4096, Pad = 8;
    private const float MaxPpm = 1250f, TopShare = .72f;

    private sealed class Job
    {
        public bool Loose;
        public string Prefab, MeshPath; public Vector3 Bounds; public CaseLook Look; public CaseRaster Icon;
        public readonly RectInt[] At = new RectInt[3];
        public (float w, float h) Panel(int i) => i == 0 ? (Bounds.z, Bounds.y) : i == 1 ? (Bounds.x, Bounds.y) : (Bounds.x * TopShare, Bounds.z * TopShare);
    }

    // the loose cases of the build menu: (prefab, what is printed on it, colour)
    private const string LooseDir = "Assets/_Project/Prefabs/Inventory/";
    private static readonly (string file, string text, string colour)[] Loose =
    {
        ("Cs_Lrg_Brn", "BIG STUFF", "Brn"), ("Cs_Med_Brn", "MYSTERY GOODS", "Brn"), ("Cs_Med_Wht", "SPARE PARTS", "Wht"),
        ("Cs_Reg_Brn", "SAVAGE FOODS", "Brn"), ("Cs_Sml_DkBrn", "SMALL STUFF", "DkBrn"), ("Cs_Sqr_Brn", "ODDS & ENDS", "Brn"),
    };

    [MenuItem("Tools/Cases/Rebuild All Cases")]
    public static void RebuildAll() => Debug.LogWarning(Rebuild(true));

    /// <summary>Paints the texture; with <paramref name="apply"/> also changes the prefabs.</summary>
    public static string Rebuild(bool apply)
    {
        ImportStamps();
        var kit = CaseStamps.Load();
        if (kit == null) return "CaseStamps is missing: run Art/Tools/case_stamps.py first.";

        var jobs = new List<Job>(); var seen = new HashSet<string>(); int own = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:SkuData").OrderBy(g => AssetDatabase.GUIDToAssetPath(g)))
        {
            var sku = AssetDatabase.LoadAssetAtPath<SkuData>(AssetDatabase.GUIDToAssetPath(guid));
            if (sku != null && sku.Prefab == null && apply) LinkPrefab(sku);
            string path = sku != null ? AssetDatabase.GetAssetPath(sku.Prefab) : null;
            if (string.IsNullOrEmpty(path) || !path.Contains("/Cases/") || !seen.Add(path)) continue;
            var mesh = sku.Prefab.GetComponent<MeshFilter>()?.sharedMesh;
            var mat = sku.Prefab.GetComponent<MeshRenderer>()?.sharedMaterial;
            if (mesh == null) continue;
            if (mat != null && mat.name.EndsWith("_Own")) { own++; continue; }
            var job = new Job { Prefab = path, Bounds = mesh.bounds.size, MeshPath = AssetDatabase.GetAssetPath(mesh), Look = CaseLook.For(sku.ItemNumber, sku.ItemDescription, sku.CaseWeight) };
            if (!job.MeshPath.StartsWith(MeshDir)) job.MeshPath = MeshDir + Path.GetFileNameWithoutExtension(path) + "_Mesh.asset";
            if (sku.Icon != null) { job.Icon = CaseRaster.Read(sku.Icon.texture).Trim(); job.Look.TakeAccent(job.Icon); }
            jobs.Add(job);
        }

        for (int i = 0; i < Loose.Length; i++)
        {
            string path = LooseDir + Loose[i].file + ".prefab";
            var mesh = AssetDatabase.LoadAssetAtPath<GameObject>(path)?.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null) continue;
            jobs.Add(new Job { Loose = true, Prefab = path, Bounds = mesh.bounds.size, MeshPath = MeshDir + Loose[i].file + "_Mesh.asset", Look = CaseLook.ForLoose(700100 + i, Loose[i].text, Loose[i].colour) });
        }

        float lo = 100f, hi = MaxPpm;
        for (int k = 0; k < 14; k++) { float mid = (lo + hi) / 2f; if (Pack(jobs, mid)) lo = mid; else hi = mid; }
        if (Pack(jobs, hi)) lo = hi; else Pack(jobs, lo);

        var px = new Color32[Size * Size];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(178, 138, 94, 26);
        Parallel.ForEach(jobs, j =>
        {
            for (int i = 0; i < 3; i++)
            {
                var c = Paint(j, i, kit, lo); var r = j.At[i];
                c.CopyTo(px, Size, r.x, r.y, Pad);
            }
        });
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        File.WriteAllBytes(TexPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(TexPath, ImportAssetOptions.ForceSynchronousImport);
        var imp = (TextureImporter)AssetImporter.GetAtPath(TexPath);
        if (imp.anisoLevel != 8)                // first time only: a second import of this size takes many seconds
        {
        imp.maxTextureSize = Size; imp.mipmapEnabled = true; imp.mipMapsPreserveCoverage = false; imp.anisoLevel = 8;
        imp.alphaSource = TextureImporterAlphaSource.FromInput; imp.alphaIsTransparency = false; imp.isReadable = false;
        imp.wrapMode = TextureWrapMode.Clamp; imp.filterMode = FilterMode.Trilinear; imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.SaveAndReimport();
        }

        var shared = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (shared == null) { shared = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial); AssetDatabase.CreateAsset(shared, MatPath); }
        CaseModel.SetUp(shared, AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath));
        EditorUtility.SetDirty(shared);

        if (apply) { foreach (var j in jobs) Apply(j, shared); ApplyLoadedPallet(shared); }
        AssetDatabase.SaveAssets();
        return $"{jobs.Count} cases painted at {lo:0} pixels per metre, {jobs.Count(j => !j.Loose && j.Look.IsTan)} of {jobs.Count(j => !j.Loose)} items tan; {own} player-made left alone.";
    }

    private static CaseCanvas Paint(Job j, int panel, CaseStamps kit, float ppm) =>
        panel == 0 ? CaseArt.PaintXSide(j.Look, j.Icon, kit, j.Bounds, ppm)
        : panel == 1 ? CaseArt.PaintZSide(j.Look, j.Icon, kit, j.Bounds, ppm)
        : CaseArt.PaintTop(j.Look, j.Icon, kit, j.Bounds, ppm * TopShare);

    private static bool Pack(List<Job> jobs, float ppm)
    {
        var all = new List<(Job j, int i, int w, int h)>();
        foreach (var j in jobs)
            for (int i = 0; i < 3; i++) { var (w, h) = j.Panel(i); all.Add((j, i, Mathf.RoundToInt(w * ppm) + 1, Mathf.RoundToInt(h * ppm) + 1)); }
        int x = 0, y = 0, row = 0;
        foreach (var p in all.OrderByDescending(p => p.h).ThenByDescending(p => p.w))
        {
            int w = p.w + Pad * 2, h = p.h + Pad * 2;
            if (x + w > Size) { x = 0; y += row; row = 0; }
            if (row == 0) row = h;
            if (y + h > Size) return false;
            p.j.At[p.i] = new RectInt(x + Pad, y + Pad, Mathf.Max(8, Mathf.RoundToInt(p.j.Panel(p.i).w * ppm)), Mathf.Max(8, Mathf.RoundToInt(p.j.Panel(p.i).h * ppm)));
            x += w;
        }
        return true;
    }

    private static void Apply(Job j, Material shared)
    {
        Rect R(int i) => new((float)j.At[i].x / Size, (float)j.At[i].y / Size, (float)j.At[i].width / Size, (float)j.At[i].height / Size);
        var made = CaseModel.BuildMesh(j.Bounds, R(0), R(1), R(2));
        var asset = AssetDatabase.LoadAssetAtPath<Mesh>(j.MeshPath);
        if (asset == null) { AssetDatabase.CreateAsset(made, j.MeshPath); asset = made; }
        else { string n = asset.name; EditorUtility.CopySerialized(made, asset); asset.name = n; EditorUtility.SetDirty(asset); Object.DestroyImmediate(made); }

        var root = PrefabUtility.LoadPrefabContents(j.Prefab);
        if (!j.Loose) for (int i = root.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
        root.GetComponent<MeshFilter>().sharedMesh = asset;
        root.GetComponent<MeshRenderer>().sharedMaterials = new[] { shared };
        PrefabUtility.SaveAsPrefabAsset(root, j.Prefab);
        PrefabUtility.UnloadPrefabContents(root);
    }

    /// <summary>The ready-made pallet in the build menu is stacked with the regular loose case.</summary>
    private static void ApplyLoadedPallet(Material shared)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "Cs_Reg_Brn_Mesh.asset");
        if (mesh == null) return;
        var root = PrefabUtility.LoadPrefabContents(LooseDir + "LoadedPlt.prefab");
        foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.gameObject == root || !f.name.StartsWith("Case") || f.sharedMesh == null || (f.sharedMesh.bounds.size - mesh.bounds.size).magnitude > .002f) continue;
            f.sharedMesh = mesh; f.GetComponent<MeshRenderer>().sharedMaterials = new[] { shared };
        }
        PrefabUtility.SaveAsPrefabAsset(root, LooseDir + "LoadedPlt.prefab");
        PrefabUtility.UnloadPrefabContents(root);
    }

    /// <summary>An item without a case: find its case by item number, or make a new one in the item's size.</summary>
    private static void LinkPrefab(SkuData sku)
    {
        const string dir = "Assets/_Project/Prefabs/Inventory/Cases";
        string found = AssetDatabase.FindAssets($"Cs_{sku.ItemNumber}_ t:Prefab", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
        if (found == null)
        {
            if (sku.CaseWidth <= 0f || sku.CaseHeight <= 0f || sku.CaseLength <= 0f) return;
            string name = $"Cs_{sku.ItemNumber}_{new string(sku.ItemDescription.Where(char.IsLetterOrDigit).ToArray())}";
            var mesh = CaseModel.BuildMesh(new Vector3(sku.CaseWidth, sku.CaseHeight, sku.CaseLength), default, default, default);
            AssetDatabase.CreateAsset(mesh, MeshDir + name + "_Mesh.asset");
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            found = $"{dir}/{name}.prefab"; PrefabUtility.SaveAsPrefabAsset(go, found); Object.DestroyImmediate(go);
        }
        var so = new SerializedObject(sku);
        so.FindProperty("_prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(found);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(sku);
    }

    private static void ImportStamps()
    {
        AssetDatabase.ImportAsset(Dir + "CaseStamps.json");
        var imp = AssetImporter.GetAtPath(Dir + "CaseStamps.png") as TextureImporter;
        if (imp == null || (!imp.mipmapEnabled && imp.textureCompression == TextureImporterCompression.CompressedHQ)) return;
        imp.mipmapEnabled = false; imp.maxTextureSize = 2048; imp.alphaIsTransparency = false; imp.npotScale = TextureImporterNPOTScale.None;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.SaveAndReimport();
    }
}
