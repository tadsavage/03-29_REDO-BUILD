using System.Collections.Generic;
using GameCore.Economy;
using GameCore.Hud;
using GameCore.Services;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The accident itself (Mr Savage, 2026-12-22). One roll per hour worked (<see cref="AccidentRules.ChancePerHour"/>). A hit only marks the
/// person: they take no new work, finish the job in hand, and then fall, so no pallet, lane or order is left half way.
///  Minor:    down a moment, gets up, limps to the break room for half an hour.
///  Moderate: camera + pause + a window; then up, limps to the car, home for 2 days.
///  Serious:  the same window; stays down for the ambulance (<see cref="AmbulanceService"/>), home for 4 days.
///  LostLimb: like serious; half of them never work again. Fatal: like serious, and they are gone. (<see cref="LeaveForGood"/>)
/// What happened always fits the injury and the spot: <see cref="AccidentInjuries"/>.
/// Up to two free people nearby come and stand with them. Back at work after an injury = a cheer and a short party.
/// None of it is saved: a game loaded in the middle has the injured at home and everyone else at work.
/// </summary>
public partial class AccidentService
{
    public const int GiveUpMinutes = 120;      // never between jobs for this long: it did not happen
    public const int GoHomeMinutes = 60;       // could not walk out in this long: simply gone home
    public const int FirstAidMinutes = 30, PartyMinutes = 15, HelperMinutes = 10;
    public const float ReturnMorale = 10f, CrewReturnMorale = 5f, HelperRange = 25f;
    private const float NoticeAfter = 2.8f;    // game seconds: long enough to see the fall

    private enum Step { Pending, Down, GettingUp, WalkingOut }

    private class Scene
    {
        public EmployeeIdentity e;
        public AccidentSeverity sev;
        public Step step;
        public long since;
        public float at;            // Time.time the step began
        public HurtBody body;
        public bool told, billed, food;
        public string what, how, why;
        public Vector3 goal;
        public int tries;
        public readonly List<Helper> helpers = new();
    }

    private class Helper { public EmployeeIdentity e; public long until; }

    private static readonly List<Scene> s_scenes = new();
    private static readonly HashSet<EmployeeIdentity> s_limping = new();
    private readonly Dictionary<string, int> _workedSinceRoll = new();
    private EmployeeLifecycleService _life;

    // ── asked by the rest of the game ─────────────────────────────────────────────────────────────────────

    /// <summary>On the floor or on the way out after an accident: not part of the crew for breaks, shifts and work.</summary>
    public static bool IsDown(EmployeeIdentity e)
    {
        for (int i = 0; i < s_scenes.Count; i++) if (s_scenes[i].e == e) return s_scenes[i].step != Step.Pending;
        return false;
    }

    /// <summary>Takes no new work: about to have an accident, down, or standing with someone who is.</summary>
    public static bool IsHeld(EmployeeIdentity e)
    {
        for (int i = 0; i < s_scenes.Count; i++)
        {
            if (s_scenes[i].e == e) return true;
            foreach (var h in s_scenes[i].helpers) if (h.e == e) return true;
        }
        return false;
    }

    public static bool IsHeld(string guid)
    {
        for (int i = 0; i < s_scenes.Count; i++)
        {
            if (Is(s_scenes[i].e, guid)) return true;
            foreach (var h in s_scenes[i].helpers) if (Is(h.e, guid)) return true;
        }
        return false;
    }

    private static bool Is(EmployeeIdentity e, string guid) => e != null && e.Record != null && e.Record.employeeGuid == guid;

    public static bool IsLimping(EmployeeIdentity e) => s_limping.Count > 0 && s_limping.Contains(e);

    /// <summary>An accident for this person at their next free moment. False when they can't have one now.</summary>
    public static bool Force(EmployeeIdentity e, AccidentSeverity sev, bool food = false) => Force(e, sev, null, null, food);

