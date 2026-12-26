using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

/// <summary>
/// The meeting (2026-12-23). A supervisor fetches the person (or they go by themselves), they sit down across from HR, the game stops, the camera flies in and
/// HR asks three questions (<see cref="HrMeetingUI"/>). The boss signs, lets it go or takes it a step further. HR not in = sent home, and HR first thing on the
/// next shift they are both there. The open sheet is on the record, so a game saved in the middle simply does the meeting again.
/// </summary>
public partial class HrService
{
    private enum Step { Fetch, Walk, Sit, Talk, Quiet }

    private sealed class Meeting
    {
        public EmployeeIdentity e, hr, sup;
        public HrOffice office;
        public WriteUp sheet;
        public Step step;
        public long since;      // game minute this step began
        public float at;        // Time.time this step began
        public int tries;
        public bool called;     // the supervisor said it / they are walking
        public HrTalk talk;
    }

    private static Meeting s_meeting;

    private const string OnlyFinalKey = "Hr.OnlyFinal";
    /// <summary>The player only wants to sit in on final warnings and firings; the rest is signed without stopping the game.</summary>
    public static bool OnlyFinal { get => PlayerPrefs.GetInt(OnlyFinalKey, 0) == 1; set => PlayerPrefs.SetInt(OnlyFinalKey, value ? 1 : 0); }

    /// <summary>In one of the two chairs of a meeting: the talking clips own the body.</summary>
    public static bool OwnsBody(EmployeeIdentity e) => e != null && s_meeting != null && s_meeting.step >= Step.Sit && (s_meeting.e == e || s_meeting.hr == e);
    public static bool InMeeting => s_meeting != null;

    /// <summary>The step this sheet leads to if the boss just signs.</summary>
    public static HrStep NextStep(EmployeeRecord r, WriteUp w) => HrRules.Next(Of(r).step, w.what, w.soft);

    private static EmployeeIdentity HrAtDesk()
    {
        foreach (var e in Staff()) if (BuyerService.IsAtDesk(e) && HrOffice.For(e) != null) return e;
        return null;
    }

