using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>
    /// "What is that smoke?" (Mr Savage, 2026-12-25): rest the mouse on any effect of the living dock and a snide tooltip names the cause.
    /// The effects themselves still never take the mouse: this looks up ten times a second what is DRAWN under the pointer. Buttons,
    /// widgets and windows go first, so their own tooltips and clicks are untouched. Words: <see cref="DockMoodLines"/>.
    /// </summary>
    public sealed partial class DockMood
    {
        const float Rest = 0.25f, RestOnHaze = 0.7f, Grace = 0.45f, Follow = 80f;   // the haze crosses the whole game view: no popping up in passing

        int _cash, _paid; bool _overHaze;
        DockCause _seen, _tip; float _seenFrom, _seenAt, _tipAt; Vector2 _tipPos; string _quip, _lastQuip;

        void Hover()
        {
            float now = Now;
            if (!PointerOnDock(out var p)) { CloseTip(); _seen = DockCause.None; return; }
            var hit = At(p);
            if (hit != DockCause.None)
            {
                if (hit != _seen) { _seen = hit; _seenFrom = now; }
                _seenAt = now;
            }
            else if (now - _seenAt > Grace) _seen = DockCause.None;

            if (_tip != DockCause.None)
            {
                if (hit == _tip) { _tipAt = now; if ((p - _tipPos).sqrMagnitude > Follow * Follow) ShowTip(p); return; }
                if (now - _tipAt < Grace) return;      // smoke has holes in it
                CloseTip();
            }
            if (hit == DockCause.None || now - _seenFrom < (_overHaze ? RestOnHaze : Rest)) return;
            _tip = hit; _tipAt = now; _quip = NextQuip(hit);
            ShowTip(p);
        }

        void ShowTip(Vector2 p) { _tipPos = p; var c = _tip; RuntimeTooltip.ShowBeside(_front, () => Card(c, _quip), p, 360f); }
        void CloseTip() { if (_tip == DockCause.None) return; _tip = DockCause.None; RuntimeTooltip.HideFor(_front); }

        /// <summary>The pointer in panel coordinates, if nothing with a say of its own lies under it.</summary>
        bool PointerOnDock(out Vector2 p)
        {
            p = default; var mouse = Mouse.current;
            if (!_painted || _front.panel == null || mouse == null || UIModalGuard.IsBlockingWorld || TooltipSettings.Blocked) return false;
            if (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed) return false;
            var m = mouse.position.ReadValue();
            p = RuntimePanelUtils.ScreenToPanel(_front.panel, new Vector2(m.x, Screen.height - m.y));
            if (!_front.panel.visualTree.worldBound.Contains(p)) return false;
            return _front.panel.Pick(p) == _dock.Strip || !UIInputGuard.CoveredAt(_front.panel, p);
        }

        // ── what is drawn there ──────────────────────────────────────────────

        /// <summary>The cause of what is drawn at this point, topmost first.</summary>
        internal DockCause At(Vector2 p)
        {
            float now = Now; _overHaze = false;
            bool strip = _strip.Contains(p);

            if (_reels != null && _reels.worldBound.Contains(p)) return DockCause.Payday;
            foreach (var c in _coins) if (now >= c.wait && (c.p - p).sqrMagnitude < 24f * 24f) return DockCause.Payday;
            if (now < _bulbsUntil && NearRightEdge(p, 12f, 14f)) return DockCause.Payday;

            float fire = now - _firemanAt;
            if (strip && fire > 0f && fire < 8f && p.y > _floor - 66f) return DockCause.Fireman;
            if (_cozyFrom >= 0f && p.x > _strip.xMin && p.x < _strip.xMin + 60f && p.y > _floor - 112f && p.y < _floor - 48f) return DockCause.Marshmallows;
            if (_flames > 0.2f && p.y <= _floor + 4f && p.x >= _strip.xMin && p.x <= _right + 44f && p.y > _floor - (strip ? 60f : 74f) * _flames) return DockCause.Cash;

            for (int i = 0; i < _perfect; i++) if ((FireflyAt(i, now) - p).sqrMagnitude < 22f * 22f) return DockCause.Fireflies;

            // The nearest bit counts, measured against its own size: smoke and sparks fly through each other.
            DockCause best = DockCause.None; float near = 1f; bool haze = false;
            foreach (var b in _bits)
            {
                if (b.sheet == Sheet.Strip != strip) continue;
                float t = b.age / b.life; if (t > 0.88f) continue;     // nearly gone
                float r = b.look == Look.Puff || b.look == Look.Haze ? Mathf.Lerp(b.r0, b.r1, 1f - (1f - t) * (1f - t)) * 0.75f : 14f;
                float d = (b.p - p).magnitude / r;
                if (d < near) { near = d; best = b.why; haze = b.look == Look.Haze; }
            }
            if (best != DockCause.None) { _overHaze = haze; return best; }

            if (now - _rainAt < 4.2f && (p - new Vector2(_right + 76f, _strip.yMin + 28f)).sqrMagnitude < 60f * 60f) return DockCause.Weather;
            float bow = now - _bowAt;
            if (bow > 0.3f && bow < 10f)
            {
                RainbowShape(out var c, out float outer);
                float r = (p - c).magnitude;
                if (p.y < c.y && r < outer + 8f && r > outer - Bow.Length * 15f) return DockCause.Weather;
            }

            if (_heat > 0 && (strip || NearRightEdge(p, 4f, Mathf.Lerp(14f, 34f, _glow / 3f) * 0.8f))) return DockCause.Cash;
            if (_shine > 0.3f && NearRightEdge(p, 10f, 20f)) return DockCause.Happy;
            return DockCause.None;
        }

        bool NearRightEdge(Vector2 p, float inside, float outside)
        {
            if (Beside(_strip)) return true;
            foreach (var f in _frames) if (Beside(f)) return true;
            return false;
            bool Beside(Rect r) => p.y >= r.yMin && p.y <= r.yMax && p.x >= r.xMax - inside && p.x <= r.xMax + outside;
        }

        // ── the card ─────────────────────────────────────────────────────────

        int LevelOf(DockCause c) => c == DockCause.Cash ? Mathf.Max(1, _heat) : c == DockCause.Morale ? Mathf.Max(1, _smoke) : 0;

        string NextQuip(DockCause c)
        {
            var all = DockMoodLines.Quips(c, LevelOf(c)); int i = _rng.Next(all.Count);
            if (all[i] == _lastQuip) i = (i + 1) % all.Count;
            return _lastQuip = all[i];
        }

        string Fact(DockCause c)
        {
            switch (c)
            {
                case DockCause.Cash: return DockMoodLines.CashFact(_cash, LevelOf(c));
                case DockCause.CashBack: return $"Cash: {DockMoodLines.Money(_cash)}.";
                case DockCause.Morale: return DockMoodLines.MoraleFact(_morale, LevelOf(c)) + Gripe();
                case DockCause.Fireman: return $"Cash: {DockMoodLines.Money(_cash)}. {DockMoodLines.MoraleFact(_morale, 2)}{Gripe()}";
                case DockCause.Marshmallows: return $"{DockMoodLines.CashFact(_cash, 3)}\nCrew morale: {_morale:0} of 100.";
                case DockCause.Happy: return $"Crew morale: {_morale:0} of 100. The shimmer starts at {DockMoodRules.HappyFrom:0}.";
                case DockCause.Payday: return $"{DockMoodLines.Money(_paid)} of order money just landed.";
                case DockCause.Weather: return $"Crew morale climbed out of the smoke: {_morale:0} of 100.";
                case DockCause.Fireflies: return $"One firefly per order shipped today, none of them late: {_perfect}.";
                default: return "";
            }
        }

        static string Gripe()
        {
            var crew = HudWidget.Crew();
            if (crew.Count == 0 || !EmployeeFeelings.Active) return "";
            return "\n" + DockMoodLines.Gripe(EmployeeFeelings.All.OrderBy(f => crew.Average(e => EmployeeFeelings.Get(e.Record, f))).First());
        }

        static Color TitleColor(DockCause c) => c switch
        {
            DockCause.Cash => new Color(1f, 0.62f, 0.24f),
            DockCause.Fireman => new Color(1f, 0.45f, 0.36f),
            DockCause.Morale => new Color(1f, 0.80f, 0.42f),
            DockCause.Payday => new Color(1f, 0.85f, 0.30f),
            _ => new Color(0.55f, 0.92f, 0.62f),
        };

        VisualElement Card(DockCause c, string quip)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            Line(box, DockMoodLines.Title(c, LevelOf(c)), 18, true, TitleColor(c), 0f);
            Line(box, quip, 15, false, Color.white, 3f);
            Line(box, Fact(c), 14, false, new Color(0.70f, 0.82f, 0.92f), 6f);
            return box;
        }

        static void Line(VisualElement box, string text, int size, bool bold, Color c, float top)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            ReadableFont.Apply(l, bold, size); l.style.color = c; l.style.whiteSpace = WhiteSpace.Normal; l.style.marginTop = top;
            box.Add(l);
        }

        /// <summary>The Morale tab is where the smoke comes out, so its own tooltip explains it too. Null = nothing to explain.</summary>
        public VisualElement TabNote(string title) => title == "Morale" && _smoke > 0 ? Card(DockCause.Morale, NextQuip(DockCause.Morale)) : null;
    }
}
