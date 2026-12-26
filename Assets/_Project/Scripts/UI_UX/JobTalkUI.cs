using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The small "word about money" window (2026-12-23): one person, what they earn, the going rate, what they want, and your answers.
/// The game keeps running behind it. Three cases: they asked, they gave notice, or you offer a raise yourself (Actions > Give a Raise).
/// Own UIDocument above the HUD windows; it closes itself when the matter is settled, or when the pause menu opens.
/// </summary>
public class JobTalkUI : MonoBehaviour
{
    private enum Mode { Offer, Asked, Notice }

    private static JobTalkUI s_instance;
    private UIDocument _doc;
    private VisualElement _card;
    private string _guid;
    private Mode _mode;

    internal static readonly Color Bg = new Color(0.07f, 0.11f, 0.17f, 0.98f), RowBg = new Color(0.12f, 0.18f, 0.27f), Rim = new Color(0.30f, 0.56f, 0.75f);
    internal static readonly Color Ink = new Color(0.92f, 0.95f, 0.98f), Dim = new Color(0.62f, 0.72f, 0.82f);
    internal static readonly Color Good = new Color(0.16f, 0.50f, 0.27f), Plain = new Color(0.17f, 0.32f, 0.47f), Bad = new Color(0.55f, 0.20f, 0.18f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    public static bool IsOpen => s_instance != null && s_instance._card != null;

    public static void Open(string employeeGuid)
    {
        var r = Find(employeeGuid);
        if (r == null || JobTalkService.HasQuit(r)) return;
        if (s_instance == null)
        {
            var go = new GameObject("[JobTalkUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on: a document enabled without them asserts later
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<JobTalkUI>();
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 2f;
            go.SetActive(true);
        }
        s_instance._guid = employeeGuid;
        s_instance._mode = ModeOf(r);
        s_instance.Build(r);
        AudioManager.Play("UIClick");
    }

    public static void Close()
    {
        if (!IsOpen) return;
        s_instance._card.RemoveFromHierarchy();
        s_instance._card = null;
    }

    private static EmployeeRecord Find(string guid)
    {
        var e = EmployeeRegistry.Instance != null && !string.IsNullOrEmpty(guid) ? EmployeeRegistry.Instance.GetByGuid(guid) : null;
        return e != null ? e.Record : null;
    }

    private static Mode ModeOf(EmployeeRecord r)
    {
        var t = JobTalkService.Of(r);
        return t.stage >= 3 ? Mode.Notice : t.asking ? Mode.Asked : Mode.Offer;
    }

    private void Update()
    {
        if (_card == null) return;
        var r = Find(_guid);
        if (r == null || JobTalkService.HasQuit(r) || !JobTalkService.Active || ModeOf(r) != _mode || UIModalGuard.IsBlockingWorld) Close();
    }

    private void Build(EmployeeRecord r)
    {
        Close();
        var root = _doc.rootVisualElement;
        Center(root);

        var t = JobTalkService.Of(r);
        float full = JobTalkService.RaiseTo(r), half = JobTalkRules.HalfWay(r.hourlyWage, full), rate = EmployeeFeelings.GoingRate(r);

        _card = Card("job-talk", 520f);
        root.Add(_card);

        _card.Add(TitleRow(_mode switch
        {
            Mode.Notice => $"{r.employeeName} is leaving",
            Mode.Asked => $"{r.employeeName} wants a word",
            _ => $"A raise for {r.employeeName}",
        }, Close));

        int days = Mathf.Max(0, GameWeek.Today - r.hireGameDay);
        _card.Add(Text($"Level {Mathf.Clamp(r.skillLevel, 1, GrowthRules.Top)} {r.role.DisplayName()}, here for {days} day{(days == 1 ? "" : "s")}", 15, Dim));

        string say = _mode switch
        {
            Mode.Notice => $"\"{GameWeek.Label(t.lastDay)} is my last day. Nothing personal. Well, a little personal.\"",
            Mode.Asked when t.promised => "\"It's been three days. You said we'd talk. I'm here. Talking.\"",
            Mode.Asked => "\"Got a minute, boss? It's about my pay. And the fact that I noticed it.\"",
            _ => null,
        };
        if (say != null) { var q = Text(say, 17, new Color(1f, 0.86f, 0.55f)); q.style.marginTop = 10f; _card.Add(q); }

        var facts = new VisualElement { style = { marginTop = 12f } };
        Fact(facts, "Earns now", $"${r.hourlyWage:0.00} an hour");
        Fact(facts, "Going rate", $"${rate:0.00} an hour");
        Fact(facts, _mode == Mode.Asked ? "Asks for" : "Full raise", $"${full:0.00} an hour  (+${(full - r.hourlyWage) * 40f:0} per 40 h)");
        var c = EmployeeCareer.Of(r);
        Fact(facts, "Work record", $"{c.daysWorked} days worked, {c.tasksDone} jobs done");
        _card.Add(facts);

        var worst = EmployeeFeelings.Worst(r);
        if (_mode != Mode.Asked && worst != Feeling.Paid && EmployeeFeelings.Get(r, worst) < 45f)
        {
            var hint = Text("Money is not their biggest gripe: " + EmployeeFeelings.Why(r, worst), 14, Dim);
            hint.style.marginTop = 8f;
            _card.Add(hint);
        }

        if (_mode == Mode.Notice)
        {
            Answer(r, $"Raise to ${full:0.00} if you stay", RaiseAnswer.Yes, Good);
            _card.Add(Btn("Let them go", Plain, Close));
            return;
        }
        Answer(r, _mode == Mode.Asked ? $"Yes, ${full:0.00} an hour" : $"Raise to ${full:0.00}", RaiseAnswer.Yes, Good);
        Answer(r, _mode == Mode.Asked ? $"Meet halfway, ${half:0.00}" : $"A smaller raise, ${half:0.00}", RaiseAnswer.Half, Plain);
        if (_mode == Mode.Offer) return;
        if (!t.promised) Answer(r, $"Ask me in {JobTalkRules.PromiseDays} days", RaiseAnswer.Later, Plain);
        Answer(r, t.promised ? "No (breaks your promise)" : "No", RaiseAnswer.No, Bad);
    }

    private void Answer(EmployeeRecord r, string text, RaiseAnswer a, Color color) => _card.Add(Btn(text, color, () =>
    {
        bool still = Find(_guid) == r && ModeOf(r) == _mode;
        Close();
        if (still) JobTalkService.Answer(r, a);
        AudioManager.Play("UIClick");
    }));

    private static void Fact(VisualElement to, string label, string value)
    {
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, backgroundColor = RowBg, marginBottom = 3f,
            paddingLeft = 10f, paddingRight = 10f, paddingTop = 5f, paddingBottom = 5f } };
        row.Add(Text(label, 15, Dim));
        row.Add(Text(value, 16, Ink, true));
        to.Add(row);
    }

