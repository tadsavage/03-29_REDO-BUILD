using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Staff Files > Management: the boss's own file (Mr Savage, 2026-12-30). "Meat" = Manager Stats: dials, numbers and trends.
/// "Potatoes" = The data that MATTERS!: the safety sign, the threat meter and sticky notes. Everything flies in on real time, so also while paused.
/// Numbers and jokes are in <see cref="BossFileRules"/> and <see cref="BossLines"/>, the drawings in <see cref="BossCharts"/>.</summary>
public class BossFileView : VisualElement
{
    public static readonly Color Ink = new Color32(234, 244, 255, 255), Soft = new Color32(168, 190, 210, 255), Dim = new Color32(118, 142, 162, 255),
        Panel = new Color32(24, 34, 47, 255), PanelLit = new Color32(33, 47, 65, 255), Line = new Color32(56, 78, 102, 255), Orange = new Color32(240, 140, 40, 255),
        Blue = new Color32(92, 174, 226, 255), Green = new Color32(96, 204, 122, 255), Red = new Color32(236, 92, 80, 255), Gold = new Color32(246, 200, 76, 255),
        Violet = new Color32(170, 140, 240, 255), Paper = new Color32(246, 243, 234, 255), Dark = new Color32(32, 38, 48, 255);

    private readonly Label _title, _sub;
    private readonly Button _meat, _potatoes;
    private readonly VisualElement _pill, _page;
    private bool _funny;
    private string _drawn;
    private int _pick, _range = 7;
    private AudioSource _audio;

