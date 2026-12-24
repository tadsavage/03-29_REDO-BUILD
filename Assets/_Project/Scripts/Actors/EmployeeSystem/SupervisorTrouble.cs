using System.Collections.Generic;
using GameCore.Hud;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Trouble with supervisors in the running game (2026-12-24, step 4): favourites make people jealous, grudges turn into complaints, pranks and resumes, a great supervisor
/// turns somebody around, and the player answers for it all (<see cref="BossTalkUI"/>). Called from HrService. Numbers <see cref="TroubleRules"/>, texts <see cref="TroubleLines"/>,
/// pranks in SupervisorTrouble.Pranks.cs. Off in HAL blocks.
/// </summary>
public static partial class SupervisorTrouble
{
    public const string ActionTalk = "Talk About Leading";

    private static float s_nextJealous;

    public static void Clear() { s_nextJealous = 0f; ClearPranks(); BossTalkUI.Close(); }

    private static string First(EmployeeRecord r) { var n = r.employeeName ?? ""; int i = n.IndexOf(' '); return i > 0 ? n.Substring(0, i) : n; }
    private static string Pick(string[] l) => l[Random.Range(0, l.Length)];
    private static void Say(EmployeeIdentity e, string line, float seconds = 4.5f) { if (e != null && !ShiftDutyService.IsHome(e)) WorldSpeechBubbles.Show(e.transform, line, seconds); }

    private static IEnumerable<EmployeeIdentity> Bosses()
    {
        foreach (var e in new List<EmployeeIdentity>(EmployeeRegistry.Instance.All))
            if (e != null && e.Record != null && e.Record.role == EmployeeRole.Supervisor && e.Record.status == EmploymentStatus.Active && !JobTalkService.HasQuit(e.Record)) yield return e;
    }

    private static IEnumerable<EmployeeIdentity> Workers()
    {
        foreach (var e in new List<EmployeeIdentity>(EmployeeRegistry.Instance.All))
            if (e != null && e.Record != null && !e.SystemManaged && e.Record.role != EmployeeRole.Supervisor && e.Record.status == EmploymentStatus.Active && !JobTalkService.HasQuit(e.Record)) yield return e;
    }

    private static EmployeeIdentity Find(string guid)
    {
        if (EmployeeRegistry.Instance != null && !string.IsNullOrEmpty(guid))
            foreach (var e in EmployeeRegistry.Instance.All) if (e != null && e.Record != null && e.Record.employeeGuid == guid) return e;
        return null;
    }

    // ── jealousy ──────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A pet just got something the others don't get. Whoever is near enough to see it remembers.</summary>
    public static void Favoured(EmployeeIdentity boss, EmployeeIdentity pet)
    {
        EmployeeIdentity speaks = null; int n = 0;
        foreach (var o in SupervisorService.Around(pet, 12f))
        {
            if (o == boss || SupervisorService.IsFavourite(o.Record, boss.Record)) continue;
            SupervisorRules.Change(SupervisorService.Opinion(o.Record, boss.Record), -2f, 0f);
            EmployeeFeelings.Add(o, Feeling.Appreciated, -1f);
            HrService.Like(pet.Record, -0.5f);
            if (Random.Range(0, ++n) == 0) speaks = o;
        }
        if (speaks == null || Time.unscaledTime < s_nextJealous) return;
        s_nextJealous = Time.unscaledTime + 40f;
        Say(speaks, string.Format(Pick(TroubleLines.Jealous), First(boss.Record), First(pet.Record)));
    }

    // ── every hour ────────────────────────────────────────────────────────────────────────────────────────

    public static void Hour(long now)
    {
        int day = GameWeek.Today;
        foreach (var b in Bosses())
        {
            if (!HrService.OnTheClock(b)) continue;
            var l = SupervisorService.TraitsOf(b.Record);
            var angry = new List<EmployeeIdentity>();
            foreach (var e in Workers()) if (HrService.OnTheClock(e) && SupervisorService.Opinion(e.Record, b.Record, false) != null) angry.Add(e);
            for (int i = angry.Count - 1; i > 0; i--) { int k = Random.Range(0, i + 1); (angry[i], angry[k]) = (angry[k], angry[i]); }
            foreach (var e in angry)
            {
                var o = SupervisorService.Opinion(e.Record, b.Record, false);
                if (TroubleRules.Complains(o, day, l.complaintDay == day, l.complaints.Count, Random.value)) { Complain(e, b, l, o, day); continue; }
                if (TroubleRules.Pranks(o, l.prankDay == day, Random.value) && TryPrank(e, b, Random.value < 0.6f ? Prank.Sign : Prank.Cushion)) l.prankDay = day;
            }
        }
    }

