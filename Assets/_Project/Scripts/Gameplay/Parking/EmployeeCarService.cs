using System.Collections;
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs how employees get to and from work by car (Tad, 2026-12-10). <see cref="ShiftDutyService"/> asks it to bring someone in
/// (<see cref="TryArrive"/>) and to take them home (<see cref="TryGetParkedCar"/> / <see cref="Depart"/>). Returns false / null when
/// there is no gate or no car prefab, so the old walk-in / walk-out still works.
///
/// Cars wait their turn to enter: one car at a time leaves the yard spawn, and only while no truck is queued at the gate and none stands
/// near the spawn or the gate stop.
///
/// Each employee keeps ONE car colour for good (<see cref="EmployeeRecord.carColorHex"/>, picked the first time they drive in).
/// Every car is saved with the game (<see cref="CaptureCars"/> / <see cref="RestoreCars"/>, 2026-12-15): parked ones, ones driving in or
/// out (they carry on from the same spot and step of the trip), and drivers still queued to drive in.
/// </summary>
public class EmployeeCarService : MonoBehaviour
{
    private const string PrefabPath = "Prefabs/EmployeeCar";
    private const float ReleaseGapSeconds = 4f;
    private const float CarGiveUpSeconds = 240f;

    private static EmployeeCarService s_instance;
    private static GameObject s_prefab;
    private static readonly List<Transform> s_trucks = new();
    private static readonly Queue<Request> s_queue = new();
    private static readonly Dictionary<string, EmployeeCar> s_cars = new();
    private static readonly Dictionary<EmployeeCar, Pending> s_pending = new();

    private struct Request { public EmployeeIdentity who; public Action<Vector3> onOut; }
    private struct Pending { public Action<Vector3> onOut; public float since; }

    private TruckYardManager _yard;
    private float _yardSearchAt, _truckRefreshAt, _nextRelease;

