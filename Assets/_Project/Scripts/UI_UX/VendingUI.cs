using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static JobTalkUI;

/// <summary>Staff > Vending, or a click on a machine (2026-12-24): what is in it, what it earns, what the crew thinks, and ordering what goes in next.
/// Own UIDocument above the HUD windows, registered as an auxiliary panel so Esc and Tab close it.</summary>
public class VendingUI : MonoBehaviour, IUIPanel
{
    private static readonly Color Amber = new(1f, 0.72f, 0.25f), SlotBg = new(0.09f, 0.12f, 0.17f);
    private static VendingUI s_instance;
    private UIDocument _doc;
    private VisualElement _card;
    private Action _refresh;
    private VendingMachine _machine;
    private int[] _want;
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    public static bool Shown => s_instance != null && s_instance._card != null;
    public static void Toggle() { if (Shown) s_instance.Hide(); else Open(null); }

    public static void Open(VendingMachine m)
    {
        if (s_instance == null)
        {
            var go = new GameObject("[VendingUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<VendingUI>();
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 1f;
            go.SetActive(true);
        }
        s_instance.Pick(m);
    }

    public bool IsOpen => _card != null;
    public void Show() => Pick(null);

    public void Hide()
    {
        if (!IsOpen) return;
        _card.RemoveFromHierarchy();
        _card = null; _refresh = null; _machine = null; _want = null;
    }

    private void Pick(VendingMachine m)
    {
        bool was = IsOpen;
        if (was) _card.RemoveFromHierarchy();
        _machine = m != null && m.State != null ? m : VendingService.Machines.FirstOrDefault();
        _want = _machine != null ? VendingRules.Current(_machine.State) : null;
        Build();
        if (!was) { UIKeyBindingManager.Instance?.RegisterAuxiliary(this); AudioManager.Play("UI_Open"); }
    }

    private void Update()
    {
        if (_card == null) return;
        if (UIModalGuard.IsBlockingWorld) { Hide(); return; }
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.4f;
        if (_want != null && (_machine == null || _machine.State == null || !_machine.isActiveAndEnabled)) { Pick(null); return; }
        _refresh?.Invoke();
    }

    private static VisualElement Line(Justify j = Justify.FlexStart) => new() { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = j, flexShrink = 0f } };