    public static void Complain(EmployeeIdentity e, EmployeeIdentity b, Leadership l, BossOpinion o, int day)
    {
        var weak = new List<LeadTrait>();
        foreach (var t in l.traits) if (!t.good) weak.Add(t);
        string text = string.Format(Pick(weak.Count > 0 ? TroubleLines.Complaint[weak[Random.Range(0, weak.Count)].pair] : TroubleLines.ComplaintOther), First(b.Record));
        l.complaints.Add(new BossComplaint { guid = e.Record.employeeGuid, name = e.Record.employeeName, text = text, day = day });
        l.complaintDay = o.complainedDay = day;
        TroubleRules.AddGrudge(o, -TroubleRules.ComplaintRelief);
        Say(e, string.Format(Pick(TroubleLines.Complaining), First(b.Record)), 5f);
        SystemsLogWindow.LogWarning($"{e.Record.employeeName} complained about {b.Record.employeeName}: \"{text}\"");
    }

    // ── midnight ──────────────────────────────────────────────────────────────────────────────────────────

    public static void NewDay(int day)
    {
        foreach (var b in Bosses())
        {
            var l = SupervisorService.TraitsOf(b.Record);
            l.complaints ??= new List<BossComplaint>();
            if (l.onBest && day >= l.bestUntilDay)
            {
                l.onBest = false;
                if (TroubleRules.Weakness(l) != null) SystemsLogWindow.Log($"{b.Record.employeeName}'s best behavior is over. It was nice while it lasted.");
            }
            for (int i = l.complaints.Count - 1; i >= 0; i--)
            {
                var c = l.complaints[i];
                if (day - c.day < TroubleRules.AnswerDays) continue;
                l.complaints.RemoveAt(i);
                var e = Find(c.guid);
                if (e == null) continue;
                EmployeeFeelings.Add(e, Feeling.Appreciated, TroubleRules.IgnoredAppreciated);
                TroubleRules.AddGrudge(SupervisorService.Opinion(e.Record, b.Record), TroubleRules.IgnoredGrudge);
                SystemsLogWindow.LogWarning($"Nobody did anything about {c.name}'s complaint about {b.Record.employeeName}. {c.name} noticed.");
            }
            foreach (var e in Workers())
            {
                var o = SupervisorService.Opinion(e.Record, b.Record, false);
                if (o == null) continue;
                bool fresh = TroubleRules.Midnight(o);
                if (TroubleRules.WantsOut(o)) HadEnough(e, b, fresh, day);
                TurnAround(e, b, l, o, day);
                o.hours = 0;
            }
        }
    }

    private static void HadEnough(EmployeeIdentity e, EmployeeIdentity b, bool fresh, int day)
    {
        var t = JobTalkService.Of(e.Record);
        if (t.stage >= 3) { t.angryUntilDay = Mathf.Max(t.angryUntilDay, day + 1); return; }
        t.stage = Mathf.Max(t.stage, 2);
        t.angryUntilDay = Mathf.Max(t.angryUntilDay, day + 1);       // a good mood changes nothing: the boss is still there tomorrow
        if (!fresh) return;
        EmployeeCareer.Note(e.Record, $"Can't work with {b.Record.employeeName} any more", 2);
        SystemsLogWindow.LogWarning($"{e.Record.employeeName} has had enough of {b.Record.employeeName} and is looking for another job.");
        Say(e, string.Format(Pick(TroubleLines.HadIt), First(b.Record)), 5f);
    }

    /// <summary>"Can't work with Dana Reed any more." for the alert cards, null when it is about something else.</summary>
    public static string WhyLeaving(EmployeeRecord r)
    {
        var b = Hated(r);
        return b == null ? null : $"Can't work with {b.employeeName} any more.";
    }

    private static EmployeeRecord Hated(EmployeeRecord r)
    {
        if (r?.bossOpinions == null) return null;
        foreach (var o in r.bossOpinions) if (TroubleRules.WantsOut(o)) { var b = Find(o.boss); if (b != null) return b.Record; }
        return null;
    }

