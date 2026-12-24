using System.Collections.Generic;
using UnityEngine;

/// <summary>The snacks and glowing bits of a vending machine, built from simple shapes in code (2026-12-24). One mesh per product, one material per colour,
/// both shared by all machines.</summary>
public static class VendingArt
{
    private static readonly Dictionary<string, Material> s_mats = new();
    private static readonly Dictionary<int, Mesh> s_items = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_mats.Clear(); s_items.Clear(); }

    public static Color Hex(string s) => ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.magenta;

    public static Material Lit(string hex, float smooth = 0.35f)
    {
        string key = hex + smooth;
        if (s_mats.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Vending " + hex };
        m.SetColor("_BaseColor", Hex(hex)); m.SetFloat("_Smoothness", smooth);
        return s_mats[key] = m;
    }

    /// <summary>Its own material each time: brightness is changed on it while the game runs.</summary>
    public static Material Glow(Color c)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Vending glow" };
        m.SetColor("_BaseColor", c);
        return m;
    }

    public static Material Glass
    {
        get
        {
            if (s_mats.TryGetValue("glass", out var m) && m != null) return m;
            m = new Material(BreakProps.Smoke) { name = "Vending glass" };   // see-through and in every build already
            m.SetColor("_BaseColor", new Color(0.75f, 0.9f, 1f, 0.10f));
            return s_mats["glass"] = m;
        }
    }

    public static Mesh BuiltIn(string name) => Resources.GetBuiltinResource<Mesh>(name + ".fbx");

    public static Transform Box(Transform parent, string name, Vector3 at, Vector3 size, Material m, string mesh = "Cube")
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at; go.transform.localScale = size;
        go.GetComponent<MeshFilter>().sharedMesh = BuiltIn(mesh);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    /// <summary>One item, standing on its own origin, front toward +Z.</summary>
    public static Transform Item(VendingProduct p, Transform parent)
    {
        var go = new GameObject(p.Name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        Show(go.transform, p);
        go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    public static void Show(Transform item, VendingProduct p)
    {
        item.GetComponent<MeshFilter>().sharedMesh = MeshOf(p);
        item.GetComponent<MeshRenderer>().sharedMaterials = new[] { Lit(p.Color, 0.5f), Lit(p.Accent, 0.5f) };
    }

    private static Mesh MeshOf(VendingProduct p)
    {
        int key = (int)p.Shape;
        if (s_items.TryGetValue(key, out var done) && done != null) return done;
        var body = new List<CombineInstance>(); var accent = new List<CombineInstance>();
        void Add(List<CombineInstance> to, string mesh, float x, float y, float z, float sx, float sy, float sz, float tilt = 0f) =>
            to.Add(new CombineInstance { mesh = BuiltIn(mesh), transform = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(tilt, 0f, 0f), new Vector3(sx, sy, sz)) });
        switch (p.Shape)
        {
            case VendingShape.Bar:
                Add(body, "Cube", 0f, 0.065f, 0f, 0.046f, 0.13f, 0.018f);
                Add(accent, "Cube", 0f, 0.07f, 0f, 0.048f, 0.045f, 0.021f); break;
            case VendingShape.Bag:
                Add(body, "Sphere", 0f, 0.065f, 0f, 0.088f, 0.115f, 0.042f);
                Add(body, "Cube", 0f, 0.065f, 0f, 0.078f, 0.12f, 0.016f);
                Add(accent, "Cube", 0f, 0.126f, 0f, 0.080f, 0.012f, 0.018f);
                Add(accent, "Cube", 0f, 0.005f, 0f, 0.080f, 0.010f, 0.018f);
                Add(accent, "Cylinder", 0f, 0.07f, 0f, 0.046f, 0.0225f, 0.046f, 90f); break;
            case VendingShape.Can:
                Add(body, "Cylinder", 0f, 0.055f, 0f, 0.058f, 0.052f, 0.058f);
                Add(accent, "Cylinder", 0f, 0.108f, 0f, 0.048f, 0.004f, 0.048f);
                Add(accent, "Cylinder", 0f, 0.058f, 0f, 0.0595f, 0.014f, 0.0595f); break;
            case VendingShape.Bottle:
                Add(body, "Cylinder", 0f, 0.05f, 0f, 0.052f, 0.05f, 0.052f);
                Add(body, "Cylinder", 0f, 0.11f, 0f, 0.026f, 0.016f, 0.026f);
                Add(accent, "Cylinder", 0f, 0.13f, 0f, 0.028f, 0.007f, 0.028f);
                Add(accent, "Cylinder", 0f, 0.055f, 0f, 0.0535f, 0.018f, 0.0535f); break;
            case VendingShape.Cup:
                Add(body, "Cylinder", 0f, 0.04f, 0f, 0.066f, 0.04f, 0.066f);
                Add(accent, "Cylinder", 0f, 0.084f, 0f, 0.072f, 0.006f, 0.072f);
                Add(accent, "Sphere", 0f, 0.088f, 0f, 0.05f, 0.03f, 0.05f); break;
            default:
                Add(body, "Cube", 0f, 0.035f, 0f, 0.086f, 0.07f, 0.06f);
                Add(accent, "Cube", 0f, 0.035f, 0f, 0.088f, 0.024f, 0.062f); break;
        }
        var a = new Mesh(); a.CombineMeshes(body.ToArray(), true);
        var b = new Mesh(); b.CombineMeshes(accent.ToArray(), true);
        var both = new Mesh { name = "Snack " + p.Shape };
        both.CombineMeshes(new[] { new CombineInstance { mesh = a }, new CombineInstance { mesh = b } }, false, false);
        Object.Destroy(a); Object.Destroy(b);
        return s_items[key] = both;
    }
}
