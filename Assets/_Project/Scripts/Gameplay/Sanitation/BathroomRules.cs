using System;
using System.Collections.Generic;
using UnityEngine;

public enum BathroomTier { Dingy, Modern, Executive }

// Saved as a number: add new ones at the end (stains, spills and cobwebs come with the dirty warehouse).
public enum MessKind { Sewage, Soot }
public enum MessOrder { None, Sanitation, Plumber }

/// <summary>One thing on the floor that has to be cleaned up. Every kind of dirt is one of these.</summary>
[Serializable]
public class Mess
{
    public int id, kind, order, seed;
    public int x, y;                     // where it comes from: the toilet's square
    public int level;                    // 0 = ground floor, 1 = second floor
    public string room, by;              // the bathroom, and who did it
    public bool leaking;                 // the toilet is still blocked: it spreads
    public long since, nextSpread, due;  // game minutes; due = when the plumber gets here
    public List<Vector2Int> cells = new();

    public Vector2Int Source => new(x, y);
    public bool IsSoot => (MessKind)kind == MessKind.Soot;
    public MessOrder Order { get => (MessOrder)order; set => order = (int)value; }
}

[Serializable]
public class SanitationState
{
    public List<Mess> messes = new();
    public int nextId = 1;
    public List<Litter> litter = new();          // see LitterService
    public List<BinSnapshot> bins = new();
    public int warnedDay;                // the day the crew started asking for a bathroom, 0 = they have one
    public int crewMinutes;              // game minutes the floor crew has been on site without one, until they start asking
    public BossGossip boss = new();      // the boss's unwashed hands
    public BossScent scent = new();      // what the attendant sprayed on them
}

/// <summary>Bathrooms (2026-12-24): every number, and how a puddle spreads and looks. No scene access.
/// Design: docs/superpowers/specs/2026-12-24-bathrooms-design.md.</summary>
public static class BathroomRules
{
    // ── going ─────────────────────────────────────────────────────────────────────────────────────────────
    public const int FirstMin = 30, FirstMax = 200, AgainMin = 190, AgainMax = 280;   // game minutes on the clock: about twice in 8 hours
    public const int LinePatience = 20, WarningDays = 3, AskAfterMinutes = 60;
    public const float SitMin = 12f, SitMax = 24f, WashSeconds = 4f, BushSeconds = 18f;   // real seconds at 1x
    public const float ShineChance = 0.4f;

    public static float ClogChance(BathroomTier t) => t switch { BathroomTier.Dingy => 0.025f, BathroomTier.Modern => 0.012f, _ => 0.003f };

    /// <summary>What one visit does to how they feel: (fun, appreciated).</summary>
    public static (float fun, float appreciated) Feel(BathroomTier t) => t switch
    {
        BathroomTier.Dingy => (-0.8f, -0.8f), BathroomTier.Modern => (0f, 0f), _ => (1f, 1.2f)
    };
    public static readonly (float fun, float appreciated) Bush = (-2f, -2.5f), GaveUp = (-0.5f, -0.7f), Shine = (1f, 0.5f);

    /// <summary>Do they wash their hands? The careful always do.</summary>
    public static bool Washes(float safety, float roll) => roll >= (safety < 40f ? 0.5f : safety < 75f ? 0.08f : 0f);

    /// <summary>When the crew starts asking for a bathroom: once they have been on site for an hour without one. No floor crew = nobody asks.</summary>
    public static void Holding(SanitationState s, bool noBathroom, bool crewHired, bool crewOnSite, int minutes, int today)
    {
        if (!noBathroom || !crewHired) { s.warnedDay = 0; s.crewMinutes = 0; return; }
        if (s.warnedDay > 0) return;
        if (crewOnSite) s.crewMinutes += minutes;
        if (s.crewMinutes >= AskAfterMinutes) s.warnedDay = Mathf.Max(1, today);
    }

    /// <summary>How many days are left before they give up asking: 0 = they use the bushes.</summary>
    public static int DaysLeft(int warnedDay, int today) => warnedDay <= 0 ? WarningDays : Mathf.Clamp(warnedDay + WarningDays - today, 0, WarningDays);

    // ── the puddle ────────────────────────────────────────────────────────────────────────────────────────
    public const int SpreadMinutes = 8, MaxCells = 18, PlumberPrice = 600, PlumberMin = 90, PlumberMax = 150;
    public const float StepFun = -1.5f, StepAppreciated = -2.5f, StepCap = 10f, SlipChance = 0.03f;
    public const int StepAgainMinutes = 30;

    /// <summary>The part of a hit that still counts today: at most <see cref="StepCap"/> points a day from walking through it.</summary>
    public static float StepShare(float hadToday) => Mathf.Clamp01((StepCap - hadToday) / -(StepFun + StepAppreciated));

