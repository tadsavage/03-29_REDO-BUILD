using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Picks up injured workers (Mr Savage, 2026-12-22). <see cref="EmployeeLifecycleService.OnInjured"/> starts it:
///  1. They finish the job in hand (no pallet, lane or machine is left half way), then lie down where they are.
///  2. The ambulance drives in with strobes and siren, two paramedics bring a stretcher, carry them out, and it leaves by the exit gate.
///  3. They are "home" (<see cref="ShiftDutyService.SendHomeInjured"/>) until the recovery days are up, then drive in for their next shift.
/// Nothing can hold the yard: no gate, no way through, or <see cref="PickupMinutes"/> gone = they are simply taken home.
/// The scene is not saved: a game loaded in the middle of it has them at home already.
/// </summary>
public class AmbulanceService : MonoBehaviour
{
    public const string PrefabPath = "Prefabs/Ambulance";
    public const int FinishJobMinutes = 120;   // still tied up in a job after this long: down anyway
    public const int WaitMinutes = 60;         // no ambulance could set off (trucks at the gate, one out already)
    public const int PickupMinutes = 60;       // from setting off to being in the ambulance
    public const int NoYardMinutes = 10;
    private const float WalkSpeed = 2.4f, BedHeight = 0.72f, StandOff = 1.5f;

    private enum Stage { FinishingJob, Down, Coming, Loaded }

    private class Patient
    {
        public EmployeeIdentity e;
        public Stage stage;
        public long since;
        public EmployeeCar car;
        public GameObject crew;                                 // paramedics + stretcher, all under one object
        public HurtBody body;
    }

