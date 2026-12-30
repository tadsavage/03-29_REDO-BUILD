using System.Collections.Generic;
using UnityEngine;

/// <summary>A urinal (2026-12-28). It comes with the bathroom on wall squares nothing else stands on, so bathrooms in old saves have one too; worked out by
/// <see cref="Bathroom.Bind"/>, never saved, no price. For the boss on foot. Stands like every wall piece: back on the wall, facing +Z.</summary>
public class BathroomUrinal : MonoBehaviour
{
    // The bathroom wall ends in a sloped skirt: -0.465 at the floor to -1.006 at 0.72 m, so at the bowl's foot (0.36) it is already out at -0.73.
    // The urinal hangs on a tiled box that stands out past that; WallAt is the box's face, where the china's back is.
    public const float WallAt = -0.72f, Deep = 0.36f;
    private const float Tiled = -1.165f, BoxHalf = 0.45f, BoxTop = 1.5f, Cap = 0.04f;
    public bool NeedsFlush { get; set; }
    public Vector3 Bowl => transform.TransformPoint(0f, 0.72f, WallAt + 0.16f);
    public Vector3 Valve => transform.TransformPoint(0f, 1.36f, WallAt + 0.06f);
    public Vector3 StandPoint => transform.TransformPoint(0f, 0f, WallAt + Deep + 0.17f);
    public Vector3 StepBack => transform.TransformPoint(0f, 0f, WallAt + Deep + 0.42f);

    /// <summary>Which free wall squares get one, the farthest from the door first. <paramref name="taken"/> = something stands there.</summary>
    public static List<(Vector2Int cell, int turns)> Places(RectInt room, Vector2Int door, RoomType type, System.Func<Vector2Int, bool> taken, int most)
    {
        var free = new List<(Vector2Int cell, int turns)>();
        var way = RoomRules.Inside(room, door);
        foreach (var c in room.allPositionsWithin)
        {
            if (RoomRules.IsWall(room, c) || c == way || taken(c)) continue;
            for (int prefer = 0; prefer < 4; prefer++)
            {
                int turns = RoomRules.WallTurns(room, door, RoomRules.StallId, c, prefer, type);
                if (turns != prefer) continue;
                var front = c + RoomRules.Front(turns);
                if (RoomRules.IsWall(room, front) || taken(front)) continue;
                free.Add((c, turns));
                break;
            }
        }
        free.Sort((a, b) =>
        {
            int d = (b.cell - door).sqrMagnitude.CompareTo((a.cell - door).sqrMagnitude);
            return d != 0 ? d : a.cell.x != b.cell.x ? a.cell.x.CompareTo(b.cell.x) : a.cell.y.CompareTo(b.cell.y);
        });
        // A second one hangs beside the first where it can.
        if (free.Count > 1 && most > 1)
        {
            var first = free[0];
            int next = free.FindIndex(1, p => p.turns == first.turns && (p.cell - first.cell).sqrMagnitude == 1);
            if (next > 1) { var p = free[next]; free.RemoveAt(next); free.Insert(1, p); }
        }
        if (free.Count > most) free.RemoveRange(most, free.Count - most);
        return free;
    }

    // ── the look, by code ─────────────────────────────────────────────────────────────────────────────────

