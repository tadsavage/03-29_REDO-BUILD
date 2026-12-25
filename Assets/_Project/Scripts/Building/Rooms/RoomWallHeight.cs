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
    Mesh _above;

    /// <summary>Gives a wall, corner or door this height; <paramref name="above"/> is what still stands on top of it (see <see cref="Arm"/>).
    /// True when that changed something.</summary>
    public static bool Fit(GameObject piece, float height, Mesh above = null)
    {
        if (!piece.TryGetComponent<RoomWallHeight>(out var it))
        {
            if (height >= Full) return false;
            it = piece.AddComponent<RoomWallHeight>();
            it.Learn();
        }
        if (Mathf.Approximately(it.Height, height) && it._above == above) return false;
        it._above = above;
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
                var mesh = high <= height || low >= height ? p.mesh : Cut(p.mesh, height);
                p.filter.sharedMesh = _above != null ? Both(mesh, _above) : mesh;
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

    static readonly Dictionary<(Mesh, Mesh), Mesh> s_both = new();
    static readonly Dictionary<(Mesh, int, float), Mesh> s_arms = new();

    static Mesh Both(Mesh a, Mesh b)
    {
        if (s_both.TryGetValue((a, b), out var both) && both != null) return both;
        both = new Mesh { name = a.name + " + " + b.name };
        both.CombineMeshes(new[] { new CombineInstance { mesh = a }, new CombineInstance { mesh = b } }, true, false);
        return s_both[(a, b)] = both;
    }

    /// <summary>The upper half of a straight wall (it runs along its own X), from just beside the middle of its square to one end, turned by
    /// <paramref name="turns"/> quarters. A wall that ends in the side of a room upstairs.</summary>
    public static Mesh Arm(Mesh straight, int turns, bool toMinus, float from)
    {
        int key = (turns & 3) * 2 + (toMinus ? 1 : 0);
        if (s_arms.TryGetValue((straight, key, from), out var arm) && arm != null) return arm;
        const float start = 0.15f;   // just inside the room's glass
        float sign = toMinus ? -1f : 1f, far = (toMinus ? -straight.bounds.max.x : straight.bounds.min.x) + 0.01f;
        arm = Instantiate(straight);
        arm.name = straight.name + " arm " + key;
        var v = arm.vertices; var n = arm.normals;
        for (int part = 0; part < straight.subMeshCount; part++)
        {
            var all = straight.GetTriangles(part);
            var keep = new List<int>(all.Length);
            for (int i = 0; i < all.Length; i += 3)
            {
                Vector3 a = v[all[i]], b = v[all[i + 1]], c = v[all[i + 2]];
                if (a.y <= from && b.y <= from && c.y <= from) continue;
                float x = a.x * sign, y = b.x * sign, z = c.x * sign;
                bool beyond = x <= start && y <= start && z <= start, end = x < far && y < far && z < far;
                if (beyond && !end) continue;   // the wall's far end closes the cut
                keep.Add(all[i]); keep.Add(all[i + 1]); keep.Add(all[i + 2]);
            }
            arm.SetTriangles(keep, part);
        }
        var turn = Quaternion.Euler(0f, (turns & 3) * 90f, 0f);
        for (int i = 0; i < v.Length; i++)
        {
            if (v[i].x * sign < start) v[i].x = start * sign;
            if (v[i].y < from) v[i].y = from;
            v[i] = turn * v[i];
            if (i < n.Length) n[i] = turn * n[i];
        }
        arm.vertices = v; arm.normals = n;
        arm.RecalculateBounds();
        return s_arms[(straight, key, from)] = arm;
    }

    /// <summary>Several arms as one.</summary>
    public static Mesh Join(Mesh a, Mesh b) => a == null ? b : Both(a, b);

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
