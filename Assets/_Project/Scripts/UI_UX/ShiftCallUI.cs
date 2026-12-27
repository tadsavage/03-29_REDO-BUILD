using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Two windows for the end of a shift (2026-12-27, <see cref="ShiftCallService"/>): the supervisor's "we're not done yet" with the overtime buttons, and the morning-after
/// "closed for the night" when trucks left. Both pause the game (Mr Savage wants to be told) and go on at the speed it had.
/// </summary>
public class ShiftCallUI : MonoBehaviour
{
    private static ShiftCallUI s_instance;
    private UIDocument _doc;
    private VisualElement _card;
    private float _speed = 1f;

    private static readonly Color Gold = new Color(1f, 0.86f, 0.55f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_instance = null;

    public static bool IsOpen => s_instance != null && s_instance._card != null;

    /// <summary>A load: gone, without touching the game speed.</summary>
    public static void Drop()
    {
        if (!IsOpen) return;
        s_instance._card.RemoveFromHierarchy();
        s_instance._card = null;
    }

    private static void Close()
    {
        if (!IsOpen) return;
        Drop();
        if (Time.timeScale == 0f) Time.timeScale = s_instance._speed;
    }

    private static VisualElement Open(string name, string title, System.Action close)
    {
        if (s_instance == null)
        {
            var go = new GameObject("[ShiftCallUI]") { hideFlags = HideFlags.HideInHierarchy };
            go.SetActive(false);   // settings first, then on: a document enabled without them asserts later
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<ShiftCallUI>();
            s_instance._doc = go.AddComponent<UIDocument>();
            s_instance._doc.panelSettings = SharedPanelSettings.Find();
            s_instance._doc.sortingOrder = UILayers.WindowAboveHud + 3f;
            go.SetActive(true);
        }
        Drop();
        if (Time.timeScale > 0f) s_instance._speed = Mathf.Min(Time.timeScale, 10f);   // never back to the night skip's 100x
        Time.timeScale = 0f;
        var root = s_instance._doc.rootVisualElement;
        JobTalkUI.Center(root);
        s_instance._card = JobTalkUI.Card(name, 600f);
        root.Add(s_instance._card);
        s_instance._card.Add(JobTalkUI.TitleRow(title, close));
        return s_instance._card;
    }

    private static Label Line(VisualElement card, string text, int size, Color color, float top)
    {
        var l = JobTalkUI.Text(text, size, color);
        l.style.marginTop = top;
        card.Add(l);
        return l;
    }

    private static void List(VisualElement card, List<string> lines)
    {
        for (int i = 0; i < lines.Count && i < 6; i++) Line(card, lines[i], 16, JobTalkUI.Ink, i == 0 ? 12f : 4f);
        if (lines.Count > 6) Line(card, $"... and {lines.Count - 6} more", 15, JobTalkUI.Dim, 4f);
    }

    public static void ShowCall(ShiftCallService.Call call)
    {
        var r = call.boss.Record;
        void No() { Close(); ShiftCallService.SendHome(call); AudioManager.Play("UIClick"); }
        var card = Open("shift-call", ShiftCallService.Title(r), No);
        AudioManager.Play("UI_Open");
        Line(card, $"\"{call.line}\"", 18, Gold, 8f);
        int n = call.jobs.Count;
        Line(card, $"{n} trailer{(n == 1 ? "" : "s")} won't be done when the crew goes home at {GameWeek.Clock((int)(call.gap % 1440))}. The next crew is in on {GameWeek.Label((int)(call.back / 1440) + 1)} at {GameWeek.Clock((int)(call.back % 1440))}.", 15, JobTalkUI.Dim, 8f);
        List(card, call.jobs.ConvertAll(j => j.text));
        int best = call.Suggested;
        foreach (int hours in EmployeeOvertimeService.HourChoices)
        {
            int h = hours, people = ShiftCallService.Crew(call, h).Count;
            if (people == 0) continue;
            card.Add(JobTalkUI.Btn($"Stay {h} hours: ask {people} {(people == 1 ? "person" : "people")}, up to ${ShiftCallService.Cost(call, h):N0}" + (h == best ? "  (should do it)" : ""), h == best ? JobTalkUI.Good : JobTalkUI.Plain,
                () => { Close(); ShiftCallService.Stay(call, h); AudioManager.Play("UIClick"); }));
        }
        card.Add(JobTalkUI.Btn("Send them home", JobTalkUI.Bad, No));
        Line(card, "With nobody here to load, the drivers leave when their deadline passes.", 14, JobTalkUI.Dim, 6f);
    }

    public static void ShowClosed(ShiftCallState s, List<string> left)
    {
        bool warned = s.warnedUntil > s.leftSince;
        int n = left.Count;
        var card = Open("shift-closed", "Closed for the night", Close);
        AudioManager.Play("HalAlert");
        Line(card, $"{n} truck{(n == 1 ? "" : "s")} left because there was no one on shift to load. We closed down for the night." + (warned ? "" : " Way to go, dummy."), 18, Gold, 8f);
        List(card, left);
        string who = "Supervisor " + s.bossName;
        Line(card, warned ? (s.overtimeUntil > 0 ? $"{who} warned you, and the crew stayed until {GameWeek.Clock((int)(s.overtimeUntil % 1440))}. It was not enough." : $"{who} did warn you before the crew went home.")
            : s.sawSupervisor ? "Nobody saw this one coming." : "There was no supervisor on shift. One would have come to you an hour before the crew went home.", 15, JobTalkUI.Dim, 12f);
        card.Add(JobTalkUI.Btn(warned ? "OK" : "I deserved that", JobTalkUI.Plain, () => { Close(); AudioManager.Play("UIClick"); }));
    }
}
