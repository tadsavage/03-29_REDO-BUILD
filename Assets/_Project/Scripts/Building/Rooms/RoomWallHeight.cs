using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A room wall that can be lower than the building's (2026-12-24): under a deck and upstairs. Nothing is squashed: the glass and the posts end
/// where the wall ends, the top rail sits there, and doors keep their size. Made on the piece the first time it has to be lower.
/// </summary>
public class RoomWallHeight : MonoBehaviour
{
    public const float Full = 9f;
    const float RailTop = 0.06f, UnderRail = 0.02f;

    struct Part { public MeshFilter filter; public Renderer renderer; public Mesh mesh; public Vector3 at, size; public bool on; }

    static readonly Dictionary<(Mesh, float), Mesh> s_cut = new();
    readonly List<Part> _parts = new();
    public float Height { get; private set; } = Full;

    /// <summary>Gives a wall, corner or door this height. True when that changed something.</summary>
    public static bool Fit(GameObject piece, float height)
    {
        if (!piece.TryGetComponent<RoomWallHeight>(out var it))
        {
            if (height >= Full) return false;
            it = piece.AddComponent<RoomWallHeight>();
            it.Learn();
        }
        if (Mathf.Approximately(it.Height, height)) return false;
        it.Set(height);
        return true;
    }

    void Learn()
    {
        foreach (var f in GetComponentsInChildren<MeshFilter>(true))
            if (f.sharedMesh != null && f.TryGetComponent<Renderer>(out var r))
                _parts.Add(new Part { filter = f, renderer = r, mesh = f.sharedMesh, at = f.transform.localPosition, size = f.transform.localScale, on = r.enabled });
    }

    void Set(float height)
    {
        Height = height;
        foreach (var p in _parts)
        {
            if (p.filter == null) continue;
            var t = p.filter.transform;
            bool own = t == transform;
            float foot = own ? 0f : p.at.y, scale = own ? 1f : p.size.y;
            float low = foot + p.mesh.bounds.min.y * scale, high = foot + p.mesh.bounds.max.y * scale;
            bool rail = t.name == "Rail";
            if (own)
            {
                p.filter.sharedMesh = high <= height || low >= height ? p.mesh : Cut(p.mesh, height);
                p.renderer.enabled = p.on && low < height;
                continue;
            }
            if (t.parent != transform) continue;   // the door's leaf and handle
            t.localPosition = p.at; t.localScale = p.size;
            p.renderer.enabled = p.on && (rail || low < height - 0.05f);
            if (height >= Full || high <= height) continue;
            if (rail) t.localPosition = new Vector3(p.at.x, height - RailTop, p.at.z);
            else if (low < height - 0.05f)
            {
                t.localPosition = new Vector3(p.at.x, (low + height - UnderRail) * 0.5f, p.at.z);
                t.localScale = new Vector3(p.size.x, p.size.y * (height - UnderRail - low) / (high - low), p.size.z);
            }
        }
        if (TryGetComponent<BuildingData>(out var bd)) bd.FitObstacle(height);
    }

    /// <summary>The wall up to this height, closed by its own top. What is wholly above the cut is left out, so nothing lies flat in a heap there.</summary>
    public static Mesh Cut(Mesh whole, float height)
    {
        if (s_cut.TryGetValue((whole, height), out var cut) && cut != null) return cut;
        cut = Instantiate(whole);
        cut.name = whole.name + " " + height;
        var v = cut.vertices;
        float top = whole.bounds.max.y - 0.01f;
        for (int part = 0; part < whole.subMeshCount; part++)
        {
            var all = whole.GetTriangles(part);
            var keep = new List<int>(all.Length);
            for (int i = 0; i < all.Length; i += 3)
            {
                float a = v[all[i]].y, b = v[all[i + 1]].y, c = v[all[i + 2]].y;
                bool above = a >= height && b >= height && c >= height, lid = a > top && b > top && c > top;
                if (above && !lid) continue;
                keep.Add(all[i]); keep.Add(all[i + 1]); keep.Add(all[i + 2]);
            }
            cut.SetTriangles(keep, part);
        }
        for (int i = 0; i < v.Length; i++) if (v[i].y > height) v[i].y = height;
        cut.vertices = v;
        cut.RecalculateBounds();
        return s_cut[(whole, height)] = cut;
    }
}
