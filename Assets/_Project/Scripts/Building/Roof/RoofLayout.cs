using System.Collections.Generic;

namespace GameCore.Building.Roof
{
    /// <summary>
    /// The roof fill rule, as a pure function of the grid (no Unity calls, unit tested in RoofLayoutTests).
    ///
    /// A cell gets roof when it has foundation, is not a wall cell, and either
    ///   1. is CLOSED IN: it cannot reach the grid edge without crossing a wall (4-way flood fill), or
    ///   2. lies inside a U: a wall group whose path between two free ends turns at least 180 degrees
    ///      (two quarter turns the same way, so an L does not count). The open side is closed by a straight
    ///      line from tip to tip, and every cell whose CENTRE is on or inside that shape is roof. That is the
    ///      staircase edge Mr Savage asked for: arms of 10 and 20 cells reach about 15 in the middle row.
    /// A U whose closing line would pass over another wall, or whose shape holds a cell without foundation
    /// on the line, is skipped, so a roof never spills across other walls.
    /// </summary>
    public static class RoofLayout
    {
        private static readonly int[] DX = { 1, 0, -1, 0 };
        private static readonly int[] DY = { 0, 1, 0, -1 };

        public static bool[,] Compute(bool[,] walls, bool[,] foundation)
        {
            int w = walls.GetLength(0), h = walls.GetLength(1);
            var roof = new bool[w, h];

            FillClosedAreas(walls, foundation, roof, w, h);
            FillUShapes(walls, foundation, roof, w, h);
            return roof;
        }

        // ---------------------------------------------------------------- closed areas

        private static void FillClosedAreas(bool[,] walls, bool[,] foundation, bool[,] roof, int w, int h)
        {
            var outside = new bool[w, h];
            var queue = new Queue<(int x, int y)>();
            for (int x = 0; x < w; x++) { Seed(x, 0); Seed(x, h - 1); }
            for (int y = 0; y < h; y++) { Seed(0, y); Seed(w - 1, y); }

            while (queue.Count > 0)
            {
                var (x, y) = queue.Dequeue();
                for (int d = 0; d < 4; d++) Seed(x + DX[d], y + DY[d]);
            }

            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    if (!outside[x, y] && !walls[x, y] && foundation[x, y]) roof[x, y] = true;

            void Seed(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h || outside[x, y] || walls[x, y]) return;
                outside[x, y] = true;
                queue.Enqueue((x, y));
            }
        }

        // ---------------------------------------------------------------- U shapes

        private static void FillUShapes(bool[,] walls, bool[,] foundation, bool[,] roof, int w, int h)
        {
            var group = new int[w, h];
            for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) group[x, y] = -1;

            int groupCount = 0;
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    if (walls[x, y] && group[x, y] < 0) Label(walls, group, x, y, groupCount++, w, h);

            // Free ends per group: wall cells with exactly one wall neighbour.
            var ends = new List<(int x, int y)>[groupCount];
            for (int i = 0; i < groupCount; i++) ends[i] = new List<(int, int)>();
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    if (walls[x, y] && WallNeighbours(walls, x, y, w, h) == 1) ends[group[x, y]].Add((x, y));

