using System.Collections.Generic;
using System.Linq;
using GameCore.Inventory;
using GameCore.Services;
using UnityEngine;

namespace GameCore.Labor
{
    /// <summary>
    /// Scans pick slots for replenishment need: an empty pick slot that has a SKU assigned (via
    /// SlotAssignmentService) but no pallet. When a reserve slot somewhere holds that SKU, creates
    /// a Replenish WorkTask targeting the FIFO-oldest matching reserve pallet (by
    /// PalletMasterRecord.ReceivedDayNumber) as the source and the empty pick slot as the
    /// destination. Both endpoints are locked (Reserved) immediately so the same reserve pallet or
    /// pick slot can't be double-assigned by a later scan tick before a Reach Truck claims the task.
    ///
    /// Self-bootstrapping (same pattern as ReceivingService/TrailerOffloadController).
    /// </summary>
    public class ReplenishmentService : MonoBehaviour
    {
        private const float ScanInterval = 2f;

        /// <summary>Replenish tasks start at the same priority as every other task (100) so a replenishment that cannot be done
        /// never starves putaways; the player raises priority in the Work Queue when a pick face needs filling first.</summary>
        public const int ReplenishPriority = 200;   // 2026-10-20: Putaway 100 / Replenish 200 / PalletPick 300; the player adjusts in the Work Queue

        private static ReplenishmentService _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            // HideInHierarchy + DontDestroyOnLoad, NOT HideAndDontSave: with Enter Play Mode Options (no domain
            // reload) a HideAndDontSave object survives exiting Play, so every session/recompile left another
            // copy running (6 found live 2026-09-23). This one is destroyed on Play exit; sweep any leftovers.
            foreach (var stale in Resources.FindObjectsOfTypeAll<ReplenishmentService>())
                if (stale != null && stale != _instance) DestroyImmediate(stale.gameObject);
            if (_instance != null) return;
            var go = new GameObject("[ReplenishmentService]") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ReplenishmentService>();
        }

        private WorkQueueSystem _workQueue;
        private InventoryService _inventoryService;
        private float _nextScan;

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + ScanInterval;

            if (!ServiceLocator.TryGet(out _workQueue) || _workQueue == null) return;
            if (!ServiceLocator.TryGet(out _inventoryService) || _inventoryService == null) return;