    /// <summary>Truck transforms, refreshed twice a second: what cars must keep clear of.</summary>
    public static IReadOnlyList<Transform> Trucks => s_trucks;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_instance = null; s_prefab = null;
        s_trucks.Clear(); s_queue.Clear(); s_cars.Clear(); s_pending.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("EmployeeCarService");
        DontDestroyOnLoad(go);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) =>
        {
            s_queue.Clear(); s_cars.Clear(); s_pending.Clear(); s_trucks.Clear();
            if (s_instance != null) s_instance._yard = null;
        };
        s_instance = go.AddComponent<EmployeeCarService>();
    }

    private void OnDestroy() { if (s_instance == this) s_instance = null; }

    // ── API for ShiftDutyService ─────────────────────────────────────────────────────────────────────

    /// <summary>Queues a car to bring this employee in. <paramref name="onOut"/> fires with the spot where they step out.
    /// False = no yard / car prefab: the caller walks them in the old way.</summary>
    public static bool TryArrive(EmployeeIdentity e, Action<Vector3> onOut)
    {
        if (s_instance == null || e == null || e.Record == null || onOut == null) return false;
        if (LoadPrefab() == null) return false;
        if (!s_instance.TryYard(out _)) return false;
        s_queue.Enqueue(new Request { who = e, onOut = onOut });
        return true;
    }

    /// <summary>This employee's car, if it is parked in the lot right now.</summary>
    public static bool TryGetParkedCar(EmployeeIdentity e, out EmployeeCar car)
    {
        car = null;
        if (e == null || e.Record == null || string.IsNullOrEmpty(e.Record.employeeGuid)) return false;
        return s_cars.TryGetValue(e.Record.employeeGuid, out car) && car != null && car.State == EmployeeCar.Mode.Parked;
    }

    /// <summary>True while this employee is still OFF the property on the way in: waiting at home for their turn to drive, or in a
    /// car that has not yet gone through the truck gate (on the road or stopped at the gate). The Roster (key 3) uses it.</summary>
    public static bool NotThroughGateYet(EmployeeIdentity e)
    {
        if (e == null || e.Record == null) return false;
        foreach (var q in s_queue) if (q.who == e) return true;
        if (!string.IsNullOrEmpty(e.Record.employeeGuid) && s_cars.TryGetValue(e.Record.employeeGuid, out var car) && car != null
            && car.State == EmployeeCar.Mode.Arriving && car.Stage < EmployeeCar.Step.ThroughGate) return true;
        return false;
    }

    /// <summary>Like <see cref="Depart"/>, but the car stops at the gate on the way out and plays <paramref name="atGate"/> there
    /// before leaving the property. False = no parked car or no yard.</summary>
    public static bool DepartWithGateScene(EmployeeIdentity e, Func<EmployeeCar, IEnumerator> atGate)
    {
        if (!TryGetParkedCar(e, out var car) || s_instance == null) return false;
        if (!s_instance.TryYard(out var yard)) return false;
        car.StartCoroutine(car.LeaveFrom(yard, EmployeeCar.Step.BackingOut, null, atGate == null ? null : () => atGate(car), GateStopNear(yard)));
        return true;
    }

    /// <summary>Where every car stops at the gate on the way out (Mr Savage's green X): the road point nearest the exit arm, backed up
    /// <see cref="EmployeeCar.GateStopShortOfArm"/> by the car. Same for the going-home cars and the fired ones.</summary>
    private static Vector3 GateStopNear(EmployeeCar.Yard yard)
    {
        var guard = GuardController.ForCars;
        if (yard.exitArm != null) return yard.exitArm.transform.position;
        if (yard.arm != null) return yard.arm.transform.position;
        if (guard != null && guard.gameObject.activeInHierarchy) return guard.transform.position;
        if (s_instance._yard != null && s_instance._yard.GuardShackMain.HasValue) return s_instance._yard.GuardShackMain.Value;
        return yard.gateStop;
    }

    /// <summary>There is a yard with a gate to drive in through.</summary>
    public static bool HasYard => s_instance != null && s_instance.TryYard(out _);

    /// <summary>Sends an ambulance in if the road at the gate is clear right now (null = not yet: ask again).</summary>
    public static EmployeeCar TryDispatchAmbulance(GameObject prefab, Vector3 patient, Func<EmployeeCar, IEnumerator> onScene, string name = "Ambulance")
    {
        if (prefab == null || s_instance == null || !s_instance.TryYard(out var yard) || !s_instance.LaneClear(yard)) return null;
        var car = Instantiate(prefab, yard.spawn, yard.spawnRot).GetComponent<EmployeeCar>();
        car.name = name;
        car.StartCoroutine(car.EmergencyRun(yard, patient, () => onScene(car)));
        s_instance._nextRelease = Time.time + ReleaseGapSeconds;
        return car;
    }

    /// <summary>The yard's driving points, but only while the road at the gate is clear (the waste company's truck uses it).</summary>
    public static bool TryClearRoad(out EmployeeCar.Yard yard, out GameObject truckPrefab)
    {
        yard = default; truckPrefab = null;
        if (s_instance == null || !s_instance.TryYard(out yard) || !s_instance.LaneClear(yard)) return false;
        truckPrefab = s_instance._yard.TruckPrefab;
        if (truckPrefab == null) return false;
        s_instance._nextRelease = Time.time + ReleaseGapSeconds;
        return true;
    }

    /// <summary>The owner is in the car: it backs out and drives off.</summary>
    public static void Depart(EmployeeIdentity e)
    {
        if (!TryGetParkedCar(e, out var car) || s_instance == null) return;
        if (!s_instance.TryYard(out var yard)) { car.Vanish(); return; }
        car.StartCoroutine(car.LeaveFrom(yard, EmployeeCar.Step.BackingOut, null, null, GateStopNear(yard)));
    }

    // ── save / load (2026-12-15) ─────────────────────────────────────────────────────────────────────

    /// <summary>One car as written to the save file: parked, driving in or out (with the step and the rest of the leg it was on), or a driver
    /// still waiting at home for their turn to drive in (<see cref="queued"/>, no position). Old saves hold only parked cars: every new
    /// field defaults to "parked".</summary>
    [Serializable]
    public class CarSnapshot
    {
        public string employeeGuid;
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        public bool moving;               // false = parked in a bay
        public bool leaving;              // moving: true = on the way out, false = on the way in
        public int stage;                 // EmployeeCar.Step
        public List<Vector3> leg = new(); // rest of the leg being driven (empty = between legs)
        public int legCreep = int.MaxValue;
        public bool hasStall;
        public Vector3 stallCenter;
        public bool queued;               // not on the road yet: waiting for its turn at the yard spawn
    }

    /// <summary>Every car in the world right now (parked, driving in, driving out) and every driver queued to drive in, in queue order.</summary>
    public static List<CarSnapshot> CaptureCars()
    {
        var list = new List<CarSnapshot>();
        foreach (var car in EmployeeCar.All)
        {
            if (car == null || car.State == EmployeeCar.Mode.Gone || car.Owner == null || car.Owner.Record == null) continue;
            if (string.IsNullOrEmpty(car.Owner.Record.employeeGuid)) continue;
            var s = new CarSnapshot { employeeGuid = car.Owner.Record.employeeGuid, position = car.transform.position, rotation = car.transform.rotation };
            if (car.State != EmployeeCar.Mode.Parked)
            {
                s.moving = true;
                s.leaving = car.State == EmployeeCar.Mode.Leaving;
                s.stage = (int)car.Stage;
                var rest = car.RemainingLeg(out int creep);
                if (rest != null) { s.leg = rest; s.legCreep = creep; }
            }
            if (car.Stall != null) { s.hasStall = true; s.stallCenter = car.Stall.Center; }
            list.Add(s);
        }
        foreach (var r in s_queue)
            if (r.who != null && r.who.Record != null && !string.IsNullOrEmpty(r.who.Record.employeeGuid))
                list.Add(new CarSnapshot { employeeGuid = r.who.Record.employeeGuid, queued = true });
        return list;
    }

    /// <summary>A load wipes the world: every car in the lot goes with it (the saved ones are put back afterwards).</summary>
    public static void ClearAllCars()
    {
        foreach (var car in new List<EmployeeCar>(EmployeeCar.All))
            if (car != null) Destroy(car.gameObject);
        s_cars.Clear(); s_pending.Clear(); s_queue.Clear();
    }

    /// <summary>Puts the saved cars back where they were, each carrying on with its trip, and re-queues drivers that were waiting to drive
    /// in. <paramref name="arrivalCallback"/> gives the "driver stepped out" callback for an arriving car's owner (ShiftDutyService).
    /// Run after the employees and the parking pieces exist.</summary>
    public static int RestoreCars(List<CarSnapshot> saved, Func<EmployeeIdentity, Action<Vector3>> arrivalCallback)
    {
        if (saved == null || saved.Count == 0) return 0;
        var prefab = LoadPrefab();
        if (prefab == null) return 0;

        var owners = new Dictionary<string, EmployeeIdentity>();
        foreach (var e in FindObjectsByType<EmployeeIdentity>())
            if (e != null && e.Record != null && !string.IsNullOrEmpty(e.Record.employeeGuid)) owners[e.Record.employeeGuid] = e;

        if (s_instance != null) { s_instance._yard = null; s_instance._yardSearchAt = 0f; }   // the load rebuilt the yard: look again now
        bool haveYard = s_instance != null && s_instance.TryYard(out _);
        int made = 0;
        foreach (var s in saved)
        {
            if (s == null || string.IsNullOrEmpty(s.employeeGuid)) continue;
            if (!owners.TryGetValue(s.employeeGuid, out var owner)) continue;               // fired / gone: no car
            if (s_cars.TryGetValue(s.employeeGuid, out var old) && old != null) continue;   // already restored

            if (s.queued)
            {
                var cbq = arrivalCallback?.Invoke(owner);
                if (cbq != null) { s_queue.Enqueue(new Request { who = owner, onOut = cbq }); made++; }
                continue;
            }

            ParkingStall stall = null;
            Vector3 near = s.moving ? s.stallCenter : s.position;
            if (!s.moving || s.hasStall)
            {
                float bestD = 2.5f * 2.5f;
                foreach (var st in ParkingStall.All)
                {
                    if (st == null || !st.IsFree) continue;
                    float d = (st.Center - near).sqrMagnitude;
                    if (d < bestD) { bestD = d; stall = st; }
                }
            }

            var go = Instantiate(prefab, s.position, s.rotation);
            var car = go.GetComponent<EmployeeCar>() ?? go.AddComponent<EmployeeCar>();
            car.Setup(owner, ColorFor(owner.Record));
            s_cars[s.employeeGuid] = car;
            made++;

            if (!s.moving) { car.PlaceParked(stall, s.position, s.rotation); continue; }

            var stage = (EmployeeCar.Step)s.stage;
            var leg = s.leg != null && s.leg.Count >= 2 ? s.leg : null;
            if (leg != null) leg[0] = s.position;
            if (!haveYard || !s_instance.TryYard(out var yard)) { car.Vanish(); continue; }

            if (s.leaving)
            {
                car.PlaceMoving(EmployeeCar.Mode.Leaving, stage, stall, s.position, s.rotation);
                car.StartCoroutine(car.LeaveFrom(yard, stage, leg));
            }
            else
            {
                var cb = arrivalCallback?.Invoke(owner);
                car.PlaceMoving(EmployeeCar.Mode.Arriving, stage, stall, s.position, s.rotation);
                s_pending[car] = new Pending { onOut = cb, since = Time.time };
                car.StartCoroutine(car.ArriveFrom(yard, at =>
                {
                    s_pending.Remove(car);
                    cb?.Invoke(at);
                }, stage, leg, s.legCreep, stall));
            }
        }
        return made;
    }

    internal static void Forget(EmployeeCar car)
    {
        if (car == null) return;
        s_pending.Remove(car);
        if (car.Owner != null && car.Owner.Record != null && !string.IsNullOrEmpty(car.Owner.Record.employeeGuid)
            && s_cars.TryGetValue(car.Owner.Record.employeeGuid, out var mine) && mine == car)
            s_cars.Remove(car.Owner.Record.employeeGuid);
    }

    // ── colour ───────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The employee's own car colour; rolled once (mostly whites, blacks, greys and silvers, some bold colours) and remembered.</summary>
    public static Color ColorFor(EmployeeRecord r)
    {
        if (r != null && !string.IsNullOrEmpty(r.carColorHex) && ColorUtility.TryParseHtmlString(r.carColorHex, out var kept)) return kept;
        var c = RollPaint();
        if (r != null) r.carColorHex = "#" + ColorUtility.ToHtmlStringRGB(c);
        return c;
    }

    private static Color RollPaint()
    {
        float roll = UnityEngine.Random.value;
        if (roll < 0.16f) return new Color(0.94f, 0.94f, 0.95f);                         // white
        if (roll < 0.30f) return new Color(0.09f, 0.09f, 0.10f);                         // black
        if (roll < 0.44f) return new Color(0.66f, 0.68f, 0.72f);                         // silver
        if (roll < 0.52f) return new Color(0.30f, 0.31f, 0.33f);                         // charcoal
        return Color.HSVToRGB(UnityEngine.Random.value, UnityEngine.Random.Range(0.55f, 0.92f), UnityEngine.Random.Range(0.55f, 0.95f));
    }

    // ── loop ─────────────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        if (Time.unscaledTime >= _truckRefreshAt)
        {
            _truckRefreshAt = Time.unscaledTime + 0.5f;
            s_trucks.Clear();
            foreach (var t in TruckController.ActiveTrucks()) if (t != null) s_trucks.Add(t.transform);
            if (WasteService.Truck != null) s_trucks.Add(WasteService.Truck);
        }

        WatchPending();
        WatchOwners();

        if (s_queue.Count == 0 || Time.time < _nextRelease) return;
        if (!TryYard(out var yard)) return;
        if (!LaneClear(yard)) return;

        Request r;
        do { r = s_queue.Count > 0 ? s_queue.Dequeue() : default; }
        while (r.who == null && s_queue.Count > 0);
        if (r.who == null) return;

        Release(r, yard);
        _nextRelease = Time.time + ReleaseGapSeconds;
    }

    private static void Release(Request r, EmployeeCar.Yard yard)
    {
        var prefab = LoadPrefab();
        if (prefab == null) { r.onOut(yard.enterNoTurn); return; }

        var go = Instantiate(prefab, yard.spawn, yard.spawnRot);
        var car = go.GetComponent<EmployeeCar>() ?? go.AddComponent<EmployeeCar>();
        car.Setup(r.who, ColorFor(r.who.Record));
        if (!string.IsNullOrEmpty(r.who.Record.employeeGuid)) s_cars[r.who.Record.employeeGuid] = car;

        var cb = r.onOut;
        s_pending[car] = new Pending { onOut = cb, since = Time.time };
        car.StartCoroutine(car.Arrive(yard, at =>
        {
            s_pending.Remove(car);
            cb(at);
        }));
    }

    /// <summary>A car that never finishes (stuck behind something) must not leave its driver outside for ever.</summary>
    private void WatchPending()
    {
        if (s_pending.Count == 0) return;
        List<EmployeeCar> late = null;
        foreach (var kv in s_pending)
            if (kv.Key == null || Time.time - kv.Value.since > CarGiveUpSeconds) (late ??= new List<EmployeeCar>()).Add(kv.Key);
        if (late == null) return;
        foreach (var car in late)
        {
            if (!s_pending.TryGetValue(car, out var p)) continue;
            s_pending.Remove(car);
            Vector3 at = car != null ? car.DoorPoint() : Vector3.zero;
            if (car != null) car.Vanish();
            p.onOut?.Invoke(at);
        }
    }

    /// <summary>A parked car whose owner was fired or is gone just leaves.</summary>
    private void WatchOwners()
    {
        if (s_cars.Count == 0) return;
        List<EmployeeCar> orphans = null;
        foreach (var kv in s_cars)
        {
            var car = kv.Value;
            if (car == null) continue;
            if (car.State == EmployeeCar.Mode.Parked && car.Owner == null) (orphans ??= new List<EmployeeCar>()).Add(car);
        }
        if (orphans == null) return;
        foreach (var car in orphans)
        {
            if (TryYard(out var yard)) car.StartCoroutine(car.Leave(yard)); else car.Vanish();
        }
    }

    // ── yard ─────────────────────────────────────────────────────────────────────────────────────────

    private bool TryYard(out EmployeeCar.Yard yard)
    {
        yard = default;
        if (_yard == null && Time.unscaledTime >= _yardSearchAt)
        {
            _yardSearchAt = Time.unscaledTime + 5f;
            _yard = FindAnyObjectByType<TruckYardManager>();
        }
        if (_yard == null) return false;

        var sp = _yard.SpawnPointTransform;
        var gate = _yard.GateStopPosition;
        var enter = _yard.GateEnterNoTurnPosition;
        if (sp == null || !gate.HasValue || !enter.HasValue) return false;

        yard = new EmployeeCar.Yard
        {
            spawn = sp.position, spawnRot = sp.rotation,
            gateStop = gate.Value, enterNoTurn = enter.Value,
            hasLeave = _yard.GateLeaveNoTurnPosition.HasValue, leaveNoTurn = _yard.GateLeaveNoTurnPosition ?? Vector3.zero,
            hasExit = _yard.ExitWaypointPosition.HasValue, exit = _yard.ExitWaypointPosition ?? Vector3.zero,
            arm = _yard.GateArm, exitArm = _yard.ExitArm,
        };
        return true;
    }

    /// <summary>Nothing is queued at the gate and nothing stands on the spawn or the gate stop.</summary>
    private bool LaneClear(EmployeeCar.Yard yard)
    {
        if (_yard.GateQueueCount > 0) return false;
        foreach (var c in EmployeeCar.All)
            if (c != null && c.State == EmployeeCar.Mode.Arriving && (c.transform.position - yard.spawn).sqrMagnitude < 12f * 12f) return false;
        foreach (var t in s_trucks)
        {
            if (t == null) continue;
            if ((t.position - yard.spawn).sqrMagnitude < 14f * 14f) return false;
            if ((t.position - yard.gateStop).sqrMagnitude < 10f * 10f) return false;
        }
        return true;
    }

    private static GameObject LoadPrefab()
    {
        if (s_prefab == null) s_prefab = Resources.Load<GameObject>(PrefabPath);
        return s_prefab;
    }
}
