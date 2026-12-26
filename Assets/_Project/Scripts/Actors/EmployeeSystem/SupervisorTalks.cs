using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;
using K = TalkKind;
using R = TalkReaction;

/// <summary>
/// Supervisors bringing the boss's news in person (2026-12-24, step 2). An order (overtime, go home, cheer up, get moving) sends the nearest free supervisor over; they
/// talk in speech bubbles while the game runs, and it goes the way <see cref="SupervisorTalkRules"/> says. A no or a blow-up puts a card on screen
/// (<see cref="SupervisorTalkUI"/>): the player steps in, or the supervisor handles it their own way. The worker is held by <see cref="CrewStage"/>, the supervisor from
/// here. Never loses an order: no free moment in time = settled the old way. Not saved. Off in HAL blocks and without a supervisor on shift.
/// </summary>
public class SupervisorTalks : MonoBehaviour
{
    public const string ActionCheer = "Send Boss: Cheer Up", ActionMove = "Send Boss: Get Moving", ActionPraise = "Send Boss: Praise", ActionTrain = "Send Boss: Train (30 min)";

    internal enum Step { Queue, Walk, Talk, Lesson, Card, After }
    internal struct Beat { public bool boss; public string line, clip; public float seconds; }

    public sealed class Talk
    {
        public EmployeeIdentity e, boss;
        public K kind;
        public int hours;
        public R reaction;
        public float left;                       // real seconds left on the card
        internal long limit;
        internal Step step;
        internal CrewStage.Part part;
        internal readonly Queue<Beat> beats = new();
        internal float beatLeft, nextWalk;
        internal Vector3 walkTo;
        internal Action done;                    // what it comes to, done when the last word is said
        public bool Over;
        internal bool own, danger;               // the supervisor's own idea: quiet, short-lived, gives way to the player
        internal long lessonFrom = -1;           // a lesson: when it began
        internal int word;
    }

