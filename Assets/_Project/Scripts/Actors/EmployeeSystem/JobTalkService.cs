using System.Collections.Generic;
using GameCore.Hud;
using UnityEngine;

/// <summary>
/// Raises and quitting in the running game (2026-12-23). Every game midnight (<see cref="NewDay"/>, from ShiftDutyService) people
/// ask for money, lose patience, give notice or go; <see cref="JobTalkRules"/> decides. The window is <see cref="JobTalkUI"/>, the alert
/// cards come from HudAlertsRuntime. Someone who has quit simply has no more shifts (<see cref="ShiftClock.ShouldBeWorking"/>): they finish
/// the job in hand, walk to their car and drive off like any evening, and leave the staff list once they are gone. Off in HAL blocks.
/// </summary>
public static class JobTalkService
{
    public const string ActionRaise = "Give a Raise";

    private static readonly string[] PartingLines =
    {
        "Take this job and shove it... in lane 2B, where I put everything else.",
        "I'd say it's been fun, but HR told me not to lie.",
        "Tell the forklift I'll miss it. Only the forklift.",
        "My last act as an employee is walking slowly to my car.",
        "I've stacked my last pallet of canned beets. I'm free.",
        "I left a note in the suggestion box. It's my badge.",
    };

    public static bool Active => EmployeeFeelings.Active;

    public static JobTalk Of(EmployeeRecord r) => r == null ? null : r.jobTalk ??= new JobTalk();

    public static float RaiseTo(EmployeeRecord r) => JobTalkRules.RaiseTo(r.hourlyWage, EmployeeFeelings.GoingRate(r));

    public static bool IsSulking(EmployeeRecord r) => r?.jobTalk != null && r.jobTalk.sulkUntilDay > GameWeek.Today;

    /// <summary>They have quit (now or in a few hours): nothing left to talk about.</summary>
    public static bool HasQuit(EmployeeRecord r) => r?.jobTalk != null && r.jobTalk.quitAtMinute != 0;

    private static bool Counts(EmployeeIdentity e) =>
        e != null && e.Record != null && !e.SystemManaged && e.Record.status == EmploymentStatus.Active && !e.Record.isInjured
        && e.Record.hourlyWage > 0f;

    // ── midnight ──────────────────────────────────────────────────────────────────────────────────────────

    public static void NewDay(int day)
    {
        if (!Active || EmployeeRegistry.Instance == null) return;
        var crew = new List<EmployeeIdentity>();
        foreach (var e in EmployeeRegistry.Instance.All) if (Counts(e)) crew.Add(e);
        // Random order, so the crew-wide pause does not always favour the same people.
        for (int i = crew.Count - 1; i > 0; i--) { int k = Random.Range(0, i + 1); (crew[i], crew[k]) = (crew[k], crew[i]); }

        foreach (var e in crew)
        {
            var t = Of(e.Record);
            if (t.asking && day > t.askedDay) Answer(e.Record, RaiseAnswer.Ignored);
        }

        int lastTrouble = LastTroubleDay();
        foreach (var e in crew)
        {
            var r = e.Record; var t = Of(r);
            var step = JobTalkRules.Midnight(t, r.morale, day, lastTrouble == 0 || day - lastTrouble >= JobTalkRules.CrewPauseDays,
                RomanceService.IsMarried(r) ? Mathf.Min(0.999f, Random.value / RomanceRules.MarriedQuit) : Random.value);   // married to a coworker: hardly ever leaves
            switch (step)
            {
                case QuitStep.LooksAround:
                    EmployeeCareer.Note(r, "Seen updating a resume", 2);
                    break;
                case QuitStep.GivesNotice:
                    lastTrouble = day; t.asking = t.promised = false; t.promiseDay = 0;
                    EmployeeCareer.Note(r, "Gave notice", 2);
                    SystemsLogWindow.LogWarning($"{r.employeeName} gave notice. Last day: {GameWeek.Label(t.lastDay)}.");
                    break;
                case QuitStep.WalksOut:
                    lastTrouble = day;
                    Quit(e, "walked out without notice");
                    break;
                case QuitStep.Leaves:
                    Quit(e, "has worked their last shift and quit");
                    break;
                case QuitStep.Stays:
                    EmployeeCareer.Note(r, "Took back their notice", 1);
                    SystemsLogWindow.Log($"{r.employeeName} feels better about this place and is staying after all.");
                    break;
            }
        }

        // Money talks: one person at a time in the whole crew. A promise that falls due comes first.
        EmployeeIdentity next = null;
        foreach (var e in crew)
        {
            var t = Of(e.Record);
            if (t.asking) return;
            if (t.promiseDay == 0 || t.stage >= 3 || t.quitAtMinute != 0) continue;
            if (day < t.promiseDay) return;   // still waiting for the promised talk
            next = e; break;
        }
        bool promised = next != null;
        if (!promised)
            foreach (var e in crew)
                if (JobTalkRules.WantsRaise(Of(e.Record), EmployeeFeelings.Paid(e.Record), day - e.Record.hireGameDay, e.Record.skillLevel, day, TraitEffects.RaiseGap(e.Record))
                    && (!RomanceService.IsMarried(e.Record) || Random.value < RomanceRules.MarriedRaise)
                    && (next == null || EmployeeFeelings.Paid(e.Record) < EmployeeFeelings.Paid(next.Record))) next = e;
        if (next == null) return;
        JobTalkRules.Ask(Of(next.Record), next.Record.skillLevel, day);
        Of(next.Record).promised = promised;
        SystemsLogWindow.Log(promised ? $"{next.Record.employeeName} is back about that raise you promised to talk about."
                                      : $"{next.Record.employeeName} wants a word about money.");
    }

