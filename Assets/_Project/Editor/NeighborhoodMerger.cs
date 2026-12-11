// Editor-only tool: merges the Neighborhood folders (Buildings, Trees, Props, StreetLights, Ground)
// into one mesh per group (per shadow setting) and bakes every eligible material into ONE shared
// atlas (albedo + emission + normal) with ONE material.
//
// What stays on its own material (kept as extra submeshes of the merged mesh, so it still looks right):
//   - transparent glass, shiny / metallic opaque glass, the URP-Lit emissive bulb
//   - any material whose UVs tile past 0..1 (the Classic Shop / Burger / Donut facades, toilet tile)
// Originals are NOT deleted: the group folders are only set inactive. Re-running the tool rebuilds the result.
//
// Run: Tools > Neighborhood > Report (dry run) / Merge + Atlas (apply) / Restore originals.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class NeighborhoodMerger
{
    const string RootName = "Neighborhood";
    const string MergedName = "Neighborhood_Merged";
    const string OutDir = "Assets/_Project/NeighborhoodMerged";
    static readonly string[] Groups = { "Buildings", "Trees", "Props", "StreetLights", "Ground" };

    const int Gutter = 16;      // edge-extrusion border around every atlas tile (stops mip / filter bleeding)
    const int MaxTile = 1024;   // 2048 source textures are halved to this (memory); raise to 2048 for full detail
    const int MaxAtlas = 8192;

    [MenuItem("Tools/Neighborhood/Report (dry run)")]
    static void MenuReport() { Debug.Log(Run(false)); }

    [MenuItem("Tools/Neighborhood/Merge + Atlas (apply)")]
    static void MenuApply() { Debug.Log(Run(true)); }

    [MenuItem("Tools/Neighborhood/Restore originals")]
    static void MenuRestore() { Debug.Log(Restore()); }

    // ------------------------------------------------------------------------------------------
    class MeshData
    {
        public Vector3[] v, n; public Vector4[] t; public Vector2[] uv;
        public int[][] idx; public bool[] uvInRange; public bool[] isTris;
    }

    class Tile
    {
        public Material mat; public Texture2D tex; public int w, h, sx, sy;
        public Color32[] alb, emi, nrm; public Vector4 uvRect; // x,y,w,h in atlas UV
    }

    struct Item { public MeshRenderer r; public int sub; public Material m; public bool atlas; }

    class Bucket
    {
        public List<Vector3> p = new List<Vector3>(), n = new List<Vector3>();
        public List<Vector4> t = new List<Vector4>(); public List<Vector2> uv = new List<Vector2>();
        public List<int> atlasTris = new List<int>();
        public Dictionary<Material, List<int>> special = new Dictionary<Material, List<int>>();
        public MeshRenderer first;
    }

    static readonly Dictionary<Mesh, MeshData> s_mesh = new Dictionary<Mesh, MeshData>();

    static MeshData Data(Mesh m)
    {
        if (s_mesh.TryGetValue(m, out var d)) return d;
        d = new MeshData { v = m.vertices, n = m.normals, t = m.tangents, uv = m.uv };
        int sc = m.subMeshCount;
        d.idx = new int[sc][]; d.uvInRange = new bool[sc]; d.isTris = new bool[sc];
        for (int s = 0; s < sc; s++)
        {
            d.isTris[s] = m.GetTopology(s) == MeshTopology.Triangles;
            d.idx[s] = m.GetIndices(s);
            bool ok = d.uv.Length == d.v.Length;
            if (ok)
                foreach (int i in d.idx[s])
                {
                    var u = d.uv[i];
                    if (u.x < -0.002f || u.x > 1.002f || u.y < -0.002f || u.y > 1.002f) { ok = false; break; }
                }
            d.uvInRange[s] = ok;
        }
        s_mesh[m] = d; return d;
    }

    static string TexPath(Texture t) { return t == null ? null : AssetDatabase.GetAssetPath(t); }

    static bool IsPng(string p) { return p != null && (p.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)); }

    static float F(Material m, string n, float d) { return m.HasProperty(n) ? m.GetFloat(n) : d; }

    // Can this material's submesh be baked into the shared atlas?
    static bool MaterialEligible(Material m)
    {
        if (m == null) return false;
        var sn = m.shader.name;
        if (!sn.StartsWith("Synty/Generic_") || sn.Contains("Particles")) return false;
        if (F(m, "_Surface", 0) > 0.5f || m.renderQueue >= 3000) return false;       // transparent
        if (!m.HasProperty("_Albedo_Map")) return false;
        var tex = m.GetTexture("_Albedo_Map");
        if (tex == null || !IsPng(TexPath(tex))) return false;                        // textureless -> stays separate
        if (F(m, "_Metallic", 0) > 0.3f || F(m, "_Smoothness", 0) > 0.5f) return false; // shiny glass etc.
        if (m.HasProperty("_Cull") && Mathf.RoundToInt(m.GetFloat("_Cull")) != 2) return false;
        var sc = m.GetTextureScale("_Albedo_Map"); var of = m.GetTextureOffset("_Albedo_Map");
        if (Mathf.Abs(sc.x - 1) > 0.001f || Mathf.Abs(sc.y - 1) > 0.001f || of.sqrMagnitude > 1e-6f) return false;
        return true;
    }

    // ------------------------------------------------------------------------------------------
    // Texture reading: raw bytes from the PNG on disk (independent of import settings / sRGB / normal-map swizzle).
    static string FullPath(string assetPath) { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath)); }

    static Color32[] LoadRaw(string assetPath, out int w, out int h)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(FullPath(assetPath)), false);
        w = t.width; h = t.height;
        var px = t.GetPixels32();
        UnityEngine.Object.DestroyImmediate(t);
        return px;
    }

    static Color32[] Resample(Color32[] src, int sw, int sh, int tw, int th)
    {
        if (sw == tw && sh == th) return src;
        var dst = new Color32[tw * th];
        if (sw % tw == 0 && sh % th == 0)
        {
            int fx = sw / tw, fy = sh / th, cnt = fx * fy;
            for (int y = 0; y < th; y++)
                for (int x = 0; x < tw; x++)
                {
                    int r = 0, g = 0, b = 0, a = 0;
                    for (int j = 0; j < fy; j++)
                    {
                        int row = (y * fy + j) * sw + x * fx;
                        for (int i = 0; i < fx; i++) { var c = src[row + i]; r += c.r; g += c.g; b += c.b; a += c.a; }
                    }
                    dst[y * tw + x] = new Color32((byte)(r / cnt), (byte)(g / cnt), (byte)(b / cnt), (byte)(a / cnt));
                }
        }
        else
        {
            for (int y = 0; y < th; y++)
                for (int x = 0; x < tw; x++)
                    dst[y * tw + x] = src[Mathf.Min(sh - 1, y * sh / th) * sw + Mathf.Min(sw - 1, x * sw / tw)];
        }
        return dst;
    }

    static void BakeTilePixels(Tile t)
    {
        var m = t.mat; int n = t.w * t.h;
        string ap = TexPath(m.GetTexture("_Albedo_Map"));
        var a = LoadRaw(ap, out int aw, out int ah);
        t.alb = Resample(a, aw, ah, t.w, t.h);
        if (ReferenceEquals(t.alb, a)) t.alb = (Color32[])a.Clone();

        Color tint = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
        bool clip = F(m, "_AlphaClip", 0) > 0.5f; float thr = F(m, "_Alpha_Clip_Threshold", 0.5f);
        byte thrB = (byte)Mathf.Clamp(Mathf.RoundToInt(thr * 255f), 0, 255);
        for (int i = 0; i < n; i++)
        {
            var c = t.alb[i];
            byte al = 255;
            if (clip && thr > 0.001f) al = c.a >= thrB ? (byte)255 : (byte)0;
            t.alb[i] = new Color32((byte)(c.r * tint.r), (byte)(c.g * tint.g), (byte)(c.b * tint.b), al);
        }

        t.emi = null; t.nrm = null;
        if (F(m, "_Enable_Emission", 0) > 0.5f && m.HasProperty("_Emission_Map") && m.GetTexture("_Emission_Map") != null && IsPng(TexPath(m.GetTexture("_Emission_Map"))))
        {
            var e = LoadRaw(TexPath(m.GetTexture("_Emission_Map")), out int ew, out int eh);
            var ec = m.HasProperty("_Emission_Color") ? m.GetColor("_Emission_Color") : Color.white;
            if (ec.r + ec.g + ec.b > 0.001f)
            {
                t.emi = Resample(e, ew, eh, t.w, t.h);
                if (ReferenceEquals(t.emi, e)) t.emi = (Color32[])e.Clone();
                for (int i = 0; i < n; i++)
                {
                    var c = t.emi[i];
                    t.emi[i] = new Color32((byte)(c.r * Mathf.Min(1f, ec.r)), (byte)(c.g * Mathf.Min(1f, ec.g)), (byte)(c.b * Mathf.Min(1f, ec.b)), 255);
                }
            }
        }
        if (F(m, "_Normal_Amount", 0) > 0.01f && m.HasProperty("_Normal_Map") && m.GetTexture("_Normal_Map") != null && IsPng(TexPath(m.GetTexture("_Normal_Map"))))
        {
            var nm = LoadRaw(TexPath(m.GetTexture("_Normal_Map")), out int nw, out int nh);
            t.nrm = Resample(nm, nw, nh, t.w, t.h);
            if (ReferenceEquals(t.nrm, nm)) t.nrm = (Color32[])nm.Clone();
        }
    }

    // ------------------------------------------------------------------------------------------
    // Shelf packer. Tries many atlas widths, keeps the smallest area (sides <= MaxAtlas).
    static bool Pack(List<Tile> tiles, out int aw, out int ah)
    {
        var order = new List<Tile>(tiles);
        order.Sort((x, y) => (y.h + 2 * Gutter).CompareTo(x.h + 2 * Gutter));
        int minW = 0; foreach (var t in tiles) minW = Mathf.Max(minW, t.w + 2 * Gutter);
        long bestArea = long.MaxValue; int bestW = 0, bestH = 0;
        for (int W = minW; W <= MaxAtlas; W += 16)
        {
            int x = 0, y = 0, shelfH = 0, used = 0;
            foreach (var t in order)
            {
                int sw = t.w + 2 * Gutter, sh = t.h + 2 * Gutter;
                if (x + sw > W) { y += shelfH; x = 0; shelfH = 0; }
                x += sw; shelfH = Mathf.Max(shelfH, sh); used = Mathf.Max(used, x);
            }
            int H = y + shelfH;
            if (H > MaxAtlas) continue;
            long area = (long)Round4(used) * Round4(H);
            if (area < bestArea) { bestArea = area; bestW = W; bestH = H; }
        }
        aw = ah = 0;
        if (bestW == 0) return false;
        int cx = 0, cy = 0, sH = 0, usedW = 0;
        foreach (var t in order)
        {
            int sw = t.w + 2 * Gutter, sh = t.h + 2 * Gutter;
            if (cx + sw > bestW) { cy += sH; cx = 0; sH = 0; }
            t.sx = cx + Gutter; t.sy = cy + Gutter;
            cx += sw; sH = Mathf.Max(sH, sh); usedW = Mathf.Max(usedW, cx);
        }
        aw = Round4(usedW); ah = Round4(cy + sH);
        foreach (var t in tiles) t.uvRect = new Vector4((float)t.sx / aw, (float)t.sy / ah, (float)t.w / aw, (float)t.h / ah);
        return true;
    }

    static int Round4(int v) { return (v + 3) & ~3; }

    // ------------------------------------------------------------------------------------------
    public static string Run(bool apply)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Stop Play mode first.";
        var rootGo = GameObject.Find(RootName);
        if (rootGo == null) return "No '" + RootName + "' object in the open scene.";
        var root = rootGo.transform;
        s_mesh.Clear();

        var sb = new StringBuilder();
        var items = new Dictionary<string, List<Item>>();
        var tileMats = new List<Material>(); var tileSet = new HashSet<Material>();
        var specialUse = new Dictionary<Material, int>();
        int atlasSubs = 0, specialSubs = 0, skipped = 0;

        foreach (var gname in Groups)
        {
            var gt = root.Find(gname);
            if (gt == null) { sb.AppendLine("Group '" + gname + "' not found - skipped."); continue; }
            var list = new List<Item>(); items[gname] = list;
            foreach (var r in gt.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeSelf) continue;
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var d = Data(mf.sharedMesh); var mats = r.sharedMaterials;
                for (int s = 0; s < d.idx.Length && s < mats.Length; s++)
                {
                    var m = mats[s];
                    if (m == null || !d.isTris[s] || d.idx[s].Length == 0) { skipped++; continue; }
                    bool atlas = d.uvInRange[s] && MaterialEligible(m);
                    list.Add(new Item { r = r, sub = s, m = m, atlas = atlas });
                    if (atlas) { atlasSubs++; if (tileSet.Add(m)) tileMats.Add(m); }
                    else { specialSubs++; specialUse.TryGetValue(m, out int c); specialUse[m] = c + 1; }
                }
            }
        }

        tileMats.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        var tiles = new List<Tile>(); var tileOf = new Dictionary<Material, Tile>();
        foreach (var m in tileMats)
        {
            var tex = (Texture2D)m.GetTexture("_Albedo_Map");
            int f = 1; while (tex.width / f > MaxTile) f *= 2;
            var t = new Tile { mat = m, tex = tex, w = tex.width / f, h = tex.height / f };
            tiles.Add(t); tileOf[m] = t;
        }
        if (tiles.Count == 0) return "Nothing eligible for the atlas.";
        if (!Pack(tiles, out int aw, out int ah)) return "Tiles do not fit into a " + MaxAtlas + " atlas.";

        sb.AppendLine("ATLAS " + aw + " x " + ah + " (tile cap " + MaxTile + ", gutter " + Gutter + ") with " + tiles.Count + " tiles:");
        foreach (var t in tiles) sb.AppendLine("  " + t.mat.name + "  " + t.w + "x" + t.h + "  <- " + t.tex.name);
        sb.AppendLine("Submeshes into atlas: " + atlasSubs + " | kept on own material: " + specialSubs + " | skipped: " + skipped);
        sb.AppendLine("Kept-separate materials:");
        foreach (var kv in specialUse) sb.AppendLine("  " + kv.Key.name + " x" + kv.Value);
        if (!apply) return sb.ToString();

        // ---------------- apply ----------------
        AssetDatabase.DeleteAsset(OutDir);
        Directory.CreateDirectory(FullPath(OutDir));
        AssetDatabase.Refresh();

        var alb = new Color32[aw * ah]; var emi = new Color32[aw * ah]; var nrm = new Color32[aw * ah];
        var grey = new Color32(128, 128, 128, 255); var black = new Color32(0, 0, 0, 255); var flat = new Color32(128, 128, 255, 255);
        for (int i = 0; i < alb.Length; i++) { alb[i] = grey; emi[i] = black; nrm[i] = flat; }
        foreach (var t in tiles)
        {
            BakeTilePixels(t);
            int x0 = t.sx - Gutter, y0 = t.sy - Gutter, sw = t.w + 2 * Gutter, sh = t.h + 2 * Gutter;
            for (int y = 0; y < sh; y++)
            {
                int srcY = Mathf.Clamp(y - Gutter, 0, t.h - 1);
                int dstRow = (y0 + y) * aw + x0;
                for (int x = 0; x < sw; x++)
                {
                    int si = srcY * t.w + Mathf.Clamp(x - Gutter, 0, t.w - 1);
                    alb[dstRow + x] = t.alb[si];
                    if (t.emi != null) emi[dstRow + x] = t.emi[si];
                    if (t.nrm != null) nrm[dstRow + x] = t.nrm[si];
                }
            }
            t.alb = t.emi = t.nrm = null;
        }

        var albTex = WriteAtlas("Neighborhood_Albedo", alb, aw, ah, 0);
        var emiTex = WriteAtlas("Neighborhood_Emission", emi, aw, ah, 1);
        var nrmTex = WriteAtlas("Neighborhood_Normal", nrm, aw, ah, 2);

        Material template = null;
        foreach (var m in tileMats) if (m.shader.name == "Synty/Generic_Basic" && F(m, "_AlphaClip", 0) > 0.5f) { template = m; break; }
        if (template == null) template = tileMats[0];
        var atlasMat = new Material(template) { name = "Neighborhood_Atlas" };
        atlasMat.SetTexture("_Albedo_Map", albTex);
        if (atlasMat.HasProperty("_MainTex")) atlasMat.SetTexture("_MainTex", albTex);
        atlasMat.SetTexture("_Emission_Map", emiTex);
        atlasMat.SetTexture("_Normal_Map", nrmTex);
        atlasMat.SetTextureScale("_Albedo_Map", Vector2.one); atlasMat.SetTextureOffset("_Albedo_Map", Vector2.zero);
        atlasMat.SetColor("_BaseColor", Color.white);
        SetF(atlasMat, "_Enable_Emission", 1); atlasMat.SetColor("_Emission_Color", Color.white);
        SetF(atlasMat, "_Normal_Amount", 1); SetF(atlasMat, "_Smoothness", 0.1f); SetF(atlasMat, "_Metallic", 0);
        SetF(atlasMat, "_AlphaClip", 1); SetF(atlasMat, "_BUILTIN_AlphaClip", 1); SetF(atlasMat, "_Alpha_Clip_Threshold", 0.5f);
        atlasMat.EnableKeyword("_ALPHATEST_ON"); atlasMat.EnableKeyword("_EMISSION"); atlasMat.EnableKeyword("_NORMALMAP");
        AssetDatabase.CreateAsset(atlasMat, OutDir + "/Neighborhood_Atlas.mat");

        // scene parent
        var old = root.Find(MergedName); if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        var mergedRoot = new GameObject(MergedName);
        Undo.RegisterCreatedObjectUndo(mergedRoot, "Neighborhood merge");
        mergedRoot.transform.SetParent(root, false);

        sb.AppendLine();
        sb.AppendLine("MERGED MESHES:");
        foreach (var gname in Groups)
        {
            if (!items.TryGetValue(gname, out var list)) continue;
            var buckets = new Dictionary<string, Bucket>();
            long srcVerts = 0; var seenMeshes = new HashSet<Mesh>();
            foreach (var it in list)
            {
                var r = it.r; var mesh = r.GetComponent<MeshFilter>().sharedMesh; var d = Data(mesh);
                string key = (int)r.shadowCastingMode + "_" + (r.receiveShadows ? 1 : 0);
                if (!buckets.TryGetValue(key, out var b)) { b = new Bucket { first = r }; buckets[key] = b; }
                var M = r.transform.localToWorldMatrix; var N = M.inverse.transpose; bool flip = M.determinant < 0;
                Vector4 rect = it.atlas ? tileOf[it.m].uvRect : default(Vector4);
                var tris = it.atlas ? b.atlasTris : GetList(b.special, it.m);
                var idx = d.idx[it.sub]; var map = new int[d.v.Length];
                for (int i = 0; i < map.Length; i++) map[i] = -1;
                for (int i = 0; i < idx.Length; i++)
                {
                    int vi = idx[i]; if (map[vi] >= 0) continue;
                    map[vi] = b.p.Count;
                    b.p.Add(M.MultiplyPoint3x4(d.v[vi]));
                    b.n.Add(d.n.Length == d.v.Length ? N.MultiplyVector(d.n[vi]).normalized : Vector3.up);
                    if (d.t.Length == d.v.Length)
                    {
                        var tt = d.t[vi]; var tv = M.MultiplyVector(new Vector3(tt.x, tt.y, tt.z)).normalized;
                        b.t.Add(new Vector4(tv.x, tv.y, tv.z, flip ? -tt.w : tt.w));
                    }
                    else b.t.Add(new Vector4(1, 0, 0, 1));
                    var u = d.uv.Length == d.v.Length ? d.uv[vi] : Vector2.zero;
                    if (it.atlas) u = new Vector2(rect.x + Mathf.Clamp01(u.x) * rect.z, rect.y + Mathf.Clamp01(u.y) * rect.w);
                    b.uv.Add(u);
                }
                for (int i = 0; i < idx.Length; i += 3)
                {
                    int a0 = map[idx[i]], a1 = map[idx[i + 1]], a2 = map[idx[i + 2]];
                    tris.Add(a0); if (flip) { tris.Add(a2); tris.Add(a1); } else { tris.Add(a1); tris.Add(a2); }
                }
                if (seenMeshes.Add(mesh)) { }
                srcVerts += d.v.Length;
            }

            int n = 0;
            foreach (var kv in buckets)
            {
                var b = kv.Value; var r0 = b.first;
                var mesh = new Mesh { name = gname + "_Merged" + (n == 0 ? "" : "_" + n), indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(b.p); mesh.SetNormals(b.n); mesh.SetTangents(b.t); mesh.SetUVs(0, b.uv);
                var subs = new List<List<int>>(); var mats = new List<Material>();
                if (b.atlasTris.Count > 0) { subs.Add(b.atlasTris); mats.Add(atlasMat); }
                var keys = new List<Material>(b.special.Keys);
                keys.Sort((x, y) => x.renderQueue != y.renderQueue ? x.renderQueue.CompareTo(y.renderQueue) : string.CompareOrdinal(x.name, y.name));
                foreach (var k in keys) { subs.Add(b.special[k]); mats.Add(k); }
                mesh.subMeshCount = subs.Count;
                for (int i = 0; i < subs.Count; i++) mesh.SetTriangles(subs[i], i, false);
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, OutDir + "/" + mesh.name + ".asset");

                var go = new GameObject(mesh.name);
                go.layer = r0.gameObject.layer;
                go.transform.SetParent(mergedRoot.transform, false);
                GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(r0.gameObject));
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats.ToArray();
                mr.shadowCastingMode = r0.shadowCastingMode; mr.receiveShadows = r0.receiveShadows;
                mr.lightProbeUsage = r0.lightProbeUsage; mr.reflectionProbeUsage = r0.reflectionProbeUsage;
                mr.motionVectorGenerationMode = r0.motionVectorGenerationMode;
                long tri = 0; foreach (var s in subs) tri += s.Count / 3;
                sb.AppendLine("  " + mesh.name + ": " + b.p.Count + " verts, " + tri + " tris, " + mats.Count + " material(s)"
                              + " [shadows " + r0.shadowCastingMode + ", receive " + r0.receiveShadows + "]");
                n++;
            }
            sb.AppendLine("  (" + gname + " source: " + list.Count + " submeshes, " + srcVerts + " verts as drawn)");
            var gt = root.Find(gname);
            Undo.RecordObject(gt.gameObject, "Disable original " + gname);
            gt.gameObject.SetActive(false);
        }
        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(rootGo.scene);
        sb.AppendLine("Originals kept but disabled. Scene NOT saved - check it, then Ctrl+S.");
        return sb.ToString();
    }

    static List<int> GetList(Dictionary<Material, List<int>> d, Material m)
    {
        if (!d.TryGetValue(m, out var l)) { l = new List<int>(); d[m] = l; }
        return l;
    }

    static void SetF(Material m, string n, float v) { if (m.HasProperty(n)) m.SetFloat(n, v); }

    // kind: 0 albedo (sRGB, alpha), 1 emission (sRGB), 2 normal map (linear)
    static Texture2D WriteAtlas(string name, Color32[] px, int w, int h, int kind)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels32(px);
        string path = OutDir + "/" + name + ".png";
        File.WriteAllBytes(FullPath(path), t.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = kind == 2 ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.sRGBTexture = kind != 2;
        imp.alphaSource = kind == 0 ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        imp.alphaIsTransparency = kind == 0;
        imp.mipmapEnabled = true; imp.streamingMipmaps = false;
        imp.wrapMode = TextureWrapMode.Clamp; imp.filterMode = FilterMode.Trilinear; imp.anisoLevel = 4;
        imp.maxTextureSize = MaxAtlas; imp.npotScale = TextureImporterNPOTScale.None;
        imp.textureCompression = TextureImporterCompression.Compressed; imp.crunchedCompression = false;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    public static string Restore()
    {
        var rootGo = GameObject.Find(RootName);
        if (rootGo == null) return "No '" + RootName + "' object.";
        var root = rootGo.transform; int n = 0;
        foreach (var g in Groups) { var t = root.Find(g); if (t != null && !t.gameObject.activeSelf) { t.gameObject.SetActive(true); n++; } }
        var m = root.Find(MergedName); if (m != null) m.gameObject.SetActive(false);
        return "Re-enabled " + n + " original group(s); merged object disabled (not deleted).";
    }
}
