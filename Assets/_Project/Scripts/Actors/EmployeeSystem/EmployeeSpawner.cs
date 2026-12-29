using GameCore.Persistence;

using System.Linq;
using UnityEngine;

/// <summary>
/// Bridges EmployeeLifecycleService record generation with GameObject instantiation.
///
/// On Start:
/// 1. Subscribes to EmployeeLifecycleService.OnHired so programmatic hires spawn GameObjects.
/// 2. Optionally auto-spawns employees for testing (_autoSpawnOnStart).
///
/// Place on the same GameObject that holds EmployeeLifecycleService / EmployeeRegistry
/// or any persistent manager GameObject. Assign worker prefabs in the Inspector.
/// </summary>
public class EmployeeSpawner : MonoBehaviour
{
    // ─── Prefab references ────────────────────────────────────────────────────
    [Header("Prefabs")]
    [SerializeField] private GameObject _workerMalePrefab;
    [SerializeField] private GameObject _workerFemalePrefab;

    [Header("Modular Avatars")]
    [Tooltip("When ON, spawned employees use a modular avatar (assembled from AvatarPartLibrary, " +
             "seeded from their GUID so the look is stable) instead of the default worker mesh. " +
             "NOTE: parts aren't weight-painted yet, so they render in T-pose until weights exist. " +
             "Turn OFF to use the animated worker model. Females fall back to the default model " +
             "until female parts are added.")]
    [SerializeField] private bool _useModularAvatars = true;
    [Tooltip("Legacy dedicated model for Inventory Control clerks — superseded by " +
             "_icAvatarModel/_icAvatarModelFemale below (2026-09-21: IC is no longer forced female). " +
             "No longer referenced by PickPrefab; kept only so an existing scene assignment isn't lost.")]
    [SerializeField] private GameObject _clerkPrefab;

    [Header("Fixed-Look Roles (override modular avatar)")]
    [Tooltip("Pre-rigged Humanoid FBX (Boss/Exterminator/IC/Security/TruckDriver) applied as a visual " +
             "overlay on top of the standard worker base, exactly like the modular avatar swap, but " +
             "with a fixed model instead of randomly-assembled parts. Takes priority over " +
             "_useModularAvatars for these roles — they always get their dedicated look, never the " +
             "random assembly. IC and TruckDriver now have a Female counterpart too (2026-09-21) — " +
             "IC used to be hardcoded female-only and TruckDriver used a single unisex model.")]
    [SerializeField] private GameObject _bossAvatarModel;
    public GameObject BossAvatarModel => _bossAvatarModel;
    public RuntimeAnimatorController WorkerAnimatorController =>
        _workerMalePrefab != null ? _workerMalePrefab.GetComponentInChildren<Animator>(true)?.runtimeAnimatorController : null;
    [SerializeField] private GameObject _exterminatorAvatarModel;
    [SerializeField] private GameObject _icAvatarModel;
    [SerializeField] private GameObject _icAvatarModelFemale;
    [SerializeField] private GameObject _securityAvatarModel;
    [SerializeField] private GameObject _truckDriverAvatarModel;
    [SerializeField] private GameObject _truckDriverAvatarModelFemale;
    [Tooltip("Receiver / Reach Truck Operator / Dock Stocker Operator (2026-09-21) — these three " +
             "previously had no FixedAvatar assigned at all, so they fell through to the random " +
             "modular avatar system, which renders in T-pose (parts aren't weight-painted). Deliberately " +
             "separate from _workerMaleAvatarModel/_workerFemaleAvatarModel below, which still cover " +
             "the REMAINING roles (Order Selector, Supervisor, HR/Admin/Sanitation) — not " +
             "touched by this change.")]
    [SerializeField] private GameObject _floorWorkerAvatarModel;
    [SerializeField] private GameObject _floorWorkerAvatarModelFemale;
    [Tooltip("2026-09-27: this used to be OFF by default, on purpose. ModularBodyExists() once auto-" +
             "switched these 4 roles to the modular assembler the instant ANY body part existed for a " +
             "gender, with no check that the part actually worked — the moment the old " +
             "man_/woman_body_warehouseCaucasian files got scanned in (WIP: no skinning / broken " +
             "weights), every Receiver/RTO/DSO/OrderSelector broke at once. So the switch is a manual " +
             "flag, not an automatic side effect of scanning. 2026-10-01: DEFAULT NOW ON — the Female " +
             "Regular body (woman_bodyA_Cauc) is verified live (200/200 builds correct, animates, " +
             "masking works), and Main.unity already had it on; the code default now matches so a " +
             "fresh component/scene can't silently fall back to the fixed model. Male is excluded " +
             "separately (see ModularBodyExists) until a male body exists.")]
    [SerializeField] private bool _floorWorkersUseModularBodyIfAvailable = true;

    [Header("Admin (Polyperfect reporter look)")]
    [Tooltip("Admin previously had no dedicated case here and silently fell through to the generic " +
             "worker default (man_large/woman_large) below, disagreeing with EmployeePhotoBooth's " +
             "portrait, which DID special-case Admin to the reporter look. Fixed 2026-09-22.")]
    [SerializeField] private GameObject _adminAvatarModel;
    [SerializeField] private GameObject _adminAvatarModelFemale;

    [Header("Generic Warehouse Worker (Polyperfect overlay)")]
    [Tooltip("Fixed-look overlay applied to every role that has no other dedicated model above " +
             "(Order Selector, Reach Truck/Dock Stocker Operator, Receiver, Supervisor, " +
             "HR/Admin/Sanitation placeholders). Takes priority over _useModularAvatars, same as " +
             "the roles above — the modular avatar system stays wired but is effectively unused " +
             "once these are assigned.")]
    [SerializeField] private GameObject _workerMaleAvatarModel;
    [SerializeField] private GameObject _workerFemaleAvatarModel;

    [Header("Randomized Avatar Pools (stable per employee, gender-matched)")]
    [Tooltip("When the pool for an employee's actual gender has entries, it's used INSTEAD of the " +
             "single fixed model above for that role — one prefab is picked per employee, seeded " +
             "from their GUID (same trick the old modular avatar system used), so the pick is " +
             "stable for a given employee across saves/reloads. Split Male/Female so the picked " +
             "model always matches the employee's actual gender — 'random' means random among " +
             "that gender's own variants (room to grow later), never a coin flip on which gender " +
             "shows up. No clothing/accessory parts exist yet, so this is the stand-in for that " +
             "system. Leave both pools for a role empty to fall back to that role's single field above.")]
    [SerializeField] private GameObject[] _bossAvatarModelPoolMale;
    [SerializeField] private GameObject[] _bossAvatarModelPoolFemale;
    [SerializeField] private GameObject[] _securityAvatarModelPoolMale;
    [SerializeField] private GameObject[] _securityAvatarModelPoolFemale;
    [SerializeField] private GameObject[] _exterminatorAvatarModelPoolMale;
    [SerializeField] private GameObject[] _exterminatorAvatarModelPoolFemale;
    [SerializeField] private GameObject[] _workerAvatarModelPoolMale;
    [SerializeField] private GameObject[] _workerAvatarModelPoolFemale;

