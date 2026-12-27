using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Supervisors in the running game (2026-12-24, step 1): their leadership traits, what every worker thinks of them, and what that does to the floor. HrService owns the
/// patrols and the catching and calls this. Numbers <see cref="SupervisorRules"/>, texts <see cref="SupervisorLines"/>. Without a supervisor every factor is 1. Off in HAL blocks.
/// </summary>
public static class SupervisorService
{
    /// <summary>The supervisor a worker has around, or had around last. Not saved.</summary>
    private sealed class Watch { public EmployeeIdentity boss; public string guid; public BossOpinion opinion; public bool example, mentor, inSight; public long seen; public float hourSeen; }

    private static readonly Dictionary<string, Watch> s_watch = new();
    private static readonly Dictionary<string, string> s_said = new();
    private static float s_next, s_nextRemark;

    public static bool Active => EmployeeFeelings.Active;
    public static void Clear() { s_watch.Clear(); s_said.Clear(); s_next = s_nextRemark = 0f; }

    // ── who they are ──────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The leadership of a supervisor, rolled the first time anybody looks. Null for every other job.</summary>
    public static Leadership TraitsOf(EmployeeRecord r)
    {
        if (r == null || r.role != EmployeeRole.Supervisor) return null;
        r.lead ??= new Leadership();
        r.lead.traits ??= new List<LeadTrait>();
        if (!r.lead.rolled) SupervisorRules.Roll(r.lead, r.skillLevel, () => Random.value);
        return r.lead;
    }

    public static float Sight(EmployeeIdentity boss) => SupervisorRules.SightMeters(TraitsOf(boss.Record));

    /// <summary>0..1, always the same for the same two people.</summary>
    private static float Pair(EmployeeRecord a, EmployeeRecord b, int salt)
    {
        unchecked
        {
            uint h = 2166136261u + (uint)salt;
            foreach (char c in a.employeeGuid + b.employeeGuid) h = (h ^ c) * 16777619u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return (h % 10000u) / 10000f;
        }
    }

    /// <summary>One in four is a pet of somebody who plays favorites.</summary>
    public static bool IsFavourite(EmployeeRecord worker, EmployeeRecord boss) =>
        SupervisorRules.Has(TraitsOf(boss), LeadPair.Fairness, false) && Pair(boss, worker, 7) < 0.25f;

    public static BossOpinion Opinion(EmployeeRecord worker, EmployeeRecord boss, bool make = true)
    {
        if (worker == null || boss == null) return null;
        worker.bossOpinions ??= new List<BossOpinion>();
        foreach (var o in worker.bossOpinions) if (o.boss == boss.employeeGuid) return o;
        if (!make) return null;
        var n = new BossOpinion { boss = boss.employeeGuid, respect = SupervisorRules.StartRespect, fear = SupervisorRules.StartFear };
        worker.bossOpinions.Add(n);
        return n;
    }

    /// <summary>What the crew thinks on average; count = how many have an opinion.</summary>
    public static (float respect, float fear, int count) CrewView(EmployeeRecord boss)
    {
        float r = 0f, f = 0f; int n = 0;
        if (EmployeeRegistry.Instance != null)
            foreach (var e in EmployeeRegistry.Instance.All)
            {
                var o = e != null && e.Record != null && e.Record != boss ? Opinion(e.Record, boss, false) : null;
                if (o != null) { r += o.respect; f += o.fear; n++; }
            }
        return n == 0 ? (0f, 0f, 0) : (r / n, f / n, n);
    }

    // ── on the floor ──────────────────────────────────────────────────────────────────────────────────────

    private static bool Counts(EmployeeIdentity e) => BreakService.IsFloorCrew(e) && HrService.OnTheClock(e);

