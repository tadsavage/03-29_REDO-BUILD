using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>The crew's own safety vest on the boss (Mr Savage, 2026-12-26: "the same safety vest as everyone else"). The rigs have the same bones, so the vest from the
/// AOD is only carried over into the boss's rest pose. It comes in two halves, because in the scene the arms go in one at a time. What the suit has under it
/// (tie, collar) is pressed in just below the cloth while the vest is on.</summary>
public sealed class BossVest
{
    public const string Part = "Male_Vest_Safety-Orange";
    private const float Under = 0.018f, Reach = 0.09f;      // metres: how far below the cloth the suit is kept, and how far off a suit corner may be to count as covered

    public GameObject Left { get; private set; }
    public GameObject Right { get; private set; }
    public Mesh LeftMesh { get; private set; }
    public Mesh RightMesh { get; private set; }
    public Material[] Materials { get; private set; }
    /// <summary>The middle of the vest in mesh space, and the mesh's own up / ahead: what a held copy needs.</summary>
    public Vector3 Centre, Up, Ahead;
    public float Scale;     // metres for one mesh unit

    private SkinnedMeshRenderer _body;
    private Mesh _suit, _tucked;
    private GameObject _bare;       // a manager without the vest: only its shirt is used
    private bool _keepMeshes;       // the shirts belong to the avatar, not to this

    public void Show(bool left, bool right)
    {
        if (Left != null) Left.SetActive(left);
        if (Right != null) Right.SetActive(right);
        if (_body != null) _body.sharedMesh = left && right ? _tucked : _suit;
    }

    public void Destroy()
    {
        if (_body != null) _body.sharedMesh = _suit;
        foreach (var o in new Object[] { Left, Right, LeftMesh, RightMesh, _keepMeshes ? null : _tucked, _bare }) if (o != null) Object.Destroy(o);
        if (Materials != null) foreach (var m in Materials) if (m != null) Object.Destroy(m);
    }