    /// <summary>A raise buys a lot of patience.</summary>
    public static void Soothed(EmployeeRecord r)
    {
        if (r?.bossOpinions == null) return;
        foreach (var o in r.bossOpinions) { TroubleRules.AddGrudge(o, -TroubleRules.RaiseRelief); o.hotDays = 0; }
    }

    // ── turning somebody around ───────────────────────────────────────────────────────────────────────────

    private static void TurnAround(EmployeeIdentity e, EmployeeIdentity b, Leadership l, BossOpinion o, int day)
    {
        if (l.turnedDay != 0 && day - l.turnedDay < TroubleRules.TurnGapDays) return;
        var r = e.Record; var hr = HrService.Of(r);
        if (!TroubleRules.Turn(o, TroubleRules.IsTroubled(r.morale, hr.step, JobTalkService.Of(r).stage), o.hours >= 3, TroubleRules.TurnDay(l, l.focus))) return;
        l.turnedDay = day;
        var outer = new List<TraitSlot>();
        if (r.traits != null) for (int i = 0; i < r.traits.Count; i++) if (i != EmployeeTraits.WaveringSlot && !r.traits[i].good) outer.Add(r.traits[i]);
        string how = "is a different person at work";
        if (outer.Count >= 2)       // one of the two always stays bad
        {
            var t = outer[Random.Range(0, outer.Count)];
            how = $"is no longer {EmployeeTraits.Name(t.pair, false)}, but {EmployeeTraits.Name(t.pair, true)}";
            t.good = true;
        }
        if (hr.step is > HrStep.None and < HrStep.Termination) { hr.step--; hr.stepDay = day; }
        var job = JobTalkService.Of(r);
        if (job.stage < 3) JobTalkRules.Calm(job);
        EmployeeMorale.Change(e, 12f, $"{First(b.Record)} got through to them");
        EmployeeMorale.AddMood(r, 15f);
        EmployeeFeelings.Add(e, Feeling.Appreciated, 20f);
        SupervisorRules.Change(o, 8f, -5f);
        EmployeeFeelings.Add(b, Feeling.Appreciated, 8f);
        EmployeeCareer.Note(r, $"Turned around by {b.Record.employeeName}", 1);
        EmployeeCareer.Note(b.Record, $"Turned {r.employeeName} around", 1);
        SystemsLogWindow.Log($"{b.Record.employeeName} turned {r.employeeName} around. {First(r)} {how}.");
        HudAlerts.Raise("turned:" + r.employeeGuid, HudAlertLevel.Warning, $"{r.employeeName} turned around!", $"Thanks to {b.Record.employeeName}, {First(r)} {how}.", ShiftDutyService.IsHome(e) ? (Vector3?)null : e.transform.position, 120f);
        Say(e, string.Format(Pick(TroubleLines.TurnedAround), First(b.Record)), 6f);
    }

    // ── the player's answer ───────────────────────────────────────────────────────────────────────────────