    private static AmbulanceService s_instance;
    private static readonly List<Patient> s_patients = new();
    private static GameObject s_prefab;
    private EmployeeLifecycleService _life;
    private float _tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_patients.Clear(); s_prefab = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("AmbulanceService");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<AmbulanceService>();
    }

    private void OnDestroy()
    {
        if (_life != null) _life.OnInjured -= Injured;
        if (s_instance == this) s_instance = null;
    }

    /// <summary>Hurt and still here: takes no work.</summary>
    public static bool IsPatient(EmployeeIdentity e) => e != null && Find(e) != null;

    public static bool IsPatient(string guid)
    {
        foreach (var p in s_patients) if (p.e != null && p.e.Record != null && p.e.Record.employeeGuid == guid) return true;
        return false;
    }

    private static Patient Find(EmployeeIdentity e)
    {
        foreach (var p in s_patients) if (p.e == e) return p;
        return null;
    }

    private void Injured(EmployeeRecord r)
    {
        var e = EmployeeRegistry.Instance != null ? EmployeeRegistry.Instance.GetByGuid(r.employeeGuid) : null;
        if (!Manages(e) || ShiftDutyService.IsHome(e) || IsPatient(e) || AccidentService.IsDown(e)) return;   // (a lighter accident: walks out by themselves)
        s_patients.Add(new Patient { e = e, since = GameWeek.NowMinute });
        SystemsLogWindow.LogWarning($"{r.employeeName} is hurt. An ambulance is on its way.");
    }

    /// <summary>A serious accident: already down, their body comes along.</summary>
    public static void Collect(EmployeeIdentity e, HurtBody body)
    {
        if (e != null && !IsPatient(e)) s_patients.Add(new Patient { e = e, body = body, stage = Stage.Down, since = GameWeek.NowMinute });
    }

    private static bool Manages(EmployeeIdentity e) =>
        e != null && e.isActiveAndEnabled && e.Record != null && !e.SystemManaged && AccidentService.Active
        && e.name.StartsWith("Employee_") && BreakService.IsFloorRole(e.Record.role)
        && e.Record.status == EmploymentStatus.Active && e.GetComponent<EmployeeTerminationWalk>() == null;

    private void Update()
    {
        _tick -= Time.unscaledDeltaTime;
        if (_tick > 0f) return;
        _tick = 0.25f;

        if (_life != EmployeeLifecycleService.Instance)
        {
            if (_life != null) _life.OnInjured -= Injured;
            _life = EmployeeLifecycleService.Instance;
            if (_life != null) _life.OnInjured += Injured;
        }
        if (ShiftDutyService.Loading || EmployeeRegistry.Instance == null || GameWeek.Service() == null) return;

        long now = GameWeek.NowMinute;
        for (int i = s_patients.Count - 1; i >= 0; i--) Advance(s_patients[i], now);

        // Hurt, not at home and nobody is coming (a game loaded in the middle of the scene): they were taken home.
        foreach (var e in new List<EmployeeIdentity>(EmployeeRegistry.Instance.All))
            if (Manages(e) && e.Record.isInjured && !IsPatient(e) && !AccidentService.IsDown(e) && !ShiftDutyService.IsHome(e)) ShiftDutyService.SendHomeInjured(e);
    }

    private void Advance(Patient p, long now)
    {
        if (p.e == null || !Manages(p.e)) { Release(p); return; }   // loaded away, fired, HAL took over
        if (!p.e.Record.isInjured && p.stage != Stage.Loaded) { Release(p); return; }   // marked as recovered by the player

        switch (p.stage)
        {
            case Stage.FinishingJob:
                if (BreakService.IsOnRealBreak(p.e)) BreakService.EndBreakFor(p.e);
                if (!BreakService.IsBetweenJobs(p.e) && now - p.since < FinishJobMinutes) return;
                LieDown(p);
                p.stage = Stage.Down; p.since = now;
                break;

            case Stage.Down:
                bool yard = EmployeeCarService.HasYard && Prefab != null;
                if (now - p.since > (yard ? WaitMinutes : NoYardMinutes)) { TakenHome(p, "got a ride home"); return; }
                if (!yard) return;
                foreach (var o in s_patients) if (o.stage == Stage.Coming) return;   // one at a time
                p.car = EmployeeCarService.TryDispatchAmbulance(Prefab, p.e.transform.position, car => OnScene(p, car));
                if (p.car != null) { p.stage = Stage.Coming; p.since = now; Charge(); }
                break;

            case Stage.Coming:
                if (p.car != null && now - p.since <= PickupMinutes) return;
                Debug.LogWarning($"[AmbulanceService] The pickup of {p.e.Record.employeeName} did not finish - taken home without the scene.");
                TakenHome(p, "was taken to hospital");
                break;

            case Stage.Loaded:
                TakenHome(p, "is on the way to hospital");
                break;
        }
    }

    /// <summary>The trip itself, on top of the medical bill (Mr Savage, 2026-12-26).</summary>
    private static void Charge()
    {
        if (!GameCore.Services.ServiceLocator.TryGet<GameCore.Economy.MoneyService>(out var money) || money == null) return;
        money.Deduct(FireRules.AmbulanceTrip, FinanceCategory.Medical);
        SystemsLogWindow.Log($"The ambulance sends a bill for the trip: ${FireRules.AmbulanceTrip:N0}.");
    }

    private static GameObject Prefab => s_prefab != null ? s_prefab : s_prefab = Resources.Load<GameObject>(PrefabPath);

    // ── the patient ───────────────────────────────────────────────────────────────────────────────────────

    private static void LieDown(Patient p)
    {
        ShiftDutyService.Forget(p.e);
        p.body = HurtBody.Take(p.e);
        p.body.Fall();
    }

    /// <summary>Everything of the scene undone; the worker is their own again.</summary>
    private static void Release(Patient p)
    {
        s_patients.Remove(p);
        if (p.crew != null) Destroy(p.crew);
        if (p.body != null) p.body.Release();
        p.body = null;
    }

    private static void TakenHome(Patient p, string how)
    {
        Release(p);
        ShiftDutyService.SendHomeInjured(p.e);
        SystemsLogWindow.Log($"{p.e.Record.employeeName} {(p.e.Record.injuryFate == InjuryFate.Died ? "was taken away by the ambulance" : how)}. {p.e.Record.RecoveryText}");
    }

    // ── the crew (run by the ambulance, standing at the building) ────────────────────────────────────────

    private IEnumerator OnScene(Patient p, EmployeeCar car)
    {
        var amb = car.GetComponent<AmbulanceVehicle>();
        amb.Siren = false;
        yield return new WaitForSeconds(0.6f);
        if (p.e == null || p.stage != Stage.Coming) yield break;

        var way = Way(amb.BackDoors, p.e.transform.position);
        if (way == null)
        {
            Debug.LogWarning($"[AmbulanceService] No way on foot from the ambulance to {p.e.Record.employeeName}.");
            p.stage = Stage.Loaded;
            yield break;
        }
        float total = (way.Count - 1) * Step;

        p.crew = new GameObject("AmbulanceCrew");
        var bed = Instantiate(amb.Stretcher, way[0], car.transform.rotation, p.crew.transform).transform;
        var medics = new List<Transform>();
        var anims = new List<Animator>();
        for (int i = 0; i < amb.Paramedics.Length; i++)
        {
            var m = Instantiate(amb.Paramedics[i], way[0] + car.transform.right * (i == 0 ? -1.1f : 1.1f), car.transform.rotation, p.crew.transform);
            foreach (var c in m.GetComponentsInChildren<Behaviour>(true)) if (!(c is Animator)) c.enabled = false;   // the pack's own wander script and agent
            foreach (var c in m.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            var a = m.GetComponentInChildren<Animator>();
            a.applyRootMotion = false;
            a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            DuckUnder.Attach(a);
            medics.Add(m.transform); anims.Add(a);
        }

        // in: one in front, one pushing
        for (float s = 0f; s < total - StandOff; )
        {
            if (p.crew == null || p.e == null) yield break;
            s = Mathf.Min(total - StandOff, s + WalkSpeed * Time.deltaTime);
            Convoy(way, s, bed, medics, anims);
            yield return null;
        }
        // beside the patient
        Vector3 at = p.e.transform.position;
        for (float t = 0f; t < 2.5f; t += Time.deltaTime)
        {
            if (p.crew == null || p.e == null) yield break;
            for (int i = 0; i < medics.Count; i++) Walk(medics[i], anims[i], medics[i].position, at);
            yield return null;
        }
        // up onto the stretcher
        var lie = p.body != null ? p.body.OnBack() : null;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
        {
            if (p.crew == null || p.e == null) yield break;
            p.e.transform.position = Vector3.Lerp(at, OnBed(bed, p.e, lie), Mathf.SmoothStep(0f, 1f, t));
            lie?.PointToes(bed.forward);
            yield return null;
        }
        // out again
        way.Reverse();
        for (float s = StandOff; s < total; )
        {
            if (p.crew == null || p.e == null) yield break;
            s = Mathf.Min(total, s + WalkSpeed * Time.deltaTime);
            Convoy(way, s, bed, medics, anims);
            p.e.transform.position = OnBed(bed, p.e, lie);
            lie?.PointToes(bed.forward);
            yield return null;
        }
        // in through the back doors
        Vector3 from = bed.position, inside = car.transform.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
        {
            if (p.crew == null || p.e == null) yield break;
            bed.SetPositionAndRotation(Vector3.Lerp(from, inside, t), Quaternion.Slerp(bed.rotation, car.transform.rotation, t));
            p.e.transform.position = OnBed(bed, p.e, lie);
            lie?.PointToes(bed.forward);
            for (int i = 0; i < medics.Count; i++) Walk(medics[i], anims[i], medics[i].position, car.transform.position);
            yield return null;
        }
        Destroy(p.crew);
        p.stage = Stage.Loaded;
        yield return new WaitForSeconds(0.8f);
        amb.Siren = true;
    }

    /// <summary>Where the worker's own object goes so the hips lie a little behind the middle of the bed and the head on the pillow.</summary>
    private static Vector3 OnBed(Transform bed, EmployeeIdentity e, BreakActivity lie) =>
        bed.position + Vector3.up * BedHeight - bed.forward * 0.12f - (lie != null ? e.transform.rotation * lie.LyingHips : Vector3.zero);

    private static void Convoy(List<Vector3> way, float s, Transform bed, List<Transform> medics, List<Animator> anims)
    {
        Vector3 p = At(way, s), dir = At(way, s + 0.6f) - At(way, s - 0.6f); dir.y = 0f;
        bed.position = p;
        if (dir.sqrMagnitude > 0.01f) bed.rotation = Quaternion.RotateTowards(bed.rotation, Quaternion.LookRotation(dir), 200f * Time.deltaTime);
        for (int i = 0; i < medics.Count; i++)
        {
            Vector3 goal = At(way, s + (i == 0 ? -1.35f : 1.35f));
            Walk(medics[i], anims[i], goal, goal + bed.forward);
        }
    }

    /// <summary>One step toward <paramref name="goal"/>, a bit faster than the stretcher so nobody trails; facing the way they go, else <paramref name="face"/>.</summary>
    internal static void Walk(Transform m, Animator a, Vector3 goal, Vector3 face)
    {
        Vector3 old = m.position;
        m.position = Vector3.MoveTowards(old, goal, WalkSpeed * 1.5f * Time.deltaTime);
        Vector3 moved = m.position - old; moved.y = 0f;
        bool walking = moved.magnitude > 0.3f * Time.deltaTime;
        Vector3 look = walking ? moved : face - m.position; look.y = 0f;
        if (look.sqrMagnitude > 1e-6f) m.rotation = Quaternion.RotateTowards(m.rotation, Quaternion.LookRotation(look), 420f * Time.deltaTime);
        a.SetBool("isWalking", walking);
    }

    // ── the way in ────────────────────────────────────────────────────────────────────────────────────────

    private const float Step = 0.25f;

    /// <summary>The walk from one point to the other as evenly spaced points on the floor (steps and ramps included). Null = no way.</summary>
    internal static List<Vector3> Way(Vector3 from, Vector3 to)
    {
        var filter = new NavMeshQueryFilter { agentTypeID = EmployeeCar.HumanAgent, areaMask = NavMesh.AllAreas };
        if (!NavMesh.SamplePosition(from, out var a, 3f, filter) || !NavMesh.SamplePosition(to, out var b, 2f, filter)) return null;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(a.position, b.position, filter, path) || path.status != NavMeshPathStatus.PathComplete || path.corners.Length < 2) return null;
        var c = path.corners;
        var pts = new List<Vector3> { c[0] };
        float left = Step;
        for (int i = 1; i < c.Length; i++)
        {
            float len = Vector3.Distance(c[i - 1], c[i]), d = left;
            for (; d <= len; d += Step)
            {
                Vector3 p = Vector3.Lerp(c[i - 1], c[i], d / len);
                p.y = Floor(p, pts[pts.Count - 1].y, filter);
                pts.Add(p);
            }
            left = d - len;
        }
        return pts.Count >= 2 ? pts : null;
    }

    /// <summary>Floor height under a point, looking from the last step upward first (there is walkable yard under the raised floor).</summary>
    private static float Floor(Vector3 p, float lastY, NavMeshQueryFilter filter)
    {
        foreach (float up in new[] { 0.5f, 0.2f, 0f, -0.3f, -0.8f })
            if (NavMesh.SamplePosition(new Vector3(p.x, lastY + up, p.z), out var hit, 0.35f, filter)) return hit.position.y;
        return p.y;
    }

    internal static Vector3 At(List<Vector3> way, float s)
    {
        float f = Mathf.Clamp(s / Step, 0f, way.Count - 1);
        int i = Mathf.Min((int)f, way.Count - 2);
        return Vector3.Lerp(way[i], way[i + 1], f - i);
    }
}
