using System;
using System.Collections.Generic;
using System.Linq;
using GameCore.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>The shift manager at a glance: who is here now and in which jobs, who starts or finishes next, and how many people are scheduled
    /// for every hour of today (an hour with nobody shows red). A click opens the Shift Manager.</summary>
    public sealed class ShiftWidget : HudWidget
    {
        static readonly EmployeeRole[] Roles =
        { EmployeeRole.OrderSelector, EmployeeRole.ReachTruckOperator, EmployeeRole.DockStockerOperator, EmployeeRole.Receiver };

        static string Short(EmployeeRole r) => r switch
        {
            EmployeeRole.OrderSelector => "Pick", EmployeeRole.ReachTruckOperator => "Reach", EmployeeRole.DockStockerOperator => "Dock",
            EmployeeRole.Receiver => "Receive", _ => "Other",
        };

        int _here, _total, _off, _unscheduled;
        readonly int[] _hours = new int[24];
        readonly Dictionary<EmployeeRole, int> _byRole = new Dictionary<EmployeeRole, int>();
        string _next1 = "", _next2 = "";
        float _nowHour;
        Label _big, _of, _line1, _line2, _warn; CoverageChart _chart;
        readonly Dictionary<EmployeeRole, Label> _chips = new Dictionary<EmployeeRole, Label>();

        protected override float TrayWidth => 260f;

        public ShiftWidget(Func<VisualElement> floatRoot) : base("HudCard_Shifts", new HudSideInfo
        {
            Title = "Shifts", IconFile = "bar_shifts", Order = 2, Tip = "who is here and who is coming", MinHeight = 178f, PrefHeight = () => 196f,
            OpenFull = () => UIKeyBindingManager.Instance?.ToggleUI(6), OpenFullTip = "Open the Shift Manager",
        }, floatRoot, new Vector2(480f, 330f)) { }

        protected override void Collect()
        {
            long now = ShiftClockNow();
            var crew = Crew();
            _total = crew.Count; _here = 0; _unscheduled = 0; _byRole.Clear();
            Array.Clear(_hours, 0, 24);
            long dayStart = now / 1440 * 1440;
            _nowHour = (now - dayStart) / 60f;
            long nextIn = long.MaxValue, nextOut = long.MaxValue; int inCount = 0, outCount = 0;
            foreach (var e in crew)
            {
                var r = e.Record;
                if (ShiftDutyService.IsOnProperty(e)) { _here++; _byRole.TryGetValue(r.role, out int n); _byRole[r.role] = n + 1; }
                bool scheduled = ShiftClock.IsScheduled(r);
                if (!scheduled) _unscheduled++;
                for (int h = 0; h < 24; h++)
                    if (!scheduled || ShiftClock.ScheduledWindowAt(r, dayStart + h * 60 + 30, out _, out _)) _hours[h]++;
                if (!scheduled) continue;
                if (ShiftClock.ScheduledWindowAt(r, now, out _, out long to)) { if (to < nextOut) { nextOut = to; outCount = 0; } if (to == nextOut) outCount++; }
                if (ShiftClock.NextWindowAfter(r, now, out long from, out _)) { if (from < nextIn) { nextIn = from; inCount = 0; } if (from == nextIn) inCount++; }
            }
            _off = _total - _here;
            string start = inCount > 0 ? $"{inCount} start{(inCount == 1 ? "s" : "")} {When(nextIn, now)}" : "";
            string finish = outCount > 0 ? $"{outCount} finish{(outCount == 1 ? "es" : "")} {When(nextOut, now)}" : "";
            bool startFirst = nextIn <= nextOut;
            _next1 = startFirst ? start : finish; _next2 = startFirst ? finish : start;
        }

        static long ShiftClockNow() => GameWeek.NowMinute;
        static string When(long minute, long now) =>
            (minute / 1440 == now / 1440 ? "" : GameWeek.Abbr((int)(minute / 1440) + 1) + " ") + GameWeek.Clock((int)(minute % 1440));

        protected override HudTabStatus Status() => new HudTabStatus
        {
            Pill = _total == 0 ? "" : _here.ToString(), Tint = _unscheduled > 0 ? Red : _here > 0 ? new Color(0.20f, 0.56f, 0.32f) : Slate, Alert = _unscheduled > 0,
            Line = _total == 0 ? "" : _unscheduled > 0 ? $"{_unscheduled} without a schedule" : $"{_off} off",
        };

        protected override void Build(HudPlace place)
        {
            _chips.Clear();
            bool tray = place == HudPlace.Tray;
            var root = new VisualElement { pickingMode = PickingMode.Position }; root.AddToClassList("hw-click");
            root.style.flexGrow = 1; root.style.flexShrink = 1;
            root.RegisterCallback<ClickEvent>(_ => UIKeyBindingManager.Instance?.ToggleUI(6));
            Body.Add(root);

            var top = Box("hw-row", root); top.style.flexShrink = 0; top.style.alignItems = Align.Center;
            _big = Text(top, tray ? 30f : 38f, Ink, true);
            var who = Box(null, top); who.style.marginLeft = 7; who.style.flexGrow = 1;
            _of = Text(who, 13f, Dim); Text(who, 14f, Ink, true, "on site");
            var next = Box(null, top); next.style.alignItems = Align.FlexEnd;
            _line1 = Text(next, tray ? 13f : 15f, Ink, true); _line2 = Text(next, 13f, Dim);

            _chart = new CoverageChart { pickingMode = PickingMode.Ignore };
            _chart.style.flexGrow = 1; _chart.style.flexShrink = 1; _chart.style.minHeight = 24; _chart.style.marginTop = tray ? 2 : 5;
            root.Add(_chart);
            if (tray) return;

            var chips = Box("hw-row", root); chips.style.flexShrink = 0; chips.style.marginTop = 6; chips.style.height = 22;
            foreach (var r in Roles)
            {
                var chip = Box("sw-chip", chips);
                var dot = Box("sw-dot", chip); dot.style.backgroundColor = RoleColors.For(r);
                Text(chip, 13f, Dim, false, Short(r)).style.marginRight = 4;
                _chips[r] = Text(chip, 13f, Ink, true);
            }
        }

        protected override void Refresh()
        {
            SetText(_big, _here.ToString());
            SetText(_of, _total == 0 ? "nobody hired" : $"of {_total} people");
            SetText(_line1, _total == 0 ? "" : _next1 == "" ? "No shifts booked" : _next1);
            SetText(_line2, _next2);
            _chart.Set(_hours, _nowHour, _total);
            foreach (var kv in _chips) { _byRole.TryGetValue(kv.Key, out int n); SetText(kv.Value, n.ToString()); kv.Value.style.color = n == 0 ? new Color(1f, 0.55f, 0.5f) : Ink; }
        }

        /// <summary>24 bars, one per hour of today, over a day / night band with the current time marked.</summary>
        sealed class CoverageChart : VisualElement
        {
            readonly int[] _v = new int[24]; float _now; int _max = 1; string _sig = "";
            readonly Label[] _ticks = new Label[4];

            public CoverageChart()
            {
                generateVisualContent += Draw;
                for (int i = 0; i < 4; i++)
                {
                    var l = Text(this, 11f, Dim, false, $"{i * 6:00}:00"); l.style.position = Position.Absolute; l.style.bottom = 0;
                    l.style.left = Length.Percent(i * 25f); _ticks[i] = l;
                }
            }

            public void Set(int[] hours, float now, int total)
            {
                string sig = string.Join(",", hours) + "|" + Mathf.FloorToInt(now * 6f);
                if (sig == _sig) return;
                _sig = sig; Array.Copy(hours, _v, 24); _now = now; _max = Mathf.Max(1, hours.Max());
                MarkDirtyRepaint();
            }

            static void Fill(Painter2D p, float x, float y, float w, float h, Color c)
            {
                p.fillColor = c; p.BeginPath();
                p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + w, y)); p.LineTo(new Vector2(x + w, y + h)); p.LineTo(new Vector2(x, y + h)); p.ClosePath(); p.Fill();
            }

            void Draw(MeshGenerationContext ctx)
            {
                var r = contentRect; if (r.width < 20f || r.height < 20f) return;
                var p = ctx.painter2D; float step = r.width / 24f, h = r.height - 15f;
                var night = new Color(0.36f, 0.30f, 0.62f, 0.26f); var day = new Color(0.45f, 0.65f, 0.85f, 0.12f);
                Fill(p, 0, 0, 5 * step, h, night); Fill(p, 5 * step, 0, 12 * step, h, day); Fill(p, 17 * step, 0, 7 * step, h, night);
                int cur = Mathf.Clamp(Mathf.FloorToInt(_now), 0, 23);
                for (int i = 0; i < 24; i++)
                {
                    if (_v[i] == 0) { Fill(p, i * step + 1f, h - 4f, step - 2f, 4f, new Color(0.90f, 0.27f, 0.23f, 0.9f)); continue; }
                    float bh = Mathf.Max(4f, (h - 4f) * _v[i] / _max);
                    Color c = i == cur ? new Color(1f, 0.80f, 0.20f) : i < cur ? new Color(0.30f, 0.50f, 0.70f) : new Color(0.36f, 0.70f, 0.98f);
                    Fill(p, i * step + 1f, h - bh, step - 2f, bh, c);
                }
                Fill(p, _now * step - 1f, 0, 2f, h, new Color(1f, 0.90f, 0.45f));
            }
        }
    }
}
