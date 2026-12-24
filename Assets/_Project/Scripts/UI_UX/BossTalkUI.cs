using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The word with a supervisor (2026-12-24, step 4): what the crew complains about, and what the player does about it: talk about one weakness, a course, a warning, backing them
/// or a thank-you. One answer a day. Opens from the alert, Staff Files and the Actions menus. The game keeps running behind it.
/// </summary>
public class BossTalkUI : MonoBehaviour
{
    private static BossTalkUI s_instance;
    private UIDocument _doc;
    private VisualElement _card;
    private string _guid;
    private int _shown = -1;

    private static readonly Color Gold = new Color(1f, 0.86f, 0.55f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    public static bool IsOpen => s_instance != null && s_instance._card != null;

    public static void Open(string guid)
    {
        var e = Find(guid);
        if (e == null || SupervisorService.TraitsOf(e.Record) == null) return;
        if (!SupervisorService.Active) { UIToast.Show("Not while HAL is running the place.", 3f); return; }
        if (s_instance == null)
        {
            var go = new GameObject("[BossTalkUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on: a document enabled without them asserts later
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<BossTalkUI>();
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 2f;
            go.SetActive(true);
        }
        s_instance._guid = guid;
        s_instance.Build(e);
        AudioManager.Play("UIClick");
    }

    public static void Close()
    {
        if (!IsOpen) return;
        s_instance._card.RemoveFromHierarchy();
        s_instance._card = null;
    }

    private static EmployeeIdentity Find(string guid) => EmployeeRegistry.Instance != null && !string.IsNullOrEmpty(guid) ? EmployeeRegistry.Instance.GetByGuid(guid) : null;

    private void Update()
    {
        if (_card == null) return;
        var e = Find(_guid);
        var l = e != null ? SupervisorService.TraitsOf(e.Record) : null;
        if (l == null || !SupervisorService.Active || UIModalGuard.IsBlockingWorld || JobTalkService.HasQuit(e.Record)) { Close(); return; }
        if (State(l) != _shown) Build(e);       // a new complaint, a new day
    }

    private static int State(Leadership l) => l.complaints.Count * 1000 + (TroubleRules.CanAnswer(l, GameWeek.Today) ? 1 : 0) + l.traits.Count * 10 + GameWeek.Today * 100000;

    private void Build(EmployeeIdentity e)
    {
        Close();
        var root = _doc.rootVisualElement;
        JobTalkUI.Center(root);
        root.style.paddingTop = 90f;
        var r = e.Record; var l = SupervisorService.TraitsOf(r);
        string who = First(r); int n = l.complaints.Count;
        _shown = State(l);

        _card = JobTalkUI.Card("boss-talk", 560f);
        root.Add(_card);
        _card.Add(JobTalkUI.TitleRow(n > 0 ? $"{n} complaint{(n == 1 ? "" : "s")} about {who}" : $"A word with {r.employeeName}", Close));
        var (respect, fear, count) = SupervisorService.CrewView(r);
        _card.Add(JobTalkUI.Text((l.traits.Count > 0 ? SupervisorRules.Describe(l) : "No special habits, good or bad")
            + (count > 0 ? $"\nThe crew: {SupervisorRules.OpinionWord(respect, fear).ToLowerInvariant()} (respect {respect:0}, fear {fear:0})" : ""), 15, JobTalkUI.Dim));

        for (int i = l.complaints.Count - 1, shown = 0; i >= 0 && shown < 3; i--, shown++)
        {
            var c = l.complaints[i];
            var q = JobTalkUI.Text($"\"{c.text}\"  {c.name}", 16, Gold);
            q.style.marginTop = 8f;
            _card.Add(q);
        }
        if (n > 3) _card.Add(JobTalkUI.Text($"... and {n - 3} more like that.", 14, JobTalkUI.Dim));
        if (l.onBest) Note($"On best behavior until {GameWeek.Label(l.bestUntilDay)}.");

        int day = GameWeek.Today;
        if (!TroubleRules.CanAnswer(l, day)) { Note($"You already had a word with {who} today. Let it sink in."); return; }

        bool course = TroubleRules.CanCourse(l, day);
        foreach (var t in l.traits)
        {
            if (t.good) continue;
            var pair = t.pair;
            float done = l.growthPair == (int)pair ? l.growth : 0f, gain = TroubleRules.TalkGain(r.skillLevel);
            int left = Mathf.CeilToInt((100f - done) / gain);
            Answer(e, BossAnswer.Talk, pair, JobTalkUI.Good, $"Talk about \"{SupervisorRules.Name(pair, false)}\"",
                (done > 0f ? $"{done:0}% there. " : "") + (left <= 1 ? "One more talk should do it." : $"About {left} talks, one a day, and it is gone."));
            if (course) Answer(e, BossAnswer.Course, pair, JobTalkUI.Plain, $"Leadership course for it, ${TroubleRules.CourseCost:N0}", $"Worth two talks. {who} is away for the rest of the shift.");
        }
        if (TroubleRules.Weakness(l) != null && !l.onBest)
            Answer(e, BossAnswer.Warn, null, JobTalkUI.Bad, "Give a warning", $"{TroubleRules.WarnDays} days of best behavior, then the old habits are back. {who} won't like it.");
        if (n > 0) Answer(e, BossAnswer.Back, null, JobTalkUI.Plain, $"Back {who} up", $"{who} is happy. Whoever complained is not.");
        else if (TroubleRules.Weakness(l) == null || respect >= SupervisorRules.StartRespect) Answer(e, BossAnswer.Thank, null, JobTalkUI.Good, $"Thank {who}", "Costs nothing, and lasts all day.");
    }

    private void Note(string s) { var l = JobTalkUI.Text(s, 15, JobTalkUI.Ink); l.style.marginTop = 12f; _card.Add(l); }

    private void Answer(EmployeeIdentity e, BossAnswer a, LeadPair? about, Color color, string text, string means)
    {
        _card.Add(JobTalkUI.Btn(text, color, () =>
        {
            AudioManager.Play("UIClick");
            if (SupervisorTrouble.Answer(e, a, about)) Close();
        }));
        var l = JobTalkUI.Text(means, 14, JobTalkUI.Dim);
        l.style.marginTop = 2f; l.style.marginLeft = 4f;
        _card.Add(l);
    }

    private static string First(EmployeeRecord r) { var n = r.employeeName ?? ""; int i = n.IndexOf(' '); return i > 0 ? n.Substring(0, i) : n; }
}
