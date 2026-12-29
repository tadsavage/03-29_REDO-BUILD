using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Hud;
using GameCore.Services;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// The fire department (2026-12-26): the engine comes in with siren and strobes, two firefighters pull a hose each to the fire and put it out square by
/// square, a third one stays at the truck and shouts. A fire on the roof is sprayed from the yard. The bill comes when they arrive. Not saved: after a load
/// in the middle of a fire they come again, already paid. No road, no way in or too slow: the fire is put out without the show, for the same money.
/// </summary>
public class FireVisit : MonoBehaviour
{
    public const string TruckPath = "Fire/FireTruck";
    private const float GiveUpSeconds = 260f, WalkSpeed = 2.7f, Reach = 5.5f, SecondsPerSquare = 1.5f;

    private sealed class Man { public Transform t; public Animator a; public LineRenderer hose; public ParticleSystem water; public GameObject nozzle; public List<Vector3> laid = new(); public Vector2Int? aim; public float left; }

    private static FireVisit s_instance;
    private EmployeeCar _car;
    private readonly List<Man> _men = new();
    private GameObject _crew;
    private bool _running, _waiting;
    private float _began;
    private static Material s_hoseMat, s_brass;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_hoseMat = s_brass = null; }

    public static bool Running => s_instance != null && s_instance._running;
    public static Transform Truck => s_instance != null && s_instance._car != null ? s_instance._car.transform : null;

    public static void Begin()
    {
        if (s_instance == null) { var go = new GameObject("FireVisit"); DontDestroyOnLoad(go); s_instance = go.AddComponent<FireVisit>(); }
        if (s_instance._running) return;
        s_instance._running = s_instance._waiting = true;
        s_instance._began = Time.time;
    }

    public static void Cancel()
    {
        if (s_instance == null) return;
        s_instance.StopAllCoroutines();
        s_instance.CleanUp();
        if (s_instance._car != null) Destroy(s_instance._car.gameObject);
        s_instance._car = null;
        s_instance._running = s_instance._waiting = false;
    }

    private void CleanUp()
    {
        foreach (var m in _men) if (m.water != null) Destroy(m.water.gameObject);
        _men.Clear();
        if (_crew != null) Destroy(_crew);
        _crew = null;
    }

    private void Update()
    {
        var s = FireService.State;
        if (!_running)
        {
            if (s.burning && s.Help == FireHelp.Called && GameWeek.Service() != null && !ShiftDutyService.Loading && FireService.Active) Begin();   // loaded in the middle of it
            return;
        }
        if (ShiftDutyService.Loading || GameWeek.Service() == null) return;
        if (_waiting)
        {
            var prefab = Resources.Load<GameObject>(TruckPath);
            bool road = prefab != null && EmployeeCarService.HasYard;
            long waited = GameWeek.NowMinute - s.calledAt;
            if (!s.burning && !road) { _running = _waiting = false; return; }
            if (waited > (road ? FireRules.NoRoadMinutes * 2 : FireRules.NoRoadMinutes)) { _running = _waiting = false; Quietly(); return; }
            if (!road || (waited < FireRules.NoRoadMinutes && !WayIn())) return;      // no way on foot this moment (the NavMesh is being baked): the engine would stop at the gate
            _car = EmployeeCarService.TryDispatchAmbulance(prefab, Goal(), OnScene, "Fire Engine");
            if (_car != null) { _waiting = false; _began = Time.time; }
            return;
        }
        if (Time.time - _began > GiveUpSeconds && s.burning) { if (_car != null) _car.StopAllCoroutines(); Cancel(); Quietly(); return; }
        if (_car == null) { CleanUp(); _running = false; }
    }

    /// <summary>A spot on the ground a person could walk to, near the fire (below it, for the roof).</summary>
    private static Vector3 Goal()
    {
        var s = FireService.State;
        var from = Truck != null ? Truck.position : FireService.Middle();
        Vector3 at = s.OnRoof ? Below() : FireService.At(FireService.NearestSquare(from) ?? (s.burnt.Count > 0 ? s.burnt[0] : Vector2Int.zero));
        var f = new UnityEngine.AI.NavMeshQueryFilter { agentTypeID = EmployeeCar.HumanAgent, areaMask = UnityEngine.AI.NavMesh.AllAreas };
        for (int k = 0; k < 17; k++)
        {
            var p = at + (k == 0 ? Vector3.zero : Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * (k < 9 ? 1.8f : 3.4f));
            if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 0.8f, f) && Mathf.Abs(hit.position.y - at.y) < 0.8f) return hit.position;
        }
        return at;
    }

    private static UnityEngine.AI.NavMeshPath s_try;

    /// <summary>Can somebody walk from the gate to the fire right now? A roof fire is fought from the yard.</summary>
    private static bool WayIn()
    {
        if (FireService.State.OnRoof || !EmployeeCarService.TryClearRoad(out var yard, out _)) return true;
        s_try ??= new();
        var f = new UnityEngine.AI.NavMeshQueryFilter { agentTypeID = EmployeeCar.HumanAgent, areaMask = UnityEngine.AI.NavMesh.AllAreas };
        return UnityEngine.AI.NavMesh.SamplePosition(yard.enterNoTurn, out var a, 3f, f) && UnityEngine.AI.NavMesh.SamplePosition(Goal(), out var b, 2f, f)
            && UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, f, s_try) && s_try.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
    }

    private static Vector3 Below()
    {
        var s = FireService.State;
        var c = s.squares.Count > 0 ? s.squares[0].Cell : s.burnt.Count > 0 ? s.burnt[0] : Vector2Int.zero;
        return MessService.Center(c, 0);
    }

    // ── the bill ──────────────────────────────────────────────────────────────────────────────────────────

    private static void Bill()
    {
        var s = FireService.State;
        if (s.paid) return;
        s.paid = true;
        int fee = FireRules.Fee(s.chemical);
        if (ServiceLocator.TryGet<MoneyService>(out var money) && money != null) money.Deduct(fee, FinanceCategory.Fines);
        SystemsLogWindow.LogWarning(s.chemical ? $"The fire department bills you ${fee:N0}: chemicals were burning." : $"The fire department bills you ${fee:N0} for coming out.");
        HudAlerts.Raise("fire-bill", HudAlertLevel.Danger, $"Fire department: ${fee:N0}", s.chemical ? "Chemical fire. That is their expensive price." : "One visit.", null, 30f);
    }

    private static void Quietly()
    {
        var s = FireService.State;
        if (!s.burning) return;
        Debug.LogWarning("[FireVisit] No fire engine at the building in time (road at the gate, or no way on foot): the fire is put out without it.");
        Bill();
        FireService.PutOutAll();
        s.Help = FireHelp.Done;
    }

    // ── at the building (run by the engine) ───────────────────────────────────────────────────────────────

    private IEnumerator OnScene(EmployeeCar car)
    {
        var s = FireService.State;
        var engine = car.GetComponent<AmbulanceVehicle>();
        engine.Siren = false;
        s.Help = FireHelp.Working;
        Bill();
        yield return new WaitForSeconds(0.5f);
        _crew = new GameObject("Firefighters");
        FloorView.Watch(_crew);
        for (int i = 0; i < 3; i++)
        {
            var at = car.transform.TransformPoint(new Vector3(i == 1 ? -1.9f : 1.9f, 0f, i == 2 ? 2.2f : -1.4f));
            _men.Add(Recruit(engine.Paramedics[i % engine.Paramedics.Length], at, car.transform.rotation, i < 2));
        }
        var chief = _men[2];
        bool late = !s.burning;
        WorldSpeechBubbles.Show(chief.t, Pick(late ? FireLines.FiremenLate : FireLines.FiremenIn), 4f);
        var shouting = StartCoroutine(Chief(chief));
        if (late) yield return new WaitForSeconds(3.5f);
        else if (s.OnRoof) yield return FromTheYard(car);
        else yield return Inside(car);
        if (_crew == null) yield break;

        StopCoroutine(shouting);
        WorldSpeechBubbles.Show(chief.t, Pick(late ? FireLines.FiremenLate : FireLines.FiremenOut), 5f);
        yield return Back(car);
        s.Help = FireHelp.Done;
        CleanUp();
        yield return new WaitForSeconds(0.8f);
    }

    private static string Pick(string[] of) => of[Random.Range(0, of.Length)];

    private Man Recruit(GameObject prefab, Vector3 at, Quaternion turned, bool hose)
    {
        var go = Instantiate(prefab, at, turned, _crew.transform);
        foreach (var c in go.GetComponentsInChildren<Behaviour>(true)) if (!(c is Animator)) c.enabled = false;
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        var a = go.GetComponentInChildren<Animator>();
        a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate; DuckUnder.Attach(a);
        var m = new Man { t = go.transform, a = a };
        if (!hose) return m;
        if (s_hoseMat == null)
        {
            s_hoseMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "FireHose" }; s_hoseMat.SetColor("_BaseColor", new Color(0.80f, 0.70f, 0.42f)); s_hoseMat.SetFloat("_Smoothness", 0.15f);
            s_brass = new Material(s_hoseMat) { name = "FireNozzle" }; s_brass.SetColor("_BaseColor", new Color(0.86f, 0.60f, 0.16f)); s_brass.SetFloat("_Smoothness", 0.6f);
        }
        var line = new GameObject("Hose"); line.transform.SetParent(_crew.transform, false);
        m.hose = line.AddComponent<LineRenderer>();
        m.hose.sharedMaterial = s_hoseMat; m.hose.widthMultiplier = 0.085f; m.hose.numCornerVertices = 2; m.hose.useWorldSpace = true; m.hose.alignment = LineAlignment.View;
        m.nozzle = new GameObject("Nozzle"); m.nozzle.transform.SetParent(_crew.transform, false);
        var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(pipe.GetComponent<Collider>());
        pipe.transform.SetParent(m.nozzle.transform, false); pipe.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); pipe.transform.localScale = new Vector3(0.075f, 0.24f, 0.075f);
        pipe.GetComponent<Renderer>().sharedMaterial = s_brass;
        m.water = Water();
        ToolHands.For(m.t).Hose(m.nozzle.transform);
        return m;
    }

    private static ParticleSystem Water()
    {
        var ps = DustPuff.Make("Water", null);
        if (ps == null) return null;
        var main = ps.main; main.useUnscaledTime = false; main.maxParticles = 500; main.gravityModifier = 1f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.20f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.72f, 0.88f, 1f, 0.85f), new Color(0.95f, 0.98f, 1f, 0.75f));
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 1.4f; shape.radius = 0.02f; shape.rotation = Vector3.zero;
        var size = ps.sizeOverLifetime; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 2.6f));
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.035f; r.lengthScale = 1.6f;
        return ps;
    }

    private IEnumerator Chief(Man m)
    {
        while (m.t != null)
        {
            var to = FireService.Middle() - m.t.position; to.y = 0f;
            if (to.sqrMagnitude > 1f) m.t.rotation = Quaternion.RotateTowards(m.t.rotation, Quaternion.LookRotation(to), 200f * Time.deltaTime);
            yield return null;
        }
    }

    private Vector3 Plug(EmployeeCar car, int i) => car.transform.TransformPoint(new Vector3(i == 1 ? -1.2f : 1.2f, 0.95f, -1.4f));

    /// <summary>To the fire on foot, the hoses unrolling behind them, and from square to square until nothing burns.</summary>
    private IEnumerator Inside(EmployeeCar car)
    {
        var s = FireService.State;
        int lost = 0;
        while (s.burning && _crew != null)
        {
            var lead = _men[0];
            var near = FireService.NearestSquare(lead.t.position);
            if (near == null) break;
            if (Vector3.Distance(FireService.At(near.Value), lead.t.position) > Reach + 0.5f || lost > 0)
            {
                var way = AmbulanceService.Way(lead.t.position, Goal());
                if (way == null)
                {
                    // the NavMesh is being baked, or something stands in the way for a moment: only after a long wait is it done without the walk
                    if (++lost > 25) { Debug.LogWarning("[FireVisit] The firefighters found no way to the fire: put out without them."); FireService.PutOutAll(); yield break; }
                    yield return new WaitForSeconds(1f);
                    continue;
                }
                lost = 0;
                yield return Advance(car, way, Reach * 0.8f);
                if (_crew == null) yield break;
            }
            yield return Spray(car, 6f);
        }
        for (int i = 0; i < 2; i++) if (_men.Count > i) _men[i].aim = null;
        yield return new WaitForSeconds(0.8f);
    }

    private IEnumerator Advance(EmployeeCar car, List<Vector3> way, float stopShort)
    {
        float total = (way.Count - 1) * 0.25f - stopShort;
        for (float s = 0f; s < total; )
        {
            if (_crew == null || !FireService.State.burning) break;
            s = Mathf.Min(total, s + WalkSpeed * Time.deltaTime);
            for (int i = 0; i < 2; i++)
            {
                var m = _men[i];
                float mine = Mathf.Max(0f, s - i * 1.5f);
                Vector3 p = AmbulanceService.At(way, mine), dir = AmbulanceService.At(way, mine + 0.5f) - AmbulanceService.At(way, mine - 0.3f); dir.y = 0f;
                Step(m, p, dir, WalkSpeed * 1.5f);
                Hose(car, m, i, null);
            }
            yield return null;
        }
        foreach (var m in _men) if (m.a != null) m.a.SetBool("isWalking", false);
    }

    private static void Step(Man m, Vector3 to, Vector3 look, float speed)
    {
        var old = m.t.position;
        m.t.position = Vector3.MoveTowards(old, to, speed * Time.deltaTime);
        look.y = 0f;
        if (look.sqrMagnitude > 0.001f) m.t.rotation = Quaternion.RotateTowards(m.t.rotation, Quaternion.LookRotation(look), 320f * Time.deltaTime);
        m.a.SetBool("isWalking", Time.deltaTime > 0f && (m.t.position - old).magnitude > 0.2f * Time.deltaTime);
        if (m.laid.Count == 0 || (m.laid[^1] - m.t.position).sqrMagnitude > 0.36f) m.laid.Add(m.t.position);
    }

    /// <summary>Both hoses on, until nothing within reach burns or the time is up.</summary>
    private IEnumerator Spray(EmployeeCar car, float seconds, float reach = Reach + 1.5f)
    {
        float hiss = 0f;
        for (float t = 0f; t < seconds && FireService.State.burning; t += Time.deltaTime)
        {
            if (_crew == null) yield break;
            if ((hiss -= Time.deltaTime) <= 0f) { hiss = 2f; FireFx.Sound("Water", _men[0].t.position); }
            bool any = false;
            for (int i = 0; i < 2; i++)
            {
                var m = _men[i]; var other = _men[1 - i];
                if (m.aim == null || !FireRules.Burning(FireService.State, m.aim.Value))
                {
                    m.aim = null; float near = reach * reach;
                    foreach (var q in FireService.State.squares)
                    {
                        float d = (FireService.At(q.Cell) - m.t.position).sqrMagnitude;
                        if (d < near && (other.aim != q.Cell || FireService.State.squares.Count == 1)) { near = d; m.aim = q.Cell; }
                    }
                    m.left = SecondsPerSquare;
                }
                if (m.aim == null) { Hose(car, m, i, null); continue; }
                any = true;
                var at = FireService.At(m.aim.Value) + Vector3.up * 0.4f;
                var look = at - m.t.position; look.y = 0f;
                m.t.rotation = Quaternion.RotateTowards(m.t.rotation, Quaternion.LookRotation(look), 220f * Time.deltaTime);
                Hose(car, m, i, at + new Vector3(Mathf.Sin(Time.time * 5f + i) * 0.35f, 0f, Mathf.Cos(Time.time * 4.1f + i) * 0.35f));
                if (Vector3.Angle(m.t.forward, look) < 25f && (m.left -= Time.deltaTime) <= 0f) { FireService.PutOut(m.aim.Value); m.aim = null; }
            }
            if (!any) yield break;
            yield return null;
        }
    }

    /// <summary>The hose on the ground behind them and, with something to aim at, the water.</summary>
    private void Hose(EmployeeCar car, Man m, int i, Vector3? aim)
    {
        if (m.hose == null) return;
        var plug = Plug(car, i); int n = m.laid.Count;
        m.hose.positionCount = n + 3;
        m.hose.SetPosition(0, plug);
        m.hose.SetPosition(1, new Vector3(plug.x, car.transform.position.y + 0.05f, plug.z) + car.transform.right * (i == 1 ? -0.4f : 0.4f));
        for (int k = 0; k < n; k++) m.hose.SetPosition(k + 2, m.laid[k] + Vector3.up * 0.05f);
        var hand = m.t.TransformPoint(new Vector3(0.05f, 1.02f, 0.30f));
        m.hose.SetPosition(n + 2, hand);
        if (aim == null || m.water == null || Time.deltaTime <= 0f) return;
        var from = m.t.TransformPoint(new Vector3(0.06f, 1.16f, 0.78f)); var d = aim.Value - from;
        float time = Mathf.Clamp(d.magnitude / 13f, 0.22f, 2.4f);
        var v = d / time - Physics.gravity * (0.5f * time);
        var main = m.water.main; main.startSpeed = v.magnitude; main.startLifetime = time * 1.02f;
        m.water.transform.SetPositionAndRotation(from, Quaternion.LookRotation(v));
        m.water.Emit(Mathf.Clamp(Mathf.RoundToInt(150f * Time.deltaTime), 1, 12));
    }

    /// <summary>The roof: from beside the engine, in a high arc.</summary>
    private IEnumerator FromTheYard(EmployeeCar car)
    {
        var to = FireService.Middle() - car.transform.position; to.y = 0f; to.Normalize();
        for (int i = 0; i < 2; i++) _men[i].laid.Add(_men[i].t.position);
        for (float t = 0f; t < 1.4f; t += Time.deltaTime)
        {
            if (_crew == null) yield break;
            for (int i = 0; i < 2; i++) { Step(_men[i], _men[i].t.position + to * 2f, to, 1.6f); Hose(car, _men[i], i, null); }
            yield return null;
        }
        foreach (var m in _men) m.a.SetBool("isWalking", false);
        while (FireService.State.burning && _crew != null) { yield return Spray(car, 8f, 500f); yield return null; }
        yield return new WaitForSeconds(0.8f);
    }

    /// <summary>Back the way they came, the hoses coming in.</summary>
    private IEnumerator Back(EmployeeCar car)
    {
        for (float t = 0f; t < 45f; t += Time.deltaTime)
        {
            if (_crew == null) yield break;
            bool busy = false;
            for (int i = 0; i < 2; i++)
            {
                var m = _men[i];
                m.aim = null;
                float go = WalkSpeed * Time.deltaTime; var old = m.t.position;
                while (go > 0f && m.laid.Count > 0)
                {
                    var next = m.laid[^1]; float d = Vector3.Distance(m.t.position, next);
                    if (d <= go) { m.t.position = next; m.laid.RemoveAt(m.laid.Count - 1); go -= d; } else { m.t.position = Vector3.MoveTowards(m.t.position, next, go); go = 0f; }
                }
                var way = m.t.position - old; way.y = 0f;
                if (way.sqrMagnitude > 1e-6f) m.t.rotation = Quaternion.RotateTowards(m.t.rotation, Quaternion.LookRotation(way), 320f * Time.deltaTime);
                m.a.SetBool("isWalking", m.laid.Count > 0 && Time.deltaTime > 0f);
                Hose(car, m, i, null);
                busy |= m.laid.Count > 0;
            }
            if (!busy) yield break;
            yield return null;
        }
    }
}
