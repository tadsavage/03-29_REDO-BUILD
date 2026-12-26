using System;
using System.Collections.Generic;
using GameCore.Hud;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

/// <summary>Somebody was found out and it has not blown up yet. Saved, so it waits until they are all at work.</summary>
[Serializable]
public class Drama { public string cheater, lover, jealous; public int how, day; }

/// <summary>
/// Love at work (2026-12-23, step 4 of docs/superpowers/specs/2026-12-23-hr-discipline-romance-design.md). Once a day every pair moves on or falls apart
/// (<see cref="RomanceRules"/>). An affair means meetings behind a trailer or in a quiet corner, slower work and gossip; when it comes out there is yelling,
/// sometimes fists (both to HR, one of them hurt), and hardly ever a shot in the parking lot. What lasts ends in a wedding on the warehouse floor.
/// Adults only, any gender, nothing explicit. Off in HAL blocks. All scenes use <see cref="CrewStage"/>, so only people between two jobs take part.
/// </summary>
public partial class RomanceService : MonoBehaviour
{
    private static RomanceService s_instance;
    private float _tick, _gossip;
    private long _lastHour = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_scene = null; s_trysts.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("RomanceService");
        DontDestroyOnLoad(go);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => Clear();
        s_instance = go.AddComponent<RomanceService>();
        s_instance._gossip = 120f;
    }

    public static void Clear() { s_scene?.End(); s_scene = null; s_trysts.Clear(); CrewStage.Clear(); if (s_instance != null) s_instance._lastHour = -1; }

    private static bool Active => EmployeeFeelings.Active;
    private static HrState State => HrService.State;

    // ── asked by the rest of the game ─────────────────────────────────────────────────────────────────────

    private static Romance With(EmployeeRecord r, RomanceStage from)
    {
        if (r == null || string.IsNullOrEmpty(r.employeeGuid)) return null;
        Romance best = null;
        foreach (var x in State.romances) if (x.stage >= from && RomanceRules.Has(x, r.employeeGuid) && (best == null || x.stage > best.stage)) best = x;
        return best;
    }

    public static bool IsMarried(EmployeeRecord r) => Active && With(r, RomanceStage.Married) != null;

    /// <summary>In an affair they are not really thinking about pallets.</summary>
    public static float PaceFactor(EmployeeRecord r) { var x = With(r, RomanceStage.Affair); return x != null && x.stage == RomanceStage.Affair ? RomanceRules.AffairPace : 1f; }

    /// <summary>More likely to stay home when an ex is on the same shift.</summary>
    public static float ExtraNoShow(EmployeeRecord r, long from)
    {
        foreach (var b in State.breakUps)
        {
            if (GameWeek.Today - b.day >= RomanceRules.IceDays || (b.a != r.employeeGuid && b.b != r.employeeGuid)) continue;
            var ex = Find(b.a == r.employeeGuid ? b.b : b.a);
            if (ex != null && ShiftClock.ShouldBeWorking(ex.Record, from + 60)) return RomanceRules.IceNoShow;
        }
        return 0f;
    }

    /// <summary>For Staff Files: what everybody knows, or thinks they know. Null = nothing.</summary>
    public static string Rumor(EmployeeRecord r)
    {
        var x = With(r, RomanceStage.Affair);
        if (x == null) return null;
        var o = Find(RomanceRules.Other(x, r.employeeGuid));
        if (o == null) return null;
        string n = o.Record.employeeName;
        return x.stage switch
        {
            RomanceStage.Married => $"Married to {n}", RomanceStage.Couple => x.weddingDay >= 0 ? $"Engaged to {n}" : $"Together with {n}",
            _ => x.lastMet > 0 ? $"Rumor: takes a lot of breaks with {n}" : null,
        };
    }

    private static EmployeeIdentity Find(string guid)
    {
        if (EmployeeRegistry.Instance != null && !string.IsNullOrEmpty(guid))
            foreach (var e in EmployeeRegistry.Instance.All) if (e != null && e.Record != null && e.Record.employeeGuid == guid) return e;
        return null;
    }

    /// <summary>Married people come in one car. True = this one is the passenger and <paramref name="driver"/> drives.</summary>
    public static bool RidesWith(EmployeeIdentity e, out EmployeeIdentity driver)
    {
        driver = null;
        var x = e != null ? With(e.Record, RomanceStage.Married) : null;
        if (x == null || !Active || x.b != e.Record.employeeGuid) return false;
        driver = Find(x.a);
        return driver != null && driver.Record.status == EmploymentStatus.Active && !driver.Record.isInjured;
    }

    /// <summary>Fired or quit: whoever was with them takes it badly, and a husband or wife may walk out too.</summary>
    public static void PartnerGone(EmployeeIdentity e, bool fired)
    {
        if (e == null || e.Record == null || !Active) return;
        string g = e.Record.employeeGuid;
        for (int i = State.romances.Count - 1; i >= 0; i--)
        {
            if (i >= State.romances.Count) continue;
            var x = State.romances[i];
            if (!RomanceRules.Has(x, g)) continue;
            State.romances.RemoveAt(i);
            var o = Find(RomanceRules.Other(x, g));
            if (o == null || x.stage < RomanceStage.Affair) continue;
            EmployeeFeelings.Add(o, Feeling.Fun, RomanceRules.BreakUpFun);
            if (!fired) continue;
            EmployeeFeelings.Add(o, Feeling.Appreciated, x.stage == RomanceStage.Married ? -20f : -8f);
            if (x.stage == RomanceStage.Married && Random.value < RomanceRules.SpouseWalks && !HrService.OnlyOneFor(o, GameWeek.NowMinute) && !JobTalkService.HasQuit(o.Record))
            {
                WorldSpeechBubbles.Show(o.transform, "You fire my better half, you lose both halves!", 6f);
                JobTalkService.QuitNow(o, $"walks out because you fired {e.Record.employeeName}");
            }
        }
        State.dramas.RemoveAll(d => d.cheater == g || d.lover == g || d.jealous == g);
    }

    // ── once a day ────────────────────────────────────────────────────────────────────────────────────────

    private static uint Hash(string s) { unchecked { uint h = 2166136261; foreach (char c in s ?? "") h = (h ^ c) * 16777619; h ^= h >> 15; h *= 2246822519; return h ^ (h >> 13); } }

    /// <summary>Somebody at home, outside the company. Fixed per person.</summary>
    public static bool TakenAtHome(string guid) => Hash(guid + "home") % 100 < RomanceRules.TakenChance * 100f;

    private static bool CanLove(EmployeeIdentity e) =>
        e != null && e.Record != null && !e.SystemManaged && e.Record.status == EmploymentStatus.Active && BreakService.IsFloorRole(e.Record.role) && !JobTalkService.HasQuit(e.Record);

    private static int Going(string g) { int n = 0; foreach (var x in State.romances) if (x.stage != RomanceStage.Crush && RomanceRules.Has(x, g)) n++; return n; }

    private static bool ShareShifts(EmployeeRecord a, EmployeeRecord b)
    {
        if (!ShiftClock.IsScheduled(a) || !ShiftClock.IsScheduled(b)) return true;
        for (int d = 0; d < 7; d++)
        {
            int x = ShiftClock.PlanFor(a, GameWeek.Today + d).StartOn(GameWeek.DayOfWeek(GameWeek.Today + d)), y = ShiftClock.PlanFor(b, GameWeek.Today + d).StartOn(GameWeek.DayOfWeek(GameWeek.Today + d));
            if (x >= 0 && y >= 0 && Mathf.Abs(x - y) <= 240) return true;
        }
        return false;
    }

    public static void NewDay(int day)
    {
        if (!Active || EmployeeRegistry.Instance == null) return;
        var s = State;
        s.breakUps.RemoveAll(b => day - b.day >= RomanceRules.IceDays);
        for (int i = s.romances.Count - 1; i >= 0; i--)
        {
            var x = s.romances[i];
            var a = Find(x.a); var b = Find(x.b);
            if (a == null || b == null) { s.romances.RemoveAt(i); continue; }
            bool taken = (x.stage < RomanceStage.Couple && (TakenAtHome(x.a) || TakenAtHome(x.b))) || Going(x.a) > 1 || Going(x.b) > 1;
            switch (RomanceRules.Day(x, day, taken, Random.value, Mathf.Max(TraitEffects.Love(a.Record), TraitEffects.Love(b.Record))))
            {
                case RomanceTurn.Begins: x.stage = RomanceStage.Affair; x.since = day; break;
                case RomanceTurn.Fizzles: s.romances.RemoveAt(i); break;
                case RomanceTurn.FoundOut: s.romances.RemoveAt(i); Blow(x, day, RomanceRules.HowBad(Random.value, day, s.lastShooting)); break;
                case RomanceTurn.BreaksUp:
                    s.romances.RemoveAt(i);
                    Split(a, b, day, x.stage == RomanceStage.Married ? "got divorced" : "broke up", x.stage >= RomanceStage.Couple);
                    break;
                case RomanceTurn.Official:
                    x.stage = RomanceStage.Couple; x.since = day;
                    EmployeeCareer.Note(a.Record, $"Officially together with {b.Record.employeeName}", 1); EmployeeCareer.Note(b.Record, $"Officially together with {a.Record.employeeName}", 1);
                    EmployeeFeelings.Add(a, Feeling.Fun, 12f); EmployeeFeelings.Add(b, Feeling.Fun, 12f);
                    SystemsLogWindow.Log($"It's official: {a.Record.employeeName} and {b.Record.employeeName} are a couple. Nobody is surprised.");
                    break;
                case RomanceTurn.Engaged:
                    x.weddingDay = day + 2;
                    SystemsLogWindow.Log($"{a.Record.employeeName} and {b.Record.employeeName} are getting married. In the warehouse. On {GameWeek.Label(x.weddingDay)}.");
                    break;
            }
        }
        int dating = 0; foreach (var x in s.romances) if (x.stage != RomanceStage.Married) dating++;
        if (dating < RomanceRules.MostRomances && Random.value < RomanceRules.NewCrush) NewCrush(day);
        // Nobody could get them together for three days: they had it out somewhere else.
        for (int i = s.dramas.Count - 1; i >= 0; i--) if (day - s.dramas[i].day > 3) { Aftermath(s.dramas[i]); s.dramas.RemoveAt(i); }
    }

    private static void NewCrush(int day)
    {
        var pairs = new List<(EmployeeIdentity, EmployeeIdentity)>();
        var all = new List<EmployeeIdentity>();
        foreach (var e in EmployeeRegistry.Instance.All) if (CanLove(e) && (With(e.Record, RomanceStage.Married) == null || Hash(e.Record.employeeGuid + "roam") % 100 < 12)) all.Add(e);
        for (int i = 0; i < all.Count; i++)
            for (int k = i + 1; k < all.Count; k++)
            {
                string a = all[i].Record.employeeGuid, b = all[k].Record.employeeGuid;
                if (!FlirtLines.Click(a, b) || RomanceRules.OnIce(State.breakUps, a, b, day) || Going(a) > 1 || Going(b) > 1 || !ShareShifts(all[i].Record, all[k].Record)) continue;
                if (State.romances.Exists(x => RomanceRules.Same(x.a, x.b, a, b))) continue;
                pairs.Add((all[i], all[k]));
            }
        if (pairs.Count == 0) return;
        var p = pairs[Random.Range(0, pairs.Count)];
        State.romances.Add(new Romance { a = p.Item1.Record.employeeGuid, b = p.Item2.Record.employeeGuid, stage = RomanceStage.Crush, since = day });
    }

    private static void Split(EmployeeIdentity a, EmployeeIdentity b, int day, string how, bool known)
    {
        State.breakUps.Add(new BreakUp { a = a.Record.employeeGuid, b = b.Record.employeeGuid, day = day });
        foreach (var e in new[] { a, b }) EmployeeFeelings.Add(e, Feeling.Fun, RomanceRules.BreakUpFun);
        if (!known) return;
        EmployeeCareer.Note(a.Record, $"{char.ToUpper(how[0])}{how.Substring(1)} with {b.Record.employeeName}", 2); EmployeeCareer.Note(b.Record, $"{char.ToUpper(how[0])}{how.Substring(1)} with {a.Record.employeeName}", 2);
        SystemsLogWindow.Log($"{a.Record.employeeName} and {b.Record.employeeName} {how}. They would rather not work together this week.");
    }

    /// <summary>It came out. Who is angry: the other half if they work here, else whoever has had an eye on one of them, else the two lovers fight each other.</summary>
    private static void Blow(Romance x, int day, Showdown how)
    {
        string cheater = Going(x.b) > Going(x.a) || (TakenAtHome(x.b) && !TakenAtHome(x.a)) ? x.b : x.a, lover = RomanceRules.Other(x, cheater), jealous = null;
        for (var st = RomanceStage.Married; st >= RomanceStage.Crush && jealous == null; st--)
            foreach (var o in State.romances)
            {
                if (o == x || o.stage != st) continue;
                if (RomanceRules.Has(o, cheater) && RomanceRules.Other(o, cheater) != lover) { jealous = RomanceRules.Other(o, cheater); break; }
                if (RomanceRules.Has(o, lover) && RomanceRules.Other(o, lover) != cheater) { jealous = RomanceRules.Other(o, lover); (cheater, lover) = (lover, cheater); break; }
            }
        if (how == Showdown.Yelling && TraitEffects.SwingsFirst(Find(cheater), Find(jealous ?? lover))) how = Showdown.FistFight;
        if (jealous == null && how == Showdown.Shooting) how = Showdown.FistFight;
        State.dramas.Add(new Drama { cheater = cheater, lover = lover, jealous = jealous, how = (int)how, day = day });
    }

    /// <summary>What it leaves behind, scene or no scene: two split pairs and three people in a bad mood.</summary>
    private static void Aftermath(Drama d)
    {
        var a = Find(d.cheater); var b = Find(d.lover); var c = Find(d.jealous);
        if (a != null && b != null) Split(a, b, GameWeek.Today, "were found out", false);
        if (a == null || c == null) return;
        int i = State.romances.FindIndex(x => RomanceRules.Same(x.a, x.b, d.cheater, d.jealous));
        if (i < 0) { EmployeeFeelings.Add(c, Feeling.Fun, RomanceRules.BreakUpFun * 0.5f); return; }
        bool known = State.romances[i].stage >= RomanceStage.Couple, wed = State.romances[i].stage == RomanceStage.Married;
        State.romances.RemoveAt(i);
        Split(a, c, GameWeek.Today, wed ? "got divorced" : "broke up", known);
    }

    // ── loop ──────────────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        if (s_scene != null) s_scene.Frame();
        _tick -= Time.deltaTime;
        if (_tick > 0f || Time.timeScale <= 0f) return;
        _tick = 0.5f;
        if (EmployeeRegistry.Instance == null || GameWeek.Service() == null || ShiftDutyService.Loading) return;
        if (!Active) { if (s_scene != null || s_trysts.Count > 0) Clear(); return; }
        long now = GameWeek.NowMinute;
        TickTrysts(now);
        if (s_scene != null) { if (!s_scene.Tick(now)) { s_scene.End(); s_scene = null; } }
        long hour = now / 60;
        if (_lastHour >= 0 && hour == _lastHour + 1) Hour(now);
        _lastHour = hour;
        Gossip();
    }

    private static void Hour(long now)
    {
        if (s_scene == null)
        {
            foreach (var d in State.dramas) if (TryShowdown(d, now)) return;
            foreach (var x in State.romances) if (x.weddingDay >= 0 && x.stage == RomanceStage.Couple && GameWeek.Today >= x.weddingDay && TryWedding(x, now)) return;
        }
        if (s_trysts.Count > 0) return;
        foreach (var x in State.romances)
            if (x.stage == RomanceStage.Affair && Random.value < 0.3f && TryTryst(x, now)) return;
    }

    private void Gossip()
    {
        _gossip -= 0.5f / Mathf.Max(1f, Time.timeScale);   // about real seconds
        if (_gossip > 0f) return;
        _gossip = Random.Range(150f, 320f);
        var affairs = State.romances.FindAll(x => x.stage == RomanceStage.Affair && x.lastMet > 0);
        if (affairs.Count == 0) return;
        var r = affairs[Random.Range(0, affairs.Count)];
        var a = Find(r.a); var b = Find(r.b);
        if (a == null || b == null) return;
        EmployeeIdentity who = null; int n = 0;
        foreach (var e in EmployeeRegistry.Instance.All) if (e != a && e != b && CrewStage.Available(e) && Random.Range(0, ++n) == 0) who = e;
        if (who != null) WorldSpeechBubbles.Show(who.transform, RomanceLines.Fill(RomanceLines.Gossip[Random.Range(0, RomanceLines.Gossip.Length)], a.Record.employeeName, b.Record.employeeName), 6f);
    }

    // ── behind the trailer ────────────────────────────────────────────────────────────────────────────────

    private sealed class Tryst { public CrewStage.Part a, b; public Romance r; public long began; }
    private static readonly List<Tryst> s_trysts = new();
    private const int TrystMinutes = 12;

    private static Sprite Hearts => EmoteLibrary.Get("emote_hearts") ?? EmoteLibrary.Get("emote_heart");

    public static bool TryTryst(Romance x, long now)
    {
        var a = Find(x.a); var b = Find(x.b);
        if (!CrewStage.Available(a) || !CrewStage.Available(b)) return false;
        var at = QuietSpot(a, b);
        if (at == null) return false;
        Vector3 side = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 0.42f;
        CrewStage.Part Make(EmployeeIdentity e, EmployeeIdentity o, Vector3 spot) => new()
        {
            e = e, spot = spot, look = () => o != null ? o.transform.position : spot, clips = new[] { "Laughing", "Talking", "Happy Idle" }, lines = RomanceLines.Tryst, lineGap = 14f,
            minutes = 60, patience = 25, what = "Can't be found right now", emote = Hearts,
        };
        var pa = Make(a, b, at.Value + side); var pb = Make(b, a, at.Value - side);
        if (!CrewStage.Join(pa)) return false;
        if (!CrewStage.Join(pb)) { CrewStage.Leave(pa); return false; }
        s_trysts.Add(new Tryst { a = pa, b = pb, r = x });
        HrService.Notice(a, Infraction.Slacking, "Disappeared with a coworker. Came back smiling.", now + 40);
        return true;
    }

    private static void TickTrysts(long now)
    {
        for (int i = s_trysts.Count - 1; i >= 0; i--)
        {
            var t = s_trysts[i];
            if (t.began == 0 && t.a.There && t.b.There) { t.began = now; t.r.lastMet = GameWeek.Today; }
            if (!t.a.Over && !t.b.Over && (t.began == 0 || now - t.began < TrystMinutes)) continue;
            CrewStage.Leave(t.a); CrewStage.Leave(t.b);
            if (t.began > 0 && t.a.e != null && t.b.e != null) { EmployeeFeelings.Add(t.a.e, Feeling.Fun, 3f); EmployeeFeelings.Add(t.b.e, Feeling.Fun, 3f); }
            s_trysts.RemoveAt(i);
        }
    }

    /// <summary>Behind a trailer at a door if they can get there, else the reachable corner farthest from everybody else.</summary>
    private static Vector3? QuietSpot(EmployeeIdentity a, EmployeeIdentity b)
    {
        foreach (var t in FindObjectsByType<TruckController>(FindObjectsSortMode.None))
        {
            if (t == null || t.DockedAt == null) continue;
            var box = new Bounds(t.transform.position, Vector3.zero); bool any = false;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) { if (any) box.Encapsulate(r.bounds); else { box = r.bounds; any = true; } }
            foreach (float s in new[] { 1f, -1f })
            {
                Vector3 p = new Vector3(box.center.x + s * (box.extents.x + 1.1f), t.transform.position.y, box.center.z);
                var hit = CrewStage.Reachable(a, p, 1f);
                if (hit != null && CrewStage.Reachable(b, hit.Value, 1f) != null && (hit.Value - a.transform.position).magnitude < 60f) return hit;
            }
        }
        Vector3? best = null; float bestScore = 4f;
        for (int i = 0; i < 40; i++)
        {
            var o = Random.insideUnitCircle * 32f;
            var hit = CrewStage.Reachable(a, a.transform.position + new Vector3(o.x, 0f, o.y), 1.5f);
            if (hit == null) continue;
            float near = 40f;
            foreach (var e in EmployeeRegistry.Instance.All)
                if (e != null && e != a && e != b && !ShiftDutyService.IsHome(e)) near = Mathf.Min(near, (e.transform.position - hit.Value).magnitude);
            var agent = a.GetComponent<NavMeshAgent>();
            if (NavMesh.FindClosestEdge(hit.Value, out var edge, new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas })) near -= edge.distance;   // a corner beats the middle of the floor
            if (near > bestScore) { bestScore = near; best = hit; }
        }
        return best != null && CrewStage.Reachable(b, best.Value, 1f) != null ? best : null;
    }
}
