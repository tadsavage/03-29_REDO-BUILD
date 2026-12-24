using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Tools > Vending > Build Van: the van and hand truck prefabs out of the FBX files that Art/Tools/vending_van.py makes (2026-12-24).</summary>
public static class VendingSetup
{
    private const string Models = "Assets/_Project/Models/VendingVan/", Out = "Assets/_Project/Resources/Vending/";
    private const string Vendor = "Assets/polyperfect/Low Poly Animated People/- Prefabs/man_post.prefab";
    private static readonly Dictionary<string, string> Colours = new()
    {
        ["Van_Body"] = "F4EBD9", ["Van_Stripe"] = "E4572E", ["Van_Dark"] = "3B3F47", ["Van_Glass"] = "6FC3E8", ["Van_Lamp"] = "FFD27A", ["Van_Grey"] = "A9AEB6",
        ["Van_Red"] = "C6281C", ["Van_Teal"] = "1FA79A", ["Van_White"] = "FFFFFF", ["Van_Box"] = "B98A55", ["Van_Tape"] = "E8D9B5",
    };

    [MenuItem("Tools/Vending/Build Van")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(Out.TrimEnd('/'))) { Directory.CreateDirectory(Out); AssetDatabase.Refresh(); }
        foreach (var c in Colours) Material(c.Key, c.Value);

        var cart = Model("HandTruck");
        if (cart.transform.Find("Grip") == null) Debug.LogError("[VendingSetup] The hand truck has no Grip.");
        var trolley = PrefabUtility.SaveAsPrefabAsset(cart, Out + "HandTruck.prefab");
        Object.DestroyImmediate(cart);

        var van = Model("VendingVan");
        van.AddComponent<EmployeeCar>();
        var v = van.AddComponent<VendingVan>();
        v.wheels = van.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Wheel_")).ToArray();
        v.vendor = AssetDatabase.LoadAssetAtPath<GameObject>(Vendor);
        v.trolley = trolley;
        if (v.wheels.Length != 4 || v.vendor == null) Debug.LogError($"[VendingSetup] {v.wheels.Length} wheels, vendor {v.vendor}.");
        PrefabUtility.SaveAsPrefabAsset(van, Out + "VendingVan.prefab");
        Object.DestroyImmediate(van);
        AssetDatabase.SaveAssets();
    }

    private static Material Material(string name, string hex)
    {
        string path = Models + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", name == "Van_Glass" ? 0.8f : 0.25f);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>The FBX parts straight under a clean object, front toward +Z, with the materials above.</summary>
    private static GameObject Model(string name)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Models + name + ".fbx");
        var root = new GameObject(name);
        var parts = (GameObject)Object.Instantiate(fbx, root.transform);
        Transform A(string n) => parts.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == n);
        Vector3 Mid(Transform t) => t.GetComponent<Renderer>().bounds.center;
        Vector3 front = name == "HandTruck" ? Mid(A("Box1")) - A("Grip").position : Mid(A("Wheel_FA")) - Mid(A("Wheel_RA"));
        front.y = 0f;
        parts.transform.rotation = Quaternion.FromToRotation(front.normalized, Vector3.forward) * parts.transform.rotation;
        foreach (var t in parts.GetComponentsInChildren<Transform>().Where(t => t != parts.transform).ToArray())
        {
            // wheels turn about their own middle, whatever pivot the file gave them
            if (t.name.StartsWith("Wheel_"))
            {
                var hub = new GameObject(t.name).transform; hub.SetParent(root.transform, false); hub.position = Mid(t); t.name = "Mesh"; t.SetParent(hub, true);
            }
            else t.SetParent(root.transform, true);
        }
        Object.DestroyImmediate(parts);
        foreach (var r in root.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = r.sharedMaterials.Select(m => AssetDatabase.LoadAssetAtPath<Material>(Models + (m != null ? m.name.Split('.')[0] : "Van_Grey") + ".mat")).ToArray();
        return root;
    }
}
