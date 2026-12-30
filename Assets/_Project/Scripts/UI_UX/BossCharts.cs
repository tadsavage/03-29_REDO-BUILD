using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>The drawings of the Boss File: dial, trend line, needle, pie and hazard tape. All plain vector shapes, no pictures.</summary>
public static class BossCharts
{
    /// <summary>A dial that fills clockwise from the top.</summary>
    public sealed class Ring : VisualElement
    {
        private float _value;
        public float Value { set { _value = Mathf.Clamp01(value); MarkDirtyRepaint(); } }
        public Ring(Color color)
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; var c = new Vector2(layout.width / 2f, layout.height / 2f); float r = Mathf.Min(c.x, c.y) - 9f;
                p.lineCap = LineCap.Round;
                p.lineWidth = 13f; p.strokeColor = new Color(1f, 1f, 1f, 0.07f);
                p.BeginPath(); p.Arc(c, r, 0f, 360f); p.Stroke();
                if (_value < 0.004f) return;
                var glow = color; glow.a = 0.16f;
                p.lineWidth = 19f; p.strokeColor = glow; p.BeginPath(); p.Arc(c, r, -90f, -90f + 359.9f * _value); p.Stroke();
                p.lineWidth = 12f; p.strokeColor = color; p.BeginPath(); p.Arc(c, r, -90f, -90f + 359.9f * _value); p.Stroke();
            };
        }
    }

    /// <summary>A line with a soft fill, drawn in from the left. The big one has a grid and tells the value of the day under the mouse.</summary>
    public sealed class Trend : VisualElement
    {
        private readonly List<BossPoint> _points;
        private readonly bool _small;
        private readonly float _low, _high;
        private readonly Label _bubble;
        private float _shown = 1f;
        private int _hot = -1;
        public Func<float, string> Say = v => v.ToString("N0");
        public float Shown { set { _shown = value; MarkDirtyRepaint(); } }

        public Trend(List<BossPoint> points, Color color, float max, bool small)
        {
            _points = points; _small = small;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var p in points) { lo = Mathf.Min(lo, p.value); hi = Mathf.Max(hi, p.value); }
            float pad = Mathf.Max((hi - lo) * 0.18f, 2f);
            _low = Mathf.Max(0f, lo - pad); _high = hi + pad;
            if (max > 0f) _high = Mathf.Min(_high, max);
            if (_high - _low < 1f) _high = _low + 1f;
            pickingMode = small ? PickingMode.Ignore : PickingMode.Position;
            generateVisualContent += ctx => Draw(ctx, color);
            if (small) return;
            _bubble = IdBadge.Text("", 13, Color.white, true);
            _bubble.style.position = Position.Absolute; _bubble.style.backgroundColor = new Color(0.05f, 0.08f, 0.12f, 0.96f);
            _bubble.style.paddingLeft = _bubble.style.paddingRight = 9f; _bubble.style.paddingTop = _bubble.style.paddingBottom = 4f;
            _bubble.style.display = DisplayStyle.None;
            IdBadge.Round(_bubble, 6f);
            Add(_bubble);
            RegisterCallback<GeometryChangedEvent>(_ => Labels());
            RegisterCallback<PointerMoveEvent>(e => Point(e.localPosition));
            RegisterCallback<PointerLeaveEvent>(_ => { _hot = -1; _bubble.style.display = DisplayStyle.None; MarkDirtyRepaint(); });
        }

        private Rect Plot => _small ? new Rect(2f, 3f, layout.width - 4f, layout.height - 6f) : new Rect(48f, 8f, layout.width - 72f, layout.height - 30f);
        private Vector2 At(int i)
        {
            var r = Plot;
            return new Vector2(r.x + r.width * (_points.Count < 2 ? 0.5f : i / (float)(_points.Count - 1)), r.yMax - r.height * Mathf.InverseLerp(_low, _high, _points[i].value));
        }

        private void Point(Vector2 mouse)
        {
            int best = 0; float near = float.MaxValue;
            for (int i = 0; i < _points.Count; i++) { float d = Mathf.Abs(At(i).x - mouse.x); if (d < near) { near = d; best = i; } }
            if (best == _hot) return;
            _hot = best;
            var at = At(best);
            _bubble.text = $"{GameWeek.Label(_points[best].day)}: {Say(_points[best].value)}";
            _bubble.style.display = DisplayStyle.Flex;
            float w = _bubble.MeasureTextSize(_bubble.text, 0, MeasureMode.Undefined, 0, MeasureMode.Undefined).x + 18f;
            _bubble.style.left = Mathf.Clamp(at.x - w / 2f, 0f, layout.width - w);
            _bubble.style.top = at.y > 42f ? at.y - 38f : at.y + 14f;
            MarkDirtyRepaint();
        }

        private readonly List<Label> _labels = new List<Label>();
        private void Labels()
        {
            foreach (var l in _labels) l.RemoveFromHierarchy();
            _labels.Clear();
            var r = Plot;
            void Put(string text, float x, float y, float w, TextAnchor a)
            {
                var l = IdBadge.Text(text, 12, BossFileView.Dim, false);
                l.style.position = Position.Absolute; l.style.left = x; l.style.top = y; l.style.width = w; l.style.unityTextAlign = a;
                Insert(0, l); _labels.Add(l);
            }
            for (int i = 0; i <= 2; i++) Put(Mathf.Lerp(_high, _low, i / 2f).ToString("N0"), 0f, r.y + r.height * i / 2f - 8f, 40f, TextAnchor.MiddleRight);
            int step = Mathf.Max(1, Mathf.CeilToInt(_points.Count / 8f));
            for (int i = 0; i < _points.Count; i += step) Put("Day " + _points[i].day, At(i).x - 30f, r.yMax + 5f, 60f, TextAnchor.MiddleCenter);
        }

        private void Draw(MeshGenerationContext ctx, Color color)
        {
            var r = Plot; var p = ctx.painter2D;
            if (r.width < 4f || r.height < 4f || _points.Count == 0) return;
            if (!_small)
            {
                p.lineWidth = 1f; p.strokeColor = new Color(1f, 1f, 1f, 0.08f);
                for (int i = 0; i <= 2; i++) { float y = r.y + r.height * i / 2f; p.BeginPath(); p.MoveTo(new Vector2(r.x, y)); p.LineTo(new Vector2(r.xMax, y)); p.Stroke(); }
            }
            if (_points.Count < 2) { Dot(p, At(0), _small ? 3f : 5f, color); return; }
            float end = r.x + r.width * _shown;
            var line = new List<Vector2> { At(0) };
            for (int i = 1; i < _points.Count; i++)
            {
                Vector2 a = At(i - 1), b = At(i);
                if (b.x <= end) { line.Add(b); continue; }
                if (end > a.x) line.Add(Vector2.Lerp(a, b, (end - a.x) / (b.x - a.x)));
                break;
            }
            if (line.Count < 2) return;
            // fill: strongest at the line, gone at the bottom
            var mesh = ctx.Allocate(line.Count * 2, (line.Count - 1) * 6);
            foreach (var v in line)
            {
                var c = color; c.a = _small ? 0.22f : 0.34f;
                mesh.SetNextVertex(new Vertex { position = new Vector3(v.x, v.y, Vertex.nearZ), tint = c });
                c.a = 0f;
                mesh.SetNextVertex(new Vertex { position = new Vector3(v.x, r.yMax, Vertex.nearZ), tint = c });
            }
            for (int i = 0; i < line.Count - 1; i++)
                foreach (int k in new[] { 0, 2, 1, 2, 3, 1 }) mesh.SetNextIndex((ushort)(i * 2 + k));
            p.lineWidth = _small ? 2f : 3f; p.strokeColor = color; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(line[0]); for (int i = 1; i < line.Count; i++) p.LineTo(line[i]); p.Stroke();
            if (_small) { Dot(p, line[line.Count - 1], 3f, color); return; }
            if (_points.Count <= 31) for (int i = 0; i < _points.Count; i++) if (At(i).x <= end + 0.5f) Dot(p, At(i), i == _hot ? 6.5f : 3.5f, i == _hot ? Color.white : color);
            if (_hot >= 0)
            {
                p.lineWidth = 1f; p.strokeColor = new Color(1f, 1f, 1f, 0.3f);
                p.BeginPath(); p.MoveTo(new Vector2(At(_hot).x, r.y)); p.LineTo(new Vector2(At(_hot).x, r.yMax)); p.Stroke();
            }
        }
    }

    /// <summary>Half a dial, green to red, with a needle.</summary>
    public sealed class Needle : VisualElement
    {
        private float _value, _twitch;
        public float Value { set { _value = value; MarkDirtyRepaint(); } }
        public Needle()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; float r = Mathf.Min(layout.width / 2f - 10f, layout.height - 22f); var c = new Vector2(layout.width / 2f, layout.height - 12f);
                p.lineWidth = 20f;
                for (int i = 0; i < 6; i++)
                {
                    float k = i / 5f;
                    p.strokeColor = k < 0.5f ? Color.Lerp(BossFileView.Green, BossFileView.Gold, k * 2f) : Color.Lerp(BossFileView.Gold, BossFileView.Red, k * 2f - 1f);
                    p.BeginPath(); p.Arc(c, r, 180f + i * 30f + 1.5f, 180f + (i + 1) * 30f - 1.5f); p.Stroke();
                }
                float a = (180f + 180f * Mathf.Clamp(_value + _twitch, -0.02f, 1.02f)) * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var side = new Vector2(-d.y, d.x);
                p.fillColor = BossFileView.Ink;
                p.BeginPath(); p.MoveTo(c + d * (r - 4f)); p.LineTo(c + side * 6f); p.LineTo(c - side * 6f); p.ClosePath(); p.Fill();
                Dot(p, c, 11f, BossFileView.Ink); Dot(p, c, 5f, BossFileView.Panel);
            };
        }

        public void Twitch()
        {
            float began = Time.unscaledTime; bool done = false;
            schedule.Execute(() => { float t = Time.unscaledTime - began; done = t > 0.9f; _twitch = done ? 0f : 0.09f * Mathf.Exp(-4f * t) * Mathf.Sin(26f * t); MarkDirtyRepaint(); }).Every(16).Until(() => done);
        }
    }

    public sealed class Pie : VisualElement
    {
        public readonly List<(string name, int share, Color color)> Slices;
        private float _shown = 1f;
        private string _up;
        public float Shown { set { _shown = value; MarkDirtyRepaint(); } }
        public void Lift(string name) { _up = name; MarkDirtyRepaint(); }
        public Pie(List<(string name, int share, Color color)> slices)
        {
            Slices = slices;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; var c = new Vector2(layout.width / 2f, layout.height / 2f); float r = Mathf.Min(c.x, c.y) - 7f, at = -90f;
                foreach (var (name, share, color) in Slices)
                {
                    float to = at + 360f * share / 100f * _shown;
                    if (to - at > 0.5f)
                    {
                        float mid = (at + to) / 2f * Mathf.Deg2Rad;
                        var o = c + (name == _up ? new Vector2(Mathf.Cos(mid), Mathf.Sin(mid)) * 6f : Vector2.zero);
                        p.fillColor = name == _up ? Color.Lerp(color, Color.white, 0.25f) : color;
                        p.BeginPath(); p.MoveTo(o); p.Arc(o, r, at, to); p.ClosePath(); p.Fill();
                        p.lineWidth = 2f; p.strokeColor = BossFileView.Panel; p.Stroke();
                    }
                    at = to;
                }
            };
        }
    }

    /// <summary>Yellow and black tape along the top of the safety sign.</summary>
    public sealed class Hazard : VisualElement
    {
        public Hazard()
        {
            pickingMode = PickingMode.Ignore;
            style.overflow = Overflow.Hidden;
            style.borderTopLeftRadius = style.borderTopRightRadius = 12f;
            style.backgroundColor = (Color)new Color32(250, 200, 30, 255);
            generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; float h = layout.height, w = layout.width;
                p.fillColor = BossFileView.Dark;
                for (float x = 14f; x < w - h - 14f; x += 40f) { p.BeginPath(); p.MoveTo(new Vector2(x + h, 0f)); p.LineTo(new Vector2(x + h + 20f, 0f)); p.LineTo(new Vector2(x + 20f, h)); p.LineTo(new Vector2(x, h)); p.ClosePath(); p.Fill(); }
            };
        }
    }

    private static void Dot(Painter2D p, Vector2 c, float r, Color color) { p.fillColor = color; p.BeginPath(); p.Arc(c, r, 0f, 360f); p.Fill(); }
}
