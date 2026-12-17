using UnityEngine;
using System.Linq;
using System.Collections.Generic;
using GameCore.Events;

/// <summary>
/// Lives on the guard shack prefab. Manages the yard: assigns door numbers at startup,
/// picks free docks, spawns trucks, tracks active count.
///
/// The guard shack prefab must have three named child GameObjects:
///   "SpawnPoint" — where trucks appear on the inbound road
///   "GateStop"   — where the truck idles for the guard inspection
///   "ExitPoint"  — off-screen departure point where the truck despawns
///
/// truckPrefab is the only Inspector assignment needed; everything else is derived
/// from the guard shack's own transform and named children.
/// </summary>
public class TruckYardManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject truckPrefab;
    [SerializeField] private GameObject guardPrefab;

    [Header("Gate queue")]
    [Tooltip("Spacing between trucks queued behind the gate (≈ trailer length + ~2m gap).")]
    [SerializeField] private float queueSpacing = 16f;

    private readonly List<TruckController> _gateQueue = new();

    private Transform       _spawnPoint;
    private Transform       _gateStop;
    private Transform       _gateEnterNoTurn;
    private Transform       _gateLeaveNoTurn;
    private Transform       _exitPoint;
    private Transform       _doorWaitPoint;
    private Transform       _guardAnchors;
    private GuardController _guard;
    private Gate_Open_Close _gateArm;
    private int             _activeTrucks;

    private void Awake()
    {
        // Search recursively for the anchors to be robust against hierarchy changes
        _spawnPoint      = FindDeepChild("SpawnPoint");
        _gateStop        = FindDeepChild("GateStop");
        _gateEnterNoTurn = FindDeepChild("GateEnterNoTurn");
        _gateLeaveNoTurn = FindDeepChild("GateLeaveNoTurn");
        _exitPoint       = FindDeepChild("ExitPoint");
        // Where a truck parks to wait when every door is occupied at arrival — Tad's spec: through the
        // gate, turn right, a big loop, ~40m from the warehouse FACING it. Optional like
        // GateEnterNoTurn/GateLeaveNoTurn above (no warning if missing) — a yard without one just falls
        // back to the old immediate-turnaround behavior (see TruckController.BeginDoorWait).
        _doorWaitPoint   = FindDeepChild("DoorWaitPoint");
        _guardAnchors    = FindDeepChild("GuardAnchors");

        if (_spawnPoint == null) Debug.LogWarning("[TruckYardManager] 'SpawnPoint' child not found in hierarchy.");
        if (_gateStop   == null) Debug.LogWarning("[TruckYardManager] 'GateStop' child not found in hierarchy.");
        if (_exitPoint  == null) Debug.LogWarning("[TruckYardManager] 'ExitPoint' child not found in hierarchy.");
    }

    private Transform FindDeepChild(string childName)
    {
        // Check direct first for performance
        var direct = transform.Find(childName);
        if (direct != null) return direct;
        
        // Check under TruckAnchors
        var truck = transform.Find("TruckAnchors");
        if (truck != null)
        {
            var found = truck.Find(childName);
            if (found != null) return found;
        }
        
        // Check under GuardAnchors
        var guard = transform.Find("GuardAnchors");
        if (guard != null)
        {
            var found = guard.Find(childName);
            if (found != null) return found;
        }

        return null;
    }

    private void Start()
{
        AssignDoorNumbers();
        SpawnGuard();

        // Subscribe to object placement/deletion to re-assign door numbers dynamically
        var eventManager = GameCore.Events.EventManager.Instance;
        if (eventManager != null)
        {
            eventManager.Subscribe<PlacedObject>(GameEvents.Build.OnObjectPlaced, OnObjectPlacedOrDeleted);
            eventManager.Subscribe<PlacedObject>(GameEvents.Build.OnObjectDeleted, OnObjectPlacedOrDeleted);
        }
    }

    private void OnDestroy()
    {
        var eventManager = GameCore.Events.EventManager.Instance;
        if (eventManager != null)
        {
            eventManager.Unsubscribe<PlacedObject>(GameEvents.Build.OnObjectPlaced, OnObjectPlacedOrDeleted);
            eventManager.Unsubscribe<PlacedObject>(GameEvents.Build.OnObjectDeleted, OnObjectPlacedOrDeleted);
        }
    }

    private void OnObjectPlacedOrDeleted(string eventId, PlacedObject placedObj)
    {
        // Re-assign door numbers whenever any object is placed/deleted
        // (specifically for shipping doors, but harmless to run always)
        AssignDoorNumbers();
    }

    // ── Public API ────────────────────────────────────────────────────────────

    public int ActiveTrucks => _activeTrucks;

    /// <summary>Guard-shack stop position (where trucks pause for inspection). Null if missing.</summary>
    public Vector3? GuardShackStop => _gateStop != null ? (Vector3?)_gateStop.position : null;

    /// <summary>Yard exit position (where trucks leave the scene). Null if missing.</summary>
    public Vector3? YardExit => _exitPoint != null ? (Vector3?)_exitPoint.position : null;

    /// <summary>GuardAnchors/ExitPost — where a fired employee stops to wave. Null if missing.</summary>
    public Vector3? GuardExitPost => Pos(DeepFind(transform, "ExitPost"));

    /// <summary>GS_Main — the guard-shack body a fired employee faces while waving. Null if missing.</summary>
    public Vector3? GuardShackMain => Pos(DeepFind(transform, "GS_Main"));

    // ── Persistence API ───────────────────────────────────────────────────────

    /// <summary>The truck prefab used to spawn trucks. Exposed for TruckPersistenceService.</summary>
    public GameObject TruckPrefab => truckPrefab;

    /// <summary>Gate-stop waypoint position (Null if guard shack absent).</summary>
    public Vector3? GateStopPosition => _gateStop != null ? (Vector3?)_gateStop.position : null;

    /// <summary>GateEnterNoTurn waypoint position.</summary>
    public Vector3? GateEnterNoTurnPosition => _gateEnterNoTurn != null ? (Vector3?)_gateEnterNoTurn.position : null;

    /// <summary>GateLeaveNoTurn waypoint position.</summary>
    public Vector3? GateLeaveNoTurnPosition => _gateLeaveNoTurn != null ? (Vector3?)_gateLeaveNoTurn.position : null;

    /// <summary>Exit-point waypoint position.</summary>
    public Vector3? ExitWaypointPosition => _exitPoint != null ? (Vector3?)_exitPoint.position : null;

    /// <summary>The guard controller at the gate. May be null if no guard is present.</summary>
    public GuardController Guard => _guard;

    // ── Employee cars (EmployeeCarService) come in the same way trucks do ──────
    /// <summary>The yard spawn point trucks appear at (cars use it too).</summary>
    public Transform SpawnPointTransform => _spawnPoint;

    /// <summary>The inbound gate arm (externally controlled). Null if the shack has none.</summary>
    public Gate_Open_Close GateArm => _gateArm;

    /// <summary>The OUTBOUND gate arm (Gate_Arm_Base2). It only reacts to NavMesh agents, never to employee cars (no collider), so
    /// <see cref="EmployeeCar"/> raises and lowers it itself. Null if the shack has none.</summary>
    public Gate_Open_Close ExitArm
    {
        get
        {
            if (_exitArm == null) { var t = transform.Find("Gate_Arm_Base2"); if (t != null) _exitArm = t.GetComponent<Gate_Open_Close>(); }
            return _exitArm;
        }
    }
    private Gate_Open_Close _exitArm;

    /// <summary>Trucks still waiting in the gate line.</summary>
    public int GateQueueCount => _gateQueue.Count;

    private readonly Dictionary<TruckController, System.Action> _clearedGateHandlers = new();

    /// <summary>
    /// Wires a restored truck into this yard manager — injects waypoints and callbacks,
    /// subscribes to the gate-clear event, increments the active-truck counter, and
    /// optionally queues the truck in the gate queue (for trucks saved mid-queue).
    /// Call this for every truck restored by TruckPersistenceService before calling
    /// <see cref="FinalizeGateQueue"/> once all trucks have been registered.
    /// </summary>
    /// <param name="ctrl">The freshly-restored truck.</param>
    /// <param name="addToGateQueue">True if the truck was in Queuing/GuardCheck state at
    /// save time and should be added back to the physical gate queue.</param>
    public void RegisterRestoredTruck(TruckController ctrl, bool addToGateQueue)
    {
        ctrl.Init(
            GateStopPosition,
            GateEnterNoTurnPosition,
            GateLeaveNoTurnPosition,
            ExitWaypointPosition,
            _guard,
            OnTruckExited,
            _doorWaitPoint,
            _gateArm
        );

        // Remove old handler if present using the dictionary lookup (lambdas aren't equal otherwise)
        if (_clearedGateHandlers.TryGetValue(ctrl, out var oldHandler))
        {
            ctrl.OnClearedGate -= oldHandler;
        }
        
        System.Action handler = () => OnTruckClearedGate(ctrl);
        _clearedGateHandlers[ctrl] = handler;
        ctrl.OnClearedGate += handler;

        _activeTrucks++;

        if (addToGateQueue)
        {
            if (!_gateQueue.Contains(ctrl))
                _gateQueue.Add(ctrl);
        }
    }

    /// <summary>
    /// Re-lays the gate queue after all restored trucks have been registered via
    /// <see cref="RegisterRestoredTruck"/>. Assigns correct slot positions to all queued trucks.
    /// </summary>
    public void FinalizeGateQueue() => LayoutQueue();

    private static Vector3? Pos(Transform t) => t != null ? (Vector3?)t.position : null;

    private static Transform DeepFind(Transform parent, string childName)
    {
        foreach (Transform c in parent)
        {
            if (c.name == childName) return c;
            var r = DeepFind(c, childName);
            if (r != null) return r;
        }
        return null;
    }

    public void ResetYard()
    {
        _activeTrucks = 0;
        _gateQueue.Clear();
        _guard = null;
        foreach (var dock in DockSlot.All)
        {
            dock.Release();
        }
        
        // Find EVERY truck in the scene, even those that lost their controller or identity
        var trucks = TruckController.ActiveTrucks();
        foreach (var t in trucks)
        {
            if (t != null && t.gameObject != null) DestroyImmediate(t.gameObject);
        }

        // Cleanup any orphaned "(Clone)" trucks, named instances, OR GUARDS that might be missing scripts
        var allGOs = Object.FindObjectsByType<GameObject>();
        foreach (var go in allGOs)
        {
            if (go == null) continue;
            string n = go.name;
            if (n.Contains("Truck_SavageDev") || n.Contains("Truck→Door") || n.Contains("Truck→PO_") || n == "Guard")
            {
                DestroyImmediate(go);
            }
        }
    }

    public void SpawnNextTruck()
    {
        SpawnNextTruck(null);
    }

    /// <summary>
    /// Always spawns the truck now — per Tad's spec, a driver who shows up on time doesn't get turned
    /// away sight unseen just because every door happens to be busy. If a door is free it docks exactly
    /// as before; if not, it still queues at the gate, gets inspected, and drives on to park at the
    /// yard's door-wait spot (see TruckController.AssignAndGoWaitForDoor/BeginDoorWait), where it waits
    /// until one frees up — governed by TruckController's unified 8-hour inbound dwell clock
    /// (UpdateInboundDwellClock), which degrades vendor standing gradually at 2/4/6 hours and only
    /// loses the load outright at 8 hours if nothing has come off the trailer yet.
    ///
    /// Only returns false for a genuine spawn failure (missing prefab/spawn point) or a duplicate PO
    /// already in the yard — "no free door" is no longer one of those cases.
    /// </summary>
    public bool SpawnNextTruck(GameCore.Inventory.ShipmentData shipment)
    {
        if (truckPrefab == null) { Debug.LogError("[TruckYardManager] Truck Prefab not assigned."); return false; }
        if (_spawnPoint == null) { Debug.LogError("[TruckYardManager] SpawnPoint child missing from guard shack."); return false; }

        var dock = FindFreeDock();

        var go  = Instantiate(truckPrefab, ClearSpawnPosition(), _spawnPoint.rotation);
        go.name = shipment != null
            ? $"Truck→PO_{shipment.PONumber}"
            : (dock != null ? $"Truck→Door{dock.DoorNumber}" : "Truck→WaitingForDoor");

        var ctrl = go.GetComponent<TruckController>() ?? go.AddComponent<TruckController>();

        Vector3? gatePos       = _gateStop        != null ? (Vector3?)_gateStop.position        : null;
        Vector3? enterNoTurn   = _gateEnterNoTurn != null ? (Vector3?)_gateEnterNoTurn.position : null;
        Vector3? leaveNoTurn   = _gateLeaveNoTurn != null ? (Vector3?)_gateLeaveNoTurn.position : null;
        Vector3? exitPos       = _exitPoint       != null ? (Vector3?)_exitPoint.position       : null;

        ctrl.Init(gatePos, enterNoTurn, leaveNoTurn, exitPos, _guard, OnTruckExited, _doorWaitPoint, _gateArm);
        ctrl.OnClearedGate += () => OnTruckClearedGate(ctrl);
        ReportRouteGaps(go.name, dock != null ? (Vector3?)dock.transform.position : null);

        if (shipment != null)
        {
            ctrl.LoadShipment(shipment);
        }

        if (dock != null)
        {
            ctrl.AssignAndGo(dock);

            // Guard shack announcement — only for the "found a door immediately" case; the no-door
            // case gets its own announcement from TruckController.BeginWaitingForDoor once the truck
            // actually reaches the side lot and the 1-hour countdown starts.
            if (shipment != null)
            {
                int pallets = shipment.LineItems.Count; // one ShipmentLineItem per pallet (see SchedulerPanel.PalletCountForPO)
                int critical = GameCore.Inventory.CriticalStockCheck.CountCriticalLines(
                    shipment.LineItems.Select(li => li.SkuId));
                string criticalPhrase = critical > 0
                    ? $"There are {critical} potential scratch(es) on this load."
                    : "Looks like replenishment stock, nothing critical.";
                SystemsLogWindow.LogGuard(
                    $"{LogLinks.Po(shipment.PONumber)} inbound to {LogLinks.Door(dock.DoorNumber, shipment.PONumber)} — " +
                    $"{pallets} pallet(s). {criticalPhrase}");
            }
        }
        else
        {
            ctrl.AssignAndGoWaitForDoor();
        }

        if (_gateStop != null)
        {
            _gateQueue.Add(ctrl);
            LayoutQueue();   // assigns this truck its slot and re-lays the line
        }

        _activeTrucks++;
        return true;
    }

    /// <summary>
    /// Spawns an OUTBOUND truck targeting a SPECIFIC door (unlike SpawnNextTruck, which takes
    /// whichever free dock is available — an outbound pickup has to go to the door its order(s)
    /// were staged at, per DoorAssignmentService's "guard shack" routing). Arrives empty (no
    /// LoadShipment call) and is marked IsOutbound so TruckController's Docked-state fallback logic
    /// waits to be loaded instead of reading "still empty" as "nothing to do, depart" the way an
    /// inbound trailer does. Returns false (and spawns nothing) only if that door doesn't exist.
    ///
    /// A BUSY door no longer stops the driver coming (Tad, 2026-09-23: "they should always show up").
    /// It used to return false, and the dispatcher simply skipped the appointment every hour until its
    /// block was swept as a no-show — so one inbound trailer parked long at a door silently erased
    /// every outbound pickup booked behind it. Now the truck arrives anyway, parks in the side lot,
    /// and backs in the moment its own door frees (TruckController.UpdateWaitingForDoor).
    /// </summary>
    public bool SpawnOutboundTruck(int doorNumber, string appointmentId = null)
    {
        if (truckPrefab == null) { Debug.LogError("[TruckYardManager] Truck Prefab not assigned."); return false; }
        if (_spawnPoint == null) { Debug.LogError("[TruckYardManager] SpawnPoint child missing from guard shack."); return false; }

        var door = DockSlot.All.FirstOrDefault(d => d != null && d.DoorNumber == doorNumber);
        if (door == null)
        {
            Debug.LogWarning($"[TruckYardManager] Door {doorNumber} not found — outbound truck not spawned.");
            return false;
        }
        if (HasOutboundTruckFor(doorNumber, appointmentId)) return false; // already on its way / here

        var dock = door.IsOccupied ? null : door;

        var go  = Instantiate(truckPrefab, ClearSpawnPosition(), _spawnPoint.rotation);
        go.name = $"Truck→Outbound_Door{doorNumber}";

        var ctrl = go.GetComponent<TruckController>() ?? go.AddComponent<TruckController>();

        Vector3? gatePos     = _gateStop        != null ? (Vector3?)_gateStop.position        : null;
        Vector3? enterNoTurn = _gateEnterNoTurn != null ? (Vector3?)_gateEnterNoTurn.position : null;
        Vector3? leaveNoTurn = _gateLeaveNoTurn != null ? (Vector3?)_gateLeaveNoTurn.position : null;
        Vector3? exitPos     = _exitPoint       != null ? (Vector3?)_exitPoint.position       : null;

        ctrl.Init(gatePos, enterNoTurn, leaveNoTurn, exitPos, _guard, OnTruckExited, null, _gateArm);
        ctrl.OnClearedGate += () => OnTruckClearedGate(ctrl);
        ReportRouteGaps(go.name, door.transform.position);

        ctrl.SetOutbound(doorNumber, appointmentId);
        if (dock != null)
        {
            ctrl.AssignAndGo(dock);
            SystemsLogWindow.LogGuard($"{LogLinks.Appointment(appointmentId, OutboundWhoFor(appointmentId))} " +
                                      $"driver here for pickup — heading to {LogLinks.Door(doorNumber, appointmentId)}.");
        }
        else
        {
            ctrl.AssignAndGoWaitForDoor();
            SystemsLogWindow.LogGuard($"{LogLinks.Appointment(appointmentId, OutboundWhoFor(appointmentId))} " +
                                      $"driver here for {LogLinks.Door(doorNumber, appointmentId)} — the door's still busy, " +
                                      "so they're parking in the side lot until it frees up.");
        }

        if (_gateStop != null)
        {
            _gateQueue.Add(ctrl);
            LayoutQueue();
        }

        _activeTrucks++;
        return true;
    }

    // ── Private ───────────────────────────────────────────────────────────────

    private float _lastGapReportTime = -999f;

    /// <summary>Log-only (no popups, no blocking): says where the truck's route crosses bare ground
    /// instead of yard / parking tiles. See YardRoadService.</summary>
    private void ReportRouteGaps(string truckName, Vector3? dockPos)
    {
        if (Time.realtimeSinceStartup - _lastGapReportTime < 60f) return;
        var route = new List<Vector3?>
        {
            _spawnPoint != null ? (Vector3?)_spawnPoint.position : null,
            _gateStop != null ? (Vector3?)_gateStop.position : null,
            _gateEnterNoTurn != null ? (Vector3?)_gateEnterNoTurn.position : null,
            dockPos ?? (_doorWaitPoint != null ? (Vector3?)_doorWaitPoint.position : null),
            _gateLeaveNoTurn != null ? (Vector3?)_gateLeaveNoTurn.position : null,
            _exitPoint != null ? (Vector3?)_exitPoint.position : null,
        };
        var gap = YardRoadService.FirstGap(route);
        if (!gap.HasValue) return;
        _lastGapReportTime = Time.realtimeSinceStartup;
        SystemsLogWindow.LogGuard($"{truckName}: its route crosses bare ground at ({gap.Value.x:F0}, {gap.Value.z:F0}) - " +
                                  "lay yard or parking tiles there so trucks have a road.");
    }

    public void SpawnGuard()
    {
        if (guardPrefab == null)
        {
            Debug.LogWarning("[TruckYardManager] Guard Prefab not assigned — gate guard disabled.");
            return;
        }
        if (_guardAnchors == null)
        {
            Debug.LogWarning("[TruckYardManager] 'GuardAnchors' child not found on guard shack — gate guard disabled.");
            return;
        }

        // Search for existing guard in the scene first
        var existingGuards = Object.FindObjectsByType<GuardController>();
        GuardController foundGuard = null;
        
        if (existingGuards.Length > 0)
        {
            foundGuard = existingGuards[0];
            Debug.Log($"[TruckYardManager] Found existing guard '{foundGuard.name}' — ensuring initialized.");
            
            // Clean up any extra duplicates that might have leaked from previous bugs
            for (int i = 1; i < existingGuards.Length; i++)
            {
                if (existingGuards[i] != null && existingGuards[i].gameObject != null)
                    DestroyImmediate(existingGuards[i].gameObject);
            }
        }

        var posted     = _guardAnchors.Find("Posted");
        var exitPost   = _guardAnchors.Find("ExitPost");
        var gateStop   = _guardAnchors.Find("GateStop");
        var checkRear1 = _guardAnchors.Find("CheckRear1");
        var checkRear2 = _guardAnchors.Find("CheckRear2");

        if (posted == null || gateStop == null)
        {
            Debug.LogWarning("[TruckYardManager] Required guard anchors (Posted/GateStop) missing — guard disabled.");
            return;
        }

        if (foundGuard == null)
        {
            var go = Instantiate(guardPrefab, posted.position, posted.rotation);
            go.name = "Guard";
            foundGuard = go.GetComponent<GuardController>() ?? go.AddComponent<GuardController>();
        }

        // The inbound gate arm (Tad's spec, 2026-09): confirmed live that it was auto-raising the
        // instant a vehicle touched its trigger collider — well before the guard had actually checked
        // anyone in. Opt it out of that and hand control to GuardController, which raises it right as
        // the guard gets back to the driver (see GuardState.WavingIn). Missing/renamed is non-fatal —
        // the arm just falls back to its old trigger-based behavior, same as before this change.
        _gateArm = transform.Find("Gate_Arm_Base1")?.GetComponent<Gate_Open_Close>();
        if (_gateArm != null)
            _gateArm.SetExternallyControlled(true);
        else
            Debug.LogWarning("[TruckYardManager] 'Gate_Arm_Base1' not found — gate arm keeps its old (premature) trigger-based behavior.");

        _guard = foundGuard;
        _guard.Init(posted, exitPost, gateStop, checkRear1, checkRear2, _gateArm);
        StartCoroutine(ModularizeGuard(foundGuard.gameObject));
    }

    /// <summary>The guard is created by this manager rather than the EmployeeSpawner, so it never got a modular avatar and kept the
    /// legacy worker mesh. Give it one once its EmployeeIdentity/Record exist (a couple of frames after creation or load).</summary>
    private System.Collections.IEnumerator ModularizeGuard(GameObject guard)
    {
        for (int i = 0; i < 20; i++)
        {
            yield return null;
            if (guard == null) yield break;
            var identity = guard.GetComponent<EmployeeIdentity>();
            var spawner = FindAnyObjectByType<EmployeeSpawner>();
            if (identity == null || identity.Record == null || spawner == null) continue;
            if (guard.transform.Find("ModularAvatar") == null) spawner.RefreshAvatarAppearance(identity);
            yield break;
        }
    }

    // Numbering now lives in DockSlot.AssignDoorNumbers so it works with or without a guard shack
    // (see DockNumberingService) and never renumbers existing doors. Kept here so the guard shack's
    // own Start/placement hooks still drive an assignment pass; all paths are idempotent.
    private void AssignDoorNumbers() => DockSlot.AssignDoorNumbers();

    private void OnTruckExited()
    {
        _activeTrucks = Mathf.Max(0, _activeTrucks - 1);
    }

    /// <summary>
    /// Where a newly spawned truck should appear. Several POs/pickups due in the same hour all spawn
    /// before the first truck has driven off, which stacked 4-5 trucks on the one spawn point
    /// (TRUCK-OVERLAP at the gate road, block 1001). If a still-queuing truck is within a truck's length
    /// of the spawn point, step back along the inbound road — the same line the queue slots lie on —
    /// until there is room.
    /// </summary>
    private Vector3 ClearSpawnPosition()
    {
        Vector3 pos = _spawnPoint.position;
        if (_gateStop == null) return pos;

        Vector3 behind = _spawnPoint.position - _gateStop.position;
        behind.y = 0f;
        if (behind.sqrMagnitude < 0.0001f) return pos;
        behind.Normalize();

        float need = queueSpacing * 0.9f;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            bool blocked = false;
            foreach (var t in _gateQueue)
            {
                if (t == null) continue;
                Vector3 d = t.transform.position - pos;
                d.y = 0f;
                if (d.sqrMagnitude < need * need) { blocked = true; break; }
            }
            if (!blocked) break;
            pos += behind * queueSpacing;
        }
        return pos;
    }

    // ── Gate queue ──────────────────────────────────────────────────────────────
    /// <summary>
    /// Positions every queued truck behind the gate: slot 0 sits on GateStop, each
    /// truck behind it offset by queueSpacing along the inbound road. Slot 0 is the
    /// only one flagged "front" (it gets inspected on arrival).
    /// </summary>
    private void LayoutQueue()
    {
        if (_gateStop == null) return;

        Vector3 gate   = _gateStop.position;
        Vector3 behind = _spawnPoint != null ? (_spawnPoint.position - gate) : -_gateStop.forward;
        behind.y = 0f;
        if (behind.sqrMagnitude < 0.0001f) behind = -_gateStop.forward;
        behind.Normalize();

        for (int i = 0; i < _gateQueue.Count; i++)
        {
            var t = _gateQueue[i];
            if (t == null) continue;
            Vector3 slot = gate + behind * (i * queueSpacing);
            t.SetQueueSlot(slot, i == 0);
        }
    }

    /// <summary>Front truck cleared the guard → drop it and slide everyone forward.</summary>
    private void OnTruckClearedGate(TruckController ctrl)
    {
        _gateQueue.Remove(ctrl);
        LayoutQueue();
    }

    private DockSlot FindFreeDock()
    {
        var free = DockSlot.All.Where(d => !d.IsOccupied).ToList();
        return free.Count == 0 ? null : free[Random.Range(0, free.Count)];
    }

    /// <summary>"Sneaky Pete's Seafood (Order OG5035)" for a log line, or "Outbound" when the pickup
    /// isn't tied to an appointment.</summary>
    public static string OutboundWhoFor(string appointmentId)
    {
        if (string.IsNullOrEmpty(appointmentId) ||
            !GameCore.Services.ServiceLocator.TryGet(out GameCore.Inventory.DockScheduleService schedule) || schedule == null)
            return "Outbound";
        var appt = schedule.FindById(appointmentId);
        if (appt == null) return "Outbound";

        string numbers = null;
        if (GameCore.Services.ServiceLocator.TryGet(out GameCore.Inventory.OrderService orders) && orders != null)
        {
            var all = orders.ActiveOrders.Concat(orders.OrderHistory);
            numbers = string.Join(", ", appt.OrderIds
                .Select(id => all.FirstOrDefault(o => o.OrderId == id)?.OrderNumber)
                .Where(n => !string.IsNullOrEmpty(n)).Distinct());
        }
        return string.IsNullOrEmpty(numbers) ? appt.CustomerName : $"{appt.CustomerName} (Order {numbers})";
    }

    /// <summary>
    /// Is a truck already coming for this pickup? With an appointment id: only a truck dispatched for
    /// that SAME appointment counts — a different booking at the same door (the 06:00 truck still
    /// loading when the 10:00 block opens) must still send its own driver, who then waits in the side
    /// lot. Without one (staged-pallet / order-release / debug spawns): any outbound truck already
    /// serving this door counts, which is the old one-truck-per-door behaviour those callers expect.
    /// Trucks already pulling out don't count either way.
    /// </summary>
    public static bool HasOutboundTruckFor(int doorNumber, string appointmentId = null)
    {
        foreach (var t in TruckController.ActiveTrucks())
        {
            if (t == null || !t.IsOutbound || t.IsLeaving) continue;
            if (!string.IsNullOrEmpty(appointmentId))
            {
                if (t.OutboundAppointmentId == appointmentId) return true;
                continue;
            }
            int door = t.AssignedDock != null ? t.AssignedDock.DoorNumber : t.OutboundDoorNumber;
            if (door == doorNumber) return true;
        }
        return false;
    }
}
