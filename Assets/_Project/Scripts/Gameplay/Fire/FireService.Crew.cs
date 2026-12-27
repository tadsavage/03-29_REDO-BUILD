using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

/// <summary>
/// What people do when it burns (2026-12-26): up to three who are in a decent mood and not careless take the nearest extinguisher and fight it, the worst
/// stand and film, everybody else walks out. Whoever has a job in hand finishes it first, so no pallet is left in the air. Not saved: after a load it starts over.
/// </summary>
public partial class FireService
{
    private sealed class Hand
    {
        public EmployeeIdentity e;
        public CrewStage.Part part;
        public bool fights, films;
        public int squares;
        public PlacedObject from;            // the extinguisher on the wall
        public GameObject tool;
        public ParticleSystem foam;
        public Coroutine run;
    }

    private static readonly List<Hand> s_hands = new();
    private static readonly List<(EmployeeIdentity e, int squares)> s_heroes = new();
    private static Vector3? s_assembly;
    private static int s_outside;
    private static readonly Dictionary<EmployeeIdentity, Vector3> s_was = new();      // where people were before they went out
    private const int ExtinguisherId = 31;

    private static bool Spent(PlacedObject p)
    {
        int hour = (int)(GameWeek.NowMinute % 1440 / 60);
        return s_state.spent.Exists(x => x.x == p.gridX && x.y == p.gridY && x.level == p.level && FireRules.IsSpent(x, GameWeek.Today, hour));
    }

    private static Vector3 Hangs(PlacedObject p) { var r = p.GetComponentInChildren<Renderer>(); return r != null ? r.bounds.center : p.transform.position; }

    private static void Crew(long now)
    {
        s_hands.RemoveAll(h => { if (!h.part.Over && h.e != null) return false; PutDown(h); return true; });
        if (!s_state.seen || EmployeeRegistry.Instance == null) return;
        foreach (var e in new List<EmployeeIdentity>(EmployeeRegistry.Instance.All))
        {
            if (e == null || e.Record == null || e.SystemManaged || !Leaves(e) || s_hands.Exists(h => h.e == e) || CrewStage.IsHeld(e) || CleanupService.IsCleaning(e)) continue;
            if (BreakService.IsOnRealBreak(e)) { BreakService.EndBreakFor(e); continue; }          // the next round takes them
            if (!CrewStage.Available(e)) continue;
            var r = e.Record;
            if (!BreakService.IsFloorRole(r.role)) { BeginLeave(e); continue; }                       // office, supervisors, cleaners: straight out
            if (!s_state.OnRoof && FireRules.Fights(r.morale, r.safety) && s_hands.Count(h => h.fights) < FireRules.Fighters && BeginFight(e)) continue;
            bool film = !s_state.OnRoof && FireRules.Films(r.morale, r.safety) && s_hands.Count(h => h.films) < 3 && BeginFilm(e);
            if (!film) BeginLeave(e);
        }
    }

    /// <summary>Guards stay at the gate, and nobody walks away from a talk or a repair half done.</summary>
    private static bool Leaves(EmployeeIdentity e) => e.Record.role is not (EmployeeRole.Security or EmployeeRole.TruckDriver or EmployeeRole.Boss) &&
        !SupervisorTalks.IsBoss(e) && !MaintenanceService.IsWorking(e) && !CoolingTechs.IsUp(e);

    // ── fighting ──────────────────────────────────────────────────────────────────────────────────────────

    private static bool BeginFight(EmployeeIdentity e)
    {
        var fire = Middle();
        PlacedObject best = null; float near = float.MaxValue; Vector3 stand = default;
        foreach (var p in PlacedObjectRegistry.All)
        {
            if (p == null || p.data == null || p.data.id != ExtinguisherId || p.level != s_state.level || !p.gameObject.activeInHierarchy) continue;
            var at = Hangs(p);
            float d = SameFloor.Distance(at, e.transform.position);
            if (d >= near || SameFloor.Distance(at, fire) > FireRules.ExtinguisherReach || Spent(p) || s_hands.Exists(h => h.from == p)) continue;
            if (FireRules.Burning(s_state, new Vector2Int(p.gridX, p.gridY))) continue;
            at.y = MessService.Center(new Vector2Int(p.gridX, p.gridY), p.level).y;
            if (CrewStage.Reachable(e, at, 1.8f) is not { } spot) continue;
            best = p; near = d; stand = spot;
        }
        if (best == null) return false;
        var h = new Hand { e = e, fights = true, from = best };
        h.part = new CrewStage.Part { e = e, spot = stand, look = () => best != null ? Hangs(best) : fire, what = "Fighting the fire", minutes = 120, patience = 20 };
        if (!CrewStage.Join(h.part)) return false;
        s_hands.Add(h);
        h.run = s_instance.StartCoroutine(Fight(h));
        return true;
    }

