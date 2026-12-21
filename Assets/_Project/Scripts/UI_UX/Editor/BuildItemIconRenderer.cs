using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Photographs every build-menu item from its real prefab (Mr Savage, 2026-12-20: "render the 3D models").
/// Same camera angle, light and framing for every piece, then a chunky navy outline so the set matches
/// the drawn cartoon icons. Writes Resources/UI/Icons/BuildItems/item_NNN_name.png (256 x 256, transparent)
/// and a proof sheet docs/Icon_Redo/BuildItems_Proof.png. Does NOT assign the icons to the items:
/// Tools > Icons > Apply Rendered Build Icons does that, after the proof sheet is approved.
/// </summary>
public static class BuildItemIconRenderer
{
    public const string OutDir = "Assets/_Project/Resources/UI/Icons/BuildItems";
    const string ProofPath = "docs/Icon_Redo/BuildItems_Proof.png";
    public const int Work = 512, Final = 256;
    public static float RimPx = 10f, EdgePx = 5f;                   // at 512: white sticker rim, then a navy edge
    static float OutlinePx => RimPx + EdgePx;
    static readonly Color Navy = new Color(0x14 / 255f, 0x21 / 255f, 0x3D / 255f, 1f);
    static readonly Vector3 Far = new Vector3(4000f, 4000f, 4000f); // away from the warehouse, inside the camera's own near/far

    // Tunables (execute_code can set these before calling Render).
    public static float Yaw = 45f, Pitch = 32f, FlatPitch = 58f, Fill = 0.80f;
    public static float KeyIntensity = 2.6f, FillIntensity = 1.1f, Saturation = 1.2f, Lift = 0.82f; // Lift: gamma on colour, < 1 brightens

    [MenuItem("Tools/Icons/Render Build Item Icons")]
    public static void RenderAllMenu() => Render(null);

    /// <summary>Renders every item (onlyIds null) or just those ids. Returns a short report.</summary>
    public static string Render(ICollection<int> onlyIds)
    {
        var items = CollectItems(out var missing);
        Directory.CreateDirectory(OutDir);
        var made = new List<(ObjDataSO so, Texture2D tex)>();
        var report = new System.Text.StringBuilder();
        foreach (var m in missing) report.AppendLine("no prefab: " + m);

        var rig = BuildRig();
        try
        {
            foreach (var so in items)
            {
                if (onlyIds != null && !onlyIds.Contains(so.id)) continue;
                var tex = RenderOne(so, rig, out string why);
                if (tex == null) { report.AppendLine($"skipped {so.id} {so.objName}: {why}"); continue; }
                string path = $"{OutDir}/{FileName(so)}";
                File.WriteAllBytes(path, tex.EncodeToPNG());
                made.Add((so, tex));
            }
        }
        finally { Object.DestroyImmediate(rig.root); }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach (var (so, _) in made) ConfigureImporter($"{OutDir}/{FileName(so)}");
        WriteProof(made);
        foreach (var (_, t) in made) Object.DestroyImmediate(t);
        report.Insert(0, $"rendered {made.Count} icon(s), proof sheet {ProofPath}\n");
        Debug.Log("[BuildItemIconRenderer] " + report);
        return report.ToString();
    }

    [MenuItem("Tools/Icons/Apply Rendered Build Icons")]
    public static void ApplyMenu() => Apply();

    /// <summary>Points every build item's icon at its rendered file (where one exists).</summary>
    public static int Apply()
    {
        int n = 0;
        foreach (var so in CollectItems(out _))
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{OutDir}/{FileName(so)}");
            if (tex == null || so.icon == tex) continue;
            Undo.RecordObject(so, "Apply rendered icon");
            so.icon = tex; EditorUtility.SetDirty(so); n++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[BuildItemIconRenderer] {n} build item(s) now use their rendered icon.");
        return n;
    }

