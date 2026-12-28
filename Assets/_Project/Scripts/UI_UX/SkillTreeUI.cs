using System;
using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Hud;
using GameCore.Services;
using UnityEngine;
using UnityEngine.UIElements;
using static JobTalkUI;

/// <summary>
/// Staff > Skills (2026-12-25): one person, their trees and their free points. Yellow line = what opens what: a skill has to be full before the one below it opens.
/// Points placed here are kept only with SUBMIT. BANK 'EM, the X and every other way out give them back, for everybody looked at since the window opened. The game keeps running behind it.
/// </summary>
public class SkillTreeUI : MonoBehaviour, IUIPanel
{
    private const float Icon = 66f, LineTall = 44f;
    private static readonly Color Gold = new Color32(244, 200, 70, 255), Lit = new Color32(255, 210, 60, 255), Unlit = new Color32(141, 120, 54, 255), Dark = new Color32(17, 26, 36, 255);

    private static SkillTreeUI s_instance;
    private static readonly Dictionary<string, Texture2D> s_icons = new();
    private UIDocument _doc;
    private VisualElement _card, _body, _points;
    private EmployeeRecord _r;
    private SkillTree _tree;
    private Skill _sel;
    private readonly Dictionary<EmployeeRecord, List<SkillRank>> _before = new();   // what each person looked at had learned before this window; gone = submitted
    private string _filling, _sure;                          // the skill whose line lights up now; the button that asks "sure?"
    private float _tick;
    private bool _closing;                                  // SUBMIT was pressed: the slam is playing
    private AudioSource _audio;
    private int _shownXp = -1, _shownLevel;
    private string _shownWho;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_icons.Clear(); }

    public static bool Shown => s_instance != null && s_instance._card != null;
    /// <summary>The strip with the free points: the level-up show throws the new one in here.</summary>
    public static VisualElement PointsBar => Shown ? s_instance._points : null;
    public static VisualElement Window => Shown ? s_instance._card : null;

    public static void Toggle()
    {
        if (Shown) { s_instance.Hide(); return; }
        var who = People().OrderByDescending(p => GrowthService.PointsLeft(p.Record) > 0).ThenBy(p => p.Record.employeeName).FirstOrDefault();
        if (who == null) { UIToast.Show("Nobody works here yet. Hire somebody: Staff > Hiring."); return; }
        Open(who.Record);
    }

    public static void Open(EmployeeRecord r)
    {
        if (r == null) return;
        if (s_instance == null)
        {
            var go = new GameObject("[SkillTreeUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<SkillTreeUI>();
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 2f;
            go.SetActive(true);
        }
        if (s_instance._closing) s_instance.Hide();
        s_instance.Person(r);
        s_instance.Show();
    }

    public static void Close() { if (Shown) s_instance.Hide(); }

    /// <summary>People with points nobody has spent yet (the number on the dock).</summary>
    public static int Waiting() => GrowthService.Active ? People().Count(p => GrowthService.PointsLeft(p.Record) > 0) : 0;

    private static IEnumerable<EmployeeIdentity> People() => EmployeeRegistry.Instance == null ? Enumerable.Empty<EmployeeIdentity>()
        : EmployeeRegistry.Instance.All.Where(e => e != null && e.Record != null && !e.SystemManaged && e.Record.role != EmployeeRole.TruckDriver);

    public static Texture2D IconOf(string name)
    {
        if (!s_icons.TryGetValue(name, out var t) || t == null) s_icons[name] = t = Resources.Load<Texture2D>("Skills/icon_" + name);
        return t;
    }

    /// <summary>The coloured tile with the white picture.</summary>
    public static VisualElement Tile(Skill s, float size, bool dull = false)
    {
        var e = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = size, height = size, flexShrink = 0f, alignItems = Align.Center, justifyContent = Justify.Center } };
        var c = dull ? Color.Lerp(s.tree.color, new Color(0.13f, 0.18f, 0.24f), 0.62f) : s.tree.color;
        e.style.backgroundColor = Color.Lerp(c, Color.black, 0.22f);
        Box(e, dull ? Color.Lerp(s.tree.color, Color.black, 0.45f) : Color.Lerp(s.tree.color, Color.white, 0.25f), size > 40f ? 3f : 2f, size * 0.18f);
        e.Add(new VisualElement { pickingMode = PickingMode.Ignore, style = { width = size * 0.64f, height = size * 0.64f, backgroundImage = IconOf(s.icon), unityBackgroundImageTintColor = new Color(1f, 1f, 1f, dull ? 0.55f : 1f) } });
        return e;
    }

    /// <summary>Small tiles of everything somebody has learned, for the cards. Empty for a beginner.</summary>
    public static VisualElement Learned(EmployeeRecord r, float size)
    {
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, flexShrink = 0f } };
        foreach (var k in GrowthService.Of(r).skills)
        {
            var s = SkillBook.Get(k.id);
            if (s == null) continue;
            var t = Tile(s, size); t.pickingMode = PickingMode.Position; t.style.marginRight = 4f; t.style.marginTop = 4f;
            RuntimeTooltip.Attach(t, $"{s.name} {k.n} of {s.max}: {SkillBook.Describe(s, k.n)}");
            row.Add(t);
        }
        return row;
    }

    public static string ButtonText(EmployeeRecord r) { int n = GrowthService.PointsLeft(r); return n == 0 ? "Skills" : n == 1 ? "Skills: 1 point!" : $"Skills: {n} points!"; }

    /// <summary>"Skills" on a card, gold when there are points to spend.</summary>
    public static Button OpenButton(EmployeeRecord r)
    {
        bool some = GrowthService.PointsLeft(r) > 0;
        var b = Btn(ButtonText(r), some ? Gold : Btns, () => { Click(); Open(r); });
        if (some) b.style.color = new Color(0.17f, 0.13f, 0f);
        b.style.height = 32f; ReadableFont.Apply(b, true, 15);
        return b;
    }
    private static readonly Color Btns = new Color32(36, 66, 90, 255);

    // ── the window ────────────────────────────────────────────────────────────────────────────────────────

    public bool IsOpen => _card != null;

    public void Show()
    {
        if (IsOpen) { Draw(); return; }
        var root = _doc.rootVisualElement;
        Center(root);
        root.style.paddingTop = 96f;
        _card = Card("skills", 1200f);
        root.Add(_card);
        Fit(root); root.UnregisterCallback<GeometryChangedEvent>(Resized); root.RegisterCallback<GeometryChangedEvent>(Resized);
        _card.Add(TitleRow("Skills", Hide));
        _card.Add(_body = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 10f, flexShrink = 0f } });
        Draw();
        UIKeyBindingManager.Instance?.RegisterAuxiliary(this);
    }

    private void Resized(GeometryChangedEvent _) => Fit(_doc.rootVisualElement);
    /// <summary>On a narrow (4:3) screen: a little smaller and further left, so the alert cards do not lie on the X.</summary>
    private void Fit(VisualElement root)
    {
        float w = root.resolvedStyle.width;
        if (_card == null || float.IsNaN(w) || w < 100f) return;
        float card = Mathf.Clamp(w - 480f, 1040f, 1200f);
        _card.style.width = card;
        _card.style.marginRight = Mathf.Max(0f, 2f * (380f - (w - card) * 0.5f));
    }

    /// <summary>Keeps the points placed since the window opened, slams the window down with the new skills in gold, then closes.</summary>
    private void Submit()
    {
        if (_closing) return;
        var then = new EmployeeGrowth { skills = _before[_r] };
        bool New(Skill s) => SkillBook.Rank(_r.growth, s.id) > SkillBook.Rank(then, s.id);
        if (!_tree.skills.Any(New)) { var other = SkillBook.For(_r.role).FirstOrDefault(t => t.skills.Any(New)); if (other != null) { _tree = other; _sel = other.skills.First(New); Draw(); } }
        var chosen = _tree.skills.Where(New).ToList();
        _before.Clear();   // from here on the points are spent, however the window goes away
        _closing = true;
        var card = _card;
        card.Add(new VisualElement { style = { position = Position.Absolute, left = 0f, right = 0f, top = 0f, bottom = 0f } });   // no more clicks
        const float Hit = 0.22f;   // share of the time in which it lifts and comes down
        bool hit = false;
        card.experimental.animation.Start(0f, 1f, 600, (e, t) =>
        {
            float size, down = 0f;
            if (t < Hit) { float k = t / Hit; size = k < 0.6f ? Mathf.Lerp(1f, 1.07f, k / 0.6f) : Mathf.Lerp(1.07f, 0.96f, (k - 0.6f) / 0.4f); }
            else
            {
                if (!hit) { hit = true; Slam(); foreach (var s in chosen) Shine(s); }
                float k = (t - Hit) / (1f - Hit), swing = Mathf.Cos(k * Mathf.PI * 5f) * (1f - k) * (1f - k);
                size = 1f - 0.04f * swing; down = 16f * swing;
            }
            e.style.scale = new Scale(new Vector3(size, size, 1f));
            e.style.translate = new Translate(0f, down);
        });
        card.schedule.Execute(() => { if (_card == card) Hide(); }).StartingIn(1050);
    }

    private void Slam()
    {
        if (!HudFx.SoundsOn) return;
        if (_audio == null) { _audio = gameObject.AddComponent<AudioSource>(); _audio.playOnAwake = false; _audio.spatialBlend = 0f; }
        foreach (var (clip, loud) in new[] { ("ThudHeavy1", 1f), ("ThudMetal1", 0.5f) }) { var c = Resources.Load<AudioClip>("Placement/" + clip); if (c != null) _audio.PlayOneShot(c, loud * AudioManager.GameVolumeLevel); }
    }

    /// <summary>A chosen skill in gold for a moment.</summary>
    private void Shine(Skill s)
    {
        var node = _body.Q("node_" + s.id); var tile = _body.Q("tile_" + s.id);
        if (node == null || tile == null) return;
        Color plain = Color.Lerp(s.tree.color, Color.black, 0.22f);
        Box(tile, new Color32(255, 240, 170, 255), 4f, Icon * 0.18f); Box(node, Gold, 2f, 12f);
        HudFx.Pop(tile, 1.3f, 420);
        node.experimental.animation.Start(0f, 1f, 800, (e, t) =>
        {
            float k = t < 0.5f ? 1f : 1f - (t - 0.5f) / 0.5f;
            e.style.backgroundColor = new Color(Gold.r, Gold.g, Gold.b, 0.5f * k);
            tile.style.backgroundColor = Color.Lerp(plain, Gold, k);
        });
    }

    /// <summary>Closes. Points that were not submitted go back into the bank.</summary>
    public void Hide()
    {
        if (!IsOpen) return;
        foreach (var p in _before) SkillBook.Restore(GrowthService.Of(p.Key), p.Value);
        _card.RemoveFromHierarchy();
        _closing = false; _card = _body = _points = null; _r = null; _before.Clear();
    }

    private void Update()
    {
        if (_card == null) return;
        if (UIModalGuard.IsBlockingWorld) { Hide(); return; }
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.5f;
        var e = EmployeeRegistry.Instance != null && _r != null ? EmployeeRegistry.Instance.GetByGuid(_r.employeeGuid) : null;
        if (e == null || e.Record != _r) { Hide(); return; }   // let go, or another game was loaded
        if (_closing) return;   // a redraw would wipe the gold
        if (_shownXp != _r.growth.xp || _shownLevel != _r.skillLevel || _shownWho != TraitUI.Key(_r)) Draw();
    }

    private void Person(EmployeeRecord r)
    {
        _r = r; _sure = null; _filling = null;
        if (!_before.ContainsKey(r)) _before[r] = SkillBook.Copy(GrowthService.Of(r));
        var trees = SkillBook.For(r.role);
        _tree = trees[trees.Count - 1];
        _sel = _tree.skills[0];
    }

    private void Step(int by)
    {
        var all = People().OrderBy(p => p.Record.employeeName).ToList();
        if (all.Count == 0) return;
        int i = all.FindIndex(p => p.Record == _r);
        Click(); Person(all[((i + by) % all.Count + all.Count) % all.Count].Record); Draw();
    }

    private bool CanTakeBack(Skill s)
    {
        int then = 0; foreach (var b in _before[_r]) if (b.id == s.id) then = b.n;
        var under = SkillBook.Below(s);
        return SkillBook.Rank(_r.growth, s.id) > then && (under == null || SkillBook.Rank(_r.growth, under.id) == 0);
    }

    private void Spend(Skill s)
    {
        _sel = s;
        if (!SkillBook.Spend(_r.growth, _r.skillLevel, s.id)) { Draw(); return; }
        var under = SkillBook.Below(s);
        bool full = SkillBook.Rank(_r.growth, s.id) >= s.max;
        _filling = full && under != null ? under.id : null;
        HudFx.Sound("UIClick");
        Draw();
        HudFx.Pop(_body.Q("tile_" + s.id), 1.45f, 380);
    }

    private void Back(Skill s)
    {
        _sel = s;
        if (CanTakeBack(s) && SkillBook.TakeBack(_r.growth, s.id)) HudFx.Sound("UI_Close");
        Draw();
    }

    private void Draw()
    {
        if (_card == null) return;
        _shownXp = _r.growth.xp; _shownLevel = _r.skillLevel; _shownWho = TraitUI.Key(_r);
        _body.Clear();
        _body.Add(Left());
        _body.Add(Middle());
        _body.Add(Right());
        _filling = null;
    }

    private static VisualElement Side(float width)
    {
        var e = new VisualElement { style = { width = width, flexShrink = 0f, backgroundColor = Dark, paddingLeft = 14f, paddingRight = 14f, paddingTop = 14f, paddingBottom = 14f } };
        Box(e, new Color(1f, 1f, 1f, 0.06f), 1f, 8f);
        return e;
    }

    private VisualElement Left()
    {
        var e = Side(226f);
        var role = RoleColors.For(_r.role);
        var pic = new VisualElement { style = { height = 190f, flexShrink = 0f, backgroundColor = new Color(0f, 0f, 0f, 0.3f), backgroundSize = new BackgroundSize(BackgroundSizeType.Cover) } };
        pic.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top);
        var face = EmployeePhotoBooth.ResolveDisplaySprite(_r);
        if (face != null) pic.style.backgroundImage = new StyleBackground(face);
        Box(pic, role, 3f, 10f);
        e.Add(pic);
        var name = Text(_r.employeeName, 19, Ink, true); name.style.marginTop = 8f; e.Add(name);
        e.Add(Text(_r.role.DisplayName(), 15, RoleColors.Light(_r.role), true));
        var lv = Text($"Level {_r.skillLevel}", 24, Gold, true); lv.style.marginTop = 6f; e.Add(lv);
        e.Add(XpBar(_r, 14f));
        e.Add(Text(XpText(_r), 14, Dim));
        var trees = SkillBook.For(_r.role);
        foreach (var t in trees)
        {
            int n = t.skills.Sum(s => SkillBook.Rank(_r.growth, s.id));
            var tab = Btn($"{t.name} ({n})", t == _tree ? new Color32(92, 155, 196, 255) : Btns, () => { Click(); _tree = t; _sel = t.skills[0]; Draw(); });
            tab.style.unityTextAlign = TextAnchor.MiddleLeft; tab.style.height = 38f; ReadableFont.Apply(tab, true, 14); tab.style.paddingLeft = 10f; tab.style.paddingRight = 4f;
            e.Add(tab);
        }
        var who = TraitUI.Row(_r, 34f); who.style.marginTop = 8f; e.Add(who);
        if (TraitWheel.Waiting(_r) > 0)
        {
            var r = _r;
            var spin = Btn("Spin the wheel!", Gold, () => { Click(); TraitWheelUI.Open(r); });
            spin.style.color = new Color(0.17f, 0.13f, 0f); spin.style.height = 38f; ReadableFont.Apply(spin, true, 15);
            e.Add(spin);
        }
        e.Add(new VisualElement { style = { flexGrow = 1f, minHeight = 10f } });
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexShrink = 0f } };
        foreach (var (word, by) in new[] { ("Previous", -1), ("Next", 1) })
        {
            var b = Btn(word, Btns, () => Step(by)); b.style.flexGrow = 1f; b.style.flexBasis = 0f; b.style.height = 34f; b.style.marginRight = by < 0 ? 6f : 0f; ReadableFont.Apply(b, true, 14);
            row.Add(b);
        }
        e.Add(row);
        return e;
    }

    public static VisualElement XpBar(EmployeeRecord r, float height)
    {
        var bar = new VisualElement { style = { height = height, flexShrink = 0f, backgroundColor = new Color(0f, 0f, 0f, 0.5f), marginTop = 4f, marginBottom = 4f, overflow = Overflow.Hidden } };
        Box(bar, Color.clear, 0f, height * 0.5f);
        var fill = new VisualElement { style = { height = Length.Percent(100f), width = Length.Percent(GrowthService.Progress(r) * 100f), backgroundColor = Gold } };
        Box(fill, Color.clear, 0f, height * 0.5f);
        bar.Add(fill);
        return bar;
    }

    public static string XpText(EmployeeRecord r) => r.skillLevel >= GrowthRules.Top ? "The top. Nobody is better." : $"{GrowthService.Of(r).xp} of {GrowthRules.Need(r.skillLevel)} to level {r.skillLevel + 1}";

    private VisualElement Middle()
    {
        var e = new VisualElement { style = { flexGrow = 1f, flexShrink = 1f, flexBasis = 0f, marginLeft = 10f, marginRight = 10f, backgroundColor = Color.Lerp(new Color32(23, 33, 44, 255), _tree.color, 0.06f), paddingBottom = 14f } };
        Box(e, new Color(1f, 1f, 1f, 0.06f), 1f, 8f);
        _points = new VisualElement { name = "points", style = { height = 60f, flexShrink = 0f, flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.Center, backgroundColor = new Color(0f, 0f, 0f, 0.28f), marginBottom = 14f } };
        int left = GrowthService.PointsLeft(_r);
        for (int i = 0; i < Mathf.Min(left, 8); i++) _points.Add(new SkillOrb { style = { width = 34f, height = 34f, marginRight = 6f } });
        var words = Text(left == 0 ? _r.skillLevel <= 1 ? "The first skill point comes at level 2" : "No skill points left" : left == 1 ? "1 skill point to spend" : $"{left} skill points to spend", 18, left == 0 ? Dim : Ink, true);
        words.style.marginLeft = 6f;
        _points.Add(words);
        e.Add(_points);
        var cols = new VisualElement { style = { flexDirection = FlexDirection.Row, paddingLeft = 18f, paddingRight = 10f } };
        for (int c = 0; c < _tree.columns; c++)
        {
            var col = new VisualElement { style = { flexGrow = 1f, flexBasis = 0f, flexShrink = 1f } };
            for (var s = _tree.skills[c]; s != null; s = SkillBook.Below(s))
            {
                if (SkillBook.Above(s) != null)
                {
                    var line = new SkillLine(SkillBook.IsOpen(_r.growth, s), s.id == _filling) { style = { width = Icon, height = LineTall, marginLeft = 4f, flexShrink = 0f } };
                    if (s.id == _filling) { string id = s.id; line.OnFull = () => HudFx.Pop(_body?.Q("tile_" + id), 1.25f, 320); }
                    col.Add(line);
                }
                col.Add(Node(s));
            }
            cols.Add(col);
        }
        e.Add(cols);
        e.Add(new VisualElement { style = { flexGrow = 1f } });
        var foot = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 18f, paddingRight = 14f, marginTop = 12f } };
        var hint = Text("Fill a skill to light the yellow line and open the next one. Right-click takes a point back. Nothing is final until you press SUBMIT.", 14, Dim);
        hint.style.flexShrink = 1f; hint.style.flexGrow = 1f; hint.style.flexBasis = 0f; hint.style.marginRight = 12f;
        foot.Add(hint);
        if (SkillBook.Spent(_r.growth) > 0)
        {
            bool sure = _sure == _r.employeeGuid;
            var again = Btn(sure ? "Really? All points back" : $"Start over, ${GrowthRules.RetrainCost:N0}", sure ? Bad : Btns, () =>
            {
                Click();
                if (!sure) { _sure = _r.employeeGuid; Draw(); return; }
                _sure = null;
                if (GrowthService.Retrain(_r)) { _before[_r].Clear(); HudFx.Sound("UI_Open"); } else UIToast.Show("Not enough money for that.");
                Draw();
            });
            again.style.marginTop = 0f; again.style.height = 38f; again.style.width = 200f; ReadableFont.Apply(again, true, 14);
            foot.Add(again);
        }
        e.Add(foot);
        return e;
    }

    private VisualElement Node(Skill s)
    {
        int n = SkillBook.Rank(_r.growth, s.id);
        bool open = SkillBook.IsOpen(_r.growth, s) && !s.later, full = n >= s.max;
        var node = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexShrink = 0f, paddingTop = 4f, paddingBottom = 4f, paddingLeft = 4f, paddingRight = 4f } };
        Box(node, s == _sel ? new Color(1f, 1f, 1f, 0.55f) : Color.clear, 2f, 12f);
        node.style.marginLeft = -2f;
        node.name = "node_" + s.id;
        node.RegisterCallback<PointerEnterEvent>(_ => node.style.backgroundColor = new Color(1f, 1f, 1f, 0.07f));
        node.RegisterCallback<PointerLeaveEvent>(_ => node.style.backgroundColor = Color.clear);
        node.RegisterCallback<PointerDownEvent>(ev =>
        {
            ev.StopPropagation();
            if (ev.button == 1) Back(s);
            else if (ev.button == 0) { if (ev.clickCount >= 2) Spend(s); else if (_sel != s) { Click(); _sel = s; Draw(); } }
        });
        var tile = Tile(s, Icon, n == 0);
        tile.name = "tile_" + s.id;
        if (full) Box(tile, Gold, 3f, Icon * 0.18f);
        if (!open) tile.style.opacity = 0.6f;
        var rank = Text(open || n > 0 ? $"{n}/{s.max}" : "", 14, full ? Gold : Ink, true);
        if (open || n > 0)
        {
            rank.style.position = Position.Absolute; rank.style.right = -15f; rank.style.bottom = -11f; rank.style.backgroundColor = (Color)new Color32(12, 19, 27, 255);
            rank.style.paddingLeft = rank.style.paddingRight = 6f; Box(rank, full ? Gold : s.tree.color, 2f, 7f);
            tile.Add(rank);
        }
        node.Add(tile);
        var name = Text(s.name, 15, open ? Ink : Dim, true);
        name.style.marginLeft = 18f; name.style.flexShrink = 1f;
        node.Add(name);
        return node;
    }

    private VisualElement Right()
    {
        var side = new VisualElement { style = { width = 272f, flexShrink = 0f } };
        var e = Side(272f);
        e.style.flexGrow = 1f;
        Box(e, new Color32(0, 162, 200, 255), 3f, 8f);
        side.Add(e);
        var s = _sel; int n = SkillBook.Rank(_r.growth, s.id);
        e.Add(Tile(s, 76f, n == 0));
        var name = Text(s.name, 21, Ink, true); name.style.marginTop = 10f; e.Add(name);
        e.Add(Text($"{n} of {s.max} point{(s.max == 1 ? "" : "s")}", 15, Gold, true));
        void Say(string t, Color c) { var l = Text(t, 16, c); l.style.marginTop = 10f; e.Add(l); }
        if (n > 0) Say("Now: " + SkillBook.Describe(s, n), Ink);
        if (n < s.max) Say((n > 0 ? "Next: " : "First point: ") + SkillBook.Describe(s, n + 1), n > 0 ? Dim : Ink);
        string no = SkillBook.WhyNot(_r.growth, _r.skillLevel, s);
        if (!SkillBook.IsOpen(_r.growth, s)) Say(no, Gold);
        Say(s.joke, Dim);
        e.Add(new VisualElement { style = { flexGrow = 1f, minHeight = 12f } });
        if (CanTakeBack(s)) { var back = Btn("Take the point back", Btns, () => Back(s)); ReadableFont.Apply(back, true, 15); e.Add(back); }
        var put = Btn(no == null ? "Spend 1 point" : n >= s.max ? "Full" : s.later ? "Not available yet" : !SkillBook.IsOpen(_r.growth, s) ? "Locked" : "No points left", no == null ? Gold : Btns, () => Spend(s));
        put.name = "put";
        put.SetEnabled(no == null);
        if (no == null) put.style.color = new Color(0.17f, 0.13f, 0f);
        e.Add(put);
        var bank = Btn("BANK 'EM", new Color32(200, 32, 38, 255), () => { HudFx.Sound("UI_Close"); Hide(); });
        bank.name = "bank"; bank.style.marginTop = 14f;
        RuntimeTooltip.Attach(bank, "Closes without spending. The points stay saved up for later.");
        var ok = Btn("SUBMIT", new Color32(30, 140, 62, 255), Submit);
        ok.name = "submit";
        RuntimeTooltip.Attach(ok, "Keeps the points you placed and closes.");
        foreach (var b in new[] { bank, ok }) { Box(b, Gold, 2f, 6f); b.style.color = Color.white; side.Add(b); }
        return side;
    }

    private static void Click() => AudioManager.Play("UIClick");
}