    /// <summary>The next square it creeps to: the open neighbour nearest the source, with some chance in it, so it runs along the floor and out of
    /// the door instead of growing as a square. Null = nowhere left, or as big as it gets.</summary>
    public static Vector2Int? Spread(Mess m, Func<Vector2Int, bool> open)
    {
        if (m.cells.Count >= MaxCells) return null;
        Vector2Int? best = null; float least = float.MaxValue;
        var from = m.cells.Count > 0 ? m.cells[0] : m.Source;
        foreach (var c in m.cells)
            foreach (var d in Sides)
            {
                var n = c + d;
                if (m.cells.Contains(n) || !open(n)) continue;
                float cost = (n - from).magnitude + 1.6f * Noise(n, m.seed);
                if (cost < least) { least = cost; best = n; }
            }
        return best;
    }
    private static readonly Vector2Int[] Sides = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    public static float Noise(Vector2Int c, int seed)
    {
        unchecked
        {
            uint h = (uint)(c.x * 374761393 + c.y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }
    }

    public static string Size(int cells) => cells <= 2 ? "Small" : cells <= 6 ? "Bad" : cells <= 12 ? "Really bad" : "A disaster";

    /// <summary>The picture: soft blobs that run together, one per square, cut out where they are thick enough. Flat, in squares (1 = one square),
    /// centred on each square's whole number. <paramref name="fill"/> = how full each square is, 0..1.</summary>
    public static void Outline(IReadOnlyList<Vector2Int> cells, IReadOnlyList<float> fill, int seed, List<Vector2> verts, List<int> tris)
    {
        verts.Clear(); tris.Clear();
        if (cells.Count == 0) return;
        const int Per = 7;                 // samples per square
        const float Reach = 1.02f, Cut = 0.34f;
        int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
        foreach (var c in cells) { x0 = Mathf.Min(x0, c.x); y0 = Mathf.Min(y0, c.y); x1 = Mathf.Max(x1, c.x); y1 = Mathf.Max(y1, c.y); }
        int w = (x1 - x0 + 2) * Per + 1, h = (y1 - y0 + 2) * Per + 1;
        Vector2 At(int i, int j) => new(x0 - 1f + i / (float)Per, y0 - 1f + j / (float)Per);
        var f = new float[w, h];
        for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++)
            {
                var p = At(i, j);
                float sum = 0f;
                for (int k = 0; k < cells.Count; k++)
                {
                    float d = ((p - (Vector2)cells[k]).sqrMagnitude) / (Reach * Reach);
                    if (d < 1f) sum += (1f - d) * (1f - d) * Mathf.Clamp01(fill[k]);
                }
                f[i, j] = sum + 0.07f * Mathf.Sin(p.x * 5.1f + seed) * Mathf.Sin(p.y * 4.3f + seed * 0.7f) * Mathf.Min(1f, sum * 3f) - Cut;
            }

        var corner = new int[w, h]; var right = new int[w, h]; var up = new int[w, h];
        for (int i = 0; i < w; i++) for (int j = 0; j < h; j++) corner[i, j] = right[i, j] = up[i, j] = -1;
        int Add(Vector2 v) { verts.Add(v); return verts.Count - 1; }
        int Corner(int i, int j) => corner[i, j] >= 0 ? corner[i, j] : corner[i, j] = Add(At(i, j));
        int Right(int i, int j) => right[i, j] >= 0 ? right[i, j] : right[i, j] = Add(Vector2.Lerp(At(i, j), At(i + 1, j), f[i, j] / (f[i, j] - f[i + 1, j])));
        int Up(int i, int j) => up[i, j] >= 0 ? up[i, j] : up[i, j] = Add(Vector2.Lerp(At(i, j), At(i, j + 1), f[i, j] / (f[i, j] - f[i, j + 1])));

        var ring = new List<int>(8);
        for (int i = 0; i < w - 1; i++)
            for (int j = 0; j < h - 1; j++)
            {
                // Round the small square clockwise from above: corners that are in, and the points where the edge crosses.
                bool a = f[i, j] > 0f, b = f[i, j + 1] > 0f, c = f[i + 1, j + 1] > 0f, d = f[i + 1, j] > 0f;
                if (!a && !b && !c && !d) continue;
                ring.Clear();
                if (a) ring.Add(Corner(i, j));
                if (a != b) ring.Add(Up(i, j));
                if (b) ring.Add(Corner(i, j + 1));
                if (b != c) ring.Add(Right(i, j + 1));
                if (c) ring.Add(Corner(i + 1, j + 1));
                if (c != d) ring.Add(Up(i + 1, j));
                if (d) ring.Add(Corner(i + 1, j));
                if (d != a) ring.Add(Right(i, j));
                for (int k = 2; k < ring.Count; k++) { tris.Add(ring[0]); tris.Add(ring[k - 1]); tris.Add(ring[k]); }
            }
    }
}