    private void Build()
    {
        _refresh = null;
        var root = _doc.rootVisualElement;
        Center(root);
        root.style.paddingTop = 96f;
        _card = Card("vending", 950f);
        root.Add(_card);
        _card.Add(TitleRow("Vending machine", Hide));
        if (_machine == null)
        {
            _card.Add(Text("There is no vending machine yet. Build > Break room & offices has them. The crew buys from it on their breaks and you keep the profit.", 16, Dim));
            return;
        }

        var all = VendingService.Machines.ToList();
        if (all.Count > 1)
        {
            var tabs = Line(); tabs.style.marginBottom = 4f; tabs.style.flexWrap = Wrap.Wrap;
            for (int i = 0; i < all.Count; i++)
            {
                var m = all[i];
                var b = Btn($"Machine {i + 1}", m == _machine ? Good : Plain, () => { Click(); Pick(m); });
                b.style.height = 32f; b.style.marginRight = 6f; b.style.marginTop = 4f; b.style.width = 118f;
                tabs.Add(b);
            }
            _card.Add(tabs);
        }

        var body = Line(); body.style.alignItems = Align.FlexStart; body.style.marginTop = 8f;
        var slots = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, width = 606f, flexShrink = 0f } };
        for (int i = 0; i < VendingRules.Slots; i++) slots.Add(Slot(i));
        body.Add(slots);
        body.Add(Side());
        _card.Add(body);
        _card.Add(Footer());
        _refresh?.Invoke();
    }

    // ── one slot ──────────────────────────────────────────────────────────────────────────────────────────

    private VisualElement Slot(int i)
    {
        var box = new VisualElement { style = { width = 290f, minHeight = 116f, marginRight = 8f, marginBottom = 8f, paddingLeft = 8f, paddingRight = 8f, paddingTop = 7f, paddingBottom = 7f,
            backgroundColor = SlotBg, flexShrink = 0f } };
        var top = Line();
        var pic = new SnackPicture { style = { width = 52f, height = 60f, flexShrink = 0f, marginRight = 10f } };
        top.Add(pic);
        var words = new VisualElement { style = { flexGrow = 1f, flexShrink = 1f, flexBasis = 0f } };
        var name = Text("", 15, Ink, true); var money = Text("", 13, Dim); var crew = Text("", 13, Dim, true);
        foreach (var l in new[] { name, money, crew }) { l.style.whiteSpace = WhiteSpace.NoWrap; words.Add(l); }
        top.Add(words);
        box.Add(top);

        var low = Line(Justify.SpaceBetween); low.style.marginTop = 6f;
        var prev = Arrow("<", () => Change(i, -1)); var next = Arrow(">", () => Change(i, 1));
        var bar = new VisualElement { style = { flexGrow = 1f, height = 16f, marginLeft = 8f, marginRight = 8f, backgroundColor = new Color(0f, 0f, 0f, 0.45f) } };
        var fill = new VisualElement { style = { height = Length.Percent(100) } };
        var left = Text("", 12, Ink, true);
        left.style.position = Position.Absolute; left.style.left = left.style.right = 0f; left.style.top = -2f; left.style.marginTop = 0f; left.style.unityTextAlign = TextAnchor.MiddleCenter;
        bar.Add(fill); bar.Add(left);
        low.Add(prev); low.Add(bar); low.Add(next);
        box.Add(low);

        _refresh += () =>
        {
            var s = _machine.State; var slot = s.slots[i];
            int id = s.ordered ? s.want[i] : _want[i];
            var p = VendingRules.Find(id);
            bool swap = id != slot.product;
            Color tone = p.Class == VendingClass.Junk ? EmployeeMorale.DownColor : p.Class == VendingClass.Middle ? Amber : EmployeeMorale.UpColor;
            Box(box, swap ? Amber : new Color(tone.r, tone.g, tone.b, 0.45f), 2f, 8f);
            pic.Product = p;
            name.text = p.Name;
            money.text = $"${p.Price}, costs you ${p.Cost}, profit ${p.Profit}";
            int fans = VendingService.FansOf(id);
            crew.text = (p.Class == VendingClass.Junk ? "Junk" : p.Class == VendingClass.Middle ? "Okay" : "They love it") + (fans > 0 ? $" · favorite of {fans}" : "");
            crew.style.color = tone;
            float full = slot.count / (float)VendingRules.PerSlot;
            fill.style.width = Length.Percent(100f * full);
            fill.style.backgroundColor = swap ? new Color(0.35f, 0.38f, 0.44f) : full <= 0.25f ? Bad : Good;
            left.text = swap ? $"now {VendingRules.Find(slot.product).Name}, {slot.count}" : slot.count == 0 ? "sold out" : $"{slot.count} of {VendingRules.PerSlot} left";
            prev.SetEnabled(!s.ordered); next.SetEnabled(!s.ordered);
        };
        return box;
    }

    private static Button Arrow(string s, Action click)
    {
        var b = Btn(s, new Color(0.24f, 0.31f, 0.42f), click);
        b.style.width = 30f; b.style.height = 26f; b.style.marginTop = 0f; b.style.paddingLeft = b.style.paddingRight = 0f;
        return b;
    }

    private void Change(int slot, int by)
    {
        int n = VendingRules.Products.Length;
        _want[slot] = ((_want[slot] + by) % n + n) % n;
        Click(); _refresh?.Invoke();
    }

    private void Set(VendingClass c)
    {
        var ids = VendingRules.Products.Where(p => p.Class == c).Select(p => p.Id).ToArray();
        for (int i = 0; i < _want.Length; i++) _want[i] = ids[i % ids.Length];
        Click(); _refresh?.Invoke();
    }

    // ── the numbers ───────────────────────────────────────────────────────────────────────────────────────

    private VisualElement Side()
    {
        var side = new VisualElement { style = { flexGrow = 1f, flexShrink = 1f, flexBasis = 0f } };
        Label Fact(string what)
        {
            var row = Line(Justify.SpaceBetween);
            row.style.backgroundColor = RowBg; row.style.marginBottom = 3f; row.style.paddingLeft = row.style.paddingRight = 10f; row.style.paddingTop = row.style.paddingBottom = 4f;
            var v = Text("", 15, Ink, true);
            row.Add(Text(what, 14, Dim)); row.Add(v); side.Add(row);
            return v;
        }
        var sold = Fact("Sold today"); var today = Fact("Profit today"); var yesterday = Fact("Yesterday"); var total = Fact("So far"); var mood = Fact("The crew today");
        var ask = Text("", 14, Amber, true); ask.style.marginTop = 6f; side.Add(ask);

        side.Add(Head("Fill it with"));
        var quick = Line();
        foreach (var (label, c, color) in new[] { ("Junk", VendingClass.Junk, Bad), ("Okay", VendingClass.Middle, new Color(0.62f, 0.42f, 0.10f)), ("Good food", VendingClass.Good, Good) })
        {
            var b = Btn(label, color, () => Set(c));
            b.style.height = 34f; b.style.marginTop = 2f; b.style.flexGrow = 1f; b.style.marginRight = 5f; b.style.fontSize = 14f; b.style.paddingLeft = b.style.paddingRight = 4f;
            quick.Add(b);
            _refresh += () => b.SetEnabled(!_machine.State.ordered);
        }
        side.Add(quick);

        _refresh += () =>
        {
            var s = _machine.State;
            sold.text = s.soldToday.ToString(); today.text = $"${s.profitToday:N0}"; yesterday.text = $"${s.profitYesterday:N0}"; total.text = $"${s.profitTotal:N0}";
            float? m = VendingService.MoodToday();
            mood.text = m == null ? "nobody bought yet" : m >= 2f ? "Thrilled" : m >= 0.5f ? "Happy" : m > -0.5f ? "Shrugging" : m > -2f ? "Grumbling" : "Angry";
            mood.style.color = m == null ? Dim : m >= 0.5f ? EmployeeMorale.UpColor : m > -0.5f ? Amber : EmployeeMorale.DownColor;
            var w = VendingService.Wishes().Take(3).Select(x => x.product.Name).ToList();
            ask.text = w.Count == 0 ? "Everybody finds their favorite here." : "They ask for: " + string.Join(", ", w) + ".";
            ask.style.color = w.Count == 0 ? EmployeeMorale.UpColor : Amber;
        };
        return side;
    }

    private static Label Head(string s) { var l = Text(s, 14, Dim, true); l.style.marginTop = 10f; return l; }

    // ── ordering ──────────────────────────────────────────────────────────────────────────────────────────

    private VisualElement Footer()
    {
        var foot = Line(Justify.SpaceBetween);
        foot.style.marginTop = 6f;
        var words = new VisualElement { style = { flexGrow = 1f, flexShrink = 1f, flexBasis = 0f, marginRight = 14f } };
        var state = Text("", 15, Ink, true); var note = Text("", 13, Dim);
        words.Add(state); words.Add(note);
        foot.Add(words);
        var auto = Btn("", Plain, () => { _machine.State.auto = !_machine.State.auto; Click(); _refresh?.Invoke(); });
        auto.style.width = 176f; auto.style.marginTop = 0f; auto.style.marginRight = 8f; auto.style.fontSize = 14f;
        foot.Add(auto);
        var order = Btn("", Good, () => { if (VendingService.Order(_machine, _want)) AudioManager.Play("UI_Buy"); else AudioManager.Play("InvalidPlace"); _refresh?.Invoke(); });
        order.style.width = 150f; order.style.marginTop = 0f;
        foot.Add(order);
        _refresh += () =>
        {
            var s = _machine.State;
            auto.text = s.auto ? "Auto reorder: ON" : "Auto reorder: OFF";
            auto.style.color = s.auto ? EmployeeMorale.UpColor : Ink;
            if (s.ordered)
            {
                bool here = VendingDelivery.Running;
                state.text = here ? "The van is here." : s.due <= GameWeek.NowMinute ? "The van is about to drive in." : $"The van comes around {GameWeek.Clock((int)(s.due % 1440))}.";
                note.text = "Paid already. Amber slots are cleared out and filled with something new.";
                order.text = "Ordered"; order.SetEnabled(false);
                return;
            }
            string no = VendingService.WhyNot(_machine, _want);
            int goods = VendingRules.StockCost(s, _want);
            int items = 0; for (int i = 0; i < VendingRules.Slots; i++) items += VendingRules.Needed(s.slots[i], _want[i]);
            state.text = no ?? $"{items} items for ${goods:N0}" + (VendingService.SharedVisit(_machine) ? ", the van is coming anyway" : $" + ${VendingRules.VisitFee} for the visit");
            state.style.color = no != null ? Amber : Ink;
            note.text = "He comes 1 to 2 hours after you order." + (VendingRules.Current(s).SequenceEqual(_want) ? "" : " What is left in a changed slot is thrown out.");
            order.text = no == null ? $"Order ${VendingService.Cost(_machine, _want):N0}" : "Order"; order.SetEnabled(no == null);
        };
        return foot;
    }

    private static void Click() => AudioManager.Play("UIClick");
}