/// <summary>A skill point: a glowing blue ball.</summary>
public class SkillOrb : VisualElement
{
    public SkillOrb() { pickingMode = PickingMode.Ignore; generateVisualContent += Paint; }

    private void Paint(MeshGenerationContext m)
    {
        var p = m.painter2D; var r = contentRect; var c = r.center; float R = Mathf.Min(r.width, r.height) * 0.5f;
        void Ball(Vector2 at, float rad, Color col) { p.fillColor = col; p.BeginPath(); p.Arc(at, rad, 0f, 360f); p.Fill(); }
        Ball(c, R, new Color(0.37f, 0.82f, 1f, 0.22f)); Ball(c, R * 0.88f, new Color(0.37f, 0.82f, 1f, 0.35f));
        for (int i = 0; i <= 6; i++)
        {
            float t = i / 6f;
            Ball(c + new Vector2(-0.22f, -0.26f) * R * t * 0.9f, R * Mathf.Lerp(0.78f, 0.24f, t), Color.Lerp(new Color32(21, 103, 168, 255), new Color32(190, 242, 255, 255), t * t));
        }
        Ball(c + new Vector2(-0.24f, -0.30f) * R, R * 0.13f, Color.white);
    }
}

/// <summary>The line from a skill to the one below it, with an arrow head: yellow when open, broken and dull when not.</summary>
public class SkillLine : VisualElement
{
    private readonly bool _lit;
    private float _fill;
    public Action OnFull;

