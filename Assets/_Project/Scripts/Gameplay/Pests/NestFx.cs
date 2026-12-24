using System.Collections.Generic;
using UnityEngine;

/// <summary>The first sign of a nest (2026-12-24): droppings and chewed card around a pallet, before it is ruined. It follows the pallet from
/// outside its hierarchy (stacking measures every mesh under a pallet).</summary>
public class NestFx : MonoBehaviour
{
    private static Material s_dirt, s_card;
    private Transform _pallet;
    private readonly List<Mesh> _meshes = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_dirt = s_card = null;

    public static NestFx On(Transform pallet, string id, Transform root)
    {
        var go = new GameObject("Nest");
        go.transform.SetParent(root, false);
        var fx = go.AddComponent<NestFx>();
        fx._pallet = pallet;
        var rng = new System.Random(id.GetHashCode());
        if (s_dirt == null) { s_dirt = Mat(new Color(0.09f, 0.06f, 0.04f)); s_card = Mat(new Color(0.72f, 0.58f, 0.38f)); }
        fx.Scatter(rng, 70, 0.018f, 0.045f, s_dirt);
        fx.Scatter(rng, 26, 0.03f, 0.09f, s_card);
        fx.LateUpdate();
        return fx;
    }

    private static Material Mat(Color c)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.15f); m.SetFloat("_Cull", 0f);
        return m;
    }

    /// <summary>Flat scraps in a ring round the foot of the pallet.</summary>
    private void Scatter(System.Random rng, int count, float small, float big, Material mat)
    {
        float R(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < count; i++)
        {
            float a = R(0f, 6.283f), far = R(0.6f, 1.15f), len = R(small, big), turn = R(0f, 6.283f);
            var c = new Vector3(Mathf.Cos(a) * far, 0.012f + R(0f, 0.006f), Mathf.Sin(a) * far);
            var x = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * len;
            var z = new Vector3(-x.z, 0f, x.x) * 0.45f;
            int at = v.Count;
            v.Add(c - x); v.Add(c + z); v.Add(c + x); v.Add(c - z);
            t.Add(at); t.Add(at + 1); t.Add(at + 2); t.Add(at); t.Add(at + 2); t.Add(at + 3);
        }
        var mesh = new Mesh { name = "Nest" };
        mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        _meshes.Add(mesh);
        var go = new GameObject("Scraps");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void LateUpdate()
    {
        if (_pallet == null) { Destroy(gameObject); return; }
        transform.SetPositionAndRotation(_pallet.position, _pallet.rotation);
    }

    private void OnDestroy() { foreach (var m in _meshes) if (m != null) Destroy(m); }
}
