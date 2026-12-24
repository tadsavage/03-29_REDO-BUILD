using System.Collections.Generic;
using UnityEngine;

/// <summary>A wall piece with glass or a door in it: from <see cref="a"/> to <see cref="b"/> at floor level, open inside <see cref="hole"/>
/// (x = metres from a, y = metres above the floor).</summary>
public struct WallOpening
{
    public Vector3 a, b;
    public Rect hole;
    public bool glass;
}

/// <summary>
/// The shape that blocks the sun (2026-12-24): a flat copy of the roof with the skylights left out, and an upright copy of the walls round it with
/// the windows and doors left out. Only ever drawn into the shadow map, so it works with the roof hidden and the walls lowered. Pure, tested.
/// </summary>
public static class ShadeMesh
{
    /// <summary>So far below the deck that the roof does not shade itself.</summary>
    public const float BelowDeck = 0.22f;

    public static void Build(bool[,] roof, bool[,] walls, HashSet<Vector2Int> holes, HashSet<Vector2Int> openCells, List<WallOpening> openings,
                             float cell, float deckY, float wallTopY, float floorY, List<Vector3> verts, List<int> tris)
    {
        verts.Clear(); tris.Clear();
        int w = roof.GetLength(0), h = roof.GetLength(1);
        bool Roof(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && roof[x, y];
        bool Wall(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && walls[x, y];

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int n = verts.Count; verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            tris.Add(n); tris.Add(n + 1); tris.Add(n + 2); tris.Add(n); tris.Add(n + 2); tris.Add(n + 3);
        }
        float y0 = deckY - BelowDeck;
        void Flat(float x0, float z0, float x1, float z1) => Quad(new(x0, y0, z0), new(x0, y0, z1), new(x1, y0, z1), new(x1, y0, z0));
        void Upright(Vector3 a, Vector3 b, float low, float high)
        {
            if (high - low < 0.01f || (b - a).sqrMagnitude < 1e-4f) return;
            Quad(a + Vector3.up * low, a + Vector3.up * high, b + Vector3.up * high, b + Vector3.up * low);
        }

        for (int y = 0; y < h; y++)
        {
            // Roof: one long strip per run of squares.
            for (int x = 0; x < w; x++)
            {
                if (!roof[x, y] || holes.Contains(new Vector2Int(x, y))) continue;
                int from = x;
                while (x + 1 < w && roof[x + 1, y] && !holes.Contains(new Vector2Int(x + 1, y))) x++;
                Flat(from * cell, y * cell, (x + 1) * cell, (y + 1) * cell);
            }
            for (int x = 0; x < w; x++)
            {
                if (!walls[x, y]) continue;
                bool near = false;
                for (int dx = -1; dx <= 1 && !near; dx++) for (int dy = -1; dy <= 1; dy++) if (Roof(x + dx, y + dy)) { near = true; break; }
                if (!near) continue;
                float cx = (x + 0.5f) * cell, cz = (y + 0.5f) * cell, half = cell * 0.5f;

                // The roof reaches the middle of the wall, never past it.
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        if (Roof(x + sx, y) || Roof(x, y + sz) || Roof(x + sx, y + sz))
                            Flat(Mathf.Min(cx, cx + sx * half), Mathf.Min(cz, cz + sz * half), Mathf.Max(cx, cx + sx * half), Mathf.Max(cz, cz + sz * half));

                if (openCells.Contains(new Vector2Int(x, y))) continue;
                var mid = new Vector3(cx, 0f, cz);
                if (Wall(x + 1, y)) Upright(mid, mid + Vector3.right * half, floorY, wallTopY);
                if (Wall(x - 1, y)) Upright(mid + Vector3.left * half, mid, floorY, wallTopY);
                if (Wall(x, y + 1)) Upright(mid, mid + Vector3.forward * half, floorY, wallTopY);
                if (Wall(x, y - 1)) Upright(mid + Vector3.back * half, mid, floorY, wallTopY);
            }
        }

        foreach (var o in openings)
        {
            var along = (o.b - o.a).normalized; float length = (o.b - o.a).magnitude;
            float x0 = Mathf.Clamp(o.hole.xMin, 0f, length), x1 = Mathf.Clamp(o.hole.xMax, 0f, length);
            Upright(o.a, o.a + along * x0, floorY, wallTopY);
            Upright(o.a + along * x1, o.b, floorY, wallTopY);
            Upright(o.a + along * x0, o.a + along * x1, floorY, floorY + o.hole.yMin);
            Upright(o.a + along * x0, o.a + along * x1, floorY + o.hole.yMax, wallTopY);
        }
    }
}
