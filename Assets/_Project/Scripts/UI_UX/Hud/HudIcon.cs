using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>Cartoon icons drawn as vectors, for widgets the painted icon set has no picture for (2026-12-22). Thick dark outline and flat
    /// colours, like the painted ones. The face follows a live value: it smiles, straightens and frowns.</summary>
    public sealed class HudIcon : VisualElement
    {
        public enum Kind { Face, Bubble, RollDoor, Thermometer }

        static readonly Color Line = new Color(0.07f, 0.12f, 0.20f);
        readonly Kind _kind; readonly Func<float> _live; float _value = 70f;

        /// <param name="live">0..100 for the face (negative = nothing to show yet).</param>
        public HudIcon(Kind kind, Func<float> live = null)
        {
            _kind = kind; _live = live;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute; style.left = style.right = style.top = style.bottom = 0;
            generateVisualContent += Draw;
            if (live != null) schedule.Execute(() => { float v = _live(); if (Mathf.Abs(v - _value) < 1f) return; _value = v; MarkDirtyRepaint(); }).Every(500);
        }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect; if (r.width < 6f) return;
            var p = ctx.painter2D; float s = Mathf.Min(r.width, r.height);
            Vector2 o = r.center - Vector2.one * s * 0.5f;
            Vector2 At(float x, float y) => o + new Vector2(x, y) * s;
            p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round; p.strokeColor = Line; p.lineWidth = Mathf.Max(1.5f, s * 0.07f);

            void Disc(float x, float y, float rad, Color c, bool outline)
            { p.fillColor = c; p.BeginPath(); p.Arc(At(x, y), rad * s, 0f, 360f); p.ClosePath(); p.Fill(); if (outline) p.Stroke(); }
            void Rect(float x, float y, float w, float h, Color c, bool outline)
            {
                p.fillColor = c; p.BeginPath(); p.MoveTo(At(x, y)); p.LineTo(At(x + w, y)); p.LineTo(At(x + w, y + h)); p.LineTo(At(x, y + h)); p.ClosePath();
                p.Fill(); if (outline) p.Stroke();
            }

            switch (_kind)
            {
                case Kind.Face:
                {
                    float v = _value < 0f ? 70f : _value;
                    Color c = v >= 75f ? new Color(0.50f, 0.86f, 0.42f) : v >= 45f ? new Color(1f, 0.82f, 0.27f) : v >= 25f ? new Color(1f, 0.62f, 0.22f) : new Color(0.95f, 0.36f, 0.30f);
                    Disc(0.5f, 0.5f, 0.44f, c, true);
                    Disc(0.36f, 0.42f, 0.065f, Line, false); Disc(0.64f, 0.42f, 0.065f, Line, false);
                    float bend = Mathf.Clamp((v - 42f) / 45f, -1f, 1f) * 0.17f;   // + = smile
                    float y = 0.66f - bend * 0.35f;
                    p.BeginPath(); p.MoveTo(At(0.30f, y)); p.QuadraticCurveTo(At(0.5f, y + bend * 2f), At(0.70f, y)); p.Stroke();
                    break;
                }
                case Kind.Thermometer:
                {
                    Color c = _value < 0f || _live == null ? new Color(0.55f, 0.66f, 0.78f) : CoolingWidget.ColorOf(_value);
                    float top = _value < 0f ? 0.5f : Mathf.Lerp(0.62f, 0.2f, Mathf.InverseLerp(30f, 75f, _value));
                    p.lineWidth = s * 0.34f; p.BeginPath(); p.MoveTo(At(0.5f, 0.2f)); p.LineTo(At(0.5f, 0.7f)); p.Stroke();
                    Disc(0.5f, 0.74f, 0.24f, Line, false);
                    p.strokeColor = new Color(0.93f, 0.97f, 1f); p.lineWidth = s * 0.21f; p.BeginPath(); p.MoveTo(At(0.5f, 0.2f)); p.LineTo(At(0.5f, 0.7f)); p.Stroke();
                    Disc(0.5f, 0.74f, 0.18f, c, false);
                    p.strokeColor = c; p.lineWidth = s * 0.11f; p.BeginPath(); p.MoveTo(At(0.5f, top)); p.LineTo(At(0.5f, 0.72f)); p.Stroke();
                    break;
                }
                case Kind.Bubble:
                    p.fillColor = new Color(0.95f, 0.97f, 1f); p.BeginPath();
                    p.MoveTo(At(0.16f, 0.12f)); p.LineTo(At(0.84f, 0.12f)); p.QuadraticCurveTo(At(0.94f, 0.12f), At(0.94f, 0.22f));
                    p.LineTo(At(0.94f, 0.62f)); p.QuadraticCurveTo(At(0.94f, 0.72f), At(0.84f, 0.72f)); p.LineTo(At(0.46f, 0.72f));
                    p.LineTo(At(0.24f, 0.92f)); p.LineTo(At(0.27f, 0.72f)); p.LineTo(At(0.16f, 0.72f));
                    p.QuadraticCurveTo(At(0.06f, 0.72f), At(0.06f, 0.62f)); p.LineTo(At(0.06f, 0.22f)); p.QuadraticCurveTo(At(0.06f, 0.12f), At(0.16f, 0.12f));
                    p.ClosePath(); p.Fill(); p.Stroke();
                    p.lineWidth = s * 0.075f;
                    p.strokeColor = new Color(0.20f, 0.50f, 0.86f); p.BeginPath(); p.MoveTo(At(0.24f, 0.32f)); p.LineTo(At(0.76f, 0.32f)); p.Stroke();
                    p.strokeColor = new Color(1f, 0.70f, 0.20f); p.BeginPath(); p.MoveTo(At(0.24f, 0.52f)); p.LineTo(At(0.58f, 0.52f)); p.Stroke();
                    break;
                case Kind.RollDoor:
                    Rect(0.07f, 0.10f, 0.86f, 0.82f, new Color(1f, 0.76f, 0.16f), true);           // yellow frame
                    Rect(0.21f, 0.26f, 0.58f, 0.66f, new Color(0.10f, 0.16f, 0.26f), true);        // the dark opening
                    Rect(0.21f, 0.26f, 0.58f, 0.36f, new Color(0.80f, 0.88f, 0.96f), true);        // the door, half up
                    p.lineWidth = s * 0.045f;
                    for (int i = 1; i < 3; i++) { p.BeginPath(); p.MoveTo(At(0.23f, 0.26f + i * 0.12f)); p.LineTo(At(0.77f, 0.26f + i * 0.12f)); p.Stroke(); }
                    break;
            }
        }
    }
}