    private static void TickMeeting(long now)
    {
        if (s_meeting != null) { Advance(s_meeting, now); return; }
        if (now < s_state.nextMeetingAt || !Open) return;
        var hr = HrAtDesk();
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            var w = e != null && e.Record != null ? OpenSheet(e.Record) : null;
            if (w == null || !OnTheClock(e) || IsHeld(e) || CrewStage.IsHeld(e) || AccidentService.IsHeld(e) || BreakService.IsOnRealBreak(e) || JobTalkService.HasQuit(e.Record)) continue;
            if (hr != null && e != hr) { Begin(e, hr, w, now); return; }
            if (hr == null && NoHr(e, w, now)) return;   // the list may have changed
        }
    }

    /// <summary>HR is not in. Due within two hours: wait. Otherwise home they go, once, unless nobody else can do the job; two days without HR = signed on the floor.</summary>
    private static bool NoHr(EmployeeIdentity e, WriteUp w, long now)
    {
        if (GameWeek.Today - w.day >= HrRules.WaitDays)
        {
            Decide(e, w, BossCall.Sign, null, RollMood(e.Record));
            return true;
        }
        if (w.sentHome || OnlyOneFor(e, now)) return false;
        foreach (var hr in Staff()) for (int m = 0; m <= 120; m += 30) if (ShiftClock.ShouldBeWorking(hr.Record, now + m)) return false;
        if (!BreakService.IsBetweenJobs(e)) return false;
        w.sentHome = true;
        WorldSpeechBubbles.Show(e.transform, HrLines.Pick(HrLines.SentHome, Random.value), 5f);
        SystemsLogWindow.Log($"HR is not in: {e.Record.employeeName} is sent home and sees HR on the next shift.");
        EmployeeOvertimeService.SendHomeNow(e.Record, now);
        return true;
    }

    private static void Begin(EmployeeIdentity e, EmployeeIdentity hr, WriteUp w, long now)
    {
        EmployeeIdentity sup = null; float best = float.MaxValue;
        foreach (var s in WithRole(EmployeeRole.Supervisor))
        {
            float d = (s.transform.position - e.transform.position).sqrMagnitude;
            if (s != e && OnTheClock(s) && !SupervisorTalks.IsBoss(s) && d < best) { best = d; sup = s; }
        }
        s_meeting = new Meeting { e = e, hr = hr, sup = sup, office = HrOffice.For(hr), sheet = w, since = now, at = Time.time };
        s_patrols.Remove(sup != null ? sup : e);
    }

    private static void Go(EmployeeIdentity e, Vector3 to)
    {
        var nav = e != null ? e.GetComponent<AiNavigation>() : null;
        if (nav == null) return;
        nav.CancelSeekPosition(); nav.SetTaskBusy(true);
        nav.SeekPosition(to, () => { });
    }

    private static float Flat(Vector3 a, Vector3 b) => SameFloor.Distance(a, b);

    private static void Next(Meeting m, Step s, long now) { m.step = s; m.since = now; m.at = Time.time; m.tries = 0; }

    private static void Advance(Meeting m, long now)
    {
        if (m.e == null || !BreakService.IsFit(m.e) || ShiftDutyService.IsOffDuty(m.e) || m.hr == null || !BuyerService.IsAtDesk(m.hr) || m.office == null || m.office.Visitor == null || !m.sheet.open)
        { CallOff(); return; }
        if (m.sup != null && !OnTheClock(m.sup)) m.sup = null;

        switch (m.step)
        {
            case Step.Fetch:
                if (now - m.since > 90) { CallOff(); return; }   // never a free moment: later
                if (m.sup != null && !m.called)
                {
                    // The supervisor walks up to them first.
                    bool near = Flat(m.sup.transform.position, m.e.transform.position) < 3.5f;
                    if (!near && now - m.since < 25) { var nav = m.sup.GetComponent<AiNavigation>(); if (nav != null && !nav.IsSeekingTask) Go(m.sup, m.e.transform.position); return; }
                    if (!BreakService.IsBetweenJobs(m.e)) return;
                    m.called = true; m.at = Time.time;
                    m.sup.GetComponent<AiNavigation>()?.CancelSeekPosition();
                    WorldSpeechBubbles.Show(m.sup.transform, HrLines.Pick(HrLines.SupervisorCalls, Random.value), 4f);
                    return;
                }
                if (!BreakService.IsBetweenJobs(m.e) || (m.called && Time.time - m.at < 2.5f)) return;
                if (m.e.AssignedSlot != null) BreakService.StepOffMachine(m.e);
                WorldSpeechBubbles.Show(m.e.transform, HrLines.Pick(HrLines.CalledIn, Random.value), 5f);
                Intercom.Say(Intercom.ComeToOffice);
                Next(m, Step.Walk, now);
                Go(m.e, m.office.VisitorPoint);
                if (m.sup != null) Go(m.sup, m.office.DoorPoint);
                break;

            case Step.Walk:
                if (Flat(m.e.transform.position, m.office.VisitorPoint) > 0.8f && now - m.since < 45)
                {
                    var nav = m.e.GetComponent<AiNavigation>();
                    if (nav != null && nav.IsSeekingTask) return;
                    if (++m.tries <= 5) { Go(m.e, m.office.VisitorPoint); return; }
                }
                Place(m.e, m.office.VisitorPoint);
                m.e.GetComponent<AiNavigation>()?.CancelSeekPosition();
                if (!BreakActivity.For(m.e).SitAcross(m.office.Visitor)) { CallOff(); return; }
                var at = BreakActivity.Get(m.hr);
                if (at != null) at.Talking = true;
                Next(m, Step.Sit, now);
                break;

            case Step.Sit:
                if (Time.time - m.at < 2f || ConfirmationModal.IsOpen || UIModalGuard.IsBlockingWorld) return;
                m.talk = HrTalk.Write(m.e.Record, m.sheet, RollMood(m.e.Record));
                if (OnlyFinal && NextStep(m.e.Record, m.sheet) < HrStep.Final) { Next(m, Step.Quiet, now); return; }
                Next(m, Step.Talk, now);
                HrMeetingUI.Begin(m.e, m.hr, m.office, m.sheet, m.talk, call => Decide(m.e, m.sheet, call, m.hr, m.talk.Mood));
                break;

            case Step.Talk:
                if (!HrMeetingUI.InSession) CallOff();   // something else closed it: they come back later
                break;

            case Step.Quiet:
                float t = Time.time - m.at;
                int line = (int)(t / 4f);
                if (line > m.tries && line <= 3) { m.tries = line; WorldSpeechBubbles.Show(m.e.transform, line == 1 ? m.talk.What : line == 2 ? m.talk.Why : m.talk.Will, 3.8f); }
                if (t > 17f) Decide(m.e, m.sheet, BossCall.Sign, m.hr, m.talk.Mood);
                break;
        }
    }

    private void TickTalk()
    {
        if (s_meeting != null && s_meeting.step == Step.Talk && s_meeting.e == null) CallOff();
    }

    private static void Place(EmployeeIdentity e, Vector3 at)
    {
        if (Flat(e.transform.position, at) < 0.8f) return;
        if (NavMesh.SamplePosition(at, out var hit, 1.5f, NavMesh.AllAreas)) at = hit.position;
        var agent = e.GetComponent<NavMeshAgent>();
        e.transform.position = at;
        if (agent != null && agent.isActiveAndEnabled) agent.Warp(at);
    }

    /// <summary>Everybody up and back to work; the sheet stays as it is.</summary>
    private static void CallOff()
    {
        var m = s_meeting;
        if (m == null) return;
        s_meeting = null;
        s_state.nextMeetingAt = GameWeek.NowMinute + (m.sheet.open ? 30 : HrRules.GapMinutes);
        HrMeetingUI.Close();
        if (m.hr != null) { var a = BreakActivity.Get(m.hr); if (a != null) a.Talking = false; Quiet(m.hr); }
        if (m.sup != null) m.sup.GetComponent<AiNavigation>()?.CancelSeekPosition();
        if (m.e == null) return;
        Quiet(m.e);
        var guest = BreakActivity.Get(m.e);
        if (guest != null && guest.IsGuest) guest.Abort();
        if (m.step != Step.Fetch && BreakService.IsFit(m.e) && !ShiftDutyService.IsOffDuty(m.e) && m.e.Record.status == EmploymentStatus.Active && !JobTalkService.HasQuit(m.e.Record)) ShiftDutyService.GoToWork(m.e);
    }

    private static void Quiet(EmployeeIdentity e)
    {
        var clips = e.GetComponent<MoodClipPlayer>();
        if (clips != null) { clips.Unscaled = false; clips.Stop(true); }
    }

    private static HrMood RollMood(EmployeeRecord r) => HrRules.Mood(r.morale, EmployeeTraits.Has(r, TraitPair.Skin, false), EmployeeTraits.Has(r, TraitPair.Skin, true),
        EmployeeTraits.Has(r, TraitPair.Outlook, true), EmployeeTraits.Has(r, TraitPair.Outlook, false), Random.value);

    // ── the decision ──────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Signed, torn up or a step harder. Moves them up the ladder, does what it does to people's feelings, and lets them go when that was the last step.</summary>
    private static void Decide(EmployeeIdentity e, WriteUp w, BossCall call, EmployeeIdentity hr, HrMood mood)
    {
        var r = e.Record; var f = Of(r);
        int day = GameWeek.Today;
        GrowthService.Award(hr, GrowthRules.HrMeeting);
        var step = NextStep(r, w);
        if (call == BossCall.Harder) step = HrRules.Harder(step);
        w.open = false; w.mood = mood; w.letOff = call == BossCall.LetOff; w.step = call == BossCall.LetOff ? HrStep.None : step;
        w.hrName = hr != null ? hr.Record.employeeName : null;
        if (string.IsNullOrEmpty(w.comment)) w.comment = HrLines.Pick(HrLines.Comment[mood], Random.value);
        string name = r.employeeName, what = HrRules.Name(w.what).ToLowerInvariant();

        var (appreciated, sting) = HrRules.Sting(step, call);
        EmployeeFeelings.Add(r, Feeling.Appreciated, appreciated);
        EmployeeMorale.AddMood(r, sting);
        if (call == BossCall.LetOff)
        {
            EmployeeCareer.Note(r, $"The boss tore up a write-up ({what})", 1);
            SystemsLogWindow.Log($"You let {name} off the hook. No paper, no file.");
            int sour = 0;
            foreach (var o in EmployeeRegistry.Instance.All)
                if (o != null && o != e && o.Record?.hr != null && !o.SystemManaged && HrRules.Scared(o.Record.hr, day)) { sour++; EmployeeFeelings.Add(o, Feeling.Appreciated, HrRules.FavouriteHit); }
            if (sour > 0) SystemsLogWindow.LogWarning($"{sour} {(sour == 1 ? "person who was" : "people who were")} written up this week heard that {name} got away with it.");
            CallOff();
            return;
        }

        f.step = step; f.stepDay = day;
        EmployeeCareer.Note(r, $"{HrRules.Name(step)}: {what}", 2);
        if (call == BossCall.Harder)
            foreach (var o in EmployeeRegistry.Instance.All) if (o != null && o != e && o.Record != null && !o.SystemManaged) EmployeeFeelings.Add(o, Feeling.Appreciated, HrRules.TooHardHit);

        if (step == HrStep.Termination)
        {
            SystemsLogWindow.LogWarning($"{name} is fired: {what}, and that was the last step.");
            CallOff();
            WorldSpeechBubbles.Show(e.transform, HrLines.Pick(HrLines.Fired, Random.value), 6f);
            EmployeeTerminationService.Terminate(e);
            return;
        }
        SystemsLogWindow.Log($"{name} signed a {HrRules.Name(step).ToLowerInvariant()}: {what}.");
        bool quits = Random.value < HrRules.QuitAtDeskChance(r.morale, mood);
        CallOff();
        WorldSpeechBubbles.Show(e.transform, HrLines.Pick(quits ? HrLines.QuitAtDesk : HrLines.Signed, Random.value), 6f);
        if (quits) JobTalkService.QuitNow(e, "got written up and quit on the spot");
    }

    /// <summary>Test and future use: this person has this on HR's desk now.</summary>
    public static void HurrySheets() => s_state.nextMeetingAt = 0;
}

