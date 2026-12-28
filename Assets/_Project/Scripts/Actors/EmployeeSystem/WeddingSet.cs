using GameCore.Inventory;
using System.Collections.Generic;
using UnityEngine;

/// <summary>The scenery of a warehouse wedding (2026-12-23): an arch with flowers, a carpet, a cake, rice, and pallet jacks that dance. The jacks are copies to
/// look at, the real ones stay where they are. No colliders: nobody can walk into it or get stuck on it.</summary>
public class WeddingSet : MonoBehaviour
{
    private readonly List<Transform> _jacks = new();
    private readonly List<Vector3> _homes = new();
    private readonly List<(Transform t, Vector3 v)> _rice = new();
    private readonly List<Material> _mats = new();
    private bool _party;
    private float _riceAt, _start;

    public static WeddingSet Build(Vector3 at)
    {
        var go = new GameObject("WeddingSet");
        go.transform.position = at;
        var s = go.AddComponent<WeddingSet>();
        s.Make();
        return s;
    }

    private Material Mat(Color c)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
        m.SetFloat("_Smoothness", 0.15f);
        _mats.Add(m);
        return m;
    }

    private Transform Prim(PrimitiveType type, Vector3 at, Vector3 size, Material m, Transform parent = null)
    {
        var g = GameObject.CreatePrimitive(type);
        var c = g.GetComponent<Collider>(); if (c != null) { c.enabled = false; Destroy(c); }
        g.layer = 2;   // Ignore Raycast
        g.transform.SetParent(parent != null ? parent : transform, false);
        g.transform.localPosition = at; g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g.transform;
    }

    private void Make()
    {
        var white = Mat(new Color(0.95f, 0.95f, 0.93f)); var pink = Mat(new Color(0.95f, 0.55f, 0.65f)); var red = Mat(new Color(0.75f, 0.12f, 0.18f)); var green = Mat(new Color(0.35f, 0.60f, 0.32f));
        const float z = 1.35f, w = 1.15f, h = 2.0f;
        Prim(PrimitiveType.Cube, new Vector3(0f, 0.015f, -0.6f), new Vector3(1.3f, 0.02f, 4.2f), red);
        Prim(PrimitiveType.Cylinder, new Vector3(-w, h / 2f, z), new Vector3(0.09f, h / 2f, 0.09f), white);
        Prim(PrimitiveType.Cylinder, new Vector3(w, h / 2f, z), new Vector3(0.09f, h / 2f, 0.09f), white);
        for (int i = 0; i <= 16; i++)
        {
            float a = Mathf.PI * i / 16f;
            float r = 0.15f + 0.07f * Mathf.Abs(Mathf.Sin(i * 2.3f));
            Prim(PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * w, h + Mathf.Sin(a) * 0.65f, z + 0.04f * Mathf.Sin(i * 5f)), Vector3.one * r * 1.5f, i % 3 == 0 ? white : i % 3 == 1 ? pink : green);
        }
        // the cake on a pallet-sized table
        var cake = new GameObject("Cake").transform; cake.SetParent(transform, false); cake.localPosition = new Vector3(2.1f, 0f, 0.9f);
        Prim(PrimitiveType.Cube, new Vector3(0f, 0.4f, 0f), new Vector3(0.8f, 0.8f, 0.8f), white, cake);
        for (int i = 0; i < 3; i++)
        {
            float d = 0.62f - i * 0.18f;
            Prim(PrimitiveType.Cylinder, new Vector3(0f, 0.9f + i * 0.2f, 0f), new Vector3(d, 0.1f, d), i % 2 == 0 ? pink : white, cake);
        }
        Prim(PrimitiveType.Sphere, new Vector3(-0.05f, 1.46f, 0f), Vector3.one * 0.1f, white, cake); Prim(PrimitiveType.Sphere, new Vector3(0.05f, 1.46f, 0f), Vector3.one * 0.1f, red, cake);
        CopyJacks();
    }

    private void CopyJacks()
    {
        MHEOperatorSlot model = null;
        foreach (var s in MHEOperatorSlot.All) if (s != null && s.IsSelectorJack && !s.OperatorAboard) { model = s; break; }
        if (model == null) foreach (var s in MHEOperatorSlot.All) if (s != null && s.IsSelectorJack) { model = s; break; }
        if (model == null) return;
        foreach (float x in new[] { -3.6f, 3.9f })
        {
            var j = new GameObject("DancingJack").transform;
            j.SetParent(transform, false); j.localPosition = new Vector3(x, 0f, 2.6f);
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                var f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null || !r.enabled || r.name.Contains("Shadow") || r.GetComponentInParent<EmployeeIdentity>() != null || r.GetComponentInParent<PalletData>() != null) continue;
                var g = new GameObject(r.name) { layer = 2 };
                g.transform.SetParent(j, false);
                var m = model.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
                g.transform.localPosition = m.GetColumn(3); g.transform.localRotation = m.rotation; g.transform.localScale = m.lossyScale;
                g.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                g.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
            }
            j.localScale = Vector3.one * 0.8f;
            _jacks.Add(j); _homes.Add(j.localPosition);
        }
    }

    public void Party() { _party = true; _start = Time.time; }

    /// <summary>Every frame: the jacks sway, hop and turn in step, and now and then a handful of rice flies.</summary>
    public void Dance()
    {
        if (!_party) return;
        float t = Time.time - _start;
        for (int i = 0; i < _jacks.Count; i++)
        {
            float s = i % 2 == 0 ? 1f : -1f, beat = t * 2.2f * Mathf.PI;   // about 130 beats a minute
            _jacks[i].localPosition = _homes[i] + new Vector3(Mathf.Sin(beat * 0.25f) * 0.35f * s, Mathf.Abs(Mathf.Sin(beat * 0.5f)) * 0.16f, 0f);
            _jacks[i].localRotation = Quaternion.Euler(Mathf.Sin(beat * 0.5f) * 5f, s * (t * 50f + Mathf.Sin(beat * 0.25f) * 25f), Mathf.Sin(beat * 0.5f) * 7f * s);
        }
        if (Time.time >= _riceAt) { _riceAt = Time.time + 2.5f; Rice(); }
        for (int i = _rice.Count - 1; i >= 0; i--)
        {
            var (g, v) = _rice[i];
            v += Vector3.down * 6f * Time.deltaTime;
            Vector3 p = g.localPosition + v * Time.deltaTime;
            if (p.y <= 0.02f) { Destroy(g.gameObject); _rice.RemoveAt(i); continue; }
            g.localPosition = p; _rice[i] = (g, v);
        }
    }

    private void Rice()
    {
        if (_mats.Count == 0) return;
        for (int i = 0; i < 26; i++)
        {
            float a = Random.Range(0f, 2f * Mathf.PI);
            Vector3 from = new Vector3(Mathf.Cos(a) * 2.6f, 1.6f, 0.9f + Mathf.Sin(a) * 2.2f), to = new Vector3(Random.Range(-0.5f, 0.5f), 0f, 0.9f + Random.Range(-0.4f, 0.4f));
            Vector3 d = to - from;
            var g = Prim(PrimitiveType.Cube, from, new Vector3(0.035f, 0.035f, 0.07f), _mats[0]);
            g.localRotation = Random.rotation;
            _rice.Add((g, new Vector3(d.x * 0.8f, Random.Range(2.2f, 3.4f), d.z * 0.8f)));
        }
    }

    public void Remove() { if (this != null) Destroy(gameObject); }
    private void OnDestroy() { foreach (var m in _mats) if (m != null) Destroy(m); }
}
