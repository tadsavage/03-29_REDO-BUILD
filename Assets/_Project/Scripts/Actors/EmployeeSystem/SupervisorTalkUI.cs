using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The step-in card (2026-12-24): somebody just said no to a supervisor. Three answers with what each one costs, and a bar that runs out after 30 seconds, after which
/// the supervisor handles it their own way. The game keeps running. One card at a time; the next talk waits for it.
/// </summary>
public class SupervisorTalkUI : MonoBehaviour
{
    private static SupervisorTalkUI s_instance;
    private UIDocument _doc;
    private VisualElement _card, _bar;
    private SupervisorTalks.Talk _talk;

    private static readonly Color Gold = new Color(1f, 0.86f, 0.55f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    /// <summary>The talk on the card right now.</summary>
    public static SupervisorTalks.Talk Showing => s_instance != null && s_instance._card != null ? s_instance._talk : null;

    public static void Open(SupervisorTalks.Talk t)
    {
        if (Showing != null) return;
        if (s_instance == null)
        {
            var go = new GameObject("[SupervisorTalkUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on: a document enabled without them asserts later
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<SupervisorTalkUI>();
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 3f;
            go.SetActive(true);
        }
        s_instance._talk = t;
        s_instance.Build(t);
        if (AudioManager.Has("UI_Open")) AudioManager.Play("UI_Open");
    }

    public static void Close()
    {
        if (s_instance == null || s_instance._card == null) return;
        s_instance._card.RemoveFromHierarchy();
        s_instance._card = null; s_instance._talk = null;
    }

    private void Update()
    {
        if (_card == null) return;
        if (_talk == null || _talk.Over || _talk.e == null || _talk.boss == null) { Close(); return; }
        _card.style.display = UIModalGuard.IsBlockingWorld ? DisplayStyle.None : DisplayStyle.Flex;
        _bar.style.width = Length.Percent(Mathf.Clamp01(_talk.left / SupervisorTalkRules.CardSeconds) * 100f);
    }

    private void Build(SupervisorTalks.Talk t)
    {
        var root = _doc.rootVisualElement;
        JobTalkUI.Center(root);
        // On the right, below the alerts: the camera puts the two of them in the middle of the screen.
        root.style.alignItems = Align.FlexEnd; root.style.paddingRight = 24f; root.style.paddingTop = 250f;
        var r = t.e.Record; var b = t.boss.Record;
        string who = First(r), boss = First(b);
        var lead = SupervisorService.TraitsOf(b);
        var o = SupervisorService.Opinion(r, b);
        bool blew = t.reaction == TalkReaction.BlowUp;

        _card = JobTalkUI.Card("supervisor-talk", 470f);
        root.Add(_card);
        _card.Add(JobTalkUI.Text(blew ? $"{who} just blew up at {boss}" : $"{who} said no to {boss}", 24, JobTalkUI.Ink, true));
        string about = t.kind switch
        {
            TalkKind.Overtime => $"You asked for {t.hours} hours of overtime.", TalkKind.SendHome => "You asked for them to go home early, without pay.",
            TalkKind.CheerUp => $"{boss} came to cheer them up.", _ => $"{boss} told them to pick up the pace.",
        };
        _card.Add(JobTalkUI.Text(about, 16, JobTalkUI.Dim));
        var facts = JobTalkUI.Text($"{b.employeeName}: {SupervisorRules.Describe(lead)}\n{r.employeeName}: morale {r.morale:0}. About {boss}: {SupervisorRules.OpinionWord(o.respect, o.fear).ToLowerInvariant()}.", 15, Gold);
        facts.style.marginTop = 10f; facts.style.marginBottom = 6f;
        _card.Add(facts);

        bool visit = SupervisorTalkRules.IsVisit(t.kind);
        int cost = SupervisorTalks.Cost(t), cave = Mathf.RoundToInt(SupervisorTalks.Cave(t) * 100f);
        Answer(t, StepIn.Sweeten, JobTalkUI.Good,
            visit ? "Send them for a coffee" : t.kind == TalkKind.Overtime ? $"Add a ${cost} bonus" : $"Pay the rest of the shift, ${cost}",
            visit ? "Calms things down." : t.kind == TalkKind.Overtime ? $"They stay the {t.hours} hours." : "They go home happy.");
        Answer(t, StepIn.Drop, JobTalkUI.Plain, visit ? $"Call {boss} off" : t.kind == TalkKind.Overtime ? "Forget the overtime" : "Let them stay",
            visit ? $"{who} is left alone. {boss} looks a little silly." : t.kind == TalkKind.Overtime ? $"{who} works the normal shift. {boss} looks a little silly." : $"{who} keeps working. {boss} looks a little silly.");
        Answer(t, StepIn.Insist, JobTalkUI.Bad, $"Back {boss} up",
            visit ? $"{who} takes it, and won't forget it." : t.kind == TalkKind.Overtime ? $"{cave}% they give in, angry. If not, they go home right now." : $"{who} goes home, angry.");

        string own = SupervisorTalkRules.OwnWay(lead) switch
        {
            TalkWay.Insist => "puts their foot down", TalkWay.TalkDown => "tries to talk them round, and drops it if that fails", _ => "lets it go",
        };
        var note = JobTalkUI.Text($"Say nothing, and {boss} {own}.", 14, JobTalkUI.Dim);
        note.style.marginTop = 12f;
        _card.Add(note);
        var track = new VisualElement { style = { height = 6f, marginTop = 6f, backgroundColor = JobTalkUI.RowBg, flexShrink = 0f } };
        _bar = new VisualElement { style = { height = 6f, backgroundColor = Gold } };
        track.Add(_bar);
        _card.Add(track);

        var row = new VisualElement { style = { flexDirection = FlexDirection.Row } };
        Small(row, "Show me", () => { var cam = FindAnyObjectByType<FreeLookCamera>(); if (cam != null && t.e != null) cam.ZoomOnto(t.e.transform.position, 14f); });
        Small(row, $"Leave it to {boss}", () => SupervisorTalks.StepInWith(t, null));
        _card.Add(row);
    }

    private void Answer(SupervisorTalks.Talk t, StepIn how, Color color, string text, string means)
    {
        _card.Add(JobTalkUI.Btn(text, color, () => { AudioManager.Play("UIClick"); SupervisorTalks.StepInWith(t, how); }));
        var l = JobTalkUI.Text(means, 14, JobTalkUI.Dim);
        l.style.marginTop = 2f; l.style.marginLeft = 4f;
        _card.Add(l);
    }

    private static void Small(VisualElement to, string text, System.Action click)
    {
        var b = JobTalkUI.Btn(text, new Color(0.25f, 0.30f, 0.38f), click);
        b.style.height = 34f; b.style.flexGrow = 1f; b.style.flexBasis = 0f;
        if (to.childCount > 0) b.style.marginLeft = 8f;
        ReadableFont.Apply(b, true, 15);
        to.Add(b);
    }

    private static string First(EmployeeRecord r) { var n = r.employeeName ?? ""; int i = n.IndexOf(' '); return i > 0 ? n.Substring(0, i) : n; }
}