    /// <summary>The same with a given injury and cause (a fist fight, a shot): no accident, so nobody blames the floor.</summary>
    public static bool Force(EmployeeIdentity e, AccidentSeverity sev, string what, string how, bool food = false)
    {
        if (!Active || !BreakService.IsFloorCrew(e) || ShiftDutyService.IsOffDuty(e) || IsHeld(e)) return false;
        sev = TraitEffects.Size(e.Record, sev);
        s_scenes.Add(new Scene { e = e, sev = sev, food = food, what = what, how = how, since = GameWeek.NowMinute });
        return true;
    }

    // ── the roll ──────────────────────────────────────────────────────────────────────────────────────────

    private void RollFor(EmployeeIdentity e, int minutesWorked, long clockStep)
    {
        string id = e.Record.employeeGuid;
        if (string.IsNullOrEmpty(id)) return;
        _workedSinceRoll.TryGetValue(id, out int worked);
        bool roll = AccidentRules.HourWorked(ref worked, minutesWorked, clockStep);
        _workedSinceRoll[id] = worked;
        if (roll && Random.value < AccidentRules.ChancePerHour(e.Record.accidentRisk)) Force(e, AccidentRules.Pick(Random.value));
    }

    // ── the scene ─────────────────────────────────────────────────────────────────────────────────────────

    private void TickScenes()
    {
        if (_life != EmployeeLifecycleService.Instance)
        {
            if (_life != null) _life.OnRecovered -= Recovered;
            _life = EmployeeLifecycleService.Instance;
            if (_life != null) _life.OnRecovered += Recovered;
        }
        if (ShiftDutyService.Loading || GameWeek.Service() == null || EmployeeRegistry.Instance == null) return;
        long now = GameWeek.NowMinute;
        for (int i = s_scenes.Count - 1; i >= 0; i--)
        {
            var s = s_scenes[i];
            Advance(s, now);
            TickHelpers(s, now);
        }
        TickLimps();
        LeaveForGood();
        if (Active) WelcomeBack();
    }

    private static void End(Scene s)
    {
        foreach (var h in s.helpers) LetGo(h);
        s.helpers.Clear();
        s_scenes.Remove(s);
        if (s.told && s.e != null) Bill(s);
        if (s.body != null) s.body.Release();
        s.body = null;
    }

    private void Advance(Scene s, long now)
    {
        if (s.e == null || s.e.Record == null || !Active || s.e.Record.status != EmploymentStatus.Active
            || s.e.GetComponent<EmployeeTerminationWalk>() != null) { StopLimp(s.e); End(s); return; }

        switch (s.step)
        {
            case Step.Pending:
                // Shift over, sent home, fired, or never a free moment: it did not happen.
                if (!BreakService.IsFloorCrew(s.e) || ShiftDutyService.IsOffDuty(s.e) || now - s.since > GiveUpMinutes) { End(s); return; }
                if (BreakService.IsOnRealBreak(s.e) || !BreakService.IsBetweenJobs(s.e)) return;
                Begin(s, now);
                break;

            case Step.Down:
                if (!s.told)
                {
                    if (Time.time - s.at >= NoticeAfter && !ConfirmationModal.IsOpen) Tell(s);
                    return;
                }
                if (s.sev >= AccidentSeverity.Serious)
                {
                    if (!AmbulanceService.IsPatient(s.e)) End(s);   // the ambulance has them (the body is the ambulance's)
                    return;
                }
                if (now - s.since < (s.sev == AccidentSeverity.Minor ? 4 : 8)) return;
                s.body.GetUp();
                s.step = Step.GettingUp; s.at = Time.time;
                break;

            case Step.GettingUp:
                if (Time.time - s.at < HurtBody.GetUpSeconds + 0.1f) return;
                if (s.sev == AccidentSeverity.Minor)
                {
                    var e = s.e;
                    End(s);
                    if (BreakService.SendOnBreak(e, BreakKind.FirstAid, out _)) StartLimp(e);
                    return;
                }
                s.body.Release(); s.body = null;
                s.step = Step.WalkingOut; s.since = now;
                StartLimp(s.e);
                Seek(s);
                break;

            case Step.WalkingOut:
                Vector3 d = SameFloor.Gap(s.e.transform.position, s.goal);
                var nav = s.e.GetComponent<AiNavigation>();
                bool there = d.magnitude < 3f;
                if (!there && now - s.since <= GoHomeMinutes && nav != null)
                {
                    if (nav.IsSeekingTask) return;
                    if (++s.tries <= 4) { Seek(s); return; }
                }
                StopLimp(s.e);
                MoodClipPlayer.For(s.e).Stop(true);
                var who = s.e;
                End(s);
                ShiftDutyService.SendHomeInjured(who);
                SystemsLogWindow.Log($"{who.Record.employeeName} went home to recover. {who.Record.RecoveryText}");
                break;
        }
    }