    public static string FileName(ObjDataSO so)
    {
        string slug = Regex.Replace((so.objName ?? "item").ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_');
        return $"item_{so.id:000}_{slug}.png";
    }

    // ── items ───────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Every item in the scene's build menu, except waypoints (those are drawn icons).</summary>
    static List<ObjDataSO> CollectItems(out List<string> missing)
    {
        missing = new List<string>();
        var list = new List<ObjDataSO>(); var seen = new HashSet<int>();
        var menu = Object.FindAnyObjectByType<BuildMenuUI>();
        if (menu == null) { missing.Add("BuildMenuUI not in the open scene"); return list; }
        var cats = new SerializedObject(menu).FindProperty("categories");
        for (int c = 0; c < cats.arraySize; c++)
        {
            var cat = cats.GetArrayElementAtIndex(c);
            if (cat.FindPropertyRelative("displayName").stringValue == "Waypoints") continue;
            var its = cat.FindPropertyRelative("items");
            for (int i = 0; i < its.arraySize; i++)
            {
                var so = its.GetArrayElementAtIndex(i).objectReferenceValue as ObjDataSO;
                if (so == null || !seen.Add(so.id)) continue;
                if (DrawnInstead.Contains(so.id)) continue;
                if (so.prefab == null) { missing.Add($"{so.id} {so.objName}"); continue; }
                list.Add(so);
            }
        }
        return list;
    }

    /// <summary>Items that keep a drawn icon (Betty Pages: a poster, the model is a posed figure).</summary>
    static readonly HashSet<int> DrawnInstead = new HashSet<int> { 940 };
    /// <summary>Wall pieces are one cell wide and 9 m tall: shown in the middle of a run of plain wall (id 82).</summary>
    static readonly HashSet<int> Junctions = new HashSet<int> { 17, 66, 919 };
    public static int WallRun = 2;                                   // plain walls each side

    // ── rendering ───────────────────────────────────────────────────────────────────────────────────

    class Rig { public GameObject root; public Camera cam; public RenderTexture rt; }

    static Rig BuildRig()
    {
        var root = new GameObject("__IconRig") { hideFlags = HideFlags.HideAndDontSave };
        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.transform.SetParent(root.transform);
        cam.orthographic = true; cam.aspect = 1f; cam.enabled = false;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.allowHDR = false; cam.allowMSAA = false;
        cam.nearClipPlane = 0.05f; cam.farClipPlane = 400f;

        var key = new GameObject("Key").AddComponent<Light>();
        key.transform.SetParent(root.transform);
        key.type = LightType.Directional; key.intensity = KeyIntensity; key.shadows = LightShadows.None;
        key.color = new Color(1f, 0.97f, 0.92f);
        key.transform.rotation = Quaternion.Euler(48f, Yaw - 40f, 0f);
        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.transform.SetParent(root.transform);
        fill.type = LightType.Directional; fill.intensity = FillIntensity; fill.shadows = LightShadows.None;
        fill.color = new Color(0.80f, 0.88f, 1f);
        fill.transform.rotation = Quaternion.Euler(20f, Yaw + 70f, 0f);

        var rt = new RenderTexture(Work, Work, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        cam.targetTexture = rt;
        return new Rig { root = root, cam = cam, rt = rt };
    }

    static Texture2D RenderOne(ObjDataSO so, Rig rig, out string why)
    {
        why = null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(so.prefab);
        go.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            go.transform.SetPositionAndRotation(Far, Quaternion.identity);
            if (so.category == "Walls")
            {
                if (so.id == 17) AddWallRun(go, new[] { Vector3.right, Vector3.forward });
                else if (so.id == 66) AddWallRun(go, new[] { Vector3.right, Vector3.left, Vector3.forward });
                else if (so.id == 919) AddWallRun(go, new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back });
                else AddWallRun(go, new[] { Vector3.right, Vector3.left });
            }
            var rs = new List<Renderer>();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                if (r.name.IndexOf("Shadow", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                rs.Add(r);
            }
            if (rs.Count == 0) { why = "no visible renderer"; return null; }
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            // Only our piece in front of the camera: hide everything else of the prefab we skipped.
            foreach (var r in go.GetComponentsInChildren<Renderer>()) if (!rs.Contains(r)) r.enabled = false;

            float flat = b.size.y / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
            var rot = Quaternion.Euler(flat < 0.15f ? FlatPitch : Pitch, Yaw, 0f);
            var cam = rig.cam;
            cam.transform.rotation = rot;
            // Fit the 8 corners in the camera plane.
            Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = -lo;
            var inv = Quaternion.Inverse(rot);
            for (int i = 0; i < 8; i++)
            {
                var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var l = inv * (c - b.center);
                lo = Vector2.Min(lo, l); hi = Vector2.Max(hi, l);
            }
            var mid = (lo + hi) * 0.5f;
            float half = Mathf.Max(hi.x - lo.x, hi.y - lo.y) * 0.5f;
            float outlineWorld = OutlinePx / Work;              // share of the image the outline takes
            cam.orthographicSize = half / (Fill - outlineWorld * 2f);
            cam.transform.position = b.center + rot * new Vector3(mid.x, mid.y, 0f) - cam.transform.forward * 150f;

            var black = Shoot(cam, rig.rt, Color.black);
            var white = Shoot(cam, rig.rt, Color.white);
            return Compose(black, white);
        }
        finally { Object.DestroyImmediate(go); }
    }

    static void AddWallRun(GameObject centre, Vector3[] dirs)
    {
        var plain = AssetDatabase.FindAssets("t:ObjDataSO").Select(g => AssetDatabase.LoadAssetAtPath<ObjDataSO>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(o => o != null && o.id == 82);
        if (plain == null || plain.prefab == null) return;
        float step = 1.325f;                                         // one grid cell
        foreach (var dir in dirs) for (int k = 1; k <= WallRun; k++)
        {
            var w = (GameObject)PrefabUtility.InstantiatePrefab(plain.prefab);
            w.hideFlags = HideFlags.HideAndDontSave;
            w.transform.SetParent(centre.transform, false);
            w.transform.localPosition = dir * (k * step);
            w.transform.localRotation = Mathf.Abs(dir.z) > 0.5f ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
        }
    }

    static Color[] Shoot(Camera cam, RenderTexture rt, Color bg)
    {
        cam.backgroundColor = new Color(bg.r, bg.g, bg.b, 0f);
        cam.Render();
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var t = new Texture2D(Work, Work, TextureFormat.RGBA32, false, false);
        t.ReadPixels(new Rect(0, 0, Work, Work), 0, 0); t.Apply();
        RenderTexture.active = prev;
        var px = t.GetPixels(); Object.DestroyImmediate(t);
        return px;
    }

    /// <summary>Alpha from the black/white pair, colour un-premultiplied, saturation lift, navy outline, downsample.</summary>
    static Texture2D Compose(Color[] k, Color[] w)
    {
        int n = Work * Work;
        var col = new Color[n]; var a = new float[n];
        for (int i = 0; i < n; i++)
        {
            float al = 1f - Mathf.Clamp01(((w[i].r - k[i].r) + (w[i].g - k[i].g) + (w[i].b - k[i].b)) / 3f);
            a[i] = al;
            if (al < 0.004f) { col[i] = Color.clear; continue; }
            var c = new Color(k[i].r / al, k[i].g / al, k[i].b / al);
            float gray = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            c = Color.Lerp(new Color(gray, gray, gray), c, Saturation);
            c = new Color(Mathf.Pow(Mathf.Clamp01(c.r), Lift), Mathf.Pow(Mathf.Clamp01(c.g), Lift), Mathf.Pow(Mathf.Clamp01(c.b), Lift));
            col[i] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), al);
        }

        return StickerFinish(col);
    }