/// <summary>What gets said in one meeting. Only true things about the person.</summary>
public sealed class HrTalk
{
    public HrMood Mood;
    public string AskWhat, What, AskWhy, Why, AskWill, Will, Comment;

    private static readonly List<string> s_used = new();

    private static string New(string[] from)
    {
        var fresh = new List<string>();
        foreach (var l in from) if (!s_used.Contains(l)) fresh.Add(l);
        string s = HrLines.Pick(fresh.Count > 0 ? fresh.ToArray() : from, Random.value);
        s_used.Remove(s); s_used.Add(s);
        if (s_used.Count > 60) s_used.RemoveAt(0);
        return s;
    }

    public static HrTalk Write(EmployeeRecord r, WriteUp w, HrMood mood)
    {
        var facts = Facts(r);
        bool history = facts.Count > 0 && Random.value < 0.45f;
        var t = new HrTalk
        {
            Mood = mood, AskWhat = New(HrLines.AskWhat), What = New(HrLines.What[w.what]), AskWhy = New(HrLines.AskWhy),
            Why = history ? New(HrLines.True[facts[Random.Range(0, facts.Count)]]) : New(HrLines.Why[mood]),
            AskWill = New(HrLines.AskWill), Will = New(HrLines.Will[mood]), Comment = New(HrLines.Comment[mood]),
        };
        w.mood = mood; w.comment = t.Comment;
        return t;
    }