    private static void Seek(Scene s)
    {
        var nav = s.e.GetComponent<AiNavigation>();
        if (nav == null) return;
        s.goal = ShiftDutyService.WayOut(s.e);
        nav.CancelSeekPosition();
        nav.SetTaskBusy(true);
        nav.SeekPosition(s.goal, () => { });
    }

    private const float RackRange = 3.5f, DriverRange = 10f;

    /// <summary>What is around them right now, so the injury fits: their own machine, a rack within reach, a coworker driving close by.</summary>
    private static InjuryNeed Around(EmployeeIdentity e, out EmployeeIdentity driver)
    {
        driver = null;
        Vector3 at = e.transform.position;
        var around = e.AssignedSlot != null ? InjuryNeed.OnMachine : InjuryNeed.Any;
        foreach (var p in PlacedObjectRegistry.All)
        {
            if (p == null || p.data == null || p.data.category != "Racking") continue;
            Vector3 d = p.transform.position - at; d.y = 0f;
            if (d.sqrMagnitude <= RackRange * RackRange) { around |= InjuryNeed.NearRack; break; }
        }
        float best = DriverRange * DriverRange;
        foreach (var slot in MHEOperatorSlot.All)
        {
            if (slot == null || !slot.OperatorAboard || slot.CurrentOperator == e || slot.CurrentOperator.Record == null) continue;
            float d = (slot.transform.position - at).sqrMagnitude;
            if (d < best) { best = d; driver = slot.CurrentOperator; }
        }
        return driver != null ? around | InjuryNeed.NearDriver : around;
    }

    private static string MachineOf(EmployeeIdentity e) => e == null || e.Record == null ? null : e.Record.role switch
    {
        EmployeeRole.ReachTruckOperator => "reach truck",
        EmployeeRole.DockStockerOperator => "dock stocker",
        _ => "pallet jack",
    };

    private static void Bill(Scene s)
    {
        if (s.billed) return;
        s.billed = true;
        int cost = AccidentRules.Outcome(s.sev).cost;
        if (cost > 0 && ServiceLocator.TryGet(out MoneyService money)) money.Deduct(cost, FinanceCategory.Medical);
    }

