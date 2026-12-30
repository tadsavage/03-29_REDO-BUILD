using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Turns a <see cref="ManagerProfile"/> into the person: the AOD's parts through the normal assembler, then colours, body type and height.
/// Everything it changes is a copy that belongs to this one avatar, so the crew never changes with the boss.</summary>
public class AvatarAppearanceController : MonoBehaviour
{
    public const float RestHeight = 1.78f;      // metres: the rig as it was modelled

    [Tooltip("The avatar stands here. Empty = this object.")]
    [SerializeField] private Transform _stand;
    [Tooltip("Idle for a man. Empty = no animation.")]
    [SerializeField] private RuntimeAnimatorController _maleAnimator;
    [SerializeField] private RuntimeAnimatorController _femaleAnimator;

    public GameObject Avatar { get; private set; }

    /// <summary>The new avatar is standing there.</summary>
    public event System.Action<GameObject> Changed;

    public void Apply(ManagerProfile profile)
    {
        var next = BuildAvatar(profile);
        if (next == null) return;       // keep showing the last good one
        if (Avatar != null) { Avatar.SetActive(false); Destroy(Avatar); }
        Avatar = next;
        Avatar.transform.SetParent(_stand != null ? _stand : transform, false);
        Animate(Avatar, profile.gender == "female" && _femaleAnimator != null ? _femaleAnimator : _maleAnimator);
        Changed?.Invoke(Avatar);
    }

    /// <summary>Only the size: for a slider that is being dragged.</summary>
    public void SetHeight(float cm) { if (Avatar != null) Avatar.transform.localScale = Vector3.one * (cm / 100f / RestHeight); }

    public static void Animate(GameObject avatar, RuntimeAnimatorController moves)
    {
        var animator = avatar.GetComponent<Animator>();
        if (animator == null || moves == null) return;
        animator.runtimeAnimatorController = moves;
        animator.applyRootMotion = false;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.Rebind();
        animator.Update(0.4f);          // the first frame of these clips is the T-pose
        var face = FaceExpressionController.Attach(avatar, FaceMood.Neutral);
        if (face != null) face.UseUnscaledTime = true;
    }

    /// <summary>The finished figure at the scene's origin in its rest pose, or null when the parts are missing.</summary>
    public static GameObject BuildAvatar(ManagerProfile profile)
    {
        var lib = ModularAvatarAssembler.LoadLibrary();
        if (lib == null) return null;
        var root = ModularAvatarAssembler.Build(lib, profile.gender, new System.Random(1), null, ManagerCatalog.Resolve(lib, profile), out var chosen);
        if (root == null) return null;
        root.name = "ManagerAvatar";
        var own = root.AddComponent<ManagerAvatarOwned>();
        Shape(root, profile.body, own);
        Paint(root, profile, chosen, own);
        foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.updateWhenOffscreen = true;
        root.transform.localScale = Vector3.one * (Mathf.Clamp(profile.heightCm, ManagerProfile.MinHeightCm, ManagerProfile.MaxHeightCm) / 100f / RestHeight);
        return root;
    }

    // ── Body type ──
    // Every bone gets its own "how thick" in the rest pose, written into the bind poses. Body and clothes hang on the same bones, so a shirt grows with the
    // belly under it and seams between parts stay closed. Lengths never change: that is what the height is for.

    /// <summary>How much thicker the flesh round this bone is: across the body, front to back, and up and down (arms only: they rest straight out).</summary>
    public static Vector3 Thickness(string bone, ManagerBody body)
    {
        if (body == ManagerBody.Regular) return Vector3.one;
        bool big = body == ManagerBody.BigBoned;
        int cut = bone.IndexOf('_');
        switch (cut < 0 ? bone : bone.Substring(0, cut))
        {
            case "Root": return big ? new Vector3(1.22f, 1f, 1.30f) : new Vector3(0.90f, 1f, 0.88f);
            case "Spine1": return big ? new Vector3(1.28f, 1f, 1.46f) : new Vector3(0.86f, 1f, 0.84f);
            case "Chest": return big ? new Vector3(1.16f, 1f, 1.26f) : new Vector3(0.90f, 1f, 0.87f);
            case "Scapula": return big ? new Vector3(1.05f, 1f, 1.20f) : new Vector3(0.96f, 1f, 0.88f);
            case "Neck": return big ? new Vector3(1.14f, 1f, 1.12f) : new Vector3(0.92f, 1f, 0.94f);
            case "Hip": return big ? new Vector3(1.24f, 1f, 1.26f) : new Vector3(0.86f, 1f, 0.86f);
            case "Knee": return big ? new Vector3(1.18f, 1f, 1.18f) : new Vector3(0.88f, 1f, 0.88f);
            case "Shoulder": return big ? new Vector3(1f, 1.30f, 1.30f) : new Vector3(1f, 0.82f, 0.82f);
            case "Elbow": return big ? new Vector3(1f, 1.22f, 1.22f) : new Vector3(1f, 0.86f, 0.86f);
            default: return Vector3.one;    // head, hands and feet
        }
    }

    /// <summary>A vest lies so close on thicker tops (like the cooler hoodie) that the belly and lower back poke through as soon as either moves:
    /// give it extra room laterally and front-to-back on the boss.</summary>
    private static readonly Vector3 VestRoom = new Vector3(1.16f, 1f, 1.26f);