    /// <summary>What the player does about a supervisor. <paramref name="about"/> = the weakness to work on (talk and course only). False = not today, or no money.</summary>
    public static bool Answer(EmployeeIdentity b, BossAnswer a, LeadPair? about = null)
    {
        var l = b != null ? SupervisorService.TraitsOf(b.Record) : null;
        int day = GameWeek.Today;
        if (l == null || !SupervisorService.Active || !TroubleRules.CanAnswer(l, day)) return false;
        bool works = a is BossAnswer.Talk or BossAnswer.Course;
        if (works && TroubleRules.Weakness(l, about) == null) return false;
        if (a == BossAnswer.Course)
        {
            if (!TroubleRules.CanCourse(l, day)) return false;
            if (!GameCore.Services.ServiceLocator.TryGet(out GameCore.Economy.MoneyService money) || money.CurrentCapital < TroubleRules.CourseCost) { UIToast.Show("You can't afford the course right now.", 3f); return false; }
            money.Deduct(TroubleRules.CourseCost, FinanceCategory.Wages);
            l.courseDay = day;
        }
        l.answerDay = day;
        var fx = TroubleRules.Effect(a);
        EmployeeFeelings.Add(b, Feeling.Appreciated, fx.boss);
        if (a == BossAnswer.Warn) { l.onBest = true; l.bestUntilDay = day + TroubleRules.WarnDays; EmployeeMorale.Change(b, -5f, "got a warning"); }
        int heard = l.complaints.Count;
        if (a != BossAnswer.Thank)
        {
            foreach (var c in l.complaints)
            {
                var e = Find(c.guid);
                if (e == null) continue;
                EmployeeFeelings.Add(e, Feeling.Appreciated, fx.worker);
                var o = SupervisorService.Opinion(e.Record, b.Record);
                float before = o.grudge;
                SupervisorRules.Change(o, fx.respect, fx.fear);
                o.grudge = before; TroubleRules.AddGrudge(o, fx.grudge);
            }
            l.complaints.Clear();
        }
        string n = b.Record.employeeName;
        LeadTrait done = works ? TroubleRules.Grow(l, about.Value, a == BossAnswer.Course ? TroubleRules.CourseGain : TroubleRules.TalkGain(b.Record.skillLevel), Random.value) : null;
        SystemsLogWindow.Log(a switch
        {
            BossAnswer.Talk => $"You talked to {n} about \"{SupervisorRules.Name(about.Value, false)}\".", BossAnswer.Course => $"{n} is off to a leadership course (${TroubleRules.CourseCost:N0}).",
            BossAnswer.Warn => $"{n} got a warning, and is on best behavior until {GameWeek.Label(l.bestUntilDay)}.", BossAnswer.Back => $"You backed {n}." + (heard > 0 ? " Whoever complained won't forget it." : ""), _ => $"You thanked {n} for the good work.",
        });
        if (done != null)
        {
            string bad = SupervisorRules.Name(done.pair, false);
            string now = done.good ? $"{n} has grown: \"{bad}\" is now \"{SupervisorRules.Name(done.pair, true)}\"!" : $"{n} got over it: no longer \"{bad}\".";
            SystemsLogWindow.Log(now); UIToast.Show(now, 6f);
            EmployeeCareer.Note(b.Record, done.good ? $"Grew from {bad} to {SupervisorRules.Name(done.pair, true)}" : $"Got over \"{bad}\"", 1);
            EmployeeMorale.Float(b, done.good ? $"Now: {SupervisorRules.Name(done.pair, true)}" : $"No longer: {bad}", EmployeeMorale.UpColor);
        }
        Say(b, Pick(done != null ? TroubleLines.Grown : TroubleLines.Answered[a]), 5f);
        if (a == BossAnswer.Course && HrService.OnTheClock(b)) EmployeeOvertimeService.SendHomeNow(b.Record, GameWeek.NowMinute);
        return true;
    }

    public static void AddActions(EmployeeRecord boss, List<string> choices)
    {
        if (SupervisorService.Active && SupervisorService.TraitsOf(boss) != null) choices.Add(ActionTalk);
    }

    public static bool TryAction(string action, EmployeeIdentity e)
    {
        if (action != ActionTalk) return false;
        if (e != null && e.Record != null) BossTalkUI.Open(e.Record.employeeGuid);
        return true;
    }

    // ── cards and alerts ──────────────────────────────────────────────────────────────────────────────────

    /// <summary>One line about where a worker stands with this supervisor, null when there is nothing to say.</summary>
    public static string Feud(BossOpinion o) => o == null ? null
        : TroubleRules.WantsOut(o) ? "Had enough, and is looking for another job." : o.grudge >= TroubleRules.PrankAt ? "Holds a serious grudge." : o.grudge >= TroubleRules.ComplainAt * 0.6f ? "Is getting fed up."
        : o.turn > 0f ? $"Is starting to turn around ({Mathf.Clamp(Mathf.RoundToInt(o.turn / TroubleRules.TurnNeeds * 100f), 1, 99)}%)." : null;

    /// <summary>Once a second from HudAlertsRuntime, inside its sweep.</summary>
    public static void KeepAlerts()
    {
        if (!SupervisorService.Active || EmployeeRegistry.Instance == null) return;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            var l = e != null && e.Record != null && e.Record.role == EmployeeRole.Supervisor ? e.Record.lead : null;
            if (l?.complaints == null || l.complaints.Count == 0) continue;
            int n = l.complaints.Count; string guid = e.Record.employeeGuid;
            HudAlerts.Keep("bosscomplaint:" + guid, n >= 3 ? HudAlertLevel.Danger : HudAlertLevel.Warning, n == 1 ? $"A complaint about {e.Record.employeeName}" : $"{n} complaints about {e.Record.employeeName}",
                $"{l.complaints[n - 1].name}: \"{l.complaints[n - 1].text}\"", null, () => BossTalkUI.Open(guid), "Click to deal with it");
        }
    }
}