    private void Begin(Scene s, long now)
    {
        var r = s.e.Record;
        bool given = s.what != null;
        s.why = given ? "Heartbroken" : Causes(s.e);
        var around = Around(s.e, out var driver);
        var injury = AccidentInjuries.Pick(s.sev, s.food ? InjuryNeed.Food : around, Random.value);
        if (!given) s.what = injury.what;
        if (!given) s.how = AccidentInjuries.Fill(injury.how, MachineOf(s.e), driver != null ? driver.Record.employeeName : null, MachineOf(driver));
        r.injuryFate = s.sev == AccidentSeverity.Fatal ? InjuryFate.Died
            : s.sev == AccidentSeverity.LostLimb && Random.value < AccidentRules.OutForGoodChance ? InjuryFate.OutForGood : InjuryFate.Recovers;
        if (!given && injury.need == InjuryNeed.NearDriver && driver != null) HrService.File(driver, Infraction.HurtCoworker, $"Drove into {r.employeeName}: {Low(s.what)}.", r.employeeName);
        s.step = Step.Down; s.since = now; s.at = Time.time;
        s.body = HurtBody.Take(s.e);
        s.body.Fall();

        var (days, cost, crewMorale) = AccidentRules.Outcome(s.sev);
        if (!s.food && !given) { r.accidentRisk = 0f; EmployeeFeelings.AccidentHappened(s.sev); }
        foreach (var o in EmployeeRegistry.Instance.All)
        {
            if (s.sev == AccidentSeverity.Fatal && o != s.e && o != null && !o.SystemManaged)   // everyone hears about it, at home too
                EmployeeMorale.AddMood(o.Record, EmployeeMorale.MoodEventSize(EmployeeMorale.MoodEvent.CoworkerDeath));
            if (!OnSite(o)) continue;
            EmployeeMorale.Change(o, crewMorale, s.sev == AccidentSeverity.Fatal ? $"{r.employeeName} died" : s.food ? $"{r.employeeName} got sick" : $"{r.employeeName} got hurt");
            if (o != s.e && !s.food) AddRisk(o.Record, -AccidentRules.CrewCareful);   // everyone is careful for a while
        }

        if (s.sev >= AccidentSeverity.Serious) { AmbulanceService.Collect(s.e, s.body); s.body = null; }
        if (days > 0) EmployeeLifecycleService.Instance?.Injure(r.employeeGuid, s.what, days);
        else EmployeeCareer.Note(r, $"Small accident: {s.what.ToLowerInvariant()}", 2);

        if (s.sev == AccidentSeverity.Minor)
        {
            s.told = true;
            Bill(s);
            HudAlerts.Raise($"accident:{r.employeeGuid}:{now}", HudAlertLevel.Warning, s.food ? $"{r.employeeName} feels sick" : $"{r.employeeName} had a small accident",
                $"{s.what}: {Low(s.how)}. ${cost:N0}. Resting for {FirstAidMinutes} min.", s.e.transform.position, 60f);
        }
        SystemsLogWindow.LogWarning($"{r.employeeName} {(s.food ? "got sick" : s.sev == AccidentSeverity.Fatal ? "died" : "had an accident")}. {s.what}: {Low(s.how)}.{(s.food ? "" : $" State: {Low(s.why)}.")}");
        FindHelpers(s, now);
    }

    private static string Low(string s) => string.IsNullOrEmpty(s) ? "" : char.ToLowerInvariant(s[0]) + s.Substring(1);

    private static bool OnSite(EmployeeIdentity e) =>
        e != null && e.Record != null && !e.SystemManaged && e.Record.status == EmploymentStatus.Active && !ShiftDutyService.IsHome(e);

    private static FreeLookCamera s_cam;

