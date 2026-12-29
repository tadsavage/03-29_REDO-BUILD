using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Services;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Cleaning it up (2026-12-24): somebody from sanitation walks over with a mop and a plunger, or a plumber drives in. First the toilet, then the floor
/// square by square. The orders are saved on the <see cref="Mess"/>; whoever was at it starts again after a load.
/// </summary>
public class CleanupService : MonoBehaviour
{
    public const string PlumberVan = "Bathrooms/PlumberVan";
    private const int NoRoadMinutes = 90, TripMinutes = 180, NobodyMinutes = 60;

    private sealed class Job { public Mess m; public EmployeeIdentity e; public CrewStage.Part part; public Coroutine run; public Tools tools; }
    private sealed class Tools { public GameObject root; public Transform mop, plunger, bucket; }

    private static CleanupService s_instance;
    private static readonly List<Job> s_jobs = new();
    private static readonly Dictionary<int, long> s_asked = new();
    private EmployeeCar _van;
    private GameObject _crew;
    private long _vanSince;
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_jobs.Clear(); s_asked.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("CleanupService");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<CleanupService>();
    }

    public static void Clear()
    {
        foreach (var j in s_jobs.ToArray()) End(j);
        s_asked.Clear();
        if (s_instance != null) s_instance.VanGone(true);
    }

    public static bool IsCleaning(EmployeeIdentity e) { foreach (var j in s_jobs) if (j.e == e) return true; return false; }

    /// <summary>A mess is waiting for sanitation and nobody is at it: porters park their jack.</summary>
    public static bool Needs(EmployeeIdentity e)
    {
        foreach (var m in MessService.All) if (m.Order == MessOrder.Sanitation && !s_jobs.Exists(j => j.m == m)) return true;
        return false;
    }
    public static bool Busy => s_jobs.Count > 0 || Needs(null);

    // ── ordering ──────────────────────────────────────────────────────────────────────────────────────────

    private static IEnumerable<EmployeeIdentity> Staff() => EmployeeRegistry.Instance == null ? Enumerable.Empty<EmployeeIdentity>()
        : EmployeeRegistry.Instance.All.Where(e => e != null && e.Record != null && e.Record.role == EmployeeRole.Sanitation && !e.SystemManaged);

    /// <summary>Why sanitation cannot be sent, null when they can.</summary>
    public static string WhyNoSanitation()
    {
        var all = Staff().ToList();
        if (all.Count == 0) return "Nobody works in sanitation. Hire somebody: Staff > Hiring.";
        if (!all.Any(HrService.OnTheClock)) return "Nobody from sanitation is on shift right now.";
        return null;
    }

    public static bool SendSanitation(Mess m)
    {
        if (m == null || m.Order != MessOrder.None || WhyNoSanitation() != null || FireService.StillBurning(m)) return false;
        m.Order = MessOrder.Sanitation; s_asked[m.id] = GameWeek.NowMinute;
        return true;
    }

    /// <summary>Somebody from another job who does it on their own (skills Janitor's Best Friend and Plumber's Buddy).</summary>
    public static bool Volunteer(Mess m, EmployeeIdentity e)
    {
        if (s_instance == null || m == null || FireService.StillBurning(m) || m.Order != MessOrder.None || s_jobs.Exists(j => j.m == m) || !s_instance.TryBegin(m, e)) return false;
        m.Order = MessOrder.Sanitation; s_asked[m.id] = GameWeek.NowMinute;
        SystemsLogWindow.Log($"{e.Record.employeeName} saw the mess and grabbed a mop.");
        return true;
    }

    public static string WhyNoPlumber() => ServiceLocator.TryGet(out MoneyService money) && money != null && money.CanAfford(BathroomRules.PlumberPrice) ? null : "You can't afford the plumber.";

    public static bool CallPlumber(Mess m)
    {
        if (m == null || m.IsSoot || m.Order != MessOrder.None || WhyNoPlumber() != null || !ServiceLocator.TryGet(out MoneyService money)) return false;
        money.Deduct(BathroomRules.PlumberPrice, FinanceCategory.Sanitation);
        m.Order = MessOrder.Plumber; m.due = GameWeek.NowMinute + Random.Range(BathroomRules.PlumberMin, BathroomRules.PlumberMax);
        SystemsLogWindow.Log($"A plumber is coming, ${BathroomRules.PlumberPrice:N0}.");
        return true;
    }

    /// <summary>Who does it, for the card.</summary>
    public static string Status(Mess m)
    {
        if (m.Order == MessOrder.Plumber)
        {
            long left = m.due - GameWeek.NowMinute;
            return s_instance != null && s_instance._crew != null ? "The plumber is working on it." : left > 0 ? $"The plumber gets here around {GameWeek.Clock((int)(m.due % 1440))}." : "The plumber is on the way in.";
        }
        var j = s_jobs.Find(x => x.m == m);
        return j == null ? "Sanitation comes as soon as somebody is free." : j.part.There ? $"{j.e.Record.employeeName} is cleaning it up." : $"{j.e.Record.employeeName} is on the way.";
    }

    // ── running ───────────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        for (int i = s_jobs.Count - 1; i >= 0; i--)
        {
            if (i >= s_jobs.Count || !s_jobs[i].part.Over) continue;
            var j = s_jobs[i];
            End(j);   // shift over, hurt, on a break: somebody else, or the same one later
            if (MessService.Get(j.m.id) != null) s_asked[j.m.id] = GameWeek.NowMinute;
        }
        _tick -= Time.deltaTime;
        if (_tick > 0f) return;
        _tick = 0.5f;
        if (GameWeek.Service() == null || ShiftDutyService.Loading || !MessService.Active) return;
        long now = GameWeek.NowMinute;
        foreach (var m in MessService.All.ToArray())
        {
            if (m.Order != MessOrder.Sanitation || s_jobs.Exists(j => j.m == m)) continue;
            if (!s_asked.TryGetValue(m.id, out long at)) s_asked[m.id] = at = now;
            var e = Staff().Where(x => HrService.OnTheClock(x) && CrewStage.Available(x)).OrderBy(x => (x.transform.position - MessService.Center(m.Source, m.level)).sqrMagnitude).FirstOrDefault();
            if (e != null && TryBegin(m, e)) continue;
            if (now - at > NobodyMinutes) { m.Order = MessOrder.None; SystemsLogWindow.Log("Nobody from sanitation could get to the mess."); }
        }
        Plumber(now);
    }

    private bool TryBegin(Mess m, EmployeeIdentity e)
    {
        var to = Stand(m, e.transform.position);
        var spot = CrewStage.Reachable(e, to, 1.6f);
        if (spot == null) return false;
        var j = new Job { m = m, e = e };
        j.part = new CrewStage.Part { e = e, spot = spot.Value, look = () => MessService.Center(m.Source, m.level), what = "Cleaning up", minutes = 240, patience = 45 };
        if (!CrewStage.Join(j.part)) return false;
        j.tools = MakeTools();
        s_jobs.Add(j);
        ToolHands.For(e).Carry(j.tools.mop);
        j.run = StartCoroutine(Clean(j));
        return true;
    }

    private static void End(Job j)
    {
        if (!s_jobs.Remove(j)) return;
        if (j.run != null && s_instance != null) s_instance.StopCoroutine(j.run);
        if (j.tools?.root != null) Destroy(j.tools.root);
        if (j.e == null) return;
        ToolHands.For(j.e).Done();
        CrewStage.Leave(j.part);
    }

    private IEnumerator Clean(Job j)
    {
        while (!j.part.There) yield return null;
        IEnumerator Go(Vector3 to, Vector3 look)
        {
            j.part.look = () => look;
            CrewStage.MoveTo(j.part, CrewStage.Reachable(j.e, to, 1f) ?? j.e.transform.position);
            while (!j.part.There) yield return null;
        }
        BathroomService.Say(j.e, j.m.IsSoot ? FireLines.CleanerStart : SanitationLines.CleanerStart);
        yield return Work(j.m, j.e.transform, j.tools, Go, j.m.IsSoot ? FireLines.CleanerDone : SanitationLines.CleanerDone);
        if (MessService.Get(j.m.id) == null) GrowthService.Award(j.e, GrowthRules.MessCleaned);
        End(j);
    }

    /// <summary>The work itself, the same for our own people and the plumber.</summary>
    private static IEnumerator Work(Mess m, Transform who, Tools tools, Func<Vector3, Vector3, IEnumerator> go, string[] done)
    {
        bool Gone() => MessService.Get(m.id) == null || who == null;
        var hands = ToolHands.For(who);
        tools.bucket.SetPositionAndRotation(who.position + who.right * 0.65f, who.rotation);
        tools.bucket.gameObject.SetActive(true);
        if (m.leaking)
        {
            var b = Bathroom.Of(m.room); var stall = b != null ? b.StallAt(m.Source) : null;
            if (stall != null)
            {
                yield return go(stall.StandPoint, stall.Bowl);
                if (Gone()) yield break;
                tools.mop.gameObject.SetActive(false); tools.plunger.gameObject.SetActive(true);
                hands.Plunge(tools.plunger);
                for (int i = 0; i < 4 && !Gone(); i++) { MessService.Sound("Plunge", stall.Bowl); yield return new WaitForSeconds(1.8f); }
                if (Gone()) yield break;
                tools.plunger.gameObject.SetActive(false); tools.mop.gameObject.SetActive(true);
                WorldSpeechBubbles.Show(who, SanitationLines.Pick(SanitationLines.Unblocked), 4f);
            }
            MessService.Unblock(m);
        }
        while (!Gone() && m.cells.Count > 0)
        {
            // from the outside in, always the nearest edge
            var cell = m.cells.OrderBy(c => (MessService.Center(c, m.level) - who.position).sqrMagnitude).First();
            var at = MessService.Center(cell, m.level); var off = who.position - at; off.y = 0f;
            hands.Carry(tools.mop);
            if (off.magnitude > 1.1f) yield return go(at + off.normalized * 0.8f, at);
            if (Gone()) break;
            hands.Mop(tools.mop);
            tools.bucket.position = who.position + who.right * 0.65f;
            MessService.Sound("Mop", at);
            yield return new WaitForSeconds(3f);
            if (Gone()) break;
            MessService.Mop(m, cell);
        }
        if (who == null) yield break;
        hands.Done();
        WorldSpeechBubbles.Show(who, SanitationLines.Pick(done), 4f);
        yield return new WaitForSeconds(1.5f);
    }

    private static Vector3 Stand(Mess m, Vector3 from)
    {
        if (m.leaking) { var b = Bathroom.Of(m.room); var s = b != null ? b.StallAt(m.Source) : null; if (s != null) return s.StandPoint; }
        return m.cells.Count > 0 ? MessService.Center(m.cells.OrderBy(c => (MessService.Center(c, m.level) - from).sqrMagnitude).First()) : MessService.Center(m.Source, m.level);
    }

    // ── the plumber ───────────────────────────────────────────────────────────────────────────────────────

    private static Mess Due(long now) => MessService.All.FirstOrDefault(m => m.Order == MessOrder.Plumber && m.due <= now);

    private void Plumber(long now)
    {
        if (_van != null)
        {
            if (now - _vanSince > TripMinutes && Due(now) != null)
            {
                Debug.LogWarning("[CleanupService] The plumber's visit did not finish - cleaned up without it.");
                VanGone(true); Quietly(now);
            }
            return;
        }
        if (_crew != null) VanGone(false);   // the van was taken away under him
        var m = Due(now);
        if (m == null) return;
        var prefab = Resources.Load<GameObject>(PlumberVan);
        if (prefab == null || !EmployeeCarService.HasYard || now - m.due > NoRoadMinutes) { Quietly(now); return; }
        _van = EmployeeCarService.TryDispatchAmbulance(prefab, MessService.Center(m.Source, m.level), OnScene, "Plumber's Van");
        _vanSince = now;
    }

    private void VanGone(bool destroy)
    {
        if (_crew != null) Destroy(_crew);
        _crew = null;
        if (destroy && _van != null) Destroy(_van.gameObject);
        if (destroy) _van = null;
    }

    private static void Quietly(long now)
    {
        while (Due(now) is { } m)
        {
            if (m.leaking) MessService.Unblock(m);
            foreach (var c in m.cells.ToArray()) MessService.Mop(m, c);
            SystemsLogWindow.Log("The plumber was here. The mess is gone.");
        }
    }

    /// <summary>Run by the van, standing at the building.</summary>
    private IEnumerator OnScene(EmployeeCar car)
    {
        yield return new WaitForSeconds(0.7f);
        var van = car.GetComponent<VendingVan>();
        _crew = new GameObject("PlumberCrew");
        var man = Extra(van.vendor, van.BackDoors, car.transform.rotation * Quaternion.Euler(0f, 180f, 0f), _crew.transform).transform;
        var anim = man.GetComponentInChildren<Animator>();
        var tools = MakeTools(); tools.root.transform.SetParent(_crew.transform, true);
        ToolHands.For(man).Carry(tools.mop);
        Vector3 home = van.BackDoors;
        IEnumerator Go(Vector3 to, Vector3 look)
        {
            var way = AmbulanceService.Way(man.position, to);
            if (way != null)
                foreach (var p in way)
                    while (man != null && (man.position - p).sqrMagnitude > 0.0025f) { AmbulanceService.Walk(man, anim, p, look); yield return null; }
            for (float t = 0f; t < 0.5f && man != null; t += Time.deltaTime) { AmbulanceService.Walk(man, anim, man.position, look); yield return null; }
        }
        var tried = new HashSet<int>();
        while (man != null && Due(GameWeek.NowMinute) is { } m && tried.Add(m.id))
        {
            var to = Stand(m, man.position);
            if (AmbulanceService.Way(man.position, to) == null)
            {
                Debug.LogWarning("[CleanupService] No way on foot to the mess - cleaned up without it.");
                Quietly(GameWeek.NowMinute); break;
            }
            yield return Go(to, MessService.Center(m.Source, m.level));
            if (man == null) yield break;
            WorldSpeechBubbles.Show(man, SanitationLines.Pick(SanitationLines.PlumberStart), 4f);
            yield return Work(m, man, tools, Go, SanitationLines.PlumberDone);
        }
        if (man == null) yield break;
        ToolHands.For(man).Carry(tools.mop); tools.bucket.gameObject.SetActive(false);
        yield return Go(home, home);
        VanGone(false);
        yield return new WaitForSeconds(0.8f);
    }

    // ── props ─────────────────────────────────────────────────────────────────────────────────────────────

    private static Tools MakeTools()
    {
        var root = new GameObject("CleaningTools");
        Transform Make(string name)
        {
            var prefab = Resources.Load<GameObject>("Bathrooms/" + name);
            var t = (prefab != null ? Instantiate(prefab) : new GameObject(name)).transform;
            t.SetParent(root.transform, false);
            return t;
        }
        var tools = new Tools { root = root, mop = Make("Mop"), plunger = Make("Plunger"), bucket = Make("Bucket") };
        tools.plunger.gameObject.SetActive(false); tools.bucket.gameObject.SetActive(false);
        return tools;
    }

    /// <summary>Somebody from outside, out of the people pack: only the body and its Animator.</summary>
    public static GameObject Extra(GameObject prefab, Vector3 at, Quaternion rot, Transform parent)
    {
        var asleep = new GameObject("Extra"); asleep.SetActive(false);   // switched off before it wakes up, or its own agent looks for the floor
        var man = Instantiate(prefab, at, rot, asleep.transform);
        foreach (var c in man.GetComponentsInChildren<Behaviour>(true)) if (!(c is Animator)) c.enabled = false;   // the pack's own wander script and agent
        foreach (var c in man.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        man.transform.SetParent(parent, true);
        Destroy(asleep);
        FloorView.Watch(man);
        var anim = man.GetComponentInChildren<Animator>();
        if (anim != null) { anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; DuckUnder.Attach(anim); }
        return man;
    }
}