    internal static Label Text(string s, int size, Color color, bool bold = false)
    {
        var l = new Label(s) { pickingMode = PickingMode.Ignore };
        l.style.color = color; l.style.whiteSpace = WhiteSpace.Normal;
        l.style.marginLeft = l.style.marginRight = l.style.paddingLeft = l.style.paddingRight = 0f;
        ReadableFont.Apply(l, bold, size);
        return l;
    }

    internal static Button Btn(string text, Color color, System.Action click)
    {
        var b = new Button(click) { text = text, focusable = false };
        b.style.backgroundColor = color; b.style.color = Ink;
        b.style.height = 42f; b.style.flexShrink = 0f; b.style.marginTop = 8f; b.style.marginLeft = b.style.marginRight = 0f;
        Box(b, new Color(1f, 1f, 1f, 0.18f), 1f, 6f);
        ReadableFont.Apply(b, true, 17);
        b.RegisterCallback<PointerEnterEvent>(_ => b.style.backgroundColor = Color.Lerp(color, Color.white, 0.15f));
        b.RegisterCallback<PointerLeaveEvent>(_ => b.style.backgroundColor = color);
        return b;
    }

    internal static void Center(VisualElement root)
    {
        root.pickingMode = PickingMode.Ignore;
        root.style.position = Position.Absolute;
        root.style.left = root.style.top = root.style.right = root.style.bottom = 0f;
        root.style.alignItems = Align.Center;
        root.style.paddingTop = 130f;
    }

    internal static VisualElement Card(string name, float width)
    {
        var card = new VisualElement { name = name };
        card.style.width = width; card.style.flexShrink = 0f;
        card.style.backgroundColor = Bg;
        Box(card, Rim, 2f, 10f);
        card.style.paddingLeft = card.style.paddingRight = 20f; card.style.paddingTop = 14f; card.style.paddingBottom = 16f;
        return card;
    }

    internal static VisualElement TitleRow(string text, System.Action close)
    {
        var top = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween } };
        var title = Text(text, 24, Ink, true);
        title.style.flexShrink = 1f;
        top.Add(title);
        var x = Btn("X", new Color(0.25f, 0.30f, 0.38f), close);
        x.style.width = 32f; x.style.height = 32f; x.style.marginTop = 0f; x.style.flexShrink = 0f;
        top.Add(x);
        return top;
    }

    internal static void Box(VisualElement e, Color c, float w, float radius)
    {
        e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = w;
        e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = c;
        e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = radius;
    }
}
