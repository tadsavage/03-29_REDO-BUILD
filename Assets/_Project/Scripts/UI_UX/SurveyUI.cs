using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static JobTalkUI;

/// <summary>
/// Staff > Survey (2026-12-23): start the Associate Insight Survey, leaf through the paper forms, see the score, and talk to one person about it (from
/// their Actions menu). The game keeps running behind it. Own UIDocument above the HUD, closed by Esc / Tab like the Treats window.
/// </summary>
public class SurveyUI : MonoBehaviour, IUIPanel
{
    private static readonly Color Paper = new Color(0.97f, 0.95f, 0.88f), Pencil = new Color(0.16f, 0.18f, 0.24f), Lines = new Color(0.62f, 0.70f, 0.80f);
    private static readonly Color Gold = new Color(1f, 0.80f, 0.25f), Warn = new Color(1f, 0.72f, 0.25f);
    private static Font s_hand;

    private static SurveyUI s_instance;
    private UIDocument _doc;
    private VisualElement _card;
    private string _talkTo;          // employee guid, null = the results window
    private int _top;                // index of the form on top of the stack
    private int _built = -1;         // what the window was built for (StateKey)
    private bool _answered, _sliding;
    private float _tick;
    private Label _left;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_hand = null; }

    public static bool Shown => s_instance != null && s_instance._card != null;
    public bool IsOpen => _card != null;

    public static void Toggle() { if (Shown) s_instance.Hide(); else Open(); }
    public static void Open() => Open(null);
    public static void OpenTalk(string employeeGuid) => Open(employeeGuid);

    private static void Open(string talkTo)
    {
        if (s_instance == null)
        {
            var go = new GameObject("[SurveyUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<SurveyUI>();
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 3f;
            go.SetActive(true);
        }
        s_instance.Hide();
        s_instance._talkTo = talkTo;
        s_instance._answered = false;
        s_instance.Show();
        Click();
    }

    public void Show()
    {
        if (IsOpen) return;
        Build();
        UIKeyBindingManager.Instance?.RegisterAuxiliary(this);
    }

    public void Hide()
    {
        if (!IsOpen) return;
        _card.RemoveFromHierarchy();
        _card = null; _left = null; _sliding = false;
    }

    private static int StateKey => !SurveyService.Active ? -2 : SurveyService.Waiting ? 1 : SurveyService.HasResults ? 100 + SurveyService.State.number : 2;

    private void Update()
    {
        if (_card == null) return;
        if (UIModalGuard.IsBlockingWorld) { Hide(); return; }
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.5f;
        if (_talkTo != null) { if (!_answered && SurveyService.WhyNoTalk(Person()) != null) Hide(); return; }
        if (StateKey != _built) { Build(); return; }
        if (_left != null) _left.text = FollowText();
    }

    private EmployeeIdentity Person() => _talkTo != null && EmployeeRegistry.Instance != null ? EmployeeRegistry.Instance.GetByGuid(_talkTo) : null;

    private void Build()
    {
        _card?.RemoveFromHierarchy();
        _left = null; _sliding = false;
        _built = StateKey;
        var root = _doc.rootVisualElement;
        Center(root);
        root.style.paddingTop = 90f;
        bool forms = SurveyService.HasResults;
        _card = Card("survey", forms ? 940f : 560f);
        root.Add(_card);
        if (forms) _top = Mathf.Clamp(_top, 0, SurveyService.State.forms.Count - 1);
        if (_talkTo != null && forms) BuildTalk(); else if (forms) BuildResults(); else BuildStart();
    }

    // ── no results yet ────────────────────────────────────────────────────────────────────────────────────

    private void BuildStart()
    {
        _card.Add(TitleRow("Associate Insight Survey", Hide));
        if (SurveyService.Waiting)
        {
            Para("HR has handed out the forms. People are looking for a pen.", 17, Ink);
            Para("The results are on your desk at 07:00.", 15, Dim);
            return;
        }
        Para("Five questions and a comment, filled in overnight. The forms are anonymous, but people are bad at being anonymous.", 16, Ink);
        Para("Afterwards you have 3 days to talk to people about it. The score also decides who wants to work here. You never have to do this.", 15, Dim);
        StartButtons();
    }

    private void StartButtons()
    {
        string no = SurveyService.WhyNot();
        if (no != null) { Para(no, 15, Warn); return; }
        _card.Add(Btn($"Hand it out to {SurveyService.Crew().Count} people", Good, () => { SurveyService.Start(); Click(); Build(); }));
        if (SurveyService.Offering) _card.Add(Btn("Not now", Plain, () => { SurveyService.NotNow(); Click(); Hide(); }));
    }

    // ── the results ───────────────────────────────────────────────────────────────────────────────────────

    private void BuildResults()
    {
        var s = SurveyService.State;
        s.seen = true;
        _card.Add(TitleRow($"Associate Insight Survey no. {s.number}", Hide));
        var row = Columns();
        row.Add(Stack(true));

        var side = Side(row);
        int rep = SurveyRules.Reputation(s.score);
        var top = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexEnd } };
        top.Add(Text(s.score.ToString(), 54, rep > 0 ? EmployeeMorale.UpColor : rep < 0 ? new Color(1f, 0.55f, 0.50f) : Warn, true));
        var of = Text("out of 100", 16, Dim); of.style.marginLeft = 8f; of.style.marginBottom = 10f;
        top.Add(of);
        side.Add(top);

        for (int q = 0; q < 5; q++)
        {
            int sum = 0;
            foreach (var f in s.forms) sum += f.answers[q] * 50;
            float v = (float)sum / s.forms.Count;
            var line = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 5f } };
            var name = Text(EmployeeFeelings.Name((Feeling)q), 15, Ink); name.style.width = 110f; name.style.flexShrink = 0f;
            line.Add(name);
            var track = new VisualElement { style = { flexGrow = 1f, height = 12f, backgroundColor = RowBg } };
            Box(track, new Color(1f, 1f, 1f, 0.1f), 1f, 6f);
            track.Add(new VisualElement { style = { height = Length.Percent(100f), width = Length.Percent(v), backgroundColor = EmployeeFeelings.ColorFor(v), borderTopLeftRadius = 6f, borderBottomLeftRadius = 6f, borderTopRightRadius = 6f, borderBottomRightRadius = 6f } });
            line.Add(track);
            side.Add(line);
        }

        var site = new VisualElement { style = { backgroundColor = RowBg, marginTop = 14f, paddingLeft = 14f, paddingRight = 14f, paddingTop = 8f, paddingBottom = 10f } };
        Box(site, new Color(1f, 1f, 1f, 0.08f), 1f, 6f);
        var head = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween } };
        head.Add(Text("InDread, the job site", 16, Ink, true));
        head.Add(Stars(SurveyRules.Stars(s.score)));
        site.Add(head);
        site.Add(Text(rep > 0 ? "\"Would work here again. Would work here twice.\"" : rep < 0 ? "\"The parking lot was nice. I sat in it a lot.\"" : "\"It is a building with jobs in it.\"", 15, Dim));
        site.Add(Text(SurveyService.Reputation > 0 ? "25% more applicants, with more experience." : SurveyService.Reputation < 0 ? "25% fewer applicants, with less experience."
            : rep == 0 ? "No effect on hiring." : "Old news by now: no effect on hiring.", 15, Ink, true));
        side.Add(site);

        if (rep > 0 && SurveyService.Reputation > 0 && !s.shared)
            side.Add(Btn("Share the good news with the crew", Good, () => { SurveyService.ShareNews(); Click(); Build(); }));
        _left = Text(FollowText(), 15, Warn, true); _left.style.marginTop = 12f;
        side.Add(_left);
        side.Add(Text("Click somebody, then Actions > Talk about the Survey. Guess which form is theirs: the right guess counts double.", 14, Dim));
        if (SurveyService.WhyNot() == null) side.Add(Btn("Run a new survey", Plain, () => { SurveyService.Start(); Click(); Build(); }));
    }

    private static string FollowText() => SurveyService.FollowUpLeft > 0 ? "Follow up: " + SurveyService.LeftText(SurveyService.FollowUpLeft) : "The follow-up time is over.";

    // ── one person ────────────────────────────────────────────────────────────────────────────────────────

    private void BuildTalk()
    {
        var e = Person();
        if (e == null || e.Record == null) { Hide(); return; }
        var r = e.Record;
        _card.Add(TitleRow($"A word with {r.employeeName}", Hide));
        int days = Mathf.Max(0, GameWeek.Today - r.hireGameDay);
        _card.Add(Text($"Level {Mathf.Clamp(r.skillLevel, 1, 5)} {r.role.DisplayName()}, here for {days} day{(days == 1 ? "" : "s")}. Which form is theirs? Put it on top, then say something.", 15, Dim));
        SkipSolved(1);
        var row = Columns();
        row.Add(Stack(false));
        var side = Side(row);
        bool can = EmployeeFeelings.Get(r, EmployeeFeelings.Worst(r)) < SurveyRules.NothingToFixAt;
        Style(side, e, SurveyStyle.Listen, "Listen", "They feel heard and tell you what bothers them most.", Good, true);
        Style(side, e, SurveyStyle.Praise, "Praise", "Feels good and is a bit of fun. Useless on somebody who is really angry.", Plain, true);
        Style(side, e, SurveyStyle.Promise, "Promise to fix it", can ? "The biggest lift now. Their worst complaint must be better in 3 days, or it backfires." : "They have no real complaint to fix.", Plain, can);
        Style(side, e, SurveyStyle.CrackDown, "Crack down", "Faster for a day. They feel awful, and their next survey will be a lie.", Bad, true);
    }

    private void Style(VisualElement side, EmployeeIdentity e, SurveyStyle style, string name, string what, Color color, bool on)
    {
        var b = Btn(name, color, () =>
        {
            if (_sliding) return;
            var (say, note, right) = SurveyService.Talk(e, _top, style);
            Click();
            if (say == null) { Hide(); return; }
            _answered = true;
            side.Clear();
            var q = Text($"\"{say}\"", 20, new Color(1f, 0.86f, 0.55f)); q.style.marginTop = 14f;
            side.Add(q);
            var n = Text(note, 16, right ? EmployeeMorale.UpColor : Ink); n.style.marginTop = 12f;
            side.Add(n);
            side.Add(Btn("Back to work", Plain, Hide));
        });
        b.SetEnabled(on);
        side.Add(b);
        var t = Text(what, 14, Dim); t.style.marginTop = 2f; t.style.marginBottom = 4f;
        side.Add(t);
    }

    // ── paper ─────────────────────────────────────────────────────────────────────────────────────────────

    private VisualElement Columns()
    {
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 12f, flexShrink = 0f } };
        _card.Add(row);
        return row;
    }

    private static VisualElement Side(VisualElement row)
    {
        var side = new VisualElement { style = { flexGrow = 1f, flexShrink = 1f, flexBasis = 0f, marginLeft = 24f } };
        row.Add(side);
        return side;
    }

    /// <summary>Move on past forms whose author is known (talk window only).</summary>
    private void SkipSolved(int step)
    {
        var f = SurveyService.State.forms;
        for (int i = 0; i < f.Count && f[_top].solved; i++) _top = (_top + step + f.Count) % f.Count;
    }

    private VisualElement Stack(bool all)
    {
        var forms = SurveyService.State.forms;
        var box = new VisualElement { style = { width = 440f, flexShrink = 0f } };
        var pile = new VisualElement { style = { height = 560f, width = 440f } };
        box.Add(pile);
        int below = Mathf.Min(3, forms.Count - 1);
        for (int i = below; i > 0; i--) pile.Add(Sheet((i % 2 == 0 ? 1.6f : -1.9f) * (0.6f + 0.3f * i), 40 + i));   // blank edges peeking out
        var next = Sheet(-0.6f); pile.Add(next);
        var top = Sheet(0.6f); pile.Add(top);
        Fill(top, forms[_top], _top, forms.Count);

        void Go(int step)
        {
            if (_sliding || forms.Count < 2) return;
            _sliding = true;
            _top = (_top + step + forms.Count) % forms.Count;
            if (!all) SkipSolved(step);
            Fill(next, forms[_top], _top, forms.Count);
            Click();
            float t0 = Time.realtimeSinceStartup;
            top.schedule.Execute(() =>
            {
                float k = Mathf.Clamp01((Time.realtimeSinceStartup - t0) / 0.22f);
                top.style.translate = new Translate(-460f * k * k, 20f * k);
                top.style.rotate = new Rotate(0.6f - 9f * k);
                top.style.opacity = 1f - k * k;
                if (k < 1f || !_sliding) return;
                _sliding = false;
                (top, next) = (next, top);
                next.style.translate = new Translate(0f, 0f); next.style.rotate = new Rotate(-0.6f); next.style.opacity = 1f;
                next.SendToBack(); next.Clear();
                top.style.rotate = new Rotate(0.6f);
            }).Every(16).Until(() => !_sliding);
        }
        pile.RegisterCallback<ClickEvent>(_ => Go(1));

        var nav = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center } };
        var prev = Btn("Previous", Plain, () => Go(-1)); prev.style.width = 120f;
        var fwd = Btn("Next form", Plain, () => Go(1)); fwd.style.width = 120f;
        nav.Add(prev);
        nav.Add(Text("Click the form for the next one", 13, Dim));
        nav.Add(fwd);
        box.Add(nav);
        return box;
    }

    /// <summary>How a sheet is crumpled: seed picks the folds, rough 0..1 how badly somebody treated it.</summary>
    internal sealed class Crumple { public int seed; public float rough = 0.55f; }

    internal static VisualElement Sheet(float angle, int seed = 1)
    {
        var p = new VisualElement { style = { position = Position.Absolute, left = 10f, top = 6f, width = 420f, height = 545f, 
            paddingLeft = 46f, paddingRight = 20f, paddingTop = 18f, paddingBottom = 12f, rotate = new Rotate(angle) } };
        p.userData = new Crumple { seed = seed };
        p.generateVisualContent += DrawPaper;
        return p;
    }

    private const int FoldsX = 6, FoldsY = 8;

    /// <summary>Low-poly crumpled paper: a grid of shaken corners, every triangle one flat shade as if lit from the top left.</summary>
    private static void DrawPaper(MeshGenerationContext ctx)
    {
        var el = ctx.visualElement;
        var c = (Crumple)el.userData;
        float w = el.layout.width, h = el.layout.height;
        if (w < 10f || h < 10f) return;
        var rnd = new System.Random(c.seed);
        float R() => (float)rnd.NextDouble() * 2f - 1f;
        var at = new Vector3[(FoldsX + 1) * (FoldsY + 1)];   // z = how far the corner sticks up
        for (int y = 0; y <= FoldsY; y++)
            for (int x = 0; x <= FoldsX; x++)
            {
                bool ex = x == 0 || x == FoldsX, ey = y == 0 || y == FoldsY;
                float px = w * x / FoldsX, py = h * y / FoldsY;
                if (ex) px += (x == 0 ? 1f : -1f) * Mathf.Abs(R()) * 7f * c.rough; else px += R() * w / FoldsX * 0.36f;
                if (ey) py += (y == 0 ? 1f : -1f) * Mathf.Abs(R()) * 7f * c.rough; else py += R() * h / FoldsY * 0.36f;
                at[y * (FoldsX + 1) + x] = new Vector3(px, py, R() * 17f * c.rough);
            }
        int tris = FoldsX * FoldsY * 2;
        var mesh = ctx.Allocate(tris * 6, tris * 6);        // shadow first, paper on top
        var light = new Vector3(-0.42f, -0.55f, 0.72f).normalized;
        ushort n = 0;
        void Tri(Vector3 a, Vector3 b, Vector3 d, Color tint, float dx, float dy)
        {
            foreach (var v in new[] { a, b, d }) mesh.SetNextVertex(new Vertex { position = new Vector3(v.x + dx, v.y + dy, Vertex.nearZ), tint = tint });
            mesh.SetNextIndex(n); mesh.SetNextIndex((ushort)(n + 1)); mesh.SetNextIndex((ushort)(n + 2)); n += 3;
        }
        for (int pass = 0; pass < 2; pass++)
            for (int y = 0; y < FoldsY; y++)
                for (int x = 0; x < FoldsX; x++)
                {
                    int i = y * (FoldsX + 1) + x;
                    Vector3 a = at[i], b = at[i + 1], d = at[i + FoldsX + 2], e = at[i + FoldsX + 1];
                    bool flip = ((x * 7 + y * 13 + c.seed) & 1) == 0;
                    for (int t = 0; t < 2; t++)
                    {
                        Vector3 p = t == 0 ? a : flip ? a : b, q = t == 0 ? b : d, r = t == 0 ? (flip ? d : e) : e;
                        if (pass == 0) { Tri(p, q, r, new Color(0f, 0f, 0f, 0.30f), 3f, 4f); continue; }
                        var up = Vector3.Cross(q - p, r - p).normalized;
                        if (up.z < 0f) up = -up;
                        float shade = 1f + (Vector3.Dot(up, light) - light.z) * 0.42f;
                        var tint = Paper * Mathf.Clamp(shade, 0.80f, 1.03f); tint.a = 1f;
                        Tri(p, q, r, tint, 0f, 0f);
                    }
                }
    }

    /// <summary>A little pen drawing with a shaky hand, size = pixels across.</summary>
    internal static VisualElement Doodle(SurveyDoodles.Doodle art, float size, Color pen, int seed)
    {
        var el = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, width = size, height = size } };
        var strokes = SurveyDoodles.Strokes(art.Art);
        el.generateVisualContent += ctx =>
        {
            var d = ctx.painter2D;
            var rnd = new System.Random(seed);
            float k = size / 21f;
            float J() => ((float)rnd.NextDouble() - 0.5f) * 0.9f;
            Vector2 P(float x, float y) => new Vector2(size / 2f + (x + J()) * k, size / 2f + (y + J()) * k);
            d.strokeColor = pen; d.lineWidth = Mathf.Lerp(1.5f, 2.4f, size / 90f); d.lineCap = LineCap.Round; d.lineJoin = LineJoin.Round;
            foreach (var (radius, pts) in strokes)
            {
                d.BeginPath();
                if (radius > 0f)
                    for (int i = 0; i <= 14; i++)   // goes round a bit too far, like a real pen
                    {
                        float a = i * Mathf.PI * 2f / 13f - 1.2f, r = radius + J() * Mathf.Min(0.6f, radius * 0.3f);
                        var v = new Vector2(size / 2f + (pts[0] + Mathf.Cos(a) * r) * k, size / 2f + (pts[1] + Mathf.Sin(a) * r) * k);
                        if (i == 0) d.MoveTo(v); else d.LineTo(v);
                    }
                else
                    for (int i = 0; i + 1 < pts.Length; i += 2) { var v = P(pts[i], pts[i + 1]); if (i == 0) d.MoveTo(v); else d.LineTo(v); }
                d.Stroke();
            }
        };
        return el;
    }

    /// <summary>The ring of somebody's coffee.</summary>
    internal static VisualElement CoffeeRing(int seed)
    {
        var el = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, width = 110f, height = 110f } };
        el.generateVisualContent += ctx =>
        {
            var d = ctx.painter2D;
            float from = seed % 360;
            d.strokeColor = new Color(0.45f, 0.27f, 0.10f, 0.22f); d.lineWidth = 6f;
            d.BeginPath(); d.Arc(new Vector2(55f, 55f), 46f, from, from + 310f); d.Stroke();
            d.strokeColor = new Color(0.45f, 0.27f, 0.10f, 0.28f); d.lineWidth = 1.5f;
            d.BeginPath(); d.Arc(new Vector2(55f, 55f), 49f, from + 20f, from + 250f); d.Stroke();
        };
        return el;
    }

    internal static readonly Color[] Pens = { new Color(0.10f, 0.22f, 0.62f), new Color(0.13f, 0.13f, 0.16f), new Color(0.66f, 0.12f, 0.12f), new Color(0.34f, 0.35f, 0.38f), new Color(0.08f, 0.40f, 0.24f) };

    internal static void Put(VisualElement p, VisualElement el, float left, float top, float turn)
    { el.style.left = left; el.style.top = top; el.style.rotate = new Rotate(turn); p.Add(el); }

    internal static Label Hand(string s, int size, Color c)
    {
        var l = Text(s, size, c);
        s_hand ??= Resources.Load<Font>("Resource_Fonts/Grandstander-Medium");
        if (s_hand != null) { l.style.unityFont = s_hand; l.style.unityFontDefinition = FontDefinition.FromFont(s_hand); }
        return l;
    }

    private static void Fill(VisualElement p, SurveyForm f, int index, int count)
    {
        p.Clear();
        int seed = SurveyDoodles.Seed(f), mood = SurveyDoodles.Mood(f);
        var rnd = new System.Random(seed);
        float N(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        var pen = Pens[rnd.Next(Pens.Length)];
        bool scared = Array.IndexOf(SurveyLines.Scared, f.comment) >= 0;   // these people draw nothing and do not dare to crease it
        p.userData = new Crumple { seed = seed, rough = scared ? 0.15f : mood < 0 ? N(0.75f, 1f) : mood > 0 ? N(0.3f, 0.5f) : N(0.5f, 0.75f) };
        p.MarkDirtyRepaint();
        if (!scared && rnd.Next(4) == 0) Put(p, CoffeeRing(seed), N(20f, 280f), N(90f, 400f), 0f);
        if (!scared)
        {
            var big = SurveyDoodles.Pick(mood, rnd); var small = SurveyDoodles.Pick(mood, rnd, big); var third = SurveyDoodles.Pick(mood, rnd, big, small);
            if (rnd.Next(10) < 8) Put(p, Doodle(big, 62f, pen, seed), 346f, 10f, N(-12f, 12f));             // beside the title
            if (rnd.Next(10) < 7) Put(p, Doodle(small, 34f, pen, seed + 1), 7f, N(110f, 300f), N(-18f, 18f));   // left margin
            if (rnd.Next(10) < 5) Put(p, Doodle(third, 32f, pen, seed + 2), 8f, N(360f, 470f), N(-18f, 18f));
        }
        int scribble = scared || rnd.Next(10) < 3 ? -1 : new[] { 0, 1, 4 }[rnd.Next(3)];   // the short questions have room behind them
        p.Add(Text("ASSOCIATE INSIGHT SURVEY", 19, Pencil, true));
        p.Add(Text("Your answers are anonymous. We mean it this time.", 11, new Color(0.40f, 0.42f, 0.48f)));
        var head = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 12f } };
        head.Add(new VisualElement { style = { flexGrow = 1f } });
        foreach (var h in new[] { "Agree", "Not sure", "Disagree" })
        {
            var l = Text(h, 11, Pencil, true); l.style.width = 54f; l.style.flexShrink = 0f; l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.whiteSpace = WhiteSpace.NoWrap;
            head.Add(l);
        }
        p.Add(head);
        for (int q = 0; q < 5; q++)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, height = 44f, borderBottomWidth = 1f, borderBottomColor = new Color(0.82f, 0.79f, 0.70f) } };
            var l = Text($"{q + 1}. {SurveyRules.Questions[q]}", 15, Pencil); l.style.flexGrow = 1f; l.style.flexShrink = 1f; l.style.flexBasis = 0f;
            row.Add(l);
            if (q == scribble)
            {
                var words = SurveyDoodles.Scribbles[f.answers[q]];
                var h = Hand(words[rnd.Next(words.Length)], 15, pen);
                h.style.position = Position.Absolute; h.style.left = 134f; h.style.top = 9f; h.style.whiteSpace = WhiteSpace.NoWrap; h.style.rotate = new Rotate(N(-12f, -4f));
                row.Add(h);
            }
            for (int a = 2; a >= 0; a--) row.Add(Tick(f.answers[q] == a, index * 17 + q * 5 + a, pen));
            p.Add(row);
        }
        var c = Text("Anything else you would like to say?", 14, Pencil, true); c.style.marginTop = 14f;
        p.Add(c);
        var area = new VisualElement { style = { flexGrow = 1f, marginTop = 4f, overflow = Overflow.Hidden } };
        area.generateVisualContent += ctx =>
        {
            var d = ctx.painter2D; d.strokeColor = Lines; d.lineWidth = 1f;
            for (float y = 27f; y < area.contentRect.height; y += 27f) { d.BeginPath(); d.MoveTo(new Vector2(0f, y)); d.LineTo(new Vector2(area.contentRect.width, y)); d.Stroke(); }
        };
        area.Add(Hand("<line-height=27px>" + f.comment, 20, pen));   // sits on the ruled lines
        p.Add(area);
        var foot = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.FlexEnd } };
        foot.Add(f.solved ? Hand("Written by " + f.solvedName, 17, new Color(0.70f, 0.14f, 0.12f)) : Text("Name: do not write your name", 13, new Color(0.40f, 0.42f, 0.48f)));
        foot.Add(Text($"Form {index + 1} of {count}", 13, new Color(0.40f, 0.42f, 0.48f)));
        p.Add(foot);
    }

    /// <summary>A printed box, and the wobbly X somebody put in it.</summary>
    private static VisualElement Tick(bool on, int seed, Color pen)
    {
        var cell = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 54f, height = 40f, flexShrink = 0f } };
        cell.generateVisualContent += ctx =>
        {
            var d = ctx.painter2D;
            var m = cell.contentRect.center;
            d.strokeColor = Pencil; d.lineWidth = 1.5f;
            d.BeginPath(); d.MoveTo(m + new Vector2(-9f, -9f)); d.LineTo(m + new Vector2(9f, -9f)); d.LineTo(m + new Vector2(9f, 9f)); d.LineTo(m + new Vector2(-9f, 9f)); d.ClosePath(); d.Stroke();
            if (!on) return;
            var rnd = new System.Random(seed);
            float J() => (float)rnd.NextDouble() * 5f - 2.5f;
            d.strokeColor = pen; d.lineWidth = 3.2f; d.lineCap = LineCap.Round;
            d.BeginPath(); d.MoveTo(m + new Vector2(-12f + J(), -11f + J())); d.QuadraticCurveTo(m + new Vector2(J(), J()), m + new Vector2(12f + J(), 12f + J())); d.Stroke();
            d.BeginPath(); d.MoveTo(m + new Vector2(12f + J(), -13f + J())); d.QuadraticCurveTo(m + new Vector2(J(), J()), m + new Vector2(-11f + J(), 12f + J())); d.Stroke();
        };
        return cell;
    }

    private static VisualElement Stars(float stars)
    {
        var el = new VisualElement { style = { width = 130f, height = 26f, flexShrink = 0f } };
        el.generateVisualContent += ctx =>
        {
            var d = ctx.painter2D;
            for (int i = 0; i < 5; i++)
            {
                var c = new Vector2(13f + i * 26f, 13f);
                Star(d, c, new Color(1f, 1f, 1f, 0.16f), 10);
                float part = stars - i;
                if (part >= 0.75f) Star(d, c, Gold, 10); else if (part >= 0.25f) Star(d, c, Gold, 5);
            }
        };
        return el;
    }

    /// <summary>points 10 = the whole star, 5 = its left half.</summary>
    private static void Star(Painter2D d, Vector2 c, Color color, int points)
    {
        d.fillColor = color;
        d.BeginPath();
        for (int i = 0; i <= points; i++)
        {
            float a = -Mathf.PI / 2f - i * Mathf.PI / 5f, r = i % 2 == 0 ? 11.5f : 4.8f;
            var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            if (i == 0) d.MoveTo(p); else d.LineTo(p);
        }
        d.ClosePath(); d.Fill();
    }

    private void Para(string s, int size, Color c) { var l = Text(s, size, c); l.style.marginTop = 8f; _card.Add(l); }
    private static void Click() => AudioManager.Play("UIClick");
}