    // ─── Auto-spawn (testing) ─────────────────────────────────────────────────
    [Header("Auto-Spawn (Testing)")]
    [SerializeField] private bool _autoSpawnOnStart = false;
    [SerializeField] private int _autoSpawnCount = 5;

    [Header("Spawn Point")]
    [SerializeField] private Transform _spawnPoint;

    [Header("MHE Equipment (Reach Truck / Dock Stocker hiring)")]
    [Tooltip("Reach Truck ObjDataSO (RT). Used to spawn a brand-new Reach Truck when hiring a " +
             "Reach Truck Operator finds no unoccupied RT to board.")]
    [SerializeField] private ObjDataSO _reachTruckData;
    [Tooltip("Dock Stocker ObjDataSO (DS). Used to spawn a brand-new Dock Stocker when hiring a " +
             "Dock Stocker Operator finds no unoccupied DS to board.")]
    [SerializeField] private ObjDataSO _dockStockerData;

    private bool _isAutoSpawning;

    // ─── Equipment seeking callbacks (for cleanup on employee removal) ────────
    private System.Collections.Generic.Dictionary<EmployeeIdentity, System.Action<MHEOperatorSlot>> _equipmentSeekCallbacks = new();

    /// <summary>Exposed so EmployeeAssignmentService can resolve the same ObjDataSO references
    /// without duplicating the Inspector wiring.</summary>
    public ObjDataSO ReachTruckData => _reachTruckData;
    public ObjDataSO DockStockerData => _dockStockerData;

    /// <summary>Where new hires appear, and where off-duty workers walk to and come back from (the yard entrance).</summary>
    public Vector3 SpawnPosition => _spawnPoint != null ? _spawnPoint.position : transform.position;

    // ─── Unity lifecycle ──────────────────────────────────────────────────────
    private void Start()
    {
        if (EmployeeLifecycleService.Instance != null)
            EmployeeLifecycleService.Instance.OnHired += OnEmployeeHired;

        if (EmployeeRegistry.Instance != null)
            EmployeeRegistry.Instance.OnEmployeeRemoved += OnEmployeeRemoved;

        if (_autoSpawnOnStart)
        {
            _isAutoSpawning = true;

            for (int i = 0; i < _autoSpawnCount; i++)
            {
                // Hire via the lifecycle service to generate a record and fire events.
                // If the service is missing, fall back to direct generation.
                var record = EmployeeLifecycleService.Instance != null
                    ? EmployeeLifecycleService.Instance.Hire()
                    : EmployeeGenerator.Generate(EmployeeGender.Random, "WHSE");

                SpawnEmployee(record);
            }

            _isAutoSpawning = false;
        }
    }

    private void OnDestroy()
    {
        if (EmployeeLifecycleService.Instance != null)
            EmployeeLifecycleService.Instance.OnHired -= OnEmployeeHired;

        if (EmployeeRegistry.Instance != null)
            EmployeeRegistry.Instance.OnEmployeeRemoved -= OnEmployeeRemoved;

        // Clean up all stored callbacks
        _equipmentSeekCallbacks.Clear();
    }

    // ─── Event handlers ───────────────────────────────────────────────────────
    /// <summary>
    /// Respond to programmatic Hire() calls from UI or other systems.
    /// Skipped during auto-spawn to avoid double-instantiation.
    /// </summary>
    private void OnEmployeeHired(EmployeeRecord record)
    {
        if (_isAutoSpawning) return; // already handled inline in Start
        var identity = SpawnEmployee(record);

        // Subscribe to equipment placement so idle operators can seek equipment
        if (identity != null && (record.role == EmployeeRole.ReachTruckOperator
                                 || record.role == EmployeeRole.DockStockerOperator))
        {
            // Create the callback and store it so we can unsubscribe later when the employee is removed
            System.Action<MHEOperatorSlot> callback = (slot) => OnEquipmentPlaced(identity, slot, record.role);
            _equipmentSeekCallbacks[identity] = callback;
            MHEPlacementEvent.OnMHEEquipmentPlaced += callback;
        }
    }

    /// <summary>
    /// Respond to employee removal (fired/quit/destroyed). Unsubscribe from equipment events.
    /// </summary>
    private void OnEmployeeRemoved(EmployeeIdentity identity)
    {
        if (identity != null && _equipmentSeekCallbacks.TryGetValue(identity, out var callback))
        {
            MHEPlacementEvent.OnMHEEquipmentPlaced -= callback;
            _equipmentSeekCallbacks.Remove(identity);
        }
    }

    /// <summary>Called when equipment is placed; check if this idle operator should seek it.</summary>
    private void OnEquipmentPlaced(EmployeeIdentity identity, MHEOperatorSlot slot, EmployeeRole role)
    {
        if (identity == null || identity.AssignedSlot != null) return;  // Already has equipment

        var vehicleData = slot.GetComponent<PlacedObject>()?.data;
        if (vehicleData == null) return;

        // Determine what equipment this operator role can use
        ObjDataSO targetData = role == EmployeeRole.ReachTruckOperator ? _reachTruckData
                             : role == EmployeeRole.DockStockerOperator ? _dockStockerData
                             : null;

        if (vehicleData != targetData) return;  // Wrong equipment type

        // Operator is idle and matches this equipment's role — seek it
        var nav = identity.GetComponent<AiNavigation>();
        if (nav != null)
        {
            nav.SeekEquipment(slot);
        }
    }