            for (int g = 0; g < groupCount; g++)
            {
                var list = ends[g];
                if (list.Count < 2) continue;

                // Candidate pairs, nearest first; each free end is used once.
                var pairs = new List<(int a, int b, int dist)>();
                for (int i = 0; i < list.Count; i++)
                    for (int j = i + 1; j < list.Count; j++)
                    {
                        int dx = list[i].x - list[j].x, dy = list[i].y - list[j].y;
                        pairs.Add((i, j, dx * dx + dy * dy));
                    }
                pairs.Sort((p, q) => p.dist.CompareTo(q.dist));

                var used = new bool[list.Count];
                foreach (var (a, b, _) in pairs)
                {
                    if (used[a] || used[b]) continue;
                    var path = ShortestPath(walls, group, g, list[a], list[b], w, h);
                    if (path == null || System.Math.Abs(TurnSum(path)) < 2) continue;
                    if (ClosingLineHitsOtherWall(walls, group, g, list[a], list[b], w, h)) continue;

                    used[a] = used[b] = true;
                    FillPolygon(path, walls, foundation, roof, w, h);
                }
            }
        }

        private static void Label(bool[,] walls, int[,] group, int sx, int sy, int id, int w, int h)
        {
            var stack = new Stack<(int, int)>();
            stack.Push((sx, sy));
            group[sx, sy] = id;
            while (stack.Count > 0)
            {
                var (x, y) = stack.Pop();
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + DX[d], ny = y + DY[d];
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h || !walls[nx, ny] || group[nx, ny] >= 0) continue;
                    group[nx, ny] = id;
                    stack.Push((nx, ny));
                }
            }
        }

        private static int WallNeighbours(bool[,] walls, int x, int y, int w, int h)
        {
            int n = 0;
            for (int d = 0; d < 4; d++)
            {
                int nx = x + DX[d], ny = y + DY[d];
                if (nx >= 0 && ny >= 0 && nx < w && ny < h && walls[nx, ny]) n++;
            }
            return n;
        }

        private static List<(int x, int y)> ShortestPath(bool[,] walls, int[,] group, int g,
            (int x, int y) from, (int x, int y) to, int w, int h)
        {
            var prev = new Dictionary<(int, int), (int, int)>();
            var queue = new Queue<(int x, int y)>();
            queue.Enqueue(from);
            prev[from] = from;
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (c == to) break;
                for (int d = 0; d < 4; d++)
                {
                    var n = (x: c.x + DX[d], y: c.y + DY[d]);
                    if (n.x < 0 || n.y < 0 || n.x >= w || n.y >= h || group[n.x, n.y] != g || prev.ContainsKey(n)) continue;
                    prev[n] = c;
                    queue.Enqueue(n);
                }
            }
            if (!prev.ContainsKey(to)) return null;

            var path = new List<(int x, int y)>();
            for (var c = to; ; c = prev[c])
            {
                path.Add(c);
                if (c == from) break;
            }
            path.Reverse();
            return path;
        }

        /// <summary>Signed sum of the quarter turns along the path: left +1, right -1.</summary>
        private static int TurnSum(List<(int x, int y)> path)
        {
            int sum = 0;
            for (int i = 2; i < path.Count; i++)
            {
                int ax = path[i - 1].x - path[i - 2].x, ay = path[i - 1].y - path[i - 2].y;
                int bx = path[i].x - path[i - 1].x, by = path[i].y - path[i - 1].y;
                int cross = ax * by - ay * bx;
                if (cross > 0) sum++;
                else if (cross < 0) sum--;
            }
            return sum;
        }

        /// <summary>True when the tip-to-tip line passes over a wall cell of ANOTHER group (cells as
        /// squares of half-size 0.45 around their centres). The U's own cells are ignored: the line leaves
        /// each tip over its own arm.</summary>
        private static bool ClosingLineHitsOtherWall(bool[,] walls, int[,] group, int g,
            (int x, int y) a, (int x, int y) b, int w, int h)
        {
            int minX = System.Math.Min(a.x, b.x), maxX = System.Math.Max(a.x, b.x);
            int minY = System.Math.Min(a.y, b.y), maxY = System.Math.Max(a.y, b.y);
            for (int x = minX; x <= maxX; x++)
                for (int y = minY; y <= maxY; y++)
                {
                    if (!walls[x, y] || group[x, y] == g) continue;
                    if (SegmentHitsBox(a.x, a.y, b.x, b.y, x - 0.45, y - 0.45, x + 0.45, y + 0.45)) return true;
                }
            return false;
        }

        private static bool SegmentHitsBox(double x0, double y0, double x1, double y1,
            double bx0, double by0, double bx1, double by1)
        {
            // Liang-Barsky clip.
            double t0 = 0, t1 = 1, dx = x1 - x0, dy = y1 - y0;
            return Clip(-dx, x0 - bx0) && Clip(dx, bx1 - x0) && Clip(-dy, y0 - by0) && Clip(dy, by1 - y0);

            bool Clip(double p, double q)
            {
                if (System.Math.Abs(p) < 1e-12) return q >= 0;
                double r = q / p;
                if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; }
                else { if (r < t0) return false; if (r < t1) t1 = r; }
                return true;
            }
        }

        /// <summary>Roof every non-wall foundation cell whose centre is on or inside the polygon made by the
        /// wall path (cell centres) closed by the straight tip-to-tip line.</summary>
        private static void FillPolygon(List<(int x, int y)> path, bool[,] walls, bool[,] foundation, bool[,] roof, int w, int h)
        {
            int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
            foreach (var p in path)
            {
                if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;
            }

            for (int x = minX; x <= maxX; x++)
                for (int y = minY; y <= maxY; y++)
                {
                    if (walls[x, y] || !foundation[x, y] || roof[x, y]) continue;
                    if (InsideOrOn(path, x, y)) roof[x, y] = true;
                }
        }

        private static bool InsideOrOn(List<(int x, int y)> poly, double px, double py)
        {
            bool inside = false;
            int n = poly.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double xi = poly[i].x, yi = poly[i].y, xj = poly[j].x, yj = poly[j].y;

                // On the edge counts as inside.
                double cross = (xj - xi) * (py - yi) - (yj - yi) * (px - xi);
                if (System.Math.Abs(cross) < 1e-9 &&
                    px >= System.Math.Min(xi, xj) - 1e-9 && px <= System.Math.Max(xi, xj) + 1e-9 &&
                    py >= System.Math.Min(yi, yj) - 1e-9 && py <= System.Math.Max(yi, yj) + 1e-9)
                    return true;

                if ((yi > py) != (yj > py) && px < (xj - xi) * (py - yi) / (yj - yi) + xi)
                    inside = !inside;
            }
            return inside;
        }
    }
}
