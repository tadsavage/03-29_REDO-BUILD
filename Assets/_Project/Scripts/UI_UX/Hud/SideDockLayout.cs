using System.Collections.Generic;
using UnityEngine;

namespace GameCore.Hud
{
    /// <summary>
    /// Where the open widgets of the left side dock go (2026-12-22). Pure maths, no UI, tested by SideDockLayoutTests.
    /// Widgets keep their order top to bottom. One without a wish packs under the one above it; one the player parked at a height
    /// keeps that height unless a neighbour needs the room. Too tall together = each gives up part of what it has over its minimum.
    /// </summary>
    public static class SideDockLayout
    {
        public sealed class Item
        {
            public float Desired = -1f;   // -1 = pack under the one above
            public float Pref, Min;
            public float Y, H;            // the answer
        }

        /// <summary>True when every item fits at its minimum height.</summary>
        public static bool Fits(float available, float gap, IReadOnlyList<Item> items)
        {
            float sum = Mathf.Max(0, items.Count - 1) * gap;
            foreach (var i in items) sum += Mathf.Min(i.Min, i.Pref);
            return sum <= available + 0.5f;
        }

        public static void Solve(float available, float gap, IReadOnlyList<Item> items)
        {
            int n = items.Count;
            if (n == 0) return;
            float room = Mathf.Max(0f, available - (n - 1) * gap), pref = 0f, spare = 0f;
            foreach (var i in items) { pref += i.Pref; spare += Mathf.Max(0f, i.Pref - i.Min); }
            float cut = Mathf.Max(0f, pref - room);
            float share = spare > 0f ? Mathf.Min(1f, cut / spare) : 0f;
            foreach (var i in items) i.H = i.Pref - Mathf.Max(0f, i.Pref - i.Min) * share;

            float y = 0f;
            foreach (var i in items) { i.Y = Mathf.Max(y, i.Desired); y = i.Y + i.H + gap; }
            float bottom = available;
            for (int k = n - 1; k >= 0; k--)
            {
                var i = items[k];
                i.Y = Mathf.Max(0f, Mathf.Min(i.Y, bottom - i.H));
                bottom = i.Y - gap;
            }
        }

        /// <summary>The place in the order for something whose middle is at <paramref name="centre"/>.</summary>
        public static int IndexFor(float centre, IReadOnlyList<Item> others)
        {
            int k = 0;
            while (k < others.Count && others[k].Y + others[k].H * 0.5f < centre) k++;
            return k;
        }
    }
}