    // ─── Spawning ─────────────────────────────────────────────────────────────
    /// <summary>
    /// Instantiate the appropriate worker prefab and assign the record.
    ///
    /// Handles the registration dance: Instantiate triggers EmployeeIdentity.Awake
    /// which auto-generates a record and registers it — we unregister that,
    /// apply the hired record, then re-register.
    /// </summary>
    public EmployeeIdentity SpawnEmployee(EmployeeRecord record)
    {
        if (record == null)
        {
            Debug.LogWarning("[EmployeeSpawner] Cannot spawn — record is null.");
            return null;
        }

        // ── Pick prefab ───────────────────────────────────────────────────────
        GameObject prefab = PickPrefab(record);
        if (prefab == null)
        {
            Debug.LogWarning("[EmployeeSpawner] No worker prefab assigned!");
            return null;
        }

        // ── Instantiate ───────────────────────────────────────────────────────
        // Prefer the employee's last-known position (restored from a save) so they resume
        // exactly where they were; otherwise use the spawn point (fresh hires).
        Vector3 pos;
        Quaternion rot;
        if (record.hasSavedPosition)
        {
            pos = new Vector3(record.posX, record.posY, record.posZ);
            rot = Quaternion.Euler(0f, record.rotY, 0f);
        }
        else
        {
            pos = _spawnPoint != null ? _spawnPoint.position : transform.position;
            rot = _spawnPoint != null ? _spawnPoint.rotation : Quaternion.identity;
        }

        var instance = Instantiate(prefab, pos, rot);
        instance.name = $"Employee_{record.employeeName}";

        // Re-snap the nav agent to the restored spot (Warp keeps it on the NavMesh).
        if (record.hasSavedPosition)
        {
            var agent = instance.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.isActiveAndEnabled)
                agent.Warp(pos);
        }

        var identity = instance.GetComponent<EmployeeIdentity>();
        if (identity == null)
        {
            Debug.LogWarning($"[EmployeeSpawner] Prefab '{prefab.name}' has no EmployeeIdentity component!");
            return null;
        }

        // ── Swap the record ───────────────────────────────────────────────────
        // Instantiate already ran Awake → EnsureRecord → Register (auto-gen GUID).
        // Unregister the auto-generated entry, apply the hired record, re-register.
        if (EmployeeRegistry.Instance != null)
            EmployeeRegistry.Instance.Unregister(identity);

        // Guarantee a modern Custom_ portrait before the record is applied/displayed.
        // This is the single chokepoint for every spawn path (fresh hire, auto-spawn test,
        // AND save-restore via PlacementSystem.RespawnEmployeesAfterDestroyFlush) — the latter
        // calls SpawnEmployee() directly, bypassing the OnHired event that normally triggers
        // portrait generation, so legacy/save-loaded employees would otherwise keep their old
        // static stock-photo avatarResourceKey forever. EnsurePortrait is a no-op if a portrait
        // is already cached, so this is safe to call unconditionally.
        if (EmployeePhotoBooth.Instance != null)
            EmployeePhotoBooth.Instance.EnsurePortrait(record);

        identity.ApplyRecord(record);

        if (EmployeeRegistry.Instance != null)
            EmployeeRegistry.Instance.Register(identity);

        var fixedAvatar = FixedAvatarFor(record.role, record.gender, record.employeeGuid);
        if (fixedAvatar != null)
            ApplyFixedAvatar(identity, fixedAvatar);
        else if (_useModularAvatars)
            ApplyModularAvatar(identity);

        // Resume dynamic assignments (e.g. ReceiveInbound) on load. Must happen AFTER modular
        // avatar swaps because some equipment (like the clipboard) anchors to specific hand bones
        // which don't exist until the avatar is applied.
        if (record.hasSavedPosition && record.currentAssignment != EmployeeAssignment.Patrol)
        {
            // The identity already has the record from identity.ApplyRecord above, so Assign
            // will correctly trigger the assignment logic (Equip gun/clipboard, add TaskDriver).
            EmployeeAssignmentService.Assign(identity, record.currentAssignment);
        }
        else if (record.hasSavedPosition && record.currentAssignment == EmployeeAssignment.Patrol
                 && (record.role == EmployeeRole.OrderSelector || record.role == EmployeeRole.Receiver))
        {
            // A save-loaded selector/receiver left on Patrol (older save, or never assigned) would wander forever
            // while their queue fills. Job roles default to their job on load (Tad, 2026-10-20).
            var roleAssignment = record.role.RoleSpecificAssignment();
            if (roleAssignment.HasValue)
                EmployeeAssignmentService.Assign(identity, roleAssignment.Value);
        }

        // Fresh ReachTruckOperator/DockStockerOperator attempt to board an existing MHE.
        // Equipment must be placed manually via the build menu first — this system no longer auto-creates
        // equipment. If no unoccupied MHE exists, the operator spawns on-foot. Skipped for save-restored
        // employees (hasSavedPosition) — operator<->vehicle pairing isn't persisted, so a reload
        // intentionally drops them back to free-roaming until a fresh hire re-pairs them.
        if (!record.hasSavedPosition &&
            (record.role == EmployeeRole.ReachTruckOperator || record.role == EmployeeRole.DockStockerOperator))
        {
            TryBoardExistingMHE(identity, record.role);
        }
        else if (!record.hasSavedPosition)
        {
            // ── EVERY OTHER ROLE STARTS DOING ITS JOB ────────────────────────
            //
            // The MHE roles above got an automatic assignment; nobody else did. A freshly-hired
            // Receiver or Order Selector spawned on Patrol with no task driver attached and simply
            // walked around forever while their queue filled up — the ONLY way to make them work was
            // to find them in the Roster and pick their assignment out of a dropdown by hand.
            //
            // Nothing said so. Observed live: an order sat Pending with an OrderSelect task Available
            // and zero OrderSelectionTaskDriver components anywhere in the scene, because the one
            // Receiver who did work had been assigned by hand at some point and had it persisted.
            //
            // RoleSpecificAssignment is the same map the Roster and Info card already use, so a hire
            // now starts in exactly the state that dropdown would have put them in.
            var roleAssignment = record.role.RoleSpecificAssignment();
            // A new guard patrols until the player sends them to the guard shack (Mr Savage, 2026-12-17).
            if (roleAssignment.HasValue && roleAssignment.Value != EmployeeAssignment.GuardShack)
                EmployeeAssignmentService.Assign(identity, roleAssignment.Value);
        }

