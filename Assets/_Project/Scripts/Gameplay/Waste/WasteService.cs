using System.Collections.Generic;
using System.Linq;
using GameCore.Economy;
using GameCore.Hud;
using GameCore.Inventory;
using GameCore.Labor;
using GameCore.Services;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The dumpster in the running game (2026-12-23). Dock > Dumpster (<see cref="WasteUI"/>) pays for one at a door, a flatbed brings it
/// (<see cref="WasteTruck"/>), reach trucks throw rotten pallets into it (ReachTruckOperator.Dump), and the flatbed takes it away again.
/// While it is ordered or stands there the door is claimed, so no other truck can use it and nothing can be booked on it.
/// Only the state is saved: a trip under way starts over after a load.
/// </summary>
public class WasteService : MonoBehaviour
{
    /// <summary>What a Dump job has as its destination.</summary>
    public const string Destination = "Dumpster";
    /// <summary>If the road stays blocked for this long (game minutes) the dumpster is set down without the drive.</summary>
    private const float GiveUpMinutes = 240f;

    private static WasteService s_instance;
    private static WasteState s_state = new();
    private static object s_turn;
    private static float s_waited;

    private Dumpster _box;
    private WasteTruck _truck;
    private Coroutine _trip;
    private DockSlot _dock;
    private float _next, _lost;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { s_instance = null; s_state = new WasteState(); s_turn = null; s_waited = 0f; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (s_instance != null) return;
        var go = new GameObject("WasteService");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<WasteService>();
        SceneManager.sceneLoaded += s_instance.SceneLoaded;
    }

    private void OnDestroy() { SceneManager.sceneLoaded -= SceneLoaded; if (s_instance == this) s_instance = null; }
    private void SceneLoaded(Scene s, LoadSceneMode m) => Restore(null);

    // ── state ─────────────────────────────────────────────────────────────────────────────────────────────

    public static WasteState State => s_state;
    public static DumpsterStage Stage => s_state.Stage;
    /// <summary>The door a dumpster stands at or is on its way to; 0 = none.</summary>
    public static int Door => s_state.Stage == DumpsterStage.None ? 0 : s_state.door;
    public static Transform Truck => s_instance != null && s_instance._truck != null ? s_instance._truck.transform : null;
    public static DockSlot Dock => s_instance != null ? s_instance._dock : null;

    public static WasteState Capture() => s_state;

    public static void Restore(WasteState saved)
    {
        s_state = WasteRules.Clean(saved);
        s_turn = null; s_waited = WasteRules.CallMinutes;
        if (s_instance == null) return;
        s_instance.StopTrip();
        s_instance.Remove();
        s_instance._dock = null; s_instance._lost = 0f; s_instance._next = 0f;
    }

    private void StopTrip()
    {
        if (_trip != null) StopCoroutine(_trip);
        _trip = null;
        if (_truck != null) Destroy(_truck.gameObject);
        _truck = null;
    }

    private void Remove() { if (_box != null) Destroy(_box.gameObject); _box = null; }

    private static DockSlot Find(int door) => door > 0 ? DockSlot.All.FirstOrDefault(d => d != null && d.DoorNumber == door) : null;

    // ── ordering ──────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Null = it can come to this door, otherwise why not.</summary>
    public static string WhyNot(DockSlot dock)
    {
        if (!SpoilageService.Active) return "Not while HAL is running the place.";
        if (s_state.Stage != DumpsterStage.None) return "There is one already.";
        if (dock == null) return "That door is gone.";
        if (dock.IsOccupied) return "A truck is using it.";
        if (ServiceLocator.TryGet(out DockScheduleService book) && book != null &&
            !book.ClearDoor(dock.DoorNumber, SpoilageService.Today, false, out _, out string stuck)) return stuck;
        if (!ServiceLocator.TryGet(out MoneyService money) || money == null || !money.CanAfford(WasteRules.Price)) return "You can't afford it.";
        return null;
    }

    public static bool Order(DockSlot dock)
    {
        if (WhyNot(dock) != null || !ServiceLocator.TryGet(out MoneyService money)) return false;
        money.Deduct(WasteRules.Price, FinanceCategory.Garbage);
        if (ServiceLocator.TryGet(out DockScheduleService book) && book != null &&
            book.ClearDoor(dock.DoorNumber, SpoilageService.Today, true, out int moved, out _) && moved > 0)
            SystemsLogWindow.Log($"{moved} truck booking{(moved == 1 ? "" : "s")} moved off door {dock.DoorNumber} to make room for the dumpster.");
        s_state.Stage = DumpsterStage.Coming; s_state.door = dock.DoorNumber; s_state.fill = 0; s_state.seed = Random.Range(1, 100000);
        s_waited = 0f;
        dock.Claim();
        if (s_instance != null) { s_instance._dock = dock; s_instance._next = 0f; }
        SystemsLogWindow.Log($"Dumpster ordered for door {dock.DoorNumber}, ${WasteRules.Price:N0}. The flatbed is on its way.");
        return true;
    }

