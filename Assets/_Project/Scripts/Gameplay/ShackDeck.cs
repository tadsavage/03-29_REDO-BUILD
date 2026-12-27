using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The concrete platform the guard shack stands on (2026-12-20). Its mesh (named GS_CardReader in the prefab) has no collider and the
/// whole shack is left out of the NavMesh bake (BuildingData: a standard blocking object), so the mesh under it was the asphalt (0.02 m)
/// and everyone walking over it sank 0.22 m into it, the guard (scripted walks at y 0) too.
/// This finds the platform's top from the shack's own meshes: the big, upward-facing, low surface (top within 0.05..0.6 m of the shack's
/// base, at least 2 m² of it). <see cref="NavMeshManager"/> bakes a thin walkable box there; <see cref="GuardController"/> stands on it.
/// </summary>
public static class ShackDeck
{
    private struct Deck { public Bounds box; public float top; public Vector3 pos; public Quaternion rot; public bool ok; }

    private static readonly List<TruckYardManager> s_shacks = new();
    private static readonly Dictionary<TruckYardManager, Deck> s_decks = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_shacks.Clear(); s_decks.Clear(); }

    public static IReadOnlyList<TruckYardManager> Shacks => s_shacks;
    public static void Register(TruckYardManager shack) { if (shack != null && !s_shacks.Contains(shack)) s_shacks.Add(shack); }
    public static void Unregister(TruckYardManager shack) { s_shacks.Remove(shack); s_decks.Remove(shack); }

    /// <summary>The platform's top under <paramref name="p"/> (x/z only), if <paramref name="p"/> is over a shack platform.</summary>
    public static bool TryTopAt(Vector3 p, out float top)
    {
        top = 0f;
        for (int i = s_shacks.Count - 1; i >= 0; i--)
        {
            var s = s_shacks[i];
            if (s == null) { s_shacks.RemoveAt(i); continue; }
            var d = Get(s);
            if (!d.ok) continue;
            if (p.x >= d.box.min.x && p.x <= d.box.max.x && p.z >= d.box.min.z && p.z <= d.box.max.z) { top = d.top; return true; }
        }
        return false;
    }

    /// <summary>Every platform: world x/z rectangle and top height (for the NavMesh bake).</summary>
    public static IEnumerable<(Bounds box, float top)> All()
    {
        for (int i = s_shacks.Count - 1; i >= 0; i--)
        {
            var s = s_shacks[i];
            if (s == null || !s.isActiveAndEnabled) continue;
            var d = Get(s);
            if (d.ok) yield return (d.box, d.top);
        }
    }

    private static Deck Get(TruckYardManager s)
    {
        var t = s.transform;
        if (s_decks.TryGetValue(s, out var d) && d.pos == t.position && d.rot == t.rotation) return d;   // re-measured when the shack is moved
        d = Measure(t);
        s_decks[s] = d;
        return d;
    }

    private static Deck Measure(Transform root)
    {
        var d = new Deck { pos = root.position, rot = root.rotation };
        float baseY = root.position.y;
        Bounds box = default; bool any = false;
        float area = 0f, ySum = 0f;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))
        {
            var m = mf.sharedMesh;
            if (m == null || !m.isReadable) continue;
            var mx = mf.transform.localToWorldMatrix;
            var v = m.vertices; var tr = m.triangles;
            for (int i = 0; i + 2 < tr.Length; i += 3)
            {
                Vector3 a = mx.MultiplyPoint3x4(v[tr[i]]), b = mx.MultiplyPoint3x4(v[tr[i + 1]]), c = mx.MultiplyPoint3x4(v[tr[i + 2]]);
                Vector3 n = Vector3.Cross(b - a, c - a);
                float twice = n.magnitude;
                if (twice < 1e-6f || n.y / twice < 0.95f) continue;   // upward-facing only
                float y = (a.y + b.y + c.y) / 3f - baseY;
                if (y < 0.05f || y > 0.6f) continue;                  // a raised deck, not the ground or a roof / sill up high
                float ar = twice * 0.5f;
                area += ar; ySum += ar * (y + baseY);
                if (!any) { box = new Bounds(a, Vector3.zero); any = true; }
                box.Encapsulate(a); box.Encapsulate(b); box.Encapsulate(c);
            }
        }
        if (!any || area < 2f) return d;   // no platform (a door sill alone is ~0.1 m²)
        d.top = ySum / area;
        d.box = box;
        d.ok = true;
        return d;
    }
}