/// <summary>A small drawing of a product, in the colours it has in the machine.</summary>
public class SnackPicture : VisualElement
{
    private VendingProduct _p;
    public VendingProduct Product { get => _p; set { if (_p == value) return; _p = value; MarkDirtyRepaint(); } }

    public SnackPicture() { pickingMode = PickingMode.Ignore; generateVisualContent += Draw; }

    private void Draw(MeshGenerationContext ctx)
    {
        if (_p == null) return;
        var g = ctx.painter2D; float w = contentRect.width, h = contentRect.height;
        Color a = VendingArt.Hex(_p.Color), b = VendingArt.Hex(_p.Accent);
        void Rect(float x, float y, float rw, float rh, float r, Color c)
        {
            x *= w; y *= h; rw *= w; rh *= h; r = Mathf.Min(r, Mathf.Min(rw, rh) / 2f);
            g.fillColor = c; g.BeginPath();
            g.MoveTo(new Vector2(x + r, y));
            g.ArcTo(new Vector2(x + rw, y), new Vector2(x + rw, y + rh), r); g.ArcTo(new Vector2(x + rw, y + rh), new Vector2(x, y + rh), r);
            g.ArcTo(new Vector2(x, y + rh), new Vector2(x, y), r); g.ArcTo(new Vector2(x, y), new Vector2(x + rw, y), r);
            g.ClosePath(); g.Fill();
        }
        void Dot(float x, float y, float r, Color c) { g.fillColor = c; g.BeginPath(); g.Arc(new Vector2(x * w, y * h), r * w, 0f, 360f); g.Fill(); }
        Color dark = Color.Lerp(a, Color.black, 0.25f), shine = new(1f, 1f, 1f, 0.28f);
        switch (_p.Shape)
        {
            case VendingShape.Bar: Rect(0.26f, 0.05f, 0.48f, 0.90f, 4f, a); Rect(0.26f, 0.34f, 0.48f, 0.32f, 0f, b); Rect(0.31f, 0.09f, 0.07f, 0.82f, 2f, shine); break;
            case VendingShape.Bag: Rect(0.10f, 0.06f, 0.80f, 0.88f, 9f, a); Rect(0.10f, 0.06f, 0.80f, 0.09f, 0f, dark); Rect(0.10f, 0.86f, 0.80f, 0.08f, 0f, dark); Dot(0.5f, 0.52f, 0.25f, b); Rect(0.17f, 0.20f, 0.07f, 0.60f, 2f, shine); break;
            case VendingShape.Can: Rect(0.22f, 0.06f, 0.56f, 0.10f, 3f, new Color(0.78f, 0.80f, 0.84f)); Rect(0.18f, 0.12f, 0.64f, 0.82f, 6f, a); Rect(0.18f, 0.40f, 0.64f, 0.24f, 0f, b); Rect(0.25f, 0.16f, 0.08f, 0.74f, 2f, shine); break;
            case VendingShape.Bottle: Rect(0.38f, 0.02f, 0.24f, 0.09f, 2f, b); Rect(0.40f, 0.10f, 0.20f, 0.18f, 2f, a); Rect(0.25f, 0.24f, 0.50f, 0.72f, 8f, a); Rect(0.25f, 0.46f, 0.50f, 0.26f, 0f, b); Rect(0.31f, 0.30f, 0.07f, 0.60f, 2f, shine); break;
            case VendingShape.Cup: Rect(0.18f, 0.30f, 0.64f, 0.64f, 8f, a); Dot(0.36f, 0.55f, 0.10f, b); Dot(0.62f, 0.68f, 0.11f, Color.Lerp(b, Color.yellow, 0.6f)); Rect(0.12f, 0.20f, 0.76f, 0.12f, 4f, b); Rect(0.24f, 0.36f, 0.06f, 0.50f, 2f, shine); break;
            default: Rect(0.06f, 0.24f, 0.88f, 0.60f, 5f, a); Rect(0.06f, 0.46f, 0.88f, 0.16f, 0f, b); Rect(0.10f, 0.28f, 0.80f, 0.06f, 2f, shine); break;
        }
    }
}