    /// <summary>Every second: who has which supervisor in sight. With several, the one that matters most to them counts.</summary>
    public static void Tick(long now)
    {
        if (Time.time < s_next) return;
        s_next = Time.time + 1f;
        var bosses = new List<EmployeeIdentity>();
        foreach (var e in EmployeeRegistry.Instance.All)
            if (e != null && e.Record != null && e.Record.role == EmployeeRole.Supervisor && HrService.OnTheClock(e) && !BreakService.IsOnBreak(e)) bosses.Add(e);
        if (bosses.Count == 0 && s_watch.Count == 0) return;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || e.Record.role == EmployeeRole.Supervisor || !Counts(e)) continue;
            EmployeeIdentity near = null; BossOpinion op = null; float best = -1f;
            foreach (var b in bosses)
            {
                if (!HrService.Sees(b, e, Sight(b))) continue;
                var o = Opinion(e.Record, b.Record);
                float weight = Mathf.Abs(o.respect - 50f) + o.fear;
                if (weight > best) { best = weight; near = b; op = o; }
            }
            s_watch.TryGetValue(e.Record.employeeGuid, out var w);
            if (near != null)
            {
                if (w == null || w.boss != near)
                {
                    var l = TraitsOf(near.Record);
                    s_watch[e.Record.employeeGuid] = w = new Watch { boss = near, guid = near.Record.employeeGuid, hourSeen = w != null ? w.hourSeen : 0f,
                        example = SupervisorRules.Has(l, LeadPair.Example, true), mentor = SupervisorRules.Has(l, LeadPair.Teaching, true) };
                }
                w.opinion = op; w.inSight = true; w.seen = now; w.hourSeen += 1f;
            }
            else if (w != null && w.inSight) { w.inSight = false; Remark(e, w); }
        }
        if (now % 60 != 0) return;
        var gone = new List<string>();
        foreach (var kv in s_watch) if (kv.Value.boss == null || now - kv.Value.seen > 120) gone.Add(kv.Key);
        foreach (var g in gone) s_watch.Remove(g);
    }

    /// <summary>Said once the supervisor has walked off. Seldom, so it stays funny.</summary>
    private static void Remark(EmployeeIdentity e, Watch w)
    {
        if (Time.time < s_nextRemark || w.boss == null || Random.value > 0.35f) return;
        var o = w.opinion;
        var lines = o.fear >= SupervisorRules.Feared ? SupervisorLines.AfterFeared : o.respect >= SupervisorRules.Respected ? SupervisorLines.AfterRespected
            : o.respect < SupervisorRules.Disliked ? SupervisorLines.AfterDisliked : null;
        if (lines == null) return;
        s_nextRemark = Time.time + Random.Range(45f, 100f);
        Say(e, string.Format(lines[Random.Range(0, lines.Length)], First(w.boss.Record)), 4.5f);
    }

    private static string First(EmployeeRecord r) { var n = r.employeeName ?? ""; int i = n.IndexOf(' '); return i > 0 ? n.Substring(0, i) : n; }

    private static void Say(EmployeeIdentity e, string line, float seconds) => WorldSpeechBubbles.Show(e.transform, line, seconds);

    private static string Fresh(EmployeeIdentity e, string[] lines)
    {
        string id = e.Record.employeeGuid; s_said.TryGetValue(id, out var last);
        string line = lines[Random.Range(0, lines.Length)];
        for (int i = 0; i < 6 && line == last; i++) line = lines[Random.Range(0, lines.Length)];
        return s_said[id] = line;
    }

    /// <summary>What this supervisor says on the way round: their own style two times out of three.</summary>
    public static string RoundsLine(EmployeeIdentity boss)
    {
        var l = TraitsOf(boss.Record);
        if (l == null || l.traits.Count == 0 || Random.value > 0.67f) return HrLines.Pick(HrLines.SupervisorWalks, Random.value);
        var t = l.traits[Random.Range(0, l.traits.Count)];
        return Fresh(boss, SupervisorLines.Rounds[(t.pair, t.good)]);
    }

    /// <summary>A small thing this supervisor chooses not to see. True = nothing more happens.</summary>
    public static bool LetsItGo(EmployeeIdentity boss, EmployeeIdentity e, Infraction what)
    {
        if (HrRules.StartsAt(what) != HrStep.Verbal) return false;
        bool pet = IsFavourite(e.Record, boss.Record);
        if (Random.value >= SupervisorRules.LetGoChance(TraitsOf(boss.Record), pet)) return false;
        Say(boss, Fresh(boss, pet ? SupervisorLines.LetPetGo : SupervisorLines.LetGo), 4f);
        var o = Opinion(e.Record, boss.Record);
        if (pet) SupervisorRules.Change(o, 2f, -2f);
        else { var (r, f) = SupervisorRules.LetGo; float g = o.grudge; SupervisorRules.Change(o, r, f); o.grudge = g; }   // nobody holds it against them
        if (pet) SupervisorTrouble.Favoured(boss, e);
        SystemsLogWindow.Log($"Supervisor {boss.Record.employeeName} saw {e.Record.employeeName} ({HrRules.Name(what).ToLowerInvariant()}) and let it go.");
        return true;
    }

    /// <summary>Caught and told so. A Hothead does it in front of everyone.</summary>
    public static void ToldOff(EmployeeIdentity boss, EmployeeIdentity e)
    {
        var l = TraitsOf(boss.Record);
        bool hot = SupervisorRules.Has(l, LeadPair.Temper, false);
        var (r, f) = SupervisorRules.ToldOff(l);
        SupervisorRules.Change(Opinion(e.Record, boss.Record), r, f);
        Say(boss, Fresh(boss, hot ? SupervisorLines.Yelling : l != null && SupervisorRules.Has(l, LeadPair.Temper, true) ? SupervisorLines.Calm : HrLines.SupervisorSpots), 4f);
        if (!hot) return;
        boss.GetComponent<EmployeeBodyLanguage>()?.PlayClip(MoodClipKind.Angry, 4f);
        EmployeeFeelings.Add(e, Feeling.Appreciated, -4f);
        foreach (var other in Around(e, 12f))
            if (other != boss) { SupervisorRules.Change(Opinion(other.Record, boss.Record), -1f, 3f); EmployeeFeelings.Add(other, Feeling.Fun, -1f); }
    }

    public static List<EmployeeIdentity> Around(EmployeeIdentity e, float meters)
    {
        var l = new List<EmployeeIdentity>();
        foreach (var o in EmployeeRegistry.Instance.All)
            if (o != null && o != e && o.Record != null && o.Record.role != EmployeeRole.Supervisor && Counts(o) && (o.transform.position - e.transform.position).sqrMagnitude < meters * meters) l.Add(o);
        return l;
    }

    // ── time ──────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Every game hour: people on the same shift get to know each other, and an hour with a boss around leaves its mark.</summary>
    public static void Hour()
    {
        var all = EmployeeRegistry.Instance.All;
        int day = GameWeek.Today;
        foreach (var b in all)
        {
            if (b == null || b.Record == null || b.Record.role != EmployeeRole.Supervisor || !HrService.OnTheClock(b)) continue;
            var l = TraitsOf(b.Record);
            foreach (var e in all)
            {
                if (e == null || e.Record == null || e.Record.role == EmployeeRole.Supervisor || !Counts(e)) continue;
                var r = e.Record; bool pet = IsFavourite(r, b.Record);
                SupervisorRules.Toward(Opinion(r, b.Record),
                    SupervisorRules.RespectTarget(l, b.Record.skillLevel, EmployeeTraits.Has(r, TraitPair.Outlook, true), EmployeeTraits.Has(r, TraitPair.Outlook, false), pet, Pair(r, b.Record, 3) * 2f - 1f),
                    SupervisorRules.FearTarget(l, EmployeeTraits.Has(r, TraitPair.Skin, false), EmployeeTraits.Has(r, TraitPair.Skin, true), pet, HrRules.Scared(HrService.Of(r), day)) + CoachRules.FocusFear(SupervisorCoaching.Focus(b.Record)));
                var o = Opinion(r, b.Record);
                o.hours++;
                TroubleRules.AddGrudge(o, TroubleRules.GrudgeHour(o.respect, o.fear, pet, o.grudge));
            }
        }
        foreach (var e in all)
        {
            var w = Of(e != null ? e.Record : null);
            if (w == null || w.hourSeen <= 0f) continue;
            w.hourSeen = 0f;
            var (appreciated, safe, fun) = SupervisorRules.HourFeels(w.opinion);
            var (focusSafe, focusFun) = CoachRules.FocusHour(Focus(w));
            safe += focusSafe; fun += focusFun;
            if (appreciated != 0f) EmployeeFeelings.Add(e, Feeling.Appreciated, appreciated);
            if (safe != 0f) EmployeeFeelings.Add(e, Feeling.Safe, safe);
            if (fun != 0f) EmployeeFeelings.Add(e, Feeling.Fun, fun);
        }
    }

    /// <summary>Midnight: nobody keeps an opinion of a supervisor who is no longer on staff.</summary>
    public static void NewDay()
    {
        var bosses = new HashSet<string>();
        foreach (var e in EmployeeRegistry.Instance.All) if (e != null && e.Record != null && e.Record.role == EmployeeRole.Supervisor) bosses.Add(e.Record.employeeGuid);
        foreach (var e in EmployeeRegistry.Instance.All) e?.Record?.bossOpinions?.RemoveAll(o => !bosses.Contains(o.boss));
    }

    // ── what it does ──────────────────────────────────────────────────────────────────────────────────────

    private static Watch Of(EmployeeRecord r) => r != null && s_watch.Count > 0 && Active && s_watch.TryGetValue(r.employeeGuid, out var w) && w.boss != null ? w : null;
    private static float Gone(Watch w) => GameWeek.NowMinute - w.seen;
    private static LeadFocus Focus(Watch w) => SupervisorCoaching.Focus(w.boss.Record);

    public static float PaceFactor(EmployeeRecord r)
    {
        var w = Of(r);
        return w == null ? 1f : w.inSight ? SupervisorRules.NearPace(w.opinion, w.example) * CoachRules.FocusPace(Focus(w)) : SupervisorRules.AfterPace(w.opinion, w.example, Gone(w));
    }

    public static float SlackFactor(EmployeeRecord r) { var w = Of(r); return w == null ? 1f : SupervisorRules.SlackFactor(w.opinion, w.inSight, Gone(w)); }
    public static float MistakeFactor(EmployeeRecord r) { var w = Of(r); return w == null ? 1f : SupervisorRules.MistakeFactor(w.opinion, w.mentor, w.inSight); }
    public static float RiskFactor(EmployeeRecord r) { var w = Of(r); return w == null ? 1f : SupervisorRules.RiskFactor(w.opinion, w.inSight) * (w.inSight ? CoachRules.FocusRisk(Focus(w)) : 1f); }

    /// <summary>"scared of Dana" / "for Dana" on the work pace line. Null when it makes no real difference.</summary>
    public static string PaceWord(EmployeeRecord r)
    {
        var w = Of(r);
        if (w == null || Mathf.Abs(PaceFactor(r) - 1f) < 0.01f) return null;
        string n = First(w.boss.Record);
        if (w.inSight && w.opinion.fear >= SupervisorRules.Feared) return $"scared of {n}";
        return w.opinion.respect >= 50f ? $"respects {n}" : w.opinion.respect < SupervisorRules.Disliked ? $"can't stand {n}" : $"{n} is watching";
    }
}
