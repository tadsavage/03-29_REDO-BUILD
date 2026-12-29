using System.Collections;
using System.Collections.Generic;
using GameCore.Actors;
using GameCore.Economy;
using GameCore.Labor;
using GameCore.Services;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Battery on every piece of MHE: pallet jacks, reach trucks, dock stockers (Tad, 2026-10-17).
///
///   • A full battery lasts <see cref="HoursToEmpty"/> game hours of USE. It only drains while the machine is
///     moving; parked or standing still it holds its charge.
///   • Parked on an MHE charging station (MHE_Station) and not moving, it charges from empty to full in
///     <see cref="HoursToFull"/> game hours.
///   • Within <see cref="LowHours"/> of running out, a red lightning bolt floats over it (EquipmentBatteryPanels).
///   • Click the machine to show its battery panel; a machine on a charger shows its charging panel by itself.
///
/// WHEN THE BATTERY DIES (Tad, 2026-10-17): the operator is ejected and goes back to patrolling. The machine
/// carries on by itself, at DOUBLE speed, until whatever is on its forks is delivered (staging lane, rack,
/// replenishment - whatever its job was), then drives itself to the nearest free charging station and plugs in.
/// With no free station it parks beside the nearest one and moves in when one frees up. Operators won't board
/// it again until it is full (<see cref="MHEOperatorSlot.AcceptsOperator"/>). The player can also right-click a
/// free machine and pick "Charge Battery" (<see cref="RequestCharge"/>) to send it to charge early.
///
/// Charge is saved in the machine's PlacedObject.customData ("batt=0.734"). Attached by MHEOperatorSlot.Start to
/// every real placed machine (not the build-menu hover ghost).
/// </summary>
[DisallowMultipleComponent]
public class EquipmentBattery : MonoBehaviour
{
    /// <summary>Each machine gets its own battery size, 8 to 12 game hours of use, so they don't all reach the chargers together
    /// (Tad, 2026-10-18). Saved with the machine ("cap=").</summary>
    public const float MinCapacityHours = 8f;
    public const float MaxCapacityHours = 12f;
    public const float HoursToEmpty = 10f;   // average; the real figure per machine is CapacityHours
    public const float HoursToFull = 1f;     // empty to full on a charger
    public const float LowHours = 2f;          // red bolt + log warning at this many hours left (Tad, 2026-10-18)
    public const float DriverlessSpeedMultiplier = 2f;
    /// <summary>MASTER SWITCH (Tad, 2026-11-07): batteries are switched OFF while the core loop is polished. Every machine stays at
    /// 100%, never needs a charge and never goes on a charge trip; a save holding a flat / "need" battery loads as full. The chargers,
    /// bolt icons and battery card stay in the game as ornaments. Set true to bring the whole mechanic back unchanged.</summary>
    public static bool BatteriesEnabled = false;
    /// <summary>Tad, 2026-11-05: a machine goes to charge only at this charge or less, and only after the pallet job in hand
    /// is finished. No idle top-ups (they filled the charger row and caused the bumper-to-bumper jam on day 4).</summary>
    public const float ChargeAt01 = 0.20f;
    /// <summary>Charging stops here instead of at 100% when another machine is waiting for a charger.</summary>
    public const float ChargeEnoughIfWaiting01 = 0.80f;
    /// <summary>Game minutes a machine may wait beside a full charger row before it gives up (if it still has charge to work).</summary>
    private const float QueueGiveUpGameMinutes = 3f;
    private const float QueueGiveUpMinCharge01 = 0.30f;

    /// <summary>Full, or charged enough while another machine queues for a charger.</summary>
    private bool ChargedEnough => IsFull || (Charge01 >= ChargeEnoughIfWaiting01 && AnotherMachineWaiting());
    private const string Key = "batt=";
    private const float MoveEpsilon = 0.003f;      // metres per frame that counts as moving
    private const float TurnEpsilon = 0.25f;       // degrees per frame that counts as moving (turning in place)
    private const float MovingHoldSeconds = 0.5f;  // stays "in use" this long after the last movement (no flicker)
    private const float TripDriveSpeed = 2.0f;     // m/s, the scripted last metres into the bay
    private const float TripTurnSpeed = 120f;
    private const float NavLegTimeout = 90f;

    private static readonly List<EquipmentBattery> s_all = new();
    private static int s_nextLinkId = 1;

