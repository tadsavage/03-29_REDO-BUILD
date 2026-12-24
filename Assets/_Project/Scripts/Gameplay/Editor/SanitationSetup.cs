#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Sanitation > Build Items (2026-12-24): the Sanitation Jack with the blue bin after Mr Savage's picture, the three yard dumpsters, the broom and
/// the litter; items 1005-1008 and their places in the build menu; a <see cref="TrashBin"/> on the two trash cans. Re-runnable, assets are updated in place.
/// Colours and letters: Art/Tools/sanitation_art.ps1. Save Main.unity afterwards.
/// </summary>
public static class SanitationSetup
{
    const string Dir = "Assets/_Project/Models/Sanitation", Res = "Assets/_Project/Resources/Sanitation", Items = "Assets/_Project/ScriptableObjects/PrefabSOs";
    const string RegistryPath = "Assets/_Project/ScriptableObjects/Obj Data Registry.asset", PlainJack = "Assets/_Project/Prefabs/MHE/PltJack_FULL.prefab";

    enum Swatch { Blue, BlueDark, Green, GreenDark, Brown, BrownDark, Grey, GreyDark, Black, Yellow, Board, BoardDark, Film, Red, Paper, Metal }

    // ── mesh writer: every face has its own corners, so the shading is flat ──────────────────────────────

    class Shape
    {
        readonly List<Vector3> _v = new(); readonly List<Vector2> _uv = new(); readonly List<int> _t = new();

