using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// An employee's car (Tad, 2026-12-10). It rolls in from the yard spawn like a truck: stops at the gate stop, waits for the guard,
/// the arm goes up, it drives through, picks the nearest free <see cref="ParkingStall"/>, pulls up to the stall's open end, swings
/// 90 degrees into the bay and rolls forward to the middle. When the owner's shift ends they walk back to it and it reverses out, turns
/// round and leaves by the exit gate.
///
/// No free bay: the car pulls up just inside the gate (the lot entrance), the driver gets out and walks in, and the car disappears.
///
/// Movement is kinematic: the car's centre rides a polyline at a speed profile (accelerate, brake for the end of the leg and for any
/// vehicle ahead). It is not a NavMesh agent. The route in the yard comes from a Human-type NavMesh path, smoothed.
/// </summary>
public class EmployeeCar : MonoBehaviour
{
    public const float TurnRadius = 3.6f;   // metres, centre of the car while it swings into a bay
    public const float Cruise = 7f;         // m/s on the road
    public const float Creep = 3.2f;        // m/s in the lot
    public const float Accel = 3.5f;
    public const float Brake = 5f;
    public const float CarWidth = 1.7f;
    public const float MinPaint = 0.28f;   // darkest brightest-channel a car body may be (see Setup)

    public enum Mode { Arriving, Parked, Leaving, Gone }

    /// <summary>Waypoints of the yard, gathered once by <see cref="EmployeeCarService"/>.</summary>
    public struct Yard
    {
        public Vector3 spawn; public Quaternion spawnRot;
        public Vector3 gateStop, enterNoTurn, leaveNoTurn, exit;
        public bool hasLeave, hasExit;
        public Gate_Open_Close arm;
        public Gate_Open_Close exitArm;   // the outbound arm: opened by the car itself (it has no collider to trip the arm's trigger)
    }

    /// <summary>The guard comes out, bends to look in the window, stands up and waves: the car waits for it (max 25 s), then the exit arm opens.</summary>
    private IEnumerator GateCheckOut() => GateCheckOut(GuardController.CarMood.Leaving);

    /// <summary>Driving IN: late if their scheduled shift began before now (the guard gives them a slow, suspicious once-over), else on
    /// time (a salute). Unscheduled people count as on time.</summary>
    private GuardController.CarMood ArrivalMood()
    {
        var r = Owner != null ? Owner.Record : null;
        if (r != null && GameCore.Services.ServiceLocator.TryGet(out GameCore.Economy.SimulationTimeService c) && c != null)
        {
            long now = c.TotalMinutesElapsed;
            if (ShiftClock.ScheduledWindowAt(r, now, out long from, out _) && now > from + 2) return GuardController.CarMood.Late;
        }
        return GuardController.CarMood.OnTime;
    }

    private IEnumerator GateCheckOut(GuardController.CarMood mood)
    {
        var guard = GuardController.ForCars;
        if (guard == null || !guard.gameObject.activeInHierarchy) yield break;
        bool done = false;
        float t = 0f;
        // He stands about half a metre from the car's side nearest his door (the driver's side when leaving).
        // He may be busy with a truck: the car waits in the queue (it has priority over trucks still waiting, not over the one he is on).
        Vector3 spot = SideNearest(guard.DoorOutPoint, 0.8f);
        guard.RequestCarCheck(transform, spot, () => done = true, mood);
        while (!done && t < 240f) { t += Time.deltaTime; yield return null; }
        if (!done) guard.CancelCarCheck(transform);
    }