    private static SupervisorTalks s_instance;
    private static readonly List<Talk> s_talks = new();
    private static readonly Dictionary<(string, K), (int day, int count)> s_visits = new();
    private static readonly Dictionary<string, (float pace, long until)> s_push = new();
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_talks.Clear(); s_visits.Clear(); s_push.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("SupervisorTalks");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<SupervisorTalks>();
    }

    /// <summary>A load or a new scene: everybody is new.</summary>
    public static void Clear() { SupervisorTalkUI.Close(); s_talks.Clear(); s_visits.Clear(); s_push.Clear(); }

    // ── who ───────────────────────────────────────────────────────────────────────────────────────────────

    private static Talk Of(EmployeeIdentity e) { foreach (var t in s_talks) if (t.e == e) return t; return null; }
    public static bool IsBoss(EmployeeIdentity e) { foreach (var t in s_talks) if (t.boss == e) return true; return false; }

    private static bool OnShift(EmployeeIdentity s) => HrService.OnTheClock(s) && !BreakService.IsOnRealBreak(s) && !AccidentService.IsHeld(s) && !JobTalkService.HasQuit(s.Record);

    /// <summary>The nearest supervisor on shift; a free one first.</summary>
    public static EmployeeIdentity WhoGoes(EmployeeIdentity e, bool mustBeFree = false)
    {
        EmployeeIdentity best = null; float d = float.MaxValue;
        if (e == null || EmployeeRegistry.Instance == null) return null;
        foreach (var s in EmployeeRegistry.Instance.All)
        {
            if (s == null || s == e || s.Record == null || s.Record.role != EmployeeRole.Supervisor || !OnShift(s)) continue;
            bool free = !IsBoss(s) && !CrewStage.IsHeld(s) && !HrService.IsFetching(s);
            if (mustBeFree && !free) continue;
            float x = Vector3.Distance(s.transform.position, e.transform.position) + (free ? 0f : 1000f);
            if (x < d) { d = x; best = s; }
        }
        return best;
    }

    /// <summary>Somebody a supervisor can walk up to: floor crew at work. The Buyer sits in an office and is called.</summary>
    public static bool CanTalkTo(EmployeeIdentity e) =>
        EmployeeFeelings.Active && e != null && e.Record != null && BreakService.IsFloorCrew(e) && e.Record.role != EmployeeRole.Buyer && HrService.OnTheClock(e) && !JobTalkService.HasQuit(e.Record) && WhoGoes(e) != null;

    public static TalkFacts Facts(EmployeeIdentity e, EmployeeIdentity boss, K kind, int hours)
    {
        var r = e.Record; var o = SupervisorService.Opinion(r, boss.Record);
        s_visits.TryGetValue((r.employeeGuid, kind), out var v);
        return new TalkFacts
        {
            kind = kind, hours = hours, morale = r.morale, fatigue = r.fatigue, overtime = EmployeeTraits.OvertimeAttitude(r),
            home = EmployeeTraits.Has(r, TraitPair.Hours, true) ? 1 : EmployeeTraits.Has(r, TraitPair.Hours, false) ? -1 : 0,
            upbeat = EmployeeTraits.Has(r, TraitPair.Outlook, true), grumpy = EmployeeTraits.Has(r, TraitPair.Outlook, false), sensitive = EmployeeTraits.Has(r, TraitPair.Skin, false),
            undeserved = kind == K.Praise && !SupervisorCoaching.Deserves(e), respect = o.respect, fear = o.fear, lead = SupervisorService.TraitsOf(boss.Record), repeats = v.day == GameWeek.Today ? v.count : 0,
        };
    }

    // ── orders ────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Sends a supervisor over. False = nobody to send (or nobody to send to): the caller does it the old way.</summary>
    public static bool Order(EmployeeIdentity e, K kind, int hours = 0)
    {
        if (s_instance == null || !CanTalkTo(e)) return false;
        var busy = Of(e);
        if (busy != null && busy.own) { CutShort(busy); busy = null; }
        if (busy != null) { UIToast.Show($"{(busy.boss != null ? First(busy.boss) : "A supervisor")} is already going to talk to {e.Record.employeeName}.", 3f); return true; }
        long now = GameWeek.NowMinute, limit = now + (kind == K.Train ? CoachRules.LessonQueueMinutes : SupervisorTalkRules.GiveUpMinutes);
        if (kind == K.Overtime)
        {
            long end = EmployeeOvertimeService.OvertimeStart(e.Record, now);
            if (end > now) limit = Math.Min(limit, end - SupervisorTalkRules.BeforeShiftEnd);
            if (limit <= now) return false;      // the shift is nearly over: no time for a walk
        }
        var t = new Talk { e = e, kind = kind, hours = hours, limit = limit };
        if (WhoGoes(e, true) == null)
            foreach (var own in s_talks) if (own.own && own.boss != null) { CutShort(own); break; }          // somebody drops their own idea for this
        int behind = kind == K.Train ? -1 : s_talks.FindIndex(x => x.kind == K.Train && x.step == Step.Queue);
        if (behind >= 0) s_talks.Insert(behind, t); else s_talks.Add(t);                                      // a word goes before the lessons still waiting
        var boss = WhoGoes(e);
        UIToast.Show(IsBoss(boss) ? $"{boss.Record.employeeName} is busy, and talks to {e.Record.employeeName} next." : $"{boss.Record.employeeName} is on the way to {e.Record.employeeName}.", 2.5f);
        return true;
    }

    /// <summary>A supervisor's own idea (praise, coaching, a lesson). False = not now. No toast, no waiting around, gone as soon as the player wants something.</summary>
    public static bool StartOwn(EmployeeIdentity boss, EmployeeIdentity e, K kind, bool danger = false)
    {
        if (s_instance == null || boss == null || !CanTalkTo(e) || IsWanted(e) || IsBoss(boss) || !OnShift(boss) || CrewStage.IsHeld(boss) || HrService.IsFetching(boss)) return false;
        s_talks.Add(new Talk { e = e, boss = boss, kind = kind, own = true, danger = danger, step = Step.Walk, limit = GameWeek.NowMinute + CoachRules.OwnPatience });
        return true;
    }

    /// <summary>Somebody is on the way to them, or talking to them.</summary>
    public static bool IsWanted(EmployeeIdentity e) => Of(e) != null;

    /// <summary>The player wants something else: what was done so far counts.</summary>
    private static void CutShort(Talk t)
    {
        if (t.step < Step.Talk) { Close(t); return; }
        if (t.done == null) Landed(t);
        Finish(t);
    }

    /// <summary>What the player can order for this person: the four visits, or the focus of a supervisor.</summary>
    public static void AddActions(EmployeeIdentity e, List<string> choices)
    {
        if (e == null || e.Record == null) return;
        if (e.Record.role == EmployeeRole.Supervisor) { SupervisorTrouble.AddActions(e.Record, choices); SupervisorCoaching.AddFocusActions(e.Record, choices); return; }
        if (!Offers(e)) return;
        choices.Add(ActionCheer); choices.Add(ActionPraise); choices.Add(ActionMove); choices.Add(ActionTrain);
    }

    public static bool TryAction(string action, EmployeeIdentity e)
    {
        if (SupervisorCoaching.TryFocus(action, e) || SupervisorTrouble.TryAction(action, e)) return true;
        K kind;
        switch (action)
        {
            case ActionCheer: kind = K.CheerUp; break;
            case ActionMove: kind = K.GetMoving; break;
            case ActionPraise: kind = K.Praise; break;
            case ActionTrain: kind = K.Train; break;
            default: return false;
        }
        if (e == null || e.Record == null) return true;
        if (kind == K.Train && SupervisorCoaching.Of(e.Record).lessonDay == GameWeek.Today) { UIToast.Show($"{e.Record.employeeName} had a lesson today already. More won't stick.", 3f); return true; }
        if (!Order(e, kind))
            UIToast.Show(!EmployeeFeelings.Active ? "Not while HAL is running the place." : WhoGoes(e) == null ? "There is no supervisor on shift to send." : $"{e.Record.employeeName} is not on the floor right now.", 3f);
        return true;
    }

    /// <summary>The two visits belong in this person's Actions menu.</summary>
    public static bool Offers(EmployeeIdentity e) => CanTalkTo(e);

    /// <summary>The pace a talking-to left behind. 1 = none.</summary>
    public static float PaceFactor(EmployeeRecord r)
    {
        if (r == null || s_push.Count == 0 || !s_push.TryGetValue(r.employeeGuid, out var p)) return 1f;
        return GameWeek.NowMinute < p.until ? 1f + p.pace : 1f;
    }

    public static string Describe(EmployeeIdentity e)
    {
        if (s_talks.Count == 0 || e == null) return null;
        var t = Of(e);
        if (t != null) return t.step <= Step.Walk ? (t.boss != null ? $"{First(t.boss)} wants a word" : "A supervisor wants a word") : null;
        foreach (var b in s_talks) if (b.boss == e) return b.step == Step.Lesson ? $"Teaching {b.e.Record.employeeName}" : b.step == Step.Walk ? $"Going to talk to {b.e.Record.employeeName}" : $"Talking to {b.e.Record.employeeName}";
        return null;
    }

    // ── loop ──────────────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        if (s_talks.Count == 0) return;
        if (ShiftDutyService.Loading || EmployeeRegistry.Instance == null || Time.timeScale <= 0f || UIModalGuard.IsBlockingWorld) return;
        float dt = Time.unscaledDeltaTime;     // speech bubbles run on real time too, at every game speed
        foreach (var t in s_talks)
        {
            if (t.step >= Step.Talk && t.boss != null && t.e != null) Face(t.boss.transform, t.e.transform.position);
            if (t.step is Step.Talk or Step.Lesson or Step.After) t.beatLeft -= dt;
            else if (t.step == Step.Card && SupervisorTalkUI.Showing == t) t.left -= dt;
        }
        _tick -= dt;
        if (_tick > 0f) return;
        _tick = 0.2f;
        long now = GameWeek.NowMinute;
        foreach (var t in new List<Talk>(s_talks)) if (!t.Over) Advance(t, now);
    }

    private static void Face(Transform who, Vector3 at)
    {
        Vector3 f = at - who.position; f.y = 0f;
        if (f.sqrMagnitude > 0.04f) who.rotation = Quaternion.RotateTowards(who.rotation, Quaternion.LookRotation(f), 300f * Time.deltaTime);
    }

    private static float Flat(Vector3 a, Vector3 b) => SameFloor.Distance(a, b);

    private static void Advance(Talk t, long now)
    {
        if (t.e == null || t.e.Record == null || !EmployeeFeelings.Active) { Close(t); return; }
        if (t.step >= Step.Talk)
        {
            // Somebody is gone in the middle of it (hurt, called away, shift over): what was said counts, no more words.
            if (t.boss == null || !OnShift(t.boss) || t.part == null || t.part.Over)
            {
                if (t.done == null) { if (t.reaction >= R.Refuse) Settle(t, null); else Landed(t); }
                Finish(t);
                return;
            }
            StayClose(t);
            if (t.step == Step.Card)
            {
                if (SupervisorTalkUI.Showing == null) SupervisorTalkUI.Open(t);
                if (t.left <= 0f) StepInWith(t, null);
                return;
            }
            if (t.step == Step.Lesson)
            {
                if (now >= t.lessonFrom + CoachRules.LessonMinutes) { Landed(t); t.step = Step.After; }
                else { if (t.beatLeft <= 0f) LessonWord(t); return; }
            }
            if (t.beatLeft > 0f) return;
            if (t.beats.Count > 0) { Say(t, t.beats.Dequeue()); return; }
            if (t.step == Step.After || t.done != null) { Finish(t); return; }
            if (t.kind == K.Train)
            {
                t.step = Step.Lesson; t.lessonFrom = now; t.beatLeft = 0f;
                if (t.part != null) t.part.what = $"In a lesson with {First(t.boss)}";
                return;
            }
            t.step = Step.Card; t.left = SupervisorTalkRules.CardSeconds;
            SupervisorTalkUI.Open(t);
            return;
        }

        if (!CanStill(t.e) || now >= t.limit) { OldWay(t); return; }
        if (t.boss != null && (!OnShift(t.boss) || CrewStage.IsHeld(t.boss) || HrService.IsFetching(t.boss))) { if (t.own) { Close(t); return; } t.boss = null; t.step = Step.Queue; }
        if (t.boss == null)
        {
            if (WhoGoes(t.e) == null) { OldWay(t); return; }
            t.boss = WhoGoes(t.e, true);
            if (t.boss == null) return;          // the only one is busy: next
            t.step = Step.Walk; t.nextWalk = 0f;
        }
        Vector3 at = t.e.transform.position;
        float d = Flat(t.boss.transform.position, at);

        // The worker takes nothing new once the supervisor is close, finishes the job in hand and waits.
        if (t.part != null && t.part.Over) t.part = null;
        if (d < 25f)
        {
            HrService.StopSlacking(t.e);
            if (t.part == null && CrewStage.Available(t.e))
            {
                var boss = t.boss;
                var p = new CrewStage.Part { e = t.e, spot = at, look = () => boss != null ? boss.transform.position : at, minutes = 1000, patience = 1000, what = $"Talking to {First(boss)}" };
                if (CrewStage.Join(p)) t.part = p;
            }
        }
        if (t.part != null && !t.part.joined) t.part.spot = at;

        var nav = t.boss.GetComponent<AiNavigation>();
        if (nav == null) { OldWay(t); return; }
        bool close = d < 2.4f || (d < 4f && !nav.IsSeekingTask && t.nextWalk > 0f);
        if (!close)
        {
            if (Time.time < t.nextWalk || (nav.IsSeekingTask && Flat(t.walkTo, at) < 3f)) return;
            Vector3 back = t.boss.transform.position - at; back.y = 0f;
            t.walkTo = at; t.nextWalk = Time.time + 2f;
            nav.CancelSeekPosition(); nav.SetTaskBusy(true);
            nav.SeekPosition(CrewStage.Reachable(t.boss, at + back.normalized * 1.6f, 1.5f) ?? at, () => { });
            return;
        }
        if (nav.IsSeekingTask && d < 1.9f) CrewStage.StandStill(t.boss);
        if (t.part == null || !t.part.There) return;
        CrewStage.StandStill(t.boss); nav.SetTaskBusy(true);
        Begin(t);
    }

    /// <summary>Somebody got pushed away in the middle of it: the supervisor walks back to them and goes on talking.</summary>
    private static void StayClose(Talk t)
    {
        Vector3 at = t.e.transform.position;
        float d = Flat(t.boss.transform.position, at);
        var nav = t.boss.GetComponent<AiNavigation>();
        if (nav == null) return;
        if (nav.IsSeekingTask) { if (d < 1.9f) CrewStage.StandStill(t.boss); return; }
        if (d < 3.6f || Time.time < t.nextWalk) return;
        t.nextWalk = Time.time + 3f;
        Vector3 back = t.boss.transform.position - at; back.y = 0f;
        nav.SetTaskBusy(true);
        nav.SeekPosition(CrewStage.Reachable(t.boss, at + back.normalized * 1.6f, 1.5f) ?? at, () => { });
    }

    private static bool CanStill(EmployeeIdentity e) => HrService.OnTheClock(e) && !JobTalkService.HasQuit(e.Record);

    // ── the talk ──────────────────────────────────────────────────────────────────────────────────────────

    private static readonly Queue<string> s_said = new();

    private static string Pick(string[] lines)
    {
        string s = lines[Random.Range(0, lines.Length)];
        for (int i = 0; i < 6 && s_said.Contains(s); i++) s = lines[Random.Range(0, lines.Length)];
        s_said.Enqueue(s); if (s_said.Count > 20) s_said.Dequeue();
        return s;
    }

    private static string First(EmployeeIdentity e) { var n = e.Record.employeeName ?? ""; int i = n.IndexOf(' '); return i > 0 ? n.Substring(0, i) : n; }

    private static void Add(Talk t, bool boss, string line, string clip = null)
    {
        string said = string.Format(line, First(t.e), First(t.boss), t.hours);
        if (line == line.ToUpperInvariant()) said = said.ToUpperInvariant();     // whoever yells, yells the name too
        t.beats.Enqueue(new Beat { boss = boss, line = said, clip = clip, seconds = Mathf.Clamp(1.6f + line.Length * 0.045f, 2.6f, 5f) });
    }

    private static void Say(Talk t, Beat b)
    {
        t.beatLeft = b.seconds;
        var who = b.boss ? t.boss : t.e;
        WorldSpeechBubbles.Show(who.transform, b.line, b.seconds + 0.4f);
        Play(who, b.clip ?? "Talking", b.seconds);
    }

    private static void Play(EmployeeIdentity who, string clip, float seconds)
    {
        var c = MoodClipLibrary.Exact(clip);
        if (c != null) MoodClipPlayer.For(who).Play(c, seconds);
    }

    private static bool Hot(Talk t) => SupervisorRules.Has(SupervisorService.TraitsOf(t.boss.Record), LeadPair.Temper, false);

    private static void Begin(Talk t)
    {
        t.step = Step.Talk; t.beatLeft = 0f;
        t.reaction = SupervisorTalkRules.React(Facts(t.e, t.boss, t.kind, t.hours), Random.value);
        if (SupervisorTalkRules.IsVisit(t.kind))
        {
            var key = (t.e.Record.employeeGuid, t.kind);
            s_visits.TryGetValue(key, out var v);
            s_visits[key] = (GameWeek.Today, v.day == GameWeek.Today ? v.count + 1 : 1);
        }
        Speak(t, Random.value);
    }

    private static void Speak(Talk t, float roll)
    {
        var l = SupervisorService.TraitsOf(t.boss.Record);
        string open = roll < 0.75f && l.traits.Count > 0 && l.traits[Random.Range(0, l.traits.Count)] is { } s ? SupervisorTalkLines.Style[(t.kind, s.pair, s.good)] : Pick(SupervisorTalkLines.Openers[t.kind]);
        Add(t, true, open, Hot(t) ? "Yelling" : null);
        bool hates = SupervisorService.Opinion(t.e.Record, t.boss.Record).respect < SupervisorRules.Disliked;
        Add(t, false, Pick(SupervisorTalkLines.Reaction[(t.kind, t.reaction)]), t.reaction switch
        {
            R.Glad => t.kind == K.SendHome ? "Laughing" : "Clapping", R.Sulk => "Defeated", R.Refuse => "Standing Arguing", R.BlowUp => hates ? "Insult" : "Yelling", _ => null,
        });
        if (t.reaction < R.Refuse && t.kind != K.Train) Landed(t);           // a lesson is judged when it is over
    }

    /// <summary>During a lesson they take turns: the supervisor shows it, the worker tries.</summary>
    private static void LessonWord(Talk t)
    {
        bool boss = t.word++ % 2 == 0;
        var who = boss ? t.boss : t.e;
        string line = string.Format(Pick(boss ? SupervisorTalkLines.LessonBoss : t.reaction == R.Sulk ? SupervisorTalkLines.LessonBored : SupervisorTalkLines.LessonWorker), First(t.e), First(t.boss));
        t.beatLeft = Random.Range(6f, 8.5f);
        WorldSpeechBubbles.Show(who.transform, line, 4.5f);
        Play(who, t.word % 4 < 2 ? "Talking" : "Searching Files High", 5f);
    }

    /// <summary>It worked, more or less: the supervisor's answer and what it comes to.</summary>
    private static void Landed(Talk t)
    {
        var way = t.boss != null ? SupervisorTalkRules.OwnWay(SupervisorService.TraitsOf(t.boss.Record)) : TalkWay.TalkDown;
        int asked = t.hours;
        if (t.reaction == R.Haggle && t.kind == K.Overtime) t.hours = SupervisorTalkRules.HoursAfterHaggle(t.hours, way);
        if (t.boss != null)
            Add(t, true, Pick(t.reaction switch
            {
                _ when t.kind == K.Train => t.reaction == R.Sulk ? SupervisorTalkLines.LessonEndBad : SupervisorTalkLines.LessonEnd,
                R.Glad => SupervisorTalkLines.AfterGlad,
                R.Fine => SupervisorTalkLines.AfterFine,
                R.Haggle => t.kind == K.Overtime ? (way == TalkWay.Insist ? SupervisorTalkLines.HaggleHold : SupervisorTalkLines.HaggleYield) : t.kind == K.SendHome ? SupervisorTalkLines.HaggleHome : SupervisorTalkLines.HaggleCoffee,
                _ => SupervisorTalkLines.AfterSulk,
            }));
        var effect = SupervisorTalkRules.Effect(t.kind, t.reaction);
        if (t.reaction == R.Haggle && way == TalkWay.Insist) { effect.respect = -1f; effect.appreciated = -1f; }
        bool coffee = t.reaction == R.Haggle && SupervisorTalkRules.IsVisit(t.kind);
        string how = t.reaction switch
        {
            R.Glad => "went really well", R.Fine => "went fine", R.Sulk => "did not go down well", _ => coffee ? "cost a coffee" : t.hours < asked ? $"got bargained down to {t.hours} h" : "took some bargaining",
        };
        t.done = () =>
        {
            Apply(t, effect);
            if (SupervisorTalkRules.Teaches(t.kind)) how += Taught(t);
            Report(t, how, t.reaction == R.Sulk && !t.own);
            if (t.kind is K.Praise or K.Train && t.boss != null && SupervisorService.IsFavourite(t.e.Record, t.boss.Record)) SupervisorTrouble.Favoured(t.boss, t.e);
            if (t.kind == K.Overtime) EmployeeOvertimeService.Agreed(t.e, t.hours, SupervisorTalkRules.OvertimeMorale(EmployeeOvertimeService.MoraleFor(t.e.Record, t.hours), t.reaction, Respected(t)));
            else if (t.kind == K.SendHome) EmployeeOvertimeService.GoesHome(t.e, effect.morale);
            if (coffee) Coffee(t);
        };
    }

    /// <summary>What praise, coaching or a lesson leaves behind, as the end of a sentence.</summary>
    private static string Taught(Talk t)
    {
        var r = t.e.Record; var n = SupervisorCoaching.Of(r);
        if (t.kind == K.Praise) { n.praiseDay = GameWeek.Today; return ""; }
        float gain = GrowthRules.Coached;
        if (t.kind == K.Coach)
        {
            n.coachedUntil = GameWeek.NowMinute + CoachRules.CoachedMinutes;
            if (t.reaction == R.Sulk) gain = 0f;
            if (t.danger) { r.accidentRisk = Mathf.Max(0f, r.accidentRisk - 10f); r.safety = Mathf.Min(100f, r.safety + 1f); }
        }
        else
        {
            float share = t.lessonFrom < 0 ? 0f : Mathf.Clamp01((GameWeek.NowMinute - t.lessonFrom) / (float)CoachRules.LessonMinutes);
            if (share <= 0f || t.boss == null) return ", but there was no time for it";
            gain = share * CoachRules.LessonGain(r.skillLevel, r.fatigue, SupervisorService.TraitsOf(t.boss.Record), t.boss.Record.skillLevel, t.reaction);
            n.lessons++; n.lessonDay = GameWeek.Today;
        }
        if (gain <= 0f) return "";
        bool up = GrowthService.Award(r, gain);
        EmployeeMorale.Float(t.e, up ? $"Level {r.skillLevel}!" : $"+{gain:0} experience", EmployeeMorale.UpColor);
        return up ? $": +{gain:0} experience, now level {r.skillLevel}" : $": +{gain:0} experience";
    }

    private static bool Respected(Talk t) => t.boss != null && SupervisorService.Opinion(t.e.Record, t.boss.Record).respect >= SupervisorRules.Respected;

    /// <summary>The player's choice on the card, null = the supervisor handles it.</summary>
    public static void StepInWith(Talk t, StepIn? how)
    {
        if (t == null || t.Over || t.step != Step.Card) return;
        if (SupervisorTalkUI.Showing == t) SupervisorTalkUI.Close();
        t.step = Step.After; t.beatLeft = 0f;
        Settle(t, how);
    }

    public static int Cost(Talk t)
    {
        long now = GameWeek.NowMinute;
        float left = ShiftClock.ScheduledWindowAt(t.e.Record, now, out _, out long to) ? (to - now) / 60f : 4f;
        return SupervisorTalkRules.SweetenCost(t.kind, t.e.Record.hourlyWage, t.hours, left);
    }

    public static float Cave(Talk t)
    {
        var o = SupervisorService.Opinion(t.e.Record, t.boss.Record);
        return SupervisorTalkRules.CaveChance(o.respect, o.fear, t.reaction == R.BlowUp);
    }

    private static void Settle(Talk t, StepIn? player)
    {
        var l = t.boss != null ? SupervisorService.TraitsOf(t.boss.Record) : null;
        bool blew = t.reaction == R.BlowUp, own = player == null, round = false;
        var how = player ?? StepIn.Drop;
        if (own && t.boss != null)
        {
            var way = SupervisorTalkRules.OwnWay(l);
            how = way == TalkWay.Insist ? StepIn.Insist : StepIn.Drop;
            if (way == TalkWay.TalkDown) round = Random.value < SupervisorTalkRules.TalkDownChance(l, SupervisorService.Opinion(t.e.Record, t.boss.Record).respect, blew);
            if (way == TalkWay.TalkDown) Add(t, true, Pick(SupervisorTalkLines.TalkDown));
        }
        bool visit = SupervisorTalkRules.IsVisit(t.kind);
        var effect = round ? SupervisorTalkRules.TalkedRound(t.kind) : SupervisorTalkRules.After(t.kind, how);
        if (own && !round && how == StepIn.Drop) effect.respect = -1f;       // gave up by themselves: not as bad as being overruled
        bool stays = true;                                                   // insisting on overtime: give in, or walk out
        if (how == StepIn.Insist && t.kind == K.Overtime) stays = t.boss != null && Random.value < Cave(t);

        if (t.boss != null)
        {
            if (!round && !(own && SupervisorTalkRules.OwnWay(l) == TalkWay.TalkDown))
                Add(t, true, Pick(how == StepIn.Sweeten ? (visit ? SupervisorTalkLines.BossCoffee : SupervisorTalkLines.BossPays) : how == StepIn.Insist ? (Hot(t) ? SupervisorTalkLines.InsistHot : SupervisorTalkLines.Insist)
                    : own ? SupervisorTalkLines.DropIt : SupervisorTalkLines.BossDrops), how == StepIn.Insist ? (Hot(t) ? "Yelling" : "Standing Arguing") : null);
            Add(t, false, Pick(round ? SupervisorTalkLines.TalkedRound : how == StepIn.Sweeten ? SupervisorTalkLines.Sweetened : how == StepIn.Drop ? SupervisorTalkLines.Dropped
                : t.kind == K.Overtime ? (stays ? SupervisorTalkLines.CavesIn : SupervisorTalkLines.WalksOut) : t.kind == K.SendHome ? SupervisorTalkLines.SentHomeMad : SupervisorTalkLines.VisitMad),
                how == StepIn.Insist && !round ? "Defeated" : how == StepIn.Sweeten ? "Clapping" : null);
        }
        if (how == StepIn.Sweeten && Cost(t) is int cost and > 0 && GameCore.Services.ServiceLocator.TryGet(out GameCore.Economy.MoneyService money))
        {
            money.Deduct(cost, FinanceCategory.Wages);
            SystemsLogWindow.Log($"You paid {t.e.Record.employeeName} ${cost} on top.");
        }
        string word = round ? "ended well after all" : how == StepIn.Sweeten ? "was settled by you" : how == StepIn.Drop ? "came to nothing" : stays ? "was settled the hard way" : "ended with a walk-out";
        t.done = () =>
        {
            Apply(t, effect);
            if (how == StepIn.Insist && !round && t.boss != null && Hot(t))
                foreach (var o in SupervisorService.Around(t.e, 12f)) SupervisorRules.Change(SupervisorService.Opinion(o.Record, t.boss.Record), -1f, 3f);
            Report(t, word, how == StepIn.Insist && !round);
            if (blew && t.boss != null) EmployeeCareer.Note(t.e.Record, $"Blew up at {t.boss.Record.employeeName}", 2);
            float normal = EmployeeOvertimeService.MoraleFor(t.e.Record, t.hours);
            if (t.kind == K.Overtime)
            {
                if (!stays) EmployeeOvertimeService.Refused(t.e, t.hours, normal, "and it was not up for discussion");
                else if (round || how != StepIn.Drop) EmployeeOvertimeService.Agreed(t.e, t.hours, how == StepIn.Sweeten ? SupervisorTalkRules.BonusMorale(normal) : SupervisorTalkRules.OvertimeMorale(normal, round ? R.Fine : R.BlowUp, false));
            }
            else if (t.kind == K.SendHome) { if (round || how != StepIn.Drop) EmployeeOvertimeService.GoesHome(t.e, effect.morale); }
            else if (how == StepIn.Sweeten) Coffee(t);
        };
    }

    // ── what it comes to ──────────────────────────────────────────────────────────────────────────────────

    private static void Apply(Talk t, TalkEffect f)
    {
        var r = t.e.Record;
        if (t.kind == K.Praise && TraitEffects.Praise(r) is var twice && twice != 1f) { f.appreciated *= twice; f.morale *= twice; }
        if (t.boss != null) SupervisorRules.Change(SupervisorService.Opinion(r, t.boss.Record), f.respect, f.fear);
        if (f.appreciated != 0f) EmployeeFeelings.Add(r, Feeling.Appreciated, f.appreciated);
        if (f.fun != 0f) EmployeeFeelings.Add(r, Feeling.Fun, f.fun);
        if (f.morale != 0f && SupervisorTalkRules.IsVisit(t.kind)) EmployeeMorale.Change(t.e, f.morale, $"talk with {(t.boss != null ? First(t.boss) : "the supervisor")}");
        if (f.pace > 0f) s_push[r.employeeGuid] = (f.pace, GameWeek.NowMinute + SupervisorTalkRules.PushMinutes);
    }

    private static void Coffee(Talk t) => BreakService.SendOnBreak(t.e, BreakKind.Coffee, out _);

    private static void Report(Talk t, string how, bool bad)
    {
        string about = t.kind switch { K.Overtime => "about overtime", K.SendHome => "about going home", K.CheerUp => "to cheer them up", K.Praise => "to say well done", K.Coach => t.danger ? "about working safely" : "about a mistake", K.Train => "in a lesson", _ => "about the pace" };
        string line = $"{(t.boss != null ? t.boss.Record.employeeName : "The supervisor")} talked to {t.e.Record.employeeName} {about}. It {how}.";
        if (bad) SystemsLogWindow.LogWarning(line); else SystemsLogWindow.Log(line);
        if (SupervisorTalkRules.IsVisit(t.kind) && !t.own) UIToast.Show(line, 3f);
    }

    /// <summary>The last word is said: everybody back to work, then the outcome.</summary>
    private static void Finish(Talk t)
    {
        Close(t);
        GrowthService.Award(t.boss, GrowthRules.SupervisorTalk);
        if (t.e != null && t.e.Record != null && t.e.Record.status == EmploymentStatus.Active && !JobTalkService.HasQuit(t.e.Record)) t.done?.Invoke();
    }

    private static void Close(Talk t)
    {
        t.Over = true;
        s_talks.Remove(t);
        if (SupervisorTalkUI.Showing == t) SupervisorTalkUI.Close();
        CrewStage.Leave(t.part);
        if (t.boss == null) return;
        MoodClipPlayer.For(t.boss).Stop();
        t.boss.GetComponent<AiNavigation>()?.CancelSeekPosition();   // HrService picks the rounds up again
    }

    /// <summary>It never came to a talk: as if there were no supervisor.</summary>
    private static void OldWay(Talk t)
    {
        Close(t);
        if (t.own) return;                     // it was only an idea
        var e = t.e;
        if (e == null || e.Record == null || e.Record.status != EmploymentStatus.Active || JobTalkService.HasQuit(e.Record)) return;
        if (t.kind == K.Overtime) EmployeeOvertimeService.AskStraight(e, t.hours);
        else if (t.kind == K.SendHome) { if (CanStill(e)) EmployeeOvertimeService.SendHomeStraight(e); }
        else UIToast.Show($"Nobody got to talk to {e.Record.employeeName}. Too busy.", 3f);
    }
}
