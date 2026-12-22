using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>Small line icons drawn as vectors: sharp at every size and no font needed.</summary>
    public sealed class HudGlyph : VisualElement
    {
        public enum Kind { Left, Right, DoubleLeft, DoubleRight, Expand, Plus }

        private Kind _kind;
        private Color _color;
        public Kind Shape { get => _kind; set { if (_kind == value) return; _kind = value; MarkDirtyRepaint(); } }

        public HudGlyph(Kind kind, float size, Color color)
        {
            _kind = kind; _color = color;
            pickingMode = PickingMode.Ignore;
            style.width = size; style.height = size; style.flexShrink = 0;
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; var r = contentRect;
            if (r.width < 2f) return;
            p.strokeColor = _color; p.lineWidth = Mathf.Max(2f, r.width * 0.14f); p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            Vector2 At(float x, float y) => new Vector2(r.xMin + x * r.width, r.yMin + y * r.height);
            void Line(params Vector2[] pts)
            {
                p.BeginPath(); p.MoveTo(pts[0]);
                for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
                p.Stroke();
            }
            void Chevron(float x, bool left)
            {
                float a = left ? x + 0.26f : x, b = left ? x : x + 0.26f;
                Line(At(a, 0.2f), At(b, 0.5f), At(a, 0.8f));
            }
            switch (_kind)
            {
                case Kind.Left: Chevron(0.36f, true); break;
                case Kind.Right: Chevron(0.38f, false); break;
                case Kind.DoubleLeft: Chevron(0.20f, true); Chevron(0.52f, true); break;
                case Kind.DoubleRight: Chevron(0.22f, false); Chevron(0.54f, false); break;
                case Kind.Expand:
                    Line(At(0.55f, 0.18f), At(0.82f, 0.18f), At(0.82f, 0.45f));
                    Line(At(0.82f, 0.18f), At(0.48f, 0.52f));
                    Line(At(0.38f, 0.26f), At(0.18f, 0.26f), At(0.18f, 0.82f), At(0.74f, 0.82f), At(0.74f, 0.62f));
                    break;
                case Kind.Plus:
                    Line(At(0.5f, 0.2f), At(0.5f, 0.8f));
                    Line(At(0.2f, 0.5f), At(0.8f, 0.5f));
                    break;
            }
        }
    }
}