    /// <summary>The one interruption Mr Savage asked for: fly there, pause, say what happened. OK goes on at the same speed.</summary>
    private static void Tell(Scene s)
    {
        s.told = true;
        var r = s.e.Record;
        var (days, cost, _) = AccidentRules.Outcome(s.sev);
        if (s_cam == null) s_cam = FindAnyObjectByType<FreeLookCamera>();
        var view = Camera.main;
        if (s_cam != null && view != null)
        {
            // The window sits in the middle of the screen: aim to the right of them, so they lie to the left of it.
            const float dist = 14f;
            Vector3 right = view.transform.right; right.y = 0f;
            float half = dist * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) * view.aspect;
            s_cam.ZoomOnto(s.e.transform.position + right.normalized * (half * 0.55f), dist, 0.8f, 74f);   // steep: racks on both sides would hide them
        }
        float speed = Time.timeScale;
        Time.timeScale = 0f;
        ConfirmationModal.ShowNotice(
            $"{r.employeeName} {(r.injuryFate == InjuryFate.Died ? "died on the job" : s.food ? "got sick" : "got hurt")}.\n\n"
            + $"{s.what}{(r.injuryFate == InjuryFate.Died ? "" : r.injuryFate == InjuryFate.OutForGood ? ": will never work again" : $": out for {days} days")}.\n"
            + $"What happened: {Low(s.how)}.\n"
            + (s.food ? "" : $"State they were in: {Low(s.why)}.\n")
            + $"{(s.sev >= AccidentSeverity.LostLimb ? "Medical and legal bill" : "Medical bill")}: ${cost:N0}.\n\n"
            + (r.injuryFate == InjuryFate.Died ? "An ambulance is coming to take them away." : s.sev >= AccidentSeverity.Serious ? "An ambulance is on its way." : "They are going home to recover."),
            () => { if (Time.timeScale == 0f) Time.timeScale = speed; Bill(s); });   // paid after reading, so "out of cash" never comes first
    }

    // ── not coming back ───────────────────────────────────────────────────────────────────────────────────

    /// <summary>Died, or hurt too badly to work again: once they (and their car) are off the property they leave the staff list and
    /// their file moves to the former staff. Read from the record, so a game saved in the middle finishes it after loading.</summary>
    private static void LeaveForGood()
    {
        EmployeeIdentity gone = null;
        foreach (var e in EmployeeRegistry.Instance.All)
            if (e != null && e.Record != null && e.Record.injuryFate != InjuryFate.Recovers
                && (!Active || (ShiftDutyService.IsHome(e) && !AmbulanceService.IsPatient(e) && !IsDown(e)))) { gone = e; break; }
        if (gone == null) return;
        foreach (var car in EmployeeCar.All) if (car != null && car.Owner == gone) return;
        var r = gone.Record;
        r.status = r.injuryFate == InjuryFate.Died ? EmploymentStatus.Deceased : EmploymentStatus.MedicallyRetired;
        FormerEmployeeArchive.Instance?.Archive(r, r.status);
        EmployeeRegistry.Instance.Unregister(gone);
        if (EmployeeHighlighter.HasInstance && EmployeeHighlighter.Instance.IsHighlighted(gone)) EmployeeHighlighter.Instance.Clear();
        ShiftDutyService.Forget(gone);
        SystemsLogWindow.Log(r.status == EmploymentStatus.Deceased ? $"Rest in peace, {r.employeeName}." : $"{r.employeeName} can't work again and has left the company.");
        Destroy(gone.gameObject);
    }

    // ── limping ───────────────────────────────────────────────────────────────────────────────────────────

    private static readonly List<EmployeeIdentity> s_tmp = new();

    private static void StartLimp(EmployeeIdentity e) { s_limping.Add(e); HurtBody.ShowProps(e, false); }
    private static void StopLimp(EmployeeIdentity e) { if (s_limping.Remove(e)) HurtBody.ShowProps(e, true); }

    private static void TickLimps()
    {
        if (s_limping.Count == 0) return;
        s_tmp.Clear(); s_tmp.AddRange(s_limping);
        foreach (var e in s_tmp)
        {
            if (e == null) { s_limping.Remove(e); continue; }
            var clips = MoodClipPlayer.For(e);
            if (!IsDown(e) && !BreakService.IsOnTheWayToRest(e)) { StopLimp(e); if (IsLimp(clips.Clip)) clips.Stop(); continue; }
            if (!clips.IsPlaying) { var c = MoodClipLibrary.Named("Injured Walk"); if (c != null) clips.Play(c, 100000f); }
        }
    }

    private static bool IsLimp(AnimationClip c) => c != null && c.name.Contains("Injured Walk");

    // ── people standing with them ─────────────────────────────────────────────────────────────────────────

    /// <summary>Free people on foot only: nobody is pulled off a job or a machine.</summary>
    private static void FindHelpers(Scene s, long now)
    {
        Vector3 at = s.e.transform.position;
        var near = new List<EmployeeIdentity>();
        foreach (var o in EmployeeRegistry.Instance.All)
        {
            if (o == s.e || !BreakService.IsFloorCrew(o) || o.AssignedSlot != null || ShiftDutyService.IsOffDuty(o)) continue;
            if (BreakService.IsOnBreak(o) || !BreakService.IsBetweenJobs(o) || BreakActivity.Get(o)?.Busy == true) continue;
            if ((o.transform.position - at).sqrMagnitude <= HelperRange * HelperRange) near.Add(o);
        }
        near.Sort((a, b) => (a.transform.position - at).sqrMagnitude.CompareTo((b.transform.position - at).sqrMagnitude));
        for (int i = 0; i < near.Count && s.helpers.Count < 2; i++)
        {
            var nav = near[i].GetComponent<AiNavigation>();
            var agent = near[i].GetComponent<NavMeshAgent>();
            if (nav == null || agent == null || !agent.isActiveAndEnabled) continue;
            Vector3 side = s.e.transform.right * (s.helpers.Count == 0 ? 1.4f : -1.4f);
            if (!NavMesh.SamplePosition(at + side, out var hit, 1f, new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask })) continue;
            s.helpers.Add(new Helper { e = near[i], until = now + HelperMinutes });
            nav.CancelSeekPosition();
            nav.SetTaskBusy(true);
            nav.SeekPosition(hit.position, () => { });
        }
    }

    private static void TickHelpers(Scene s, long now)
    {
        for (int i = s.helpers.Count - 1; i >= 0; i--)
        {
            var h = s.helpers[i];
            if (h.e != null && s.e != null && s.step == Step.Down && now < h.until && BreakService.IsFloorCrew(h.e)
                && !BreakService.IsOnRealBreak(h.e) && !ShiftDutyService.IsOffDuty(h.e))
            {
                var nav = h.e.GetComponent<AiNavigation>();
                if (nav != null && !nav.IsSeekingTask)   // there: look at them
                {
                    Vector3 f = s.e.transform.position - h.e.transform.position; f.y = 0f;
                    if (f.sqrMagnitude > 0.05f) h.e.transform.rotation = Quaternion.LookRotation(f);
                }
                continue;
            }
            s.helpers.RemoveAt(i);
            LetGo(h);
        }
    }

    private static void LetGo(Helper h)
    {
        if (h.e == null || BreakService.IsOnRealBreak(h.e) || ShiftDutyService.IsOffDuty(h.e)) return;   // someone else moves them now
        var nav = h.e.GetComponent<AiNavigation>();
        if (nav == null) return;
        nav.CancelSeekPosition();
        nav.SetTaskBusy(false);
        nav.Patrol();
    }

    // ── coming back ───────────────────────────────────────────────────────────────────────────────────────

    private static void Recovered(EmployeeRecord r) { if (Active) r.welcomeBack = true; }

    private static EmployeeIdentity s_greet;
    private static long s_greetSince;

    /// <summary>First time at work again: everyone is happy about it, and whoever is free has a short party in the break room.
    /// Everyone at lunch or busy: it waits for company, up to an hour.</summary>
    private static void WelcomeBack()
    {
        EmployeeIdentity back = null;
        foreach (var e in EmployeeRegistry.Instance.All)
            if (e != null && e.Record != null && e.Record.welcomeBack && BreakService.IsFloorCrew(e)
                && !ShiftDutyService.IsOffDuty(e) && !BreakService.IsOnBreak(e)) { back = e; break; }
        if (back == null) return;
        long now = GameWeek.NowMinute;
        if (s_greet != back || now < s_greetSince) { s_greet = back; s_greetSince = now; }
        var free = new List<EmployeeIdentity>();
        foreach (var o in EmployeeRegistry.Instance.All)
            if (o != back && BreakService.IsFloorCrew(o) && !BreakService.IsOnBreak(o) && BreakService.IsBetweenJobs(o)) free.Add(o);
        if (free.Count == 0 && now - s_greetSince < 60) return;
        s_greet = null;
        back.Record.welcomeBack = false;
        TraitLife.BackFromInjury(back.Record);
        EmployeeMorale.Change(back, ReturnMorale, "back at work after an injury");
        EmployeeFeelings.Add(back, Feeling.Appreciated, 12f);
        int party = 0;
        foreach (var o in EmployeeRegistry.Instance.All)
        {
            if (!OnSite(o)) continue;
            if (o != back) EmployeeMorale.Change(o, CrewReturnMorale, $"{back.Record.employeeName} is back");
            if (!BreakService.IsFloorCrew(o) || ShiftDutyService.IsOffDuty(o)) continue;
            var body = o.GetComponent<EmployeeBodyLanguage>();
            if ((o == back ? free.Count > 0 : free.Contains(o)) && BreakService.SendOnBreak(o, BreakKind.Party, out _)) party++;
            else if (body != null && body.CanReact()) body.PlayClip(MoodClipKind.Celebrate, Random.Range(3f, 4.5f));
            if (o != back && body != null) body.Say("Welcome back!", EmployeeMorale.UpColor);
        }
        SystemsLogWindow.Log($"Welcome back, {back.Record.employeeName}!" + (party > 0 ? $" {party} worker(s) have a short party in the break room." : " The crew cheers."));
    }
}