    public static bool Haul()
    {
        if (s_state.Stage != DumpsterStage.Here) return false;
        s_state.Stage = DumpsterStage.Going;
        s_waited = 0f;
        SystemsLogWindow.Log($"The waste company is coming to take the dumpster at door {s_state.door} away.");
        return true;
    }

    // ── keeping it there ──────────────────────────────────────────────────────────────────────────────────

    private void Update()
    {
        if (s_state.Stage == DumpsterStage.None) return;
        s_waited += GameClock.DeltaMinutes;
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.5f;

        if (_dock == null || _dock.DoorNumber != s_state.door) _dock = Find(s_state.door);
        if (_dock == null)
        {
            _lost += 0.5f;   // a load puts the doors back within moments; after that the door really is gone
            if (_lost < 20f) return;
            Debug.LogWarning($"[WasteService] Door {s_state.door} no longer exists: the dumpster goes with it.");
            SystemsLogWindow.LogWarning($"Door {s_state.door} is gone, and its dumpster with it.");
            StopTrip(); Remove(); s_state.Stage = DumpsterStage.None; s_state.door = 0;
            return;
        }
        _lost = 0f;
        if (!_dock.IsOccupied) _dock.Claim();
        // A truck booked further out stayed on this door: move it once it is 12 hours away and the dumpster is still here.
        if (ServiceLocator.TryGet(out DockScheduleService book) && book != null &&
            book.ClearDoor(s_state.door, SpoilageService.Today, true, out int moved, out _) && moved > 0)
            SystemsLogWindow.Log($"{moved} truck booking{(moved == 1 ? "" : "s")} moved off door {s_state.door}: the dumpster is still there.");

        if (s_state.Stage != DumpsterStage.Coming && _box == null) SetDown();
        if (_trip != null) return;
        bool coming = s_state.Stage == DumpsterStage.Coming;
        if (s_state.Stage == DumpsterStage.Here || s_waited < WasteRules.CallMinutes || (!coming && OnTheWay() > 0)) return;

        if (EmployeeCarService.TryClearRoad(out var yard, out var prefab)) _trip = StartCoroutine(Trip(yard, prefab, coming));
        else if (s_waited > GiveUpMinutes)
        {
            Debug.LogWarning("[WasteService] The road at the gate never came free (or there is no gate): doing it without the drive.");
            if (coming) { SetDown(); Arrived(); } else Gone();
        }
    }

    private System.Collections.IEnumerator Trip(EmployeeCar.Yard yard, GameObject prefab, bool deliver)
    {
        _truck = WasteTruck.Make(prefab, yard);
        if (deliver)
        {
            if (_box == null) _box = Dumpster.Make(s_state.seed);
            yield return _truck.Deliver(yard, _dock, _box, Arrived);
        }
        else yield return _truck.Collect(yard, _dock, _box, Gone);
        _truck = null; _trip = null;
    }

    private void SetDown()
    {
        if (_box == null) _box = Dumpster.Make(s_state.seed);
        Vector3 at = _dock.transform.position + WasteTruck.Out(_dock) * WasteTruck.NearEdge;
        var yard = FindAnyObjectByType<TruckYardManager>();
        at.y = yard != null && yard.SpawnPointTransform != null ? yard.SpawnPointTransform.position.y : 0f;
        _box.transform.SetPositionAndRotation(at, Quaternion.LookRotation(WasteTruck.Out(_dock)));
        _box.SetFill(s_state.fill);
    }

    private void Arrived()
    {
        s_state.Stage = DumpsterStage.Here;
        SystemsLogWindow.Log($"The dumpster is at door {s_state.door}. It takes {WasteRules.Capacity} pallets.");
    }

    /// <summary>It is on the truck (the box itself leaves with it): the door is free again.</summary>
    private void Gone()
    {
        if (_box != null && _box.transform.parent == null) Destroy(_box.gameObject);
        _box = null;
        SystemsLogWindow.Log($"The dumpster is gone. Door {s_state.door} is free again.");
        s_state.Stage = DumpsterStage.None; s_state.door = 0; s_state.fill = 0;
        if (_dock != null) _dock.Release();
        _dock = null;
    }

    // ── dump jobs ─────────────────────────────────────────────────────────────────────────────────────────

    private static bool Live(WorkTask t) => t.Status != WorkTaskStatus.Complete && t.Status != WorkTaskStatus.Cancelled;

