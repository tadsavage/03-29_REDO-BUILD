using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>One see-through sheet the living dock draws on. Everything is a coloured mesh (no pictures), rebuilt while something moves.
    /// Shapes are given in panel coordinates. Never takes the mouse.</summary>
    public sealed class DockFxLayer : VisualElement
    {
        readonly List<Vertex> _v = new List<Vertex>(4096);
        readonly List<ushort> _i = new List<ushort>(12288);
        Vector2 _o;

        public DockFxLayer(string name, Action<DockFxLayer> paint)
        {
            this.name = name; pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute; style.left = style.right = style.top = style.bottom = 0;
            generateVisualContent += ctx =>
            {
                _v.Clear(); _i.Clear(); _o = worldBound.position;
                paint(this);
                if (_i.Count == 0) return;
                var m = ctx.Allocate(_v.Count, _i.Count);
                foreach (var v in _v) m.SetNextVertex(v);
                foreach (var i in _i) m.SetNextIndex(i);
            };
        }

        bool Room(int n) => _v.Count + n < 60000;
        int Vert(float x, float y, Color c)
        {
            _v.Add(new Vertex { position = new Vector3(x - _o.x, y - _o.y, Vertex.nearZ), tint = c });
            return _v.Count - 1;
        }
        /// <summary>UI Toolkit drops triangles that run the wrong way round, so each one is turned the right way here.</summary>
        void Tri(int a, int b, int c)
        {
            Vector3 p = _v[a].position, q = _v[b].position, r = _v[c].position;
            bool ok = (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x) >= 0f;
            _i.Add((ushort)a); _i.Add((ushort)(ok ? b : c)); _i.Add((ushort)(ok ? c : b));
        }

        static Color Fade(Color c, float a) { c.a *= a; return c; }

        /// <summary>A soft round puff or glow: full in the middle, nothing at the rim.</summary>
        public void Soft(Vector2 p, float r, Color c, int seg = 14)
        {
            if (c.a < 0.004f || r < 0.5f || !Room(seg * 2 + 1)) return;
            int mid = Vert(p.x, p.y, c), first = _v.Count; Color half = Fade(c, 0.70f), none = Fade(c, 0f);
            for (int k = 0; k < seg; k++)
            {
                float a = k * Mathf.PI * 2f / seg, x = Mathf.Cos(a), y = Mathf.Sin(a);
                Vert(p.x + x * r * 0.55f, p.y + y * r * 0.55f, half); Vert(p.x + x * r, p.y + y * r, none);
            }
            for (int k = 0; k < seg; k++)
            {
                int a = first + k * 2, b = first + (k + 1) % seg * 2;
                Tri(mid, a, b); Tri(a, a + 1, b); Tri(b, a + 1, b + 1);
            }
        }

        /// <summary>A flat disc, squashed sideways by <paramref name="sx"/> (a turning coin).</summary>
        public void Disc(Vector2 p, float r, Color c, float sx = 1f, int seg = 16)
        {
            if (!Room(seg * 2 + 1)) return;
            int mid = Vert(p.x, p.y, c), first = mid + 1; Color none = Fade(c, 0f); const float edge = 0.8f;   // a hair of fade at the rim: no jaggies
            for (int k = 0; k < seg; k++)
            {
                float a = k * Mathf.PI * 2f / seg, x = Mathf.Cos(a), y = Mathf.Sin(a), rx = r * sx;
                Vert(p.x + x * (rx - edge * 0.5f), p.y + y * (r - edge * 0.5f), c); Vert(p.x + x * (rx + edge * 0.5f), p.y + y * (r + edge * 0.5f), none);
            }
            for (int k = 0; k < seg; k++)
            {
                int a = first + k * 2, b = first + (k + 1) % seg * 2;
                Tri(mid, a, b); Tri(a, a + 1, b); Tri(b, a + 1, b + 1);
            }
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            if (!Room(4)) return;
            int i = Vert(a.x, a.y, ca); Vert(b.x, b.y, cb); Vert(c.x, c.y, cc); Vert(d.x, d.y, cd);
            Tri(i, i + 1, i + 2); Tri(i, i + 2, i + 3);
        }
        public void Box(float x, float y, float w, float h, Color c) =>
            Quad(new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h), c, c, c, c);
        /// <summary>A bar whose colour runs from left to right.</summary>
        public void Side(float x, float y, float w, float h, Color left, Color right) =>
            Quad(new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h), left, right, right, left);

        public void Line(Vector2 a, Vector2 b, float w, Color ca, Color cb)
        {
            Vector2 d = b - a; if (d.sqrMagnitude < 0.01f) return;
            d = new Vector2(-d.y, d.x).normalized * (w * 0.5f);
            Quad(a - d, b - d, b + d, a + d, ca, cb, cb, ca);
        }

        /// <summary>Part of a ring, in degrees (0 = right, 270 = up). r0 = 0 makes a pie slice.</summary>
        public void Arc(Vector2 p, float r0, float r1, float from, float to, Color inner, Color outer, int seg = 20)
        {
            if (to <= from || !Room(seg * 2 + 2)) return;
            int first = _v.Count;
            for (int k = 0; k <= seg; k++)
            {
                float a = Mathf.Lerp(from, to, k / (float)seg) * Mathf.Deg2Rad, x = Mathf.Cos(a), y = Mathf.Sin(a);
                Vert(p.x + x * r0, p.y + y * r0, inner); Vert(p.x + x * r1, p.y + y * r1, outer);
            }
            for (int k = 0; k < seg; k++) { int a = first + k * 2; Tri(a, a + 1, a + 2); Tri(a + 2, a + 1, a + 3); }
        }

        /// <summary>Light spilling out all around a rectangle.</summary>
        public void Glow(Rect r, float spread, Color c)
        {
            if (c.a < 0.004f || spread < 1f) return;
            Color n = Fade(c, 0f); const float k = 10f;   // starts a little inside, under the rounded corners
            float x0 = r.xMin + k, x1 = r.xMax - k, y0 = r.yMin + k, y1 = r.yMax - k, s = spread + k;
            if (x1 <= x0 || y1 <= y0) return;
            Side(x1, y0, s, y1 - y0, c, n); Side(x0 - s, y0, s, y1 - y0, n, c);
            Quad(new Vector2(x0, y0 - s), new Vector2(x1, y0 - s), new Vector2(x1, y0), new Vector2(x0, y0), n, n, c, c);
            Quad(new Vector2(x0, y1), new Vector2(x1, y1), new Vector2(x1, y1 + s), new Vector2(x0, y1 + s), c, c, n, n);
            Arc(new Vector2(x1, y0), 0f, s, 270f, 360f, c, n, 6); Arc(new Vector2(x1, y1), 0f, s, 0f, 90f, c, n, 6);
            Arc(new Vector2(x0, y1), 0f, s, 90f, 180f, c, n, 6); Arc(new Vector2(x0, y0), 0f, s, 180f, 270f, c, n, 6);
        }

        /// <summary>One cartoon flame: fat at the bottom, a point on top, leaning with <paramref name="sway"/>.</summary>
        public void Tongue(float x, float y, float w, float h, float sway, Color low, Color high)
        {
            const int n = 9;
            if (h < 2f || !Room(n * 2)) return;
            int first = _v.Count;
            for (int k = 0; k < n; k++)
            {
                float t = k / (n - 1f), half = w * 0.5f * Mathf.Sqrt(1f - t) * (0.72f + 0.9f * t * (1f - t) * 1.9f), cx = x + sway * t * t;
                Color c = Color.Lerp(low, high, t);
                Vert(cx - half, y - h * t, c); Vert(cx + half, y - h * t, c);
            }
            for (int k = 0; k < n - 1; k++) { int a = first + k * 2; Tri(a, a + 1, a + 2); Tri(a + 2, a + 1, a + 3); }
        }
    }
}
