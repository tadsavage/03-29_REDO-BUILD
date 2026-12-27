using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Makes the manager's own glasses and the hard hat with Viking horns (2026-12-26) as ordinary avatar parts: low-poly shapes on the head bone, painted
/// from the shared atlas. Their weight is 0, so nobody on the crew gets them by chance. Running it again replaces them.</summary>
public static class ManagerPartsBuilder
{
    private const string Folder = ModularAvatarFinalizer.FinalizedAssetFolder, ItemFolder = "Assets/_Project/Resources/" + AvatarItemData.ResourceFolder;
    private const int Black = 0, Yellow = 5, Steel = 43, Bone = 54, Brown = 48;      // squares of the atlas (ManagerPalette)

    private sealed class Shape
    {
        public readonly List<Vector3> points = new(), normals = new();
        public readonly List<Vector2> uvs = new();
        public readonly List<int> solid = new(), glass = new();

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int square, bool isGlass = false)
        {
            // Scaled up first: Normalize() turns anything under 0.00001 into zero, a wire frame is that small, and a zero normal
            // makes an invalid pixel that bloom spreads over the whole screen.
            var n = Vector3.Cross((b - a) * 1000f, (c - a) * 1000f);
            if (n.sqrMagnitude < 1e-4f) n = Vector3.Cross((c - a) * 1000f, (d - a) * 1000f);
            n.Normalize();
            int at = points.Count;
            points.AddRange(new[] { a, b, c, d });
            var uv = new Vector2((square % ManagerPalette.Size + 0.5f) / ManagerPalette.Size, (square / ManagerPalette.Size + 0.5f) / ManagerPalette.Size);
            for (int i = 0; i < 4; i++) { normals.Add(n); uvs.Add(uv); }
            (isGlass ? glass : solid).AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3 });
        }

        /// <summary>A bent rod with flat sides. Closed = a ring.</summary>
        public void Rod(IReadOnlyList<Vector3> path, Func<float, float> radius, int sides, bool closed, int square)
        {
            int n = path.Count;
            var rings = new Vector3[n][];
            Vector3 side = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 before = path[closed ? (i + n - 1) % n : Mathf.Max(0, i - 1)], after = path[closed ? (i + 1) % n : Mathf.Min(n - 1, i + 1)];
                Vector3 along = (after - before).normalized;
                if (i == 0) side = Vector3.Cross(along, Mathf.Abs(along.z) > 0.9f ? Vector3.up : Vector3.forward).normalized;
                side = Vector3.ProjectOnPlane(side, along).normalized;
                Vector3 up = Vector3.Cross(along, side);
                float r = radius(n < 2 ? 0f : i / (n - 1f));
                rings[i] = Enumerable.Range(0, sides).Select(k => path[i] + (side * Mathf.Cos(k * Mathf.PI * 2f / sides) + up * Mathf.Sin(k * Mathf.PI * 2f / sides)) * r).ToArray();
            }
            for (int i = 0; i < (closed ? n : n - 1); i++)
                for (int k = 0; k < sides; k++)
                    Quad(rings[i][k], rings[i][(k + 1) % sides], rings[(i + 1) % n][(k + 1) % sides], rings[(i + 1) % n][k], square);
            if (closed) return;
            for (int k = 1; k + 1 < sides; k++)
            {
                Quad(rings[0][0], rings[0][k + 1], rings[0][k], rings[0][0], square);
                Quad(rings[n - 1][0], rings[n - 1][k], rings[n - 1][k + 1], rings[n - 1][0], square);
            }
        }
    }

    [MenuItem("Tools/Avatar Creator/Build Glasses + Horned Hard Hat")]
    public static void Build()
    {
        var lib = ModularAvatarAssembler.LoadLibrary();
        Make(lib, "glasses", "Wireframe", "Neutral_Glasses_ShadesBlack", false, Glasses(0.027f, 0.0225f, 2f, 0.0015f, 12, Steel));
        Make(lib, "glasses", "ThickFrame", "Neutral_Glasses_ShadesBlack", false, Glasses(0.030f, 0.0235f, 4f, 0.0045f, 12, Black));
        Make(lib, "glasses", "Safety", "Neutral_Glasses_ShadesBlack", false, Safety());
        Make(lib, "hat", "HardhatViking", "Neutral_Hat_HardhatYellow", true, Horns());
        EditorUtility.SetDirty(lib);

        Directory.CreateDirectory(ItemFolder);
        string path = ItemFolder + "/24HourVetHelmet.asset";
        var item = AssetDatabase.LoadAssetAtPath<AvatarItemData>(path);
        if (item == null) { item = ScriptableObject.CreateInstance<AvatarItemData>(); AssetDatabase.CreateAsset(item, path); }
        item.itemID = AvatarUnlockManager.VetHelmet;
        item.displayName = "24-Hour Vet Helmet";
        item.partObjectName = "Neutral_Hat_HardhatViking";
        item.isUnlockedByDefault = false;
        item.unlockHint = "survive your first 24 hours on the job";
        EditorUtility.SetDirty(item);
        AssetDatabase.SaveAssets();
        ManagerCatalog.Reload();
    }

    // ── Shapes: metres, Y up, the face looks toward +Z ──

    private static float Front(float x) => 0.139f - 3f * x * x;      // the face curves back to the sides

    private static List<Vector3> Rim(float middle, float w, float h, float square, int corners)
    {
        var ring = new List<Vector3>();
        for (int i = 0; i < corners; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / corners, c = Mathf.Cos(a), s = Mathf.Sin(a);
            float x = middle + Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / square) * w;
            ring.Add(new Vector3(x, 1.661f + Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2f / square) * h, Front(x)));
        }
        return ring;
    }

    private static void Temples(Shape s, float from, float thick, int square)
    {
        foreach (float side in new[] { -1f, 1f })
            s.Rod(new[] { new Vector3(side * from, 1.668f, Front(from)), new Vector3(side * 0.079f, 1.668f, 0.095f), new Vector3(side * 0.086f, 1.667f, 0.02f), new Vector3(side * 0.085f, 1.645f, -0.022f) },
                _ => thick, 4, false, square);
    }

    private static Shape Glasses(float w, float h, float square, float thick, int corners, int paint)
    {
        var s = new Shape();
        const float middle = 0.036f;
        foreach (float side in new[] { -1f, 1f }) s.Rod(Rim(side * middle, w, h, square, corners), _ => thick, thick > 0.003f ? 4 : 5, true, paint);
        float inner = middle - w;
        s.Rod(new[] { new Vector3(-inner, 1.666f, Front(inner)), new Vector3(0f, 1.670f, 0.143f), new Vector3(inner, 1.666f, Front(inner)) }, _ => thick, 4, false, paint);
        Temples(s, middle + w, thick, paint);
        return s;
    }

    private static Shape Safety()
    {
        var s = new Shape();
        var xs = new[] { -0.072f, -0.05f, -0.025f, -0.008f, 0.008f, 0.025f, 0.05f, 0.072f };
        float High(float x) => 1.690f;
        float Low(float x) => Mathf.Abs(x) < 0.01f ? 1.662f : 1.634f;
        Vector3 At(float x, float y) => new(x, y, Front(x) + 0.004f);
        for (int i = 0; i + 1 < xs.Length; i++)
            s.Quad(At(xs[i], Low(xs[i])), At(xs[i + 1], Low(xs[i + 1])), At(xs[i + 1], High(xs[i + 1])), At(xs[i], High(xs[i])), Yellow, true);
        s.Rod(xs.Select(x => At(x, High(x))).ToList(), _ => 0.0035f, 4, false, Yellow);
        foreach (float side in new[] { -1f, 1f })      // the shields at the sides
        {
            Vector3 a = At(side * 0.072f, 1.634f), b = At(side * 0.072f, 1.690f), c = new(side * 0.083f, 1.688f, 0.075f), d = new(side * 0.083f, 1.640f, 0.075f);
            s.Quad(a, b, c, d, Yellow, true);
            s.Rod(new[] { b, c }, _ => 0.003f, 4, false, Yellow);
        }
        foreach (float side in new[] { -1f, 1f })
            s.Rod(new[] { new Vector3(side * 0.083f, 1.688f, 0.075f), new Vector3(side * 0.087f, 1.672f, 0.02f), new Vector3(side * 0.085f, 1.645f, -0.022f) }, _ => 0.004f, 4, false, Yellow);
        return s;
    }

    private static Shape Horns()
    {
        var s = new Shape();
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 P(float x, float y, float z) => new(side * x, y, z);
            s.Rod(new[] { P(0.085f, 1.775f, 0.015f), P(0.114f, 1.782f, 0.015f) }, _ => 0.031f, 8, false, Brown);
            s.Rod(new[] { P(0.105f, 1.780f, 0.015f), P(0.140f, 1.789f, 0.017f), P(0.168f, 1.812f, 0.021f), P(0.183f, 1.846f, 0.027f), P(0.184f, 1.884f, 0.036f), P(0.174f, 1.918f, 0.046f) },
                t => Mathf.Lerp(0.025f, 0.0015f, Mathf.Pow(t, 1.15f)), 7, false, Bone);
        }
        return s;
    }

    // ── Into the avatar system ──

    private static void Make(AvatarPartLibrary lib, string slot, string variant, string like, bool keepLikeMesh, Shape shape)
    {
        string name = $"Neutral_{char.ToUpper(slot[0])}{slot.Substring(1)}_{variant}";
        var source = lib.finalizedParts.First(p => p != null && p.ObjectName == like);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(source.FinalizedPrefab);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        try
        {
            var r = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(x => x.name == like);
            if (go.name == like) go.name = name;
            r.name = name;
            int head = Array.FindIndex(r.bones, b => b != null && b.name == "Head_M");
            var old = r.sharedMesh;
            var mesh = new Mesh { name = name };
            // mesh space: Z up, the face looks toward -Y
            var points = shape.points.Select(p => new Vector3(p.x, -p.z, p.y)).ToList();
            var normals = shape.normals.Select(p => new Vector3(p.x, -p.z, p.y)).ToList();
            var uvs = shape.uvs.ToList();
            var solid = shape.solid.ToList();
            var weights = Enumerable.Repeat(new BoneWeight { boneIndex0 = head, weight0 = 1f }, points.Count).ToList();
            if (keepLikeMesh)
            {
                int first = old.vertexCount;
                points.InsertRange(0, old.vertices); normals.InsertRange(0, old.normals); uvs.InsertRange(0, old.uv); weights.InsertRange(0, old.boneWeights);
                solid = old.triangles.Concat(solid.Select(i => i + first)).ToList();
            }
            mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetUVs(0, uvs);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = old.bindposes;
            mesh.subMeshCount = shape.glass.Count > 0 ? 2 : 1;
            mesh.SetTriangles(solid, 0);
            if (shape.glass.Count > 0) mesh.SetTriangles(shape.glass, 1);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();

            string assetPath = $"{Folder}/{name}.asset";
            var part = AssetDatabase.LoadAssetAtPath<AvatarPartAsset>(assetPath);
            if (part == null) { part = ScriptableObject.CreateInstance<AvatarPartAsset>(); AssetDatabase.CreateAsset(part, assetPath); }
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(assetPath)) if (o is Mesh || o is Material) Object.DestroyImmediate(o, true);
            AssetDatabase.AddObjectToAsset(mesh, part);
            var paint = r.sharedMaterials[0];
            if (shape.glass.Count > 0)
            {
                var glass = Glass();
                AssetDatabase.AddObjectToAsset(glass, part);
                r.sharedMaterials = new[] { paint, glass };
            }
            else r.sharedMaterials = new[] { paint };
            r.sharedMesh = mesh;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Folder}/{name}.prefab");
            part.SetIdentity(name, "neutral", slot, variant);
            part.SetPrefab(prefab);
            part.defaultWeight = 0f;
            part.verifiedInGame = true;
            EditorUtility.SetDirty(part);
            if (!lib.finalizedParts.Contains(part)) lib.finalizedParts.Add(part);
        }
        finally { Object.DestroyImmediate(go); }
    }

    private static Material Glass()
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SafetyLens", renderQueue = 3000 };
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
        m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetColor("_BaseColor", new Color(0.86f, 0.95f, 1f, 0.24f));
        m.SetFloat("_Smoothness", 0.85f);
        return m;
    }
}
