using System;
using System.Collections.Generic;
using GameCore.Hud;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>Company-wide HR state in the save file. The files themselves are on the employee records (<see cref="HrFile"/>).</summary>
[Serializable]
public class HrState
{
    public long nextMeetingAt;
    public List<Romance> romances = new();
    public List<BreakUp> breakUps = new();
    public List<Drama> dramas = new();
    public int lastShooting = -1000;
    public List<Theft> thefts = new();   // not come to light yet
    public int theftDay;             // the day of the last one: never two a day
    public int smallDay;             // the day of the last small write-up: HR takes one of those a day, the rest gets away with it
}

/// <summary>
/// Write-ups (2026-12-23, design docs/superpowers/specs/2026-12-23-hr-discipline-romance-design.md). People come in late, stay away, slack off, make mistakes and
/// work recklessly, more so when they are unhappy or tired. A supervisor on the floor who sees it writes them up; the time clock reports the late ones by itself.
/// With an HR person and an HR office the paper leads to a meeting (HrService.Meeting.cs). Without HR nobody is ever written up: the whole thing is optional.
/// Numbers <see cref="HrRules"/>, texts <see cref="HrLines"/>. Off in HAL blocks.
/// </summary>
public partial class HrService : MonoBehaviour
{
    private static HrService s_instance;
    private static HrState s_state = new();

    /// <summary>Something a supervisor could still notice. Not saved: a load forgets it, lucky them.</summary>
    private sealed class Evidence { public EmployeeIdentity e; public Infraction what; public string detail; public long until; }
    private sealed class Slacker { public EmployeeIdentity e; public long since, until; public bool started; public Vector3 spot; }
    private sealed class Patrol { public Vector3 goal; public float until, since; public bool walking; public float nextLine; }

    private static readonly List<Evidence> s_evidence = new();
    private static readonly List<Slacker> s_slackers = new();
    private static readonly Dictionary<EmployeeIdentity, Patrol> s_patrols = new();
    private static readonly HashSet<string> s_said = new();

