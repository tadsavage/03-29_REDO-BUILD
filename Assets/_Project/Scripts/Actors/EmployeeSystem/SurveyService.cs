using System.Collections.Generic;
using GameCore.Hud;
using UnityEngine;

/// <summary>
/// The Associate Insight Survey in the running game (2026-12-23). HR offers it once a week, people fill it in overnight, the forms lie on the desk at
/// 07:00 (<see cref="SurveyUI"/>), and for 3 days the player can talk to people about it and guess which form is theirs. The score changes who applies
/// (<see cref="HiringService"/>). Always optional. Off in HAL blocks.
/// </summary>
public static class SurveyService
{
    public const string ActionTalk = "Talk about the Survey";

    private static SurveyState s_state = new SurveyState();
    public static SurveyState State => s_state;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_state = new SurveyState();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnScene;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene;
    }

    private static void OnScene(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => s_state = new SurveyState();   // new company; a save puts its own back

    public static SurveyState Capture() => s_state;
    public static void Restore(SurveyState s) { s_state = s ?? new SurveyState(); s_state.forms ??= new List<SurveyForm>(); }

    public static bool Active => EmployeeFeelings.Active;
    public static SurveyTalk Of(EmployeeRecord r) => r == null ? null : r.surveyTalk ??= new SurveyTalk();

    // ── where the survey stands ───────────────────────────────────────────────────────────────────────────

    public static bool HasResults => !s_state.running && s_state.forms.Count > 0 && GameWeek.NowMinute >= s_state.resultsAt;
    public static bool Waiting => s_state.running || (s_state.forms.Count > 0 && GameWeek.NowMinute < s_state.resultsAt);
    public static long FollowUpLeft => HasResults ? System.Math.Max(0, s_state.resultsAt + SurveyRules.FollowUpDays * 1440 - GameWeek.NowMinute) : 0;
    public static bool WantsAttention => Active && ((HasResults && !s_state.seen) || Offering);
    public static bool Offering => Active && GameWeek.Today >= s_state.offerDay && WhyNot() == null;

    /// <summary>+1 people want to work here, -1 word got around. 0 without a recent survey.</summary>
    public static int Reputation => Active && HasResults && GameWeek.NowMinute < s_state.resultsAt + SurveyRules.ScoreLastsDays * 1440 ? SurveyRules.Reputation(s_state.score) : 0;

    /// <summary>The score applicants have heard about, -1 without a recent survey.</summary>
    public static int HiringScore => Active && HasResults && GameWeek.NowMinute < s_state.resultsAt + SurveyRules.ScoreLastsDays * 1440 ? s_state.score : -1;

    /// <summary>One line for the Hiring Board, null when nobody is talking about the company.</summary>
    public static string HiringNote => Reputation > 0 ? $"InDread {SurveyRules.Stars(s_state.score):0.0} of 5: more and better applicants"
                                     : Reputation < 0 ? $"InDread {SurveyRules.Stars(s_state.score):0.0} of 5: fewer and weaker applicants" : null;

    public static bool HasHR()
    {
        if (EmployeeRegistry.Instance == null) return false;
        foreach (var e in EmployeeRegistry.Instance.All)
            if (e != null && e.Record != null && e.Record.role == EmployeeRole.HR && e.Record.status == EmploymentStatus.Active && !JobTalkService.HasQuit(e.Record)) return true;
        return false;
    }

    /// <summary>Who gets a form: everyone on the crew for at least a day. HR hands them out and does not fill one in.</summary>
    public static List<EmployeeIdentity> Crew()
    {
        var list = new List<EmployeeIdentity>();
        if (EmployeeRegistry.Instance == null) return list;
        foreach (var e in EmployeeRegistry.Instance.All)
            if (e != null && e.Record != null && !e.SystemManaged && e.Record.role != EmployeeRole.HR && e.Record.status == EmploymentStatus.Active && !e.Record.isInjured
                && !JobTalkService.HasQuit(e.Record) && GameWeek.Today > e.Record.hireGameDay) list.Add(e);
        return list;
    }

    /// <summary>Null = a survey can start now.</summary>
    public static string WhyNot()
    {
        if (!Active) return "Not while HAL is running the place.";
        if (Waiting) return "One is being filled in right now.";
        if (!HasHR()) return "You need an HR person on staff to run it.";
        if (GameWeek.Today < s_state.nextDay) return $"People need a break from surveys until {GameWeek.Label(s_state.nextDay)}.";
        int n = Crew().Count;
        return n < SurveyRules.MinCrew ? $"Needs at least {SurveyRules.MinCrew} people who have been here a day. You have {n}." : null;
    }

    public static bool Start()
    {
        if (WhyNot() != null) return false;
        s_state.running = true;
        s_state.number++;
        s_state.nextDay = s_state.offerDay = GameWeek.Today + SurveyRules.EveryDays;
        SystemsLogWindow.Log($"HR hands out the Associate Insight Survey to {Crew().Count} people. The forms are back tomorrow at 07:00.");
        return true;
    }

    public static void NotNow() => s_state.offerDay = GameWeek.Today + SurveyRules.EveryDays;

    // ── midnight ──────────────────────────────────────────────────────────────────────────────────────────

    public static void NewDay(int day)
    {
        if (!Active || EmployeeRegistry.Instance == null) return;
        foreach (var e in EmployeeRegistry.Instance.All) if (e != null && e.Record != null) JudgePromise(e.Record, day);
        if (s_state.running) Collect();
    }

    private static void JudgePromise(EmployeeRecord r, int day)
    {
        var t = Of(r);
        if (t.promiseDay == 0 || day < t.promiseDay) return;
        t.promiseDay = 0;
        if (JobTalkService.HasQuit(r)) return;
        var f = (Feeling)Mathf.Clamp(t.promiseFeeling, 0, 4);
        if (SurveyRules.PromiseKept(t.promiseFrom, EmployeeFeelings.Get(r, f)))
        {
            EmployeeCareer.Note(r, $"You kept your promise: {EmployeeFeelings.Name(f)}", 1);
            SystemsLogWindow.Log($"{r.employeeName} noticed that you kept your promise.");
            return;
        }
        EmployeeFeelings.Add(r, Feeling.Appreciated, SurveyRules.PromiseBroken);
        EmployeeCareer.Note(r, $"You broke a promise: {EmployeeFeelings.Name(f)}", 2);
        SystemsLogWindow.LogWarning($"You promised {r.employeeName} to fix something and nothing got better. They noticed.");
        TraitLife.PromiseBroken(r);
    }

    private static void Collect()
    {
        s_state.running = false;
        s_state.forms.Clear();
        var used = new HashSet<string>();
        foreach (var e in Crew()) s_state.forms.Add(Fill(e.Record, used));
        for (int i = s_state.forms.Count - 1; i > 0; i--) { int k = Random.Range(0, i + 1); (s_state.forms[i], s_state.forms[k]) = (s_state.forms[k], s_state.forms[i]); }
        s_state.score = SurveyRules.Score(s_state.forms);
        s_state.resultsAt = GameWeek.NowMinute + SurveyRules.ResultsHour * 60;
        s_state.seen = s_state.shared = s_state.fear = false;
    }

    private static SurveyForm Fill(EmployeeRecord r, HashSet<string> used)
    {
        var form = new SurveyForm { author = r.employeeGuid };
        var t = Of(r);
        if (t.liesNext)
        {
            t.liesNext = false;
            for (int i = 0; i < 5; i++) form.answers[i] = 2;
            form.comment = SurveyLines.Scared[Random.Range(0, SurveyLines.Scared.Length)];
            return form;
        }
        var best = Feeling.Safe;
        foreach (var f in EmployeeFeelings.All)
        {
            form.answers[(int)f] = SurveyRules.Answer(EmployeeFeelings.Get(r, f), Random.Range(-1f, 1f));
            if (EmployeeFeelings.Get(r, f) > EmployeeFeelings.Get(r, best)) best = f;
        }
        var worst = EmployeeFeelings.Worst(r);
        form.comment = SurveyLines.Pick(AuthorOf(r), worst, EmployeeFeelings.Get(r, worst), best, EmployeeFeelings.Get(r, best), s_state.fear, used, () => Random.value);
        return form;
    }

    private static SurveyAuthor AuthorOf(EmployeeRecord r)
    {
        var p = r.shiftPlan;
        var a = new SurveyAuthor
        {
            role = r.role,
            scheduled = p != null && p.HasAny,
            daysHere = GameWeek.Today - r.hireGameDay,
            lovesOvertime = EmployeeTraits.OvertimeAttitude(r) > 0, hatesOvertime = EmployeeTraits.OvertimeAttitude(r) < 0,
            grumpy = EmployeeTraits.Has(r, TraitPair.Outlook, false), sensitive = EmployeeTraits.Has(r, TraitPair.Skin, false),
            creatureOfHabit = EmployeeTraits.HabitFactor(r) > 1f,
        };
        if (!a.scheduled) return a;
        int night = 0;
        for (int d = 0; d < 7; d++) if (p.StartOn(d) >= 0 && GameWeek.IsNightStart(p.StartOn(d))) night++;
        a.nights = night * 2 > p.ShiftCount;
        a.weekends = p.StartOn(0) >= 0 && p.StartOn(6) >= 0;
        a.jumpyStarts = p.StartSpreadMinutes > 120;
        a.sixDays = p.ShiftCount >= 6;
        return a;
    }

    // ── talking about it ──────────────────────────────────────────────────────────────────────────────────

    /// <summary>Null = they can be spoken to about the survey now.</summary>
    public static string WhyNoTalk(EmployeeIdentity e)
    {
        if (e == null || e.Record == null) return "They are not here.";
        string name = e.Record.employeeName;
        if (!Active) return "Not while HAL is running the place.";
        if (!HasResults) return "There are no survey results to talk about.";
        if (FollowUpLeft <= 0) return "The follow-up time for this survey is over.";
        if (JobTalkService.HasQuit(e.Record)) return $"{name} has already quit.";
        if (e.Record.role == EmployeeRole.HR) return "HR handed out the forms and did not fill one in.";
        if (!ShiftDutyService.IsOnProperty(e)) return $"{name} is not at work.";
        return Of(e.Record).talkedNumber == s_state.number ? $"You already talked to {name} about this survey." : null;
    }

    /// <summary>The Actions menus. True if it was ours.</summary>
    public static bool TryAction(string action, EmployeeIdentity e)
    {
        if (action != ActionTalk) return false;
        string no = WhyNoTalk(e);
        if (no != null) UIToast.Show(no, 3f); else SurveyUI.OpenTalk(e.Record.employeeGuid);
        return true;
    }

    /// <summary>formIndex = the form the player thinks is theirs. Returns what they say and what the player learns.</summary>
    public static (string say, string note, bool right) Talk(EmployeeIdentity e, int formIndex, SurveyStyle style)
    {
        string no = WhyNoTalk(e);
        if (no != null) return (null, no, false);
        var r = e.Record; var t = Of(r);
        var form = formIndex >= 0 && formIndex < s_state.forms.Count ? s_state.forms[formIndex] : null;
        bool right = form != null && !form.solved && form.author == r.employeeGuid;
        var worst = EmployeeFeelings.Worst(r);
        float worstValue = EmployeeFeelings.Get(r, worst);
        t.talkedNumber = s_state.number;
        if (right) { form.solved = true; form.solvedName = r.employeeName; }

        EmployeeFeelings.Add(r, Feeling.Appreciated, SurveyRules.AppreciatedChange(style, right, worstValue));
        EmployeeFeelings.Add(r, Feeling.Fun, SurveyRules.FunChange(style, right, worstValue));
        string first = r.employeeName, say, note;
        switch (style)
        {
            case SurveyStyle.Listen:
                EmployeeMorale.Change(r, right ? 4f : 2f, "You listened");
                say = (right ? "Yeah, that's mine. Thanks for asking. " : "Not my form, but since you ask. ") + Confession(worst, worstValue);
                note = (right ? "Right person: double effect. " : "Wrong form, but listening always helps. ") + EmployeeFeelings.Why(r, worst);
                break;
            case SurveyStyle.Praise:
                bool angry = worstValue < SurveyRules.AngryUnder;
                if (!angry) EmployeeMorale.Change(r, right ? 4f : 2f, "Praise");
                say = angry ? "Nice words. Do they come with a solution?" : right ? "You read my form AND you're nice about it? Who are you?" : "Oh! Wow. Okay. I'll put that on the fridge.";
                note = angry ? $"{first} is too angry about something for compliments." : right ? "Right person: double effect." : "That did them good.";
                break;
            case SurveyStyle.Promise:
                t.promiseDay = GameWeek.Today + SurveyRules.PromiseDays;
                t.promiseFeeling = (int)worst; t.promiseFrom = SurveyRules.PromiseFrom(worst, worstValue);
                EmployeeCareer.Note(r, $"You promised to fix: {EmployeeFeelings.Name(worst)}");
                say = "You'll fix it? Really? I'm telling my mother.";
                note = $"{EmployeeFeelings.Name(worst)} must be better by the end of {GameWeek.Label(t.promiseDay - 1)}. {EmployeeFeelings.Why(r, worst)}";
                break;
            default:
                t.liesNext = true;
                t.pushedUntil = GameWeek.NowMinute + SurveyRules.PushedMinutes;
                if (right) s_state.fear = true;
                EmployeeMorale.Change(r, -4f, "Shouted at");
                EmployeeCareer.Note(r, "Was told off over the survey", 2);
                say = right ? "How did you know it was me?" : "What form? I didn't write that. I don't even own a pen!";
                note = "Works 10% faster for a day, out of fear." + (right ? " Word gets around: the next forms will give less away." : "");
                break;
        }
        WorldSpeechBubbles.Show(e.transform, say, 7f);
        SystemsLogWindow.Log($"You talked to {first} about the survey. {note}");
        return (say, note, right);
    }

    private static string Confession(Feeling f, float v) => v >= SurveyRules.AgreeAt ? "Honestly? I'm good. I like it here." : f switch
    {
        Feeling.Safe => "I don't feel safe out there.",
        Feeling.Paid => "It's the money. It's always the money.",
        Feeling.Schedule => "It's my hours. They don't fit my life.",
        Feeling.Appreciated => "I just want somebody to notice I'm here.",
        _ => "It's so boring that I talk to the pallets.",
    };

    public static void ShareNews()
    {
        if (!HasResults || s_state.shared || Reputation <= 0) return;
        s_state.shared = true;
        foreach (var e in Crew()) EmployeeFeelings.Add(e, Feeling.Appreciated, SurveyRules.SharedLift);
        SystemsLogWindow.Log($"You told the crew about the survey score of {s_state.score}. They like working for a winner.");
    }

    public static float PaceFactor(EmployeeRecord r) => r?.surveyTalk != null && r.surveyTalk.pushedUntil > 0 && r.surveyTalk.pushedUntil > GameWeek.NowMinute ? SurveyRules.PushedPace : 1f;

    // ── alerts ────────────────────────────────────────────────────────────────────────────────────────────

    public static string LeftText(long minutes) => minutes >= 1440 ? $"{minutes / 1440}d {minutes % 1440 / 60}h left" : minutes >= 60 ? $"{minutes / 60}h left" : "less than an hour left";

    /// <summary>Once a second from HudAlertsRuntime, inside its sweep.</summary>
    public static void KeepAlerts()
    {
        if (!Active) return;
        if (Offering)
            HudAlerts.Keep("survey:offer", HudAlertLevel.Warning, "HR recommends a survey", "Find out how the crew really feels. Anonymous, of course.", null, SurveyUI.Open, "Click to decide");
        else if (HasResults && !s_state.seen)
            HudAlerts.Keep("survey:in", HudAlertLevel.Warning, "The survey results are in", $"{s_state.forms.Count} forms are waiting on your desk.", null, SurveyUI.Open, "Click to read them");
        else if (FollowUpLeft > 0)
            HudAlerts.Keep("survey:talk", HudAlertLevel.Warning, "Follow up on the survey", LeftText(FollowUpLeft) + ". Somebody's Actions menu > Talk about the Survey.", null, SurveyUI.Open, "Click to read the forms");
    }
}
