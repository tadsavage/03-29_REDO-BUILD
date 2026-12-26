using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Walking about on the roof (2026-12-25): the NavMesh ends at the ladder. Squares only, straightened afterwards. Pure, tested.</summary>
public static class RoofPath
{
    static readonly Vector2Int[] Next = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

    /// <summary>The squares from start to goal, both included, with only the turns left in it. Null = no way.</summary>
    public static List<Vector2Int> Find(Func<Vector2Int, bool> free, Vector2Int from, Vector2Int to, int most = 20000)
    {
        if (!free(from) || !free(to)) return null;
        var back = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
        var line = new Queue<Vector2Int>(); line.Enqueue(from);
        while (line.Count > 0 && back.Count < most && !back.ContainsKey(to))
        {
            var c = line.Dequeue();
            foreach (var d in Next) { var n = c + d; if (!back.ContainsKey(n) && free(n)) { back[n] = c; line.Enqueue(n); } }
        }
        if (!back.ContainsKey(to)) return null;
        var way = new List<Vector2Int> { to };
        while (way[way.Count - 1] != from) way.Add(back[way[way.Count - 1]]);
        way.Reverse();
        return Straight(free, way);
    }

    static List<Vector2Int> Straight(Func<Vector2Int, bool> free, List<Vector2Int> way)
    {
        var result = new List<Vector2Int> { way[0] };
        for (int i = 0; i < way.Count - 1;)
        {
            int k = way.Count - 1;
            while (k > i + 1 && !Clear(free, way[i], way[k])) k--;
            result.Add(way[k]); i = k;
        }
        return result;
    }

    /// <summary>Can one walk straight from the middle of one square to the middle of the other, with room for the shoulders?</summary>
    static bool Clear(Func<Vector2Int, bool> free, Vector2Int a, Vector2Int b)
    {
        Vector2 d = b - a; float len = d.magnitude; Vector2 side = new Vector2(-d.y, d.x) / len * 0.25f;
        int steps = Mathf.CeilToInt(len * 5f);
        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = a + d * (i / (float)steps);
            if (!free(Vector2Int.RoundToInt(p + side)) || !free(Vector2Int.RoundToInt(p - side))) return false;
        }
        return true;
    }
}