    private static readonly List<EmployeeCar> s_all = new();
    private static int s_humanAgent = -2;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_all.Clear(); s_humanAgent = -2; }

    public static IReadOnlyList<EmployeeCar> All => s_all;

    public Mode State { get; private set; } = Mode.Arriving;
    public EmployeeIdentity Owner { get; private set; }
    public ParkingStall Stall { get; private set; }
    public Color Paint { get; private set; }

    private MaterialPropertyBlock _mpb;
    private float _speed;
    private float _blockedFor;

    private void OnEnable() { if (!s_all.Contains(this)) s_all.Add(this); }
    private void OnDisable() { s_all.Remove(this); ReleaseStall(); }

    // ── setup ────────────────────────────────────────────────────────────────────────────────────────

    public void Setup(EmployeeIdentity owner, Color paint)
    {
        Owner = owner;
        // The paint multiplies the whole car texture, glass and tyres included, so a real black turned the car into a solid blob (Tad,
        // 2026-12-14). Never go darker than a deep charcoal: the windows and wheels then still read.
        float top = Mathf.Max(paint.r, Mathf.Max(paint.g, paint.b));
        if (top < MinPaint) { float k = MinPaint / Mathf.Max(0.01f, top); paint = new Color(Mathf.Min(1f, paint.r * k), Mathf.Min(1f, paint.g * k), Mathf.Min(1f, paint.b * k), paint.a); }
        Paint = paint;
        _mpb = new MaterialPropertyBlock();
        _mpb.SetColor("_BaseColor", paint);
        _mpb.SetColor("_Color", paint);
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (r != null) r.SetPropertyBlock(_mpb);
        if (owner != null && owner.Record != null) name = $"Car_{owner.Record.employeeName}";
    }

    public static int HumanAgent
    {
        get
        {
            if (s_humanAgent != -2) return s_humanAgent;
            s_humanAgent = 0;
            for (int i = 0; i < NavMesh.GetSettingsCount(); i++)
            {
                int id = NavMesh.GetSettingsByIndex(i).agentTypeID;
                if (NavMesh.GetSettingsNameFromID(id) == "Human") { s_humanAgent = id; break; }
            }
            return s_humanAgent;
        }
    }

    /// <summary>A car restored from a save: sits in its bay, already parked, no driving.</summary>
    public void PlaceParked(ParkingStall stall, Vector3 pos, Quaternion rot)
    {
        transform.SetPositionAndRotation(pos, rot);
        Stall = stall;
        if (stall != null) stall.Occupant = this;
        State = Mode.Parked;
        _speed = 0f;
    }

    // ── arriving ─────────────────────────────────────────────────────────────────────────────────────

    // ── where it is in its trip (saved with the game, 2026-12-15) ───────────────────────────────────
    /// <summary>The step of the trip the car is on. Saved, so a loaded game picks the trip up at the same step.</summary>
    public enum Step { ToGate, AtGate, ThroughGate, ToStall, DropOff, BackingOut, ToExit }
    public Step Stage { get; private set; }

    // the leg being driven right now, so the rest of it can be saved and driven after a load
    private List<Vector3> _legPts;
    private float[] _legCum;
    private float _legS;
    private int _legCreep = int.MaxValue;

    /// <summary>What is left of the leg being driven: the car's position, then the points still ahead. Null between legs.</summary>
    public List<Vector3> RemainingLeg(out int creepFrom)
    {
        creepFrom = int.MaxValue;
        if (_legPts == null || _legCum == null || _legPts.Count < 2) return null;
        int seg = 0;
        while (seg < _legPts.Count - 2 && _legS >= _legCum[seg + 1]) seg++;
        var rest = new List<Vector3> { transform.position };
        for (int i = seg + 1; i < _legPts.Count; i++) rest.Add(_legPts[i]);
        if (_legCreep != int.MaxValue) creepFrom = Mathf.Max(0, _legCreep - seg);
        return rest;
    }

    /// <summary>Drive in, park (or drop the driver at the lot entrance). <paramref name="onOut"/> gets the spot where the driver steps out.</summary>
    public IEnumerator Arrive(Yard y, Action<Vector3> onOut)
    {
        transform.SetPositionAndRotation(y.spawn, y.spawnRot);
        return ArriveFrom(y, onOut, Step.ToGate, null, int.MaxValue, null);
    }

    /// <summary>The arrival, starting at <paramref name="from"/>. A car loaded from a save resumes here with the rest of the leg it was driving
    /// (<paramref name="leg"/>, may be null) and the bay it was heading for.</summary>
    public IEnumerator ArriveFrom(Yard y, Action<Vector3> onOut, Step from, List<Vector3> leg, int legCreep, ParkingStall towardStall)
    {
        State = Mode.Arriving;

        // 1. up to the gate and stop, like a truck
        if (from <= Step.ToGate)
        {
            Stage = Step.ToGate;
            yield return Drive(leg ?? new List<Vector3> { transform.position, y.gateStop }, true);
            leg = null;
        }
        if (from <= Step.AtGate)
        {
            Stage = Step.AtGate;
            yield return Wait(0.6f);
            yield return GateCheckOut(ArrivalMood());      // the guard walks out, leans in to look, stands up and salutes / waves them in
            if (y.arm != null) y.arm.RaiseArm();
            yield return Wait(1.4f);
        }

        // 2. through the gate (drive-through leg, no stop), arm drops behind it
        if (from <= Step.ThroughGate)
        {
            Stage = Step.ThroughGate;
            if (from == Step.ThroughGate && y.arm != null) y.arm.RaiseArm();   // resumed mid-gate: the arm is up again
            yield return Drive(leg ?? new List<Vector3> { transform.position, y.enterNoTurn }, false);
            leg = null;
            if (y.arm != null) y.arm.LowerArm();
        }

        // 3. nearest free bay we can actually reach (a resumed car keeps the rest of its route into the bay it had)
        List<Vector3> route = null; int creepFrom = int.MaxValue; ParkingStall stall = null;
        if (from == Step.ToStall && leg != null && towardStall != null && (towardStall.IsFree || towardStall.Occupant == this))
        {
            stall = towardStall; route = leg; creepFrom = legCreep;
        }
        else if (from != Step.DropOff)
        {
            var tried = new HashSet<ParkingStall>();
            while ((stall = ParkingStall.FindFree(transform.position, tried)) != null)
            {
                route = PlanPark(stall, out creepFrom);
                if (route != null) break;
                tried.Add(stall);
                stall = null;
            }
        }

        if (stall == null)
        {
            // Lot full (or no lot at all): stop at the lot entrance, the driver walks in, the car disappears.
            Stage = Step.DropOff;
            yield return Drive(new List<Vector3> { transform.position, transform.position + transform.forward * 2.5f }, true);
            onOut?.Invoke(DoorPoint());
            yield return Wait(1.0f);
            Vanish();
            yield break;
        }

        Stage = Step.ToStall;
        Stall = stall; stall.Occupant = this;
        yield return Drive(route, true, creepFrom);
        // lined up in the middle of the bay
        transform.rotation = Quaternion.LookRotation(stall.Forward, Vector3.up);
        State = Mode.Parked;
        _speed = 0f;
        yield return Wait(0.6f);
        onOut?.Invoke(DoorPoint());
    }

    /// <summary>Quarter-turn arc from the lane into the bay: the lane runs past the bay's open end, the car swings 90 degrees about a
    /// circle of radius <see cref="TurnRadius"/>, and then rolls straight to the bay's middle.</summary>
    private List<Vector3> PlanPark(ParkingStall stall, out int creepFrom)
    {
        creepFrom = int.MaxValue;
        Vector3 f = stall.Forward, lat = stall.Lateral, mouth = stall.Mouth, centre = stall.Center;
        Vector3 toCar = transform.position - mouth; toCar.y = 0f;
        float side = Vector3.Dot(lat, toCar) >= 0f ? 1f : -1f;
        Vector3 d = -lat * side;                    // lane direction: toward the bay's centre line, along the lane
        float R = TurnRadius;
        Vector3 arcCentre = mouth - d * R;
        Vector3 start = arcCentre - f * R;          // where the swing begins (lane level)
        Vector3 laneIn = start - d * 5f;            // a straight run-in so the car arrives lined up with the lane
        float y = stall.Center.y;

        var nav = NavPath(transform.position, laneIn);
        if (nav == null) return null;

        var route = Smooth(nav);
        laneIn.y = y; start.y = y;
        route.Add(laneIn);
        creepFrom = route.Count - 1;
        route.Add(start);
        const int steps = 14;
        for (int i = 1; i <= steps; i++)
        {
            float t = (Mathf.PI * 0.5f) * i / steps;
            var p = arcCentre + R * (-f * Mathf.Cos(t) + d * Mathf.Sin(t));
            p.y = y;
            route.Add(p);
        }
        mouth.y = y; centre.y = y;
        route.Add(centre);
        return route;
    }

    // ── leaving ──────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Reverse out of the bay, turn round at the apron and drive out the exit gate.</summary>
    public IEnumerator Leave(Yard y) => LeaveFrom(y, Step.BackingOut, null);

    /// <summary>The way out, starting at <paramref name="from"/> (BackingOut or ToExit); a loaded car resumes with the rest of its leg.</summary>
    /// <param name="atGate">Optional scene played with the car stopped at the gate on the way out (a fired employee getting out to
    /// make a rude gesture at the guard, 2026-12-16). Only on a fresh leave, not on a trip resumed from a save.</param>
    public IEnumerator LeaveFrom(Yard y, Step from, List<Vector3> leg, Func<IEnumerator> atGate = null, Vector3? stopNear = null)
    {
        if (State == Mode.Gone) yield break;
        State = Mode.Leaving;

        if (from <= Step.BackingOut)
        {
            Stage = Step.BackingOut;
            if (leg != null) { yield return Drive(leg, true, 0, true); leg = null; }
            else if (Stall != null)
            {
                Vector3 f = Stall.Forward;
                Vector3 outPt = Stall.Mouth - f * 3.5f; outPt.y = transform.position.y;
                yield return Drive(new List<Vector3> { transform.position, outPt }, true, 0, true);   // backing out
            }
            ReleaseStall();
        }

        Stage = Step.ToExit;
        if (leg != null && leg.Count >= 2)
        {
            // resumed on the road out: drive the rest of it
            yield return Drive(leg, false);
        }
        else
        {
            // turn round on the spot (a pivot turn) to face the way out
            var target = y.hasLeave ? y.leaveNoTurn : (y.hasExit ? y.exit : transform.position + transform.forward * 20f);
            var path = NavPath(transform.position, target);
            var route = path != null ? Smooth(path) : new List<Vector3> { transform.position, target };
            if (route.Count >= 2)
            {
                Vector3 dir = route[Mathf.Min(2, route.Count - 1)] - transform.position; dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f) yield return Spin(Quaternion.LookRotation(dir.normalized, Vector3.up).eulerAngles.y);
            }
            if (atGate == null && route.Count >= 2) atGate = GateCheckOut;   // every car stops at the gate on the way out
            bool scene = atGate != null && route.Count >= 2;
            if (scene)
            {
                // stop at the point of the way out nearest the guard (beside the gate), play the scene, then drive on
                // The road out to the gate lies BEYOND leaveNoTurn (the second drive below), so a stop "near the gate arm" must be
                // searched on the whole way out. On the lot part alone the nearest point was always the lot (2026-12-16).
                var whole = new List<Vector3>(route);
                if (y.hasLeave && y.hasExit) whole.Add(y.exit);
                SplitAtNearest(whole, stopNear ?? (y.hasLeave ? y.leaveNoTurn : route[route.Count - 1]), out var first, out var rest);
                BackUpCut(first, rest, GateStopShortOfArm);
                if (first.Count >= 2) yield return Drive(first, true);
                _speed = 0f;
                yield return atGate();
                if (y.exitArm != null) { y.exitArm.RaiseArm(); yield return Wait(1.3f); }   // wait for the arm to go up
                if (rest.Count >= 2) yield return Drive(rest, !y.hasExit && !y.hasLeave);
            }
            else if (route.Count >= 2)
            {
                yield return Drive(route, !y.hasExit && !y.hasLeave);
            }
        }

        if (y.hasLeave && y.hasExit && (transform.position - y.exit).sqrMagnitude > 1f)
            yield return Drive(new List<Vector3> { transform.position, y.exit }, false);
        if (y.exitArm != null) y.exitArm.LowerArm();
        Vanish();
    }

    /// <summary>How far SHORT of the exit arm the car stops at the gate (metres along its road): Mr Savage's green X, 2026-12-16.</summary>
    public static float GateStopShortOfArm = 6f;

    /// <summary>Moves the cut between <paramref name="first"/> and <paramref name="rest"/> back along the road by <paramref name="meters"/>.</summary>
    private static void BackUpCut(List<Vector3> first, List<Vector3> rest, float meters)
    {
        while (meters > 0.01f && first.Count >= 2)
        {
            Vector3 b = first[first.Count - 1], a = first[first.Count - 2];
            float seg = (b - a).magnitude;
            if (seg > meters)
            {
                Vector3 p = b - (b - a).normalized * meters;
                first[first.Count - 1] = p;
                rest.Insert(0, p);
                return;
            }
            if (first.Count == 2) return;       // keep at least one segment to drive
            meters -= seg;
            first.RemoveAt(first.Count - 1);
            rest.Insert(0, a);
        }
    }

    /// <summary>Cuts a polyline at its point nearest <paramref name="near"/> (on any segment): the part up to it and the part after.</summary>
    private static void SplitAtNearest(List<Vector3> pts, Vector3 near, out List<Vector3> first, out List<Vector3> rest)
    {
        int bestSeg = 0; float bestT = 0f, bestD = float.MaxValue;
        for (int i = 0; i + 1 < pts.Count; i++)
        {
            Vector3 a = pts[i], b = pts[i + 1], ab = b - a; ab.y = 0f;
            Vector3 an = near - a; an.y = 0f;
            float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(an, ab) / ab.sqrMagnitude) : 0f;
            Vector3 p = a + (b - a) * t;
            float d = (new Vector2(p.x - near.x, p.z - near.z)).sqrMagnitude;
            if (d < bestD) { bestD = d; bestSeg = i; bestT = t; }
        }
        Vector3 cut = Vector3.Lerp(pts[bestSeg], pts[bestSeg + 1], bestT);
        first = new List<Vector3>();
        for (int i = 0; i <= bestSeg; i++) first.Add(pts[i]);
        if ((first[first.Count - 1] - cut).sqrMagnitude > 0.01f) first.Add(cut);
        rest = new List<Vector3> { cut };
        for (int i = bestSeg + 1; i < pts.Count; i++) if ((pts[i] - rest[rest.Count - 1]).sqrMagnitude > 0.01f) rest.Add(pts[i]);
    }

    /// <summary>A car loaded from a save mid-trip: put it where it was, in the state it was in (the caller then resumes the trip).</summary>
    public void PlaceMoving(Mode mode, Step stage, ParkingStall stall, Vector3 pos, Quaternion rot)
    {
        transform.SetPositionAndRotation(pos, rot);
        State = mode; Stage = stage; _speed = 0f;
        if (stall != null && stall.IsFree) { Stall = stall; stall.Occupant = this; }
    }

    // ── driving ──────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Rolls the car's centre along the polyline. <paramref name="reverse"/> backs along it with the heading held.</summary>
    private IEnumerator Drive(List<Vector3> pts, bool stopAtEnd, int creepFrom = int.MaxValue, bool reverse = false)
    {
        if (pts == null || pts.Count < 2) yield break;
        var cum = new float[pts.Count];
        for (int i = 1; i < pts.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(pts[i - 1], pts[i]);
        float total = cum[cum.Length - 1];
        if (total < 0.05f) yield break;

        float s = 0f;
        _legPts = pts; _legCum = cum; _legS = 0f; _legCreep = creepFrom;
        float yaw = transform.eulerAngles.y;
        int seg = 0;
        while (s < total - 0.02f)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) { yield return null; continue; }

            while (seg < pts.Count - 2 && s >= cum[seg + 1]) seg++;
            Vector3 tan = pts[seg + 1] - pts[seg]; tan.y = 0f;
            tan = tan.sqrMagnitude > 0.0001f ? tan.normalized : transform.forward;

            float vmax = seg >= creepFrom || reverse ? (reverse ? 2.2f : Creep) : Cruise;
            float remaining = total - s;
            if (stopAtEnd) vmax = Mathf.Min(vmax, Mathf.Sqrt(2f * Brake * remaining) + 0.35f);

            // ease off for a bend coming up
            if (!reverse)
            {
                Vector3 ahead = Along(pts, cum, Mathf.Min(total, s + 4f)); Vector3 here = Along(pts, cum, s);
                Vector3 aheadDir = ahead - here; aheadDir.y = 0f;
                if (aheadDir.sqrMagnitude > 0.01f)
                {
                    float bend = Vector3.Angle(transform.forward, aheadDir);
                    vmax = Mathf.Min(vmax, Mathf.Lerp(vmax, 2.4f, Mathf.InverseLerp(20f, 80f, bend)));
                }
            }

            if (VehicleAhead(reverse ? -tan : tan)) { _blockedFor += dt; if (_blockedFor < 25f) vmax = 0f; }
            else _blockedFor = 0f;

            _speed = Mathf.MoveTowards(_speed, vmax, (vmax > _speed ? Accel : Brake * 1.4f) * dt);
            s = Mathf.Min(total, s + _speed * dt);
            _legS = s;

            Vector3 pos = Along(pts, cum, s);
            if (!reverse)
            {
                Vector3 look = Along(pts, cum, Mathf.Min(total, s + 0.8f)) - pos; look.y = 0f;
                if (look.sqrMagnitude > 0.0004f)
                    yaw = Mathf.MoveTowardsAngle(yaw, Quaternion.LookRotation(look.normalized, Vector3.up).eulerAngles.y, 160f * dt);
            }
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            yield return null;
        }
        transform.position = pts[pts.Count - 1];
        if (stopAtEnd) _speed = 0f;
        _legPts = null; _legCum = null;
    }

    private IEnumerator Spin(float targetYaw)
    {
        float yaw = transform.eulerAngles.y;
        while (Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw)) > 4f)
        {
            yaw = Mathf.MoveTowardsAngle(yaw, targetYaw, 85f * Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            yield return null;
        }
    }

    private static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
    }

    private static Vector3 Along(List<Vector3> pts, float[] cum, float s)
    {
        for (int i = 1; i < pts.Count; i++)
        {
            if (s <= cum[i] || i == pts.Count - 1)
            {
                float len = cum[i] - cum[i - 1];
                float t = len > 0.0001f ? Mathf.Clamp01((s - cum[i - 1]) / len) : 1f;
                return Vector3.Lerp(pts[i - 1], pts[i], t);
            }
        }
        return pts[pts.Count - 1];
    }

    /// <summary>Another car or a truck in front, close, and in our lane: wait behind it.</summary>
    private bool VehicleAhead(Vector3 dir)
    {
        float reach = 6.5f + _speed * 0.9f;   // centre to centre: ~2 m of clear road behind the car in front (was 3.2: they overlapped)
        Vector3 me = transform.position;
        foreach (var c in s_all)
        {
            if (c == null || c == this || c.State == Mode.Parked || c.State == Mode.Gone) continue;
            if (InCone(me, dir, c.transform.position, reach, 2.1f)) return true;
        }
        foreach (var t in EmployeeCarService.Trucks)
        {
            if (t == null) continue;
            if (InCone(me, dir, t.position, reach + 5f, 3.4f)) return true;
        }
        return false;
    }

    private static bool InCone(Vector3 me, Vector3 dir, Vector3 other, float reach, float halfWidth)
    {
        Vector3 v = other - me; v.y = 0f;
        float fwd = Vector3.Dot(v, dir);
        if (fwd < 0.2f || fwd > reach) return false;
        float lat = (v - dir * fwd).magnitude;
        return lat < halfWidth;
    }

    // ── paths ────────────────────────────────────────────────────────────────────────────────────────

    private static List<Vector3> NavPath(Vector3 from, Vector3 to)
    {
        var filter = new NavMeshQueryFilter { agentTypeID = HumanAgent, areaMask = NavMesh.AllAreas };
        if (!NavMesh.SamplePosition(from, out var a, 6f, filter)) return null;
        if (!NavMesh.SamplePosition(to, out var b, 6f, filter)) return null;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(a.position, b.position, filter, path) || path.status != NavMeshPathStatus.PathComplete) return null;
        var list = new List<Vector3> { from };
        foreach (var c in path.corners) list.Add(c);
        return list;
    }

    /// <summary>Two rounds of corner cutting so the car sweeps round bends instead of turning on a point.</summary>
    private static List<Vector3> Smooth(List<Vector3> pts)
    {
        var cur = pts;
        for (int pass = 0; pass < 2 && cur.Count > 2; pass++)
        {
            var next = new List<Vector3> { cur[0] };
            for (int i = 0; i < cur.Count - 1; i++)
            {
                next.Add(Vector3.Lerp(cur[i], cur[i + 1], 0.25f));
                next.Add(Vector3.Lerp(cur[i], cur[i + 1], 0.75f));
            }
            next.Add(cur[cur.Count - 1]);
            cur = next;
        }
        return cur;
    }

    // ── helpers ──────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Where the driver steps out / walks to: just beside the driver's door.</summary>
    /// <summary>A point beside the DRIVER'S door (the car's left, facing forward), <paramref name="outFromBody"/> metres out from the body.
    /// Exact, no NavMesh search: the fired employee's spot (1.0) and the guard's spots (0.45 to lean in, 3.0 to wave) at the gate.</summary>
    public Vector3 SideNearest(Vector3 target, float outFromBody)
    {
        Vector3 l = DriverSidePoint(outFromBody);
        Vector3 r = transform.position + transform.right * (CarWidth * 0.5f + outFromBody); r.y = transform.position.y;
        return (l - target).sqrMagnitude <= (r - target).sqrMagnitude ? l : r;
    }

    public Vector3 DriverSidePoint(float outFromBody)
    {
        Vector3 p = transform.position - transform.right * (CarWidth * 0.5f + outFromBody);
        p.y = transform.position.y;
        return p;
    }

    public Vector3 DoorPoint()
    {
        var filter = new NavMeshQueryFilter { agentTypeID = HumanAgent, areaMask = NavMesh.AllAreas };
        float side = CarWidth * 0.5f + 0.9f;
        // The driver's side first (the LEFT, facing forward), then the other side; a spot only counts if the walkable mesh really is there.
        Vector3[] tries =
        {
            transform.position - transform.right * side,
            transform.position + transform.right * side,
            transform.position - transform.forward * (side + 1.5f),
            transform.position + transform.forward * (side + 1.5f),
        };
        foreach (var p in tries)
            if (NavMesh.SamplePosition(p, out var near, 0.8f, filter) && Mathf.Abs(near.position.y - transform.position.y) < 1.2f) return near.position;
        // Nothing right beside the car: the nearest walkable point at all (the car drove here on the mesh, so the lane is close).
        if (NavMesh.SamplePosition(transform.position, out var any, 8f, filter)) return any.position;
        return transform.position;
    }

    private void ReleaseStall()
    {
        if (Stall != null && Stall.Occupant == this) Stall.Occupant = null;
        Stall = null;
    }

    public void Vanish()
    {
        State = Mode.Gone;
        ReleaseStall();
        EmployeeCarService.Forget(this);
        Destroy(gameObject);
    }
}
