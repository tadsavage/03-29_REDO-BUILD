using System;
using UnityEngine;
using UnityEngine.UIElements;
using static JobTalkUI;

/// <summary>
/// The HR meeting on screen (2026-12-23): the game stands still, the camera is in the office, HR asks and the person answers, then the write-up lies on the
/// table and the boss decides. Also shows old write-ups from Staff Files (that one does not stop the game).
/// </summary>
public class HrMeetingUI : MonoBehaviour, IUIPanel
{
    private static readonly Color HrColor = new Color(0.16f, 0.30f, 0.44f, 0.97f), TheirColor = new Color(0.24f, 0.22f, 0.15f, 0.97f), Gold = new Color(1f, 0.80f, 0.25f), Print = new Color(0.16f, 0.18f, 0.24f), Faint = new Color(0.40f, 0.42f, 0.48f);

    private static HrMeetingUI s_instance;
    private UIDocument _doc;
    private VisualElement _box;
    private EmployeeIdentity _e, _hr;
    private WriteUp _sheet;
    private HrTalk _talk;
    private Action<BossCall> _decide;
    private int _page;               // 0-2 the questions, 3 the paper
    private bool _session;
    private float _speed;
    private CameraSaveData _was;
    private FreeLookCamera _cam;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    /// <summary>A meeting is on: the game stands still.</summary>
    public static bool InSession => s_instance != null && s_instance._session;
    public bool IsOpen => _box != null && !_session;   // an old sheet can be closed with Esc / Tab, a meeting has to be decided

    private static HrMeetingUI Get()
    {
        if (s_instance != null) return s_instance;
        var go = new GameObject("[HrMeetingUI]") { hideFlags = HideFlags.HideInHierarchy };
        go.SetActive(false);   // settings first, then on
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<HrMeetingUI>();
        s_instance._doc = go.AddComponent<UIDocument>();
        s_instance._doc.panelSettings = SharedPanelSettings.Find();
        s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 4f;
        go.SetActive(true);
        return s_instance;
    }

    // ── the meeting ───────────────────────────────────────────────────────────────────────────────────────

    public static void Begin(EmployeeIdentity e, EmployeeIdentity hr, HrOffice office, WriteUp w, HrTalk talk, Action<BossCall> decide)
    {
        var u = Get();
        u.Clear();
        u._e = e; u._hr = hr; u._sheet = w; u._talk = talk; u._decide = decide; u._page = 0;
        u._session = true;
        u._speed = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        UIModalGuard.PushBlocking(u, () => InSession);
        if (u._cam == null) u._cam = FindAnyObjectByType<FreeLookCamera>();
        if (u._cam != null)
        {
            u._was = u._cam.GetState();
            // From the side, a little above: both of them in the picture, over the speech boxes.
            u._cam.GlideTo((e.transform.position + hr.transform.position) * 0.5f + Vector3.up * 0.35f, office.transform.eulerAngles.y + 62f, 24f, 4.6f, 1.1f, true);
        }
        u.Build();
        AudioManager.Play("UI_Open");
    }

    public static void Close()
    {
        if (s_instance == null) return;
        s_instance.Clear();
    }

    private void Clear()
    {
        _box?.RemoveFromHierarchy();
        _box = null;
        if (!_session) return;
        _session = false;
        UIModalGuard.Pop(this);
        if (Time.timeScale == 0f) Time.timeScale = _speed;
        if (_cam != null && _was != null) _cam.GlideTo(_was.focusPoint, _was.yaw, _was.pitch, _was.distance, 0.9f);
        _was = null;
    }

    private void Update()
    {
        if (_session)
        {
            if (_e == null || _hr == null) { Clear(); return; }
            Time.timeScale = 0f;     // a click on a speed button does not restart the world in the middle of a sentence
            if (_page < 3 && _box != null) KeepTalking();
        }
        else if (_box != null && UIModalGuard.IsBlockingWorld) Clear();
    }

