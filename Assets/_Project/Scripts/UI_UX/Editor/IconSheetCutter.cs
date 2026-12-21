using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Cuts Mr Savage's Nano Banana icon sheets (docs/Icon_Redo/Incoming/Sheet_NN.*, 5 x 5 grids on magenta)
/// into single 256 x 256 transparent icons named from the key tables in docs/Icon_Redo/Icon_Sheets.md,
/// with the same white sticker rim + navy edge as the rendered build items (BuildItemIconRenderer.StickerFinish).
/// Output: Assets/_Project/Resources/UI/Icons/&lt;folder&gt;/, plus a proof per sheet in docs/Icon_Redo/Cut_Proof/.
/// Sheets 04-08 (drawn build items) go to BuildItemsDrawn so they never overwrite the rendered ones.
/// </summary>
public static class IconSheetCutter
{
    const string KeyPath = "docs/Icon_Redo/Icon_Sheets.md";
    const string InDir = "docs/Icon_Redo/Incoming";
    const string ProofDir = "docs/Icon_Redo/Cut_Proof";
    const string IconRoot = "Assets/_Project/Resources/UI/Icons";
    const int Grid = 5;
    public static float Fill = 0.80f;

    [MenuItem("Tools/Icons/Cut Icon Sheets")]
    public static void CutAllMenu() => Debug.Log("[IconSheetCutter] " + CutAll(null));

    /// <summary>Cuts every sheet (or only those numbers). Returns a report.</summary>
    public static string CutAll(ICollection<int> only)
    {
        var keys = ReadKeys();
        var report = new System.Text.StringBuilder();
        var written = new List<string>();
        foreach (var kv in keys)
        {
            if (only != null && !only.Contains(kv.Key)) continue;
            string src = FindSheet(kv.Key);
            if (src == null) { report.AppendLine($"Sheet {kv.Key:00}: no file in {InDir}"); continue; }
            report.AppendLine(CutSheet(kv.Key, src, kv.Value, written));
        }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach (var p in written) ConfigureImporter(p);
        return report.ToString();
    }

    static string FindSheet(int n)
    {
        if (!Directory.Exists(InDir)) return null;
        foreach (var f in Directory.GetFiles(InDir, $"Sheet_{n:00}.*"))
        {
            var ext = Path.GetExtension(f).ToLowerInvariant();
            if (ext == ".png" || ext == ".jpg" || ext == ".jpeg") return f;
        }
        return null;
    }

    /// <summary>Sheet number -> (square, file name) from the key tables.</summary>
    static SortedDictionary<int, List<(int sq, string file)>> ReadKeys()
    {
        var res = new SortedDictionary<int, List<(int, string)>>();
        int sheet = -1;
        var head = new Regex(@"^#{2,3} Sheet (\d\d)\b");
        var row = new Regex(@"^\|\s*(\d+)\s*\|\s*`([^`]+\.png)`");
        foreach (var line in File.ReadAllLines(KeyPath))
        {
            var h = head.Match(line);
            if (h.Success) { sheet = int.Parse(h.Groups[1].Value); continue; }
            var r = row.Match(line);
            if (!r.Success || sheet < 0) continue;
            if (!res.TryGetValue(sheet, out var list)) res[sheet] = list = new List<(int, string)>();
            list.Add((int.Parse(r.Groups[1].Value), r.Groups[2].Value));
        }
        return res;
    }

    static string FolderFor(int sheet, string file)
    {
        if (file.StartsWith("tab_") || file.StartsWith("bar_")) return "Hud";
        if (file.StartsWith("tool_") || file.StartsWith("top_") || file.StartsWith("speed_") || file.StartsWith("dev_")) return "Tools";
        if (file.StartsWith("cat_")) return "BuildCategories";
        if (file.StartsWith("vendor_")) return "Vendors";
        if (file.StartsWith("sku_")) return "Products";
        if (file.StartsWith("item_")) return sheet >= 4 && sheet <= 8 ? "BuildItemsDrawn" : "BuildItems";
        return "Misc";
    }

