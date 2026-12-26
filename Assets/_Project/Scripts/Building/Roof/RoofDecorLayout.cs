using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameCore.Building.Roof
{
    public static class RoofDecorLayout
    {
        public const float ClusterClearance = 7.5f;
        const float Gap = 0.06f;

        public struct Prop
        {
            public Vector2 size;
            public bool duct;
        }

        public struct Cluster
        {
            public RectInt cells;
            public int prop, count;
            public bool alongX, rotated;
            public Vector2 itemSize;
        }

        public static List<Cluster> Create(bool[,] roof, IList<RectInt> blocked, IList<Prop> props, float cellSize, int seed)
        {
            var result = new List<Cluster>();
            if (roof == null || props == null || props.Count == 0 || cellSize <= 0f) return result;
            var random = new System.Random(seed);
            int width = roof.GetLength(0), height = roof.GetLength(1);
            var candidates = new List<Vector2Int>();
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    if (roof[x, y]) candidates.Add(new Vector2Int(x, y));
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }

            foreach (var cell in candidates)
            {
                int index = random.Next(props.Count);
                var prop = props[index];
                bool alongX = random.Next(2) == 0;
                bool rotated = alongX ? prop.size.x < prop.size.y : prop.size.x >= prop.size.y;
                Vector2 size = rotated ? new Vector2(prop.size.y, prop.size.x) : prop.size;
                int count = prop.duct ? random.Next(2, 5) : (random.Next(100) < 40 ? random.Next(2, 4) : 1);
                float span = (alongX ? size.x : size.y) * count + Gap * (count - 1);
                int w = Mathf.Max(1, Mathf.CeilToInt((alongX ? span : size.x) / cellSize));
                int h = Mathf.Max(1, Mathf.CeilToInt((alongX ? size.y : span) / cellSize));
                var rect = new RectInt(cell.x - w / 2, cell.y - h / 2, w, h);
                if (!Fits(roof, rect, blocked, result, cellSize)) continue;
                result.Add(new Cluster { cells = rect, prop = index, count = count, alongX = alongX, rotated = rotated, itemSize = size });
            }
            return result;
        }

        public static bool Fits(bool[,] roof, RectInt rect, IList<RectInt> blocked, IList<Cluster> existing, float cellSize)
        {
            // Leave a clear cell at every roof edge, including holes and interior walls.
            for (int x = rect.xMin - 1; x <= rect.xMax; x++)
                for (int y = rect.yMin - 1; y <= rect.yMax; y++)
                    if (x < 0 || y < 0 || x >= roof.GetLength(0) || y >= roof.GetLength(1) || !roof[x, y]) return false;
            if (blocked != null)
                foreach (var b in blocked)
                    if (rect.Overlaps(b)) return false;
            if (existing != null)
                foreach (var other in existing)
                {
                    var b = other.cells;
                    float dx = Mathf.Max(0, Mathf.Max(rect.xMin - b.xMax, b.xMin - rect.xMax)) * cellSize;
                    float dy = Mathf.Max(0, Mathf.Max(rect.yMin - b.yMax, b.yMin - rect.yMax)) * cellSize;
                    if (dx * dx + dy * dy < ClusterClearance * ClusterClearance) return false;
                }
            return true;
        }

        public static Vector2 ItemOffset(Cluster cluster, int index, float cellSize)
        {
            float step = (cluster.alongX ? cluster.itemSize.x : cluster.itemSize.y) + Gap;
            float offset = (index - (cluster.count - 1) * 0.5f) * step;
            return new Vector2((cluster.cells.x + cluster.cells.width * 0.5f) * cellSize + (cluster.alongX ? offset : 0f),
                               (cluster.cells.y + cluster.cells.height * 0.5f) * cellSize + (cluster.alongX ? 0f : offset));
        }
    }
}
