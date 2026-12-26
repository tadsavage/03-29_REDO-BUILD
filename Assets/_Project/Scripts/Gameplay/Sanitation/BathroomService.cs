using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Who has to go, and where (2026-12-24): the floor crew goes about twice a shift between two jobs, waits in line when every toilet is taken, washes
/// up and goes back to work. No bathroom that works = the bushes. Numbers: <see cref="BathroomRules"/>. Not saved: after a load everybody is at work.
/// </summary>
public class BathroomService : MonoBehaviour
{
    private sealed class Visit
    {
        public EmployeeIdentity e;
        public CrewStage.Part part;
        public Bathroom bath;
        public BathroomStall stall;
        public BathroomSink sink;
        public BathroomStand stand;
        public Coroutine run;
        public bool ended;
    }

    private static BathroomService s_instance;
    private static readonly Dictionary<EmployeeIdentity, long> s_next = new();
    private static readonly List<Visit> s_visits = new();
    private float _tick;
    private long _last;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_next.Clear(); s_visits.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("BathroomService");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<BathroomService>();
    }

    /// <summary>A load: everybody starts over.</summary>
    public static void Clear()
    {
        foreach (var v in new List<Visit>(s_visits)) End(v);
        s_next.Clear();
    }

    /// <summary>The room is being sold or rebuilt: out, all of you.</summary>
    public static void Closed(Bathroom b) { foreach (var v in new List<Visit>(s_visits)) if (v.bath == b) End(v); }

    /// <summary>For tests in Play: this person has to go now.</summary>
    public static void GoNow(EmployeeIdentity e) { if (e != null) s_next[e] = 0; }
    public static int Visits => s_visits.Count;

    private static void End(Visit v)
    {
        if (v.ended) return;
        v.ended = true;
        s_visits.Remove(v);
        if (v.run != null && s_instance != null) s_instance.StopCoroutine(v.run);
        LeaveStall(v); LeaveSink(v); LeaveStand(v);
        if (v.e != null) CrewStage.Leave(v.part);
    }

    private static void LeaveStall(Visit v)
    {
        if (v.stall != null) { v.stall.Shut = false; if (v.stall.User == v.e) v.stall.User = null; StandUp(v, v.stall.seat); }
        v.stall = null;
    }
    private static void LeaveSink(Visit v)
    {
        if (v.sink != null) { v.sink.Run(false); if (v.sink.User == v.e) v.sink.User = null; if (v.e != null) ToolHands.For(v.e).Done(); }
        v.sink = null;
    }
    private static void LeaveStand(Visit v)
    {
        if (v.stand != null) { v.stand.ShineShoes(false); if (v.stand.User == v.e) v.stand.User = null; StandUp(v, v.stand.chair); }
        v.stand = null;
    }
    // Only out of our own seat: a break that began meanwhile has its own chair.
    private static void StandUp(Visit v, Seat seat) { if (v.e != null && seat != null && seat.Occupant == v.e) BreakActivity.For(v.e).Abort(); }

    private void Update()
    {
        for (int i = s_visits.Count - 1; i >= 0; i--) if (i < s_visits.Count && s_visits[i].part.Over) End(s_visits[i]);
        _tick -= Time.deltaTime;
        if (_tick > 0f) return;
        _tick = 0.5f;
        if (!MessService.Active || GameWeek.Service() == null || ShiftDutyService.Loading || EmployeeRegistry.Instance == null) return;
        long now = GameWeek.NowMinute;
        bool hired = CrewHired(out bool onSite);
        // A jump of the clock (a load, a skipped night) is not time on site.
        long passed = now - _last;
        _last = now;
        MessService.Warning(Bathroom.All.Count == 0, hired, onSite, passed is > 0 and <= 10 ? (int)passed : 0);
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || !BreakService.IsFloorRole(e.Record.role)) continue;
            if (!HrService.OnTheClock(e)) { s_next.Remove(e); continue; }
            if (!s_next.TryGetValue(e, out long at)) { s_next[e] = now + (long)(Random.Range(BathroomRules.FirstMin, BathroomRules.FirstMax) * TraitEffects.RestroomGap(e.Record)); continue; }
            if (now < at || !CrewStage.Available(e) || !BreakService.IsBetweenJobs(e)) continue;
            s_next[e] = now + (Send(e) ? (long)(Random.Range(BathroomRules.AgainMin, BathroomRules.AgainMax) * TraitEffects.RestroomGap(e.Record)) : 10);
        }
    }

    /// <summary>Is there any floor crew at all, and is one of them on site now?</summary>
    public static bool CrewHired(out bool onSite)
    {
        bool hired = onSite = false;
        if (EmployeeRegistry.Instance == null) return false;
        foreach (var e in EmployeeRegistry.Instance.All)
        {
            if (e == null || e.Record == null || e.SystemManaged || !BreakService.IsFloorRole(e.Record.role)) continue;
            hired = true;
            if (ShiftDutyService.IsOnProperty(e)) { onSite = true; break; }
        }
        return hired;
    }

    private bool Send(EmployeeIdentity e)
    {
        Bathroom best = null; float least = float.MaxValue;
        foreach (var b in Bathroom.All)
        {
            if (b == null || !b.AnyWorking) continue;
            float d = (b.DoorOutside - e.transform.position).magnitude + (b.FreeStall() == null ? 25f : 0f);
            if (d < least) { least = d; best = b; }
        }
        if (best == null && Bathroom.All.Count == 0 && MessService.DaysLeft > 0) return true;   // still holding it
        Vector3? spot = best != null ? CrewStage.Reachable(e, best.DoorOutside, 1.5f) : Bush(e);
        if (spot == null) return false;
        var v = new Visit { e = e, bath = best };
        v.part = new CrewStage.Part { e = e, spot = spot.Value, what = best != null ? "Going to the bathroom" : "Looking for a bush", minutes = 60, patience = 0 };
        if (!CrewStage.Join(v.part)) return false;
        s_visits.Add(v);
        v.run = StartCoroutine(best != null ? Go(v) : GoOutside(v));
        return true;
    }

    // ── a visit ───────────────────────────────────────────────────────────────────────────────────────────

    private static IEnumerator Arrive(Visit v, Vector3 to, System.Func<Vector3> look)
    {
        v.part.look = look;
        CrewStage.MoveTo(v.part, CrewStage.Reachable(v.e, to, 1f) ?? to);
        while (!v.part.There) yield return null;
    }

    private IEnumerator Go(Visit v)
    {
        var b = v.bath; var e = v.e;
        long since = -1; float nextLine = 0f; int place = -1;
        while (v.stall == null)
        {
            // first come, first served: only the head of the line takes a free toilet
            int ahead = 0;
            foreach (var o in s_visits) { if (o == v) break; if (o.bath == b && o.stall == null && o.sink == null && o.stand == null && o.part.look != null) ahead++; }
            var free = ahead == 0 ? b.FreeStall() : null;
            if (free != null && (v.part.There || since >= 0 || (e.transform.position - b.DoorOutside).magnitude < 6f)) { free.User = e; v.stall = free; break; }
            if (v.part.There)
            {
                if (since < 0) { since = GameWeek.NowMinute; nextLine = Time.time + Random.Range(3f, 9f); }
                v.part.what = "Waiting for the bathroom";
                v.part.look = () => b.DoorOutside - b.Out;
                if (ahead != place)
                {
                    place = ahead;
                    var spot = CrewStage.Reachable(e, b.DoorOutside + b.Out * (0.2f + 0.75f * ahead), 0.8f);
                    if (spot != null) CrewStage.MoveTo(v.part, spot.Value);
                }
                if (Time.time >= nextLine) { nextLine = Time.time + Random.Range(9f, 20f); Say(e, SanitationLines.InLine); }
            }
            if (!b.AnyWorking || (since >= 0 && GameWeek.NowMinute - since > BathroomRules.LinePatience))
            {
                Feel(e, BathroomRules.GaveUp); Say(e, SanitationLines.CannotWait);
                End(v); yield break;
            }
            yield return null;
        }

        var stall = v.stall;
        v.part.what = "In the bathroom";
        yield return Arrive(v, stall.StandPoint, () => 2f * stall.StandPoint - stall.Bowl);   // back to the bowl
        if (b.Tier == BathroomTier.Executive && b.Stand != null) b.Stand.Say(SanitationLines.Pick(SanitationLines.AttendantOffer));
        yield return new WaitForSeconds(0.6f);
        BreakActivity.For(e).SitAcross(stall.seat);
        yield return new WaitForSeconds(1.2f);
        stall.Shut = true;
        yield return new WaitForSeconds(Random.Range(BathroomRules.SitMin, BathroomRules.SitMax));
        bool clogs = Random.value < BathroomRules.ClogChance(b.Tier) * TraitEffects.Clogs(e.Record);
        MessService.Sound("Flush", stall.Bowl);
        stall.Shut = false;
        yield return new WaitForSeconds(0.7f);
        LeaveStall(v);
        Feel(e, BathroomRules.Feel(b.Tier));
        if (clogs) { MessService.Clog(b, stall, e); Say(e, SanitationLines.Clogged); }
        else if (Random.value < 0.35f && b.Tier != BathroomTier.Modern) Say(e, b.Tier == BathroomTier.Dingy ? SanitationLines.Dingy : SanitationLines.Executive);

        if (BathroomRules.Washes(e.Record.safety, Random.value) && !clogs)
        {
            for (float t = 0f; t < 8f && (v.sink = b.FreeSink(e.transform.position)) == null; t += Time.deltaTime) yield return null;
            if (v.sink != null)
            {
                var sink = v.sink; sink.User = e;
                yield return Arrive(v, sink.StandPoint, () => sink.transform.position - sink.transform.forward);
                sink.Run(true); ToolHands.For(e).Wash(sink.tap); MessService.Sound("Water", sink.StandPoint);
                yield return new WaitForSeconds(BathroomRules.WashSeconds);
                LeaveSink(v);
            }
        }
        else if (!clogs) Witness(e, SanitationLines.NoWash);

        var stand = b.Stand;
        if (!clogs && stand != null && stand.User == null && Random.value < BathroomRules.ShineChance)
        {
            v.stand = stand; stand.User = e;
            v.part.what = "Getting a shoe shine";
            yield return Arrive(v, stand.customer.position, () => stand.customer.position + stand.customer.forward);
            BreakActivity.For(e).SitAcross(stand.chair);
            yield return new WaitForSeconds(1.2f);
            stand.ShineShoes(true);
            yield return new WaitForSeconds(9f);
            LeaveStand(v);
            Feel(e, BathroomRules.Shine); Say(e, SanitationLines.Shine);
            yield return new WaitForSeconds(0.8f);
        }
        End(v);
    }

    private static Vector3? Bush(EmployeeIdentity e)
    {
        var way = ShiftDutyService.WayOut(e);
        for (int i = 0; i < 6; i++)
        {
            var o = Random.insideUnitCircle.normalized * Random.Range(4f, 9f);
            if (CrewStage.Reachable(e, way + new Vector3(o.x, 0f, o.y), 2f) is { } at) return at;
        }
        return CrewStage.Reachable(e, way, 3f);
    }

    private IEnumerator GoOutside(Visit v)
    {
        var dir = Random.insideUnitCircle.normalized;
        while (!v.part.There) yield return null;
        var at = v.e.transform.position;
        v.part.look = () => at + new Vector3(dir.x, 0f, dir.y);
        yield return new WaitForSeconds(3f);
        Say(v.e, SanitationLines.Bush);
        yield return new WaitForSeconds(BathroomRules.BushSeconds);
        Feel(v.e, BathroomRules.Bush);
        End(v);
    }

    // ── talk and feelings ─────────────────────────────────────────────────────────────────────────────────

    public static void Feel(EmployeeIdentity e, (float fun, float appreciated) by)
    {
        if (by.fun != 0f) EmployeeFeelings.Add(e, Feeling.Fun, by.fun);
        if (by.appreciated != 0f) EmployeeFeelings.Add(e, Feeling.Appreciated, by.appreciated);
    }

    public static void Say(EmployeeIdentity e, string[] of, string who = null)
    {
        if (e != null) WorldSpeechBubbles.Show(e.transform, SanitationLines.Pick(of).Replace("{who}", who ?? "Somebody"), 4f);
    }

    /// <summary>Whoever stands nearest says something about <paramref name="about"/>.</summary>
    private static void Witness(EmployeeIdentity about, string[] of)
    {
        EmployeeIdentity best = null; float least = 12f;
        foreach (var o in EmployeeRegistry.Instance.All)
        {
            if (o == null || o == about || !HrService.OnTheClock(o)) continue;
            float d = (o.transform.position - about.transform.position).magnitude;
            if (d < least) { least = d; best = o; }
        }
        Say(best, of, FirstName(about.Record.employeeName));
    }

    public static string FirstName(string full) => string.IsNullOrEmpty(full) ? "Somebody" : full.Split(' ')[0];
}