    /// <summary>For the player's own manager, who was built wearing a vest that already fits. It is cut into the same two halves; <paramref name="bare"/> is the same
    /// person built without it, whose whole shirt shows until the vest is on. Takes over <paramref name="bare"/>.</summary>
    public static BossVest FromAvatar(GameObject boss, GameObject bare)
    {
        SkinnedMeshRenderer Find(GameObject who, string slot) => who == null ? null
            : who.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.sharedMesh != null && r.gameObject.activeSelf && ModularAvatarAssembler.SlotOf(r.name) == slot);
        var worn = Find(boss, "vest");
        BossVest No(string why) { if (bare != null) Object.Destroy(bare); return Fail(why); }
        if (worn == null) return No("the manager wears none");
        var cloth = worn.sharedMesh;
        if (!cloth.isReadable) return No(worn.name + " is not readable");
        var bones = worn.bones; var binds = cloth.bindposes;
        int Index(string b) => System.Array.FindIndex(bones, t => t != null && t.name == b);
        Vector3 At(int i) => binds[i].inverse.MultiplyPoint3x4(Vector3.zero);
        int hips = Index("Root_M"), neck = Index("Neck_M"), armL = Index("Shoulder_L"), armR = Index("Shoulder_R");
        if (hips < 0 || neck < 0 || armL < 0 || armR < 0) return No("the vest has no hips, neck or arms");
        Vector3 up = (At(neck) - At(hips)).normalized, side = Vector3.ProjectOnPlane(At(armR) - At(armL), up).normalized;
        var shirt = Find(boss, "torso"); var whole = Find(bare, "torso");
        var vest = new BossVest
        {
            _body = shirt, _tucked = shirt != null ? shirt.sharedMesh : null, _suit = whole != null ? whole.sharedMesh : shirt != null ? shirt.sharedMesh : null, _bare = bare, _keepMeshes = true,
            Up = up, Ahead = Vector3.Cross(side, up).normalized, Centre = cloth.bounds.center,
            Scale = Vector3.Distance(bones[hips].position, bones[neck].position) / Vector3.Distance(At(hips), At(neck)),
            Materials = worn.sharedMaterials.Select(TwoSided).ToArray(),
        };
        Mesh Half(string name, float s)
        {
            var m = Object.Instantiate(cloth);
            m.name = name;
            var points = cloth.vertices;
            for (int k = 0; k < cloth.subMeshCount; k++) m.SetTriangles(OneSide(points, cloth.GetTriangles(k), At(hips), side, s), k);
            return m;
        }
        vest.LeftMesh = Half("BossVest_L", -1f);
        vest.RightMesh = Half("BossVest_R", 1f);
        vest.Left = Skinned(vest.LeftMesh, worn, vest.Materials);
        vest.Right = Skinned(vest.RightMesh, worn, vest.Materials);
        worn.gameObject.SetActive(false);       // the halves are the vest from here on
        vest.Show(true, true);
        return vest;
    }

    private static Material TwoSided(Material m) { var copy = new Material(m); if (copy.HasProperty("_Cull")) copy.SetFloat("_Cull", 0f); return copy; }   // the inside shows while it is held

    private static List<int> OneSide(Vector3[] points, int[] all, Vector3 middle, Vector3 side, float s)
    {
        var keep = new List<int>();
        for (int t = 0; t < all.Length; t += 3)
            if (Vector3.Dot((points[all[t]] + points[all[t + 1]] + points[all[t + 2]]) / 3f - middle, side) >= 0f == s > 0f) { keep.Add(all[t]); keep.Add(all[t + 1]); keep.Add(all[t + 2]); }
        return keep;
    }

    public static BossVest Make(GameObject boss, Animator animator, GameObject model)
    {
        SkinnedMeshRenderer body = null;
        foreach (var r in boss.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (r.enabled && r.sharedMesh != null && (body == null || r.sharedMesh.vertexCount > body.sharedMesh.vertexCount)) body = r;
        if (body == null || animator == null || !animator.isHuman || !body.sharedMesh.isReadable) return Fail("no readable humanoid body");

        var lib = ModularAvatarAssembler.LoadLibrary();
        var part = lib != null ? lib.VariantsFor("male", "vest").FirstOrDefault(p => p.ObjectName == Part) : null;
        if (part == null) return Fail(Part + " is not in the avatar library");
        var names = new Dictionary<string, Transform>();
        foreach (var t in boss.GetComponentsInChildren<Transform>(true)) names.TryAdd(t.name, t);
        var worn = ModularAvatarAssembler.PutOn(lib, "male", part, boss.transform, names, model);
        if (worn == null) return Fail(Part + " does not fit this skeleton");
        var cloth = worn.sharedMesh; var clothBones = worn.bones; var paint = worn.sharedMaterials;
        Object.Destroy(worn.gameObject);
        if (!cloth.isReadable) return Fail(Part + " is not readable");

        var binds = body.sharedMesh.bindposes; var bones = body.bones;
        int Index(HumanBodyBones b) { var t = animator.GetBoneTransform(b); return t == null ? -1 : System.Array.IndexOf(bones, t); }
        Vector3 At(int i) => binds[i].inverse.MultiplyPoint3x4(Vector3.zero);
        int hips = Index(HumanBodyBones.Hips), neck = Index(HumanBodyBones.Neck), armL = Index(HumanBodyBones.LeftUpperArm), armR = Index(HumanBodyBones.RightUpperArm);
        if (neck < 0) neck = Index(HumanBodyBones.Head);
        if (hips < 0 || neck < 0 || armL < 0 || armR < 0) return Fail("the body has no hips, neck or arms");
        Vector3 up = (At(neck) - At(hips)).normalized, side = Vector3.ProjectOnPlane(At(armR) - At(armL), up).normalized;

        // from the vest's own rest pose into the suit's: bone by bone
        var to = new int[clothBones.Length]; var move = new Matrix4x4[clothBones.Length]; var clothBinds = cloth.bindposes;
        for (int i = 0; i < to.Length; i++)
        {
            to[i] = System.Array.IndexOf(bones, clothBones[i]);
            move[i] = to[i] >= 0 ? binds[to[i]].inverse * clothBinds[i] : Matrix4x4.zero;
        }
        var points = cloth.vertices; var normals = cloth.normals; var weights = cloth.boneWeights;
        for (int i = 0; i < points.Length; i++)
        {
            var w = weights[i];
            Vector3 p = Vector3.zero, n = Vector3.zero; float sum = 0f;
            void Add(int b, float x)
            {
                if (x <= 0f || to[b] < 0) return;
                p += move[b].MultiplyPoint3x4(points[i]) * x; n += move[b].MultiplyVector(normals[i]) * x; sum += x;
            }
            Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
            if (sum <= 0f) return Fail("a corner of the vest hangs on no bone of the boss");
            points[i] = p / sum; normals[i] = n.normalized;
            float Keep(int b, float x) => to[b] < 0 ? 0f : x / sum;
            weights[i] = new BoneWeight
            {
                weight0 = Keep(w.boneIndex0, w.weight0), weight1 = Keep(w.boneIndex1, w.weight1), weight2 = Keep(w.boneIndex2, w.weight2), weight3 = Keep(w.boneIndex3, w.weight3),
                boneIndex0 = Mathf.Max(0, to[w.boneIndex0]), boneIndex1 = Mathf.Max(0, to[w.boneIndex1]), boneIndex2 = Mathf.Max(0, to[w.boneIndex2]), boneIndex3 = Mathf.Max(0, to[w.boneIndex3]),
            };
        }

        var bounds = new Bounds(points[0], Vector3.zero);
        foreach (var p in points) bounds.Encapsulate(p);
        var vest = new BossVest
        {
            _body = body, _suit = body.sharedMesh, Up = up, Ahead = Vector3.Cross(side, up).normalized, Centre = bounds.center,
            Scale = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.Hips).position, bones[neck].position) / Vector3.Distance(At(hips), At(neck)),
        };
        vest.Materials = paint.Select(TwoSided).ToArray();

        Mesh Half(string name, float s)
        {
            var m = new Mesh { name = name, vertices = points, normals = normals, uv = cloth.uv, boneWeights = weights, bindposes = binds, subMeshCount = cloth.subMeshCount };
            if (cloth.colors32.Length == points.Length) m.colors32 = cloth.colors32;
            for (int k = 0; k < cloth.subMeshCount; k++)
                m.SetTriangles(OneSide(points, cloth.GetTriangles(k), At(hips), side, s), k);
            m.RecalculateBounds();
            return m;
        }
        vest.LeftMesh = Half("BossVest_L", -1f);
        vest.RightMesh = Half("BossVest_R", 1f);
        vest._tucked = Tuck(body.sharedMesh, points, cloth.triangles, Under / vest.Scale, Reach / vest.Scale, new HashSet<int>(ArmBones(animator, bones)));
        vest.Left = Skinned(vest.LeftMesh, body, vest.Materials);
        vest.Right = Skinned(vest.RightMesh, body, vest.Materials);
        vest.Show(true, true);   // tucks the suit in; the scene takes it off again
        return vest;
    }

    private static IEnumerable<int> ArmBones(Animator animator, Transform[] bones)
    {
        foreach (var b in new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm })
        {
            var arm = animator.GetBoneTransform(b);
            for (int i = 0; i < bones.Length; i++) if (bones[i] != null && bones[i].IsChildOf(arm)) yield return i;
        }
    }

    /// <summary>The suit with every corner that lies under the cloth, or sticks out of it, brought down below it. Sleeves and everything past the vest's edges stay.</summary>
    private static Mesh Tuck(Mesh suit, Vector3[] cloth, int[] tris, float under, float reach, HashSet<int> arms)
    {
        var points = suit.vertices; var weights = suit.boneWeights;
        for (int i = 0; i < points.Length; i++)
        {
            var w = weights[i];
            float arm = (arms.Contains(w.boneIndex0) ? w.weight0 : 0f) + (arms.Contains(w.boneIndex1) ? w.weight1 : 0f) + (arms.Contains(w.boneIndex2) ? w.weight2 : 0f) + (arms.Contains(w.boneIndex3) ? w.weight3 : 0f);
            if (arm > 0.5f) continue;
            float best = reach; Vector3 p = points[i], at = p;
            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector3 a = cloth[tris[t]], ab = cloth[tris[t + 1]] - a, ac = cloth[tris[t + 2]] - a, n = Vector3.Cross(ab, ac);
                float area = n.sqrMagnitude;
                if (area < 1e-20f) continue;
                // straight below (or above) this piece of cloth?
                float u = Vector3.Dot(Vector3.Cross(p - a, ac), n) / area, v = Vector3.Dot(Vector3.Cross(ab, p - a), n) / area;
                if (u < 0f || v < 0f || u + v > 1f) continue;
                n /= Mathf.Sqrt(area);
                float high = Vector3.Dot(p - a, n);
                if (high < -under || high >= best) continue;
                best = high; at = p - n * (high + under);
            }
            points[i] = at;
        }
        var m = Object.Instantiate(suit);
        m.name = suit.name + "_UnderVest";
        m.vertices = points;
        return m;
    }

    private static BossVest Fail(string why)
    {
        Debug.LogWarning($"[BossVest] No vest: {why}.");
        return null;
    }

    private static GameObject Skinned(Mesh mesh, SkinnedMeshRenderer body, Material[] materials)
    {
        var go = new GameObject(mesh.name) { layer = body.gameObject.layer };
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
}
