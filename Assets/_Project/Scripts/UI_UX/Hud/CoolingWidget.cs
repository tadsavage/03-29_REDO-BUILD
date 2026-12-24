using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameCore.Hud
{
    /// <summary>The cooling of one room (2026-12-24): a thermometer, the setpoint with its buttons, what the units draw and cost, how much longer
    /// stock lasts, and every unit's hours to maintenance with a button for the mechanic. The arrow goes to the next cooled room.</summary>
    public sealed class CoolingWidget : HudWidget
    {
        const string NoUnits = "No cooling units yet. Build > Equipment > Cooling Unit, on the roof of a closed building.";
        const int MaxRows = 3;
        const float RowHeight = 28f, TopHeight = 172f;

        // Cold blue over teal and yellow to red.
        static readonly (float t, Color c)[] Scale =
        {
            (30f, new Color(0.35f, 0.72f, 1f)), (42f, new Color(0.36f, 0.86f, 0.92f)), (54f, new Color(0.47f, 0.84f, 0.45f)),
            (64f, new Color(1f, 0.76f, 0.25f)), (75f, new Color(0.96f, 0.38f, 0.28f)),
        };

        public static Color ColorOf(float temp)
        {
            for (int i = 1; i < Scale.Length; i++)
                if (temp <= Scale[i].t) return Color.Lerp(Scale[i - 1].c, Scale[i].c, Mathf.InverseLerp(Scale[i - 1].t, Scale[i].t, temp));
            return Scale[Scale.Length - 1].c;
        }

        static float s_face = -1f;   // what the icon on the tab shows
        static int s_rows;           // unit rows now, for the height

        sealed class Row { public VisualElement root, button, second; public Label text, buttonText, secondText; public CoolingUnitRecord unit; }

        List<CoolingRoom> _rooms = new List<CoolingRoom>();
        CoolingRoom _room; Vector2Int _anchor = new Vector2Int(-1, -1);
        readonly List<Row> _rows = new List<Row>();
        Thermometer _glass; Label _name, _temp, _state, _set, _kw, _today, _lasts, _empty, _more; VisualElement _next, _main;

        protected override float TrayWidth => 250f;

        public CoolingWidget(Func<VisualElement> floatRoot) : base("HudCard_Cooling", new HudSideInfo
        {
            Title = "Cooling", Icon = () => new HudIcon(HudIcon.Kind.Thermometer, () => s_face), Order = 4, Tip = "room temperature, power and maintenance of the cooling units",
            DefaultOpen = false, MinHeight = 150f, PrefHeight = () => s_rows == 0 ? 150f : TopHeight + 68f + Mathf.Min(s_rows, MaxRows + 1) * RowHeight,
        }, floatRoot, new Vector2(480f, 330f)) { }

        protected override void Collect()
        {
            _rooms = CoolingService.CooledRooms();
            _room = _rooms.Find(r => r.anchor == _anchor) ?? (_rooms.Count > 0 ? _rooms[0] : null);
            if (_room != null) _anchor = _room.anchor;
            s_face = _room == null ? -1f : _room.temp;
            s_rows = _room == null ? 0 : _room.units.Count;
        }

        protected override HudTabStatus Status()
        {
            var units = CoolingService.Units;
            bool broken = units.Any(u => u.Stage == CoolingStage.Broken), late = units.Any(u => u.Overdue);
            return new HudTabStatus
            {
                Pill = _room == null ? "" : Mathf.RoundToInt(_room.temp) + "°", Tint = _room == null ? Slate : Color.Lerp(ColorOf(_room.temp), Color.black, 0.28f), Alert = broken || late,
                Line = broken ? "broken down" : late ? "maintenance overdue" : _room == null ? "" : StateOf(_room),
            };
        }

        static string StateOf(CoolingRoom r)
        {
            if (r.running == 0) return r.temp < CoolingRules.Outside - 0.05f ? "off, warming up" : "off";
            if (r.temp < r.setpoint - 0.05f) return "warming up to the setting";
            if (r.temp <= r.setpoint + 0.05f) return "holding";
            return r.temp <= CoolingRules.LowestTemp(r.squares, r.running) + 0.05f ? "too few units for this room" : "cooling down";
        }

        // ── drawing ──────────────────────────────────────────────────────────

        protected override void Build(HudPlace place)
        {
            bool tray = place == HudPlace.Tray;
            _rows.Clear(); _more = null; _next = null; _name = null; _lasts = null; _today = null;

            _empty = Text(Body, tray ? 12f : 14f, Dim, false, NoUnits);
            _empty.style.whiteSpace = WhiteSpace.Normal; _empty.style.marginTop = 6;

            _main = Box(null, Body); _main.style.flexGrow = 1; _main.style.flexShrink = 0;
            var top = Box("hw-row", _main); top.style.height = tray ? 90 : TopHeight; top.style.flexShrink = 0; top.style.alignItems = Align.Stretch;
            _glass = new Thermometer(tray); top.Add(_glass);
            var side = Box(null, top); side.style.flexGrow = 1; side.style.marginLeft = 8;

            if (!tray)
            {
                var head = Box("hw-row", side); head.style.height = 24; head.style.justifyContent = Justify.SpaceBetween;
                _name = Text(head, 13f, Dim, true);
                _next = Button(head, 40f, 22f, out _, NextRoom, "Next  >"); _next.style.width = 62;
            }

            var line = Box("hw-row", side); line.style.justifyContent = Justify.SpaceBetween; line.style.height = tray ? 38 : 50;
            _temp = Text(line, tray ? 30f : 42f, Ink, true);
            var set = Box("hw-row", line);
            Button(set, 30f, 30f, out _, () => Turn(-CoolingRules.SetStep), "-", 20f);
            var mid = Box(null, set); mid.style.width = tray ? 44 : 58; mid.style.alignItems = Align.Center;
            Text(mid, 11f, Dim, true, "SET TO"); _set = Text(mid, tray ? 17f : 20f, Ink, true); _set.style.marginTop = -2;
            Button(set, 30f, 30f, out _, () => Turn(CoolingRules.SetStep), "+", 20f);

            _state = Text(side, tray ? 12f : 14f, Dim, true);
            if (tray) { _kw = Text(side, 12f, Ink, true); _kw.style.marginTop = 2; return; }

            _state.style.marginBottom = 6;
            _kw = Pair(side, "Power now"); _today = Pair(side, "Today"); _lasts = Pair(side, "Stock here lasts");

            var rule = Box(null, _main); rule.style.height = 1; rule.style.backgroundColor = new Color(1f, 1f, 1f, 0.14f); rule.style.marginTop = 5; rule.style.marginBottom = 3; rule.style.flexShrink = 0;
            for (int i = 0; i < MaxRows; i++)
            {
                var row = new Row { root = Box("hw-row", _main) };
                row.root.style.height = RowHeight; row.root.style.flexShrink = 0; row.root.style.justifyContent = Justify.SpaceBetween;
                row.text = Text(row.root, 14f, Ink, true);
                var buttons = Box("hw-row", row.root);
                row.button = Button(buttons, 0f, 24f, out row.buttonText, () => Work(row));
                row.second = Button(buttons, 0f, 24f, out row.secondText, () => Scrap(row), "Remove"); row.second.style.marginLeft = 5;
                _rows.Add(row);
            }
            _more = Text(_main, 13f, Dim);
        }

        static Label Pair(VisualElement parent, string name)
        {
            var row = Box("hw-row", parent); row.style.justifyContent = Justify.SpaceBetween; row.style.height = 21;
            Text(row, 14f, Dim, false, name);
            return Text(row, 14f, Ink, true);
        }

        static VisualElement Button(VisualElement parent, float width, float height, out Label label, Action click, string text = "", float size = 13f)
        {
            var b = new VisualElement { pickingMode = PickingMode.Position };
            b.AddToClassList("hw-click");
            if (width > 0f) b.style.width = width; else { b.style.paddingLeft = b.style.paddingRight = 9; }
            b.style.height = height; b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center; b.style.flexShrink = 0;
            var edge = new Color(0.29f, 0.60f, 0.88f, 0.75f);
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 1.5f;
            b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor = edge;
            label = Text(b, size, Ink, true, text);
            b.RegisterCallback<ClickEvent>(_ => { HudFx.Sound("UIClick"); HudFx.Pop(b, 1.08f, 140); click(); });
            parent.Add(b);
            return b;
        }

        // ── clicks ───────────────────────────────────────────────────────────

        void Turn(float by) { CoolingService.ChangeSetpoint(_room, by); Collect(); Refresh(); }

        void NextRoom()
        {
            if (_rooms.Count == 0) return;
            _anchor = _rooms[(_rooms.IndexOf(_room) + 1) % _rooms.Count].anchor;
            Collect(); Refresh();
            if (_room != null && _room.units.Count > 0 && CoolingService.ViewOf(_room.units[0].id) is { } v) FlyTo(v.transform.position, 34f);
        }

        void Work(Row row) { if (row.unit == null) return; if (!CoolingService.StartJob(row.unit)) HudFx.Sound("InvalidPlace"); Refresh(); }

        void Scrap(Row row)
        {
            var fsm = UnityEngine.Object.FindAnyObjectByType<PlacementStateMachine>();
            if (row.unit == null || fsm == null || fsm.Context == null) return;
            fsm.History.Push(new SellCoolingCommand(fsm.Context.MoneyService, row.unit));
            Collect(); Refresh();
        }

        // ── live ─────────────────────────────────────────────────────────────

        protected override void Refresh()
        {
            bool any = _room != null;
            _empty.style.display = any ? DisplayStyle.None : DisplayStyle.Flex;
            _main.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            // A hole in the wall: the units are there, but they have nothing to cool.
            if (!any) { SetText(_empty, CoolingService.Units.Count > 0 ? "The building under your cooling units is not closed. Close the walls and they start again." : NoUnits); return; }

            _glass.Aim(_room.temp, _room.setpoint);
            SetText(_temp, Mathf.RoundToInt(_room.temp) + "°F"); _temp.style.color = Color.Lerp(ColorOf(_room.temp), Color.white, 0.25f);
            SetText(_set, Mathf.RoundToInt(_room.setpoint) + "°F");
            SetText(_state, char.ToUpperInvariant(StateOf(_room)[0]) + StateOf(_room).Substring(1));
            _state.style.color = _room.running == 0 ? Amber : Dim;
            string kw = $"{_room.Kw:N0} kW";
            if (_lasts == null) { SetText(_kw, $"{kw}   ${CoolingService.CostToday:N0} today"); return; }

            SetText(_name, _rooms.Count > 1 ? $"ROOM {_rooms.IndexOf(_room) + 1} OF {_rooms.Count}  ·  {_room.squares} SQUARES" : $"{_room.squares} SQUARES");
            _next.style.display = _rooms.Count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            SetText(_kw, kw);
            SetText(_today, $"{CoolingService.KwhToday:N0} kWh   ${CoolingService.CostToday:N0}");
            float times = CoolingRules.LastsTimes(_room.temp);
            SetText(_lasts, times < 1.05f ? "no longer" : $"{times:0.0}x longer"); _lasts.style.color = times < 1.05f ? Dim : Green;

            // The ones that need something first.
            var units = _room.units.OrderBy(u => u.Stage == CoolingStage.Broken ? -100000f : u.Working ? u.hoursLeft : 1000f).ToList();
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                row.unit = i < units.Count ? units[i] : null;
                row.root.style.display = row.unit != null ? DisplayStyle.Flex : DisplayStyle.None;
                if (row.unit == null) continue;
                var u = row.unit; var (job, price, _) = CoolingRules.Job(u);
                SetText(row.text, $"Unit {CoolingService.NumberOf(u)}  {CoolingRules.Line(u)}");
                row.text.style.color = u.Stage == CoolingStage.Broken || u.Overdue ? new Color(1f, 0.52f, 0.46f) : u.Working && u.hoursLeft <= CoolingRules.ServiceSoonHours ? Amber : Ink;
                row.button.style.display = price > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                SetText(row.buttonText, (job == CoolingStage.Servicing ? "Service $" : job == CoolingStage.Repairing ? "Repair $" : "Replace $") + (price / 1000) + "k");
                row.button.style.backgroundColor = u.Stage == CoolingStage.Broken || u.Overdue ? new StyleColor(new Color(0.75f, 0.22f, 0.18f, 0.9f)) : new StyleColor(StyleKeyword.Null);
                row.second.style.display = u.Stage == CoolingStage.Broken && u.finished ? DisplayStyle.Flex : DisplayStyle.None;
            }
            _more.style.display = units.Count > _rows.Count ? DisplayStyle.Flex : DisplayStyle.None;
            SetText(_more, $"+ {units.Count - _rows.Count} more units, all with more hours left");
        }

        /// <summary>A glass tube with a bulb: the column glides to the temperature, a yellow arrow marks the setting.</summary>
        sealed class Thermometer : VisualElement
        {
            const float Low = 25f, High = 80f;
            readonly bool _small; readonly List<(Label l, float t)> _marks = new List<(Label, float)>();
            float _shown = 75f, _temp = 75f, _set = 36f; IVisualElementScheduledItem _run;

            public Thermometer(bool small)
            {
                _small = small; pickingMode = PickingMode.Ignore;
                style.width = small ? 50 : 92; style.flexShrink = 0;
                generateVisualContent += Draw;
                if (small) return;
                for (int t = 30; t <= 70; t += 10)
                {
                    var l = Text(this, 12f, Dim, true, t.ToString()); l.style.position = Position.Absolute; l.style.left = 2; l.style.width = 22; l.style.unityTextAlign = TextAnchor.MiddleRight;
                    _marks.Add((l, t));
                }
                RegisterCallback<GeometryChangedEvent>(_ => { foreach (var (l, t) in _marks) l.style.top = Y(t) - 8f; });
            }

            float Bulb => _small ? 11f : 18f;
            float Y(float t) => Mathf.Lerp(contentRect.height - Bulb * 2f - 6f, 10f, Mathf.InverseLerp(Low, High, t));

            public void Aim(float temp, float set)
            {
                if (Mathf.Approximately(temp, _temp) && Mathf.Approximately(set, _set)) return;
                _temp = temp; _set = set;
                if (_run == null) _run = schedule.Execute(Glide).Every(16); else _run.Resume();
            }

            void Glide()
            {
                _shown = Mathf.Lerp(_shown, _temp, 0.1f);
                if (Mathf.Abs(_shown - _temp) < 0.02f) { _shown = _temp; _run.Pause(); }
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext ctx)
            {
                var r = contentRect; if (r.height < 40f) return;
                var p = ctx.painter2D; float x = _small ? 20f : 48f, half = _small ? 5f : 8f, bulb = Bulb, by = r.height - bulb - 4f;
                Color fill = ColorOf(_shown);
                p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;

                void Tube(float w, Color c, float top) { p.strokeColor = c; p.lineWidth = w; p.BeginPath(); p.MoveTo(new Vector2(x, top)); p.LineTo(new Vector2(x, by)); p.Stroke(); }
                void Disc(float rad, Color c, float ox = 0f, float oy = 0f) { p.fillColor = c; p.BeginPath(); p.Arc(new Vector2(x + ox, by + oy), rad, 0f, 360f); p.ClosePath(); p.Fill(); }

                // Glow, glass, the dark inside, then the column.
                Disc(bulb + 5f, new Color(fill.r, fill.g, fill.b, 0.20f));
                Tube(half * 2f + 6f, new Color(0.80f, 0.90f, 1f, 0.95f), 10f); Disc(bulb + 3f, new Color(0.80f, 0.90f, 1f, 0.95f));
                Tube(half * 2f, new Color(0.06f, 0.11f, 0.19f), 10f); Disc(bulb, new Color(0.06f, 0.11f, 0.19f));
                Tube(half * 2f - 4f, fill, Mathf.Min(Y(_shown), by)); Disc(bulb - 2f, fill);
                Disc(bulb * 0.28f, new Color(1f, 1f, 1f, 0.65f), -bulb * 0.35f, -bulb * 0.35f);
                p.strokeColor = new Color(1f, 1f, 1f, 0.30f); p.lineWidth = 2f; p.BeginPath(); p.MoveTo(new Vector2(x - half * 0.45f, 14f)); p.LineTo(new Vector2(x - half * 0.45f, by - bulb)); p.Stroke();

                if (!_small)
                    for (int t = 30; t <= 75; t += 5)
                    {
                        p.strokeColor = new Color(1f, 1f, 1f, t % 10 == 0 ? 0.65f : 0.3f); p.lineWidth = 1.5f;
                        p.BeginPath(); p.MoveTo(new Vector2(x - half - 5f, Y(t))); p.LineTo(new Vector2(x - half - (t % 10 == 0 ? 12f : 9f), Y(t))); p.Stroke();
                    }

                float sy = Y(_set), sx = x + half + 5f, a = _small ? 7f : 10f;
                p.fillColor = new Color(1f, 0.79f, 0.16f); p.BeginPath(); p.MoveTo(new Vector2(sx, sy)); p.LineTo(new Vector2(sx + a * 1.3f, sy - a * 0.7f)); p.LineTo(new Vector2(sx + a * 1.3f, sy + a * 0.7f)); p.ClosePath(); p.Fill();
            }
        }
    }
}