    /// <summary>Stable-for-the-session id used by the Systems Log hyperlink (LogLinks "equip:").</summary>
    public int LinkId { get; private set; }
    public static EquipmentBattery FindByLinkId(int id)
    {
        foreach (var b in s_all) if (b != null && b.LinkId == id) return b;
        return null;
    }
    public static IReadOnlyList<EquipmentBattery> All => s_all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_all.Clear(); s_warnedNoStation = false; s_nextLinkId = 1; s_helpers.Clear(); }

    public float Charge01 { get; private set; } = 1f;
    public bool IsMoving { get; private set; }
    public bool IsCharging { get; private set; }
    public PalletJackParkingSpot Station { get; private set; }
    public MHEOperatorSlot Slot { get; private set; }

    /// <summary>Flat battery or sent to charge: heading to / waiting at / sitting on a charger until full.</summary>
    public bool NeedsCharge { get; private set; }

    /// <summary>Finishing the job on its forks with nobody aboard (after the battery died). Runs at double speed.</summary>
    public bool DriverlessRun { get; private set; }

    /// <summary>On its way to (or waiting beside) a charging station.</summary>
    public bool OnChargeTrip => _trip != null;

    /// <summary>Every station was taken: parked beside one, waiting for a bay to free up.</summary>
    public bool WaitingForCharger { get; private set; }

    /// <summary>This machine's full battery, in game hours of use (8-12).</summary>
    public float CapacityHours { get; private set; } = HoursToEmpty;

    public float HoursLeft => Charge01 * CapacityHours;
    public float HoursToFullCharge => (1f - Charge01) * HoursToFull;
    public bool IsDead => Charge01 <= 0.0001f;
    public bool IsLow => HoursLeft <= LowHours && !IsCharging;
    public bool IsFull => Charge01 >= 0.9999f;

    /// <summary>Speed factor the driving code applies: double while finishing a job driverless.</summary>
    public float SpeedMultiplier => (DriverlessRun ? DriverlessSpeedMultiplier : 1f) * (Condition != null && Condition.Crawls ? MaintenanceRules.LimpSpeed : 1f) * SkillEffects.Drive(Slot);

    // ── Wear and breaking (2026-12-24): MachineCondition holds the damage, this class ticks it, saves it and stops the machine ──
    public MachineCondition Condition { get; private set; }
    /// <summary>Flat, charging or broken: nobody starts a job with it.</summary>
    public bool NoNewWork => NeedsCharge || (Condition != null && Condition.Refuses);
    /// <summary>Flat or broken in the middle of a job: put down what is aboard and stop there.</summary>
    public bool MustStop => NeedsCharge || (Condition != null && Condition.OutOfService);
    /// <summary>Driving itself somewhere between two jobs: parking, a lap, clearing a bay.</summary>
    public bool OnOwnTrip => _trip != null || _idle != null || _lap != null || _yield != null || _vacate != null;

    /// <summary>It broke and stands empty: the driver gets off (another machine of the kind, else on foot).</summary>
    public void StepOffBroken()
    {
        _wantPark = false; _idlePos = null; _idleName = null;
        DockStockerHome.Release(this);
        if (Slot != null && Slot.IsOccupied) DismountOperator();
        ParkNav();
    }

    /// <summary>Working again and empty: its driver comes back.</summary>
    public void CallDriverBack()
    {
        if (!isActiveAndEnabled || Slot == null || Slot.IsPalletJack || Slot.IsOccupied) return;   // selectors take jacks per order
        var who = PickOperatorToRecall();
        if (who != null) who.GetComponent<AiNavigation>()?.SeekEquipment(Slot);
        Slot.NotifyPlaced();
    }

    /// <summary>Speed factor for the machine at <paramref name="t"/> (1 if it has no battery).</summary>
    public static float SpeedMultiplierFor(Component c)
    {
        var b = c != null ? c.GetComponentInParent<EquipmentBattery>() : null;
        return b != null ? b.SpeedMultiplier : 1f;
    }

    /// <summary>Middle of the machine's body (a pallet jack's forks trail behind its operator anchor).</summary>
    public Vector3 BodyCentre => Slot != null && Slot.IsPalletJack ? PalletJackParkingSpot.JackBodyCentre(transform) : transform.position;

    /// <summary>Doing a job right now: a reach-truck task, a dock-stocker offload/load, or a selector's pallet-jack run.</summary>
    public bool IsBusy
    {
        get
        {
            if (Slot == null) return false;
            if (Slot.IsSanitationJack) return PorterService.IsWorking(Slot);
            if (Slot.IsPalletJack) return OrderSelectionTaskDriver.IsJackClaimed(Slot);
            var rt = GetComponent<ReachTruckOperator>();
            if (rt != null && rt.IsBusy) return true;
            return DockEquipmentCommandeerRegistry.IsCommandeered(Slot);
        }
    }
    /// <summary>"PALLET JACK", "REACH TRUCK" or "DOCK STOCKER".</summary>
    public string KindName
    {
        get
        {
            if (Slot != null && Slot.IsSanitationJack) return "SANITATION JACK";
            if (Slot != null && Slot.IsPalletJack) return "PALLET JACK";
            // Name-based on purpose-built prefabs ("RT_Full", "DS_FULL") AND the plain names a placed machine now carries
            // ("ReachTruck", "Dockstocker"). Matching only the old prefixes classified every placed machine as "EQUIPMENT", whose helper
            // role is OrderSelector - so the real drivers counted as the WRONG rider and were stepped off every 8 seconds, killing every
            // job (the 2026-10-24 block 1: 0 shipped, hundreds of dismounts, "NO NAVMESH PATH" on every leg).
            string n = name.ToUpperInvariant();
            var po = _po != null ? _po : GetComponent<PlacedObject>();
            string dn = po != null && po.data != null && po.data.objName != null ? po.data.objName.ToUpperInvariant() : "";
            if (GetComponent<ReachTruckOperator>() != null || n.StartsWith("RT") || n.Contains("REACH") || dn.Contains("REACH")) return "REACH TRUCK";
            if (n.StartsWith("DS") || n.Contains("DOCK") || dn.Contains("DOCK")) return "DOCK STOCKER";
            return "EQUIPMENT";
        }
    }

    private string KindLower => KindName.Substring(0, 1) + KindName.Substring(1).ToLowerInvariant();

    private PlacedObject _po;
    private SimulationTimeService _time;
    private AiNavigation _nav;
    private NavMeshAgent _agent;
    private float _baseAgentSpeed = -1f;
    private Vector3 _lastPos;
    private Quaternion _lastRot;
    private float _movedAt = -100f;
    private float _savedCharge = -1f;
    private bool _loaded;
    private Camera _cam;
    private Coroutine _trip;
    private PalletJackParkingSpot _reserved;
    private static bool s_warnedNoStation;

    public static EquipmentBattery Attach(GameObject go)
    {
        if (go == null) return null;
        var b = go.GetComponent<EquipmentBattery>();
        if (b == null) b = go.AddComponent<EquipmentBattery>();
        b.Condition = MachineCondition.Attach(b);
        return b;
    }

    private void OnEnable() { if (!s_all.Contains(this)) s_all.Add(this); if (LinkId == 0) LinkId = s_nextLinkId++; }
    private void OnDisable()
    {
        s_all.Remove(this);
        if (GameCore.Actors.MheTravel.ForceEnd(this, this)) ParkNav();
        if (_reserved != null) { _reserved.Release(Slot); _reserved = null; }
        _trip = _vacate = _idle = _lap = _yield = null;   // switching it off ended them all: one left behind and it counted as "on its own trip" for good
        VacatingBay = false;
    }

    /// <summary>Real work takes the machine over: parking / plugging in while waiting ends here and now. Called BEFORE a job starts driving (reach truck
    /// job, dock stocker commandeered), otherwise the job's first drive began while the parking drive still counted as running.</summary>
    public void EndIdleWork()
    {
        if (_idle == null) return;
        StopCoroutine(_idle); _idle = null;
        if (_idleCharge && _trip != null) { StopCoroutine(_trip); _trip = null; }
        if (GameCore.Actors.MheTravel.ForceEnd(this, this)) ParkNav();
        _idleCharge = false; _wantPark = false; WaitingForCharger = false; _inNavTo = false;
        if (_reserved != null) { _reserved.Release(Slot); _reserved = null; }
        _idleWait = 0f;
    }

    private void Start()
    {
        Slot = GetComponent<MHEOperatorSlot>();
        _po = GetComponent<PlacedObject>();
        _nav = GetComponent<AiNavigation>();
        _agent = GetComponent<NavMeshAgent>();
        _lastPos = transform.position;
        _lastRot = transform.rotation;
        // Raising / lowering the forks (and a reach truck's mast) is work too: it drains the battery.
        var parts = new List<Transform>();
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t != transform && (t.name == "Forks" || t.name == "Mast")) parts.Add(t);
        _lift = parts.ToArray();
        _liftLast = new Vector3[_lift.Length];
        for (int i = 0; i < _lift.Length; i++) _liftLast[i] = _lift[i].localPosition;
        EquipmentBatteryPanels.Ensure();
        if (_po != null)   // placed machines only (not build-menu ghosts)
        {
        }
    }

    private Transform[] _lift;
    private float _strayTime;
    private Coroutine _idle;
    private Coroutine _lap;
    private float _idleMinutes;
    private float _lapAfter = 8f;

    /// <summary>True while standing still is part of the plan: on a charge trip, waiting for / sitting on a charger, or flat. The playtest
    /// bot must not call that "stuck".</summary>
    public bool StandingStillOnPurpose => (Condition != null && Condition.OutOfService) || _trip != null || WaitingForCharger || NeedsCharge || _vacate != null || _helperTrip || _switchTrip;

    /// <summary>The driver is bored and patrolling for a few minutes ("I'm bored... doing a lap").</summary>
    public bool IsDoingLap { get; private set; }

    private IEnumerator LapRoutine()
    {
        var op = Slot != null ? Slot.CurrentOperator : null;
        if (op == null || _nav == null) { _lap = null; yield break; }
        IsDoingLap = true;
        _nav.SetTaskBusy(false);
        _nav.GoActive(op);   // the vehicle's own patrol along the waypoints
        float duration = DockStockerHome.IsDockStocker(this) ? Random.Range(6f, 10f) : Random.Range(2f, 5f);   // game minutes (a dock stocker's drive round the warehouse is a bit longer)
        float t = 0f;
        while (this != null && t < duration && !IsBusy && !WantsStation && Slot != null && Slot.IsOccupied && !MustStop)
        {
            if (_time == null) ServiceLocator.TryGet(out _time);
            t += GameClock.DeltaMinutes * (_time != null ? _time.TimeScale : 1f);
            yield return null;
        }
        IsDoingLap = false;
        if (this != null && !IsBusy && !WantsStation) ParkNav();
        _idlePos = null;                                // choose a fresh spot (or a charger) next
        _lapAfter = Random.Range(5f, 15f);
        _lap = null;
    }
    // ── Dock stocker restlessness (Tad, 2026-11-14): parked in its door pocket it turns round or shuffles along the wall every 20-40 s ──
    private const float RestlessMinSeconds = 60f;      // Time.deltaTime seconds (scaled by the speed buttons, like any movement)
    private const float RestlessMaxSeconds = 120f;
    private const float RestlessShuffle = 1.2f;        // never further than this along the wall from the pocket centre
    private const float RestlessWiggleDeg = 20f;       // heading eased at most this far off the wall line (a full turn doesn't fit the apron)
    private const float RestlessTrafficRadius = 4f;    // a moving jack / reach truck this close: keep still
    private const float MakeWayAfterReal = 1.0f;       // another machine held behind this one this long (REAL s): move out of its way
    private float _restlessT, _restlessAfter = 30f, _makeWayCheckT, _nextMakeWayAt;
    private Vector3 _restlessHome, _restlessAxis;
    private Vector3? _avoidPocket;
    private float _dsLapT, _dsLapAfter = 300f;

    private bool InDoorPocket => !string.IsNullOrEmpty(_idleName) && _idleName.StartsWith("DOOR ");

    private IEnumerator RestlessRoutine()
    {
        _restlessAfter = Random.Range(RestlessMinSeconds, RestlessMaxSeconds);
        if (!InDoorPocket)
        {
            // Parked on a fallback spot (no pocket was free then). Move only when a pocket really is free now - clearing the spot
            // without one sent the machine to a new random corridor spot every 20-40 s (block 54).
            if (DockStockerHome.AnyPocketFree(this)) _idlePos = null;
            _lap = null;
            yield break;
        }
        if (Slot == null || !Slot.IsOccupied || IsBusy || DockStockerHome.OtherTrafficNear(this, transform.position, RestlessTrafficRadius))
        { _lap = null; yield break; }

        Vector3 axis = _restlessAxis; axis.y = 0f;
        if (axis.sqrMagnitude < 0.0001f) { axis = transform.forward; axis.y = 0f; }
        if (axis.sqrMagnitude < 0.0001f) { _lap = null; yield break; }
        axis.Normalize();
        // Turned away from the wall line by an earlier pivot: turn back first.
        if (Vector3.Angle(transform.forward, axis) > 30f && Vector3.Angle(transform.forward, -axis) > 30f)
        {
            yield return GuardedFace(axis);
        }
        else if (Random.value < 0.6f)
        {
            // PIVOT about 90 degrees (Tad, 2026-11-22): nose toward the door or toward the lanes. GuardedFace stops if something is in the way.
            yield return GuardedFace(Quaternion.Euler(0f, Random.value < 0.5f ? 90f : -90f, 0f) * axis);
        }
        else
        {
            // A short shuffle along the wall: out to one side of the pocket centre, or back to it.
            Vector3 off = transform.position - _restlessHome; off.y = 0f;
            float cur = Vector3.Dot(off, axis);
            float to = Mathf.Abs(cur) > 0.1f ? 0f : (Random.value < 0.5f ? 1f : -1f) * RestlessShuffle;
            Vector3 goal = _restlessHome + axis * to;
            goal.y = transform.position.y;
            yield return GuardedMoveStraight(goal);
        }
        if (this != null && !IsBusy) _idlePos = BodyCentre;
        _lap = null;
    }

    /// <summary>Turn in place towards <paramref name="dir"/>, one small step at a time, each step checked with MachineClearance (machines never
    /// swing into racks, walls, other machines or pallets). Blocked: stop where it is. Abandoned the moment a job claims the machine.</summary>
    private IEnumerator GuardedFace(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f || Slot == null) yield break;
        Quaternion goal = Quaternion.LookRotation(dir.normalized);
        while (this != null && Quaternion.Angle(transform.rotation, goal) > 0.5f)
        {
            if (IsBusy) yield break;
            Quaternion next = Quaternion.RotateTowards(transform.rotation, goal, TripTurnSpeed * Time.deltaTime);
            if (MachineClearance.StepBlocked(Slot, transform.position, next, out _)) yield break;
            transform.rotation = next;
            yield return null;
        }
    }

    /// <summary>Slide straight to <paramref name="target"/> (at most <see cref="MaxHandDriveMeters"/>), each step checked with MachineClearance.</summary>
    private IEnumerator GuardedMoveStraight(Vector3 target)
    {
        if (Slot == null) yield break;
        target.y = transform.position.y;
        if (Flat(transform.position - target).magnitude > MaxHandDriveMeters) yield break;
        while (this != null && Vector3.Distance(Flat(transform.position), Flat(target)) > 0.02f)
        {
            if (IsBusy) yield break;
            Vector3 next = Vector3.MoveTowards(transform.position, target, TripDriveSpeed * 0.5f * Time.deltaTime);
            if (MachineClearance.StepBlocked(Slot, next, transform.rotation, out _)) yield break;
            transform.position = next;
            yield return null;
        }
    }

    private float _idleWait;
    private bool _idleCharge;
    private Vector3? _idlePos;
    private string _idleName;
    private const float IdleGraceSeconds = 1.5f;
    private const float IdleRetrySeconds = 10f;   // scaled s: after a failed park search, before the next one
    private float _idleRetryAt;

    /// <summary>A job just ended: start looking for somewhere to wait almost at once instead of wandering.</summary>
    public void NoteJobFinished() { _idleWait = Mathf.Max(_idleWait, IdleGraceSeconds - 0.4f); }

    // A pallet riding the forks (any pallet, received or not) means the machine still has work to do: it never parks or
    // charges with one aboard. Checked at most twice a second; the forks are the only place a carried pallet can sit.
    private bool _carryCached;
    private static readonly List<Transform> s_childBuffer = new List<Transform>();
    private List<Transform> _forks;
    private float _carryCheckedAt = -1f;
    private bool _carryWarned;

    /// <summary>True while a pallet is on this machine's forks (dock stocker / reach truck / pallet jack).</summary>
    public bool CarryingPallet
    {
        get
        {
            if (Time.unscaledTime - _carryCheckedAt < 0.5f) return _carryCached;
            _carryCheckedAt = Time.unscaledTime;
            _carryCached = false;
            // The "Forks" transforms are found once and kept (2026-12-10, performance): the old scan built an array of every child and
            // read each one's name (a new string per child) twice a second on every machine.
            if (_forks == null || _forks.Exists(x => x == null))
            {
                _forks = new List<Transform>();
                GetComponentsInChildren(true, s_childBuffer);
                foreach (var t in s_childBuffer) if (t.name == "Forks") _forks.Add(t);
            }
            foreach (var f in _forks)
            {
                if (f.GetComponentInChildren<GameCore.Inventory.PalletMasterLink>(true) != null ||
                    f.GetComponentInChildren<OutboundPalletBuilder>(true) != null ||
                    f.GetComponentInChildren<GameCore.Inventory.PalletData>(true) != null)
                {
                    _carryCached = true;
                    break;
                }
            }
            // A selector's pallet rides on the pallet jack's BODY (a direct child of the jack), not under "Forks", so the scan above read a loaded
            // jack as empty: once its selector walked off, the idle-park routine drove it, pallet and all, to a charger bay and left it
            // (OG2892, 2026-11-07: the last pallet of a load sat in a bay with nobody to deliver it). Any outbound pallet on this machine counts.
            if (!_carryCached && GetComponentInChildren<OutboundPalletBuilder>(true) != null) _carryCached = true;
            if (_carryCached && !_carryWarned)
            {
                _carryWarned = true;
                Debug.LogWarning($"[EquipmentBattery] {name} has a pallet on its forks - it will not park or charge until that pallet is delivered.");
            }
            else if (!_carryCached) _carryWarned = false;
            return _carryCached;
        }
    }

    /// <summary>With a driver and no work: charge at a free station if it isn't full, then park out of the way.</summary>
    private IEnumerator IdleRoutine()
    {
        // Never park or charge with a pallet aboard. The job that owns the pallet has to deliver it first.
        if (CarryingPallet) { _idle = null; yield break; }

        // 1. A free charger: plug in while there is nothing to do.
        if (Charge01 <= ChargeAt01 && !IsBusy && PalletJackParkingSpot.FindNearestFree(BodyCentre, Slot) != null)
        {
            _idleCharge = true;
            _wantPark = true;
            _trip = StartCoroutine(ChargeTrip());
            while (this != null && _trip != null) yield return null;
            _idleCharge = false;
            _wantPark = false;
        }

        // 2. Still nothing to do: somewhere out of the way - plain floor, not an aisle, a lane or a doorway.
        // A full machine sitting on a charger with another one waiting for it leaves at once.
        float wait = 0f;
        while (this != null && wait < 3f && !IsBusy)
        {
            if (PalletJackParkingSpot.ChargerAt(BodyCentre) != null && IsFull && AnotherMachineWaiting()) break;
            wait += Time.deltaTime; yield return null;
        }

        if (this != null && !IsBusy && Slot != null && Slot.IsOccupied && !WantsStation)
        {
            bool alreadyParked = _idlePos.HasValue && Flat(BodyCentre - _idlePos.Value).magnitude < 1.5f && PalletJackParkingSpot.ChargerAt(BodyCentre) == null;
            // Never leave a full machine on a charger: try an out-of-the-way spot, then a station's left / right / front or an empty
            // lane, then ANY clear floor - and keep trying if a drive fails.
            bool placed = alreadyParked;

            // A dock stocker waits at a door, on the dock apron beside the opening (DockStockerHome), never in the corridor behind the
            // lanes where jacks stage and reach trucks pick up. Only with no door pocket free does it fall back to the spots below.
            if (!placed && DockStockerHome.IsDockStocker(this))
            {
                for (int attempt = 0; attempt < 2 && !placed && !IsBusy && this != null; attempt++)
                {
                    if (!DockStockerHome.TryClaimPocket(this, out var pocket, _avoidPocket)) break;
                    _avoidPocket = null;
                    bool ok = false;
                    yield return NavTo(pocket.Pos, r => ok = r, () => IsBusy);
                    if (!ok || IsBusy) { DockStockerHome.Release(this); continue; }
                    Vector3 toSpot = pocket.Pos - transform.position; toSpot.y = 0f;
                    if (toSpot.magnitude > 0.05f) { yield return GuardedFace(toSpot); yield return GuardedMoveStraight(pocket.Pos); }
                    yield return GuardedFace(pocket.Forward);
                    _idlePos = BodyCentre;
                    _idleName = pocket.Name;
                    _idleMinutes = 0f;
                    _restlessAfter = Random.Range(RestlessMinSeconds, RestlessMaxSeconds);
                    _restlessT = 0f;
                    _restlessHome = transform.position;
                    _restlessAxis = pocket.Forward;
                    placed = true;
                }
            }

            for (int attempt = 0; attempt < 5 && !placed && !IsBusy && this != null; attempt++)
            {
                MheParking.Spot spot;
                bool found;
                if (attempt < 2) found = MheParking.TryFindIdleSpot(this, out spot);
                else if (attempt == 2)
                {
                    var bay = PalletJackParkingSpot.ChargerAt(BodyCentre);
                    found = bay != null ? MheParking.TryFindSpot(this, bay, out spot) : MheParking.TryFindIdleSpot(this, out spot, true);
                }
                else found = MheParking.TryFindIdleSpot(this, out spot, true);
                if (!found) continue;

                bool ok = false;
                yield return NavTo(spot.Pos, r => ok = r, () => IsBusy);
                if (ok && !IsBusy)
                {
                    Vector3 toSpot = spot.Pos - transform.position; toSpot.y = 0f;
                    if (toSpot.magnitude > 0.05f) { yield return Face(toSpot); yield return MoveStraight(spot.Pos); }
                    yield return Face(spot.Forward);
                    _idlePos = BodyCentre;
                    _idleName = spot.Name;
                    _idleMinutes = 0f;
                    _lapAfter = Random.Range(5f, 15f);   // game minutes parked before the next lap
                    placed = true;
                }
            }
            // Nowhere to park right now: wait a while before searching again (2026-12-10, performance). Every idle machine that
            // found no spot used to redo the whole search about every 4.5 s, which was the single biggest cost in a block.
            if (!placed && !IsBusy) _idleRetryAt = Time.time + IdleRetrySeconds;
            // A job may have started while we were driving here (the truck claims work the moment it is free): then its controller owns
            // the navigation and switching it off now would kill the leg it is on ("NO NAVMESH PATH ... agentOnMesh=False").
            if (!IsBusy) ParkNav();   // wait here, aboard, with navigation off (no patrol)
        }
        _idle = null;
    }
    private bool _wantPark;
    private EmployeeIdentity _designatedHelper;

    /// <summary>Flat battery, sent to charge, or being taken to a station to park.</summary>
    private bool WantsStation => NeedsCharge || _wantPark;

    public bool IsDesignatedHelper(EmployeeIdentity e) => e != null && e == _designatedHelper;
    private Vector3[] _liftLast;
    private bool _warnedLow;

    private void Update()
    {
        if (!_loaded) LoadCharge();

        // Movement this frame (scaled time: a paused game moves nothing and drains nothing).
        Vector3 d = transform.position - _lastPos; d.y = 0f;
        float turned = Quaternion.Angle(transform.rotation, _lastRot);
        _lastPos = transform.position; _lastRot = transform.rotation;
        bool liftMoved = false;
        if (_lift != null)
            for (int i = 0; i < _lift.Length; i++)
            {
                if (_lift[i] == null) continue;
                Vector3 lp = _lift[i].localPosition;
                if ((lp - _liftLast[i]).sqrMagnitude > 1e-7f) liftMoved = true;
                _liftLast[i] = lp;
            }
        if (Time.deltaTime > 0f && (d.magnitude > MoveEpsilon || turned > TurnEpsilon || liftMoved)) _movedAt = Time.time;
        IsMoving = Time.time - _movedAt < MovingHoldSeconds;

        // Game minutes that passed this frame (GameClock: 20 game seconds per real second at 1x; Time.deltaTime already carries the speed).
        if (_time == null) ServiceLocator.TryGet(out _time);
        float minutes = GameClock.DeltaMinutes * (_time != null ? _time.TimeScale : 1f);

        Station = IsMoving ? null : PalletJackParkingSpot.ChargerAt(BodyCentre);

        bool wasDead = IsDead;
        if (!BatteriesEnabled)
        {
            Charge01 = 1f;
            // A charge request left over from a save / from before the switch: drop it (a "Switch Machines" trip still runs).
            if (NeedsCharge && !_switchTrip && _trip == null && _vacate == null) { NeedsCharge = false; _wantPark = false; }
        }
        else if (IsMoving)
            Charge01 = Mathf.Max(0f, Charge01 - minutes * SkillEffects.Drain(Slot) / (CapacityHours * 60f));
        else if (Station != null)
            Charge01 = Mathf.Min(1f, Charge01 + minutes / (HoursToFull * 60f));

        bool wasCharging = IsCharging;
        IsCharging = Station != null && !IsFull;
        if (wasCharging && !IsCharging && Station != null && IsFull) AnnounceFull();

        // Heads-up at LowHours left: Systems Log line with a link that focuses the machine.
        if (!IsCharging && !NeedsCharge && !IsDead && HoursLeft <= LowHours)
        {
            if (!_warnedLow) { _warnedLow = true; AnnounceLow(); }
        }
        else if (IsCharging || HoursLeft > LowHours + 0.3f) _warnedLow = false;

        if (!wasDead && IsDead) OnBatteryDied();
        // A flat machine nobody has dealt with (e.g. loaded from a save that way): same treatment.
        if (IsDead && !NeedsCharge) OnBatteryDied();

        UpdateDriverless();
        // Broken (2026-12-24): it stands where it is until a mechanic comes. Nothing below may send a helper to it or throw the mechanic off.
        if (Condition != null)
        {
            Condition.Tick(IsMoving, minutes * SkillEffects.Wear(Slot));
            bool finishing = Condition.State == MachineState.Finishing && Condition.OutOfService;
            if (finishing) _wantPark = false;   // no new trips; one under way ends by itself
            if (Condition.Stopped || (finishing && !IsBusy)) { SaveCharge(); HandleClick(); return; }
        }
        // NOTHING MOVES UNLESS AN EMPLOYEE IS DRIVING IT (Tad, 2026-10-18). A machine that has to go to a charger is either
        // driven there by whoever is aboard (once any job in hand is delivered), or an idle employee is sent to get it.
        bool occupied = Slot != null && Slot.IsOccupied;
        // Stale flag: a machine at 95%+ that still says it needs a charge (block 1083: reach trucks at 100% sat in the charger
        // queue as "NeedsCharge") is simply done.
        if (NeedsCharge && !IsDead && !_switchTrip && Charge01 >= 0.95f && _trip == null && _vacate == null) { NeedsCharge = false; _wantPark = false; }
        if (WantsStation && _trip == null && _vacate == null && !IsBusy)
        {
            if (occupied) _trip = StartCoroutine(ChargeTrip());
            else StartHelperTask(true);
        }
        // Charged and still on the charger WHILE another machine waits for a bay: an idle employee pulls it off. Otherwise a
        // charged machine just stays put until someone needs it (Tad, 2026-10-18).
        else if (!NeedsCharge && _trip == null && _vacate == null && Station != null && IsFull && IdleAndFree && AnotherMachineWaiting())
            StartHelperTask(false);
        // A pallet jack standing unmanned anywhere but a charger (e.g. loaded from a save that way) is taken to one.
        else if (!WantsStation && _trip == null && _vacate == null && Station == null && !IsMoving && IdleAndFree && !CarryingPallet
                 && Slot != null && Slot.IsSelectorJack && PalletJackParkingSpot.FindNearestFree(BodyCentre, Slot) != null)   // the porter parks their own
        {
            _wantPark = true;
            StartHelperTask(true);
            if (_vacate == null) _wantPark = false;   // nobody free right now: ask again later
        }

        // A reach truck / dock stocker with a driver and NO work does not patrol (that drains the battery): it plugs in at a free
        // charger, and if there is still nothing to do it parks somewhere out of the way (Tad, 2026-10-18).
        bool operated = Slot != null && Slot.IsOccupied && !Slot.IsPalletJack;

        // A job was claimed while an IDLE routine (park at a spot / plug in while waiting) was still driving the truck. Those
        // routines move the transform directly (Face/MoveStraight), so they fought the putaway: the truck started its grab
        // off the lane and was dragged metres sideways mid-grab, missing every pallet ("Stephen is stuck on the dock").
        // Idle work must stop the instant real work arrives.
        if (_idle != null && IsBusy) EndIdleWork();

        // Wrong person aboard (e.g. an order selector who only came to pull the truck off a charger and was never sent
        // away): a reach truck / dock stocker does no putaways with them. After a grace period, step them off and call
        // the right operator (Tad, 2026-10-18: "RT1 is operated by an order selector").
        // Pallet jacks count too (2026-10-24): a RECEIVER was left aboard a jack after a charge errand. The jack patrols by itself with
        // a driver aboard, so it carried her out of receiving range again and again, her Receive task was released each time, and the
        // whole inbound side stalled (19 receive tasks waiting, none claimed). Only an order selector belongs on a jack.
        bool riderAboard = Slot != null && Slot.IsOccupied;
        if (riderAboard && _trip == null && _vacate == null && !_helperTrip && !_switchTrip && !NeedsCharge && !(Slot.IsPalletJack && IsBusy))
        {
            var rider = Slot.CurrentOperator;
            bool wrongRole = rider != null && rider.Record != null && rider.Record.role != HelperRole;
            // The right person, but no pick holds this jack: a selector left sitting on a parked jack (block 12/13: a jack with a driver
            // aboard that never moved for hours while tasks waited). Step them off after a longer grace so they go back to work.
            bool idleSelectorOnJack = !wrongRole && rider != null && Slot.IsPalletJack && Slot.OperatorAboard;
            bool wrong = wrongRole || idleSelectorOnJack;
            _wrongRiderTime = wrong ? _wrongRiderTime + Time.deltaTime : 0f;
            if (wrong && _wrongRiderTime > (wrongRole ? 8f : 45f))
            {
                _wrongRiderTime = 0f;
                _ejectedOperator = null;
                DismountOperator();   // not the right role: they go back to patrolling
                if (!Slot.IsPalletJack)   // a jack needs no one called: selectors claim it themselves when they have a pick
                {
                    var right = PickOperatorToRecall();
                    if (right != null) right.GetComponent<AiNavigation>()?.SeekEquipment(Slot);
                }
            }
        }
        else _wrongRiderTime = 0f;
        if (operated && !IsBusy && !WantsStation && _trip == null && _vacate == null && _idle == null && _lap == null)
        {
            bool parkedAtSpot = _idlePos.HasValue && Flat(BodyCentre - _idlePos.Value).magnitude < 1.5f && PalletJackParkingSpot.ChargerAt(BodyCentre) == null;
            bool wantsCharge = Charge01 <= ChargeAt01 && PalletJackParkingSpot.FindNearestFree(BodyCentre, Slot) != null;

            // MAKE WAY (reach trucks and jacks, block 20): an idle machine standing in someone's path never moved. A jack's loaded turn at the
            // lane 2A pivot was held 10 game minutes by an idle reach truck 2.5 m ahead (OG2260 handoff); only dock stockers answered the
            // "asking it to make way" request. Same rule: held up behind it for a second -> pick a new out-of-the-way spot (IdleRoutine).
            if (!DockStockerHome.IsDockStocker(this) && !CarryingPallet && PalletJackParkingSpot.ChargerAt(BodyCentre) == null)
            {
                _makeWayCheckT += Time.unscaledDeltaTime;
                if (_makeWayCheckT >= 0.5f)
                {
                    _makeWayCheckT = 0f;
                    if (Time.time >= _nextMakeWayAt && DockStockerHome.SomeoneWaitingOn(this, MakeWayAfterReal))
                    {
                        _nextMakeWayAt = Time.time + 20f;   // scaled s: not again straight away if the new spot is no better
                        Debug.Log($"[EquipmentBattery] {name}: another machine is waiting on it - moving to a spot out of the way.");
                        _idlePos = null; _idleName = null; _idleWait = 0f;
                        _idle = StartCoroutine(IdleRoutine());
                        return;
                    }
                }
            }

            if (parkedAtSpot && !wantsCharge && DockStockerHome.IsDockStocker(this))
            {
                // A dock stocker never takes a lap (laps drove it round the busiest floor): it stays in its door pocket and is just
                // restless - every 20-40 s it eases its heading a few degrees or shuffles a little along the wall.
                _idleWait = 0f;
                // MAKE WAY: another machine held up behind this parked one (block 53: six cross-door offloads timed out behind a parked
                // stocker) - leave this pocket for another one, or for an out-of-the-way spot if no pocket is free.
                _makeWayCheckT += Time.unscaledDeltaTime;
                if (InDoorPocket && _makeWayCheckT >= 0.5f)
                {
                    _makeWayCheckT = 0f;
                    if (DockStockerHome.SomeoneWaitingOn(this, MakeWayAfterReal) || DockStockerHome.FrontDoorInUse(_idleName))
                    {
                        if (DockStockerHome.TryGetClaim(this, out var mine)) _avoidPocket = mine;
                        DockStockerHome.Release(this);
                        Debug.Log($"[EquipmentBattery] {name}: another machine is waiting on it in {_idleName} - moving out of the way.");
                        _idlePos = null; _idleName = null; _restlessT = 0f;   // not parked any more: IdleRoutine finds it a new place
                    }
                }
                _restlessT += Time.deltaTime;
                // Every ~5 minutes of having nothing to do: a drive round the warehouse for realism (never while it has a job: this whole
                // block only runs when it is not busy and has no trip).
                _dsLapT += Time.deltaTime;
                if (_dsLapT >= _dsLapAfter)
                {
                    _dsLapT = 0f; _dsLapAfter = Random.Range(240f, 360f);
                    DockStockerHome.Release(this);
                    _idleName = null;
                    _lap = StartCoroutine(LapRoutine());
                }
                else if (_restlessT >= _restlessAfter) { _restlessT = 0f; _lap = StartCoroutine(RestlessRoutine()); }
            }
            else if (parkedAtSpot && !wantsCharge)
            {
                // Parked out of the way with still nothing to do: now and then take a lap, 2-5 minutes, then park again.
                _idleWait = 0f;
                _idleMinutes += minutes;
                if (_idleMinutes >= _lapAfter) { _idleMinutes = 0f; _lap = StartCoroutine(LapRoutine()); }
            }
            else
            {
                _idleWait += Time.deltaTime;
                if (_idleWait > IdleGraceSeconds && (Time.time >= _idleRetryAt || wantsCharge)) { _idleWait = 0f; _idle = StartCoroutine(IdleRoutine()); }
            }
        }
        else if (!operated || IsBusy) { _idleWait = 0f; _idleMinutes = 0f; _restlessT = 0f; if (IsBusy) DockStockerHome.Release(this); }

        // During a charge trip the vehicle's navigation is on ONLY inside NavTo; anywhere else (Face / MoveStraight / waiting) it must be
        // off, or its own patrol drags the machine around while the trip stands still.
        if (_trip != null && !_inNavTo && !IsBusy && _nav != null && _nav.enabled && Slot != null && Slot.IsOccupied)
        {
            _tripNavStray += Time.deltaTime;
            if (_tripNavStray > 0.6f) { _tripNavStray = 0f; ParkNav(); }
        }
        else _tripNavStray = 0f;

        // Safety net: an unmanned machine runs NO navigation. Anything that leaves a vehicle's agent live with nobody
        // aboard and no job (a boarding that was cut short, an ejected rider) would have it driving itself around.
        if (_nav != null && _nav.enabled && Slot != null && !Slot.IsOccupied && !IsBusy && _trip == null && _vacate == null && _yield == null)
        {
            _strayTime += Time.deltaTime;
            if (_strayTime > 0.6f) { _strayTime = 0f; ParkNav(); }
        }
        else _strayTime = 0f;

        SaveCharge();
        HandleClick();
    }

    // ── Death, driverless delivery, charge requests ──────────────────────────────

    /// <summary>"Reach truck (Aaron Miller)" / "Dock stocker": what the log lines call this machine.</summary>
    public string Label
    {
        get
        {
            string who = Slot != null && Slot.CurrentOperator != null && Slot.CurrentOperator.Record != null
                ? Slot.CurrentOperator.Record.employeeName : null;
            return string.IsNullOrEmpty(who) ? KindLower : $"{KindLower} ({who})";
        }
    }

    // Battery chatter (low / flat / fully charged) is kept OUT of the Systems Log on purpose (Tad, 2026-10-26): the bolt icon over
    // the machine and the battery card already say it, and the log was drowning in it.
    private void AnnounceLow() { }

    private void OnBatteryDied()
    {
        NeedsCharge = true;
        // Pallet jacks: the selector driving it notices (OrderSelectionTaskDriver) and climbs off itself.
        // Reach trucks / dock stockers: the operator stays aboard and drives it there (see ChargeTrip).
    }

    /// <summary>"Switch Machines" (employee info Actions): the driver leaves this machine at a charger and goes to another
    /// unoccupied machine of their kind. Refused (with a speech bubble) when there is none.</summary>
    public bool CanSwitchMachines => Slot != null && Slot.IsOccupied && !NeedsCharge && _trip == null && _vacate == null;

    /// <summary>"Change Battery" (employee info Actions): the driver takes their own machine to a charger, STAYS aboard while it
    /// charges, and carries on when it is full. Available any time they are on a machine that isn't already going to charge.</summary>
    public bool CanChangeBattery => Slot != null && Slot.IsOccupied && !NeedsCharge && _trip == null && _vacate == null && !IsFull;

    /// <summary>True when this machine should go and charge NOW, between jobs: its battery is low (<see cref="LowHours"/>), a
    /// charger is free, and at least one other operated machine of the same kind still has charge to carry on. Staggers
    /// charging so a whole fleet doesn't run flat together and leave the queue unworked. The last healthy machine keeps
    /// working until it must stop.</summary>
    private const float CoverHours = 0.75f;   // the machine covering for us must have at least this much battery left

    public bool ShouldChargeBetweenJobs()
    {
        // Tad, 2026-11-05: 20% or less, between jobs (never with a pallet aboard - the putaway / replen / pallet pick / staging
        // in hand is delivered first). The old "someone else can cover" rule is gone: it held machines working until they died.
        if (!CanChangeBattery || IsBusy || NeedsCharge || Charge01 > ChargeAt01 || CarryingPallet) return false;
        // Every charger taken: keep working until one frees up rather than queue (queues jammed the charger row) - unless nearly flat.
        if (PalletJackParkingSpot.FindNearestFree(BodyCentre, Slot) == null && Charge01 > 0.05f) return false;
        return true;
    }

    public void RequestChangeBattery()
    {
        if (!CanChangeBattery) return;
        NeedsCharge = true;
        // (no log line: charging chatter was overkill - Tad, 2026-10-24)
    }

    private bool _switchTrip;
    private bool _helperTrip;
    private System.Action _onHelperDone;

    public bool RequestSwitchMachines()
    {
        if (!CanSwitchMachines) return false;
        var data = GetComponent<PlacedObject>() != null ? GetComponent<PlacedObject>().data : null;
        var next = data != null ? MHESlotFinder.FindUnoccupied(data) : null;
        if (next == null || next == Slot)
        {
            WorldSpeechBubbles.Show(transform, "There's no available equipment");
            return false;
        }
        _switchTrip = true;
        NeedsCharge = true;   // drives to a charger, parks, and the driver steps off to the other machine
        return true;
    }

    private void DismountIfNotStaying()
    {
        if (Slot == null) return;
        if (_switchTrip) { DismountOperator(); return; }
        // A helper parking a jack steps off so it is available for the next pick. Truck operators stay aboard.
        var rider = Slot.CurrentOperator;
        if (_helperTrip && (Slot.IsPalletJack || (rider != null && rider.Record != null && rider.Record.role != HelperRole)))
            DismountOperator();
    }

    public static bool IsHelper(EmployeeIdentity e) => e != null && s_helpers.Contains(e);

    /// <summary>The Work Queue's ChargeMHE job: <paramref name="who"/> takes this unmanned machine to a charging station.</summary>
    public void BeginChargeTask(EmployeeIdentity who, System.Action onDone)
    {
        if (who == null || _vacate != null) { onDone?.Invoke(); return; }
        _onHelperDone = onDone;
        _wantPark = true;
        _vacate = StartCoroutine(VacateTrip(who, true));
    }

    /// <summary>Where this machine is right now, like an inventory location: "STA-A", "STA-A-L/R/F", "LANE 1B" or "".</summary>
    public string ParkedLocation
    {
        get
        {
            if (Time.time >= _locAt)
            {
                _locAt = Time.time + 0.5f;
                _loc = MheParking.NameAt(this);
                if (string.IsNullOrEmpty(_loc) && _idlePos.HasValue && !string.IsNullOrEmpty(_idleName) && Flat(BodyCentre - _idlePos.Value).magnitude < 1.5f) _loc = _idleName;
            }
            return _loc;
        }
    }
    private string _loc = "";
    private float _locAt;

    public int AgentAreaMask => _agent != null ? _agent.areaMask : NavMesh.AllAreas;
    public int AgentTypeId => _agent != null ? _agent.agentTypeID : 0;

    /// <summary>Half-size of the machine's footprint box (x = half width, y = half height, z = half length), for the parking checks.</summary>
    public Vector3 BodyHalfExtents
    {
        get
        {
            if (Slot != null && Slot.IsPalletJack) return new Vector3(0.65f, 0.8f, 1.95f);
            return KindName == "DOCK STOCKER" ? new Vector3(1.0f, 1.1f, 1.9f) : new Vector3(1.0f, 1.1f, 1.7f);
        }
    }

    /// <summary>After parking on a charger the driver steps off and goes to find another machine of the same kind; with none
    /// free they patrol and a log warning (linked to them) says so.</summary>
    private void DismountOperator()
    {
        if (Slot == null || !Slot.IsOccupied) return;
        var op = Slot.EjectRider();
        if (op == null) return;
        ParkNav();   // EjectRider leaves the vehicle's own navigation as it was: an unmanned machine must run none
        _ejectedOperator = op;
        var nav = op.GetComponent<AiNavigation>();
        if (Slot.IsPalletJack) { nav?.Patrol(); return; }   // a selector doesn't keep a jack: step off, back to work / patrol
        // Someone who was only fetching the machine (not an operator of this kind) just goes back to what they were doing.
        if (op.Record == null || op.Record.role != HelperRole) { nav?.Patrol(); return; }
        var data = GetComponent<PlacedObject>() != null ? GetComponent<PlacedObject>().data : null;
        var next = data != null ? MHESlotFinder.FindUnoccupied(data) : null;
        if (next != null && next != Slot) { nav?.SeekEquipment(next); return; }
        nav?.Patrol();
        string who = op.Record != null ? op.Record.employeeName : "The driver";
        string guid = op.Record != null ? op.Record.employeeGuid : null;
        SystemsLogWindow.LogWarning($"No {KindLower} available: {(string.IsNullOrEmpty(guid) ? who : LogLinks.Employee(guid, who))} is patrolling " +
                                    "until one is free (or send them home / terminate them).");
    }

    private void EjectOperator()
    {
        if (Slot == null || !Slot.IsOccupied) return;
        var op = Slot.EjectRider();
        if (op != null) { _ejectedOperator = op; op.GetComponent<AiNavigation>()?.Patrol(); }
        if (IsBusy) DriverlessRun = true;
    }

    /// <summary>Called by a selector's pallet-jack run when it climbs off a flat jack mid-job.</summary>
    public void BeginDriverlessRun() { if (NeedsCharge) DriverlessRun = true; }

    /// <summary>Double speed on the vehicle's own NavMeshAgent while finishing a job driverless; back to normal after.</summary>
    private void UpdateDriverless()
    {
        if (DriverlessRun && !IsBusy) DriverlessRun = false;
        if (_agent == null) return;
        if (_baseAgentSpeed < 0f) _baseAgentSpeed = _agent.speed;
        float want = _baseAgentSpeed * SpeedMultiplier;
        if (!Mathf.Approximately(_agent.speed, want)) _agent.speed = want;
    }

    /// <summary>Right-click "Charge Battery": only for a free machine (nobody aboard, no job in hand).</summary>
    public bool CanRequestCharge => Slot != null && !Slot.IsOccupied && !IsBusy && _trip == null && _vacate == null && !WantsStation && !IsFull;

    // ── Driving itself to a charger ──────────────────────────────────────────────

    /// <summary>TWO DRIVERS ON ONE JACK (block 45, 2026-12-05, Kimberly Taylor / OG3500): a full jack left standing off a charger started a
    /// "park at a station" trip, and the selector who had just boarded it was given her next pick on that same jack. Both drove it at once
    /// (the trip to the charger at x 41, the pick run to the chep stack at x 4): every time one leg re-issued its destination the other's
    /// path flipped, the jack shuttled up and down the corridor for 19 game minutes and the no-progress watchdog handed the order back.
    /// A pick run's claim wins: the trip is dropped where it stands and the selector drives the jack. True = drop the trip now.</summary>
    private bool YieldToPickRun()
    {
        if (!PickRunHasJack()) return false;
        if (!NeedsCharge) _wantPark = false;
        Debug.Log($"[EquipmentBattery] {name}#{LinkId}: a selector's pick run took this jack - dropping the trip to the charger (the selector drives it now).");
        return true;
    }

    private IEnumerator ChargeTrip()
    {
        while (WantsStation && this != null)
        {
            if (YieldToPickRun()) break;
            // Already standing on a charger: just charge.
            if (Station != null || PalletJackParkingSpot.ChargerAt(BodyCentre) != null)
            {
                DismountIfNotStaying();
                while (WantsStation && !ChargedEnough) { if (ClaimedForWork()) break; yield return null; }
                FinishCharging();
                break;
            }

            var spot = PalletJackParkingSpot.FindNearestFree(BodyCentre, Slot);
            bool beside = false;
            if (spot == null)
            {
                spot = PalletJackParkingSpot.FindNearest(BodyCentre);
                beside = true;
            }
            if (spot == null)
            {
                if (!s_warnedNoStation)
                {
                    s_warnedNoStation = true;
                    UIToast.Show("Equipment needs charging but there are no MHE charging stations. Place one (Vehicles).");
                }
                yield return new WaitForSeconds(5f);
                continue;
            }

            if (!beside) { spot.Reserve(Slot); _reserved = spot; }
            Debug.Log($"[EquipmentBattery] {name}#{LinkId} ChargeTrip: heading for a station (beside={beside}) charge={Charge01:F2}");
            spot.ChargePose(Slot, false, out Vector3 park, out Vector3 fwd);
            park.y = transform.position.y;
            if (beside) park = PickQueueSpot(park, fwd);
            Vector3 approach = park - fwd * 3f;

            bool ok = false;
            yield return NavTo(approach, r => ok = r);
            Debug.Log($"[EquipmentBattery] {name}#{LinkId} ChargeTrip: NavTo approach ok={ok} at {transform.position}");
            if (YieldToPickRun()) break;
            if (!ok)
            {
                // Couldn't path there: try the bay itself directly (short hops fail on the mesh more than long ones).
                ThrottledLog.Warn("batt-nopath-" + name, $"[EquipmentBattery] {name}: no path to the charger approach - trying again shortly.");
                if (_reserved != null) { _reserved.Release(Slot); _reserved = null; }
                _slideRefusals++;
                yield return new WaitForSeconds(Mathf.Min(30f, 1f + 4f * _slideRefusals));
                continue;
            }
            // The approach point can sit off the mesh (a rack or another bay in the way), so the agent stopped at the nearest mesh point,
            // which may be 4-6 m from the bay. Navigate to the bay itself before the short hand-driven finish. Up to twice: a jack
            // that is still outside the hand-drive reach after one leg gets a second leg, not a refusal.
            for (int navTry = 0; navTry < 2 && !PickRunHasJack() && Flat(transform.position - park).magnitude > MaxHandDriveMeters - 0.5f; navTry++)
            {
                bool okBay = false;
                yield return NavTo(park, r => okBay = r);
            }
            if (YieldToPickRun()) break;
            yield return Face(fwd);
            yield return MoveStraight(park);
            // BAY CENTRE (Tad, 2026-11-16: "line up good"): the hand-driven finish lands exactly on the bay's park pose, so anything
            // more than a few tenths of a metre out means the slide was refused. Refuse the bay too, rather than count a jack
            // parked 1.5 m off centre as charging.
            if (Flat(transform.position - park).magnitude > BayCentreTolerance)
            {
                // The hand-driven finish refused (too far): the navigation step had not really arrived. Wait a little longer each time
                // (this logged 25+ warnings in a block when it retried every second) and go round again.
                if (_reserved != null) { _reserved.Release(Slot); _reserved = null; }
                _slideRefusals++;
                yield return new WaitForSeconds(Mathf.Min(30f, 1f + 4f * _slideRefusals));
                continue;
            }
            _slideRefusals = 0;
            Debug.Log($"[EquipmentBattery] {name}#{LinkId} ChargeTrip: reached the bay at {transform.position}");
            // A jack's helper must remain aboard while queued outside the station.
            if (!beside || !_helperTrip || Slot == null || !Slot.IsPalletJack) DismountIfNotStaying();

            if (beside)
            {
                // Wait beside it until a station frees up, then drive in (next loop pass).
                WaitingForCharger = true;
                float waitedGameMin = 0f;
                bool gaveUp = false;
                while (WantsStation && PalletJackParkingSpot.FindNearestFree(BodyCentre, Slot) == null)
                {
                    yield return new WaitForSeconds(2f);
                    waitedGameMin += GameClock.ToMinutes(2f) * (_time != null ? _time.TimeScale : 1f);   // WaitForSeconds(2) = 2 scaled seconds
                    // A stale flag (it charged somewhere / was already full) or a long wait with charge left: stop queueing and go
                    // back to work. Day 4 of block 1083: every machine sat bumper to bumper on the charger row, some at 100%.
                    if (Charge01 >= 0.95f ||
                        (waitedGameMin >= QueueGiveUpGameMinutes && Charge01 > QueueGiveUpMinCharge01))
                    {
                        Debug.LogWarning($"[EquipmentBattery] {Label} gave up waiting for a charger after {waitedGameMin:F0} game min at {Charge01:P0} - back to work.");
                        gaveUp = true;
                        break;
                    }
                }
                WaitingForCharger = false;
                _queueSpot = null;
                if (gaveUp)
                {
                    NeedsCharge = false;
                    _wantPark = false;
                    _switchTrip = false;
                    if (Slot != null && Slot.IsOccupied && _nav != null) _nav.SetTaskBusy(false);
                    break;
                }
                continue;
            }

            // Plugged in: charge to full (the Update above does the charging and the toast).
            float notThere = 0f;
            while (WantsStation && !ChargedEnough)
            {
                if (ClaimedForWork()) break;
                notThere = PalletJackParkingSpot.ChargerAt(BodyCentre) == null ? notThere + Time.deltaTime : 0f;
                if (notThere > 3f) break;   // got moved off the charger somehow: go round again
                yield return null;
            }
            if (ChargedEnough) { FinishCharging(); break; }
        }
        if (_reserved != null) { _reserved.Release(Slot); _reserved = null; }
        WaitingForCharger = false;
        _queueSpot = null;
        _switchTrip = false;   // a trip that ended without FinishCharging (job claimed) must not leave the flag set for the next charge
        _trip = null;
    }

    private Coroutine _yield;

    // ── Vacating a charged machine off its station ───────────────────────────────
    private Coroutine _vacate;
    private float _nextVacateCheck;
    private static readonly HashSet<EmployeeIdentity> s_helpers = new();
    private const float SideStep = 2.6f;          // from the bay's centre line to the spot beside it
    private const float VacateBoardTimeout = 90f;

    /// <summary>A free employee is on their way to / driving this charged machine off its station. Holds back new jobs for it.</summary>
    public bool VacatingBay { get; private set; }

    private EmployeeRole HelperRole => KindName == "REACH TRUCK" ? EmployeeRole.ReachTruckOperator
                                     : KindName == "DOCK STOCKER" ? EmployeeRole.DockStockerOperator
                                     : KindName == "SANITATION JACK" ? EmployeeRole.Sanitation
                                     : EmployeeRole.OrderSelector;

    private static bool HasAssignedTask(EmployeeIdentity e)
    {
        if (e == null || e.Record == null || string.IsNullOrEmpty(e.Record.employeeGuid)) return false;
        if (!ServiceLocator.TryGet(out WorkQueueSystem queue) || queue == null) return false;
        foreach (var t in queue.GetAllTasks())
            if (t != null && t.Type != WorkTaskType.ChargeMHE && t.Status == WorkTaskStatus.Assigned && t.AssignedToEmployeeGuid == e.Record.employeeGuid) return true;
        return false;
    }

    private EmployeeIdentity FindVacateHelper()
    {
        ServiceLocator.TryGet(out WorkQueueSystem queue);
        var role = HelperRole;
        EmployeeIdentity best = null;
        float bestD = float.MaxValue;
        foreach (var e in FindObjectsByType<EmployeeIdentity>())
        {
            if (e == null || !e.isActiveAndEnabled || e.Record == null) continue;
            // Prefer someone whose job is this kind of machine; with none free, any idle employee on foot will do (not the
            // guard, the boss, drivers...). Otherwise stations stay full of charged machines while others wait at 0%.
            bool matches = e.Record.role == role;
            if (!matches && (e.Record.role == EmployeeRole.Boss || e.Record.role == EmployeeRole.Security || e.Record.role == EmployeeRole.TruckDriver
                             || e.Record.role == EmployeeRole.Exterminator)) continue;
            if (e.Record.status != EmploymentStatus.Active || e.AssignedSlot != null || s_helpers.Contains(e)) continue;
            if (BreakService.IsOnBreak(e) || PorterService.IsBusy(e)) continue;   // on break: not sent on a charger errand
            if (!e.name.StartsWith("Employee_")) continue;   // not the portrait-booth clone
            var en = e.GetComponent<AiNavigation>();
            if (en != null && en.IsSeekingEquipment) continue;   // already on their way to a machine
            if (queue != null && !string.IsNullOrEmpty(e.Record.employeeGuid))
            {
                bool busy = false;
                foreach (var t in queue.GetAllTasks())
                    if (t != null && t.Status == WorkTaskStatus.Assigned && t.AssignedToEmployeeGuid == e.Record.employeeGuid) { busy = true; break; }
                if (busy) continue;
            }
            float d = Vector3.Distance(e.transform.position, transform.position) + (matches ? 0f : 1000f);   // same-role first
            if (d < bestD) { bestD = d; best = e; }
        }
        return best;
    }

    /// <summary>Beside the bay (left of it first), parked parallel to it, on a spot no other machine or charger occupies.</summary>
    private Vector3 PickSideSpot(Vector3 bayPark)
    {
        Vector3 side = Vector3.Cross(Vector3.up, transform.forward).normalized;
        Vector3[] cands = { bayPark - side * SideStep, bayPark + side * SideStep };
        foreach (var c in cands)
        {
            bool free = PalletJackParkingSpot.ChargerAt(c) == null;
            foreach (var o in s_all)
                if (free && o != null && o != this && Vector3.Distance(Flat(o.BodyCentre), Flat(c)) < 2.2f) free = false;
            if (free) return c;
        }
        return cands[0];
    }

    /// <summary>Throttled: pick a free employee for this machine (to take it to a charger when <paramref name="charge"/>, else to pull it
    /// off its station) and send them. No one free -> nothing moves; it is tried again a few seconds later.</summary>
    private void StartHelperTask(bool charge)
    {
        if (Time.time < _nextVacateCheck) return;
        _nextVacateCheck = Time.time + 3f;
        var helper = FindVacateHelper();
        if (helper != null) _vacate = StartCoroutine(VacateTrip(helper, charge));
    }

    private IEnumerator VacateTrip(EmployeeIdentity helper, bool charge)
    {
        VacatingBay = true;
        _helperTrip = true;
        _designatedHelper = helper;
        HangoutService.StopFor(helper);
        s_helpers.Add(helper);
        // The bay it is standing on NOW: once the helper boards, the vehicle's navigation wakes up and starts to drift.
        var bay = Station != null ? Station : PalletJackParkingSpot.ChargerAt(BodyCentre);
        var helperNav = helper.GetComponent<AiNavigation>();
        if (helperNav != null && helperNav.IsSeekingEquipment)
        {
            // SeekEquipment ignores a second request: they are already heading for another machine.
            VacatingBay = false; _helperTrip = false; _designatedHelper = null; s_helpers.Remove(helper); _vacate = null;
            var early = _onHelperDone; _onHelperDone = null; early?.Invoke();
            yield break;
        }
        helperNav?.SeekEquipment(Slot);

        float t = 0f;
        while (this != null && helper != null && t < VacateBoardTimeout && Slot != null
               && Slot.CurrentOperator != helper && !Slot.IsOccupied)
        {
            t += Time.deltaTime;
            // They were given work (or climbed on another machine) on the way: let someone else do this.
            if (helper.AssignedSlot != null || HasAssignedTask(helper)) break;
            // A selector's pick run took this jack: it is not free to be driven to a charger any more.
            if (PickRunHasJack()) break;
            yield return null;
        }

        // The helper is aboard, but if a pick run claimed the jack they boarded for THAT, not for this errand (CRITICAL, Tad 2026-11-04:
        // a selector idle beside an unmanned jack was sent to fetch it, claimed it for an order, boarded - and this trip then drove the
        // jack to a charger mid-pick, leaving the selector to walk back across the warehouse with the case in hand).
        bool boarded = this != null && helper != null && Slot != null && Slot.CurrentOperator == helper && !PickRunHasJack();
        if (boarded)
        {
            // Boarding switched the vehicle's own patrol on (GoActive): stop it at once, this employee drives it from here.
            if (_agent != null && _agent.isActiveAndEnabled) { _agent.isStopped = true; _agent.ResetPath(); }
            if (_nav != null) { _nav.CancelSeekPosition(); _nav.SetTaskBusy(true); }

            if (charge)
            {
                _trip = StartCoroutine(ChargeTrip());   // drives to a station, parks, then the driver steps off (DismountOperator)
                while (this != null && _trip != null) yield return null;
            }
            else
            {
                if (bay != null)
                {
                    PalletJackParkingSpot.ReleaseJack(Slot);
                    // Left of the station, else right, else in front - and only if nothing physical is there; else the
                    // nearest empty staging lane. Never on top of, or inside, anything.
                    if (MheParking.TryFindSpot(this, bay, out var spot))
                    {
                        bool ok = false;
                        yield return NavTo(spot.Pos, r => ok = r);
                        if (ok && Slot != null && Slot.CurrentOperator == helper)
                        {
                            // The agent stops ~1 m short of its target: finish the last stretch by hand so the machine ends up
                            // exactly on the spot (parallel to the station, not half on its pad), then square it up.
                            Vector3 toSpot = spot.Pos - transform.position; toSpot.y = 0f;
                            if (toSpot.magnitude > 0.05f) { yield return Face(toSpot); yield return MoveStraight(spot.Pos); }
                            yield return Face(spot.Forward);
                        }
                    }
                    else
                    {
                        SystemsLogWindow.LogWarning($"{LogLinks.Equipment(LinkId, Label)} is charged but has nowhere clear to be parked " +
                                                    "(both sides, the front and every staging lane are taken).");
                    }
                }

                if (Slot != null && Slot.CurrentOperator == helper)
                {
                    if (_nav != null)
                    {
                        _nav.SetTaskBusy(false);   // NavTo parked the vehicle's navigation; the operator keeps the machine (no patrol: IdleRoutine decides)
                    }
                }
            }
        }
        else if (helper != null && helperNav != null)
        {
            // Never got aboard (someone else took it, they were given work, or it timed out). Only walk them back to their
            // patrol when they are actually free - never yank someone off a job or a machine.
            if (helper.AssignedSlot == null && !HasAssignedTask(helper)) helperNav.Patrol();
            if (!NeedsCharge) _wantPark = false;
        }

        VacatingBay = false;
        _helperTrip = false;
        _designatedHelper = null;
        if (helper != null) s_helpers.Remove(helper);
        _vacate = null;
        var done = _onHelperDone; _onHelperDone = null;
        done?.Invoke();
    }
    private bool IdleAndFree => Slot != null && !Slot.IsOccupied && !IsBusy;

    /// <summary>A selector's pick run holds this pallet jack. Nothing else may drive it to a charger or a bay while that is true.</summary>
    private bool PickRunHasJack() => Slot != null && (Slot.IsSanitationJack ? PorterService.IsWorking(Slot) : Slot.IsPalletJack && OrderSelectionTaskDriver.IsJackClaimed(Slot));

    private bool AnotherMachineWaiting()
    {
        // Also a machine that NEEDS a charge and is still on its way (no bay yet): waiting only counted once it was queued beside a full
        // row, so a dead dock stocker drove up to a row of 100% jacks and nobody moved them (Tad, 2026-11-07).
        foreach (var o in s_all)
            if (o != null && o != this && (o.WaitingForCharger || (o.NeedsCharge && o.Station == null && !o.IsCharging))) return true;
        return false;
    }

    /// <summary>Pulls a full, idle machine out of its charging bay to a spot in front of and between the bays (off the
    /// waiting line, which runs straight out from the bay's open end), so a waiting machine can drive in.</summary>
    private IEnumerator YieldBay(PalletJackParkingSpot spot)
    {
        spot.ChargePose(Slot, false, out Vector3 park, out Vector3 fwd);
        Vector3 side = Vector3.Cross(Vector3.up, fwd).normalized;
        Vector3 target = park - fwd * QueueFirstGap + side * 2.5f;
        target.y = transform.position.y;
        PalletJackParkingSpot.ReleaseJack(Slot);
        bool ok = false;
        yield return NavTo(target, r => ok = r, () => !IdleAndFree || NeedsCharge);
        if (ok && IdleAndFree) yield return Face(fwd);
        _yield = null;
    }

    private Vector3? _queueSpot;
    // 7 m (was 4.5): the old first queue spot sat on the bay line, right where the neighbouring bays' approach paths cross, so a
    // queued machine blocked the very bay it was waiting for (block 1083 day 4 jam). Back past the approach points (park - fwd*3).
    private const float QueueFirstGap = 7f;      // from the bay's charge spot back past its open end
    private const float QueueSpacing = 3.6f;     // one machine length between waiting machines

    /// <summary>Every station taken: wait in a line at the station's OPEN end (behind its bay, never across the
    /// neighbouring bays, which sit only ~5 m apart), each waiting machine on its own spot.</summary>
    private Vector3 PickQueueSpot(Vector3 bayPark, Vector3 fwd)
    {
        for (int k = 0; k < 12; k++)
        {
            Vector3 cand = bayPark - fwd * (QueueFirstGap + k * QueueSpacing);
            bool taken = false;
            foreach (var o in s_all)
            {
                if (o == null || o == this) continue;
                if (o._queueSpot.HasValue && Vector3.Distance(Flat(o._queueSpot.Value), Flat(cand)) < 1.5f) { taken = true; break; }
                if (!o.OnChargeTrip && Vector3.Distance(Flat(o.BodyCentre), Flat(cand)) < 1.5f) { taken = true; break; }
            }
            if (!taken) { _queueSpot = cand; return cand; }
        }
        _queueSpot = bayPark - fwd * QueueFirstGap;
        return _queueSpot.Value;
    }

    /// <summary>Someone took the machine for a job while it only wanted to park (not a flat battery): stop wanting a station.</summary>
    private bool ClaimedForWork()
    {
        if (NeedsCharge) return false;
        if (_idleCharge)
        {
            // Plugged in only because there was nothing to do: leave the moment a job shows up (the driver stays aboard).
            if (!IsBusy) return false;
            _wantPark = false;
            return true;
        }
        if (!IsBusy && !(Slot != null && Slot.IsOccupied)) return false;
        _wantPark = false;
        return true;
    }

    private void FinishCharging()
    {
        NeedsCharge = false;
        _wantPark = false;
        _switchTrip = false;
        // The driver who stayed aboard while it charged just carries on (Tad, 2026-10-18).
        if (Slot != null && Slot.IsOccupied)
        {
            // Stay parked on the charger with navigation off: no patrol. Jobs reach them through the task controllers, and
            // IdleRoutine moves them off the charger if there is still nothing to do.
            if (_nav != null) _nav.SetTaskBusy(false);
            return;
        }
        // Call an operator back: the one this machine ejected if they are still free, else the nearest idle
        // operator of this machine's type. (The placement broadcast below only reaches operators hired this
        // session - anyone loaded from a save never hears it, which left the charged truck standing empty.)
        CallDriverBack();
    }

    private EmployeeIdentity _ejectedOperator;
    private float _wrongRiderTime;

    private EmployeeIdentity PickOperatorToRecall()
    {
        EmployeeRole role = KindName == "REACH TRUCK" ? EmployeeRole.ReachTruckOperator
                          : KindName == "DOCK STOCKER" ? EmployeeRole.DockStockerOperator
                          : (EmployeeRole)(-1);
        if ((int)role < 0) return null;
        bool Free(EmployeeIdentity e) => e != null && e.isActiveAndEnabled && e.Record != null && e.Record.role == role &&
                                         e.Record.status == EmploymentStatus.Active && e.AssignedSlot == null &&
                                         !BreakService.IsOnBreak(e) &&   // on break: the machine waits for them
                                         e.name.StartsWith("Employee_");   // not the portrait-booth clone
        if (Free(_ejectedOperator)) return _ejectedOperator;
        EmployeeIdentity best = null;
        float bestD = float.MaxValue;
        foreach (var e in FindObjectsByType<EmployeeIdentity>())
        {
            if (!Free(e)) continue;
            float d = Vector3.Distance(e.transform.position, transform.position);
            if (d < bestD) { bestD = d; best = e; }
        }
        return best;
    }

    /// <summary>Drives the vehicle under its own NavMeshAgent to near <paramref name="target"/>, then parks its navigation again.</summary>
    private IEnumerator NavTo(Vector3 target, System.Action<bool> done, System.Func<bool> abort = null)
    {
        if (Vector3.Distance(Flat(transform.position), Flat(target)) < 1.5f) { done(true); yield break; }
        // Charge / park trips: a plain NavMeshAgent leg (2026-11-20 rework). Arrival tolerance 1.8 m: park / charge spots sit against walls
        // and the hand-driven finish (MoveStraight) covers the last stretch.
        if (_nav != null) { _nav.CancelSeekPosition(); _nav.SetTaskBusy(true); }
        _inNavTo = true;
        bool ok = false;
        // A selector's pick run that claims this jack mid-trip owns it from then on: the leg ends at once (see YieldToPickRun).
        System.Func<bool> stop = () => (abort != null && abort()) || PickRunHasJack();
        yield return GameCore.Actors.MheTravel.Leg(transform, target, "battery trip", r => ok = r, 1.8f, stop, this);
        _inNavTo = false;
        if (this == null) { done(false); yield break; }
        if (_nav != null) _nav.SetTaskBusy(false);
        if (!IsBusy) ParkNav();
        done(ok && Flat(transform.position - target).magnitude <= 3f);
    }

    private bool _inNavTo;
    private float _tripNavStray;
    private int _slideRefusals;

    private void ParkNav()
    {
        if (_nav == null) return;
        _nav.CancelSeekPosition();
        _nav.SetTaskBusy(false);
        // Unmanned machines run no navigation at all. With a driver aboard the driver is remembered, so the task controllers
        // (which just re-enable the component for their NavMesh legs) wake it correctly instead of finding it "parked".
        if (Slot != null && Slot.IsOccupied) _nav.GoIdleKeepOperator();
        else _nav.GoIdle();
    }

    /// <summary>Dock stockers keep their original finishing moves (their pivot is near the front, so a motor turn about the root swung the body
    /// through the next door pocket - block 17); the anti-clip guard still covers them.</summary>
    private bool HandFinish => Slot != null && !Slot.IsPalletJack && GetComponent<GameCore.Actors.ReachTruckOperator>() == null;

    private IEnumerator Face(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) yield break;
        if (HandFinish)
        {
            Quaternion goal = Quaternion.LookRotation(dir.normalized);
            while (this != null && Quaternion.Angle(transform.rotation, goal) > 0.5f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, TripTurnSpeed * Time.deltaTime);
                yield return null;
            }
            if (this != null) transform.rotation = goal;
            yield break;
        }
        yield return GameCore.Actors.MheTravel.Turn(transform, dir, TripTurnSpeed);
    }

    /// <summary>The longest hop the hand-driven finish may cover. It exists to park the last metre or two exactly on a spot; the
    /// navigation step is meant to have done everything else. When that step reports "arrived" without having (a partial path, "no
    /// progress ... treating as arrived"), a long MoveStraight slid the whole machine across the dock like a hockey puck, with no path and
    /// no turning (Tad, 2026-10-31). Beyond this distance the slide is refused and the trip simply tries its navigation again.</summary>
    private const float MaxHandDriveMeters = 4.5f;
    private const float BayCentreTolerance = 0.3f;   // metres: a charging jack must sit this close to its bay's park pose

    private IEnumerator MoveStraight(Vector3 target)
    {
        target.y = transform.position.y;
        if (Flat(transform.position - target).magnitude > MaxHandDriveMeters)
        {
            ThrottledLog.Warn("batt-slide-" + name, $"[EquipmentBattery] {name}: not sliding {Flat(transform.position - target).magnitude:0.0} m by hand - that is a navigation job. Trying the path again.");
            yield break;
        }
        if (HandFinish)
        {
            while (this != null && Vector3.Distance(Flat(transform.position), Flat(target)) > 0.02f)
            {
                transform.position = Vector3.MoveTowards(transform.position, target, TripDriveSpeed * Time.deltaTime);
                yield return null;
            }
            if (this != null) transform.position = target;
            yield break;
        }
        yield return GameCore.Actors.MheTravel.Straight(transform, target, TripDriveSpeed);
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // ── Notifications, persistence, clicks ───────────────────────────────────────

    /// <summary>Log line + toast when a machine finishes charging (Tad: the toast may go later; if it does, call
    /// SystemsLogWindow.LogSystem here instead so the log line stays).</summary>
    private void AnnounceFull()
    {
        string letter = Station != null ? Station.GetComponent<MHEStationLetter>()?.Letter : null;
        string where = string.IsNullOrEmpty(letter) ? "on its charger" : $"at Station {letter}";
        // no toast / log line: every toast is also written to the Systems Log, and "fully charged" is not worth a log entry
    }

    private void LoadCharge()
    {
        _loaded = true;
        if (_po == null) _po = GetComponent<PlacedObject>();
        string cd = _po != null ? _po.customData : null;
        bool haveCap = false;
        if (!string.IsNullOrEmpty(cd) && cd.StartsWith(Key))
        {
            // "batt=0.4310;cap=10.20;need" - segments in any order after the first.
            foreach (var seg in cd.Split(';'))
            {
                if (seg.StartsWith(Key))
                {
                    if (float.TryParse(seg.Substring(Key.Length), System.Globalization.NumberStyles.Float,
                                       System.Globalization.CultureInfo.InvariantCulture, out float c))
                        Charge01 = Mathf.Clamp01(c);
                }
                else if (seg.StartsWith(CapKey))
                {
                    if (float.TryParse(seg.Substring(CapKey.Length), System.Globalization.NumberStyles.Float,
                                       System.Globalization.CultureInfo.InvariantCulture, out float cap) && cap >= 1f)
                    { CapacityHours = cap; haveCap = true; }
                }
                else if (seg == NeedTag.TrimStart(';')) NeedsCharge = true;   // saved mid-charge / on its way: finish charging before anyone boards
            }
        }
        Condition?.Load(cd);
        // A new machine (or one saved before batteries had a size): roll its own.
        if (!haveCap) CapacityHours = Mathf.Round(Random.Range(MinCapacityHours, MaxCapacityHours) * 10f) / 10f;
        if (!BatteriesEnabled) { Charge01 = 1f; NeedsCharge = false; }   // batteries off: a flat / charging save loads full
        _savedCharge = Charge01;
        _savedNeed = NeedsCharge;
        if (IsDead) NeedsCharge = true;   // saved flat: still needs its trip to a charger
        WriteCustomData();
    }

    private const string NeedTag = ";need";
    private const string CapKey = "cap=";
    private bool _savedNeed;

    private void WriteCustomData()
    {
        if (_po == null) return;
        if (!string.IsNullOrEmpty(_po.customData) && !_po.customData.StartsWith(Key)) return;   // someone else's field
        _po.customData = Key + Charge01.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture)
                       + ";" + CapKey + CapacityHours.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                       + (NeedsCharge ? NeedTag : "") + (Condition != null ? Condition.Save() : "");
    }

    /// <summary>Writes the charge (and the needs-charge flag) into customData every 0.2% so a save always has it
    /// (only if customData is ours). "batt=0.4310;cap=10.2;need" = charge, battery size, charging / on its way to charge.</summary>
    private void SaveCharge()
    {
        if (_po == null) return;
        bool worn = Condition != null && Condition.TakeDirty();
        if (!worn && Mathf.Abs(Charge01 - _savedCharge) < 0.002f && _savedNeed == NeedsCharge) return;
        _savedCharge = Charge01;
        _savedNeed = NeedsCharge;
        WriteCustomData();
    }

    /// <summary>Plain left-click on the machine toggles its battery panel (shift-click is the follow camera's).</summary>
    private void HandleClick()
    {
        if (!WorldClickPick.LeftClick) return;
        if (EmployeeHighlighter.ShiftHeld) return;
        if ((EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) || UIInputGuard.IsPointerOverUIToolkit()) return;
        if (_cam == null) _cam = Camera.main;
        if (_cam == null) return;
        var ray = _cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (!WorldClickPick.Raycast(ray, out var hit)) return;
        if (WorldClickPick.IsOrderPallet(hit)) return;   // the pallet on the forks opens its own pick-progress card
        if (hit.collider.GetComponentInParent<EquipmentBattery>() != this) return;
        EquipmentBatteryPanels.Instance.Toggle(this);
    }

}
