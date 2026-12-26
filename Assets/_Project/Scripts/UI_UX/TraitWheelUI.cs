using System.Collections.Generic;
using GameCore.Hud;
using UnityEngine;
using UnityEngine.UIElements;
using static JobTalkUI;

/// <summary>
/// The bonus wheel (2026-12-26): one trait goes on the table, a strip of tiles runs past and one stops at the mark. The result is already on the person when the strip
/// starts (<see cref="TraitWheel.Spin"/>); this window only shows it. Unscaled time, so it also turns while the game is paused.
/// </summary>
public class TraitWheelUI : MonoBehaviour, IUIPanel
{
    private const float Width = 860f, Cell = 128f, Seconds = 4.6f;
    private const int Cells = 46, Winner = 39;

    private static TraitWheelUI s_instance;
    private UIDocument _doc;
    private AudioSource _audio;
    private VisualElement _card, _strip, _picks, _buttons;
    private Label _won;
    private EmployeeRecord _r;
    private int _table;
    private TraitSlot _old, _new;
    private float _t = -1f, _to;
    private int _passed;
    private bool _over;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    public static bool Shown => s_instance != null && s_instance._card != null;

    /// <summary>What other windows may show while the strip still runs: the trait on the table, not the one that is coming.</summary>
    public static TraitSlot Seen(EmployeeRecord r, TraitSlot t) => s_instance != null && s_instance._t >= 0f && s_instance._r == r && t == s_instance._new ? s_instance._old : t;