    // ── cutting ─────────────────────────────────────────────────────────────────────────────────

    /// <summary>How "magenta" a pixel is: 1 = pure #FF00FF, ~0 for any normal icon colour.</summary>
    static float Magentaness(Color c) => Mathf.Clamp01(Mathf.Min(c.r, c.b) - c.g);

    static string CutSheet(int sheet, string srcPath, List<(int sq, string file)> key, List<string> written)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(srcPath));
        int W = tex.width, H = tex.height;
        var src = tex.GetPixels(); Object.DestroyImmediate(tex);

        // Key out magenta: alpha from how magenta it is, colour un-mixed from the magenta behind it (no pink fringe).
        var keyed = new Color[W * H];
        var mask = new bool[W * H];
        for (int i = 0; i < src.Length; i++)
        {
            var c = src[i]; float m = Magentaness(c);
            float a = Mathf.Clamp01((0.90f - m) / 0.75f);
            if (a < 0.06f) { keyed[i] = Color.clear; continue; }
            mask[i] = m < 0.55f;
            float k = 1f - a;                                     // share of magenta in the pixel
            keyed[i] = new Color(Mathf.Clamp01((c.r - k) / a), Mathf.Clamp01(c.g / a), Mathf.Clamp01((c.b - k) / a), a);
        }

        // Grid lines from the empty bands between icons (rows in Unity's bottom-up y: flipped to top-down below).
        var colEdges = Bands(W, x => { int n = 0; for (int y = 0; y < H; y++) if (mask[y * W + x]) n++; return n; });
        var rowEdgesUp = Bands(H, y => { int n = 0; for (int x = 0; x < W; x++) if (mask[y * W + x]) n++; return n; });
        string gridNote = (colEdges == null ? "cols even split" : "cols from gaps") + ", " + (rowEdgesUp == null ? "rows even split" : "rows from gaps");
        colEdges ??= EvenSplit(W); rowEdgesUp ??= EvenSplit(H);

        var proof = new List<Texture2D>();
        int made = 0; var problems = new List<string>();
        foreach (var (sq, file) in key)
        {
            int col = (sq - 1) % Grid, rowTop = (sq - 1) / Grid;
            int r = Grid - 1 - rowTop;                            // bottom-up row index
            int x0 = colEdges[col].a, x1 = colEdges[col].b, y0 = rowEdgesUp[r].a, y1 = rowEdgesUp[r].b;

            // Tight box round what is actually in the cell.
            int bx0 = int.MaxValue, by0 = int.MaxValue, bx1 = -1, by1 = -1;
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++)
                if (keyed[y * W + x].a > 0.3f) { if (x < bx0) bx0 = x; if (x > bx1) bx1 = x; if (y < by0) by0 = y; if (y > by1) by1 = y; }
            if (bx1 < 0) { problems.Add($"square {sq} ({file}) is empty"); continue; }

            var icon = Frame(keyed, W, bx0, by0, bx1, by1);
            string folder = $"{IconRoot}/{FolderFor(sheet, file)}";
            Directory.CreateDirectory(folder);
            string outPath = $"{folder}/{file}";
            File.WriteAllBytes(outPath, icon.EncodeToPNG());
            written.Add(outPath); proof.Add(icon); made++;
        }
        Directory.CreateDirectory(ProofDir);
        BuildItemIconRenderer.WriteProof(proof, $"{ProofDir}/Sheet_{sheet:00}.png", 5);
        foreach (var t in proof) Object.DestroyImmediate(t);
        return $"Sheet {sheet:00}: {made}/{key.Count} icons ({gridNote})" + (problems.Count > 0 ? " - " + string.Join("; ", problems) : "");
    }

    /// <summary>Scales the box to fit the Work canvas (Fill, minus room for the border), then adds the sticker border.</summary>
    static Texture2D Frame(Color[] px, int W, int bx0, int by0, int bx1, int by1)
    {
        int work = BuildItemIconRenderer.Work;
        float border = (BuildItemIconRenderer.RimPx + BuildItemIconRenderer.EdgePx) * 2f;
        float bw = bx1 - bx0 + 1, bh = by1 - by0 + 1;
        float scale = (work * Fill - border) / Mathf.Max(bw, bh);   // work px per source px
        float cx = (bx0 + bx1 + 1) * 0.5f, cy = (by0 + by1 + 1) * 0.5f;
        var outPx = new Color[work * work];
        int H = px.Length / W;
        for (int y = 0; y < work; y++) for (int x = 0; x < work; x++)
        {
            float sx = cx + (x + 0.5f - work * 0.5f) / scale - 0.5f, sy = cy + (y + 0.5f - work * 0.5f) / scale - 0.5f;
            outPx[y * work + x] = SamplePremul(px, W, H, sx, sy, bx0, by0, bx1, by1);
        }
        return BuildItemIconRenderer.StickerFinish(outPx);
    }

    /// <summary>Bilinear sample in premultiplied space, clipped to the icon's own box (no neighbours bleeding in).</summary>
    static Color SamplePremul(Color[] px, int W, int H, float sx, float sy, int bx0, int by0, int bx1, int by1)
    {
        int x0 = Mathf.FloorToInt(sx), y0 = Mathf.FloorToInt(sy);
        float fx = sx - x0, fy = sy - y0;
        float r = 0, g = 0, b = 0, a = 0;
        for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++)
        {
            int x = x0 + i, y = y0 + j;
            if (x < bx0 || x > bx1 || y < by0 || y > by1) continue;
            float w = (i == 0 ? 1 - fx : fx) * (j == 0 ? 1 - fy : fy);
            var c = px[y * W + x];
            r += c.r * c.a * w; g += c.g * c.a * w; b += c.b * c.a * w; a += c.a * w;
        }
        return a > 0.0001f ? new Color(r / a, g / a, b / a, a) : Color.clear;
    }

    /// <summary>Five content bands along one axis, split at the empty gaps; null if the gaps don't give exactly five.</summary>
    static (int a, int b)[] Bands(int len, System.Func<int, int> count)
    {
        var runs = new List<(int a, int b)>();
        int start = -1;
        for (int i = 0; i < len; i++)
        {
            bool on = count(i) > 1;
            if (on && start < 0) start = i;
            if (!on && start >= 0) { runs.Add((start, i)); start = -1; }
        }
        if (start >= 0) runs.Add((start, len));
        // Merge the closest neighbours until five remain (stray bits like a "5x" label split from its rabbit).
        while (runs.Count > Grid)
        {
            int best = 0; int gap = int.MaxValue;
            for (int k = 0; k < runs.Count - 1; k++) { int g = runs[k + 1].a - runs[k].b; if (g < gap) { gap = g; best = k; } }
            runs[best] = (runs[best].a, runs[best + 1].b); runs.RemoveAt(best + 1);
        }
        if (runs.Count != Grid) return null;
        // Cells run from the middle of one gap to the middle of the next.
        var cells = new (int, int)[Grid];
        for (int k = 0; k < Grid; k++)
        {
            int a = k == 0 ? 0 : (runs[k - 1].b + runs[k].a) / 2;
            int b = k == Grid - 1 ? len : (runs[k].b + runs[k + 1].a) / 2;
            cells[k] = (a, b);
        }
        return cells;
    }

    static (int a, int b)[] EvenSplit(int len)
    {
        var cells = new (int, int)[Grid];
        for (int k = 0; k < Grid; k++) cells[k] = (len * k / Grid, len * (k + 1) / Grid);
        return cells;
    }

    static void ConfigureImporter(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;
        // Vendors and products are read as Sprites by VendorData / SkuData.
        bool sprite = path.Contains("/Vendors/") || path.Contains("/Products/");
        imp.textureType = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
        if (sprite) imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.sRGBTexture = true;
        imp.maxTextureSize = 256; imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.wrapMode = TextureWrapMode.Clamp; imp.npotScale = TextureImporterNPOTScale.None;
        imp.SaveAndReimport();
    }

    // ── applying to data assets ─────────────────────────────────────────────────────────────────

    [MenuItem("Tools/Icons/Apply Vendor, Product and Waypoint Icons")]
    public static void ApplyDataMenu() => Debug.Log("[IconSheetCutter] " + ApplyData());

    /// <summary>Points waypoint items, Betty Pages, every VendorData and every SkuData at its new icon (names from the key tables).</summary>
    public static string ApplyData()
    {
        // Re-run the importer so vendor / product files are Sprites.
        foreach (var dir in new[] { $"{IconRoot}/Vendors", $"{IconRoot}/Products" })
            if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*.png")) ConfigureImporter(f.Replace('\\', '/'));

        var vendorFile = new Dictionary<string, string>();          // display name -> file
        var skuFile = new Dictionary<int, string>();               // item number -> file
        var rowRx = new Regex(@"^\|\s*\d+\s*\|\s*`(vendor_[^`]+|sku_[^`]+)`\s*\|\s*(.+?)\s*\|\s*$");
        foreach (var line in File.ReadAllLines(KeyPath))
        {
            var m = rowRx.Match(line); if (!m.Success) continue;
            string file = m.Groups[1].Value, what = m.Groups[2].Value;
            if (file.StartsWith("vendor_")) vendorFile[what] = file;
            else foreach (Match n in Regex.Matches(what, @"\d{5,}")) skuFile[int.Parse(n.Value)] = file;
        }

        int items = 0, vendors = 0, skus = 0; var missing = new List<string>();
        foreach (var g in AssetDatabase.FindAssets("t:ObjDataSO"))
        {
            var so = AssetDatabase.LoadAssetAtPath<ObjDataSO>(AssetDatabase.GUIDToAssetPath(g));
            if (so == null) continue;
            string path = null;
            if (so.category == "Waypoints" || (so.id >= 900 && so.id <= 905) || so.id == 913 || so.id == 918)
            {
                var hits = Directory.Exists($"{IconRoot}/BuildItems") ? Directory.GetFiles($"{IconRoot}/BuildItems", $"item_{so.id:000}_*.png") : new string[0];
                if (hits.Length > 0) path = hits[0].Replace('\\', '/');
            }
            else if (so.id == 940) path = $"{IconRoot}/BuildItemsDrawn/item_940_betty_pages.png";
            if (path == null) continue;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) { missing.Add(path); continue; }
            if (so.icon == tex) continue;
            Undo.RecordObject(so, "Apply icon"); so.icon = tex; EditorUtility.SetDirty(so); items++;
        }
        foreach (var g in AssetDatabase.FindAssets("t:VendorData"))
        {
            var v = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(g));
            var name = v.GetType().GetProperty("DisplayName")?.GetValue(v) as string;
            if (name == null || !vendorFile.TryGetValue(name, out var file)) { missing.Add("vendor " + name); continue; }
            if (SetSprite(v, $"{IconRoot}/Vendors/{file}")) vendors++; else missing.Add($"{IconRoot}/Vendors/{file}");
        }
        foreach (var g in AssetDatabase.FindAssets("t:SkuData"))
        {
            var s = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(g));
            var num = s.GetType().GetProperty("ItemNumber")?.GetValue(s);
            if (!(num is int n) || !skuFile.TryGetValue(n, out var file)) { missing.Add("sku " + num); continue; }
            if (SetSprite(s, $"{IconRoot}/Products/{file}")) skus++; else missing.Add($"{IconRoot}/Products/{file}");
        }
        AssetDatabase.SaveAssets();
        return $"items {items}, vendors {vendors}, products {skus}" + (missing.Count > 0 ? "; missing: " + string.Join(", ", missing) : "");
    }

    static bool SetSprite(Object asset, string path)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sp == null) return false;
        var so = new SerializedObject(asset);
        var prop = so.FindProperty("_icon");
        if (prop == null) return false;
        prop.objectReferenceValue = sp;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(asset);
        return true;
    }
}