    /// <summary>The last day anybody gave notice or walked out, former staff included.</summary>
    private static int LastTroubleDay()
    {
        int d = 0;
        foreach (var e in EmployeeRegistry.Instance.All) if (e != null && e.Record?.jobTalk != null) d = Mathf.Max(d, e.Record.jobTalk.noticeDay);
        if (FormerEmployeeArchive.Instance != null)
            foreach (var r in FormerEmployeeArchive.Instance.All) if (r?.jobTalk != null) d = Mathf.Max(d, r.jobTalk.noticeDay);
        return d;
    }

    // ── answers ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The player's answer to a request, a raise out of the blue, or a raise to keep someone who gave notice.</summary>
    public static void Answer(EmployeeRecord r, RaiseAnswer a)
    {
        if (r == null || HasQuit(r)) return;
        var t = Of(r);
        bool promised = t.promised, leaving = t.stage >= 3;
        float full = RaiseTo(r), half = JobTalkRules.HalfWay(r.hourlyWage, full);
        bool thick = EmployeeTraits.Has(r, TraitPair.Skin, true);
        bool touchy = EmployeeTraits.Has(r, TraitPair.Skin, false) || EmployeeTraits.Has(r, TraitPair.Outlook, false);
        var how = JobTalkRules.Answer(t, a, thick, touchy, GameWeek.Today);
        EmployeeFeelings.Add(r, Feeling.Appreciated, JobTalkRules.AppreciatedChange(a, promised));
        string name = r.employeeName;
        switch (how)
        {
            case RaiseReaction.Happy:
                SetWage(r, full);
                SupervisorTrouble.Soothed(r);
                EmployeeMorale.ApplyMoodEvent(r, EmployeeMorale.MoodEvent.Raise);
                if (leaving) EmployeeCareer.Note(r, "Took back their notice", 1);
                Say(r, leaving ? "Fine. I'll stay. But I'm keeping the resume." : "Seriously? Thank you, boss!");
                SystemsLogWindow.Log(leaving ? $"{name} takes the raise to ${full:0.00} an hour and stays." : $"{name} now earns ${full:0.00} an hour, and is thrilled.");
                break;
            case RaiseReaction.Okay:
                SetWage(r, half);
                Say(r, "It's something. Thanks, I guess.");
                SystemsLogWindow.Log($"{name} now earns ${half:0.00} an hour. Not what they hoped for.");
                break;
            case RaiseReaction.Waits:
                Say(r, "Three days. I'm writing it on my hand.");
                SystemsLogWindow.Log($"You promised {name} a talk about money on {GameWeek.Label(t.promiseDay)}.");
                break;
            default:
                EmployeeCareer.Note(r, promised ? "Was promised a raise and did not get it" : a == RaiseAnswer.Ignored ? "Asked for a raise and got no answer" : "Was turned down for a raise", 2);
                if (promised) TraitLife.PromiseBroken(r);
                string first = a == RaiseAnswer.Ignored ? $"{name} got no answer about the raise" : $"{name} did not get the raise";
                SystemsLogWindow.LogWarning(first + how switch
                {
                    RaiseReaction.Shrugs => " and shrugs it off.",
                    RaiseReaction.Sulks => " and will work slower for two days.",
                    _ => " and is looking for another job.",
                });
                if (a != RaiseAnswer.Ignored)
                    Say(r, how switch
                    {
                        RaiseReaction.Shrugs => "Worth a try.",
                        RaiseReaction.Sulks => "Fine. FINE. I'll just be over there. Slowly.",
                        _ => "Okay. Can I use the printer for something personal?",
                    });
                break;
        }
    }