    private static void Shape(GameObject root, ManagerBody body, ManagerAvatarOwned own)
    {
        var toRoot = root.transform.worldToLocalMatrix;
        foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.sharedMesh == null) continue;
            bool vest = ModularAvatarAssembler.SlotOf(r.name) == "vest";
            if (body == ManagerBody.Regular && !vest) continue;
            var bones = r.bones;
            var binds = r.sharedMesh.bindposes;
            if (binds.Length != bones.Length) continue;
            bool onHead = ModularAvatarAssembler.SlotOf(r.name) is "head" or "hair" or "hat" or "glasses" or "face";   // some of these hang on odd bones
            for (int i = 0; i < binds.Length; i++)
            {
                if (bones[i] == null || (onHead && bones[i].name != "Neck_M")) continue;
                var k = Thickness(bones[i].name, body);
                if (vest)
                {
                    // Extra belly / lower-back clearance around waist bones for thick sweaters/hoodies
                    bool waist = bones[i].name.StartsWith("Root") || bones[i].name.StartsWith("Spine1");
                    k = Vector3.Scale(k, waist ? new Vector3(1.18f, 1f, 1.32f) : VestRoom);
                }
                if (k == Vector3.one) continue;
                var rest = toRoot * bones[i].localToWorldMatrix;
                Vector3 at = rest.GetColumn(3);
                binds[i] = rest.inverse * (Matrix4x4.Translate(at) * Matrix4x4.Scale(k) * Matrix4x4.Translate(-at)) * rest * binds[i];
            }
            var mesh = own.Keep(Instantiate(r.sharedMesh));
            mesh.bindposes = binds;
            r.sharedMesh = mesh;
        }
    }

    // ── Colours ──

    private static void Paint(GameObject root, ManagerProfile profile, Dictionary<string, IAvatarPart> chosen, ManagerAvatarOwned own)
    {
        var colorOf = new Dictionary<string, (string key, int color)>();
        foreach (var kv in chosen)
            if (kv.Value != null && profile.Get(kv.Key) is { } w && w.part == kv.Value.ObjectName) colorOf[kv.Value.ObjectName] = (kv.Key, w.color);

        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var mat = r.sharedMaterial;
            if (mat == null || mat.mainTexture == null || !mat.mainTexture.name.StartsWith("atlas-albedo")) continue;   // latex and the like keep their own look
            var squares = ManagerPalette.Original();
            ManagerPalette.PaintSkin(squares, profile.skin);
            if (colorOf.TryGetValue(r.name, out var c) && c.color >= 0)
            {
                var swatches = c.key == "hair" ? ManagerPalette.Hair : ManagerPalette.Cloth;
                var cloth = PartColours.ClothOf(r.name, MeshOf(r));
                if (c.color < swatches.Length)
                    foreach (int s in cloth) ManagerPalette.Repaint(squares, s, cloth[0], swatches[c.color], 0.8f);
            }
            if (ModularAvatarAssembler.SlotOf(r.name) == "head" && profile.browColor >= 0 && profile.browColor < ManagerPalette.Hair.Length && r is SkinnedMeshRenderer head)
                PaintBrows(head, squares, ManagerPalette.Hair[profile.browColor], own);
            r.sharedMaterial = own.Keep(new Material(mat) { mainTexture = own.Keep(ManagerPalette.Bake(squares)) });
        }
    }

    private static Mesh MeshOf(Renderer r) => r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;

    /// <summary>Brows share their dark square with lashes and pupils, so they move to a square of their own first.</summary>
    private static void PaintBrows(SkinnedMeshRenderer head, Color32[] squares, Color32 color, ManagerAvatarOwned own)
    {
        var src = head.sharedMesh;
        if (!src.isReadable) return;
        var uv = src.uv; var weights = src.boneWeights;
        var brow = new HashSet<int>(); var lid = new HashSet<int>();
        var bones = head.bones;
        for (int i = 0; i < bones.Length; i++)
            if (bones[i] == null) continue;
            else if (bones[i].name.StartsWith("Eyebrow")) brow.Add(i);
            else if (bones[i].name.StartsWith("Eyelid")) lid.Add(i);
        float Of(BoneWeight w, HashSet<int> set) => (set.Contains(w.boneIndex0) ? w.weight0 : 0f) + (set.Contains(w.boneIndex1) ? w.weight1 : 0f)
                                                  + (set.Contains(w.boneIndex2) ? w.weight2 : 0f) + (set.Contains(w.boneIndex3) ? w.weight3 : 0f);
        var used = new HashSet<int>(uv.Select(ManagerPalette.Square));
        int free = Enumerable.Range(0, squares.Length).FirstOrDefault(s => !used.Contains(s) && !ManagerPalette.IsSkin(s));
        var at = new Vector2((free % ManagerPalette.Size + 0.5f) / ManagerPalette.Size, (free / ManagerPalette.Size + 0.5f) / ManagerPalette.Size);
        bool any = false;
        for (int i = 0; i < uv.Length; i++)
        {
            int s = ManagerPalette.Square(uv[i]);
            bool dark = s % ManagerPalette.Size <= 1 && s / ManagerPalette.Size >= 5;   // the near-blacks and dark browns
            if (dark && Of(weights[i], brow) > 0.05f && Of(weights[i], brow) > Of(weights[i], lid)) { uv[i] = at; any = true; }
        }
        if (!any) return;
        var mesh = own.Keep(Instantiate(src));
        mesh.uv = uv;
        head.sharedMesh = mesh;
        squares[free] = color;
    }
}

/// <summary>Copies made for one avatar go away with it.</summary>
public sealed class ManagerAvatarOwned : MonoBehaviour
{
    private readonly List<Object> _own = new();
    public T Keep<T>(T o) where T : Object { _own.Add(o); return o; }

    private void OnDestroy()
    {
        foreach (var o in _own)
            if (o != null) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
    }
}