    private static Mesh s_shell, s_box;
    private static readonly Material[] s_china = new Material[3], s_metal = new Material[3];
    private static Material s_dark, s_cake;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_shell = s_box = null; s_dark = s_cake = null; for (int i = 0; i < 3; i++) s_china[i] = s_metal[i] = null; }

    public static BathroomUrinal Make(Transform parent, Vector3 at, int turns, BathroomTier tier)
    {
        var go = new GameObject("Urinal");
        go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turns * 90f, 0f));
        int k = (int)tier;
        if (s_china[k] == null) s_china[k] = Paint(k == 0 ? new Color(0.66f, 0.62f, 0.44f) : k == 1 ? new Color(0.93f, 0.95f, 0.97f) : new Color(0.97f, 0.94f, 0.86f), k == 0 ? 0.25f : 0.8f, 0f);
        if (s_metal[k] == null) s_metal[k] = Paint(k == 0 ? new Color(0.42f, 0.36f, 0.28f) : k == 1 ? new Color(0.75f, 0.78f, 0.8f) : new Color(0.83f, 0.62f, 0.25f), k == 0 ? 0.3f : 0.8f, 0.6f);
        if (s_dark == null) s_dark = Paint(new Color(0.12f, 0.12f, 0.12f), 0.4f, 0f);
        if (s_cake == null) s_cake = Paint(new Color(0.25f, 0.55f, 0.95f), 0.3f, 0f);
        if (s_shell == null) s_shell = Shell();
        if (s_box == null) s_box = Box();
        var box = new GameObject("Backing", typeof(MeshFilter), typeof(MeshRenderer));
        box.transform.SetParent(go.transform, false);
        box.GetComponent<MeshFilter>().sharedMesh = s_box; box.GetComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("Bathrooms/Wall" + tier);
        var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
        if (cap.TryGetComponent(out Collider cc)) { cc.enabled = false; Destroy(cc); }
        cap.name = "Shelf"; cap.transform.SetParent(go.transform, false);
        cap.transform.localPosition = new Vector3(0f, BoxTop + Cap * 0.5f, (Tiled + WallAt + 0.03f) * 0.5f);
        cap.transform.localScale = new Vector3(BoxHalf * 2f + 0.04f, Cap, WallAt + 0.03f - Tiled);
        cap.GetComponent<Renderer>().sharedMaterial = s_china[k];
        var shell = new GameObject("Bowl", typeof(MeshFilter), typeof(MeshRenderer));
        shell.transform.SetParent(go.transform, false); shell.transform.localPosition = new Vector3(0f, 0f, WallAt);
        shell.GetComponent<MeshFilter>().sharedMesh = s_shell; shell.GetComponent<MeshRenderer>().sharedMaterial = s_china[k];
        Part(go.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.527f, 0.17f), new Vector3(0.09f, 0.004f, 0.09f), s_dark);
        Part(go.transform, PrimitiveType.Cylinder, new Vector3(0.03f, 0.54f, 0.19f), new Vector3(0.07f, 0.012f, 0.07f), s_cake);
        Part(go.transform, PrimitiveType.Cylinder, new Vector3(0f, 1.27f, 0.06f), new Vector3(0.035f, 0.09f, 0.035f), s_metal[k]);
        Part(go.transform, PrimitiveType.Cube, new Vector3(0f, 1.36f, 0.05f), new Vector3(0.09f, 0.09f, 0.1f), s_metal[k]);
        Part(go.transform, PrimitiveType.Cube, new Vector3(0.07f, 1.37f, 0.08f), new Vector3(0.12f, 0.022f, 0.03f), s_metal[k]);
        return go.AddComponent<BathroomUrinal>();
    }

    private static Material Paint(Color c, float smooth, float metal)
    {
        var m = new Material(Resources.Load<Material>("Bathrooms/WallModern")) { name = "Urinal" };
        m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        return m;
    }

    private static void Part(Transform to, PrimitiveType shape, Vector3 at, Vector3 size, Material m)
    {
        var p = GameObject.CreatePrimitive(shape);
        if (p.TryGetComponent(out Collider c)) { c.enabled = false; Destroy(c); }
        p.transform.SetParent(to, false); p.transform.localPosition = at + Vector3.forward * WallAt; p.transform.localScale = size;
        p.GetComponent<Renderer>().sharedMaterial = m;
    }

    /// <summary>Front and both sides of the box, tiled by the metre like the walls (see Bathroom.Tiles).</summary>
    private static Mesh Box()
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        void Face(Vector3 from, Vector3 to)      // left and right bottom corner, as seen from in front of the face
        {
            int i = v.Count; var up = Vector3.up * BoxTop; float w = Vector3.Distance(from, to);
            v.Add(from); v.Add(from + up); v.Add(to + up); v.Add(to);
            uv.Add(Vector2.zero); uv.Add(new Vector2(0f, BoxTop)); uv.Add(new Vector2(w, BoxTop)); uv.Add(new Vector2(w, 0f));
            t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        Vector3 backR = new(BoxHalf, 0f, Tiled), frontR = new(BoxHalf, 0f, WallAt), frontL = new(-BoxHalf, 0f, WallAt), backL = new(-BoxHalf, 0f, Tiled);
        Face(frontR, frontL); Face(backR, frontR); Face(frontL, backL);
        var m = new Mesh { name = "UrinalBacking" };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        return m;
    }

    /// <summary>Half ovals stacked on top of each other: outside, inside, and the rim between them round the opening. z = 0 is the wall.</summary>
    private static Mesh Shell()
    {
        // height, half width, depth, half the opening in degrees
        var outer = new[] { (0.36f, 0.02f, 0.04f, 0f), (0.38f, 0.09f, 0.13f, 0f), (0.44f, 0.15f, 0.24f, 0f), (0.53f, 0.19f, 0.33f, 0f), (0.61f, 0.205f, Deep, 0f), (0.64f, 0.207f, 0.358f, 14f), (0.68f, 0.206f, 0.345f, 40f),
            (0.76f, 0.203f, 0.30f, 60f), (0.90f, 0.198f, 0.245f, 66f), (1.02f, 0.193f, 0.215f, 60f), (1.10f, 0.188f, 0.20f, 42f), (1.14f, 0.184f, 0.195f, 14f), (1.17f, 0.178f, 0.185f, 0f), (1.20f, 0.15f, 0.15f, 0f), (1.21f, 0.02f, 0.03f, 0f) };
        const int Around = 14; const float Thick = 0.032f;
        var v = new List<Vector3>(); var t = new List<int>();
        int rows = outer.Length;
        int Sheet(bool inside)
        {
            int start = v.Count;
            foreach (var (y0, w0, d0, open) in outer)
            {
                float y = inside ? Mathf.Clamp(y0, 0.525f, 1.155f) : y0, w = w0, d = d0;
                if (inside)
                {
                    float close = y0 < 0.5f ? Mathf.InverseLerp(0.36f, 0.5f, y0) : y0 > 1.16f ? Mathf.InverseLerp(1.21f, 1.16f, y0) : 1f;
                    w = Mathf.Max(0.004f, (Mathf.Lerp(0.16f, w0, close) - Thick) * close); d = Mathf.Max(0.004f, (Mathf.Lerp(0.27f, d0, close) - Thick) * close);
                }
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i <= Around; i++)
                    {
                        float a = Mathf.Lerp(open, 90f, i / (float)Around) * Mathf.Deg2Rad;
                        v.Add(new Vector3(side * w * Mathf.Sin(a), y, Mathf.Max(inside ? 0.01f : 0f, d * Mathf.Cos(a))));
                    }
            }
            return start;
        }
        int At(int start, int row, int side, int i) => start + row * 2 * (Around + 1) + side * (Around + 1) + i;
        void Quad(int a, int b, int c, int d, bool flip)
        {
            if (flip) t.AddRange(new[] { a, c, b, a, d, c }); else t.AddRange(new[] { a, b, c, a, c, d });
        }
        int o = Sheet(false), n = Sheet(true);
        for (int r = 0; r < rows - 1; r++)
            for (int s = 0; s < 2; s++)
                for (int i = 0; i < Around; i++)
                {
                    Quad(At(o, r, s, i), At(o, r + 1, s, i), At(o, r + 1, s, i + 1), At(o, r, s, i + 1), s == 1);
                    Quad(At(n, r, s, i), At(n, r + 1, s, i), At(n, r + 1, s, i + 1), At(n, r, s, i + 1), s == 0);
                }
        // the rim round the opening, with corners of its own so it stays a crisp edge
        for (int r = 0; r < rows - 1; r++)
        {
            if (outer[r].Item4 <= 0f && outer[r + 1].Item4 <= 0f) continue;
            for (int s = 0; s < 2; s++)
            {
                int k = v.Count;
                v.Add(v[At(o, r, s, 0)]); v.Add(v[At(o, r + 1, s, 0)]); v.Add(v[At(n, r + 1, s, 0)]); v.Add(v[At(n, r, s, 0)]);
                Quad(k, k + 1, k + 2, k + 3, s == 0);
            }
        }
        // the back of the inside
        int b0 = v.Count;
        foreach (var y in new[] { 0.5f, 1.16f }) { v.Add(new Vector3(-0.18f, y, 0.012f)); v.Add(new Vector3(0.18f, y, 0.012f)); }
        Quad(b0, b0 + 2, b0 + 3, b0 + 1, true);
        var m = new Mesh { name = "Urinal" };
        m.SetVertices(v); m.SetTriangles(t, 0); m.SetUVs(0, new List<Vector2>(new Vector2[v.Count])); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }
}