    private static void SetWage(EmployeeRecord r, float wage)
    {
        EmployeeCareer.Note(r, $"Raise: ${r.hourlyWage:0.00} to ${wage:0.00} an hour", 1);
        r.hourlyWage = wage;
    }

    /// <summary>The Actions menus. True if it was ours.</summary>
    public static bool TryAction(string action, EmployeeIdentity e)
    {
        if (action != ActionRaise) return false;
        if (e == null || e.Record == null) return true;
        if (!Active) UIToast.Show("Not while HAL is running the place.", 3f);
        else if (HasQuit(e.Record)) UIToast.Show($"{e.Record.employeeName} has already quit.", 3f);
        else if (e.Record.hourlyWage <= 0f) UIToast.Show($"{e.Record.employeeName} has no hourly wage.", 3f);
        else JobTalkUI.Open(e.Record.employeeGuid);
        return true;
    }

    // ── going ─────────────────────────────────────────────────────────────────────────────────────────────

    private static void Quit(EmployeeIdentity e, string how)
    {
        var r = e.Record; var t = Of(r);
        long now = GameWeek.NowMinute;
        t.asking = t.promised = false; t.promiseDay = 0;
        t.quitAtMinute = ShiftDutyService.Active && !ShiftDutyService.IsHome(e) && ShiftClock.ScheduledWindowAt(r, now, out _, out long to) ? to : now;   // a night shift is finished first
        r.overtimeFromMinute = r.overtimeUntilMinute = -1;
        SystemsLogWindow.LogWarning($"{r.employeeName} {how}.");
        HudAlerts.Raise("quit:" + r.employeeGuid, HudAlertLevel.Danger, $"{r.employeeName} quit",
            $"{r.employeeName} {how}. {Gripe(r)}", null, 300f);
        foreach (var o in EmployeeRegistry.Instance.All)
            if (o != null && o != e && o.Record != null && !o.SystemManaged) EmployeeFeelings.Add(o, Feeling.Fun, -JobTalkRules.QuitFunHit);
    }

    /// <summary>Quits here and now, middle of the shift or not, and storms off.</summary>
    public static void QuitNow(EmployeeIdentity e, string how)
    {
        if (e == null || e.Record == null || HasQuit(e.Record)) return;
        Quit(e, how);
        Of(e.Record).quitAtMinute = GameWeek.NowMinute;
        Of(e.Record).saidGoodbye = true;
        EmployeeTerminationService.Terminate(e, quit: true);
    }

