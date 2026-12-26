using System.Collections.Generic;
using UnityEngine;

/// <summary>A hi-vis vest cut by code out of the boss's own torso, so it fits and follows them. Two halves (the arms go in one at a time),
/// orange with two silver bands, open down the front with a V neck.</summary>
public sealed class BossVest
{
    public GameObject Left { get; private set; }
    public GameObject Right { get; private set; }
    public Mesh LeftMesh { get; private set; }
    public Mesh RightMesh { get; private set; }
    public Material[] Materials { get; private set; }
    /// <summary>The middle of the vest in mesh space, and the mesh's own up / right / ahead: what a held copy needs.</summary>
    public Vector3 Centre, Up, Side, Ahead;
    public float Scale;     // metres for one mesh unit

    private struct V { public Vector3 p, n, o; public Dictionary<int, float> w; }

    public void Show(bool left, bool right)
    {
        if (Left != null) Left.SetActive(left);
        if (Right != null) Right.SetActive(right);
    }

    public void Destroy()
    {
        foreach (var o in new Object[] { Left, Right, LeftMesh, RightMesh }) if (o != null) Object.Destroy(o);
        if (Materials != null) foreach (var m in Materials) if (m != null) Object.Destroy(m);
    }

    public static BossVest Make(GameObject boss, Animator animator)
    {
        SkinnedMeshRenderer body = null;
        foreach (var r in boss.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (r.enabled && r.sharedMesh != null && (body == null || r.sharedMesh.vertexCount > body.sharedMesh.vertexCount)) body = r;
        if (body == null || animator == null || !animator.isHuman || !body.sharedMesh.isReadable) return Fail("no readable humanoid body");

        var mesh = body.sharedMesh;
        var bones = body.bones;
        var binds = mesh.bindposes;
        int Index(HumanBodyBones b) { var t = animator.GetBoneTransform(b); return t == null ? -1 : System.Array.IndexOf(bones, t); }
        Vector3 At(int i) => binds[i].inverse.MultiplyPoint3x4(Vector3.zero);

        int hips = Index(HumanBodyBones.Hips), neck = Index(HumanBodyBones.Neck), head = Index(HumanBodyBones.Head);
        int armL = Index(HumanBodyBones.LeftUpperArm), armR = Index(HumanBodyBones.RightUpperArm);
        if (neck < 0) neck = head;
        if (hips < 0 || neck < 0 || armL < 0 || armR < 0) return Fail("the body has no hips, neck or arms");

        var torso = new HashSet<int>();
        foreach (var b in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest,
                     HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder })
        { int i = Index(b); if (i >= 0) torso.Add(i); }

        var vest = new BossVest();
        Vector3 origin = At(hips), up = (At(neck) - origin).normalized;
        Vector3 side = Vector3.ProjectOnPlane(At(armR) - At(armL), up).normalized;
        Vector3 ahead = Vector3.Cross(side, up).normalized;
        float length = Vector3.Distance(At(neck), origin);                      // hips to neck
        float bottom = length * 0.02f, top = length * 0.99f, out_ = length * 0.042f;
        vest.Up = up; vest.Side = side; vest.Ahead = ahead;
        vest.Centre = origin + up * (length * 0.55f);
        vest.Scale = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.Hips).position,
            animator.GetBoneTransform(neck == head ? HumanBodyBones.Head : HumanBodyBones.Neck).position) / length;

        var verts = mesh.vertices; var normals = mesh.normals; var weights = mesh.boneWeights; var tris = mesh.triangles;
        if (normals.Length != verts.Length || weights.Length != verts.Length) return Fail("the body mesh has no normals or weights");

        // pushed out along the normal shared by every vertex in one spot, or the flat shading would tear the vest apart
        var smooth = new Dictionary<Vector3Int, Vector3>();
        Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p / (length * 0.001f));
        for (int i = 0; i < verts.Length; i++) { smooth.TryGetValue(Key(verts[i]), out var n); smooth[Key(verts[i])] = n + normals[i]; }

        V Vertex(int i)
        {
            var w = weights[i];
            var d = new Dictionary<int, float>();
            void Add(int b, float x) { if (x > 0f) d[b] = (d.TryGetValue(b, out var had) ? had : 0f) + x; }
            Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
            return new V { p = verts[i], n = normals[i], o = smooth[Key(verts[i])].normalized, w = d };
        }
        float Torso(int i)
        {
            var w = weights[i];
            return (torso.Contains(w.boneIndex0) ? w.weight0 : 0f) + (torso.Contains(w.boneIndex1) ? w.weight1 : 0f) +
                   (torso.Contains(w.boneIndex2) ? w.weight2 : 0f) + (torso.Contains(w.boneIndex3) ? w.weight3 : 0f);
        }

        float H(Vector3 p) => Vector3.Dot(p - origin, up);
        float X(Vector3 p) => Vector3.Dot(p - origin, side);

        float widthL = -X(At(armL)), widthR = X(At(armR));     // the vest ends at the shoulder joint
        var halves = new[] { new Half(), new Half() };
        for (int t = 0; t < tris.Length; t += 3)
        {
            int a = tris[t], b = tris[t + 1], c = tris[t + 2];
            if (Torso(a) + Torso(b) + Torso(c) < 1.5f) continue;
            bool front = Vector3.Dot(normals[a] + normals[b] + normals[c], ahead) > 0.3f;
            for (int h = 0; h < 2; h++)
            {
                float s = h == 0 ? -1f : 1f;
                var poly = new List<V> { Vertex(a), Vertex(b), Vertex(c) };
                poly = Clip(poly, p => H(p) - bottom);
                poly = Clip(poly, p => top - H(p));
                float width = h == 0 ? widthL : widthR;
                poly = Clip(poly, p => width - s * X(p));
                if (front)
                {
                    poly = Clip(poly, p => s * X(p) - length * 0.025f);                                      // the opening
                    poly = Clip(poly, p => s * X(p) - length * 0.025f - (H(p) - length * 0.55f) * 0.42f);    // the V neck
                }
                else poly = Clip(poly, p => s * X(p));
                if (poly.Count < 3) continue;
                // two silver bands: cut the polygon at their edges, so they are crisp on big low-poly faces
                float[] edges = { bottom, length * 0.16f, length * 0.27f, length * 0.42f, length * 0.53f, top };
                for (int k = 0; k + 1 < edges.Length; k++)
                {
                    float lo = edges[k], hi = edges[k + 1];
                    var band = Clip(Clip(poly, p => H(p) - lo), p => hi - H(p));
                    halves[h].Add(band, k == 1 || k == 3 ? 1 : 0, out_);
                }
            }
        }
        if (halves[0].Positions.Count == 0 || halves[1].Positions.Count == 0) return Fail("no torso triangles found");

        var shader = Shader.Find("Universal Render Pipeline/Lit");
        vest.Materials = new[] { Paint(shader, new Color(1f, 0.42f, 0.02f), 0.15f, 0.25f), Paint(shader, new Color(0.82f, 0.85f, 0.88f), 0.7f, 0.18f) };
        vest.LeftMesh = halves[0].Build("BossVest_L", binds);
        vest.RightMesh = halves[1].Build("BossVest_R", binds);
        vest.Left = Skinned("BossVest_L", vest.LeftMesh, body, vest.Materials);
        vest.Right = Skinned("BossVest_R", vest.RightMesh, body, vest.Materials);
        return vest;
    }

    private static BossVest Fail(string why)
    {
        Debug.LogWarning($"[BossVest] No vest: {why}.");
        return null;
    }

    private static Material Paint(Shader shader, Color colour, float smoothness, float glow)
    {
        var m = new Material(shader);
        m.SetColor("_BaseColor", colour);
        m.SetFloat("_Smoothness", smoothness);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", colour * glow);
        m.SetFloat("_Cull", 0f);      // the inside shows at the neck and while it is held
        return m;
    }

    private static GameObject Skinned(string name, Mesh mesh, SkinnedMeshRenderer body, Material[] materials)
    {
        var go = new GameObject(name) { layer = body.gameObject.layer };
        go.transform.SetParent(body.transform.parent, false);
        go.transform.SetLocalPositionAndRotation(body.transform.localPosition, body.transform.localRotation);
        go.transform.localScale = body.transform.localScale;
        var r = go.AddComponent<SkinnedMeshRenderer>();
        r.sharedMesh = mesh;
        r.bones = body.bones;
        r.rootBone = body.rootBone;
        r.localBounds = body.localBounds;
        r.sharedMaterials = materials;
        r.updateWhenOffscreen = true;
        return go;
    }

    /// <summary>The part of a polygon on the side where <paramref name="inside"/> is not negative.</summary>
    private static List<V> Clip(List<V> poly, System.Func<Vector3, float> inside)
    {
        var kept = new List<V>(poly.Count + 1);
        for (int i = 0; i < poly.Count; i++)
        {
            V a = poly[i], b = poly[(i + 1) % poly.Count];
            float da = inside(a.p), db = inside(b.p);
            if (da >= 0f) kept.Add(a);
            if (da >= 0f == db >= 0f) continue;
            float k = da / (da - db);
            var w = new Dictionary<int, float>();
            foreach (var p in a.w) w[p.Key] = p.Value * (1f - k);
            foreach (var p in b.w) w[p.Key] = (w.TryGetValue(p.Key, out var had) ? had : 0f) + p.Value * k;
            kept.Add(new V { p = Vector3.Lerp(a.p, b.p, k), n = Vector3.Lerp(a.n, b.n, k).normalized, o = Vector3.Lerp(a.o, b.o, k).normalized, w = w });
        }
        return kept;
    }

    private sealed class Half
    {
        public readonly List<Vector3> Positions = new();
        private readonly List<Vector3> _normals = new();
        private readonly List<BoneWeight> _weights = new();
        private readonly List<int>[] _tris = { new(), new() };

        public void Add(List<V> poly, int colour, float lift)
        {
            if (poly.Count < 3) return;
            int first = Positions.Count;
            foreach (var v in poly)
            {
                Positions.Add(v.p + v.o * (colour == 1 ? lift * 1.15f : lift));
                _normals.Add(v.n);
                _weights.Add(Weight(v.w));
            }
            for (int i = 1; i + 1 < poly.Count; i++) { _tris[colour].Add(first); _tris[colour].Add(first + i); _tris[colour].Add(first + i + 1); }
        }

        private static BoneWeight Weight(Dictionary<int, float> w)
        {
            var list = new List<KeyValuePair<int, float>>(w);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            while (list.Count < 4) list.Add(new KeyValuePair<int, float>(0, 0f));
            float sum = list[0].Value + list[1].Value + list[2].Value + list[3].Value;
            if (sum <= 0f) sum = 1f;
            return new BoneWeight
            {
                boneIndex0 = list[0].Key, weight0 = list[0].Value / sum, boneIndex1 = list[1].Key, weight1 = list[1].Value / sum,
                boneIndex2 = list[2].Key, weight2 = list[2].Value / sum, boneIndex3 = list[3].Key, weight3 = list[3].Value / sum,
            };
        }

        public Mesh Build(string name, Matrix4x4[] binds)
        {
            var m = new Mesh { name = name };
            m.SetVertices(Positions);
            m.SetNormals(_normals);
            m.boneWeights = _weights.ToArray();
            m.bindposes = binds;
            m.subMeshCount = 2;
            m.SetTriangles(_tris[0], 0);
            m.SetTriangles(_tris[1], 1);
            m.RecalculateBounds();
            return m;
        }
    }
}