        static Vector2 Uv(Swatch s) => new(((int)s + 0.5f) / 16f, 1f - 32f / 512f);

        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 outward)
        {
            if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f) { (b, c) = (c, b); (ub, uc) = (uc, ub); }
            int n = _v.Count; _v.Add(a); _v.Add(b); _v.Add(c); _uv.Add(ua); _uv.Add(ub); _uv.Add(uc); _t.Add(n); _t.Add(n + 1); _t.Add(n + 2);
        }

        public void Face(Swatch s, Vector3 outward, params Vector3[] ring) { var u = Uv(s); for (int i = 2; i < ring.Length; i++) Tri(ring[0], ring[i - 1], ring[i], u, u, u, outward); }

        /// <summary>A piece of the picture (pixels from the top left): corners bottom left, bottom right, top right, top left as read.</summary>
        public void Picture(Rect px, Vector3 outward, Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl)
        {
            float x0 = px.xMin / 1024f, x1 = px.xMax / 1024f, y1 = 1f - px.yMin / 512f, y0 = 1f - px.yMax / 512f;
            Vector2 a = new(x0, y0), b = new(x1, y0), c = new(x1, y1), d = new(x0, y1);
            Tri(bl, br, tr, a, b, c, outward); Tri(bl, tr, tl, a, c, d, outward);
        }

        public void Block(Swatch s, Vector3 min, Vector3 max)
        {
            Vector3 P(int x, int y, int z) => new(x == 0 ? min.x : max.x, y == 0 ? min.y : max.y, z == 0 ? min.z : max.z);
            Face(s, Vector3.left, P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1)); Face(s, Vector3.right, P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1));
            Face(s, Vector3.down, P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1)); Face(s, Vector3.up, P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1));
            Face(s, Vector3.back, P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0)); Face(s, Vector3.forward, P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1));
        }

        /// <summary>A board lying anywhere: centre, turn, size.</summary>
        public void Slab(Swatch top, Swatch side, Vector3 at, Quaternion q, Vector3 size)
        {
            Vector3 P(float x, float y, float z) => at + q * new Vector3(x * size.x, y * size.y, z * size.z) * 0.5f;
            Face(top, q * Vector3.up, P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1)); Face(side, q * Vector3.down, P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1));
            Face(side, q * Vector3.left, P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1)); Face(side, q * Vector3.right, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1));
            Face(side, q * Vector3.back, P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1)); Face(side, q * Vector3.forward, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1));
        }

        public void Pipe(Swatch s, Vector3 from, Vector3 to, float r0, float r1, int n)
        {
            var axis = (to - from).normalized; var side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.forward : Vector3.up).normalized; var up = Vector3.Cross(side, axis);
            Vector3 D(int i) { float a = i * Mathf.PI * 2f / n; return side * Mathf.Cos(a) + up * Mathf.Sin(a); }
            var lo = new Vector3[n]; var hi = new Vector3[n];
            for (int i = 0; i < n; i++) { lo[i] = from + D(i) * r0; hi[i] = to + D(i) * r1; }
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; Face(s, D(i) + D(j), lo[i], lo[j], hi[j], hi[i]); }
            Face(s, -axis, lo); Face(s, axis, hi);
        }

        /// <summary>A crumpled ball: a sphere with every corner pushed in or out.</summary>
        public void Lump(Swatch a, Swatch b, Vector3 at, Vector3 size, int around, int rows, float rough, int seed)
        {
            var rng = new System.Random(seed); var p = new Vector3[rows + 1, around];
            for (int r = 0; r <= rows; r++)
                for (int i = 0; i < around; i++)
                {
                    float th = r * Mathf.PI / rows, ph = (i + (r % 2) * 0.5f) * Mathf.PI * 2f / around, k = 1f - rough * (float)rng.NextDouble();
                    p[r, i] = r == 0 || r == rows ? Vector3.up * Mathf.Cos(th) : new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)) * k;
                }
            for (int r = 0; r < rows; r++)
                for (int i = 0; i < around; i++)
                {
                    int j = (i + 1) % around; Vector3 mid = (p[r, i] + p[r + 1, j]) * 0.5f; Vector3 V(Vector3 x) => at + Vector3.Scale(x, size) * 0.5f;
                    var c = rng.NextDouble() < 0.7 ? a : b;
                    Face(c, mid, V(p[r, i]), V(p[r + 1, i]), V(p[r + 1, j])); Face(c, mid, V(p[r, i]), V(p[r + 1, j]), V(p[r, j]));
                }
        }

        public Mesh Save(string name, string dir = Dir)
        {
            string path = $"{dir}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = mesh == null;
            if (fresh) mesh = new Mesh();
            mesh.Clear(); mesh.name = name;
            mesh.SetVertices(_v); mesh.SetUVs(0, _uv); mesh.SetTriangles(_t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }

    // ── the bin: long along X, its front toward -Z, standing on Y 0 ──────────────────────────────────────

    /// <summary>After the picture: two feet, straight walls, a wide flat rim, and along the front a ledge with a sloped top and an open end.</summary>
    static void Bin(Shape m, Swatch main, Swatch dark, float length, float depth, float height, float ledge, bool bothSides)
    {
        float x = length * 0.5f, z = depth * 0.5f, foot = 0.06f * height / 0.8f, rim = 0.10f * height / 0.8f, lip = 0.05f, wall = 0.045f, top = height - rim;
        foreach (int s in new[] { -1, 1 }) m.Block(main, new Vector3(s * (x - 0.17f) - 0.13f, 0f, -z + 0.03f), new Vector3(s * (x - 0.17f) + 0.13f, foot, z - 0.03f));

        foreach (int s in new[] { -1, 1 })
        {
            m.Face(main, Vector3.forward * s, new Vector3(-x, foot, s * z), new Vector3(x, foot, s * z), new Vector3(x, top, s * z), new Vector3(-x, top, s * z));
            m.Face(main, Vector3.right * s, new Vector3(s * x, foot, -z), new Vector3(s * x, foot, z), new Vector3(s * x, top, z), new Vector3(s * x, top, -z));
            m.Face(dark, Vector3.back * s, new Vector3(-x + wall, foot, s * (z - wall)), new Vector3(x - wall, foot, s * (z - wall)), new Vector3(x - wall, height, s * (z - wall)), new Vector3(-x + wall, height, s * (z - wall)));
            m.Face(dark, Vector3.left * s, new Vector3(s * (x - wall), foot, -z + wall), new Vector3(s * (x - wall), foot, z - wall), new Vector3(s * (x - wall), height, z - wall), new Vector3(s * (x - wall), height, -z + wall));
        }
        m.Face(dark, Vector3.down, new Vector3(-x, foot, -z), new Vector3(x, foot, -z), new Vector3(x, foot, z), new Vector3(-x, foot, z));
        m.Face(dark, Vector3.up, new Vector3(-x, foot + 0.02f, -z), new Vector3(x, foot + 0.02f, -z), new Vector3(x, foot + 0.02f, z), new Vector3(-x, foot + 0.02f, z));

        float ox = x + lip, oz = z + lip, ix = x - wall, iz = z - wall;
        Vector3 R(float a, float y, float b) => new(a, y, b);
        foreach (int s in new[] { -1, 1 })
        {
            m.Face(main, Vector3.up, R(-ox, height, s * oz), R(ox, height, s * oz), R(ix, height, s * iz), R(-ix, height, s * iz));
            m.Face(main, Vector3.up, R(s * ox, height, -oz), R(s * ox, height, oz), R(s * ix, height, iz), R(s * ix, height, -iz));
            m.Face(main, Vector3.forward * s, R(-ox, top, s * oz), R(ox, top, s * oz), R(ox, height, s * oz), R(-ox, height, s * oz));
            m.Face(main, Vector3.right * s, R(s * ox, top, -oz), R(s * ox, top, oz), R(s * ox, height, oz), R(s * ox, height, -oz));
            m.Face(dark, Vector3.down, R(-ox, top, s * oz), R(ox, top, s * oz), R(x, top, s * z), R(-x, top, s * z));
            m.Face(dark, Vector3.down, R(s * ox, top, -oz), R(s * ox, top, oz), R(s * x, top, z), R(s * x, top, -z));
        }

        foreach (int s in bothSides ? new[] { -1, 1 } : new[] { -1 })
        {
            float a = -x, b = x - 0.10f, y0 = height * 0.32f, y1 = height * 0.36f, y2 = height * 0.60f, y3 = height * 0.70f; var o = Vector3.forward * s;
            Vector3 L(float px, float y, float d) => new(-s * px, y, s * (z + d));
            m.Face(main, o + Vector3.up, L(a, y3, 0f), L(b, y3, 0f), L(b, y2, ledge), L(a, y2, ledge));
            m.Face(main, o, L(a, y1, ledge), L(b, y1, ledge), L(b, y2, ledge), L(a, y2, ledge));
            m.Face(dark, o * 0.3f + Vector3.down, L(a, y0, 0f), L(b, y0, 0f), L(b, y1, ledge), L(a, y1, ledge));
            m.Face(main, Vector3.right * s, L(a, y0, 0f), L(a, y1, ledge), L(a, y2, ledge), L(a, y3, 0f));
            m.Face(main, Vector3.left * s, L(b, y0, 0f), L(b, y1, ledge), L(b, y2, ledge), L(b, y3, 0f));
            m.Face(Swatch.Black, Vector3.left * s, L(b + 0.003f, y1 + 0.02f, 0.012f), L(b + 0.003f, y1 + 0.02f, ledge - 0.015f), L(b + 0.003f, y2 - 0.02f, ledge - 0.015f), L(b + 0.003f, y2 - 0.02f, 0.012f));
            float sy = height * 0.80f, sh = height * 0.065f, sw = sh * 160f / 96f, sx = -x + 0.05f + sw;
            m.Picture(new Rect(0, 416, 160, 96), o, L(sx - sw, sy - sh, 0.003f), L(sx + sw, sy - sh, 0.003f), L(sx + sw, sy + sh, 0.003f), L(sx - sw, sy + sh, 0.003f));
        }
    }

    // ── what lies in it and on the floor ─────────────────────────────────────────────────────────────────

    /// <summary>A heap 1 x 1 m, its middle about 0.12 m high, for the inside of a bin.</summary>
    static Mesh Heap(TrashKind kind)
    {
        var m = new Shape(); var rng = new System.Random(5 + (int)kind); float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        m.Block(kind == TrashKind.Plastic ? Swatch.Metal : kind == TrashKind.Wood ? Swatch.BoardDark : Swatch.GreyDark, new Vector3(-0.5f, -0.3f, -0.5f), new Vector3(0.5f, 0f, 0.5f));
        for (int i = 0; i < 16; i++)
        {
            var at = new Vector3(-0.375f + (i % 4) * 0.25f + R(-0.05f, 0.05f), R(0f, 0.05f), -0.375f + (i / 4) * 0.25f + R(-0.05f, 0.05f));
            if (kind == TrashKind.Wood) m.Slab(i % 3 == 0 ? Swatch.BoardDark : Swatch.Board, Swatch.BoardDark, at + Vector3.up * 0.04f, Quaternion.Euler(R(-14, 14), R(0, 180), R(-10, 10)), new Vector3(0.42f, 0.035f, 0.10f));
            else if (kind == TrashKind.Plastic) m.Lump(Swatch.Film, Swatch.Metal, at, new Vector3(R(0.28f, 0.36f), R(0.16f, 0.26f), R(0.28f, 0.36f)), 6, 4, 0.45f, i);
            else m.Lump(i % 4 == 0 ? Swatch.Red : i % 4 == 1 ? Swatch.Paper : i % 4 == 2 ? Swatch.Black : Swatch.Yellow, i % 4 == 2 ? Swatch.GreyDark : Swatch.Paper, at, new Vector3(R(0.2f, 0.34f), R(0.14f, 0.24f), R(0.2f, 0.34f)), 6, 4, 0.4f, i);
        }
        return m.Save("Heap" + kind);
    }

    static void Litter()
    {
        var film = new Shape(); film.Lump(Swatch.Film, Swatch.Metal, new Vector3(0f, 0.075f, 0f), new Vector3(0.46f, 0.17f, 0.34f), 8, 5, 0.5f, 3); film.Save("LitterFilm", Res);
        var can = new Shape(); can.Pipe(Swatch.Red, new Vector3(-0.055f, 0.036f, 0f), new Vector3(0.055f, 0.036f, 0f), 0.036f, 0.036f, 8);
        can.Pipe(Swatch.Metal, new Vector3(0.055f, 0.036f, 0f), new Vector3(0.066f, 0.036f, 0f), 0.034f, 0.026f, 8); can.Pipe(Swatch.Metal, new Vector3(-0.066f, 0.036f, 0f), new Vector3(-0.055f, 0.036f, 0f), 0.026f, 0.034f, 8); can.Save("LitterCan", Res);
        var paper = new Shape(); paper.Lump(Swatch.Paper, Swatch.Metal, new Vector3(0f, 0.055f, 0f), new Vector3(0.15f, 0.12f, 0.14f), 6, 4, 0.4f, 11); paper.Save("LitterPaper", Res);
        var board = new Shape(); board.Slab(Swatch.Board, Swatch.BoardDark, new Vector3(0f, 0.025f, 0f), Quaternion.identity, new Vector3(0.62f, 0.03f, 0.10f));
        board.Slab(Swatch.BoardDark, Swatch.Board, new Vector3(0.20f, 0.052f, 0.03f), Quaternion.Euler(0f, 62f, 4f), new Vector3(0.24f, 0.025f, 0.08f)); board.Save("LitterBoard", Res);
        var bag = new Shape(); bag.Lump(Swatch.Black, Swatch.GreyDark, new Vector3(0f, -0.30f, 0f), new Vector3(0.44f, 0.52f, 0.42f), 8, 6, 0.22f, 21); bag.Pipe(Swatch.Black, new Vector3(0f, -0.09f, 0f), new Vector3(0f, 0.04f, 0f), 0.035f, 0.075f, 6); bag.Save("TrashBag", Res);
        var load = new Shape(); for (int i = 0; i < 4; i++) load.Slab(i % 2 == 0 ? Swatch.Board : Swatch.BoardDark, Swatch.BoardDark, new Vector3(0f, 0.02f + i * 0.04f, 0f), Quaternion.Euler(0f, i * 9f - 12f, 0f), new Vector3(0.75f, 0.035f, 0.11f)); load.Save("BoardStack", Res);
    }

    static Mesh BroomMesh()
    {   // stands on its bristles like Resources/Bathrooms/Mop stands on its head: Y 0 is the floor
        var m = new Shape();
        m.Pipe(Swatch.Board, new Vector3(0f, 0.15f, 0f), new Vector3(0f, 1.55f, 0f), 0.017f, 0.015f, 6);
        m.Block(Swatch.Red, new Vector3(-0.19f, 0.12f, -0.035f), new Vector3(0.19f, 0.17f, 0.035f));
        m.Face(Swatch.Yellow, Vector3.back, new Vector3(-0.22f, 0f, -0.05f), new Vector3(0.22f, 0f, -0.05f), new Vector3(0.18f, 0.12f, -0.03f), new Vector3(-0.18f, 0.12f, -0.03f));
        m.Face(Swatch.Yellow, Vector3.forward, new Vector3(-0.22f, 0f, 0.05f), new Vector3(0.22f, 0f, 0.05f), new Vector3(0.18f, 0.12f, 0.03f), new Vector3(-0.18f, 0.12f, 0.03f));
        foreach (int s in new[] { -1, 1 }) m.Face(Swatch.Yellow, Vector3.right * s, new Vector3(s * 0.22f, 0f, -0.05f), new Vector3(s * 0.22f, 0f, 0.05f), new Vector3(s * 0.18f, 0.12f, 0.03f), new Vector3(s * 0.18f, 0.12f, -0.03f));
        return m.Save("Broom");
    }

    // ── assets ───────────────────────────────────────────────────────────────────────────────────────────

    [MenuItem("Tools/Sanitation/Build Items")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(Dir); Directory.CreateDirectory(Res);
        var mat = Atlas();
        Litter();
        var heaps = new[] { Heap(TrashKind.Plastic), Heap(TrashKind.Wood), Heap(TrashKind.Garbage) };
        var broomRoot = new GameObject("Broom"); Part(broomRoot.transform, "Broom", BroomMesh(), mat, Vector3.zero);
        var broom = PrefabUtility.SaveAsPrefabAsset(broomRoot, $"{Res}/Broom.prefab"); Object.DestroyImmediate(broomRoot);

        var made = new List<ObjDataSO> { Jack(mat, heaps, broom) };
        made.Add(Dumpster(mat, heaps, 1006, TrashKind.Plastic, Swatch.Green, Swatch.GreenDark));
        made.Add(Dumpster(mat, heaps, 1007, TrashKind.Wood, Swatch.Brown, Swatch.BrownDark));
        made.Add(Dumpster(mat, heaps, 1008, TrashKind.Garbage, Swatch.Grey, Swatch.GreyDark));

        foreach (int id in new[] { 36, 67 })
        {
            var so = Registry.GetByID(id); string path = AssetDatabase.GetAssetPath(so.prefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            if (!root.TryGetComponent(out TrashBin bin)) bin = root.AddComponent<TrashBin>();
            bin.Setup(LitterRules.CanCapacity, null, null, 0f, 0f);
            PrefabUtility.SaveAsPrefabAsset(root, path); PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        AddToMenu(made[0], "Vehicles"); for (int i = 1; i < made.Count; i++) AddToMenu(made[i], "Flavor");
    }

    static ObjDataRegistry Registry => AssetDatabase.LoadAssetAtPath<ObjDataRegistry>(RegistryPath);

    static ObjDataSO Jack(Material mat, Mesh[] heaps, GameObject broom)
    {
        const float L = 1.55f, D = 0.80f, H = 0.80f, Ledge = 0.075f;
        var body = new Shape(); Bin(body, Swatch.Blue, Swatch.BlueDark, L, D, H, Ledge, true);
        var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlainJack));
        root.name = "SanitationJack";
        // The forks run back from the machine: the bin lies along them, its long side to the left and right.
        var bin = Part(root.transform, "TrashBin", body.Save("SanitationBin"), mat, new Vector3(0f, 0.20f, -1.72f));
        bin.localRotation = Quaternion.Euler(0f, 90f, 0f);
        var tb = bin.gameObject.AddComponent<TrashBin>();
        tb.Setup(LitterRules.JackCapacity, null, Fills(bin, heaps, mat, L - 0.09f, D - 0.09f), 0.12f, 0.64f);

        var plates = new List<MeshFilter>();
        MeshFilter Plate(Vector3 at, float yaw) { var t = Part(bin, "Number", null, mat, at); t.localRotation = Quaternion.Euler(0f, yaw, 0f); var f = t.GetComponent<MeshFilter>(); plates.Add(f); return f; }
        Plate(new Vector3(0f, H * 0.48f, -D * 0.5f - Ledge - 0.004f), 0f); Plate(new Vector3(0f, H * 0.48f, D * 0.5f + Ledge + 0.004f), 180f);
        Plate(new Vector3(L * 0.5f + 0.004f, H * 0.50f, 0f), -90f); Plate(new Vector3(-L * 0.5f - 0.004f, H * 0.50f, 0f), 90f);

        // Broom, mop and bucket ride between the bin and the machine.
        Transform Tool(GameObject prefab, Vector3 at, Quaternion q) { var t = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform)).transform; t.localPosition = at; t.localRotation = q; return t; }
        var b = Tool(broom, new Vector3(0.24f, 0.24f, -0.80f), Quaternion.Euler(4f, 90f, 0f));
        var mop = Tool(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/Bathrooms/Mop.prefab"), new Vector3(-0.12f, 0.34f, -0.68f), Quaternion.Euler(4f, 0f, 3f));
        var bucket = Tool(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/Bathrooms/Bucket.prefab"), new Vector3(-0.12f, 0.20f, -0.66f), Quaternion.identity);
        root.AddComponent<SanitationJack>().Setup(tb, b, mop, bucket, plates.ToArray(), 0.075f);

        var plain = Registry.GetByID(50);
        var so = Item("SanitationJack", 1005, "Sanitation Jack", 1900, 8, "Vehicles", plain.GL_Line, out bool fresh);
        so.footprint = plain.footprint; so.objHeight = plain.objHeight; so.allowedAgents = plain.allowedAgents; so.pathfindingClear = plain.pathfindingClear; so.navArea = plain.navArea;
        return Finish(so, fresh, root, "Assets/_Project/Prefabs/MHE/SanitationJack.prefab", "SanitationJack");
    }

    static ObjDataSO Dumpster(Material mat, Mesh[] heaps, int id, TrashKind kind, Swatch main, Swatch dark)
    {
        const float L = 2.35f, D = 1.10f, H = 1.20f, Ledge = 0.10f;
        var body = new Shape(); Bin(body, main, dark, L, D, H, Ledge, false);
        // the word on the ledge and across the back
        var word = new Rect((int)kind * 340, 320, 340, 96); float w = 0.50f, h = w * 96f / 340f, y = H * 0.48f;
        foreach (int s in new[] { -1, 1 })
        {
            float z = s * (D * 0.5f + (s < 0 ? Ledge : 0f) + 0.004f), k = s < 0 ? 1f : 1.3f; Vector3 P(float x, float up) => new(-s * x * k, y + up * k, z);
            body.Picture(word, Vector3.forward * s, P(-w, -h), P(w, -h), P(w, h), P(-w, h));
        }
        // two lids: one shut, one thrown open so you can see how full it is
        float lx = L * 0.5f - 0.02f, back = D * 0.5f;
        body.Slab(dark, dark, new Vector3(-lx * 0.5f, H + 0.03f, 0f), Quaternion.identity, new Vector3(lx - 0.02f, 0.045f, D + 0.08f));
        body.Slab(dark, dark, new Vector3(lx * 0.5f, H + 0.50f, back + 0.22f), Quaternion.Euler(-68f, 0f, 0f), new Vector3(lx - 0.02f, 0.045f, D + 0.04f));
        string name = kind + "Dumpster";
        var root = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        root.GetComponent<MeshFilter>().sharedMesh = body.Save(name); root.GetComponent<MeshRenderer>().sharedMaterial = mat;
        var box = root.AddComponent<BoxCollider>(); box.center = new Vector3(0f, H * 0.5f, 0f); box.size = new Vector3(L, H, D);
        root.AddComponent<TrashBin>().Setup(LitterRules.DumpsterCapacity, kind, Fills(root.transform, heaps, mat, L - 0.1f, D - 0.1f), 0.12f, H - 0.12f);
        root.AddComponent<PlacedObject>(); root.AddComponent<BuildingData>(); root.AddComponent<BuildingHighlighter>();

        var so = Item(name, id, kind + " Dumpster", 400, 2, "Flavor", "Sanitation", out bool fresh);
        so.footprint = new Vector2Int(2, 1); so.objHeight = 1.3f; so.yardGroundOnly = true; so.standsInYard = true;
        return Finish(so, fresh, root, $"Assets/_Project/Prefabs/Flavor/{name}.prefab", name);
    }

    static Transform[] Fills(Transform bin, Mesh[] heaps, Material mat, float x, float z)
    {
        var t = new Transform[heaps.Length];
        for (int i = 0; i < t.Length; i++) { t[i] = Part(bin, "Fill" + (TrashKind)i, heaps[i], mat, Vector3.zero); t[i].localScale = new Vector3(x, 1f, z); t[i].gameObject.SetActive(false); }
        return t;
    }

    static ObjDataSO Item(string file, int id, string name, int cost, int hourly, string category, string gl, out bool fresh)
    {
        string path = $"{Items}/{file}.asset";
        var so = AssetDatabase.LoadAssetAtPath<ObjDataSO>(path); fresh = so == null;
        if (fresh) { so = ScriptableObject.CreateInstance<ObjDataSO>(); AssetDatabase.CreateAsset(so, path); }
        so.id = id; so.objName = name; so.cost = cost; so.hourlyCost = hourly; so.category = category; so.GL_Line = gl;
        return so;
    }

    static ObjDataSO Finish(ObjDataSO so, bool fresh, GameObject root, string prefabPath, string file)
    {
        void Ref(Component c, string field) { var s = new SerializedObject(c); s.FindProperty(field).objectReferenceValue = so; s.ApplyModifiedPropertiesWithoutUndo(); }
        Ref(root.GetComponent<BuildingData>(), "objDataSO"); Ref(root.GetComponent<PlacedObject>(), "data");
        so.prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        EditorUtility.SetDirty(so);
        var registry = Registry;
        if (!registry.buttonSOs.Contains(so)) { registry.buttonSOs.Add(so); EditorUtility.SetDirty(registry); }
        return so;
    }

    static Transform Part(Transform root, string name, Mesh mesh, Material mat, Vector3 at)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(root, false); go.transform.localPosition = at;
        go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    static Material Atlas()
    {
        string tex = Dir + "/SanitationAtlas.png", path = Res + "/Sanitation.mat";
        AssetDatabase.ImportAsset(tex);
        if (AssetImporter.GetAtPath(tex) is TextureImporter ti && (ti.anisoLevel != 4 || ti.textureCompression != TextureImporterCompression.Uncompressed))
        { ti.anisoLevel = 4; ti.maxTextureSize = 1024; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport(); }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); mat.SetFloat("_Smoothness", 0.12f); mat.SetFloat("_Metallic", 0f); mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void AddToMenu(ObjDataSO so, string listName)
    {
        var menu = Object.FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
        if (menu == null) { Debug.LogError("[SanitationSetup] No BuildMenuUI in the open scene: open Main.unity and run again."); return; }
        var s = new SerializedObject(menu); var cats = s.FindProperty("categories");
        for (int i = 0; i < cats.arraySize; i++)
        {
            var cat = cats.GetArrayElementAtIndex(i);
            if (cat.FindPropertyRelative("displayName").stringValue != listName) continue;
            var list = cat.FindPropertyRelative("items");
            for (int k = 0; k < list.arraySize; k++) if (list.GetArrayElementAtIndex(k).objectReferenceValue == so) return;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = so;
            s.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
            return;
        }
        Debug.LogError($"[SanitationSetup] No {listName} list in the build menu.");
    }
}
#endif