            ScanForReplenishmentNeeds();
        }

        private void ScanForReplenishmentNeeds()
        {
            foreach (var pick in LocationRegistry.PickLocations)
            {
                if (!pick.IsAvailable) continue; // occupied, reserved, or on hold — nothing to do

                if (!SlotAssignmentService.TryGetSku(pick.Address, out string skuId) || string.IsNullOrEmpty(skuId))
                    continue; // no item assigned to this pick face

                if (HasPendingReplenishment(pick.Address)) continue; // already in flight

                if (!TryFindOldestReserve(_inventoryService, skuId, out LocationData reserve)) continue;
                if (PalletStandingAtFace(pick, skuId)) continue;

                CreateReplenishTask(pick, reserve, skuId);
            }
        }

        private bool HasPendingReplenishment(string pickAddress)
        {
            // Cancelled counts as finished here, not pending — a cancelled replenish left in the list
            // would otherwise block this pick address from ever getting a new one.
            return _workQueue.Tasks.Any(t =>
                t.Type == WorkTaskType.Replenish &&
                t.Status != WorkTaskStatus.Complete &&
                t.Status != WorkTaskStatus.Cancelled &&
                t.ToLocation == pickAddress);
        }

        /// <summary>
        /// FIFO: the Occupied reserve slot holding this SKU whose pallet was received earliest.
        ///
        /// Static and public because outbound PalletPick needs the identical question answered — a
        /// Reach Truck taking a full pallet to a staging lane picks its source exactly the way
        /// replenishment does. Two copies of this rule would eventually disagree about which pallet is
        /// next and rotate stock differently depending on where it was going.
        ///
        /// Occupied specifically, never Reserved: a Reserved slot is already promised to another task,
        /// and handing it out twice is how two trucks get sent for one pallet.
        /// </summary>
        public static bool TryFindOldestReserve(InventoryService inventory, string skuId, out LocationData best)
            => TryFindOldest(inventory, skuId, LocationRegistry.ReserveLocations, out best);

        /// <summary>
        /// A full pallet of this SKU anywhere in the racking — reserve first, then a PICK FACE.
        ///
        /// Outbound pallet picking asks this rather than TryFindOldestReserve, because a customer
        /// ordering whole pallets should get whole pallets moved by a Reach Truck wherever they happen
        /// to be standing. Refusing to take one off a pick face meant an order for three pallets could
        /// stall with a full pallet sitting in a pick slot, and the alternative — a selector walking off
        /// 120 cases by hand from that same face — is the slow way to move the identical freight.
        ///
        /// Reserve is still tried FIRST, and that ordering is the whole balance of it: pick faces exist
        /// so case picking has somewhere to go, and stripping one to fill a pallet order strands every
        /// case pick for that SKU until replenishment catches up. Reserve is the right source when it
        /// exists; a pick face is the right source when it doesn't.
        ///
        /// NOT included: pallets already standing in a staging lane. Those are reachable in principle
        /// (see ReachTruckOperator.FindExitAccessiblePallet) but the pickup path is a different
        /// routine, and only the exit-most pallet of a lane can be taken at all — so it needs its own
        /// work rather than being folded in here silently.
        /// </summary>
        public static bool TryFindOldestPalletAnywhere(InventoryService inventory, string skuId, out LocationData best)
        {
            if (TryFindOldest(inventory, skuId, LocationRegistry.ReserveLocations, out best)) return true;
            return TryFindOldest(inventory, skuId, LocationRegistry.PickLocations, out best);
        }

        /// <summary>
        /// A pallet of this SKU that's still sitting in a staging lane, its Putaway task not yet
        /// claimed by anyone — tried FIRST, ahead of TryFindOldestPalletAnywhere, so an outbound order
        /// released the moment freight for it comes off the truck can claim that freight directly
        /// instead of paying for a putaway trip immediately followed by a replenish trip back out.
        ///
        /// FIFO by ReceivedDayNumber, same rule as every other sourcing tier. Only pallets with a
        /// live (not Complete/Cancelled) Putaway task qualify — a pallet already staged as some OTHER
        /// order's picked outbound freight carries no Putaway task at all, so it can never be poached
        /// here. Deliberately does not verify the pallet is currently the lane's exit-most/reachable
        /// one — ReachTruckOperator's own pickup re-checks that immediately before grabbing anything
        /// and gracefully re-queues if it's since become buried, the same recovery Putaway itself
        /// already relies on.
        /// </summary>
        public static bool TryFindStagedPalletAwaitingPutaway(WorkQueueSystem workQueue, InventoryService inventory,
            string skuId, out string palletId, out string fromLocation)
        {
            palletId = null;
            fromLocation = null;
            if (workQueue == null || inventory == null || string.IsNullOrEmpty(skuId)) return false;

            int bestDay = int.MaxValue;

            foreach (var t in workQueue.Tasks)
            {
                if (t.Type != WorkTaskType.Putaway) continue;
                if (t.Status == WorkTaskStatus.Complete || t.Status == WorkTaskStatus.Cancelled) continue;
                if (string.IsNullOrEmpty(t.PalletId) || string.IsNullOrEmpty(t.FromLocation)) continue;

                var record = inventory.GetPallet(t.PalletId);
                if (record == null || record.SkuId != skuId || SpoilageService.IsRotten(record)) continue;
                if (PalletLifecycleResolver.IsReservedByTask(t.PalletId, out _)) continue;   // already claimed by another task
                // A pallet an order already picked (its PalletPick is Complete) is outbound freight, not stock awaiting putaway; its stale Putaway
                // task must not be handed out again (OG8851, 2026-11-04: a second pick for the same pallet blocked a fully loaded truck).
                string pid = t.PalletId;
                if (workQueue.Tasks.Any(x => x.Type == WorkTaskType.PalletPick && x.PalletId == pid && x.Status == WorkTaskStatus.Complete)) continue;

                if (record.ReceivedDayNumber < bestDay)
                {
                    bestDay = record.ReceivedDayNumber;
                    palletId = t.PalletId;
                    fromLocation = t.FromLocation;
                }
            }

            return palletId != null;
        }

        /// <summary>True when any pallet of this SKU exists to source from: racked reserve / pick stock, OR a pallet just received and still
        /// in a dock lane awaiting putaway. Order sourcing already takes the dock pallet first; the "no stock" tests (load card, restock hold,
        /// end-of-load cut) only looked at racks, so received freight read as out of stock and the cases were cut (Tad, 2026-11-07, OG2879 / OG2892).</summary>
        public static bool HasStockAnywhere(WorkQueueSystem workQueue, InventoryService inventory, string skuId)
        {
            if (inventory == null || string.IsNullOrEmpty(skuId)) return false;
            if (TryFindOldestPalletAnywhere(inventory, skuId, out _)) return true;
            return TryFindStagedPalletAwaitingPutaway(workQueue, inventory, skuId, out _, out _);
        }

        /// <summary>FIFO scan shared by both lookups above, so reserve and pick faces can't end up
        /// rotating stock by different rules.</summary>
        // Pallets a reach truck repeatedly failed to pull out of a rack (the pallet isn't where its slot says, or the forks can't
        // reach it). Without this the scanner immediately filed a fresh replenishment for the SAME pallet and the trucks retried
        // it forever, ahead of every putaway.
        private static readonly System.Collections.Generic.Dictionary<string, float> _unextractable =
            new System.Collections.Generic.Dictionary<string, float>();

        public static void MarkUnextractable(string palletId, float seconds)
        {
            if (string.IsNullOrEmpty(palletId)) return;
            _unextractable[palletId] = Time.time + seconds;
        }

        public static bool IsUnextractable(string palletId)
            => !string.IsNullOrEmpty(palletId) && _unextractable.TryGetValue(palletId, out float until) && Time.time < until;

        private static bool TryFindOldest(InventoryService inventory, string skuId,
                                          System.Collections.Generic.IEnumerable<LocationData> locations, out LocationData best)
        {
            best = null;
            if (inventory == null || string.IsNullOrEmpty(skuId) || locations == null) return false;

            int bestDay = int.MaxValue;

            foreach (var location in locations)
            {
                if (location.Status != LocationStatus.Occupied) continue;
                if (location.SkuId != skuId) continue;
                if (string.IsNullOrEmpty(location.PalletId)) continue;

                var record = inventory.GetPallet(location.PalletId);
                if (record == null || SpoilageService.IsRotten(record)) continue;

                // The pallet must physically exist. A location (or inventory record) can outlive its pallet — staged and carried
                // pallets are not saved — and a task filed against a ghost can never be done: the truck drives out, finds nothing
                // and aborts, and the replenishment gets filed again.
                var link = PalletMasterLink.Find(location.PalletId);
                if (link == null) continue;
                // ...and stand IN this slot. A slot whose recorded pallet is somewhere else (2026-10-22: 03-07-A1) is a ghost:
                // a reach truck reaches into an empty slot, misses, and the replenishment comes straight back.
                Vector3 at = link.transform.position, slot = location.WorldPosition;
                at.y = 0f; slot.y = 0f;
                if ((at - slot).sqrMagnitude > 0.81f) continue;
                if (IsUnextractable(location.PalletId)) continue;

                // RESERVED is exclusive (Tad, 2026-10-17): a pallet a live replenishment or pallet pick already claimed
                // can't be handed to a second task, even if its slot's status was reset (phantom-occupancy repair, reload).
                if (PalletLifecycleResolver.IsReservedByTask(location.PalletId, out _)) continue;

                if (record.ReceivedDayNumber < bestDay)
                {
                    bestDay = record.ReceivedDayNumber;
                    best = location;
                }
            }

            return best != null;
        }

        /// <summary>HOT replenishment: an order was shorted on this SKU and is waiting for its pick face to be refilled. It is an ordinary
        /// replenishment at the highest priority (900), so the next free reach truck goes for it; one already filed is raised to 900.
        /// Returns how many pick faces were filed or raised.</summary>
        public static int RequestHot(string skuId) => RequestHot(skuId, out _);

        /// <summary>As <see cref="RequestHot(string)"/>, and says WHY nothing was filed or raised (<paramref name="reason"/> is empty when something was).
        /// "Already on its way" is only said when a replenishment task for one of the SKU's pick faces really exists: block 10 (2026-11-29) logged it
        /// for every zero result, including "no reserve pallet is recorded anywhere", and an order then waited for a restock nobody would ever file.</summary>
        public static int RequestHot(string skuId, out string reason)
        {
            reason = "the replenishment service is not running";
            return _instance != null ? _instance.RequestHotInternal(skuId, out reason) : 0;
        }

        private int RequestHotInternal(string skuId, out string reason)
        {
            reason = "";
            if (_workQueue == null || _inventoryService == null || string.IsNullOrEmpty(skuId)) { reason = "the work queue or inventory is not available"; return 0; }
            int n = 0, picks = 0, alreadyPending = 0, notFree = 0, noReserve = 0;
            string firstNotFree = null;
            foreach (var pick in LocationRegistry.PickLocations)
            {
                if (!SlotAssignmentService.TryGetSku(pick.Address, out string assigned) || assigned != skuId) continue;
                picks++;

                var pending = _workQueue.Tasks.FirstOrDefault(t => t.Type == WorkTaskType.Replenish &&
                    t.Status != WorkTaskStatus.Complete && t.Status != WorkTaskStatus.Cancelled && t.ToLocation == pick.Address);
                if (pending != null)
                {
                    alreadyPending++;
                    if (pending.Priority < WorkTask.HotPriority) { pending.SetPriority(WorkTask.HotPriority); n++; }
                    continue;
                }
                if (!pick.IsAvailable) { notFree++; if (firstNotFree == null) firstNotFree = $"{pick.Address} is {pick.Status}"; continue; }
                if (!TryFindOldestReserve(_inventoryService, skuId, out LocationData reserve)) { noReserve++; continue; }
                if (PalletStandingAtFace(pick, skuId)) { notFree++; if (firstNotFree == null) firstNotFree = $"{pick.Address} has a pallet standing on it"; continue; }
                CreateReplenishTask(pick, reserve, skuId, WorkTask.HotPriority);
                n++;
            }
            if (n > 0) reason = "";
            else if (picks == 0) reason = "the item has no pick face assigned";
            else if (alreadyPending > 0) reason = "a replenishment for it is already on its way";
            else if (noReserve == 0 && notFree > 0) reason = $"its pick face is not free ({firstNotFree})";
            else reason = "no reserve pallet of it is recorded in a rack slot (the stock is in a slot that is not a reserve slot, on the floor, or its slot record is blank)";
            return n;
        }

        /// <summary>True while stock of this SKU can still reach its pick face: a received pallet waiting for putaway in a dock lane, a live
        /// replenishment to one of its pick faces, or a free pick face with a reserve pallet to fill it from. False = a restock hold would wait
        /// for something nobody can ever file (the stock exists but is invisible to replenishment). Unknown (service not running) = true.</summary>
        public static bool CanRestockSoon(string skuId)
        {
            if (_instance == null || string.IsNullOrEmpty(skuId)) return true;
            return _instance.CanRestockSoonInternal(skuId);
        }

        /// <summary>True when no pick face is assigned to the SKU (block 28, 2026-12-03: OG3343 sat Loaded 3.5 h held for SKUs 903561 / 999999 that had none).</summary>
        public static bool HasNoPickFace(string skuId)
        {
            if (string.IsNullOrEmpty(skuId)) return false;
            foreach (var pick in LocationRegistry.PickLocations)
                if (SlotAssignmentService.TryGetSku(pick.Address, out string assigned) && assigned == skuId) return false;
            return true;
        }

        private bool CanRestockSoonInternal(string skuId)
        {
            if (_workQueue == null || _inventoryService == null) return true;
            if (TryFindStagedPalletAwaitingPutaway(_workQueue, _inventoryService, skuId, out _, out _)) return true;
            bool anyFace = false;
            foreach (var pick in LocationRegistry.PickLocations)
            {
                if (!SlotAssignmentService.TryGetSku(pick.Address, out string assigned) || assigned != skuId) continue;
                anyFace = true;
                bool pending = _workQueue.Tasks.Any(t => t.Type == WorkTaskType.Replenish &&
                    t.Status != WorkTaskStatus.Complete && t.Status != WorkTaskStatus.Cancelled && t.ToLocation == pick.Address);
                if (pending) return true;
                if (pick.IsAvailable && TryFindOldestReserve(_inventoryService, skuId, out _)) return true;
            }
            // No pick face assigned at all is NOT hopeless: the bot (EnsurePickFaces) or the player can still slot the item, and then replenishment
            // can fill it. Only a face that exists but cannot be filled (the stock is misplaced or its slot record is blank) is given up on.
            return !anyFace;
        }

        private static readonly Dictionary<string, float> _standingWarnedAt = new Dictionary<string, float>();

        /// <summary>True when a pallet is physically standing at this pick face although its record says Available. Dropping a replenishment
        /// onto it stacks a second pallet on the first (block 18, 2026-11-30: 01-16-00 held a half-picked pallet, its record read free, the
        /// reach truck set another on top = OVERLAP, third block in a row with one). Same radius / height test as
        /// LocationRegistry.ReleasePhantomOccupancy. The task is simply not filed; the log names the pallet so the cause can be found.</summary>
        private static bool PalletStandingAtFace(LocationData pick, string skuId)
        {
            if (pick == null) return false;
            const float RadiusSq = 0.9f * 0.9f;
            Vector3 lp = pick.transform.position;
            foreach (var link in PalletMasterLink.All)
            {
                if (link == null) continue;
                Vector3 pp = link.transform.position;
                if (Mathf.Abs(pp.y - lp.y) > 0.8f) continue;
                float dx = pp.x - lp.x, dz = pp.z - lp.z;
                if (dx * dx + dz * dz > RadiusSq) continue;
                if (!_standingWarnedAt.TryGetValue(pick.Address, out float at) || Time.unscaledTime - at > 60f)
                {
                    _standingWarnedAt[pick.Address] = Time.unscaledTime;
                    Debug.LogWarning($"[ReplenishmentService] Pick face {pick.Address} reads {pick.Status} but pallet '{link.PalletId}' stands on it ({link.name}); " +
                                     $"not replenishing it with SKU {skuId} (it would stack a second pallet on the first). The face's record disagrees with the shelf.");
                }
                return true;
            }
            return false;
        }

        private void CreateReplenishTask(LocationData pick, LocationData reserve, string skuId, int priority = ReplenishPriority)
        {
            // Lock both ends immediately — see class summary.
            pick.Reserve();
            reserve.Reserve();

            var area = _inventoryService.GetSkuData(skuId)?.StorageArea ?? PalletData.AreaCategory.Grocery;
            string description = $"Replenish {pick.Address} with SKU {skuId} from {reserve.Address}";

            _workQueue.CreateTask(
                WorkTaskType.Replenish,
                EmployeeRole.ReachTruckOperator,
                reserve.PalletId,
                description,
                fromLocation: reserve.Address,
                toLocation: pick.Address,
                area: area,
                priority: priority);
        }
    }
}
