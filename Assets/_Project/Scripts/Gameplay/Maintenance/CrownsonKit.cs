using System.Collections.Generic;
using UnityEngine;

/// <summary>What makes a tech a Crownson tech (2026-12-30): beige jumpsuit, white badge on the chest, tool belt, and a tool chest to put down.</summary>
public static class CrownsonKit
{
    private static Material s_beige, s_white, s_leather, s_steel, s_dark;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_beige = s_white = s_leather = s_steel = s_dark = null;

    private static Material Mat(ref Material m, Color c)
    {
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.2f);
        return m;
    }

    private static Material Beige => Mat(ref s_beige, new Color(0.68f, 0.56f, 0.37f));

    public static void Dress(Transform man)
    {
        foreach (var r in man.GetComponentsInChildren<SkinnedMeshRenderer>()) Jumpsuit(r);
        var anim = man.GetComponentInChildren<Animator>();
        if (anim == null || !anim.isHuman) return;
        var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        var spine = anim.GetBoneTransform(HumanBodyBones.Spine);
        var head = anim.GetBoneTransform(HumanBodyBones.Head);
        if (hips == null || spine == null || head == null) return;
        Vector3 fwd = man.forward, right = man.right;
        float chestY = Mathf.Lerp(hips.position.y, head.position.y, 0.66f);
        var chestAt = new Vector3(spine.position.x, chestY, spine.position.z) + fwd * 0.165f - right * 0.085f;
        Box("Badge", spine, chestAt, man.rotation, new Vector3(0.085f, 0.06f, 0.015f), Mat(ref s_white, new Color(0.95f, 0.95f, 0.93f)));

        var leather = Mat(ref s_leather, new Color(0.23f, 0.13f, 0.06f));
        Vector3 waist = hips.position + Vector3.up * 0.06f;
        Box("BeltFront", hips, waist + fwd * 0.14f, man.rotation, new Vector3(0.34f, 0.07f, 0.03f), leather);
        Box("BeltBack", hips, waist - fwd * 0.14f, man.rotation, new Vector3(0.34f, 0.07f, 0.03f), leather);
        for (int side = -1; side <= 1; side += 2)
        {
            Box("BeltSide", hips, waist + right * (0.17f * side), man.rotation, new Vector3(0.03f, 0.07f, 0.29f), leather);
            Box("Pouch", hips, waist + right * (0.21f * side) - Vector3.up * 0.09f + fwd * 0.03f, man.rotation, new Vector3(0.07f, 0.15f, 0.13f), leather);
            Box("Tool", hips, waist + right * (0.21f * side) + Vector3.up * 0.01f + fwd * 0.03f, man.rotation, new Vector3(0.025f, 0.11f, 0.025f), Mat(ref s_steel, new Color(0.6f, 0.62f, 0.66f)));
        }
    }

    /// <summary>Everything that is not head, neck, hands or feet goes into a second part of the mesh and is painted beige.</summary>
    private static void Jumpsuit(SkinnedMeshRenderer r)
    {
        var source = r.sharedMesh;
        if (source == null) return;
        if (!source.isReadable) { Debug.LogWarning($"[Crownson] {source.name} has Read/Write off - no jumpsuit."); return; }
        var bare = new HashSet<int>();
        var bones = r.bones;
        for (int i = 0; i < bones.Length; i++)
        {
            string n = bones[i] != null ? bones[i].name.ToLowerInvariant() : "";
            if (n.Contains("head") || n.Contains("neck") || n.Contains("hand") || n.Contains("finger") || n.Contains("thumb") || n.Contains("index") || n.Contains("eye") || n.Contains("jaw") || n.Contains("foot") || n.Contains("toe")) bare.Add(i);
        }
        var weights = source.boneWeights;
        if (weights.Length == 0) return;
        var mesh = Object.Instantiate(source);
        var mats = new List<Material>();
        var shared = r.sharedMaterials;
        var suit = new List<int>();
        int count = source.subMeshCount;
        for (int s = 0; s < count; s++)
        {
            var tris = source.GetTriangles(s);
            var keep = new List<int>();
            for (int i = 0; i < tris.Length; i += 3)
            {
                bool skin = bare.Contains(weights[tris[i]].boneIndex0) || bare.Contains(weights[tris[i + 1]].boneIndex0) || bare.Contains(weights[tris[i + 2]].boneIndex0);
                var into = skin ? keep : suit;
                into.Add(tris[i]); into.Add(tris[i + 1]); into.Add(tris[i + 2]);
            }
            mesh.SetTriangles(keep, s);
            mats.Add(shared[Mathf.Min(s, shared.Length - 1)]);
        }
        mesh.subMeshCount = count + 1;
        mesh.SetTriangles(suit, count);
        mats.Add(Beige);
        r.sharedMesh = mesh;
        r.sharedMaterials = mats.ToArray();
    }

    private static Transform Box(string name, Transform parent, Vector3 at, Quaternion rot, Vector3 size, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.Destroy(g.GetComponent<Collider>());
        g.name = name;
        g.transform.SetPositionAndRotation(at, rot);
        g.transform.localScale = size;
        g.transform.SetParent(parent, true);
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g.transform;
    }

    /// <summary>A standing tool chest, its drawers toward its own +z.</summary>
    public static Transform Chest(Transform parent)
    {
        var root = new GameObject("CrownsonToolChest").transform;
        root.SetParent(parent, false);
        var steel = Mat(ref s_steel, new Color(0.6f, 0.62f, 0.66f));
        var dark = Mat(ref s_dark, new Color(0.08f, 0.08f, 0.09f));
        void Part(string n, Vector3 local, Vector3 size, Material m) => Box(n, root, local, Quaternion.identity, size, m).SetLocalPositionAndRotation(local, Quaternion.identity);
        Part("Body", new Vector3(0f, 0.50f, 0f), new Vector3(0.70f, 0.80f, 0.42f), Beige);
        Part("Lid", new Vector3(0f, 0.93f, 0f), new Vector3(0.74f, 0.07f, 0.46f), dark);
        for (int i = 0; i < 4; i++) Part("Drawer", new Vector3(0f, 0.22f + i * 0.18f, 0.215f), new Vector3(0.52f, 0.025f, 0.02f), steel);
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2) Part("Wheel", new Vector3(0.28f * x, 0.05f, 0.15f * z), new Vector3(0.07f, 0.10f, 0.07f), dark);
        return root;
    }
}