    /// <summary>Every duty tick: people who have quit say their line on the way out and are taken off the staff list once they are gone.</summary>
    public static void Tick(long now)
    {
        EmployeeIdentity done = null;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            var r = e != null ? e.Record : null;
            if (r == null || !HasQuit(r) || now < r.jobTalk.quitAtMinute) continue;
            if (!r.jobTalk.saidGoodbye && !ShiftDutyService.IsHome(e))
            {
                r.jobTalk.saidGoodbye = true;
                Say(r, PartingLines[Random.Range(0, PartingLines.Length)]);
            }
            if (!ShiftDutyService.HasShifts(r.role) || ShiftDutyService.IsHome(e)) { done = e; break; }   // one per tick: the list changes
        }
        if (done == null) return;
        if (!ShiftDutyService.HasShifts(done.Record.role)) { EmployeeTerminationService.Terminate(done, quit: true); return; }   // guards, office: no shift walk-out of their own
        foreach (var car in EmployeeCar.All) if (car != null && car.Owner == done) return;   // still driving off
        var rec = done.Record;
        EmployeeLifecycleService.Instance?.Resign(rec.employeeGuid);   // archives them too
        rec.status = EmploymentStatus.Resigned;
        FormerEmployeeArchive.Instance?.Archive(rec, EmploymentStatus.Resigned);
        EmployeeRegistry.Instance.Unregister(done);
        if (EmployeeHighlighter.HasInstance && EmployeeHighlighter.Instance.IsHighlighted(done)) EmployeeHighlighter.Instance.Clear();
        ShiftDutyService.Forget(done);
        Object.Destroy(done.gameObject);
    }

    private static void Say(EmployeeRecord r, string line)
    {
        var e = EmployeeMorale.Find(r);
        if (e != null && !ShiftDutyService.IsHome(e)) WorldSpeechBubbles.Show(e.transform, line, 6f);
    }

    // ── cards and alerts ──────────────────────────────────────────────────────────────────────────────────

    /// <summary>One line for the cards, null when there is nothing to say.</summary>
    public static string Describe(EmployeeRecord r)
    {
        if (r?.jobTalk == null || !Active) return null;
        var t = r.jobTalk;
        if (t.quitAtMinute != 0) return "Has quit.";
        if (t.stage >= 3) return $"Gave notice. Last day: {GameWeek.Label(t.lastDay)}.";
        if (t.asking) return "Wants a word about money.";
        if (t.stage == 2) return "Looking for another job.";
        if (t.promiseDay > 0) return $"Expects a talk about money on {GameWeek.Label(t.promiseDay)}.";
        return IsSulking(r) ? "Sulking over a raise." : t.stage == 1 ? "Grumbling." : null;
    }

    /// <summary>What it is about: a supervisor they can't take any more, else their worst feeling.</summary>
    private static string Gripe(EmployeeRecord r) => SupervisorTrouble.WhyLeaving(r) ?? "Biggest gripe: " + EmployeeFeelings.Why(r, EmployeeFeelings.Worst(r));

    /// <summary>Once a second from HudAlertsRuntime, inside its sweep.</summary>
    public static void KeepAlerts()
    {
        if (!Active || EmployeeRegistry.Instance == null) return;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (!Counts(e) || HasQuit(e.Record)) continue;
            var r = e.Record; var t = Of(r);
            string guid = r.employeeGuid;
            if (t.asking)
                HudAlerts.Keep("raise:" + guid, HudAlertLevel.Warning, $"{r.employeeName} wants a word about money",
                    t.promised ? "You promised to talk about it today." : $"Earns ${r.hourlyWage:0.00} an hour. Going rate ${EmployeeFeelings.GoingRate(r):0.00}.",
                    null, () => JobTalkUI.Open(guid), "Click to talk");
            string gripe = t.stage >= 2 ? Gripe(r) : null;
            Vector3? where = ShiftDutyService.IsHome(e) ? (Vector3?)null : e.transform.position;
            if (t.stage >= 3)
                HudAlerts.Keep("notice:" + guid, HudAlertLevel.Danger, $"{r.employeeName} gave notice",
                    $"Last day: {GameWeek.Label(t.lastDay)}. {gripe}", where, () => JobTalkUI.Open(guid), "Click to talk them out of it");
            else if (t.stage == 2 && !t.asking)
                HudAlerts.Keep("looking:" + guid, HudAlertLevel.Warning, $"{r.employeeName} was seen updating a resume", gripe, where);
        }
    }
}
