using System.Collections.Generic;
using UnityEngine;

/// <summary>Where rainwater stands on an old flat roof that has begun to sag (Mr Savage, 2026-12-28), and the shape of each pool. Numbers only.
/// Always the same for the same roof.</summary>
public static class RoofPools
{
    /// <summary>One pool for about this many squares of roof.</summary>
    public const int SquaresEach = 110;
    public const int Most = 10;
    /// <summary>Free roof between a pool and the parapet or anything standing there, metres.</summary>
    public const float Margin = 0.45f;
    public const float Apart = 2f;

    /// <summary>Metres from the grid's corner; <see cref="Turn"/> in degrees from the x axis.</summary>
    public struct Pool { public Vector2 At; public float Length, Width, Turn; public int Seed; }

    public static int Wanted(int squares) => squares < 12 ? 0 : Mathf.Clamp(Mathf.RoundToInt(squares / (float)SquaresEach), 1, Most);

    public static List<Pool> Place(bool[,] roof, IReadOnlyList<RectInt> taken, float cell)
    {
        int w = roof.GetLength(0), h = roof.GetLength(1);
        var free = new bool[w, h]; var cells = new List<Vector2Int>(); int squares = 0;
        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) if (roof[x, y]) { squares++; free[x, y] = true; }
        foreach (var r in taken)
            for (int x = Mathf.Max(0, r.xMin); x < Mathf.Min(w, r.xMax); x++) for (int y = Mathf.Max(0, r.yMin); y < Mathf.Min(h, r.yMax); y++) free[x, y] = false;
        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) if (free[x, y]) cells.Add(new Vector2Int(x, y));
        cells.Sort((a, b) => { int c = Hash(a).CompareTo(Hash(b)); return c != 0 ? c : a.x != b.x ? a.x - b.x : a.y - b.y; });

        var pools = new List<Pool>(); int wanted = Wanted(squares);
        foreach (float scale in new[] { 1f, 0.8f, 0.6f, 0.4f })                  // smaller ones only where no big one fits
            foreach (var c in cells)
            {
                if (pools.Count >= wanted) return pools;
                int seed = Hash(c);
                var p = new Pool { At = new Vector2(c.x + 0.5f, c.y + 0.5f) * cell, Seed = seed,
                                   Length = (6.6f + seed % 13 * 0.13f) * scale, Width = (3.6f + seed / 13 % 9 * 0.11f) * scale };
                for (int i = 0; i < 6; i++)
                {
                    p.Turn = (seed / 117 % 12 + i * 2) * 15f % 180f;
                    if (!Fits(p, free, cell, pools)) continue;
                    pools.Add(p); break;
                }
            }
        return pools;
    }

    private static bool Fits(Pool p, bool[,] free, float cell, List<Pool> others)
    {
        foreach (var o in others) if (Vector2.Distance(o.At, p.At) < (o.Length + p.Length) / 2f + Apart) return false;
        float a = p.Turn * Mathf.Deg2Rad; var along = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var across = new Vector2(-along.y, along.x);
        for (float r = 1f; r > 0f; r -= 0.33f)
            for (int i = 0; i < 24; i++)
            {
                float t = i / 24f * Mathf.PI * 2f;
                var at = (p.At + along * (Mathf.Cos(t) * (p.Length / 2f + Margin) * r) + across * (Mathf.Sin(t) * (p.Width / 2f + Margin) * r)) / cell;
                int x = Mathf.FloorToInt(at.x), y = Mathf.FloorToInt(at.y);
                if (x < 0 || y < 0 || x >= free.GetLength(0) || y >= free.GetLength(1) || !free[x, y]) return false;
            }
        return true;
    }

    /// <summary>How far the water reaches in a direction (radians), as a part of the ellipse: wavy, with one side pushed in. Never past it.</summary>
    public static float Reach(int seed, float angle)
    {
        float s = seed % 97, wave = Mathf.Sin(angle * 2f + s) * 0.05f + Mathf.Sin(angle * 3f + s * 1.7f) * 0.05f + Mathf.Sin(angle * 7f + s * 2.3f) * 0.02f;
        float side = (seed / 97 % 2 == 0 ? 90f : 270f) + seed % 40 - 20f;
        float off = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, side) / 34f;
        return 0.88f + wave - 0.3f * Mathf.Exp(-off * off);
    }

    private static int Hash(Vector2Int c)
    {
        unchecked { uint h = (uint)(c.x * 73856093) ^ (uint)(c.y * 19349663); h ^= h >> 13; h *= 1274126177u; h ^= h >> 16; return (int)(h & 0x7fffffff); }
    }
}