        return identity;
    }

    // ─── MHE operator assignment ────────────────────────────────────────────────
    /// <summary>
    /// Attempts to send a freshly-hired operator walking toward an existing unoccupied MHE
    /// matching their role (boards on arrival via AiNavigation's normal seek-and-board flow —
    /// matches the behavior of an idle operator reacting to equipment placed after they were
    /// hired, instead of teleporting straight onto the vehicle). Does NOT spawn new equipment —
    /// players must place equipment via the build menu first. If no free vehicle exists, the
    /// operator stays on-foot.
    /// </summary>
    private System.Collections.IEnumerator RetrySeekEquipment(AiNavigation nav, MHEOperatorSlot slot)
    {
        for (int i = 0; i < 40; i++)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            if (nav == null || slot == null || slot.IsOccupied) yield break;
            if (nav.IsSeekingEquipment) yield break;
            nav.SeekEquipment(slot);
            if (nav.IsSeekingEquipment) yield break;
        }
    }

    private bool TryBoardExistingMHE(EmployeeIdentity identity, EmployeeRole role)
    {
        ObjDataSO targetData = role == EmployeeRole.ReachTruckOperator ? _reachTruckData
                             : role == EmployeeRole.DockStockerOperator ? _dockStockerData
                             : null;
        if (targetData == null)
        {
            Debug.LogWarning($"[EmployeeSpawner] TryBoardExistingMHE: no ObjDataSO wired for role {role}");
            return false;
        }

        var slot = MHESlotFinder.FindUnoccupied(targetData);
        if (slot == null)
        {
            // No available MHE found — operator stays on-foot.
            Debug.LogWarning($"[EmployeeSpawner] TryBoardExistingMHE: no unoccupied {role} equipment found — operator spawns on-foot.");
            return false;
        }

        // Found a matching unoccupied vehicle — walk over and board on arrival.
        var nav = identity.GetComponent<AiNavigation>();
        if (nav != null) nav.SeekEquipment(slot);
        // SeekEquipment silently does nothing while the new hire's NavMeshAgent is not active/on the mesh yet (the first frames after
        // spawn). Hired seconds after the machine was placed, the operator then patrolled forever without ever heading for it. Keep
        // re-issuing the order until it takes, the machine is gone/taken, or ~20 s pass.
        if (nav != null && !nav.IsSeekingEquipment) StartCoroutine(RetrySeekEquipment(nav, slot));

        identity.Record.currentAssignment = role == EmployeeRole.ReachTruckOperator
            ? EmployeeAssignment.DriveReach
            : EmployeeAssignment.DriveDockstalker;
        return true;
    }

    /// <summary>
    /// Boards a freshly-hired ReachTruckOperator/DockStockerOperator onto an MHE: reuses an
    /// existing unoccupied matching vehicle if one exists, otherwise spawns a brand-new one (preferring
    /// an MHE waypoint, falling back to an unoccupied Foundation cell, falling back to the generic spawn
    /// point) and boards that instead.
    ///
    /// DEPRECATED: This method is kept for backward compatibility only. Use TryBoardExistingMHE() instead.
    /// </summary>
    private void AssignToMHE(EmployeeIdentity identity, EmployeeRole role)
    {
        ObjDataSO so = role == EmployeeRole.ReachTruckOperator ? _reachTruckData
                     : role == EmployeeRole.DockStockerOperator ? _dockStockerData
                     : null;
        if (so == null)
        {
            Debug.LogWarning($"[EmployeeSpawner] AssignToMHE: no ObjDataSO wired for role {role} — operator stays on foot.");
            return;
        }

        // 1) Reuse an existing unoccupied matching vehicle.
        foreach (var slot in FindObjectsByType<MHEOperatorSlot>())
        {
            if (slot.IsOccupied) continue;
            var existingPo = slot.GetComponent<PlacedObject>();
            if (existingPo == null || existingPo.data != so) continue;

            slot.AssignOperator(identity);
            return;
        }

        // 2) Spawn a brand-new vehicle via the normal placement pipeline (sellable, registered,
        // grid-tracked) — MHE waypoint, else unoccupied Foundation, else the generic spawn point.
        var grid = SceneLookup.Grid;
        var placement = FindAnyObjectByType<PlacementSystem>();
        if (grid == null || placement == null)
        {
            Debug.LogWarning("[EmployeeSpawner] AssignToMHE: no PlacementGrid/PlacementSystem in scene — operator stays on foot.");
            return;
        }

        Vector2Int cell;
        int rotSteps;
        if (!TryFindMHEWaypointCell(grid, out cell, out rotSteps) &&
            !TryFindUnoccupiedFoundationCell(grid, out cell))
        {
            rotSteps = 0;
            Vector3 fallbackPos = _spawnPoint != null ? _spawnPoint.position : transform.position;
            cell = grid.WorldToCell(fallbackPos);
        }

        PlacedObject newPo = placement.PlaceObject(so, cell.x, cell.y, rotSteps);
        if (newPo == null)
        {
            Debug.LogWarning($"[EmployeeSpawner] AssignToMHE: PlaceObject failed for '{so.objName}' — operator stays on foot.");
            return;
        }

        var newSlot = newPo.GetComponent<MHEOperatorSlot>();
        if (newSlot == null)
        {
            Debug.LogWarning($"[EmployeeSpawner] AssignToMHE: spawned '{so.objName}' has no MHEOperatorSlot — operator stays on foot.");
            return;
        }

        newSlot.AssignOperator(identity);
    }

    private static bool TryFindMHEWaypointCell(PlacementGrid grid, out Vector2Int cell, out int rotSteps)
    {
        cell = default;
        rotSteps = 0;
        foreach (var wp in Waypoint.ActiveWaypoints())
        {
            if (!wp.AllowsGroup(Waypoint.WaypointGroup.MHE)) continue;
            cell = grid.WorldToCell(wp.transform.position);
            rotSteps = Mathf.RoundToInt(wp.transform.eulerAngles.y / 90f) % 4;
            return true;
        }
        return false;
    }

    private static bool TryFindUnoccupiedFoundationCell(PlacementGrid grid, out Vector2Int cell)
    {
        cell = default;
        foreach (var po in PlacedObjectRegistry.All)
        {
            if (po == null || po.data == null || po.data.category != "Foundation") continue;

            Vector2Int candidate = new Vector2Int(po.gridX, po.gridY);
            if (grid.IsOccupied(candidate)) continue;

            cell = candidate;
            return true;
        }
        return false;
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────
    private GameObject PickPrefab(EmployeeRecord record)
    {
        // InventoryControl used to force the _clerkPrefab base body here regardless of gender
        // (the role was hardcoded female-only). It's gender-flexible now (2026-09-21) — the base
        // body is picked the same way as every other role, and FixedAvatarFor overlays the
        // gender-matched casual look (_icAvatarModel/_icAvatarModelFemale) on top of it.
        return record.gender == EmployeeGender.Female
            ? _workerFemalePrefab ?? _workerMalePrefab
            : _workerMalePrefab ?? _workerFemalePrefab;
    }

    // ─── Modular avatar swap ────────────────────────────────────────────────────
    // Replaces the default animated worker mesh with an assembled modular avatar. The NavMesh
    // agent / Animator / scripts on the root stay (so the employee still moves); the modular
    // avatar rides along. Look is seeded from the GUID, so it's stable + consistent across loads.
    private void ApplyModularAvatar(EmployeeIdentity identity)
    {
        var lib = ModularAvatarAssembler.LoadLibrary();
        if (lib == null || lib.PartCount == 0) return;

        var rec = identity.Record;
        if (rec == null) return;

        // A prior modular avatar (e.g. from RefreshAvatarAppearance re-applying edited overrides)
        // must be torn down first — otherwise the old and new avatars would both sit under the
        // employee at once.
        var existingAvatar = identity.transform.Find("ModularAvatar");
        if (existingAvatar != null) Destroy(existingAvatar.gameObject);

        string gender = rec.gender == EmployeeGender.Female ? "female" : "male";
        int seed = ModularAvatarAssembler.StableSeed(rec.employeeGuid);

        // The worker's Animator (driven by AgentAnimation). Captured before we touch the hierarchy.
        var workerAnimator = identity.GetComponentInChildren<Animator>(true);

        var avatar = ModularAvatarAssembler.Build(lib, gender, new System.Random(seed), rec.role,
            rec.AvatarOverridesDict(), out var chosenParts);
        if (avatar == null) return;   // no parts for that gender yet → keep the default model

        // Guard against the exact bug that caused the 2026-09-27 "floating hardhat" incident: Build()
        // falls back to chosen[0] (whatever accessory got picked) as its "primary" source when no
        // "body" part exists for this gender, so it CAN return a non-null avatar with no actual body
        // mesh in it. FixedAvatarFor's ModularBodyExists gate should already prevent this call from
        // happening at all in that case — this is the last-line safety net so a future gap in that
        // gate (a typo'd gender string, a body part that got filtered out by role restrictions, etc.)
        // degrades to "keeps the default worker mesh" instead of silently shipping a bodiless avatar.
        //
        // Checked via chosenParts["body"] (which Part rather than a name) — NOT a name-substring scan
        // of the assembled hierarchy. A single-mesh-on-root body source (e.g. man_body_
        // warehouseCaucasian) ends up with its SkinnedMeshRenderer on the avatar's ROOT, and Build()
        // renames that root to "Avatar_{gender}_{variant}" — which no longer contains "_body_". A
        // name-based check here false-negatived on a perfectly real body and discarded it, reverting
        // to the legacy worker mesh (found live 2026-09-27, second pass).
        bool hasBody = chosenParts.TryGetValue("body", out var bodyPartUsed) && bodyPartUsed != null;
        if (!hasBody)
        {
            Debug.LogWarning($"[EmployeeSpawner] Modular avatar assembled for {rec.employeeName} had no body part — discarding and keeping the default model instead of shipping a bodiless avatar.");
            Destroy(avatar);
            return;
        }

        // Hide the worker's own animated mesh — the modular avatar replaces it visually.
        foreach (var smr in identity.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            smr.enabled = false;

        // Parent the avatar UNDER the worker so it inherits movement, lifecycle, layer and stays
        // discoverable for selection/outline. It keeps its OWN skeleton + Animator (the modular FBX
        // builds its own humanoid avatar from its own rest pose — we can't share the worker's avatar
        // or skeleton because the two FBX exports use different bone orientations).
        var t = avatar.transform;
        t.SetParent(identity.transform, worldPositionStays: false);
        t.localPosition = Vector3.zero;
        // No yaw (removed 2026-10-02): the Avatar 2.0 body is exported with Left on -X and faces +Z, so the
        // Humanoid retarget already agrees with the worker's forward. (The old body needed a 180 deg turn here.)
        t.localRotation = Quaternion.identity;
        t.localScale    = Vector3.one;
        avatar.name = "ModularAvatar";
        SetLayerRecursively(avatar, AvatarLayerFor(identity));

        // Fixed, generous bounds instead of per-frame bounds (2026-12-10, performance): culling still never hides the mesh, but an
        // off-screen worker is no longer skinned every frame (all 135 avatar meshes were, visible or not).
        foreach (var smr in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            UseFixedBounds(smr);

        // Use the avatar's OWN Animator (the modular FBX imported Humanoid as Modular_StaffAvatar via
        // Create-From-This-Model — built from its own rest pose, so retargeting deforms it correctly).
        // Give it the worker's controller and re-bind so it drives the modular skeleton.
        var modAnimator = avatar.GetComponent<Animator>();
        if (modAnimator == null) modAnimator = avatar.AddComponent<Animator>();
        if (modAnimator.avatar == null && workerAnimator != null) modAnimator.avatar = workerAnimator.avatar;
        if (workerAnimator != null) modAnimator.runtimeAnimatorController = ControllerFor(identity, workerAnimator.runtimeAnimatorController);
        modAnimator.applyRootMotion = false;
        modAnimator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;   // off-screen: state machine + events run, bones are not written
        modAnimator.enabled = true;
        modAnimator.Rebind();
        // Rebind() drops the rig at normalizedTime=0 of the default state — confirmed live that
        // frame 0 of these clips IS a literal bind-pose/T-pose reference frame (an authoring
        // artifact, not a state-machine issue: Update(0f) samples exactly that frame and does
        // nothing). If the sim happens to be paused (Time.timeScale = 0 — a normal state: build
        // mode, Purchasing/Contracts panels, the speed menu) at the exact moment an employee
        // spawns/loads, no real Update() ever advances past frame 0 and the avatar sits in T-pose
        // indefinitely, even though the hidden worker mesh underneath is fine (it was already
        // mid-animation before the pause). A manual Update() with a small NONZERO delta steps the
        // clip past that reference frame into a real animated pose immediately, independent of
        // timeScale — verified live (normalizedTime 0.000 → T-pose; nudged forward → natural idle).
        // 0.1s wasn't enough (the reference hold spans further than one tenth of a second into the
        // clip); 0.4s reliably clears it without visibly "teleporting" into the middle of a stride.
        modAnimator.Update(0.4f);

        var sampleBone = FindDeepByName(avatar.transform, "LowerLeg.R");
        avatar.AddComponent<ModularAvatarRig>().Init(workerAnimator, modAnimator, sampleBone);
        DuckUnder.Attach(modAnimator);
        FootContactShadow.Attach(avatar, identity.transform);   // soft ground shadows under the feet/body so the avatar doesn't look like it floats

        // A gagged head (variant name contains "gag") gets the slow muffled-speech jaw motion and a frightened face.
        bool gagged = (chosenParts.TryGetValue("face", out var facePart) && facePart != null && facePart.Variant != null &&
                       facePart.Variant.IndexOf("gag", System.StringComparison.OrdinalIgnoreCase) >= 0)
                      || (chosenParts.TryGetValue("head", out var headPart) && headPart != null && headPart.Variant != null &&
                          headPart.Variant.IndexOf("gag", System.StringComparison.OrdinalIgnoreCase) >= 0);   // legacy: gag baked into the head
        if (gagged) GagMouthMotion.Attach(avatar);
        // Every modular avatar gets the expression state machine (blinks, brows, lids, gaze); mood is Neutral unless the head says otherwise.
        var faceCtl = FaceExpressionController.Attach(avatar, gagged ? GaggedMood(identity) : FaceMood.Neutral);
        if (faceCtl != null) faceCtl.EnableDarting(gagged);   // gagged workers nervously dart their eyes left/right every ~10 s

    }

    // DEMO split for gagged workers (so the expressions can be reviewed in-game): 15% sleepy, then half of the rest angry and half
    // frightened/surprised (Fear includes the periodic startle spikes). Decided from a hash of the employee's id, so the same worker always
    // gets the same mood (a refresh or reload does not reshuffle them). Replace with stat-driven moods once those exist.
    private static FaceMood GaggedMood(EmployeeIdentity identity)
    {
        string id = identity != null && identity.Record != null
            ? (identity.Record.employeeGuid ?? identity.Record.employeeId ?? identity.name)
            : (identity != null ? identity.name : "");
        uint h = 2166136261u;
        foreach (char c in id) { h ^= c; h *= 16777619u; }
        float roll = (h % 10000u) / 10000f;
        if (roll < 0.15f) return FaceMood.Tired;                 // sleepy (heavy lids, slow blinks)
        return ((h / 10000u) & 1u) == 0u ? FaceMood.Anger : FaceMood.Fear;
    }

    // Women use the same controller with a different walk clip (Polyperfect Walk_InPlace_Female); men keep MaleStaff
    // (Walk_Male). Same states/parameters, so AgentAnimation + ModularAvatarRig drive either one unchanged.
    private static RuntimeAnimatorController _femaleStaffController;
    private static RuntimeAnimatorController ControllerFor(EmployeeIdentity identity, RuntimeAnimatorController fallback)
    {
        if (identity != null && identity.Record != null && identity.Record.gender == EmployeeGender.Female)
        {
            if (_femaleStaffController == null)
                _femaleStaffController = Resources.Load<RuntimeAnimatorController>("Resource_AvatarSystemAssets/FemaleStaff");
            if (_femaleStaffController != null) return _femaleStaffController;
        }
        return fallback;
    }

    /// <summary>True if this employee's live look is (or would be) the random modular-part
    /// avatar rather than a fixed pre-rigged FBX — the "Pimp My Employee" editor (AODPanel) only
    /// supports the modular path today, since a fixed FBX has no per-slot parts to swap.</summary>
    /// <summary>The one-piece model this person has (guards, supervisors, office ...), or null for the crew's modular avatar.</summary>
    public GameObject FixedModelFor(EmployeeRecord rec) => rec == null ? null : FixedAvatarFor(rec.role, rec.gender, rec.employeeGuid);

    public bool UsesModularAvatar(EmployeeRecord rec) =>
        rec != null && _useModularAvatars && FixedAvatarFor(rec.role, rec.gender, rec.employeeGuid) == null;

    /// <summary>Re-applies an employee's modular avatar from their CURRENT record data — used after
    /// the AOD's "Pimp My Employee" editor writes new <see cref="EmployeeRecord.avatarOverrides"/>,
    /// so the live employee in the scene actually shows the new hairstyle/hat/etc. without a full
    /// respawn (position, AI state, everything else on the employee is untouched). No-op for a
    /// fixed-avatar employee — see <see cref="UsesModularAvatar"/>.</summary>
    public void RefreshAvatarAppearance(EmployeeIdentity identity)
    {
        if (identity?.Record == null || !UsesModularAvatar(identity.Record)) return;
        ApplyModularAvatar(identity);
    }

    /// <summary>The one call to make whenever an employee's look changes: rebuilds their in-world avatar AND
    /// re-shoots their portrait (which every portrait consumer — Roster, Employee List, Hiring Board, Employee
    /// Info card and the hover popup — reads from), then restarts the animated Employee Info feed if it is
    /// currently showing this person.</summary>
    public void RefreshLookAndPortrait(EmployeeIdentity identity)
    {
        if (identity?.Record == null) return;
        RefreshAvatarAppearance(identity);
        var booth = EmployeePhotoBooth.Instance;
        if (booth == null) return;
        booth.GeneratePortraitForRecord(identity.Record);   // fires OnPortraitUpdated
        identity.RefreshAvatarSprite();
        booth.RestartLiveFeedIfShowing(identity.Record);
    }

    /// <summary>Rebuilds every currently-spawned modular-avatar employee in the scene and forces a
    /// fresh portrait capture for each, in one pass — for Tad's "hit Update in the AOD and see it
    /// everywhere live" workflow (2026-09-30), instead of needing to re-hire or reload to see a
    /// part-weight/finalize change reflected. Skips fixed-avatar employees (RefreshAvatarAppearance
    /// already no-ops for those) and any employee missing a record entirely. Editor/Play-mode only
    /// in practice — the AOD panel that calls this is itself editor-only.</summary>
    public void RefreshAllModularAvatars()
    {
        if (EmployeeRegistry.Instance == null) return;
        ModularAvatarAssembler.ClearMeshCaches();   // a Blender re-export updates meshes in place; stale cached copies would otherwise be reused

        // Snapshot first — RefreshAvatarAppearance destroys/recreates each employee's "ModularAvatar"
        // child, which could otherwise disturb registry enumeration mid-iteration.
        var identities = EmployeeRegistry.Instance.All.ToList();
        int refreshed = 0;

        foreach (var identity in identities)
        {
            if (identity == null || identity.Record == null || !UsesModularAvatar(identity.Record)) continue;
            RefreshLookAndPortrait(identity);
            refreshed++;
        }

        // Hiring Board candidates have portraits too (no in-world body) — re-shoot them so the board matches the library.
        if (HiringService.Instance != null && EmployeePhotoBooth.Instance != null)
            foreach (var candidate in HiringService.Instance.Roster.ToList())
                if (candidate?.record != null && UsesModularAvatar(candidate.record))
                    EmployeePhotoBooth.Instance.GeneratePortraitForRecord(candidate.record);

        Debug.Log($"[EmployeeSpawner] Refreshed {refreshed} live modular avatar(s) + portraits from current AOD data.");
    }

    /// <summary>Dedicated fixed-look FBX for roles that always use the same model — null for
    /// every other role, which then falls through to the random modular avatar (if enabled) or
    /// the default worker mesh.</summary>
private static GameObject _buyerAvatarFemale;
    private static GameObject BuyerAvatarFemale()
    {
        if (_buyerAvatarFemale == null) _buyerAvatarFemale = Resources.Load<GameObject>("Prefabs/BuyerAvatar_Female");
        return _buyerAvatarFemale;
    }

private GameObject FixedAvatarFor(EmployeeRole role, EmployeeGender gender, string employeeGuid)
    {
        var pool = FixedPoolFor(role, gender);
        if (pool == null || pool.Length == 0) return null;
        if (pool.Length == 1) return pool[0];

        int seed  = ModularAvatarAssembler.StableSeed(employeeGuid);
        int index = ((seed % pool.Length) + pool.Length) % pool.Length;
        return pool[index];
    }

    /// <summary>The one-piece models for this job and gender, or null = the modular avatar. (PodiumCast copies them for the title menu.)</summary>
    public GameObject[] FixedPoolFor(EmployeeRole role, EmployeeGender gender)
    {
        // Each pool is split by gender so the picked model always matches the employee's actual
        // gender — a female-named hire never ends up with the male body (the bug Tad reported).
        // "Random" means random among that gender's own variants (today just one per gender; room
        // to grow later as more variants get added), never a coin flip on which gender shows up.
        bool female = gender == EmployeeGender.Female;
        return role switch
        {
            // HR shares the Boss look (2026-09-21, Tad's ask) — both are office/management staff.
            EmployeeRole.Boss or EmployeeRole.HR
                => PoolOrSingle(female ? _bossAvatarModelPoolFemale : _bossAvatarModelPoolMale, _bossAvatarModel),
            EmployeeRole.Exterminator     => PoolOrSingle(female ? _exterminatorAvatarModelPoolFemale : _exterminatorAvatarModelPoolMale, _exterminatorAvatarModel),
            EmployeeRole.InventoryControl => PoolOrSingle(null, female ? _icAvatarModelFemale : _icAvatarModel),
            EmployeeRole.Security         => PoolOrSingle(female ? _securityAvatarModelPoolFemale : _securityAvatarModelPoolMale, _securityAvatarModel),
            EmployeeRole.TruckDriver      => PoolOrSingle(null, female ? _truckDriverAvatarModelFemale : _truckDriverAvatarModel),
            // Receiver / Reach Truck Operator / Dock Stocker Operator / Order Selector — fixed
            // Polyperfect construction-worker look by default (reverted 2026-09-27; briefly split
            // by gender in between, see git history), UNLESS AvatarPartLibrary now has a real "body"
            // part for this employee's gender, in which case we fall through to the modular
            // assembler instead. This check is live/dynamic (re-evaluated on every spawn), not a
            // one-time switch — the day a real modular body gets dropped into the library for a
            // gender, every subsequent hire/spawn of that gender for these 4 roles automatically
            // starts using it, no further code change needed. Gated per-gender because a working
            // body for one gender says nothing about the other (that's exactly how the original
            // body_floor pair broke — one side had no body part cataloged at all).
            EmployeeRole.Receiver or EmployeeRole.ReachTruckOperator or EmployeeRole.DockStockerOperator
                or EmployeeRole.OrderSelector
                => ModularBodyExists(gender, this)
                    ? null
                    : PoolOrSingle(null, female ? _floorWorkerAvatarModelFemale : _floorWorkerAvatarModel),
            // Admin uses the reporter look, matching EmployeePhotoBooth's portrait mapping — added
            // 2026-09-22. Previously fell through to the generic default (man_large/woman_large),
            // which disagreed with the portrait and was the actual bug (not the portrait, which was
            // already correctly mapped to reporter — see EmployeePhotoBooth.GetPrefabForRoleAndGender).
            // The Buyer wears the Admin uniform (Tad, 2026-12-12): shirt and tie, skirt and heels for her.
            // The Buyer is her own look (Tad, 2026-12-13): a skirt suit and pumps (Resources/Prefabs/BuyerAvatar_Female). Falls back to the Admin look if it is missing.
            EmployeeRole.Buyer => PoolOrSingle(null, female ? (BuyerAvatarFemale() ?? _adminAvatarModelFemale) : _adminAvatarModel),
            EmployeeRole.Admin => PoolOrSingle(null, female ? _adminAvatarModelFemale : _adminAvatarModel),
            // The porter: coveralls and no hard hat (ModularAvatarAssembler.PorterLook).
            EmployeeRole.Sanitation when ModularBodyExists(gender, this) => null,
            // Every remaining role (Supervisor, Sanitation placeholders) — still reads
            // as a blend of men and women overall, since the employee population itself is a blend;
            // each individual hire just always matches their own gender now.
            _ => PoolOrSingle(female ? _workerAvatarModelPoolFemale : _workerAvatarModelPoolMale,
                    female ? _workerFemaleAvatarModel : _workerMaleAvatarModel),
        };
    }

    /// <summary>True once AvatarPartLibrary has at least one WORKING "body" part for this gender —
    /// the live gate FixedAvatarFor uses to decide whether the 4 floor-worker roles should use the
    /// modular assembler instead of the fixed Polyperfect look. Gated behind
    /// _floorWorkersUseModularBodyIfAvailable (default OFF, see its tooltip) so cataloging a WIP body
    /// part can never silently go live for every employee the instant a rescan picks it up — that's
    /// exactly what broke every Receiver/RTO/DSO/OrderSelector on 2026-09-27 when this used to be an
    /// unconditional existence check. Also requires an actual SkinnedMeshRenderer with bones on the
    /// part's own prefab root — a plain unskinned MeshRenderer (man_body_warehouseCaucasian's bug:
    /// can never be posed, permanent T-pose) can never pass this even with the flag on. This does NOT
    /// (and structurally cannot) catch bad skin WEIGHTS on an otherwise-real SkinnedMeshRenderer
    /// (woman_body_warehouseCaucasian's bug: renders scrambled) — that needs a human to actually look
    /// at it in Play Mode, which is the entire reason this is a manual flag and not an automatic one.</summary>
    private static bool ModularBodyExists(EmployeeGender gender, EmployeeSpawner instance)
    {
        if (instance == null || !instance._floorWorkersUseModularBodyIfAvailable) return false;
        // Male modular bodies enabled 2026-10-08 (Male Regular body finalized); the female-only gate was removed.
        var lib = ModularAvatarAssembler.LoadLibrary();
        if (lib == null) return false;
        string g = gender == EmployeeGender.Female ? "female" : "male";
        foreach (var part in lib.VariantsFor(g, "torso").Concat(lib.VariantsFor(g, "body")))
        {
            if (!part.MetadataReviewed) continue; // only AOD-submitted/finalized parts count — a raw, un-reviewed scan result never should
            var prefab = lib.PrefabFor(part);
            if (prefab != null && prefab.GetComponentInChildren<SkinnedMeshRenderer>(true)?.bones?.Length > 0)
                return true;
        }
        return false;
    }

    /// <summary>Prefers the pool array (random-but-stable pick) when it has entries; otherwise
    /// wraps the single legacy field so existing Inspector wiring keeps working untouched.</summary>
    private static GameObject[] PoolOrSingle(GameObject[] pool, GameObject single)
    {
        if (pool != null && pool.Length > 0) return pool;
        return single != null ? new[] { single } : null;
    }

    // ─── Fixed avatar overlay ───────────────────────────────────────────────────
    // Same overlay technique as ApplyModularAvatar (worker keeps its NavMeshAgent/EmployeeIdentity/
    // scripts; the visual model rides along), but instantiates a fixed, pre-rigged Humanoid FBX
    // instead of randomly-assembled parts — for roles with a dedicated look that should never vary.
    private void ApplyFixedAvatar(EmployeeIdentity identity, GameObject fixedModel)
    {
        if (fixedModel == null) return;

        var workerAnimator = identity.GetComponentInChildren<Animator>(true);

        var avatar = VisualCopy(fixedModel);

        // Third-party character packs (e.g. Polyperfect) ship their own locomotion stack on the
        // root — a CharacterController, NavMeshAgent, and wander/AI script — meant for the model
        // to drive itself standalone. Here the avatar is a pure visual overlay riding under the
        // worker's own EmployeeIdentity/NavMeshAgent/AiNavigation, so those components must come
        // off or they'd fight the worker's real movement (double NavMeshAgent, a second collider
        // volume, and a wander script yanking the mesh off in its own direction).

        // Hide the worker's own animated mesh — the fixed avatar replaces it visually.
        foreach (var smr in identity.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            smr.enabled = false;

        var t = avatar.transform;
        t.SetParent(identity.transform, worldPositionStays: false);
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.identity;
        t.localScale    = Vector3.one;
        avatar.name = "FixedAvatar";
        SetLayerRecursively(avatar, AvatarLayerFor(identity));

        foreach (var smr in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            UseFixedBounds(smr);

        // The fixed FBX already imported its own Humanoid Avatar (Create From This Model) — keep
        // it, only fall back to the worker's avatar if for some reason it's missing. Always take
        // the worker's controller so the same animation clips drive this model too.
        var modAnimator = avatar.GetComponent<Animator>();
        if (modAnimator == null) modAnimator = avatar.AddComponent<Animator>();
        if (modAnimator.avatar == null && workerAnimator != null) modAnimator.avatar = workerAnimator.avatar;
        if (workerAnimator != null) modAnimator.runtimeAnimatorController = ControllerFor(identity, workerAnimator.runtimeAnimatorController);
        modAnimator.applyRootMotion = false;
        modAnimator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;   // off-screen: state machine + events run, bones are not written
        modAnimator.enabled = true;
        modAnimator.Rebind();
        // See the matching comment in ApplyModularAvatar — frame 0 of these clips is a literal
        // bind-pose reference frame, so Update(0f) is a no-op; a small nonzero delta is what
        // actually steps the rig into a real animated pose immediately, regardless of timeScale.
        // 0.4s (see ApplyModularAvatar) reliably clears the hold.
        modAnimator.Update(0.4f);

        var sampleBone = FindDeepByName(avatar.transform, "LowerLeg.R");
        avatar.AddComponent<ModularAvatarRig>().Init(workerAnimator, modAnimator, sampleBone);
        DuckUnder.Attach(modAnimator);
        FootContactShadow.Attach(avatar, identity.transform);   // soft ground shadows under the feet/body so the avatar doesn't look like it floats
    }

    /// <summary>A copy of a character model for looks only. It is stripped before it wakes up: its own walker used to look for the walkable floor
    /// at the world's origin first, one error per person on every load.</summary>
    internal static GameObject VisualCopy(GameObject model)
    {
        var asleep = new GameObject("VisualCopy");
        asleep.SetActive(false);
        var copy = Instantiate(model, asleep.transform);
        StripForeignLocomotion(copy);
        copy.transform.SetParent(null, false);
        Destroy(asleep);
        return copy;
    }

    // ─── Overlay cleanup ────────────────────────────────────────────────────────
    /// <summary>Removes locomotion/AI components a third-party character prefab (e.g. Polyperfect)
    /// ships on its own root, which are meant for the model to drive itself standalone and would
    /// otherwise conflict with the worker's own NavMeshAgent/AiNavigation once this is parented on
    /// as a visual-only overlay.</summary>
    private static void StripForeignLocomotion(GameObject avatar)
    {
        // Wander script first — it RequireComponents CharacterController, so Unity refuses to
        // remove the controller while the script is still attached to the same GameObject.
        foreach (var wander in avatar.GetComponentsInChildren<Polyperfect.People.People_WanderScript>(true))
            DestroyImmediate(wander);
        foreach (var cc in avatar.GetComponentsInChildren<CharacterController>(true))
            DestroyImmediate(cc);
        foreach (var nav in avatar.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true))
            DestroyImmediate(nav);
    }

    
private static Transform FindDeepByName(Transform parent, string boneName)
    {
        if (parent.name == boneName) return parent;
        foreach (Transform c in parent)
        {
            var r = FindDeepByName(c, boneName);
            if (r != null) return r;
        }
        return null;
    }

    /// <summary>Avatars live on their own "Avatars" layer so a Render Objects feature can redraw them over the SSAO pass (SSAO made them look like coal dust,
    /// Tad 2026-10-11). The portrait booth keeps whatever layer its identity has - its camera culls by layer.</summary>
    private static int AvatarLayerFor(EmployeeIdentity identity)
    {
        int own = identity.gameObject.layer;
        if (own == LayerMask.NameToLayer("PhotoBoothFX")) return own;
        int l = LayerMask.NameToLayer("Avatars");
        return l >= 0 ? l : own;
    }

    /// <summary>Skinned mesh of a worker avatar: a fixed box 4 m across round the body (standing, bending, sitting on a
    /// machine all fit), so frustum culling never hides a visible worker and an off-screen one is not skinned.</summary>
    public static void UseFixedBounds(SkinnedMeshRenderer smr)
    {
        const float size = 4f;     // metres: covers a 2 m figure even if the root bone sits at the feet
        Transform space = smr.rootBone != null ? smr.rootBone : smr.transform;
        float s = Mathf.Max(0.0001f, Mathf.Abs(space.lossyScale.x));
        // Root bone = the hips (about 1 m up): centre the box on it. No root bone: the avatar root at the feet, so lift the box 1 m.
        Vector3 centre = smr.rootBone != null ? Vector3.zero : new Vector3(0f, 1f / s, 0f);
        smr.updateWhenOffscreen = false;
        smr.localBounds = new Bounds(centre, Vector3.one * (size / s));
    }

    private static void SetLayerRecursively(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform c in go.transform) SetLayerRecursively(c.gameObject, layer);
    }
}