    public static List<HrLines.Fact> Facts(EmployeeRecord r)
    {
        var l = new List<HrLines.Fact>();
        var t = JobTalkService.Of(r); var f = HrService.Of(r); var c = EmployeeCareer.Of(r);
        bool History(string part) { foreach (var h in c.history) if (h.text != null && h.text.Contains(part)) return true; return false; }
        if (History("turned down for a raise") || History("Asked for a raise and got no answer")) l.Add(HrLines.Fact.AskedForRaise);
        if (History("promised a raise and did not get it")) l.Add(HrLines.Fact.BrokenPromise);
        if (r.hourlyWage > 0f && r.hourlyWage < EmployeeFeelings.GoingRate(r) * 0.92f) l.Add(HrLines.Fact.Underpaid);
        if (r.fatigue >= 70f) l.Add(HrLines.Fact.Exhausted);
        if (!BreakService.AnyRoom()) l.Add(HrLines.Fact.NoBreakRoom);
        if (History("Recovered and back")) l.Add(HrLines.Fact.HurtHere);
        int before = 0; foreach (var s in f.sheets) if (!s.open && !s.letOff) before++;
        if (before == 0) l.Add(HrLines.Fact.CleanFile); else if (before >= 3) l.Add(HrLines.Fact.LongFile);
        if (c.careerOvertimeMinutes >= 600) l.Add(HrLines.Fact.Overtime);
        int days = GameWeek.Today - r.hireGameDay;
        if (days <= 3) l.Add(HrLines.Fact.NewHere); else if (days >= 30) l.Add(HrLines.Fact.LongTime);
        if (t.stage >= 2) l.Add(HrLines.Fact.LookingAround);
        return l;
    }
}