    /// <summary>Work x Work straight-alpha pixels -> white sticker rim + navy edge, downsampled to Final. Shared with IconSheetCutter.</summary>
    public static Texture2D StickerFinish(Color[] col)
    {
        int n = Work * Work;
        // Distance (in px) from each pixel to the nearest solid pixel: chamfer 3-4 transform.
        var d = new float[n];
        const float INF = 1e9f;
        for (int i = 0; i < n; i++) d[i] = col[i].a > 0.5f ? 0f : INF;
        for (int y = 0; y < Work; y++) for (int x = 0; x < Work; x++)
        {
            int i = y * Work + x; float v = d[i];
            if (x > 0) v = Mathf.Min(v, d[i - 1] + 1f);
            if (y > 0) { v = Mathf.Min(v, d[i - Work] + 1f); if (x > 0) v = Mathf.Min(v, d[i - Work - 1] + 1.4142f); if (x < Work - 1) v = Mathf.Min(v, d[i - Work + 1] + 1.4142f); }
            d[i] = v;
        }
        for (int y = Work - 1; y >= 0; y--) for (int x = Work - 1; x >= 0; x--)
        {
            int i = y * Work + x; float v = d[i];
            if (x < Work - 1) v = Mathf.Min(v, d[i + 1] + 1f);
            if (y < Work - 1) { v = Mathf.Min(v, d[i + Work] + 1f); if (x < Work - 1) v = Mathf.Min(v, d[i + Work + 1] + 1.4142f); if (x > 0) v = Mathf.Min(v, d[i + Work - 1] + 1.4142f); }
            d[i] = v;
        }

        var outPx = new Color[n];
        for (int i = 0; i < n; i++)
        {
            float oa = Mathf.Clamp01(OutlinePx - d[i] + 0.5f);            // outline coverage, soft last pixel
            float t = Mathf.Clamp01(d[i] - RimPx + 0.5f);                 // 0 inside the rim, 1 in the edge
            var o = new Color(Mathf.Lerp(1f, Navy.r, t), Mathf.Lerp(1f, Navy.g, t), Mathf.Lerp(1f, Navy.b, t), oa);
            var c = col[i];
            // object over outline
            float ra = c.a + o.a * (1f - c.a);
            if (ra < 0.0001f) { outPx[i] = Color.clear; continue; }
            outPx[i] = new Color((c.r * c.a + o.r * o.a * (1f - c.a)) / ra, (c.g * c.a + o.g * o.a * (1f - c.a)) / ra, (c.b * c.a + o.b * o.a * (1f - c.a)) / ra, ra);
        }

        // 2x box downsample with premultiplied alpha.
        var res = new Texture2D(Final, Final, TextureFormat.RGBA32, false);
        var fin = new Color[Final * Final];
        for (int y = 0; y < Final; y++) for (int x = 0; x < Final; x++)
        {
            float r = 0, g = 0, bl = 0, al = 0;
            for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++)
            { var p = outPx[(y * 2 + dy) * Work + x * 2 + dx]; r += p.r * p.a; g += p.g * p.a; bl += p.b * p.a; al += p.a; }
            fin[y * Final + x] = al > 0.0001f ? new Color(r / al, g / al, bl / al, al / 4f) : Color.clear;
        }
        res.SetPixels(fin); res.Apply();
        return res;
    }

    static void ConfigureImporter(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;
        imp.textureType = TextureImporterType.Default;
        imp.alphaIsTransparency = true; imp.mipmapEnabled = false; imp.sRGBTexture = true;
        imp.maxTextureSize = 256; imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.wrapMode = TextureWrapMode.Clamp; imp.npotScale = TextureImporterNPOTScale.None;
        imp.SaveAndReimport();
    }

    // ── proof sheet ────────────────────────────────────────────────────────────────────────────────

    static void WriteProof(List<(ObjDataSO so, Texture2D tex)> made) => WriteProof(made.ConvertAll(m => m.tex), ProofPath);

    public static void WriteProof(List<Texture2D> made, string proofPath, int cols = 12)
    {
        if (made.Count == 0) return;
        const int cell = 160, pad = 8;
        int rows = (made.Count + cols - 1) / cols;
        int W = cols * cell, H = rows * cell;
        var bg = new Color(0.10f, 0.16f, 0.27f);                  // HUD card navy
        var card = new Color(0.16f, 0.25f, 0.40f);
        var px = new Color[W * H];
        for (int i = 0; i < px.Length; i++) px[i] = bg;
        for (int k = 0; k < made.Count; k++)
        {
            int cx = (k % cols) * cell, cy = H - ((k / cols) + 1) * cell;   // top row first
            for (int y = pad / 2; y < cell - pad / 2; y++) for (int x = pad / 2; x < cell - pad / 2; x++) px[(cy + y) * W + cx + x] = card;
            var src = made[k]; int s = cell - pad * 2;
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                var p = src.GetPixelBilinear((x + 0.5f) / s, (y + 0.5f) / s);
                int i = (cy + pad + y) * W + cx + pad + x;
                px[i] = Color.Lerp(px[i], new Color(p.r, p.g, p.b, 1f), p.a);
            }
        }
        var t = new Texture2D(W, H, TextureFormat.RGB24, false);
        t.SetPixels(px); t.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(proofPath));
        File.WriteAllBytes(proofPath, t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }
}
