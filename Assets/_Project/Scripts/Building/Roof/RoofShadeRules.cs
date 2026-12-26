using System.Collections.Generic;
using UnityEngine;

namespace GameCore.Building.Roof
{
    /// <summary>The sums of the roof's shade: a square of roof with the skylight openings taken out of it. Rects are x / z.</summary>
    public static class RoofShadeRules
    {
        /// <summary>Adds to <paramref name="into"/> what is left of <paramref name="cell"/> after every hole is cut out.</summary>
        public static void Cut(Rect cell, IReadOnlyList<Rect> holes, List<Rect> into, int from = 0)
        {
            for (int i = from; i < holes.Count; i++)
            {
                var h = holes[i];
                if (!cell.Overlaps(h)) continue;
                float x0 = Mathf.Max(cell.xMin, h.xMin), x1 = Mathf.Min(cell.xMax, h.xMax);
                float y0 = Mathf.Max(cell.yMin, h.yMin), y1 = Mathf.Min(cell.yMax, h.yMax);
                if (x0 > cell.xMin) Cut(Rect.MinMaxRect(cell.xMin, cell.yMin, x0, cell.yMax), holes, into, i + 1);
                if (x1 < cell.xMax) Cut(Rect.MinMaxRect(x1, cell.yMin, cell.xMax, cell.yMax), holes, into, i + 1);
                if (y0 > cell.yMin) Cut(Rect.MinMaxRect(x0, cell.yMin, x1, y0), holes, into, i + 1);
                if (y1 < cell.yMax) Cut(Rect.MinMaxRect(x0, y1, x1, cell.yMax), holes, into, i + 1);
                return;
            }
            into.Add(cell);
        }
    }
}