    private float _nextClip;
    private void KeepTalking()
    {
        if (Time.unscaledTime < _nextClip) return;
        _nextClip = Time.unscaledTime + 3f;
        Clip(_e, _talk.Mood == HrMood.Funny ? "Sitting Laughing" : "Sitting Talking");
        Clip(_hr, "Seated Idle");
    }

    private static void Clip(EmployeeIdentity e, string name)
    {
        var p = MoodClipPlayer.For(e);
        p.Unscaled = true;
        var c = MoodClipLibrary.Named(name);
        if (c != null && (!p.IsPlaying || p.Clip != c)) p.Play(c, 600f, footIK: false);
    }

    private void Build()
    {
        _box?.RemoveFromHierarchy();
        var root = _doc.rootVisualElement;
        root.pickingMode = PickingMode.Ignore;
        root.style.position = Position.Absolute;
        root.style.left = root.style.top = root.style.right = root.style.bottom = 0f;
        root.style.alignItems = Align.Center; root.style.justifyContent = Justify.FlexEnd; root.style.paddingTop = 0f; root.style.paddingBottom = 138f;
        _box = new VisualElement { name = "hr-meeting", style = { width = 980f, flexShrink = 0f } };
        root.Add(_box);
        if (_page < 3) BuildTalk(); else BuildPaper();
    }