    public BossFileView()
    {
        style.flexGrow = 1f;
        style.paddingLeft = style.paddingRight = 22f;
        style.paddingTop = 6f; style.paddingBottom = 14f;
        style.overflow = Overflow.Hidden;

        var head = Row(this);
        head.style.height = 58f;
        head.style.alignItems = Align.Center;
        head.style.marginBottom = 8f;
        var words = new VisualElement { style = { flexGrow = 1f } };
        words.Add(_title = Text("", 30, Ink, true));
        words.Add(_sub = Text("", 14, Soft));
        head.Add(words);

        // Meat | Potatoes: one pill that slides to the tab in use
        var tabs = new VisualElement { style = { flexDirection = FlexDirection.Row, width = 270f, height = 38f, backgroundColor = new Color(0f, 0f, 0f, 0.35f), flexShrink = 0f } };
        Round(tabs, 19f);
        _pill = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, top = 3f, left = 3f, width = 132f, height = 32f } };
        Round(_pill, 16f);
        _pill.style.transitionProperty = new List<StylePropertyName> { "left", "background-color" };
        _pill.style.transitionDuration = new List<TimeValue> { new TimeValue(0.22f), new TimeValue(0.22f) };
        tabs.Add(_pill);
        tabs.Add(_meat = Tab("Meat", false));
        tabs.Add(_potatoes = Tab("Potatoes", true));
        head.Add(tabs);

        Add(_page = new VisualElement { style = { flexGrow = 1f } });
    }

    /// <summary>The window has just opened on this file: play the entrance.</summary>
    public void Enter() { _drawn = null; Draw(true); }

    /// <summary>Once a second while open; rebuilt, without the show, only when a number has changed.</summary>
    public void Refresh() => Draw(false);

    private Button Tab(string text, bool funny)
    {
        var b = new Button(() => { if (_funny == funny) return; _funny = funny; GameCore.Hud.HudFx.Sound("UIClick"); Enter(); }) { text = text, focusable = false };
        ReadableFont.Apply(b, bold: true, size: 16);
        Bare(b);
        b.style.flexGrow = 1f; b.style.flexBasis = 0f;
        return b;
    }

    private void Draw(bool show)
    {
        var f = BossFile.Facts();
        string now = $"{_funny}{JsonUtility.ToJson(f.record)}{f.day}{f.reputation}{f.crewMorale:0}{_pick}{_range}";
        if (now == _drawn) return;
        _drawn = now;
        _pill.style.left = _funny ? 135f : 3f;
        _pill.style.backgroundColor = _funny ? new Color(0.72f, 0.42f, 0.12f) : new Color(0.18f, 0.42f, 0.62f);
        _meat.style.color = _funny ? Soft : Color.white;
        _potatoes.style.color = _funny ? Color.white : Soft;
        _title.text = _funny ? "The data that MATTERS!" : "Manager Stats";
        _title.style.color = _funny ? Orange : Ink;
        _sub.text = _funny ? BossLines.PotatoSub(f) : $"Day {f.day} on the job. {BossLines.MeatSub(f)}";
        _page.Clear();
        if (show) { FlyIn(_title.parent, 0, -30f, 0f); GameCore.Hud.HudFx.Sound("UI_Open"); }
        if (_funny) Potatoes(f, show); else Meat(f, show);
    }

    // ─── Meat ─────────────────────────────────────────────────────────────────────────────────────────
    private sealed class Stat { public string name, icon, unit = "", tip; public Color color; public float now; public List<BossPoint> trend; public float max; public string Say(float v) => unit == "$" ? $"${v:N0}" : $"{v:N0}{unit}"; }

    private static List<Stat> Stats(BossFacts f)
    {
        var d = f.record.days;
        return new List<Stat>
        {
            new Stat { name = "Respect", icon = "icon_crown", color = Blue, max = 100, now = BossFileRules.Respect(f), trend = BossTrends.Of(d, x => x.respect), tip = "Goes up with morale, reputation and pizza.\nGoes down when you crash or skip the sink." },
            new Stat { name = "Fear", icon = "icon_flame", color = Red, max = 100, now = BossFileRules.Fear(f), trend = BossTrends.Of(d, x => x.fear), tip = "Fire people, wreck things, start fires." },
            new Stat { name = "Crew morale", icon = "icon_heart", color = Green, max = 100, now = f.crewMorale, trend = BossTrends.Of(d, x => x.morale), tip = "The average of everybody on the payroll." },
            new Stat { name = "Reputation", icon = "icon_shake", color = Gold, now = f.reputation, trend = BossTrends.Reputation(f), tip = "What customers and suppliers think of the company." },
            new Stat { name = "Jobs done", icon = "icon_box", color = Violet, now = BossTrends.JobsToday(), trend = BossTrends.Jobs(f.day), tip = "Jobs the crew finished, today against the days before." },
            new Stat { name = "Forklift miles", icon = "icon_truck", color = Orange, unit = " ft", now = f.record.metresDriven * 3.28084f, trend = BossTrends.Of(d, x => x.metres * 3.28084f), tip = "OK, feet. How far you have driven a forklift yourself." },
        };
    }

    private void Meat(BossFacts f, bool show)
    {
        var stats = Stats(f);
        _pick = Mathf.Clamp(_pick, 0, stats.Count - 1);

        var top = Row(_page); top.style.height = 178f; top.style.marginBottom = 10f; top.style.flexShrink = 0f;
        for (int i = 0; i < 2; i++) { var dial = Dial(stats[i], i, show); top.Add(dial); if (show) FlyIn(dial, i + 1); }
        var grade = Grade(f, show); top.Add(grade); if (show) FlyIn(grade, 3);

        var cards = Row(_page); cards.style.height = 84f; cards.style.marginBottom = 10f; cards.style.flexShrink = 0f;
        for (int i = 2; i < stats.Count; i++) { var c = StatCard(stats[i], i, show); cards.Add(c); if (show) FlyIn(c, i + 1); }
        cards[cards.childCount - 1].style.marginRight = 0f;

        var chart = Trend(stats[_pick], show); _page.Add(chart); if (show) FlyIn(chart, 7);
    }

    private VisualElement Pickable(int i, string tip)
    {
        var p = Box(Panel);
        p.style.flexGrow = 1f; p.style.flexBasis = 0f; p.style.marginRight = 10f;
        bool on = _pick == i;
        Rim(p, 2f, on ? Blue : new Color(0f, 0f, 0f, 0f));
        if (on) p.style.backgroundColor = PanelLit;
        Hover(p, on ? PanelLit : Panel, PanelLit);
        p.RegisterCallback<ClickEvent>(_ => { if (_pick == i) return; _pick = i; GameCore.Hud.HudFx.Sound("UIClick"); Draw(false); });
        RuntimeTooltip.Attach(p, tip + "\nClick for the trend.");
        return p;
    }

    private VisualElement Dial(Stat s, int i, bool show)
    {
        var p = Pickable(i, s.tip);
        p.style.flexDirection = FlexDirection.Row; p.style.alignItems = Align.Center; p.style.justifyContent = Justify.Center;
        var ring = new BossCharts.Ring(s.color) { style = { width = 138f, height = 138f, alignItems = Align.Center, justifyContent = Justify.Center } };
        var value = Text("", 40, Ink, true); ring.Add(value);
        ring.Add(Text("of 100", 12, Dim));
        p.Add(ring);
        var side = new VisualElement { pickingMode = PickingMode.Ignore, style = { marginLeft = 18f, width = 128f } };
        side.Add(Icon(s.icon, 30f, s.color));
        side.Add(Text(s.name, 21, Ink, true));
        side.Add(Delta(s));
        var say = Text(i == 0 ? BossLines.Respect(s.now) : BossLines.Fear(s.now), 13, Soft); say.style.whiteSpace = WhiteSpace.Normal; say.style.marginTop = 5f;
        side.Add(say);
        p.Add(side);
        Animate(p, show ? 900 : 0, 120 + i * 60, t => { ring.Value = s.now / 100f * t; value.text = Mathf.RoundToInt(s.now * t).ToString(); });
        return p;
    }

    private VisualElement Grade(BossFacts f, bool show)
    {
        var p = Box(Panel);
        p.style.flexGrow = 1.05f; p.style.flexBasis = 0f; p.style.alignItems = Align.Center; p.style.justifyContent = Justify.Center;
        p.Add(Text("PERFORMANCE REVIEW", 12, Dim, true));
        var g = BossFileRules.Grade(f);
        var stamp = Text(g.letter, 74, g.color, true);
        stamp.style.height = 92f; stamp.style.minWidth = 112f; stamp.style.marginTop = 4f;
        stamp.style.unityTextAlign = TextAnchor.MiddleCenter;
        Rim(stamp, 5f, g.color); Round(stamp, 12f);
        stamp.style.rotate = new Rotate(-7f);
        p.Add(stamp);
        var say = Text(BossLines.Grade(g.letter), 14, Soft); say.style.marginTop = 9f; say.style.whiteSpace = WhiteSpace.Normal; say.style.unityTextAlign = TextAnchor.MiddleCenter;
        say.style.paddingLeft = say.style.paddingRight = 14f;
        p.Add(say);
        RuntimeTooltip.Attach(p, "40% respect, 35% crew morale, 25% company reputation.\nMinus 1 for every crash.");
        if (show)
        {
            stamp.style.opacity = 0f;
            stamp.schedule.Execute(() => { Thud(); GameCore.Hud.HudFx.Shake(p, 6f, 300); }).StartingIn(1040);
            Animate(stamp, 170, 880, t => { stamp.style.opacity = t; stamp.style.scale = new Scale(Vector3.one * Mathf.Lerp(3f, 1f, t * t)); });
        }
        return p;
    }

    private VisualElement StatCard(Stat s, int i, bool show)
    {
        var p = Pickable(i, s.tip);
        p.style.paddingLeft = p.style.paddingRight = 13f; p.style.paddingTop = 8f;
        var line = Row(p); line.style.alignItems = Align.Center;
        line.Add(Icon(s.icon, 20f, s.color));
        var n = Text(s.name, 14, Soft, true); n.style.marginLeft = 7f; n.style.flexGrow = 1f; line.Add(n);
        line.Add(Delta(s));
        var low = Row(p); low.style.alignItems = Align.FlexEnd; low.style.flexGrow = 1f; low.style.marginBottom = 8f;
        var v = Text("", 26, Ink, true); v.style.flexGrow = 1f; low.Add(v);
        var spark = new BossCharts.Trend(s.trend, s.color, s.max, small: true) { style = { width = 92f, height = 30f } };
        low.Add(spark);
        Animate(p, show ? 800 : 0, 250 + i * 60, t => { v.text = s.Say(s.now * t); spark.Shown = t; });
        return p;
    }

    /// <summary>"up 4" against the day before, green or red; for fear more is red.</summary>
    private static Label Delta(Stat s)
    {
        int n = s.trend.Count;
        if (n < 2) return Text("first day", 12, Dim);
        float d = s.trend[n - 1].value - s.trend[n - 2].value;
        if (Mathf.Abs(d) < 0.5f) return Text("no change", 12, Dim);
        bool good = d > 0f != (s.name == "Fear");
        return Text((d > 0f ? "+" : "-") + s.Say(Mathf.Abs(d)) + " vs yesterday", 12, good ? Green : Red, true);
    }

    private VisualElement Trend(Stat s, bool show)
    {
        var p = Box(Panel);
        p.style.flexGrow = 1f; p.style.paddingLeft = 16f; p.style.paddingRight = 16f; p.style.paddingTop = 10f; p.style.paddingBottom = 8f;
        var line = Row(p); line.style.alignItems = Align.Center; line.style.height = 28f; line.style.flexShrink = 0f;
        line.Add(Icon(s.icon, 20f, s.color));
        var name = Text(s.name + " over time", 17, Ink, true); name.style.marginLeft = 8f; name.style.flexGrow = 1f; line.Add(name);
        foreach (int days in new[] { 7, 30 })
        {
            int r = days;
            var b = new Button(() => { _range = r; GameCore.Hud.HudFx.Sound("UIClick"); Draw(false); }) { text = $"{days} days", focusable = false };
            ReadableFont.Apply(b, bold: true, size: 12); Bare(b);
            b.style.width = 66f; b.style.height = 24f; b.style.marginLeft = 6f; Round(b, 12f);
            b.style.color = _range == r ? Color.white : Soft;
            b.style.backgroundColor = _range == r ? new Color(0.18f, 0.42f, 0.62f) : new Color(1f, 1f, 1f, 0.06f);
            line.Add(b);
        }
        var points = s.trend.Count > _range ? s.trend.GetRange(s.trend.Count - _range, _range) : s.trend;
        if (points.Count < 2)
        {
            var none = Text(BossLines.NoTrend, 16, Dim); none.style.flexGrow = 1f; none.style.unityTextAlign = TextAnchor.MiddleCenter; none.style.whiteSpace = WhiteSpace.Normal;
            p.Add(none);
            return p;
        }
        var chart = new BossCharts.Trend(points, s.color, s.max, small: false) { Say = s.Say, style = { flexGrow = 1f, marginTop = 4f } };
        p.Add(chart);
        Animate(chart, show ? 900 : 450, show ? 480 : 0, t => chart.Shown = t);
        return p;
    }

    // ─── Potatoes ─────────────────────────────────────────────────────────────────────────────────────
    private void Potatoes(BossFacts f, bool show)
    {
        var r = f.record;
        var top = Row(_page); top.style.height = 190f; top.style.marginBottom = 12f; top.style.flexShrink = 0f;
        var sign = SafetySign(f, show); top.Add(sign); if (show) FlyIn(sign, 1, -60f, 0f);
        var threat = Threat(f, show); top.Add(threat); if (show) FlyIn(threat, 2);

        var notes = Row(_page); notes.style.height = 126f; notes.style.marginBottom = 12f; notes.style.flexShrink = 0f;
        var list = new (string value, string label, string icon, string[] jokes)[]
        {
            ($"${r.propertyDamage:N0}", "Property damage", "icon_coin", BossLines.Damage(r.propertyDamage)),
            (r.forkliftsKilled.ToString(), "Forklifts killed", "icon_lift", BossLines.Forklifts(r.forkliftsKilled)),
            (r.firesStarted.ToString(), "Fires started", "icon_flame", BossLines.Fires(r.firesStarted)),
            (r.caughtUnwashed.ToString(), "Caught not washing", "icon_loo", BossLines.Hands(r.caughtUnwashed)),
            (r.pizzasBought.ToString(), "Pizzas bought", "icon_heart", BossLines.Pizza(r.pizzasBought)),
            (r.peopleFired.ToString(), "People fired", "icon_snip", BossLines.Fired(r.peopleFired)),
        };
        for (int i = 0; i < list.Length; i++) { var n = Note(list[i].value, list[i].label, list[i].icon, list[i].jokes, i); notes.Add(n); if (show) FlyIn(n, i + 3); }
        notes[notes.childCount - 1].style.marginRight = 0f;

        var low = Row(_page); low.style.flexGrow = 1f;
        var blame = Blame(f, show); low.Add(blame); if (show) FlyIn(blame, 8);
        var titles = Titles(r); low.Add(titles); if (show) FlyIn(titles, 9);
    }

    /// <summary>The sign every warehouse has, for one person.</summary>
    private VisualElement SafetySign(BossFacts f, bool show)
    {
        var p = Box(Paper);
        p.style.width = 560f; p.style.marginRight = 12f; p.style.alignItems = Align.Center; p.style.flexShrink = 0f;
        p.Add(new BossCharts.Hazard { style = { height = 20f, alignSelf = Align.Stretch } });
        var a = Text("THIS WAREHOUSE HAS GONE", 17, Dark, true); a.style.marginTop = 9f; p.Add(a);
        var row = Row(p); row.style.marginTop = 6f; row.style.marginBottom = 6f;
        string n = Mathf.Min(BossFileRules.DaysSinceIncident(f), 999).ToString("000");
        var digits = new List<Label>();
        foreach (char c in n)
        {
            var d = Text(c.ToString(), 52, new Color32(255, 214, 80, 255), true);
            d.style.width = 52f; d.style.height = 62f; d.style.marginLeft = d.style.marginRight = 3f; d.style.backgroundColor = Dark; d.style.unityTextAlign = TextAnchor.MiddleCenter;
            Round(d, 6f);
            var split = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0f, right = 0f, top = 30f, height = 2f, backgroundColor = new Color(0f, 0f, 0f, 0.55f) } };
            d.Add(split); digits.Add(d); row.Add(d);
        }
        p.Add(Text("DAYS SINCE THE BOSS HIT SOMETHING", 17, Dark, true));
        var best = Text($"Previous record: {f.record.bestStreak}. {BossLines.Streak(BossFileRules.DaysSinceIncident(f))}", 13, new Color32(110, 104, 92, 255)); best.style.marginTop = 3f; p.Add(best);
        RuntimeTooltip.Attach(p, "Back to zero with every crash.\nThe crew has a betting pool on it.");
        if (show) Animate(p, 1000, 350, t =>
        {
            for (int i = 0; i < 3; i++) digits[i].text = t >= 0.55f + i * 0.2f ? n[i].ToString() : UnityEngine.Random.Range(0, 10).ToString();
        });
        return p;
    }

    private VisualElement Threat(BossFacts f, bool show)
    {
        var p = Box(Panel);
        p.style.flexGrow = 1f; p.style.flexDirection = FlexDirection.Row; p.style.alignItems = Align.Center; p.style.paddingLeft = 18f; p.style.paddingRight = 16f;
        int level = BossFileRules.Threat(f);
        var needle = new BossCharts.Needle { style = { width = 210f, height = 126f, flexShrink = 0f } };
        p.Add(needle);
        var side = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexGrow = 1f, flexBasis = 0f, marginLeft = 18f } };
        side.Add(Text("BOSS THREAT LEVEL", 12, Dim, true));
        var name = Text(BossLines.ThreatName(level), 24, Color.Lerp(Green, Red, level / 70f), true); name.style.whiteSpace = WhiteSpace.Normal; side.Add(name);
        var quote = Text(BossLines.Hr(f, 0), 14, Soft); quote.style.whiteSpace = WhiteSpace.Normal; quote.style.marginTop = 4f; quote.style.height = 56f; side.Add(quote);
        int asked = 0;
        var ask = IdBadge.Button("Ask HR for a comment", null); ask.style.width = 178f; ask.style.marginTop = 6f;
        ask.clicked += () =>
        {
            GameCore.Hud.HudFx.Sound("UIClick");
            string all = BossLines.Hr(f, ++asked); int mine = asked;
            Animate(quote, all.Length * 18, 0, t => { if (mine == asked) quote.text = all.Substring(0, Mathf.CeilToInt(all.Length * t)); });
            needle.Twitch();
        };
        side.Add(ask);
        p.Add(side);
        Animate(needle, show ? 1300 : 0, 400, t => needle.Value = level / 100f * Spring(t));
        return p;
    }

    /// <summary>A sticky note: click it for the next excuse.</summary>
    private VisualElement Note(string value, string label, string icon, string[] jokes, int i)
    {
        var colours = new Color[] { new Color32(255, 226, 110, 255), new Color32(255, 178, 150, 255), new Color32(255, 200, 104, 255), new Color32(170, 226, 170, 255), new Color32(255, 226, 110, 255), new Color32(160, 212, 240, 255) };
        float lean = new[] { -2.2f, 1.4f, -1f, 2f, -1.6f, 1.8f }[i];
        var p = Box(colours[i]);
        Round(p, 3f);
        p.style.flexGrow = 1f; p.style.flexBasis = 0f; p.style.marginRight = 12f; p.style.paddingLeft = p.style.paddingRight = 10f; p.style.justifyContent = Justify.Center;
        p.style.rotate = new Rotate(lean);
        p.style.alignItems = Align.Center;
        var tape = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, top = -6f, left = Length.Percent(33f), width = Length.Percent(34f), height = 15f, backgroundColor = new Color(1f, 1f, 1f, 0.45f) } };
        p.Add(tape);
        var front = new VisualElement { pickingMode = PickingMode.Ignore, style = { alignItems = Align.Center } };
        var line = Row(front); line.style.alignItems = Align.Center;
        line.Add(Icon(icon, 24f, Dark));
        var v = Text(value, value.Length > 7 ? 24 : 38, Dark, true); v.style.marginLeft = 6f; line.Add(v);
        var l = Text(label, 15, Dark, true); l.style.whiteSpace = WhiteSpace.Normal; l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.marginTop = 3f; front.Add(l);
        front.Add(Text("click me", 11, new Color(0f, 0f, 0f, 0.42f)));
        p.Add(front);
        var back = Marker("", 17); back.style.display = DisplayStyle.None; back.style.height = 96f; p.Add(back);
        int turn = -1;
        p.RegisterCallback<ClickEvent>(_ =>
        {
            GameCore.Hud.HudFx.Sound("UIClick");
            turn = turn + 1 >= jokes.Length ? -1 : turn + 1;
            Animate(p, 240, 0, t =>
            {
                p.style.scale = new Scale(new Vector3(Mathf.Max(0.02f, Mathf.Abs(Mathf.Cos(t * Mathf.PI))), 1f, 1f));   // turns over
                if (t < 0.5f) return;
                front.style.display = turn < 0 ? DisplayStyle.Flex : DisplayStyle.None;
                back.style.display = turn < 0 ? DisplayStyle.None : DisplayStyle.Flex;
                if (turn >= 0) back.text = jokes[turn];
            });
        });
        p.RegisterCallback<PointerEnterEvent>(_ => { p.style.rotate = new Rotate(0f); p.style.translate = new Translate(0f, -5f); });
        p.RegisterCallback<PointerLeaveEvent>(_ => { p.style.rotate = new Rotate(lean); p.style.translate = new Translate(0f, 0f); });
        return p;
    }

    private VisualElement Blame(BossFacts f, bool show)
    {
        var p = Box(Panel);
        p.style.width = 400f; p.style.marginRight = 12f; p.style.flexShrink = 0f; p.style.flexDirection = FlexDirection.Row; p.style.alignItems = Align.Center; p.style.paddingLeft = 18f; p.style.paddingRight = 10f;
        var pie = new BossCharts.Pie(BossLines.Blame(f)) { style = { width = 136f, height = 136f, flexShrink = 0f } };
        p.Add(pie);
        var side = new VisualElement { pickingMode = PickingMode.Ignore, style = { marginLeft = 16f, flexGrow = 1f, flexBasis = 0f } };
        side.Add(Text("WHOSE FAULT WAS IT?", 13, Ink, true));
        foreach (var (name, share, color) in pie.Slices)
        {
            var row = Row(side); row.style.alignItems = Align.Center; row.style.marginTop = 4f;
            var dot = new VisualElement { style = { width = 11f, height = 11f, backgroundColor = color, marginRight = 7f } }; Round(dot, 3f); row.Add(dot);
            var n = Text(name, 13, Soft); n.style.flexGrow = 1f; row.Add(n); row.Add(Text($"{share}%", 13, Ink, true));
            row.pickingMode = PickingMode.Position;
            row.RegisterCallback<PointerEnterEvent>(_ => pie.Lift(name)); row.RegisterCallback<PointerLeaveEvent>(_ => pie.Lift(null));
        }
        var src = Text("Source: the boss.", 11, Dim); src.style.marginTop = 6f; side.Add(src);
        p.Add(side);
        Animate(pie, show ? 900 : 0, 650, t => pie.Shown = t);
        return p;
    }

    private VisualElement Titles(BossRecord r)
    {
        var p = Box(Panel);
        p.style.flexGrow = 1f; p.style.flexBasis = 0f; p.style.paddingLeft = 16f; p.style.paddingRight = 10f; p.style.paddingTop = 11f;
        p.Add(Text($"TITLES EARNED: {r.titles.Count} OF {BossFileRules.Titles.Length}", 13, Ink, true));
        var wall = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 7f } };
        foreach (var t in BossFileRules.Titles)
        {
            bool got = r.titles.Contains(t.id);
            var chip = Text(got ? t.name : "? ? ?", 15, got ? Dark : Dim, true);
            chip.pickingMode = PickingMode.Position;
            chip.style.paddingLeft = chip.style.paddingRight = 12f; chip.style.paddingTop = chip.style.paddingBottom = 7f;
            chip.style.marginRight = 7f; chip.style.marginBottom = 7f;
            chip.style.backgroundColor = got ? Gold : new Color(1f, 1f, 1f, 0.05f);
            Round(chip, 6f);
            RuntimeTooltip.Attach(chip, got ? t.why : "Not yet: " + t.why);
            Hover(chip, got ? Gold : new Color(1f, 1f, 1f, 0.05f), got ? Color.Lerp(Gold, Color.white, 0.4f) : new Color(1f, 1f, 1f, 0.13f));
            wall.Add(chip);
        }
        p.Add(wall);
        if (r.titles.Count < BossFileRules.Titles.Length) p.Add(Text("Point at a ? ? ? to see what it takes.", 12, Dim));
        return p;
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────────────────────────────
    private static float Spring(float t) => 1f - Mathf.Exp(-5f * t) * Mathf.Cos(11f * t) * (1f - t);

    /// <summary>Runs step from 0 to 1, eased, on real time; ms 0 = at once at its end.</summary>
    private static void Animate(VisualElement e, int ms, int delay, Action<float> step)
    {
        if (ms <= 0) { step(1f); return; }
        step(0f);
        float began = Time.unscaledTime + delay / 1000f;
        bool done = false;
        e.schedule.Execute(() =>
        {
            float t = Mathf.Clamp01((Time.unscaledTime - began) / (ms / 1000f));
            done = t >= 1f;
            step(1f - (1f - t) * (1f - t) * (1f - t));
        }).Every(16).Until(() => done);
    }

    private static void FlyIn(VisualElement e, int place, float x = 0f, float y = 34f)
    {
        var turned = e.style.rotate;
        Animate(e, 380, place * 65, t => { e.style.opacity = t; e.style.translate = new Translate(x * (1f - t), y * (1f - t)); });
        e.style.rotate = turned;
    }

    private void Thud()
    {
        if (!GameCore.Hud.HudFx.SoundsOn) return;
        if (_audio == null) { _audio = new GameObject("[BossFileAudio]") { hideFlags = HideFlags.DontSave }.AddComponent<AudioSource>(); _audio.spatialBlend = 0f; _audio.ignoreListenerPause = true; }
        var clip = Resources.Load<AudioClip>("Placement/ThudHeavy1");
        if (clip != null) _audio.PlayOneShot(clip, 0.7f * AudioManager.GameVolumeLevel);
    }

    private static VisualElement Row(VisualElement parent)
    {
        var e = new VisualElement { pickingMode = PickingMode.Ignore, style = { flexDirection = FlexDirection.Row } };
        parent.Add(e);
        return e;
    }

    private static VisualElement Box(Color c)
    {
        var e = new VisualElement { style = { backgroundColor = c } };
        Round(e, 12f);
        return e;
    }

    private static void Hover(VisualElement e, Color rest, Color lit)
    {
        e.RegisterCallback<PointerEnterEvent>(_ => e.style.backgroundColor = lit);
        e.RegisterCallback<PointerLeaveEvent>(_ => e.style.backgroundColor = rest);
    }

    private static VisualElement Icon(string name, float size, Color tint)
    {
        var tex = Resources.Load<Texture2D>("Skills/" + name);
        var e = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = size, height = size, flexShrink = 0f, unityBackgroundImageTintColor = tint } };
        if (tex != null) e.style.backgroundImage = tex;
        e.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        return e;
    }

    private static Font s_marker;
    private static Label Marker(string text, int size)
    {
        if (s_marker == null) s_marker = Resources.Load<Font>("Resource_Fonts/PermanentMarker-Regular");
        var l = Text(text, size, Dark);
        if (s_marker != null) l.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(s_marker));
        l.style.whiteSpace = WhiteSpace.Normal;
        l.style.unityTextAlign = TextAnchor.MiddleCenter;
        return l;
    }

    private static Label Text(string text, int size, Color color, bool bold = false)
    {
        var l = IdBadge.Text(text, size, color, bold);
        l.style.unityTextAlign = TextAnchor.MiddleLeft;
        return l;
    }

    private static void Bare(Button b)
    {
        var s = b.style;
        s.backgroundColor = Color.clear;
        s.marginTop = s.marginBottom = s.marginLeft = s.marginRight = 0f;
        s.paddingTop = s.paddingBottom = s.paddingLeft = s.paddingRight = 0f;
        s.unityTextAlign = TextAnchor.MiddleCenter;
        Rim(b, 0f, Color.clear);
    }

    private static void Rim(VisualElement e, float w, Color c)
    {
        e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = w;
        e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = c;
    }

    private static void Round(VisualElement e, float r) => IdBadge.Round(e, r);
}