    private static int OnTheWay() => ServiceLocator.TryGet(out WorkQueueSystem q) && q != null
        ? q.Tasks.Count(t => t.Type == WorkTaskType.Dump && t.Status == WorkTaskStatus.Assigned) : 0;

    public static int JobsWaiting => ServiceLocator.TryGet(out WorkQueueSystem q) && q != null ? q.Tasks.Count(t => t.Type == WorkTaskType.Dump && Live(t)) : 0;

    /// <summary>May a reach truck set off with one more pallet?</summary>
    public static bool MayStart() => WasteRules.RoomFor(s_state, OnTheWay());
    public static bool TakesPallet() => WasteRules.TakesPallet(s_state) && s_instance != null && s_instance._box != null && s_instance._dock != null;

    /// <summary>Null = a Dump job can be made for this pallet, otherwise why not.</summary>
    public static string WhyNotDump(PalletMasterRecord r)
    {
        if (!SpoilageService.IsRotten(r)) return "Only rotten stock goes in the dumpster.";
        if (!ServiceLocator.TryGet(out WorkQueueSystem q) || q == null) return "No work queue.";
        foreach (var t in q.Tasks)
            if (t.PalletId == r.PalletId && Live(t))
            {
                if (t.Type == WorkTaskType.Dump) return "Already on the list.";
                if (t.Status == WorkTaskStatus.Assigned || PalletLifecycleResolver.IsReservedByTask(r.PalletId, out _)) return "Someone is working on it.";
            }
        return null;
    }

    public static bool Dump(PalletMasterRecord r, string from)
    {
        if (WhyNotDump(r) != null || !ServiceLocator.TryGet(out WorkQueueSystem q)) return false;
        q.CancelTasksForPallet(r.PalletId);   // a putaway nobody has started
        var area = PalletData.AreaCategory.Grocery;
        q.CreateTask(WorkTaskType.Dump, EmployeeRole.ReachTruckOperator, r.PalletId, "Dump rotten pallet", from, Destination, area, 200, null, r.SkuId);
        return true;
    }

    public static int DumpAll()
    {
        int n = 0;
        foreach (var r in SpoilageService.Rotten.ToList()) if (Dump(r, WhereIs(r))) n++;
        return n;
    }

    /// <summary>Where the pallet stands, for the Work Queue: rack slot, lane slot or the floor.</summary>
    public static string WhereIs(PalletMasterRecord r)
    {
        var slot = LocationRegistry.All.FirstOrDefault(l => l != null && l.PalletId == r.PalletId);
        if (slot != null) return slot.Address;
        return ServiceLocator.TryGet(out InventoryService inv) && inv.TryGetPalletSlot(r.PalletId, out var lane) ? "STG" + lane.Name : "Floor";
    }

    /// <summary>One truck at a time at the open door.</summary>
    public static bool TakeTurn(Object truck)
    {
        if (s_turn is Object other && other != null && other != truck) return false;
        s_turn = truck;
        return true;
    }

    public static void EndTurn(Object truck)
    {
        if (!ReferenceEquals(s_turn, truck)) return;
        s_turn = null;
        if (Dock != null) Dock.SetDoorForcedOpen(false);
    }

    /// <summary>Where the next pallet lands.</summary>
    public static Vector3 NextSpot() => s_instance._box.SpotFor(s_state.fill);

    /// <summary>It is in. The goods were paid for when they were bought, so the loss is only counted, not charged again.</summary>
    public static void Dumped(PalletMasterRecord r)
    {
        s_state.fill = Mathf.Min(WasteRules.Capacity, s_state.fill + 1);
        s_state.palletsDumped++;
        int loss = r != null && ServiceLocator.TryGet(out InventoryService inv) ? SpoilageRules.Loss(r, inv.GetSkuData(r.SkuId)) : 0;
        s_state.goodsLost += loss;
        if (s_instance != null && s_instance._box != null) s_instance._box.SetFill(s_state.fill);
        SystemsLogWindow.Log($"Rotten pallet dumped: ${loss:N0} of goods in the bin ({s_state.fill} of {WasteRules.Capacity}).");
    }

    // ── alerts (called by HudAlertsRuntime every second) ──────────────────────────────────────────────────

    public static void KeepAlerts()
    {
        if (s_state.Stage != DumpsterStage.Here || s_state.fill < WasteRules.Capacity || Dock == null) return;
        HudAlerts.Keep("dumpster-full", HudAlertLevel.Warning, "The dumpster is full", $"Door {s_state.door} stays closed to trucks until it is hauled away.",
            Dock.transform.position, WasteUI.Open, "Click to have it hauled away");
    }
}
