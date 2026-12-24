using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static JobTalkUI;

/// <summary>Dock > Dumpster (2026-12-23): order one at a door, see how full it is, have it hauled away. The game keeps running behind it.</summary>
public class WasteUI : MonoBehaviour, IUIPanel
{
    private static WasteUI s_instance;
    private UIDocument _doc;
    private VisualElement _card, _body;
    private string _shown;
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    public static bool Shown => s_instance != null && s_instance._card != null;
    public static void Open() { if (!Shown) Toggle(); }

    public static void Toggle()
    {
        if (Shown) { s_instance.Hide(); return; }
        if (s_instance == null)
        {
            var go = new GameObject("[WasteUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<WasteUI>();
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 1f;
            go.SetActive(true);
        }
        s_instance.Show();
    }

    public bool IsOpen => _card != null;

    public void Show()
    {
        if (IsOpen) return;
        var root = _doc.rootVisualElement;
        Center(root);
        _card = Card("dumpster", 620f);
        root.Add(_card);
        _card.Add(TitleRow("Big Stink Waste Co.", Hide));
        _body = new VisualElement { style = { flexShrink = 0f } };
        _card.Add(_body);
        _shown = null;
        Refresh();
        UIKeyBindingManager.Instance?.RegisterAuxiliary(this);
    }

    public void Hide()
    {
        if (!IsOpen) return;
        _card.RemoveFromHierarchy();
        _card = _body = null;
    }

    private void Update()
    {
        if (_card == null) return;
        if (UIModalGuard.IsBlockingWorld) { Hide(); return; }
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.5f;
        Refresh();
    }

    /// <summary>Redrawn only when something it says has changed, so a button is never replaced under the mouse.</summary>
    private void Refresh()
    {
        var s = WasteService.State;
        var docks = DockSlot.All.Where(d => d != null).OrderBy(d => d.DoorNumber).ToList();
        int unlisted = SpoilageService.Rotten.Count(r => WasteService.WhyNotDump(r) == null), jobs = WasteService.JobsWaiting;
        string now = $"{s.stage}|{s.door}|{s.fill}|{s.palletsDumped}|{unlisted}|{jobs}|{SpoilageService.Rotten.Count}|" + (s.Stage == DumpsterStage.None ? string.Join(",", docks.Select(d => d.DoorNumber + WasteService.WhyNot(d))) : "");
        if (now == _shown) return;
        _shown = now;
        _body.Clear();

        switch (s.Stage)
        {
            case DumpsterStage.None:
                _body.Add(Text($"One dumpster, ${WasteRules.Price:N0}, drop-off and pickup included. It holds {WasteRules.Capacity} pallets. No truck can use the door until it is hauled away.", 15, Dim));
                if (docks.Count == 0) _body.Add(Text("You need a shipping door first.", 16, Ink, true));
                var list = new ScrollView(ScrollViewMode.Vertical) { style = { maxHeight = 360f, marginTop = 6f, flexShrink = 0f } };
                _body.Add(list);
                foreach (var d in docks) list.Add(DoorRow(d, docks.Count == 1));
                break;
            case DumpsterStage.Coming:
                _body.Add(Text($"On its way to door {s.door}.", 18, Ink, true));
                _body.Add(Text("The flatbed waits for the road at the gate to be clear.", 15, Dim));
                break;
            case DumpsterStage.Here:
                _body.Add(Text($"At door {s.door}: {s.fill} of {WasteRules.Capacity} pallets.", 18, Ink, true));
                _body.Add(Bar(s.fill / (float)WasteRules.Capacity));
                _body.Add(Text(s.fill >= WasteRules.Capacity ? "It is full. Nothing more goes in." : "Leaving early costs the same: you paid for the whole box.", 15, Dim));
                var go = Btn("Haul it away", s.fill >= WasteRules.Capacity ? Good : Plain, () => { WasteService.Haul(); Click(); Refresh(); });
                go.style.marginTop = 10f;
                _body.Add(go);
                break;
            default:
                _body.Add(Text($"The flatbed is coming to take it away from door {s.door}.", 18, Ink, true));
                break;
        }

        int rotten = SpoilageService.Rotten.Count;
        var stock = Text(rotten == 0 ? "Nothing is rotten right now." : $"{rotten} rotten pallet{(rotten == 1 ? "" : "s")} in the building, {jobs} on the list to be dumped.", 15, rotten == 0 ? Dim : new Color(1f, 0.72f, 0.25f), true);
        stock.style.marginTop = 14f;
        _body.Add(stock);
        if (unlisted > 0)
        {
            var all = Btn(unlisted == 1 ? "Dump it" : $"Dump all {unlisted}", Plain, () => { WasteService.DumpAll(); Click(); Refresh(); });
            all.style.marginTop = 8f;
            _body.Add(all);
        }
        if (s.palletsDumped > 0) _body.Add(Text($"Thrown out so far: {s.palletsDumped} pallet{(s.palletsDumped == 1 ? "" : "s")}, ${s.goodsLost:N0} of goods.", 14, Dim));
    }

    private VisualElement DoorRow(DockSlot d, bool only)
    {
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, backgroundColor = RowBg, marginTop = 8f, flexShrink = 0f,
            paddingLeft = 14f, paddingRight = 14f, paddingTop = 8f, paddingBottom = 8f } };
        Box(row, new Color(1f, 1f, 1f, 0.08f), 1f, 6f);
        string no = WasteService.WhyNot(d);
        var left = new VisualElement { style = { flexGrow = 1f, flexShrink = 1f, flexBasis = 0f, marginRight = 14f } };
        left.Add(Text($"Door {d.DoorNumber}", 18, Ink, true));
        left.Add(Text(no ?? (only ? "Free, but it is your only door: no trucks in or out." : "Free."), 14, no != null ? new Color(1f, 0.55f, 0.50f) : only ? new Color(1f, 0.72f, 0.25f) : Dim));
        row.Add(left);
        var buy = Btn("Put it here", Good, () => { if (WasteService.Order(d)) Click(); Refresh(); });
        buy.style.width = 140f; buy.style.marginTop = 0f;
        buy.SetEnabled(no == null);
        row.Add(buy);
        return row;
    }

    private static VisualElement Bar(float share)
    {
        var track = new VisualElement { style = { height = 14f, flexShrink = 0f, marginTop = 8f, marginBottom = 8f, backgroundColor = RowBg, overflow = Overflow.Hidden } };
        track.Add(new VisualElement { style = { height = 14f, width = Length.Percent(share * 100f), backgroundColor = share >= 1f ? new Color(0.93f, 0.27f, 0.22f) : new Color(0.55f, 0.75f, 0.2f) } });
        return track;
    }

    private static void Click() => AudioManager.Play("UIClick");
}
