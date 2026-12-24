using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The shape stretch film takes round a pallet (2026-12-24): rings from the pallet's wood to the top case, each pulled tight round
/// whatever stands at that height, then folded over the top edge. Pure maths, tested.
/// </summary>
public static class WrapShape
{
    public const int Sides = 24;            // directions round the pallet; a multiple of 4 keeps straight cases tight
    public const float Slack = 0.012f;      // off the cardboard, so it never flickers through it
    const float Step = 0.14f, Bottom = 0.05f, Fold = 0.16f;

    /// <summary>One box standing on the pallet, as its 8 corners in the pallet's own space.</summary>
    public readonly struct Box
    {
        public readonly Vector3[] Corners; public readonly float Low, High;
        public Box(Vector3[] corners)
        {
            Corners = corners; Low = float.MaxValue; High = float.MinValue;
            foreach (var c in corners) { Low = Mathf.Min(Low, c.y); High = Mathf.Max(High, c.y); }
        }
    }

    /// <summary>The heights of the rings.</summary>
    public static List<float> Heights(float top)
    {
        var ys = new List<float>();
        int n = Mathf.Max(1, Mathf.CeilToInt((top - Bottom) / Step));
        for (int i = 0; i <= n; i++) ys.Add(Mathf.Lerp(Bottom, top, i / (float)n));
        return ys;
    }

    /// <summary>The film's outline at height <paramref name="y"/>: always outside every box within <paramref name="reach"/> of it. Null = nothing there.</summary>
    public static Vector2[] Outline(IReadOnlyList<Box> boxes, float y, float reach)
    {
        var far = new float[Sides]; bool any = false;
        for (int i = 0; i < Sides; i++) far[i] = float.MinValue;
        foreach (var b in boxes)
        {
            if (b.High < y - reach || b.Low > y + reach) continue;
            any = true;
            for (int i = 0; i < Sides; i++)
            {
                var d = Direction(i);
                foreach (var c in b.Corners) far[i] = Mathf.Max(far[i], c.x * d.x + c.z * d.y);
            }
        }
        if (!any) return null;
        var ring = new Vector2[Sides];
        for (int i = 0; i < Sides; i++)
        {
            // where the two neighbouring tight lines cross
            int j = (i + 1) % Sides;
            Vector2 a = Direction(i), b = Direction(j);
            float ha = far[i] + Slack, hb = far[j] + Slack, det = a.x * b.y - a.y * b.x;
            ring[i] = new Vector2((ha * b.y - hb * a.y) / det, (a.x * hb - b.x * ha) / det);
        }
        return ring;
    }

    /// <summary>Direction i as (x, z), counted the way <see cref="Turn"/> counts.</summary>
    static Vector2 Direction(int i) { float a = i * Mathf.PI * 2f / Sides; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }

    /// <summary>How far round the pallet a point is, 0 to 1, in the pallet's own space.</summary>
    public static float Turn(Vector3 local) => Mathf.Repeat(Mathf.Atan2(local.z, local.x) / (Mathf.PI * 2f), 1f);

    /// <summary>The walk round the load, seen from above: a box with rounded corners, counted the way <see cref="Turn"/> counts.</summary>
    public static List<Vector3> Loop(float side, float front, float rear, float corner)
    {
        var p = new List<Vector3>();
        for (int c = 0; c < 4; c++)
        {
            float sx = c == 0 || c == 3 ? 1f : -1f, z = c < 2 ? front - corner : rear + corner;
            for (int i = 0; i <= 3; i++)
            {
                float a = (c + i / 3f) * Mathf.PI * 0.5f;
                p.Add(new Vector3(sx * (side - corner) + Mathf.Cos(a) * corner, 0f, z + Mathf.Sin(a) * corner));
            }
        }
        return p;
    }

    /// <summary>Film mesh in the pallet's own space, or null when nothing is on it.</summary>
    public static Mesh Build(IReadOnlyList<Box> boxes)
    {
        float top = 0f;
        foreach (var b in boxes) top = Mathf.Max(top, b.High);
        if (boxes.Count == 0 || top < Bottom + 0.05f) return null;

        var ys = Heights(top);
        float reach = ys[1] - ys[0] + 0.001f;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var h = new List<Vector2>(); var t = new List<int>();
        Vector2[] last = null;
        void Ring(Vector2[] ring, float y, float up, float along)
        {
            for (int i = 0; i <= Sides; i++)
            {
                var p = ring[i % Sides];
                float a = (i + 0.5f) / Sides;   // vertex i sits between directions i and i + 1
                v.Add(new Vector3(p.x, y, p.y));
                n.Add(new Vector3(Mathf.Cos(a * Mathf.PI * 2f), up, Mathf.Sin(a * Mathf.PI * 2f)).normalized);
                uv.Add(new Vector2(a, along)); h.Add(new Vector2(Mathf.Clamp01((y - Bottom) / (top - Bottom)), 0f));
            }
        }
        foreach (float y in ys)
        {
            var ring = Outline(boxes, y, reach) ?? last;
            if (ring == null) continue;
            Ring(ring, y, 0f, y);
            last = ring;
        }
        if (last == null) return null;
        // over the top edge
        var mid = Vector2.zero; foreach (var p in last) mid += p; mid /= Sides;
        var inner = new Vector2[Sides];
        for (int i = 0; i < Sides; i++) inner[i] = Vector2.MoveTowards(last[i], mid, Fold);
        Ring(last, top + Slack, 1f, top + 0.02f);
        Ring(inner, top + Slack, 3f, top + 0.02f + Fold);

        int row = Sides + 1;
        for (int r = 0; r + 1 < v.Count / row; r++)
            for (int i = 0; i < Sides; i++)
            {
                int a = r * row + i, b = a + row;
                t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
        var m = new Mesh { name = "PalletWrap" };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, h); m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }
}