    public SkillLine(bool lit, bool grows)
    {
        _lit = lit; _fill = lit && !grows ? 1f : 0f;
        pickingMode = PickingMode.Ignore;
        generateVisualContent += Paint;
        if (lit && grows) RegisterCallback<AttachToPanelEvent>(_ => experimental.animation.Start(0f, 1f, 350, (e, t) => { _fill = t; MarkDirtyRepaint(); }).OnCompleted(() => { _fill = 1f; MarkDirtyRepaint(); OnFull?.Invoke(); }));
    }

    private void Paint(MeshGenerationContext m)
    {
        var p = m.painter2D; float x = contentRect.width * 0.5f, top = 2f, bottom = contentRect.height - 2f, neck = bottom - 11f;
        void Line(float from, float to, float w, Color c) { p.strokeColor = c; p.lineWidth = w; p.BeginPath(); p.MoveTo(new Vector2(x, from)); p.LineTo(new Vector2(x, to)); p.Stroke(); }
        void Head(Color c) { p.fillColor = c; p.BeginPath(); p.MoveTo(new Vector2(x - 11f, neck)); p.LineTo(new Vector2(x + 11f, neck)); p.LineTo(new Vector2(x, bottom)); p.ClosePath(); p.Fill(); }
        if (_fill < 1f)
        {
            var dull = new Color32(141, 120, 54, 255);
            for (float y = top; y < neck; y += 13f) Line(y, Mathf.Min(y + 7f, neck), 8f, dull);
            Head(dull);
        }
        if (!_lit || _fill <= 0f) return;
        var yellow = new Color32(255, 210, 60, 255); float end = Mathf.Lerp(top, neck, _fill);
        Line(top, end, 18f, new Color(1f, 0.82f, 0.24f, 0.18f)); Line(top, end, 8f, yellow);
        if (_fill >= 1f) Head(yellow);
    }
}
