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
        // A leaving car with other cars waiting for the gate behind it gives up on him sooner (60 s): one busy guard must not hold the crew.
        Vector3 spot = SideNearest(guard.DoorOutPoint, 0.8f);
        guard.RequestCarCheck(transform, spot, () => done = true, mood);
        while (!done && t < (mood == GuardController.CarMood.Leaving && s_gateQueue.Count > 0 ? 60f : 240f)) { t += Time.deltaTime; yield return null; }
        if (!done) guard.CancelCarCheck(transform);
    }

    private static readonly List<EmployeeCar> s_all = new();
    private static int s_humanAgent = -2;

    // ── taking turns at the exit gate (2026-12-20) ───────────────────────────────────────────────────
    // Two cars set off at shift end, both drove to the same merge point (where the lot meets the exit road), each saw the other
    // "ahead" in its cone and both stopped: a mutual block, broken only by the 25 s give-up, after which both rolled on together,
    // stopped on the SAME gate stop and queued for the guard on top of each other; every car behind waited on them.
    // Now ONE leaving car at a time owns the stretch from its hold point (MergeHoldBack before the merge) through the exit arm.
    /// <summary>Off = the old behaviour (no turns, no tie-break): for A/B tests only.</summary>
    public static bool TakeTurnsAtGate = true;
    /// <summary>Metres before the merge point where a leaving car waits for its turn.</summary>
    public static float MergeHoldBack = 9f;
    /// <summary>Longest one car may own the gate (game-scaled seconds) before the next one is let go anyway.</summary>
    public static float MergeTurnMaxSeconds = 120f;
    private static EmployeeCar s_gateOwner;
    private static float s_gateOwnedSince;
    private static readonly List<EmployeeCar> s_gateQueue = new();
    private static EmployeeCar s_armRaisedBy;
    private static Vector3 s_gatePoint;   // where leaving cars stop for the guard (near the exit arm)
    private static int s_tickets;
    /// <summary>Counters for tests: turns waited for, mutual blocks settled by the tie-break, turns taken back from a stuck car.</summary>
    public static int MergeWaits, TieBreaks, TurnTimeouts;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_all.Clear(); s_humanAgent = -2;
        s_gateOwner = null; s_gateQueue.Clear(); s_armRaisedBy = null; s_tickets = 0;
        MergeWaits = TieBreaks = TurnTimeouts = 0;
    }

    /// <summary>The leaving car that owns the merge + gate right now (null = free).</summary>
    public static EmployeeCar GateOwner => s_gateOwner;
    public static int GateQueueLength => s_gateQueue.Count;

    private int _ticket;              // trip order: on a mutual block the older trip goes first
    private bool _moving;             // inside Drive, rolling (or about to)
    private Vector3 _moveDir;         // the way it is travelling (backwards when reversing)
    private bool _waitingForGate;     // stopped at its hold point, waiting for its turn

    public static IReadOnlyList<EmployeeCar> All => s_all;

    public Mode State { get; private set; } = Mode.Arriving;
    public EmployeeIdentity Owner { get; private set; }
    public ParkingStall Stall { get; private set; }
    public Color Paint { get; private set; }

    private MaterialPropertyBlock _mpb;
    private float _speed;
    private float _cruise = Cruise;
    /// <summary>Metres per second right now (the ambulance turns its wheels by it).</summary>
    public float Speed => _speed;
    private float _blockedFor;

    private void OnEnable() { if (!s_all.Contains(this)) s_all.Add(this); AddNavBlock(); }

    /// <summary>The NavMesh bake leaves cars out now (2026-12-20: a car baked in left a walkable island on its roof that outlived it), so a
    /// standing car blocks people with a carving box fitted to its body instead; it opens again while the car drives.</summary>
    private void AddNavBlock()
    {
        if (GetComponent<NavMeshObstacle>() != null) return;
        Bounds local = default; bool any = false;
        var toLocal = transform.worldToLocalMatrix;
        foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds;
            var m = toLocal * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(c);
                if (!any) { local = new Bounds(p, Vector3.zero); any = true; } else local.Encapsulate(p);
            }
        }
        if (!any) return;
        var ob = gameObject.AddComponent<NavMeshObstacle>();
        ob.shape = NavMeshObstacleShape.Box;
        ob.center = local.center;
        ob.size = local.size;
        ob.carving = true;
        ob.carveOnlyStationary = true;
    }
    private void OnDisable() { s_all.Remove(this); ReleaseStall(); LeaveGateTurn(); }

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
        _ticket = ++s_tickets;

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
        _ticket = ++s_tickets;
        s_gatePoint = stopNear ?? (y.exitArm != null ? y.exitArm.transform.position : (y.hasExit ? y.exit : y.gateStop));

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
            // resumed on the road out: drive the rest of it (its turn at the gate first)
            yield return WaitForGateTurn();
            yield return Drive(leg, false);
        }
        else
        {
            // turn round on the spot (a pivot turn) to face the way out
            var target = y.hasLeave ? y.leaveNoTurn : (y.hasExit ? y.exit : transform.position + transform.forward * 20f);
            // Reloaded from a save already on the exit road, past the merge (between legs, e.g. stopped at the gate): carry on to the exit.
            // It used to plan back to the merge point, turn round and drive against the cars behind it (2026-12-20).
            bool pastMerge = false;
            if (from == Step.ToExit && y.hasLeave && y.hasExit)
            {
                Vector3 road = y.exit - y.leaveNoTurn; road.y = 0f;
                Vector3 me = transform.position - y.leaveNoTurn; me.y = 0f;
                if (road.sqrMagnitude > 1f && Vector3.Dot(me, road.normalized) > 1f) { pastMerge = true; target = y.exit; }
            }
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
                if (y.hasLeave && y.hasExit && !pastMerge) whole.Add(y.exit);
                // a car reloaded from a save has no stopNear: it stops at the same place as the others (s_gatePoint, by the exit arm)
                SplitAtNearest(whole, stopNear ?? s_gatePoint, out var first, out var rest);
                BackUpCut(first, rest, GateStopShortOfArm);

                // Wait for the turn at the gate at the hold point: MergeHoldBack before the merge (where the lot meets the exit road),
                // then own the stretch through the exit arm alone (2026-12-20).
                List<Vector3> approach = null, toGate = first;
                if (TakeTurnsAtGate && first.Count >= 2)
                {
                    Vector3 merge = y.hasLeave ? y.leaveNoTurn : first[first.Count - 1];
                    SplitAtNearest(first, merge, out var a, out var b);
                    float back = MergeHoldBack;
                    if (Length(a) > back + 0.5f) { CutBackFromEnd(a, b, back); approach = a; toGate = b; }
                    else { approach = null; toGate = first; }   // already within the hold distance: wait right here
                }
                if (approach != null && approach.Count >= 2) yield return Drive(approach, true);
                yield return WaitForGateTurn();
                if (toGate.Count >= 2) yield return Drive(toGate, true);
                _speed = 0f;
                yield return atGate();
                if (y.exitArm != null) { y.exitArm.RaiseArm(); s_armRaisedBy = this; yield return Wait(1.3f); }   // wait for the arm to go up
                // The turn passes to the next car once this one is past the arm (the gate stop is GateStopShortOfArm before it).
                float releaseAt = GateStopShortOfArm + 3f;
                if (rest.Count >= 2) yield return Drive(rest, !y.hasExit && !y.hasLeave, int.MaxValue, false, s => { if (s >= releaseAt) LeaveGateTurn(); });
                LeaveGateTurn();
            }
            else if (route.Count >= 2)
            {
                yield return Drive(route, !y.hasExit && !y.hasLeave);
            }
        }

        if (y.hasLeave && y.hasExit && (transform.position - y.exit).sqrMagnitude > 1f)
            yield return Drive(new List<Vector3> { transform.position, y.exit }, false);
        LeaveGateTurn();
        // Only the car that raised the arm drops it: the next car may already have it up and be driving under it.
        if (y.exitArm != null && (s_armRaisedBy == null || s_armRaisedBy == this)) { y.exitArm.LowerArm(); s_armRaisedBy = null; }
        Vanish();
    }

    // ── the ambulance (2026-12-22) ───────────────────────────────────────────────────────────────────

    public const float EmergencyCruise = 10f;
    private const float EmergencyStopShort = 4.5f;   // metres kept clear between the ambulance and the building

    /// <summary>In through the gate without a stop for the guard, up to the building where people walk in to <paramref name="patient"/>,
    /// <paramref name="onScene"/>, then out by the exit gate, taking its turn there like every car.</summary>
    public IEnumerator EmergencyRun(Yard y, Vector3 patient, Func<IEnumerator> onScene)
    {
        transform.SetPositionAndRotation(y.spawn, y.spawnRot);
        State = Mode.Arriving;
        _ticket = ++s_tickets;
        _cruise = EmergencyCruise;
        Stage = Step.ToGate;
        yield return Drive(new List<Vector3> { transform.position, y.gateStop }, true);
        Stage = Step.ThroughGate;
        if (y.arm != null) y.arm.RaiseArm();
        yield return Wait(1.2f);
        yield return Drive(new List<Vector3> { transform.position, y.enterNoTurn }, false);
        if (y.arm != null) y.arm.LowerArm();
        Stage = Step.DropOff;
        var route = PlanEmergency(patient);
        if (route != null) yield return Drive(route, true);
        _speed = 0f;
        yield return onScene();
        _cruise = Cruise;
        // the scene hook with nothing in it: no guard check on the way out
        yield return LeaveFrom(y, Step.BackingOut, null, () => Wait(0.2f));
    }

    /// <summary>The way people walk in to <paramref name="patient"/>, cut off where the open yard ends. Null = no way, or already there.</summary>
    private List<Vector3> PlanEmergency(Vector3 patient)
    {
        var filter = new NavMeshQueryFilter { agentTypeID = HumanAgent, areaMask = NavMesh.AllAreas };
        if (!SampleAtLevel(transform.position, filter, out var a) || !NavMesh.SamplePosition(patient, out var b, 2f, filter)) return null;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(a.position, b.position, filter, path) || path.corners.Length < 2) return null;

        var grid = SceneLookup.Grid;
        var open = new List<Vector3> { transform.position };
        bool blocked = false;
        for (int i = 1; i < path.corners.Length && !blocked; i++)
        {
            Vector3 p = path.corners[i - 1], q = path.corners[i];
            int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(p, q) / 0.5f));
            Vector3 last = p;
            for (int k = 1; k <= n; k++)
            {
                Vector3 c = Vector3.Lerp(p, q, k / (float)n);
                if (Mathf.Abs(c.y - a.position.y) > 0.35f || !OpenYard(grid, c)) { blocked = true; break; }
                last = c;
            }
            if ((last - open[open.Count - 1]).sqrMagnitude > 0.04f) open.Add(last);
        }
        float keep = Length(open) - EmergencyStopShort;
        if (keep < 2f) return null;
        CutBackFromEnd(open, new List<Vector3> { open[open.Count - 1] }, EmergencyStopShort);
        for (int i = 0; i < open.Count; i++) open[i] = new Vector3(open[i].x, transform.position.y, open[i].z);
        return Smooth(open);
    }

    /// <summary>Bare ground, paving or grounds: nothing a vehicle would hit.</summary>
    private static bool OpenYard(PlacementGrid grid, Vector3 p)
    {
        if (grid == null) return true;
        var cell = grid.WorldToCell(p);
        if (!grid.IsInsideGrid(cell)) return true;
        foreach (var o in grid.GetObjectsInCell(cell))
        {
            if (o.data == null || o.isBuffer) continue;
            if (o.data.category == "Parking") continue;
            if ((o.data.objName ?? "").StartsWith("Guard Shack")) continue;   // its squares cover the driveways; the walking route goes round the shack itself
            if (o.data.category == "Grounds" && !o.data.name.StartsWith("Foundation") && !(o.data.objName ?? "").StartsWith("Foundation")) continue;
            return false;
        }
        return true;
    }

    // ── the turn at the gate ─────────────────────────────────────────────────────────────────────────

    /// <summary>Stops here until this car owns the merge + gate. First come, first served. A car that has owned it for
    /// <see cref="MergeTurnMaxSeconds"/> loses it (warning), so one stuck car never holds the whole crew.</summary>
    private IEnumerator WaitForGateTurn()
    {
        if (!TakeTurnsAtGate || s_gateOwner == this) yield break;
        if (!s_gateQueue.Contains(this)) s_gateQueue.Add(this);
        bool waited = false;
        _speed = 0f;
        while (true)
        {
            CheckGateOwner();
            s_gateQueue.RemoveAll(c => c == null || c.State == Mode.Gone);
            if (s_gateOwner == null && NextInLine() == this) break;
            if (!waited) { waited = true; MergeWaits++; }
            _waitingForGate = true;
            yield return null;
        }
        _waitingForGate = false;
        s_gateQueue.Remove(this);
        s_gateOwner = this;
        s_gateOwnedSince = Time.time;
        if (waited) Debug.Log($"[EmployeeCar] {name}: its turn at the exit gate ({s_gateQueue.Count} still waiting).");
    }

    /// <summary>The waiting car nearest the gate goes next (fresh cars wait at hold points about the same distance away, so it is
    /// first come first served for them; a car reloaded from a save already on the exit road goes before the ones behind it).</summary>
    private static EmployeeCar NextInLine()
    {
        EmployeeCar best = null; float bestD = float.MaxValue;
        foreach (var c in s_gateQueue)
        {
            if (c == null) continue;
            Vector3 v = c.transform.position - s_gatePoint; v.y = 0f;
            float d = v.sqrMagnitude;
            if (d < bestD - 0.01f) { bestD = d; best = c; }
        }
        return best;
    }

    /// <summary>Frees the gate if this car owns it, and drops it from the waiting line.</summary>
    private void LeaveGateTurn()
    {
        _waitingForGate = false;
        s_gateQueue.Remove(this);
        if (s_gateOwner == this) s_gateOwner = null;
    }

    /// <summary>Recovery: an owner that is gone, or has held the gate too long, loses it.</summary>
    private static void CheckGateOwner()
    {
        if (s_gateOwner == null) return;
        if (!s_gateOwner || s_gateOwner.State == Mode.Gone || !s_gateOwner.isActiveAndEnabled) { s_gateOwner = null; return; }
        if (Time.time - s_gateOwnedSince > MergeTurnMaxSeconds)
        {
            TurnTimeouts++;
            Debug.LogWarning($"[EmployeeCar] {s_gateOwner.name} has held the exit gate for {Time.time - s_gateOwnedSince:F0} s - letting the next car go.");
            s_gateOwner = null;
        }
    }

    private static float Length(List<Vector3> pts)
    {
        float L = 0f;
        for (int i = 1; i < pts.Count; i++) L += Vector3.Distance(pts[i - 1], pts[i]);
        return L;
    }

    /// <summary>Moves the cut between <paramref name="first"/> and <paramref name="rest"/> back by <paramref name="meters"/>; the caller has
    /// checked that <paramref name="first"/> is longer than that.</summary>
    private static void CutBackFromEnd(List<Vector3> first, List<Vector3> rest, float meters)
    {
        while (meters > 0.01f && first.Count >= 2)
        {
            Vector3 b = first[first.Count - 1], a = first[first.Count - 2];
            float seg = (b - a).magnitude;
            if (seg > meters)
            {
                Vector3 p = b - (b - a).normalized * meters;
                first[first.Count - 1] = p;
                if ((rest[0] - p).sqrMagnitude > 0.0001f) rest.Insert(0, p);
                return;
            }
            meters -= seg;
            first.RemoveAt(first.Count - 1);
            if ((rest[0] - a).sqrMagnitude > 0.0001f) rest.Insert(0, a);
        }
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
    private IEnumerator Drive(List<Vector3> pts, bool stopAtEnd, int creepFrom = int.MaxValue, bool reverse = false, Action<float> progress = null)
    {
        _moving = true;
        try { yield return DriveInner(pts, stopAtEnd, creepFrom, reverse, progress); }
        finally { _moving = false; }
    }

    private IEnumerator DriveInner(List<Vector3> pts, bool stopAtEnd, int creepFrom, bool reverse, Action<float> progress)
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

            float vmax = seg >= creepFrom || reverse ? (reverse ? 2.2f : Creep) : _cruise;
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

            _moveDir = reverse ? -tan : tan;
            if (VehicleAhead(_moveDir))
            {
                _blockedFor += dt;
                if (_blockedFor < 25f) vmax = 0f;
                else if (_blockedFor - dt < 25f) Debug.LogWarning($"[EmployeeCar] {name}: blocked by another vehicle for 25 s at {transform.position} - driving on.");
            }
            else _blockedFor = 0f;

            _speed = Mathf.MoveTowards(_speed, vmax, (vmax > _speed ? Accel : Brake * 1.4f) * dt);
            s = Mathf.Min(total, s + _speed * dt);
            _legS = s;
            progress?.Invoke(s);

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
            if (!InCone(me, dir, c.transform.position, reach, 2.1f)) continue;
            if (TakeTurnsAtGate)
            {
                // The car whose turn it is at the gate never waits for one standing at its hold point (that one waits for it).
                if (s_gateOwner == this && c._waitingForGate) continue;
                // Both rolling and each sees the other ahead (two cars nosing into the same merge): the older trip goes, the newer waits.
                // Without this both stopped until the 25 s give-up, then drove on together.
                if (c._moving && c._ticket > _ticket
                    && InCone(c.transform.position, c._moveDir, me, 6.5f + c._speed * 0.9f, 2.1f))
                {
                    TieBreaks++;
                    continue;
                }
            }
            return true;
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
        if (!SampleAtLevel(from, filter, out var a)) return null;
        if (!SampleAtLevel(to, filter, out var b)) return null;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(a.position, b.position, filter, path) || path.status != NavMeshPathStatus.PathComplete) return null;
        var list = new List<Vector3> { from };
        foreach (var c in path.corners) list.Add(c);
        return list;
    }

    /// <summary>Nearest NavMesh point at the SAME level as <paramref name="p"/> (within 0.6 m height). A plain 6 m search snapped the exit
    /// waypoint onto a 1 m-high walkable plate on a parking tile (2026-12-20), the path came back partial, and every leaving car drove a
    /// straight line from its bay to one merge point instead of following the lanes.</summary>
    private static bool SampleAtLevel(Vector3 p, NavMeshQueryFilter filter, out NavMeshHit hit)
    {
        foreach (float r in new[] { 0.5f, 1f, 2f, 4f, 6f })
            if (NavMesh.SamplePosition(p, out hit, r, filter) && Mathf.Abs(hit.position.y - p.y) < 0.6f) return true;
        hit = default;
        return false;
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