    private float _tick;
    private long _lastHour = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_state = new HrState(); Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("HrService");
        DontDestroyOnLoad(go);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => { s_state = new HrState(); Clear(); };
        s_instance = go.AddComponent<HrService>();
    }

    private void OnDestroy() { if (s_instance == this) s_instance = null; Clear(); }

    private static void Clear() { s_evidence.Clear(); s_slackers.Clear(); s_patrols.Clear(); s_said.Clear(); s_meeting = null; SupervisorService.Clear(); SupervisorTalks.Clear(); SupervisorCoaching.Clear(); SupervisorTrouble.Clear(); }

    public static HrState State => s_state;
    public static HrState Capture() => s_state;
    public static void Restore(HrState saved)
    {
        s_state = saved ?? new HrState();
        s_state.romances ??= new List<Romance>(); s_state.breakUps ??= new List<BreakUp>(); s_state.dramas ??= new List<Drama>(); s_state.thefts ??= new List<Theft>();
        RomanceService.Clear();
        SkillActions.Clear();
        TraitLife.Clear();
        Clear(); if (s_instance != null) s_instance._lastHour = -1;
    }

    // ── who, what ─────────────────────────────────────────────────────────────────────────────────────────

    public static bool Active => EmployeeFeelings.Active;

    /// <summary>The person's file, with their likability rolled the first time it is looked at.</summary>
    public static HrFile Of(EmployeeRecord r)
    {
        if (r == null) return null;
        var f = r.hr ??= new HrFile();
        f.sheets ??= new List<WriteUp>(); f.saidNo ??= new List<string>();
        if (!f.likeRolled)
        {
            f.likeRolled = true;
            f.liked = HrRules.RollLiked(EmployeeTraits.Has(r, TraitPair.Outlook, true), EmployeeTraits.Has(r, TraitPair.Outlook, false), EmployeeTraits.Has(r, TraitPair.Skin, false), Random.value, Random.value);
        }
        return f;
    }

    public static float Liked(EmployeeRecord r) => Mathf.Min(100f, Of(r).liked + 8f * SkillEffects.Rank(r, "basics.everybodys_friend"));
    public static void Like(EmployeeRecord r, float by) { var f = Of(r); f.liked = Mathf.Clamp(f.liked + by, 0f, 100f); }

    public static IEnumerable<EmployeeIdentity> Staff() => WithRole(EmployeeRole.HR);

    private static IEnumerable<EmployeeIdentity> WithRole(EmployeeRole role)
    {
        if (EmployeeRegistry.Instance == null) yield break;
        foreach (var e in EmployeeRegistry.Instance.All)
            if (e != null && !e.SystemManaged && BreakService.IsFit(e) && e.Record.role == role && !JobTalkService.HasQuit(e.Record)) yield return e;
    }

    /// <summary>There is an HR person and an office to be told off in.</summary>
    public static bool Open { get { if (!Active || !HrOffice.Any) return false; foreach (var _ in Staff()) return true; return false; } }

    public static WriteUp OpenSheet(EmployeeRecord r)
    {
        if (r?.hr?.sheets == null) return null;
        foreach (var w in r.hr.sheets) if (w.open) return w;
        return null;
    }

    /// <summary>Working right now: on the clock, on the property, not on a break.</summary>
    public static bool OnTheClock(EmployeeIdentity e) =>
        BreakService.IsFit(e) && !e.SystemManaged && !ShiftDutyService.IsOffDuty(e) && !AmbulanceService.IsPatient(e) && ShiftClock.ShouldBeWorking(e.Record, GameWeek.NowMinute);

    /// <summary>Nobody else can do their job at this minute.</summary>
    public static bool OnlyOneFor(EmployeeIdentity e, long minute)
    {
        var role = e.Record.role.Normalize();
        foreach (var o in EmployeeRegistry.Instance.All)
            if (o != e && BreakService.IsFit(o) && !o.SystemManaged && o.Record.role.Normalize() == role && ShiftClock.ShouldBeWorking(o.Record, minute)) return false;
        return true;
    }

    /// <summary>Takes no new work: slacking off, or on the way to HR.</summary>
    public static bool IsHeld(EmployeeIdentity e)
    {
        if (e == null) return false;
        if (s_meeting != null && s_meeting.e == e) return true;
        foreach (var s in s_slackers) if (s.e == e) return true;
        return false;
    }

    /// <summary>A supervisor on the way with somebody to HR.</summary>
    public static bool IsFetching(EmployeeIdentity sup) => s_meeting != null && s_meeting.sup == sup;

    /// <summary>Somebody came to talk to them: the standing around is over.</summary>
    public static void StopSlacking(EmployeeIdentity e) => s_slackers.RemoveAll(s => s.e == e);

    public static bool IsHeld(string guid)
    {
        if (s_meeting != null && Is(s_meeting.e, guid)) return true;
        foreach (var s in s_slackers) if (Is(s.e, guid)) return true;
        return false;
    }

    private static bool Is(EmployeeIdentity e, string guid) => e != null && e.Record != null && e.Record.employeeGuid == guid;

    /// <summary>One line for the cards, null when there is nothing to say.</summary>
    public static string Describe(EmployeeIdentity e)
    {
        if (e == null || e.Record == null || !Active) return null;
        string talk = SupervisorTalks.Describe(e) ?? SupervisorTrouble.Describe(e) ?? SecurityGuardPatrol.Describe(e);
        if (talk != null) return talk;
        if (s_meeting != null && s_meeting.e == e) return s_meeting.step == Step.Fetch ? "Called to HR: finishing the job first" : s_meeting.step == Step.Walk ? "On the way to HR" : "Sitting with HR";
        foreach (var s in s_slackers) if (s.e == e && s.started) return "Standing around";
        return OpenSheet(e.Record) != null ? "HR wants to see them" : null;
    }

    // ── coming in ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Called when somebody's shift is close and they should set off from home. True = not yet (late) or not at all.</summary>
    public static bool StaysAway(EmployeeIdentity e, long now)
    {
        var r = e.Record;
        if (!Active || r.role == EmployeeRole.HR || r.hr == null || !ShiftClock.ScheduledWindowAt(r, now + ShiftDutyService.ArriveLeadMinutes, out long from, out long to)) return false;
        var f = Of(r);
        if (f.rolledShift == from || now >= from) return false;   // rolled already, or a start that was not a normal one
        f.rolledShift = from;
        if (JobTalkService.HasQuit(r) || r.isInjured) return false;
        int late = HrRules.RollShift(r.morale, r.fatigue, HrRules.Scared(f, GameWeek.Today), OnlyOneFor(e, from), RomanceService.ExtraNoShow(r, from), Random.value, Random.value, TraitEffects.Late(r));
        if (late == 0) return false;
        MakeLate(r, from, to, late);
        return true;
    }

    private static void MakeLate(EmployeeRecord r, long from, long to, int late)
    {
        var f = Of(r);
        f.lateShift = from; f.lateMinutes = late;
        r.sentHomeUntilMinute = late < 0 ? to : from + late;
    }

    /// <summary>"Running late" / "Did not show up" while that is why they are not here; null otherwise.</summary>
    public static string AwayWord(EmployeeRecord r)
    {
        var f = r?.hr;
        if (f == null || f.lateMinutes == 0 || GameWeek.NowMinute < f.rolledShift) return null;
        return f.lateMinutes < 0 ? (GameWeek.NowMinute < r.sentHomeUntilMinute ? "Did not show up" : null) : GameWeek.NowMinute <= f.rolledShift + f.lateMinutes ? "Running late" : null;
    }

    private static void ReportLate(long now)
    {
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            var r = e != null ? e.Record : null;
            var f = r?.hr;
            if (f == null || f.lateShift < 0 || now < f.lateShift + Mathf.Max(0, f.lateMinutes)) continue;
            string shift = GameWeek.Clock((int)(f.lateShift % 1440));
            f.lateShift = -1;
            if (r.status != EmploymentStatus.Active || r.isInjured) continue;
            if (f.lateMinutes < 0)
            {
                EmployeeCareer.Note(r, "Did not show up for work", 2);
                SystemsLogWindow.LogWarning($"{r.employeeName} did not show up for the {shift} shift, and did not call.");
                HudAlerts.Raise("noshow:" + r.employeeGuid, HudAlertLevel.Warning, $"{r.employeeName} did not show up", $"The {shift} shift is one person short. No call, nothing.", null, 60f);
                File(e, Infraction.NoShow, $"Did not come in for the {shift} shift and did not call.", "The time clock");
            }
            else
            {
                SystemsLogWindow.Log($"{r.employeeName} is {f.lateMinutes} minutes late for work.");
                File(e, Infraction.Late, $"{f.lateMinutes} minutes late for the {shift} shift.", "The time clock");
            }
        }
    }

    // ── on the floor ──────────────────────────────────────────────────────────────────────────────────────

    private static readonly string[] Mistakes =
    {
        "Put the right label on the wrong case.", "Counted eleven cases and wrote down twelve.", "Stacked the heavy cases on top of the chips.", "Mixed up two items that have nothing in common.",
        "Scanned the same case four times.", "Left the shrink wrap off a pallet.", "Read a 6 as a 9.", "Put a case back in the wrong slot.",
    };
    private static readonly string[] Unsafe =
    {
        "Took a corner far too fast.", "Drove without looking behind.", "Drove with one hand and a sandwich.", "Climbed where nobody should climb.", "Walked behind a moving machine.", "Lifted with the back. Again.", "Worked with untied boots.",
    };

    private static void HourOnTheFloor(long now)
    {
        int day = GameWeek.Today;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (!BreakService.IsFloorCrew(e) || !OnTheClock(e) || BreakService.IsOnBreak(e)) continue;
            var r = e.Record;
            bool scared = HrRules.Scared(Of(r), day);
            if (Random.value < HrRules.MistakeChance(r.morale, r.fatigue, r.skillLevel, scared) * SupervisorService.MistakeFactor(r) * SupervisorCoaching.MistakeFactor(r) * SkillEffects.Down(r, "sel.eagle_eye", 0.20f) * TraitEffects.Mistakes(r)) { SkillActions.EndStreak(r); Notice(e, Infraction.Inaccurate, Mistakes[Random.Range(0, Mistakes.Length)], now + 90); }
            if (Random.value < HrRules.RecklessChance(r.accidentRisk, scared)) Notice(e, Infraction.Reckless, Unsafe[Random.Range(0, Unsafe.Length)], now + 45);
            if (Random.value < TraitEffects.SlackPerHour(r, HrRules.SlackChance(r.morale, scared) * SupervisorService.SlackFactor(r))) Slack(e);
        }
    }

    /// <summary>From now until <paramref name="until"/> a supervisor who sees them will notice this.</summary>
    public static void Notice(EmployeeIdentity e, Infraction what, string detail, long until) => s_evidence.Add(new Evidence { e = e, what = what, detail = detail, until = until });

    public static void Slack(EmployeeIdentity e)
    {
        if (!IsHeld(e)) s_slackers.Add(new Slacker { e = e, since = GameWeek.NowMinute });
    }

    private static void TickSlackers(long now)
    {
        for (int i = s_slackers.Count - 1; i >= 0; i--)
        {
            var s = s_slackers[i];
            bool gone = s.e == null || !BreakService.IsFloorCrew(s.e) || ShiftDutyService.IsOffDuty(s.e) || BreakService.IsOnRealBreak(s.e) || AccidentService.IsHeld(s.e) || AmbulanceService.IsPatient(s.e);
            if (gone || (!s.started && now - s.since > 60)) { s_slackers.RemoveAt(i); continue; }
            var nav = s.e.GetComponent<AiNavigation>();
            if (!s.started)
            {
                if (!BreakService.IsBetweenJobs(s.e)) continue;
                s.started = true; s.until = now + HrRules.SlackMinutes;
                if (s.e.AssignedSlot == null && nav != null)
                {
                    var off = Random.insideUnitCircle.normalized * 5f;
                    nav.CancelSeekPosition(); nav.SetTaskBusy(true);
                    nav.SeekPosition(s.e.transform.position + new Vector3(off.x, 0f, off.y), () => { });
                }
                continue;
            }
            if (now >= s.until) { s_slackers.RemoveAt(i); if (s.e.AssignedSlot == null) ShiftDutyService.GoToWork(s.e); continue; }
            var body = s.e.GetComponent<EmployeeBodyLanguage>();
            if (body != null && body.CanReact() && !MoodClipPlayer.For(s.e).IsPlaying) body.PlayClip(MoodClipKind.Chill, Random.Range(6f, 12f));
        }
    }

    // ── supervisors ───────────────────────────────────────────────────────────────────────────────────────

    private static bool IsFreeSupervisor(EmployeeIdentity e) => OnTheClock(e) && (s_meeting == null || s_meeting.sup != e) && !SupervisorTalks.IsBoss(e) && !CrewStage.IsHeld(e);

    private static void TickSupervisors(long now)
    {
        foreach (var sup in new List<EmployeeIdentity>(WithRole(EmployeeRole.Supervisor)))
        {
            if (!IsFreeSupervisor(sup)) { s_patrols.Remove(sup); continue; }
            var nav = sup.GetComponent<AiNavigation>();
            if (nav == null) continue;
            if (!s_patrols.TryGetValue(sup, out var p)) s_patrols[sup] = p = new Patrol { nextLine = Time.time + Random.Range(20f, 60f) };
            Look(sup, p, now);
            if (p.walking)
            {
                if (nav.IsSeekingTask && Time.time - p.since < 60f) continue;
                p.walking = false; p.until = Time.time + Random.Range(5f, 12f);
                nav.CancelSeekPosition();
                sup.GetComponent<EmployeeBodyLanguage>()?.PlayClip(MoodClipKind.Chill, 4f);
                continue;
            }
            if (Time.time < p.until) continue;
            if (SupervisorCoaching.Next(sup, now)) continue;
            var who = SomebodyToWatch(sup);
            if (who == null) { p.until = Time.time + 10f; continue; }
            Vector3 away = sup.transform.position - who.transform.position; away.y = 0f;
            p.goal = who.transform.position + (away.sqrMagnitude > 1f ? away.normalized : Vector3.right) * 5f;
            p.walking = true; p.since = Time.time;
            nav.CancelSeekPosition(); nav.SetTaskBusy(true);
            nav.SeekPosition(p.goal, () => { });
        }
        if (s_patrols.Count > 0) foreach (var e in new List<EmployeeIdentity>(s_patrols.Keys)) if (e == null) s_patrols.Remove(e);
    }

    private static EmployeeIdentity SomebodyToWatch(EmployeeIdentity sup)
    {
        EmployeeIdentity pick = null; int n = 0;
        foreach (var e in EmployeeRegistry.Instance.All)
            if (e != sup && BreakService.IsFloorCrew(e) && OnTheClock(e) && e.Record.role != EmployeeRole.Buyer && (e.transform.position - sup.transform.position).sqrMagnitude > 64f && Random.Range(0, ++n) == 0) pick = e;
        return pick;
    }

    private static void Look(EmployeeIdentity sup, Patrol p, long now)
    {
        float sight = SupervisorService.Sight(sup);
        foreach (var s in s_slackers)
            if (s.started && s.until > now && now - (s.until - HrRules.SlackMinutes) >= 3 && Sees(sup, s.e, sight))
            {
                s.until = now;
                Caught(sup, s.e, Infraction.Slacking, "Standing around with work waiting.");
                return;
            }
        for (int i = s_evidence.Count - 1; i >= 0; i--)
        {
            var v = s_evidence[i];
            if (now > v.until || v.e == null) { s_evidence.RemoveAt(i); continue; }
            if (!OnTheClock(v.e) || !Sees(sup, v.e, sight)) continue;
            s_evidence.RemoveAt(i);
            Caught(sup, v.e, v.what, v.detail);
            return;
        }
        if (Time.time < p.nextLine) return;
        p.nextLine = Time.time + Random.Range(60f, 140f);
        WorldSpeechBubbles.Show(sup.transform, SupervisorService.RoundsLine(sup), 5f);
    }

    private static void Caught(EmployeeIdentity sup, EmployeeIdentity e, Infraction what, string detail)
    {
        if (SupervisorService.LetsItGo(sup, e, what)) return;
        if (SupervisorCoaching.Coaches(sup, e, what)) return;
        SupervisorService.ToldOff(sup, e);
        // Nobody to write it up for, or HR has had its small one for today: a word is enough.
        if (!Open || (HrRules.StartsAt(what) == HrStep.Verbal && s_state.smallDay == GameWeek.Today)) return;
        if (OpenSheet(e.Record) != null) return;
        File(e, what, detail, sup.Record.employeeName);
    }

    /// <summary>Within this many metres with no wall in between.</summary>
    public static bool Sees(EmployeeIdentity a, EmployeeIdentity b, float meters)
    {
        if (!SameFloor.Is(a.transform.position, b.transform.position)) return false;
        Vector3 from = a.transform.position + Vector3.up * 1.6f, to = b.transform.position + Vector3.up * 1.4f;
        if ((to - from).sqrMagnitude > meters * meters) return false;
        foreach (var h in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
        {
            var p = h.collider.GetComponentInParent<PlacedObject>();
            if (p != null && p.data != null && p.data.category == "Walls") return false;
        }
        return true;
    }

    // ── the paper ─────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Puts a sheet on HR's desk about somebody. Nothing happens without HR and an office. One open sheet per person: the worst counts.</summary>
    public static void File(EmployeeIdentity e, Infraction what, string detail, string by)
    {
        if (e == null || e.Record == null || !Active || JobTalkService.HasQuit(e.Record)) return;
        var r = e.Record; var f = Of(r);
        Like(r, HrRules.LikedChange(what));
        if (!Open) return;
        var w = OpenSheet(r);
        if (w != null && HrRules.StartsAt(what) <= HrRules.StartsAt(w.what)) return;
        if (HrRules.StartsAt(what) == HrStep.Verbal)
        {
            if (s_state.smallDay == GameWeek.Today) return;
            s_state.smallDay = GameWeek.Today;
        }
        if (w == null) f.sheets.Add(w = new WriteUp { soft = TraitEffects.TalksItDown(r) });
        long now = GameWeek.NowMinute;
        w.day = GameWeek.Today; w.minute = (int)(now % 1440); w.what = what; w.detail = detail; w.by = by;
        SystemsLogWindow.LogWarning($"{r.employeeName} is getting written up: {HrRules.Name(what).ToLowerInvariant()}. {detail}");
    }

    /// <summary>Somebody who was turned down keeps trying. The second time it goes to HR.</summary>
    public static void TurnedDown(EmployeeIdentity who, EmployeeIdentity by)
    {
        if (!Active || who?.Record == null || by?.Record == null) return;
        var f = Of(who.Record);
        f.saidNo.Add(by.Record.employeeGuid);
        if (f.saidNo.FindAll(g => g == by.Record.employeeGuid).Count <= HrRules.NoMeansNo) return;
        f.saidNo.RemoveAll(g => g == by.Record.employeeGuid);
        EmployeeFeelings.Add(by, Feeling.Safe, -8f);
        File(who, Infraction.Harassment, $"Would not leave {by.Record.employeeName} alone after being told no.", by.Record.employeeName);
    }

    // ── midnight ──────────────────────────────────────────────────────────────────────────────────────────

    public static void NewDay(int day)
    {
        if (!Active || EmployeeRegistry.Instance == null) return;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || e.SystemManaged) continue;
            var r = e.Record; var f = Of(r);
            Like(r, HrRules.LikedDaily(r.morale));
            if (HrRules.Forgive(f, day)) EmployeeCareer.Note(r, $"Two clean weeks. HR file: {HrRules.Name(f.step).ToLowerInvariant()}", 1);
            if (f.sheets.Count > 30) f.sheets.RemoveAll(w => !w.open && day - w.day > 60);
        }
        RomanceService.NewDay(day);
        SupervisorService.NewDay();
        SupervisorTrouble.NewDay(day);
    }

    // ── loop ──────────────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        TickTalk();
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.5f;
        if (EmployeeRegistry.Instance == null || GameWeek.Service() == null || ShiftDutyService.Loading || Time.timeScale <= 0f) return;
        if (!Active) { if (s_meeting != null) CallOff(); s_slackers.Clear(); s_evidence.Clear(); return; }
        long now = GameWeek.NowMinute;
        ReportLate(now);
        long hour = now / 60;
        if (_lastHour >= 0 && hour == _lastHour + 1) { HourOnTheFloor(now); SupervisorService.Hour(); SupervisorTrouble.Hour(now); }
        _lastHour = hour;
        TickSlackers(now);
        TickSupervisors(now);
        SupervisorService.Tick(now);
        SupervisorTrouble.Tick(now);
        TickMeeting(now);
    }
}