    public static void Open(EmployeeRecord r)
    {
        if (r == null || TraitWheel.Waiting(r) <= 0 || Shown) return;
        if (s_instance == null)
        {
            var go = new GameObject("[TraitWheelUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<TraitWheelUI>();
            s_instance._audio = go.AddComponent<AudioSource>();
            s_instance._audio.playOnAwake = false; s_instance._audio.spatialBlend = 0f;
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 3f;
            go.SetActive(true);
        }
        s_instance._r = r;
        s_instance.Show();
    }

    public bool IsOpen => _card != null;

    public void Show()
    {
        if (IsOpen || _r == null) return;
        EmployeeTraits.EnsureTraits(_r);
        _table = Mathf.Max(0, _r.traits.FindIndex(t => !t.good));
        _t = -1f; _over = false;
        var root = _doc.rootVisualElement;
        Center(root);
        _card = Card("trait-wheel", Width);
        root.Add(_card);
        int spins = TraitWheel.Waiting(_r), level = Mathf.Max(TraitRules.SpinEvery, (_r.skillLevel / TraitRules.SpinEvery - spins + 1) * TraitRules.SpinEvery);
        _card.Add(TitleRow($"{_r.employeeName}, level {level} bonus: feeling lucky?", Hide));
        _card.Add(Text("Put one trait on the table and spin. Whatever comes up replaces it. 55% good, 35% bad, 10% rare, and half of the rare ones are bad.", 15, Dim));
        _picks = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginTop = 12f, flexShrink = 0f } };
        _card.Add(_picks);
        var reel = new VisualElement { style = { height = 124f, marginTop = 12f, flexShrink = 0f, overflow = Overflow.Hidden, backgroundColor = (Color)new Color32(10, 16, 23, 255) } };
        Box(reel, TraitUI.RareColor, 3f, 12f);
        _strip = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0f, top = 12f, flexDirection = FlexDirection.Row } };
        reel.Add(_strip);
        var mark = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = Length.Percent(50f), marginLeft = -2f, width = 4f, top = 0f, bottom = 0f, backgroundColor = TraitUI.RareColor } };
        reel.Add(mark);
        _card.Add(reel);
        Fill(null); Place(3f * Cell + Cell * 0.5f);
        _won = Text("", 18, Ink, true); _won.style.marginTop = 10f; _won.style.minHeight = 26f; _won.style.unityTextAlign = TextAnchor.MiddleCenter;
        _card.Add(_won);
        _buttons = new VisualElement { style = { flexDirection = FlexDirection.Row, flexShrink = 0f } };
        _card.Add(_buttons);
        Draw();
        HudFx.Sound("UI_Open");
        UIKeyBindingManager.Instance?.RegisterAuxiliary(this);
    }

    public void Hide()
    {
        if (!IsOpen) return;
        _card.RemoveFromHierarchy();
        _card = _strip = _picks = _buttons = null; _won = null; _r = null; _t = -1f;
        _audio.Stop();
    }

    private void Draw()
    {
        bool turning = _t >= 0f;
        _picks.Clear();
        for (int i = 0; i < _r.traits.Count; i++)
        {
            int k = i; bool on = i == _table;
            var shown = turning && on ? _old : _r.traits[i];   // the new one shows when the wheel has stopped
            var p = TraitUI.Line(shown, 44f, 15, 13);
            p.style.width = 262f; p.style.marginRight = 8f; p.style.marginBottom = 8f; p.style.alignItems = Align.FlexStart;
            p.style.paddingLeft = p.style.paddingRight = p.style.paddingTop = p.style.paddingBottom = 9f;
            p.style.backgroundColor = on && !_over ? new Color(0.23f, 0.21f, 0.13f) : RowBg;
            Box(p, on ? TraitUI.RareColor : new Color(1f, 1f, 1f, 0.12f), 2f, 10f);
            if (on && !_over) { var w = Text("On the table", 13, TraitUI.RareColor, true); p[1].Add(w); }
            p.RegisterCallback<PointerDownEvent>(ev => { if (ev.button != 0 || _t >= 0f || _over || _table == k) return; _table = k; HudFx.Sound("UIClick"); Draw(); });
            _picks.Add(p);
        }
        _buttons.Clear();
        if (turning) { Add("...", Plain, null); return; }
        if (!_over)
        {
            Add($"Spin: {EmployeeTraits.Name(_r.traits[_table])} goes", Good, Go);
            Add("Keep what they have", Plain, Walk);
            return;
        }
        if (TraitWheel.Waiting(_r) > 0) Add("Spin again", Good, () => { var r = _r; Hide(); Open(r); });
        Add("Done", Plain, Hide);
    }

    private void Add(string text, Color c, System.Action click)
    {
        var b = Btn(text, c, click); b.style.flexGrow = 1f; b.style.flexBasis = 0f; b.style.marginRight = 6f; b.SetEnabled(click != null);
        _buttons.Add(b);
    }

    private void Walk()
    {
        TraitWheel.WalkAway(_r);
        _over = true;
        int next = TraitWheel.NextAt(_r.skillLevel);
        _won.text = TraitWheel.Waiting(_r) > 0 || next == 0 ? "Nothing changes." : $"Nothing changes. The next spin comes at level {next}.";
        HudFx.Sound("UI_Close");
        Draw();
    }

    // ── the strip ─────────────────────────────────────────────────────────────────────────────────────────

    private void Go()
    {
        _old = _r.traits[_table];
        var before = new List<TraitSlot>(_r.traits);
        _new = TraitWheel.Spin(_r, _table);
        if (_new == null) return;
        Fill(before);
        _to = Winner * Cell + Random.Range(0.3f, 0.7f) * Cell;
        _t = 0f; _passed = 0; _won.text = "";
        Draw();
    }

    /// <summary>What runs past is drawn from the same wheel, so the strip does not lie about the odds.</summary>
    private void Fill(List<TraitSlot> before)
    {
        _strip.Clear();
        var from = before ?? _r.traits;
        for (int i = 0; i < Cells; i++)
        {
            var t = before != null && i == Winner ? _new : TraitRules.Spin(from, _table, () => Random.value);
            var c = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = Cell, flexShrink = 0f, alignItems = Align.Center } };
            c.Add(TraitUI.Tile(t, 58f));
            var n = Text(EmployeeTraits.Name(t), 13, Ink); n.style.unityTextAlign = TextAnchor.UpperCenter; n.style.marginTop = 4f; n.style.width = Cell - 10f;
            c.Add(n);
            _strip.Add(c);
        }
    }

    private void Place(float at) => _strip.style.translate = new Translate((Width - 40f - 4f - 6f) * 0.5f - at, 0f);

    private void Update()
    {
        if (_card == null) return;
        var e = EmployeeRegistry.Instance != null && _r != null ? EmployeeRegistry.Instance.GetByGuid(_r.employeeGuid) : null;
        if (UIModalGuard.IsBlockingWorld || e == null || e.Record != _r) { Hide(); return; }   // pause menu, let go, or another game was loaded
        if (_t < 0f) return;
        _t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(_t / Seconds), 3.4f), at = Mathf.Lerp(1.5f * Cell, _to, k);
        Place(at);
        int cell = Mathf.FloorToInt(at / Cell);
        if (cell != _passed) { _passed = cell; Play("WheelTick", 0.55f); }
        if (_t < Seconds + 0.25f) return;
        _t = -1f; _over = true;
        bool rare = TraitRules.Rare(_new.pair);
        _won.text = $"{EmployeeTraits.Name(_old)} is gone. {First()} is now {EmployeeTraits.Name(_new)}{(rare ? ", and that is a rare one" : "")}.";
        _won.style.color = Color.Lerp(_new.good ? TraitUI.GoodColor : TraitUI.BadColor, Color.white, 0.3f);
        Play(_new.good ? "WheelGood" : "WheelBad", 0.8f);
        Draw();
        HudFx.Pop(_strip[Winner][0], 1.35f, 420);
        HudFx.Pop(_picks[_table], 1.08f, 380);
        SystemsLogWindow.Log($"{_r.employeeName} spun the wheel: {EmployeeTraits.Name(_old)} is gone, {EmployeeTraits.Name(_new)} is here.");
    }

    private string First() { int i = _r.employeeName.IndexOf(' '); return i < 0 ? _r.employeeName : _r.employeeName.Substring(0, i); }

    private void Play(string clip, float loud) { var c = HudFx.SoundsOn ? Resources.Load<AudioClip>("Skills/" + clip) : null; if (c != null) _audio.PlayOneShot(c, loud * AudioManager.GameVolumeLevel); }
}