    private void BuildTalk()
    {
        _nextClip = 0f;
        var (ask, say) = _page == 0 ? (_talk.AskWhat, _talk.What) : _page == 1 ? (_talk.AskWhy, _talk.Why) : (_talk.AskWill, _talk.Will);
        _box.Add(Speech(_hr.Record, $"{_hr.Record.employeeName}, HR", ask, HrColor, false));
        _box.Add(Speech(_e.Record, _e.Record.employeeName, say, TheirColor, true));
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween } };
        var skip = Btn("Skip to the paper", Plain, () => { _page = 3; Build(); AudioManager.Play("UIClick"); }); skip.style.width = 200f;
        var next = Btn(_page == 2 ? "Get the paper" : "Go on", Good, () => { _page++; Build(); AudioManager.Play("UIClick"); }); next.style.width = 200f;
        row.Add(skip); row.Add(next);
        _box.Add(row);
    }

    private static VisualElement Speech(EmployeeRecord r, string name, string words, Color back, bool right)
    {
        var row = new VisualElement { style = { flexDirection = right ? FlexDirection.RowReverse : FlexDirection.Row, alignItems = Align.Center, marginBottom = 10f } };
        var pic = new VisualElement { style = { width = 92f, height = 92f, flexShrink = 0f, backgroundColor = new Color(0.55f, 0.62f, 0.70f) } };
        Box(pic, right ? Gold : Rim, 3f, 46f);
        pic.style.overflow = Overflow.Hidden;
        var sprite = EmployeePhotoBooth.ResolveDisplaySprite(r);
        if (sprite != null) { pic.style.backgroundImage = new StyleBackground(sprite); pic.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover); pic.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top); }
        row.Add(pic);
        var bubble = new VisualElement { style = { flexGrow = 1f, flexShrink = 1f, flexBasis = 0f, backgroundColor = back, marginLeft = right ? 90f : 12f, marginRight = right ? 12f : 90f, paddingLeft = 20f, paddingRight = 20f, paddingTop = 12f, paddingBottom = 14f } };
        Box(bubble, right ? Gold : Rim, 2f, 14f);
        bubble.Add(Text(name, 14, right ? Gold : Dim, true));
        bubble.Add(Text(words, 21, Ink));
        row.Add(bubble);
        return row;
    }

    private void BuildPaper()
    {
        var next = HrService.NextStep(_e.Record, _sheet);
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.Center, alignItems = Align.FlexEnd } };
        row.Add(Holder(Paper(_e.Record, _sheet, next, _hr.Record.employeeName)));
        var card = Card("hr-decide", 430f);
        card.style.marginLeft = 24f;
        card.Add(Text("Your call", 24, Ink, true));
        var why = Text($"{_e.Record.employeeName} stands at: {HrRules.Name(HrService.Of(_e.Record).step).ToLowerInvariant()}. {(next == HrStep.Termination ? "This was the last step: signing means they are fired." : $"This makes it a {HrRules.Name(next).ToLowerInvariant()}.")}", 15, Dim);
        why.style.marginTop = 6f; card.Add(why);
        card.Add(Btn(next == HrStep.Termination ? "Sign it. They're fired" : "Sign it", next == HrStep.Termination ? Bad : Good, () => Decide(BossCall.Sign)));
        card.Add(Btn("Let them off", Plain, () => Decide(BossCall.LetOff)));
        Small(card, "They will love you for it. Others who were written up this week will hear about it.");
        if (next < HrStep.Termination)
        {
            var harder = HrRules.Harder(next);
            card.Add(Btn(harder == HrStep.Termination ? "Go further: fire them" : $"Go further: {HrRules.Name(harder).ToLowerInvariant()}", Bad, () => Decide(BossCall.Harder)));
            Small(card, "Hits them twice as hard, and nobody likes a hard boss.");
        }
        card.Add(OnlyFinalSwitch());
        row.Add(card);
        _box.Add(row);
    }

    private static void Small(VisualElement to, string s) { var t = Text(s, 13, Dim); t.style.marginTop = 3f; to.Add(t); }

    private static Button OnlyFinalSwitch()
    {
        Button b = null;
        string Label() => (HrService.OnlyFinal ? "[x]" : "[  ]") + " Only show me final warnings and firings";
        b = Btn(Label(), new Color(0.16f, 0.20f, 0.27f), () => { HrService.OnlyFinal = !HrService.OnlyFinal; b.text = Label(); AudioManager.Play("UIClick"); });
        ReadableFont.Apply(b, false, 14);
        b.style.height = 32f; b.style.marginTop = 16f;
        return b;
    }

    private void Decide(BossCall call)
    {
        var tell = _decide;
        _decide = null;
        AudioManager.Play("UIClick");
        tell?.Invoke(call);   // the service closes the meeting
        if (_session) Clear();
    }

    // ── an old sheet, from Staff Files ────────────────────────────────────────────────────────────────────

    public static void ShowSheet(EmployeeRecord r, WriteUp w)
    {
        if (r == null || w == null || InSession) return;
        var u = Get();
        u.Clear();
        var root = u._doc.rootVisualElement;
        Center(root);
        root.style.justifyContent = Justify.FlexStart; root.style.paddingTop = 110f; root.style.paddingBottom = 0f;
        u._box = Card("hr-sheet", 500f);
        root.Add(u._box);
        u._box.Add(TitleRow("HR file", u.Clear));
        u._box.Add(Holder(Paper(r, w, w.step, w.hrName)));
        u._box.Add(OnlyFinalSwitch());
        UIKeyBindingManager.Instance?.RegisterAuxiliary(u);
        AudioManager.Play("UIClick");
    }

    public void Show() { }
    public void Hide() { if (!_session) Clear(); }

    // ── the document ──────────────────────────────────────────────────────────────────────────────────────

    private static VisualElement Holder(VisualElement paper)
    {
        var h = new VisualElement { style = { width = 440f, height = 560f, flexShrink = 0f } };
        h.Add(paper);
        return h;
    }

    private static VisualElement Paper(EmployeeRecord r, WriteUp w, HrStep step, string hrName)
    {
        int seed = (r.employeeGuid ?? "").GetHashCode() ^ (w.day * 397 + w.minute);
        var rnd = new System.Random(seed);
        bool rough = w.mood == HrMood.Angry || w.mood == HrMood.Crying;
        var p = SurveyUI.Sheet((float)rnd.NextDouble() * 3f - 1.5f, seed);
        p.userData = new SurveyUI.Crumple { seed = seed, rough = rough ? 0.95f : w.mood == HrMood.Blaming || w.mood == HrMood.Sad ? 0.6f : 0.35f };
        if (rnd.Next(3) == 0) SurveyUI.Put(p, SurveyUI.CoffeeRing(seed), 270f, 300f, 0f);
        var pen = SurveyUI.Pens[rnd.Next(SurveyUI.Pens.Length)];

        p.Add(Text("EMPLOYEE WARNING NOTICE", 21, Print, true));
        p.Add(Text("Human Resources. This page goes in the file.", 11, Faint));
        Line(p, "Name", r.employeeName, 14f); Line(p, "Job", r.role.DisplayName());
        Line(p, "Date and time", $"{GameWeek.Label(w.day)}, {GameWeek.Clock(w.minute)}");
        Line(p, "Reported by", string.IsNullOrEmpty(w.by) ? "-" : w.by);
        Line(p, "For", HrRules.Name(w.what));
        var what = Text(w.detail, 15, Print); what.style.marginTop = 8f; p.Add(what);
        var level = Text(w.letOff ? "TORN UP BY THE BOSS" : HrRules.Name(step).ToUpperInvariant(), 19, new Color(0.66f, 0.12f, 0.12f), true);
        level.style.marginTop = 10f; level.style.rotate = new Rotate(-2f); level.style.alignSelf = Align.FlexStart; level.style.paddingLeft = level.style.paddingRight = 8f;
        Box(level, new Color(0.66f, 0.12f, 0.12f), 2f, 4f);
        p.Add(level);
        var c = Text("Employee comments", 13, Print, true); c.style.marginTop = 12f; p.Add(c);
        var say = SurveyUI.Hand(string.IsNullOrEmpty(w.comment) ? "" : w.comment, w.mood == HrMood.Angry ? 21 : 19, pen);
        say.style.flexGrow = 1f; say.style.rotate = new Rotate(w.mood == HrMood.Angry ? -3f : (float)rnd.NextDouble() * 2f - 1f);
        p.Add(say);
        if (w.mood == HrMood.Crying) for (int i = 0; i < 3; i++) p.Add(Tear(60f + (float)rnd.NextDouble() * 260f, 330f + (float)rnd.NextDouble() * 90f));
        var signs = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.FlexEnd } };
        signs.Add(Signature(r.employeeName, "Employee", w.letOff ? null : pen, (float)rnd.NextDouble() * 8f - 6f));
        signs.Add(Signature(hrName, "Human Resources", string.IsNullOrEmpty(hrName) ? null : SurveyUI.Pens[0], -3f));
        p.Add(signs);
        return p;
    }

    private static void Line(VisualElement to, string label, string value, float top = 3f)
    {
        var row = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = top, borderBottomWidth = 1f, borderBottomColor = new Color(0.78f, 0.75f, 0.66f) } };
        var l = Text(label, 13, Faint); l.style.width = 104f; l.style.flexShrink = 0f;
        var v = Text(value, 15, Print, true); v.style.flexShrink = 1f;
        row.Add(l); row.Add(v);
        to.Add(row);
    }

    private static VisualElement Signature(string name, string under, Color? pen, float turn)
    {
        var v = new VisualElement { style = { width = 165f } };
        var s = SurveyUI.Hand(pen.HasValue ? name : " ", 19, pen ?? Print); s.style.rotate = new Rotate(turn); s.style.whiteSpace = WhiteSpace.NoWrap; s.style.height = 28f; s.style.overflow = Overflow.Hidden;
        v.Add(s);
        var l = Text(under, 11, Faint); l.style.borderTopWidth = 1f; l.style.borderTopColor = Print;
        v.Add(l);
        return v;
    }

    private static VisualElement Tear(float x, float y)
    {
        var t = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = x, top = y, width = 22f, height = 20f, backgroundColor = new Color(0.45f, 0.60f, 0.78f, 0.28f) } };
        Box(t, new Color(0.45f, 0.60f, 0.78f, 0.35f), 1f, 11f);
        return t;
    }
}
