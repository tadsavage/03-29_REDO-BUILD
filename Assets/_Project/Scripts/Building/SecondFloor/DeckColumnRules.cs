using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Where the concrete columns under the second floor stand (2026-12-24): on its corners, along its edges and in rows inside, 6 to 8 m
/// apart. A square that is taken sends its column to the nearest free one, or it is left out. No scene access.</summary>
public static class DeckColumnRules
{
    /// <summary>At most this many squares between two columns: 6 x 1.325 m = 7.95 m.</summary>
    public const int Spacing = 6;
    /// <summary>Two columns never stand closer than this, in squares, corners aside.</summary>
    public const int Closest = 3;
    const int Reach = 2;

    public const float Width = 0.42f, YellowTop = 1.524f;   // five feet

    static readonly Vector2Int[] Sides = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    /// <summary>The columns' squares, and which way each is pushed to stand under the edge: (0,0) = middle of the square.</summary>
    public static Dictionary<Vector2Int, Vector2Int> Place(ISet<Vector2Int> deck, Func<Vector2Int, bool> free)
    {
        var all = new Dictionary<Vector2Int, Vector2Int>();
        if (deck.Count == 0) return all;

        // The same order every time: a set has none.
        var squares = new List<Vector2Int>(deck);
        squares.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));

        foreach (var c in squares) if (IsCorner(deck, c)) Put(c, true);

        foreach (var c in squares)
            foreach (var side in Sides)
            {
                var along = new Vector2Int(Mathf.Abs(side.y), Mathf.Abs(side.x));
                if (!IsEdge(c, side) || IsEdge(c - along, side)) continue;   // only where a straight edge begins
                int last = 0;
                while (IsEdge(c + along * (last + 1), side)) last++;
                foreach (int step in Steps(last)) Put(c + along * step, true);
            }

        int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
        foreach (var c in squares) { x0 = Mathf.Min(x0, c.x); y0 = Mathf.Min(y0, c.y); x1 = Mathf.Max(x1, c.x); y1 = Mathf.Max(y1, c.y); }
        foreach (int y in Steps(y1 - y0))
            foreach (int x in Steps(x1 - x0))
            {
                var c = new Vector2Int(x0 + x, y0 + y);
                if (deck.Contains(c) && !Array.Exists(Sides, side => IsEdge(c, side))) Put(c, false);   // the edges have theirs
            }
        return all;

        bool IsEdge(Vector2Int c, Vector2Int side) => deck.Contains(c) && !deck.Contains(c + side);

        void Put(Vector2Int wanted, bool edge)
        {
            Vector2Int? best = null; float least = float.MaxValue;
            for (int y = -Reach; y <= Reach; y++)
                for (int x = -Reach; x <= Reach; x++)
                {
                    var c = wanted + new Vector2Int(x, y);
                    if (!deck.Contains(c)) continue;
                    // The nearest one; an edge column would rather slide along its edge than step inside.
                    float cost = new Vector2(x, y).magnitude + (edge && Push(deck, c) == Vector2Int.zero ? 1.5f : 0f);
                    if (cost < least && free(c) && !Crowded(c, wanted)) { least = cost; best = c; }
                }
            if (best is { } at) all[at] = Push(deck, at);
        }

        bool Crowded(Vector2Int c, Vector2Int wanted)
        {
            bool corner = c == wanted && IsCorner(deck, c);
            foreach (var o in all.Keys)
                if (o == c || (!(corner && IsCorner(deck, o)) && Mathf.Max(Mathf.Abs(o.x - c.x), Mathf.Abs(o.y - c.y)) < Closest)) return true;
            return false;
        }
    }

    /// <summary>From 0 to <paramref name="last"/> in equal steps of at most <see cref="Spacing"/>.</summary>
    public static IEnumerable<int> Steps(int last)
    {
        int n = Mathf.Max(1, Mathf.CeilToInt(last / (float)Spacing));
        for (int i = 0; i <= n; i++)
            if (i == 0 || last > 0) yield return Mathf.RoundToInt(i * last / (float)n);
    }

    /// <summary>An outside corner: open on two sides that meet.</summary>
    static bool IsCorner(ISet<Vector2Int> deck, Vector2Int c) { var p = Push(deck, c); return p.x != 0 && p.y != 0; }

    static Vector2Int Push(ISet<Vector2Int> deck, Vector2Int c)
    {
        var p = Vector2Int.zero;
        foreach (var side in Sides) if (!deck.Contains(c + side)) p += side;
        return p;
    }
}