    private static IEnumerator Fight(Hand h)
    {
        while (!h.part.There) { if (h.part.Over) yield break; yield return null; }
        if (h.from == null || Spent(h.from)) { CrewStage.Leave(h.part); yield break; }
        Take(h);
        if (Random.value < 0.8f) WorldSpeechBubbles.Show(h.e.transform, FireLines.Fight[Random.Range(0, FireLines.Fight.Length)], 3.5f);
        for (int left = FireRules.SquaresPerExtinguisher; left > 0 && s_state.burning && !h.part.Over; left--)
        {
            // the nearest square nobody else is spraying, from two steps away
            Vector2Int? to = null; float near = float.MaxValue;
            foreach (var q in s_state.squares)
            {
                float d = (At(q.Cell) - h.e.transform.position).sqrMagnitude + (s_hands.Exists(o => o != h && o.part.There && o.fights && (o.part.look() - At(q.Cell)).sqrMagnitude < 0.1f) ? 40f : 0f);
                if (d < near) { near = d; to = q.Cell; }
            }
            if (to == null) break;
            var cell = to.Value; var at = At(cell);
            var off = h.e.transform.position - at; off.y = 0f;
            if (off.magnitude > 3f || off.magnitude < 1f)
            {
                Vector3? spot = null;
                for (int k = 0; k < 8 && spot == null; k++)
                {
                    var dir = Quaternion.Euler(0f, (k + 1) / 2 * (k % 2 == 0 ? 45f : -45f), 0f) * (off.sqrMagnitude > 0.01f ? off.normalized : Vector3.forward);
                    var p = CrewStage.Reachable(h.e, at + dir * 2.1f, 0.9f);
                    if (p != null && !FireRules.Burning(s_state, SceneLookup.On(s_state.level).WorldToCell(p.Value))) spot = p;
                }
                h.part.look = () => at;
                if (spot != null)
                {
                    ToolHands.For(h.e).Spray(h.tool.transform);
                    CrewStage.MoveTo(h.part, spot.Value);
                    while (!h.part.There) { if (h.part.Over) yield break; yield return null; }
                }
                else if (off.magnitude > 6f) break;          // cannot get near it
            }
            else h.part.look = () => at;
            FireFx.Sound("Extinguisher", h.e.transform.position);
            for (float t = 0f; t < FireRules.SpraySeconds; t += Time.deltaTime)
            {
                if (h.part.Over) yield break;
                if (Time.deltaTime > 0f && h.foam != null)
                {
                    var from = h.e.transform.TransformPoint(new Vector3(0.12f, 1.05f, 0.75f)); var way = at + Vector3.up * 0.4f - from;
                    h.foam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(way));
                    var main = h.foam.main; main.startSpeed = way.magnitude * 2.1f;
                    h.foam.Emit(Mathf.Max(1, Mathf.RoundToInt(70f * Time.deltaTime)));
                }
                yield return null;
            }
            if (FireRules.Burning(s_state, cell)) { h.squares++; s_state.calledBy = h.e.Record.employeeName; Fought(h); PutOut(cell); }
            if (Random.value < FireRules.HurtChance * (h.e.Record.accidentRisk > 60f ? 2f : 1f))
            {
                var sev = Random.value < 0.6f ? AccidentSeverity.Minor : Random.value < 0.8f ? AccidentSeverity.Moderate : AccidentSeverity.Serious;
                if (AccidentService.Force(h.e, sev, sev == AccidentSeverity.Minor ? "Singed eyebrows" : sev == AccidentSeverity.Moderate ? "Burnt hands" : "Bad burns", $"Fought the fire {s_state.where}")) yield break;
            }
        }
        if (h.part.Over) yield break;
        MarkSpent(h);
        bool won = !s_state.burning;
        WorldSpeechBubbles.Show(h.e.transform, won ? FireLines.Won[Random.Range(0, FireLines.Won.Length)] : FireLines.Empty[Random.Range(0, FireLines.Empty.Length)], 4f);
        yield return new WaitForSeconds(1.2f);
        if (h.part.Over) yield break;
        PutDown(h);
        h.fights = false;
        if (won) { CrewStage.Leave(h.part); yield break; }
        CrewStage.Leave(h.part, false);      // no extinguisher left near here: out, like the rest
    }

    private static void Fought(Hand h)
    {
        int i = s_heroes.FindIndex(x => x.e == h.e);
        if (i < 0) s_heroes.Add((h.e, 1)); else s_heroes[i] = (h.e, s_heroes[i].squares + 1);
    }

    /// <summary>The fire is out: whoever fought it hears about it for ever.</summary>
    private static void Heroes(int minutes)
    {
        bool alone = !s_state.paid;      // the fire department never got to it
        foreach (var (e, n) in s_heroes)
        {
            if (e == null || e.Record == null) continue;
            EmployeeCareer.Note(e.Record, alone ? $"Put out the fire {s_state.where} ({n} square{(n == 1 ? "" : "s")}, {minutes} min)" : $"Fought the fire {s_state.where}, {n} square{(n == 1 ? "" : "s")}", 1);
            EmployeeFeelings.Add(e, Feeling.Appreciated, alone ? 10f : 5f);
            GrowthService.Award(e, GrowthRules.MessCleaned * 2);
        }
        s_heroes.Clear();
    }

    private static void Take(Hand h)
    {
        foreach (var r in h.from.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = true;
        var mf = h.from.GetComponentInChildren<MeshFilter>();
        h.tool = new GameObject("ExtinguisherInHand");
        var body = new GameObject("Body", typeof(MeshFilter), typeof(MeshRenderer));
        body.transform.SetParent(h.tool.transform, false);
        body.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
        body.GetComponent<MeshRenderer>().sharedMaterials = mf.GetComponent<MeshRenderer>().sharedMaterials;
        body.transform.localPosition = -Vector3.Scale(mf.sharedMesh.bounds.center, mf.transform.lossyScale);
        body.transform.localScale = mf.transform.lossyScale;
        h.foam = FireFx.Foam(h.tool.transform);
        ToolHands.For(h.e).Spray(h.tool.transform);
    }

    private static void MarkSpent(Hand h)
    {
        if (h.from == null || h.tool == null) return;
        s_state.spent.RemoveAll(x => x.x == h.from.gridX && x.y == h.from.gridY && x.level == h.from.level);
        s_state.spent.Add(new SpentExtinguisher { x = h.from.gridX, y = h.from.gridY, level = h.from.level, day = GameWeek.Today });
    }

    private static void PutDown(Hand h)
    {
        if (h.tool != null && h.squares > 0) MarkSpent(h);
        if (h.run != null && s_instance != null && (h.part.Over || h.e == null)) s_instance.StopCoroutine(h.run);
        if (h.foam != null) { h.foam.transform.SetParent(null); Destroy(h.foam.gameObject, 3f); h.foam = null; }
        if (h.tool != null) Destroy(h.tool);
        h.tool = null;
        if (h.from != null) foreach (var r in h.from.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = false;
        if (h.e != null && (h.fights || h.films)) ToolHands.For(h.e).Done();
    }

    // ── filming and leaving ───────────────────────────────────────────────────────────────────────────────

    private static bool BeginFilm(EmployeeIdentity e)
    {
        var fire = Middle();
        for (int k = 0; k < 8; k++)
        {
            var at = CrewStage.Reachable(e, fire + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(4.5f, 6.5f), 1.5f);
            if (at == null) continue;
            var h = new Hand { e = e, films = true };
            h.part = new CrewStage.Part { e = e, spot = at.Value, look = Middle, lines = FireLines.Film, lineGap = 7f, what = "Filming the fire", minutes = 120, patience = 20 };
            if (!CrewStage.Join(h.part)) return false;
            h.tool = FireFx.Phone();
            ToolHands.For(e).Film(h.tool.transform);
            s_hands.Add(h);
            return true;
        }
        return false;
    }

    /// <summary>A cooling unit burns: the roof is drawn even when it is switched off, or the flames would hang in the air.</summary>
    public static bool RoofBurns => s_state.burning && s_state.OnRoof;

    /// <summary>It burns and people know: everybody out.</summary>
    public static bool Evacuating => s_state.burning && s_state.seen;

    /// <summary>A free spot where the crew waits outside.</summary>
    public static Vector3? PlaceOutside(EmployeeIdentity e)
    {
        s_assembly ??= FindAssembly(e);
        if (s_assembly == null) return null;
        if (!s_was.ContainsKey(e)) s_was[e] = e.transform.position;
        int n = s_outside++ % 24;
        Vector3? spot = null;
        for (int k = 0; k < 6 && spot == null; k++) spot = CrewStage.Reachable(e, s_assembly.Value + Quaternion.Euler(0f, n * 137.5f + k * 60f, 0f) * Vector3.forward * (0.9f + 0.62f * Mathf.Sqrt(n)), 1f);
        return spot ?? CrewStage.Reachable(e, s_assembly.Value, 2f);
    }

    /// <summary>Can they walk back to where they were? (Not while the NavMesh is being baked: they would set off the wrong way round the building.)</summary>
    public static bool WayBack(EmployeeIdentity e) => !s_was.TryGetValue(e, out var was) || CrewStage.Reachable(e, was, 2f) != null;

    /// <summary>The fire is out. Whoever has no work waiting would stay in the yard for ever: they walk back to where they were.</summary>
    private static void GoBack()
    {
        foreach (var e in s_was.Keys.ToArray())
        {
            if (e == null || e.Record == null || GameWeek.NowMinute - s_state.outAt > 90 || e.Record.role == EmployeeRole.Buyer || SameFloor.Distance(e.transform.position, s_was.TryGetValue(e, out var was) ? was : default) < 4f && SameFloor.Is(e.transform.position, was)) { s_was.Remove(e); continue; }
            if (!CrewStage.Available(e)) continue;                                     // on the way to the time clock, on a break: later
            if (!BreakService.IsBetweenJobs(e) || e.AssignedSlot != null) { s_was.Remove(e); continue; }      // at work already
            if (CrewStage.Reachable(e, was, 2f) is not { } spot) continue;
            if (CrewStage.Join(new CrewStage.Part { e = e, spot = spot, what = "Going back in", minutes = 0 })) s_was.Remove(e);
        }
    }

    private static void BeginLeave(EmployeeIdentity e)
    {
        if (PlaceOutside(e) is not { } spot) return;
        var h = new Hand { e = e };
        h.part = new CrewStage.Part { e = e, spot = spot, look = Middle, lines = FireLines.Out, lineGap = 13f, clips = new[] { "Standing", "Surprised", "Talking At Watercooler", "Waving", "Arm Stretching" },
            what = "Waiting outside for the fire to be out", minutes = 240, patience = 45 };
        if (CrewStage.Join(h.part)) s_hands.Add(h);
    }

    /// <summary>Where the crew waits: on this person's way off the property, a few steps out of the building and well away from the fire.</summary>
    private static Vector3? FindAssembly(EmployeeIdentity e)
    {
        var agent = e.GetComponent<NavMeshAgent>(); var grid = SceneLookup.Grid;
        if (agent == null || grid == null) return null;
        var f = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
        if (!NavMesh.SamplePosition(ShiftDutyService.WayOut(e), out var end, 4f, f)) return null;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(e.transform.position, end.position, f, path) || path.corners.Length < 2) return null;
        var outside = RoomService.OutsideBuilding(grid); var fire = Middle();
        float past = 0f;
        for (int i = 1; i < path.corners.Length; i++)
        {
            float len = Vector3.Distance(path.corners[i - 1], path.corners[i]);
            for (float d = 0f; d < len; d += 0.5f)
            {
                var p = Vector3.Lerp(path.corners[i - 1], path.corners[i], d / len);
                if (!outside(grid.WorldToCell(p))) { past = 0f; continue; }
                past += 0.5f;
                if (past < 6f || SameFloor.Distance(p, fire) <= 11f) continue;
                // beside the way out, not on it: the last ones and the firefighters have to get past
                var side = Vector3.Cross(Vector3.up, path.corners[i] - path.corners[i - 1]).normalized;
                foreach (float s in new[] { 7f, -7f, 5f, -5f })
                    if (CrewStage.Reachable(e, p + side * s, 1f) is { } q && outside(grid.WorldToCell(q)) && SameFloor.Distance(q, fire) > 11f) return q;
                return p;
            }
        }
        return path.status == NavMeshPathStatus.PathComplete ? end.position : null;
    }

    private static void SendCrewBack()
    {
        foreach (var h in s_hands.ToArray())
        {
            if (h.fights && h.tool != null && h.squares > 0 && !h.part.Over && s_instance != null) MarkSpent(h);
            CrewStage.Leave(h.part);
            PutDown(h);
        }
        s_hands.Clear();
        s_outside = 0; s_assembly = null;
    }
}
