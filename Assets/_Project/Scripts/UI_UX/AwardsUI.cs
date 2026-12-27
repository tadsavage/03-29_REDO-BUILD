using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static JobTalkUI;

/// <summary>Staff > Records &amp; Awards (2026-12-26): the most anybody ever did in one day, and who won what on the last 60 days. The game keeps running behind it.</summary>
public class AwardsUI : MonoBehaviour, IUIPanel
{
    private static readonly Color Gold = new(1f, 0.80f, 0.28f);
    private static AwardsUI s_instance;
    private UIDocument _doc;
    private VisualElement _card;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    public static bool Shown => s_instance != null && s_instance._card != null;
    public static void Toggle() { if (Shown) s_instance.Hide(); else Open(); }

    public static void Open()
    {
        if (s_instance == null)
        {
            var go = new GameObject("[AwardsUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<AwardsUI>();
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
        AwardService.Book.newDay = -1;      // seen
        Build();
        UIKeyBindingManager.Instance?.RegisterAuxiliary(this);
    }

    public void Hide()
    {
        if (!IsOpen) return;
        _card.RemoveFromHierarchy();
        _card = null;
    }

    private void Update() { if (_card != null && UIModalGuard.IsBlockingWorld) Hide(); }

    private void Build()
    {
        var root = _doc.rootVisualElement;
        Center(root);
        _card = Card("awards", 760f);
        root.Add(_card);
        _card.Add(TitleRow("Records & awards", Hide));
        var book = AwardService.Book;

        _card.Add(Head("MOST IN ONE DAY"));
        if (book.records.Count == 0) _card.Add(Text("No records yet. The first ones are written at midnight, after a day of work.", 15, Dim));
        foreach (var r in book.records)
        {
            var row = Row();
            Put(row, Text(AwardRules.Title(r.kind), 16, Dim), 200f);
            Put(row, Text(AwardRules.Show(r.kind, r.value), 18, Gold, true), 130f);
            Put(row, Text($"{r.name}, {r.role.DisplayName()}", 16, Ink, true), 0f);
            var day = Text(GameWeek.Label(r.day), 14, Dim); day.style.width = 110f; day.style.flexShrink = 0f; day.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(day);
            _card.Add(row);
        }

        _card.Add(Head("DAILY AWARDS"));
        var list = new ScrollView(ScrollViewMode.Vertical) { style = { maxHeight = 380f, flexShrink = 1f } };
        _card.Add(list);
        if (book.days.Count == 0) list.Add(Text("Nobody has won anything yet.", 15, Dim));
        foreach (var day in book.days.GroupBy(a => a.day).OrderByDescending(g => g.Key))
        {
            var label = Text(GameWeek.Label(day.Key), 15, Dim, true);
            label.style.marginTop = 10f;
            list.Add(label);
            foreach (var a in day) list.Add(Award(AwardRules.Title(a.kind), a.name, a.text));
        }
    }

    private static Label Head(string s) { var l = Text(s, 15, new Color(0.55f, 0.80f, 1f), true); l.style.marginTop = 16f; l.style.marginBottom = 2f; return l; }

    private static VisualElement Row()
    {
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, backgroundColor = RowBg, marginTop = 5f, flexShrink = 0f, paddingLeft = 12f, paddingRight = 12f, paddingTop = 7f, paddingBottom = 7f } };
        Box(row, new Color(1f, 1f, 1f, 0.08f), 1f, 6f);
        return row;
    }

    private static void Put(VisualElement row, Label l, float width)
    {
        if (width > 0f) { l.style.width = width; l.style.flexShrink = 0f; } else { l.style.flexGrow = 1f; l.style.flexShrink = 1f; l.style.flexBasis = 0f; }
        row.Add(l);
    }

    private static VisualElement Award(string title, string name, string text)
    {
        var row = Row();
        Put(row, Text(title, 15, Gold, true), 180f);
        var col = new VisualElement { style = { flexGrow = 1f, flexShrink = 1f, flexBasis = 0f } };
        col.Add(Text(name, 16, Ink, true));
        col.Add(Text(text, 14, Dim));
        row.Add(col);
        return row;
    }
}
