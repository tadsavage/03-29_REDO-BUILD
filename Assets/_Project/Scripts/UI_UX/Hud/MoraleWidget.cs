using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>How the crew feels: the overall morale score on a gauge, where it is heading, energy and safety, how many people are in each
    /// mood, and who is lowest (a click finds them). Same mood limits as the Roster: 75 happy, 45 okay, 25 grumpy.</summary>
    public sealed class MoraleWidget : HudWidget
    {
        static readonly string[] Moods = { "Happy", "Okay", "Grumpy", "Miserable" };
        static readonly Color[] MoodColors = { new Color(0.27f, 0.70f, 0.38f), new Color(0.25f, 0.55f, 0.82f), new Color(0.90f, 0.58f, 0.16f), new Color(0.82f, 0.24f, 0.22f) };
        static int MoodOf(float m) => m >= 75f ? 0 : m >= 45f ? 1 : m >= 25f ? 2 : 3;

        // One average every half game hour, the last 24 hours. Starts empty after a load.
        static readonly List<(long at, float v)> s_history = new List<(long, float)>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => s_history.Clear();

        /// <summary>What the face on the tab shows: the overall score, or -1 with no crew.</summary>
        static float s_face = -1f;

        int _count; float _morale, _energy, _risk; readonly int[] _moods = new int[4];
        EmployeeIdentity _lowest;
        Gauge _gauge; Label _score, _mood, _trend, _low, _energyText, _riskText; VisualElement _energyBar, _riskBar; Spark _spark;
        readonly VisualElement[] _segs = new VisualElement[4]; readonly Label[] _segText = new Label[4];

        protected override float TrayWidth => 236f;

        public MoraleWidget(Func<VisualElement> floatRoot) : base("HudCard_Morale", new HudSideInfo
        {
            Title = "Morale", Icon = () => new HudIcon(HudIcon.Kind.Face, () => s_face), Order = 3, Tip = "how the crew feels", MinHeight = 182f, PrefHeight = () => 192f,
            OpenFull = () => UIKeyBindingManager.Instance?.ToggleUI(3), OpenFullTip = "Open the crew roster",
        }, floatRoot, new Vector2(480f, 550f)) { }

        protected override void Collect()
        {
            var crew = Crew();
            _count = crew.Count; Array.Clear(_moods, 0, 4); _lowest = null;
            s_face = _count == 0 ? -1f : crew.Average(e => e.Record.morale);
            if (_count == 0) { _morale = _energy = _risk = 0f; return; }
            _morale = crew.Average(e => e.Record.morale); _energy = 100f - crew.Average(e => e.Record.fatigue); _risk = crew.Max(e => e.Record.accidentRisk);
            foreach (var e in crew) { _moods[MoodOf(e.Record.morale)]++; if (_lowest == null || e.Record.morale < _lowest.Record.morale) _lowest = e; }
            long now = GameWeek.NowMinute;
            if (s_history.Count > 0 && s_history[s_history.Count - 1].at > now) s_history.Clear();   // an older save was loaded
            if (s_history.Count == 0 || now - s_history[s_history.Count - 1].at >= 30) { s_history.Add((now, _morale)); if (s_history.Count > 48) s_history.RemoveAt(0); }
        }

        protected override HudTabStatus Status() => new HudTabStatus
        {
            Pill = _count == 0 ? "" : Mathf.RoundToInt(_morale).ToString(), Tint = MoodColors[MoodOf(_morale)], Alert = _count > 0 && _morale < 25f,
            Line = _count == 0 ? "" : _moods[3] > 0 ? $"{_moods[3]} miserable" : _moods[2] > 0 ? $"{_moods[2]} grumpy" : "nobody unhappy",
        };

        protected override void Build(HudPlace place)
        {
            bool tray = place == HudPlace.Tray;
            _low = null; _spark = null; _trend = null;
            var top = Box("hw-row", Body); top.style.flexGrow = 1; top.style.flexShrink = 1;

            var dial = Box(null, top); dial.style.width = tray ? 104 : 148; dial.style.height = tray ? 84 : 98; dial.style.flexShrink = 0; dial.style.alignItems = Align.Center;
            _gauge = new Gauge { pickingMode = PickingMode.Ignore };
            _gauge.style.position = Position.Absolute; _gauge.style.left = _gauge.style.right = _gauge.style.top = _gauge.style.bottom = 0;
            dial.Add(_gauge);
            _score = Text(dial, tray ? 28f : 36f, Ink, true); _score.style.marginTop = tray ? 24 : 27;
            _mood = Text(dial, tray ? 12f : 14f, Ink, true); _mood.style.marginTop = -4;

            var side = Box(null, top); side.style.flexGrow = 1; side.style.flexShrink = 1; side.style.marginLeft = 10;
            (_energyBar, _energyText) = Meter(side, "Energy"); (_riskBar, _riskText) = Meter(side, "Highest risk");
            if (tray) return;

            var tr = Box("hw-row", side); tr.style.marginTop = 5; tr.style.height = 26;
            _spark = new Spark { pickingMode = PickingMode.Ignore }; _spark.style.flexGrow = 1; _spark.style.height = 24; tr.Add(_spark);
            _trend = Text(tr, 13f, Dim, true); _trend.style.marginLeft = 8;

            var bar = Box("hw-row", Body); bar.style.height = 20; bar.style.flexShrink = 0; bar.style.overflow = Overflow.Hidden; bar.style.marginTop = 4;
            bar.style.borderTopLeftRadius = bar.style.borderTopRightRadius = bar.style.borderBottomLeftRadius = bar.style.borderBottomRightRadius = 7;
            bar.style.backgroundColor = new Color(1f, 1f, 1f, 0.08f);
            for (int i = 0; i < 4; i++)
            {
                _segs[i] = Box("mw-seg", bar); _segs[i].style.backgroundColor = MoodColors[i]; _segs[i].style.flexBasis = 0;
                _segText[i] = Text(_segs[i], 12f, Color.white, true);
            }
            var low = new VisualElement { pickingMode = PickingMode.Position }; low.AddToClassList("hw-click"); low.AddToClassList("hw-row");
            low.style.height = 22; low.style.flexShrink = 0; low.style.marginTop = 2; low.style.paddingLeft = 4;
            _low = Text(low, 13f, Dim); _low.style.overflow = Overflow.Hidden;
            low.RegisterCallback<ClickEvent>(_ => { if (_lowest != null && !ShiftDutyService.IsHome(_lowest)) { HudFx.Sound("UIClick"); FlyTo(_lowest.transform.position, 12f); } });
            Body.Add(low);
        }

        static (VisualElement, Label) Meter(VisualElement parent, string name)
        {
            var row = Box("hw-row", parent); row.style.justifyContent = Justify.SpaceBetween; row.style.marginTop = 3;
            Text(row, 13f, Dim, false, name); var v = Text(row, 13f, Ink, true);
            var fill = Bar(parent, 8f); fill.parent.style.marginTop = 2;
            return (fill, v);
        }

        static Color Grade(float v) => v >= 60f ? Green : v >= 35f ? Amber : Red;

        protected override void Refresh()
        {
            int m = MoodOf(_morale);
            _gauge.Aim(_count == 0 ? 0f : _morale, MoodColors[m]);
            SetText(_score, _count == 0 ? "-" : Mathf.RoundToInt(_morale).ToString());
            SetText(_mood, _count == 0 ? "No crew" : Moods[m]); _mood.style.color = _count == 0 ? Dim : Color.Lerp(MoodColors[m], Color.white, 0.45f);
            SetBar(_energyBar, _energy / 100f, Grade(_energy)); SetText(_energyText, _count == 0 ? "-" : Mathf.RoundToInt(_energy).ToString());
            SetBar(_riskBar, _risk / 100f, AccidentService.RiskColor(_risk)); SetText(_riskText, _count == 0 ? "-" : Mathf.RoundToInt(_risk).ToString());
            if (_low == null) return;

            _spark.Set(s_history.Select(h => h.v).ToList(), _morale);
            float d = s_history.Count > 0 ? _morale - s_history[0].v : 0f;
            SetText(_trend, _count == 0 ? "" : Mathf.Abs(d) < 0.5f ? "Steady" : d > 0 ? $"Up {d:0}" : $"Down {-d:0}");
            _trend.style.color = Mathf.Abs(d) < 0.5f ? Dim : d > 0 ? Green : new Color(1f, 0.55f, 0.5f);
            for (int i = 0; i < 4; i++)
            {
                _segs[i].style.flexGrow = _moods[i]; _segs[i].style.display = _moods[i] == 0 ? DisplayStyle.None : DisplayStyle.Flex;
                SetText(_segText[i], _count > 0 && _moods[i] / (float)_count > 0.24f ? $"{_moods[i]} {Moods[i].ToLowerInvariant()}" : _moods[i].ToString());
            }
            SetText(_low, _lowest == null ? "Hire people to see how they feel." : $"Lowest: {_lowest.Record.employeeName}, {_lowest.Record.morale:0}" + (ShiftDutyService.IsHome(_lowest) ? " (at home)" : ""));
        }

        /// <summary>A 240 degree dial: dim track, coloured arc that glides to the value.</summary>
        sealed class Gauge : VisualElement
        {
            float _shown, _target; Color _c = Color.gray, _to = Color.gray; IVisualElementScheduledItem _run;
            public Gauge() { generateVisualContent += Draw; }
            public void Aim(float value, Color c)
            {
                if (Mathf.Abs(value - _target) < 0.05f && c == _to) return;
                _target = value; _to = c;
                if (_run == null) _run = schedule.Execute(Step).Every(16); else _run.Resume();
            }
            void Step()
            {
                _shown = Mathf.Lerp(_shown, _target, 0.12f); _c = Color.Lerp(_c, _to, 0.15f);
                if (Mathf.Abs(_shown - _target) < 0.1f) { _shown = _target; _c = _to; _run.Pause(); }
                MarkDirtyRepaint();
            }
            void Draw(MeshGenerationContext ctx)
            {
                var r = contentRect; if (r.width < 20f) return;
                var p = ctx.painter2D; float w = r.width * 0.085f, rad = Mathf.Min(r.width * 0.5f, r.height * 0.64f) - w * 0.5f - 1f;
                var c = new Vector2(r.center.x, r.yMin + rad + w * 0.5f + 1f);
                p.lineWidth = w; p.lineCap = LineCap.Round;
                p.strokeColor = new Color(1f, 1f, 1f, 0.13f); p.BeginPath(); p.Arc(c, rad, 150f, 390f); p.Stroke();
                if (_shown < 0.5f) return;
                p.strokeColor = _c; p.BeginPath(); p.Arc(c, rad, 150f, 150f + 240f * _shown / 100f); p.Stroke();
            }
        }

        /// <summary>The last day as a small line.</summary>
        sealed class Spark : VisualElement
        {
            List<float> _v = new List<float>(); string _sig;
            public Spark() { generateVisualContent += Draw; }
            public void Set(List<float> history, float now)
            {
                history.Add(now); string sig = history.Count + "|" + now.ToString("0.0");
                if (sig == _sig) return; _sig = sig; _v = history; MarkDirtyRepaint();
            }
            void Draw(MeshGenerationContext ctx)
            {
                var r = contentRect; if (_v.Count < 2 || r.width < 10f) return;
                float mid = _v.Average(), span = Mathf.Max(6f, (_v.Max() - _v.Min()) * 1.2f);
                Vector2 At(int i) => new Vector2(3f + (r.width - 6f) * i / (_v.Count - 1), r.height * 0.5f - Mathf.Clamp((_v[i] - mid) / span, -0.5f, 0.5f) * (r.height - 6f));
                var p = ctx.painter2D; p.lineWidth = 2f; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round; p.strokeColor = new Color(0.45f, 0.75f, 1f);
                p.BeginPath(); p.MoveTo(At(0)); for (int i = 1; i < _v.Count; i++) p.LineTo(At(i)); p.Stroke();
                var end = At(_v.Count - 1); p.fillColor = Color.white; p.BeginPath(); p.Arc(end, 3f, 0f, 360f); p.Fill();
            }
        }
    }
}
