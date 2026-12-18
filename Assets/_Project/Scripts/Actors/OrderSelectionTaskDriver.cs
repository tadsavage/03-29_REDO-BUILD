using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameCore.Services;
using GameCore.Labor;
using GameCore.Inventory;
using GameCore.Persistence;

namespace GameCore.Actors
{
    /// <summary>
    /// Drives the "Order Selection" assignment for a dynamically-assigned employee — same shape as
    /// ReceivingTaskDriver (poll WorkQueueSystem, claim a task, walk there via AiNavigation.SeekPosition).
    ///
    /// SCOPE (fourth milestone): claims a pending OrderSelect task, walks to the best pick location
    /// for each not-yet-picked line item in turn, grabs cases onto a growing pallet that rides along
    /// with the selector. When a pallet "cubes out" (Ti*Hi-derived fill fraction hits 100%, standing
    /// in for the ~40x48x72" real-world cubing spec — no cubic-footage field exists on SkuData), a
    /// second pallet starts if the order isn't done yet; once BOTH pallets are cubed or the order is
    /// fully picked (whichever comes first), the selector delivers the pallet(s) to the order's
    /// assigned door's outbound staging lane (walking to the deepest open slot, same spot a real
    /// jack would back all the way into) before completing the task. No equipment/jack model yet —
    /// pallets are placeholder passengers on the selector, parented directly to them, until a later
    /// pass wires up real jack-carrying and an actual reverse-in animation.
    /// </summary>
    public partial class OrderSelectionTaskDriver : MonoBehaviour
    {
        private const float TaskPollInterval = 1f;
        private const float PickSecondsPerCase = 0.6f;

        /// <summary>Retry interval while a fully/partially-picked order has nowhere to stage (every
        /// lane full) — mirrors ReachTruckOperator's NoDestinationBackoff. Also the interval on which
        /// the held WorkTask's AssignedAtRealtime is refreshed, which is load-bearing: without it,
        /// WorkQueueSystem.ReleaseStaleAssignments (90s threshold) would eventually decide this claim
        /// is abandoned and hand it to a second selector — who would then build a SECOND pallet for
        /// the same order while this one is still physically carrying the first.</summary>
        private const float StagingRetryInterval = 15f;

        /// <summary>A selector's jack carries exactly 2 empty CHEPs (one front, one back) per Tad's
        /// spec — never more, regardless of how much of the order is still unpicked.</summary>
        private const int MaxPalletsPerOrder = 2;

        private static readonly Vector3[] PalletOffsets = { new Vector3(0.9f, 0f, 0.6f), new Vector3(0.9f, 0f, -0.6f) };

        private AiNavigation _nav;
        private EmployeeIdentity _identity;
        private WorkQueueSystem _workQueue;
        private OrderService _orderService;
        private InventoryService _inventoryService;

        private float _pollTimer;
        private bool _taskInProgress;

        /// <summary>Between jobs: no pick run, nothing in hand, not waiting to stage (BreakService waits for this).</summary>
        public bool IsIdle => !_taskInProgress && !_waitingForStagingSpace && _pallets.Count == 0;

        private WorkTask _currentTask;
        private OrderData _currentOrder;
        private readonly List<OutboundPalletBuilder> _pallets = new();

        // ── Same-customer continuation (Tad): one jack run stays on one customer. When the anchor's planned pallet is
        // built and the jack has room, the selector claims another planned pallet for that customer and keeps picking.
        // Everything on the jack stages into the ANCHOR's lane; the joined orders/tasks are finished alongside it.
        private OrderData _anchorOrder;
        private WorkTask _anchorTask;
        private readonly List<(OrderData order, WorkTask task)> _joinedTrips = new();

        // ── Staging-space-unavailable retry state (see StagingRetryInterval) ──────────────────────
        private bool _waitingForStagingSpace;
        private float _stagingRetryTimer;
        private OrderData.OrderStatus _pendingCompletionStatus;

        // Every selector, mounted or not (StartTooCloseToOtherJack: a selector still walking to its jack has already chosen its first stop).
        private static readonly HashSet<OrderSelectionTaskDriver> s_allDrivers = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDriverList() => s_allDrivers.Clear();

        private void Awake()
        {
            s_allDrivers.Add(this);
            _nav = GetComponent<AiNavigation>();
            ServiceLocator.TryGet(out _workQueue);
            ServiceLocator.TryGet(out _orderService);
            ServiceLocator.TryGet(out _inventoryService);
        }

        private void Update()
        {
            if (_nav == null) return;

            // Holding already-picked pallets with nowhere to stage them — keep the claim alive
            // (see StagingRetryInterval) and retry on an interval instead of claiming new work.
            // Checked BEFORE the _taskInProgress early-return below since that flag stays true the
            // whole time this driver is waiting.
            if (_waitingForStagingSpace)
            {
                _stagingRetryTimer -= Time.deltaTime;
                if (_stagingRetryTimer > 0f) return;
                _stagingRetryTimer = StagingRetryInterval;

                if (_currentTask != null) _currentTask.AssignedAtRealtime = Time.realtimeSinceStartup;
                _waitingForStagingSpace = false; // FinishOrder re-sets this if still blocked
                // Re-claim the busy flag before the retry's SeekPosition call — cleared above so the
                // agent could patrol while waiting, but SeekPosition needs it set (same invariant the
                // rest of this task's lifecycle holds from initial claim through to FinishOrderCleanup)
                // or AiNavigation's own waypoint-progression fallback can hijack the destination before
                // the arrival callback fires.
                _nav.SetTaskBusy(true);
                FinishOrder(_pendingCompletionStatus);
                return;
            }

            // Keep a live claim fresh. A big order easily takes longer than the queue's 90 s stale-claim sweep,
            // which would otherwise hand it to a second selector mid-pick.
            if (_taskInProgress && _currentTask != null) _currentTask.AssignedAtRealtime = Time.realtimeSinceStartup;

            CheckStrandedOnJack();
            CheckNoProgress();
            CheckDeadJackRider();

            if (_taskInProgress) return;
            if (BreakService.IsOnBreak(_identity ??= GetComponent<EmployeeIdentity>())) return;   // break called: no new work

            if (_workQueue == null)
            {
                ServiceLocator.TryGet(out _workQueue);
                if (_workQueue == null) return;
            }
            if (_orderService == null)
            {
                ServiceLocator.TryGet(out _orderService);
                if (_orderService == null) return;
            }
            if (_inventoryService == null)
            {
                ServiceLocator.TryGet(out _inventoryService);
                if (_inventoryService == null) return;
            }

            _pollTimer -= Time.deltaTime;
            if (_pollTimer > 0f) return;
            _pollTimer = TaskPollInterval;

            // A save is putting jack-carried pallets back on their jacks: don't claim work until they are (or the jack is lost).
            if (OutboundPalletPersistence.RestorePending) return;
            if (Time.time < _planRetryAfter) return;   // handed a planned pallet back (empty pick faces) a moment ago
            if (TryRescueStrandedJack()) return;      // a loaded jack left unmanned: deliver its pallet before taking new work
            // NO HAND PICKING (Tad, 2026-11-05): with jacks in the building but none free, a selector waits for one instead of
            // claiming a pick and doing it on foot with the pallet on their back. Only a building with no jack at all falls back.
            if (!JackAvailableForNextPick()) return;

            if (!TryClaimNextOrderTask(out _currentTask, out _currentOrder))
                return;

            _taskInProgress = true;
            _pickFloorKey = long.MinValue;   // a new trip starts at the beginning of the sequence
            _nav.SetTaskBusy(true);
            // A left-behind case-picked pallet going back to its pick slots (OrderSelectionTaskDriver.Returns.cs).
            if (_currentTask.Type == WorkTaskType.Return) { StartReturnRun(); return; }
            // Pallet jack if one is free (see OrderSelectionTaskDriver.PalletJack.cs), otherwise by hand.
            if (TryStartJackRun()) return;
            AdvanceToNextPick();
        }

        /// <summary>Finds the next unpicked line item's best pick location and walks there; if the
        /// order is fully picked, completes the task instead. If nothing remaining is reachable,
        /// abandons the task in place (left Assigned, not retried) rather than looping forever —
        /// same philosophy as ReceivingTaskDriver's orphan handling.</summary>
        private void AdvanceToNextPick()
        {
            if (ReturnsRequested) { StartCoroutine(MidPickReturnRoutine()); return; }
            if (_currentOrder.IsFullyPicked)
            {
                if (HelperNotNeeded()) { EndUnneededHelperTrip(); return; }
                CompleteCurrentOrder();
                return;
            }
            if (PlanTripDone()) { FinishPlanTrip(); return; }

            if (!TryFindBestPickLocation(_currentOrder, out var location, out var lineItem, out int takeQty))
            {
                // Everything left is being fetched by other selectors on this order.
                if (HelperNotNeeded()) { EndUnneededHelperTrip(); return; }

                // A bulk order's case picker is DONE the moment the only thing left is full pallets —
                // that work belongs to the Reach Trucks. Without this the selector would read the
                // pallet quantities as unreachable stock and report a short pick on a healthy order.
                // The order stays PartiallyPicked; whichever pallet pick lands last flips it to Staged
                // (OrderService.NotePalletPicked).
                if (_orderService.RemainingIsAllPalletPick(_currentOrder))
                {
                    Debug.Log($"[OrderSelectionTaskDriver] Order {_currentOrder.OrderId} ({_currentOrder.CustomerName}) " +
                              $"— loose cases done ({_currentOrder.TotalUnitsPicked}/{_currentOrder.TotalUnits}); the " +
                              $"balance is full pallets on the Reach Trucks. Delivering to staging.");
                    FinishOrder(OrderData.OrderStatus.PartiallyPicked);
                    return;
                }

                // No reachable location for any remaining line item — genuinely out of stock, not a
                // transient miss. Rather than stranding the WIP pallet wherever the selector happens
                // to be standing (the old behavior — permanent aisle debris, and the WorkTask sat
                // Assigned forever until the stale-assignment sweep freed it for another selector to
                // re-claim and build a *second* pallet from scratch), the order takes one of two
                // exits depending on whether anything was actually picked. Neither is a backorder:
                // this warehouse ships short or the player calls the order off.
                int pickedSoFar = _pallets.Sum(p => p != null ? p.TotalCases : 0);
                if (pickedSoFar > 0)
                {
                    // Short pick, not a backorder — this warehouse ships what it has. The cases that
                    // made it onto a pallet go to staging exactly like a full order and the shortfall
                    // shows in the Work Queue's Fill Rate column; billing already charges only for
                    // QuantityPicked (see OrderService.ShipOrder), so a 16/23 order bills 16.
                    LogShortTrip(_currentOrder);
                    FinishOrder();
                }
                else if (_currentTask != null && _currentTask.HasPlan && _currentOrder.TotalUnitsPicked < _currentOrder.TotalUnits)
                {
                    // A planned pallet that found every pick face empty is not "done": completing it used up one of the order's planned
                    // pallets for nothing, and with all of them burned the order could never finish (OG3814, 2026-11-04: seven plan tasks
                    // Complete, zero cases picked). Hand it back and try again once replenishment has stocked the faces.
                    HandPlanTaskBack();
                }
                else if (_orderService.HasLivePalletPicks(_currentOrder))
                {
                    // Nothing for a CASE picker to take (the loose remainder has no stock), but Reach Trucks still owe whole pallets
                    // for this order. Sending it back to Open here would wipe its lane and strand those pallet picks with no
                    // destination, so the selector just finishes short on the loose cases and the order carries on as pallet picks.
                    Debug.LogWarning($"[OrderSelectionTaskDriver] Order {_currentOrder.OrderId} ({_currentOrder.CustomerName}) has no loose cases to pick, " +
                                     $"but pallet picks are still outstanding - leaving the order released and letting the Reach Trucks deliver.");
                    FinishOrder(OrderData.OrderStatus.PartiallyPicked);
                }
                else
                {
                    // Nothing picked at all, so nothing is physically committed anywhere: hand the
                    // order back to the player rather than parking it in a status with no way out.
                    // It returns to Open (unreleased) and RELEASES ITS STAGE, so the door isn't held
                    // hostage by an order that never put a pallet in it. The player then decides —
                    // cancel it, or chase the stock down and release it again.
                    // Only a real return to Open is worth a warning: ReturnOrderToOpen ships an order whose earlier trips already staged
                    // freight, and stands down a helper while others work it (block 1100 logged "returning it to Open" for a 488/504 order).
                    if (WillReallyReturnToOpen())
                        Debug.LogWarning($"[OrderSelectionTaskDriver] Order {_currentOrder.OrderId} ({_currentOrder.CustomerName}) has no reachable pick location for any line item and nothing was picked — returning it to Open and releasing Stage {_currentOrder.AssignedDoorNumber}.");
                    ReturnOrderToOpen();
                }
                return;
            }

            // SeekPosition silently no-ops if a stale seek is already flagged — see the matching fix
            // in ReceivingTaskDriver/ReachTruckOperator/TrailerOffloadController for the same landmine.
            SeekPickSlot(location, lineItem, takeQty, 0);
        }

        private const float OnFootMaxPickReach = 5f;   // never take cases from a slot further than this from the selector

        /// <summary>Walks to the slot and only starts picking once the selector is actually close to it; a seek that
        /// ends short (partial path, grace-timeout) is retried, and after 3 misses the slot is skipped (Tad, 2026-10-21).</summary>
        private void SeekPickSlot(LocationData location, OrderLineItem lineItem, int takeQty, int attempt)
        {
            _nav.CancelSeekPosition();
            // SeekPosition invokes its callback IMMEDIATELY when this agent is inactive (nav off, on a jack, etc.). Every
            // skipped slot then re-entered SeekPickSlot/AdvanceToNextPick inside the previous call and a long pick list
            // blew the stack (2026-10-23). Anything that fires inside the call is deferred one frame.
            bool insideCall = true;
            System.Action handle = () =>
            {
                Vector3 a = transform.position, b = location.WorldPosition;
                a.y = 0f; b.y = 0f;
                if (Vector3.Distance(a, b) <= OnFootMaxPickReach)
                {
                    StartCoroutine(PickRoutine(location, lineItem, takeQty));
                    return;
                }
                if (attempt < 3) { SeekPickSlot(location, lineItem, takeQty, attempt + 1); return; }
                ThrottledLog.Warn("osd-reach-" + name + location.Address, $"[OrderSelectionTaskDriver] '{name}' could not get within {OnFootMaxPickReach:0}m of {location.Address} - skipping that pick.");
                AdvanceToNextPick();
            };
            // Walk to the aisle-facing side of the rack, not to the slot's own origin (inside the rack).
            Vector3 seekTarget = location.WorldPosition;
            if (TryGetPickGeometry(location, out Vector3 pivot, out Vector3 toAisle))
                seekTarget = new Vector3(pivot.x + toAisle.x * PickStandOff(location), location.WorldPosition.y, pivot.z + toAisle.z * PickStandOff(location));
            _nav.SeekPosition(seekTarget, () =>
            {
                if (insideCall) StartCoroutine(RunNextFrame(handle)); else handle();
            });
            insideCall = false;
        }

        private IEnumerator RunNextFrame(System.Action action)
        {
            yield return null;
            if (this != null && _taskInProgress) action();
        }

        /// <summary>Grabs `takeQty` cases one at a time (a short pause per case for pacing), updating
        /// both the pick face's local stock and the master pallet record, then adds each case to the
        /// active outbound pallet. Stops early — mid-line-item if need be — the instant the order
        /// finishes or both pallets cube out, per Tad's "whichever occurs first" spec.</summary>
        // Time study: first pick face reached -> pallet staged, over the cases picked on the trip.
        private float _metTripStart = -1f;
        private int _metTripCases;

        private void RecordCasePickTrip()
        {
            if (_metTripStart >= 0f && _metTripCases > 0)
                OpsMetrics.Record(OpsMetrics.Kind.CasePick, OpsMetrics.Now - _metTripStart, _metTripCases);
            _metTripStart = -1f; _metTripCases = 0;
        }

        private IEnumerator PickRoutine(LocationData location, OrderLineItem lineItem, int takeQty)
        {
            if (_metTripStart < 0f) _metTripStart = OpsMetrics.Now;
            EnsurePallet();

            var sku = _inventoryService.GetSkuData(lineItem.SkuId);
            if (sku == null || sku.Prefab == null)
            {
                Debug.LogWarning($"[OrderSelectionTaskDriver] SKU {lineItem.SkuId} missing SkuData/prefab — skipping this pick at {location.Address}.");
                AdvanceToNextPick();
                yield break;
            }

            Vector3 caseDim = new Vector3(sku.CaseWidth, sku.CaseHeight, sku.CaseLength);
            int ti = Mathf.Max(1, sku.Ti);
            int hi = Mathf.Max(1, sku.Hi);

            for (int i = 0; i < takeQty; i++)
            {
                if (ReturnsRequested) { StartCoroutine(MidPickReturnRoutine()); yield break; }
                yield return new WaitForSeconds(WorkPace.Scale(PickSecondsPerCase, _identity ??= GetComponent<EmployeeIdentity>()));

                if (!string.IsNullOrEmpty(location.PalletId))
                    _inventoryService.PickFromPallet(location.PalletId, 1);
                location.Pick(1);

                lineItem.QuantityPicked++;
                _metTripCases++;
                _orderService.NotePickedCase(_currentTask?.TaskId, lineItem.SkuId);
                var activePallet = ActivePallet();
                activePallet.AddCase(lineItem.SkuId, sku.Prefab, caseDim, ti, hi, location.Address);

                // Order-complete takes priority over the cubing cap if both land on the same case —
                // the order data itself is the source of truth, not which condition we happened to
                // notice first.
                if (_currentOrder.IsFullyPicked)
                {
                    CompleteCurrentOrder();
                    yield break;
                }

                // A planned pallet is finished when its planned cases are on it, not when the visual stack looks full.
                if (PlanTripDone())
                {
                    FinishPlanTrip();
                    yield break;
                }

                if (!(_currentTask != null && _currentTask.HasPlan) && activePallet.IsCubedOut)
                {
                    if (_pallets.Count < MaxPalletsPerOrder)
                    {
                        StartNextPallet();
                    }
                    else
                    {
                        FinishDueToCubingCap();
                        yield break;
                    }
                }
            }

            AdvanceToNextPick();
        }

        /// <summary>Ensures at least one outbound WIP pallet exists for this order (the first one).</summary>
        private void EnsurePallet()
        {
            if (_pallets.Count == 0) AdoptPalletOnJack();
            // No pallet on the forks is being built for THIS task: start one on the next FREE fork position (FRONT first, then the second;
            // a pallet carried over from an earlier task holds its own position, so the new one is never seated inside it).
            if (!ActivePalletUsable()) StartNextPallet();
        }

        /// <summary>The pallet this selector adds cases to: the one tagged for the current task (the last one if several), else the last
        /// pallet on the list (an untagged pallet restored from a save, or the on-foot path).</summary>
        private OutboundPalletBuilder ActivePallet()
        {
            string id = _currentTask != null ? _currentTask.TaskId : null;
            if (!string.IsNullOrEmpty(id))
                for (int i = _pallets.Count - 1; i >= 0; i--)
                    if (_pallets[i] != null && _pallets[i].BuiltForTaskId == id) return _pallets[i];
            for (int i = _pallets.Count - 1; i >= 0; i--)
                if (_pallets[i] != null) return _pallets[i];
            return null;
        }

        /// <summary>True when ActivePallet() is a pallet this task can keep building: tagged for it, or (an untagged pallet from a save) not yet
        /// full and not yet bigger than the task's planned pallet.</summary>
        private bool ActivePalletUsable()
        {
            var p = ActivePallet();
            if (p == null) return false;
            string id = _currentTask != null ? _currentTask.TaskId : null;
            if (!string.IsNullOrEmpty(p.BuiltForTaskId)) return p.BuiltForTaskId == id;   // tagged for another task = finished for that task
            if (p.IsCubedOut) return false;
            if (_currentTask != null && _currentTask.HasPlan)
            {
                int planned = 0;
                foreach (var kv in _currentTask.PlanLines()) planned += kv.Value;
                if (p.TotalCases >= planned) return false;
            }
            return true;
        }

        /// <summary>Index (0 = front, at the fork tips; 1 = second) of the fork position a pallet on the jack sits at.</summary>
        private int ForkIndexOf(OutboundPalletBuilder p)
        {
            if (p == null || _jack == null || p.transform.parent != _jack.transform) return -1;
            float z = p.transform.localPosition.z;
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < ForkPalletZ.Length; i++) { float d = Mathf.Abs(z - ForkPalletZ[i]); if (d < bd) { bd = d; best = i; } }
            return bd < 0.35f ? best : -1;
        }

        /// <summary>First free fork position with no pallet of ours on it; -1 when both are taken. FILL ORDER (Tad, 2026-11-22): the pallet
        /// NEXT TO THE OPERATOR (the highest index, nearest the jack body) is built first, then the one at the fork tips.</summary>
        private int FreeForkIndex()
        {
            for (int i = ForkPalletZ.Length - 1; i >= 0; i--)
            {
                bool taken = false;
                foreach (var p in _pallets) if (p != null && ForkIndexOf(p) == i) { taken = true; break; }
                if (!taken) return i;
            }
            return -1;
        }

        /// <summary>After a reload, the pallet this order was being picked onto can still be riding the jack (save/load puts it back
        /// on the forks). Take it over instead of starting an empty pallet, so the cases already picked are still there.</summary>
        private bool AdoptPalletOnJack()
        {
            if (_jack == null || _currentOrder == null) return false;
            // Every pallet of this order already on the forks goes into the list, next-to-operator position first, so each keeps its own fork position and
            // the next new pallet is seated on a free one (2026-11-19: a new pallet seated at index 0 sat inside the leftover one).
            var onJack = new List<OutboundPalletBuilder>();
            foreach (var p in _jack.GetComponentsInChildren<OutboundPalletBuilder>(true))
                if (p != null && p.OrderId == _currentOrder.OrderId && !_pallets.Contains(p)) onJack.Add(p);
            // Fill order: the pallet next to the operator (higher z) is the first one, the tip pallet the second.
            onJack.Sort((a, b) => b.transform.localPosition.z.CompareTo(a.transform.localPosition.z));
            foreach (var p in onJack)
            {
                _pallets.Add(p);
                p.SetNavObstacleActive(false);
                p.Stage = OutboundPalletBuilder.PalletStage.Staged;
            }
            bool usable = ActivePalletUsable();
            foreach (var p in onJack)
                Debug.Log($"[OrderSelectionTaskDriver] Order {_currentOrder.OrderId}: took over the pallet already on the jack ({p.TotalCases} case(s) picked, fork position {ForkIndexOf(p)}, {(p == ActivePallet() && usable ? "keeps building on it" : "rides along")}).");
            return usable;
        }

        /// <summary>Spawns an additional outbound WIP pallet (up to MaxPalletsPerOrder), riding along
        /// with the selector at a fixed offset. Placeholder until Phase C's jack-carrying replaces
        /// "parented to the selector" with "parented to the jack".</summary>
        private void StartNextPallet()
        {
            var prefab = ResolveChepEmptyPrefab();
            if (prefab == null)
            {
                Debug.LogError("[OrderSelectionTaskDriver] No buildable single-pallet prefab found in the Inventory build menu registry — cannot start an outbound pallet.");
                return;
            }

            int index = _pallets.Count;
            // On a jack the pallet goes on the first FREE fork position (next to the operator first, then the tips), whatever the list order is.
            int seat = index;
            if (OnJack)
            {
                seat = FreeForkIndex();
                if (seat < 0)
                {
                    Debug.LogWarning($"[OrderSelectionTaskDriver] '{name}': both fork positions already carry a pallet - not starting another for order {_currentOrder.OrderId}.");
                    return;
                }
            }
            // The spare empty (it rides the tip position, OrderSelectionTaskDriver.ChepStack.cs) becomes this pallet.
            if (seat == 0) DropSpareChep();
            var go = Instantiate(prefab);
            go.name = $"OutboundPallet_{_currentOrder.OrderId}_{index + 1}";
            go.transform.SetParent(transform, false);
            go.transform.localPosition = PalletOffsets[Mathf.Min(index, PalletOffsets.Length - 1)];
            go.transform.localRotation = Quaternion.identity;
            bool onJack = OnJack;

            // This prefab is a build-menu placeable item (PlacedObject/BuildingData) with its own
            // PalletBuilder — none of that applies to a transient outbound WIP pallet, which must
            // not self-register into the grid at (0,0) and must not have its cases wiped by an
            // unrelated Build() call from elsewhere.
            var existingBuilder = go.GetComponent<PalletBuilder>();
            if (existingBuilder != null) Destroy(existingBuilder);
            var po = go.GetComponent<PlacedObject>();
            if (po != null) { po.enabled = false; Destroy(po); }
            var bd = go.GetComponent<BuildingData>();
            if (bd != null) Destroy(bd);
            var bh = go.GetComponent<BuildingHighlighter>();
            if (bh != null) Destroy(bh);

            var builder = go.AddComponent<OutboundPalletBuilder>();
            builder.OrderId = _currentOrder.OrderId;
            builder.BuiltForTaskId = _currentTask != null ? _currentTask.TaskId : null;
            // Plan this pallet's whole picklist now (what will go on it until it cubes out) so the tooltip can show it
            // from the start. Cases already on this trip's earlier pallets are picked, so they're excluded already.
            string planTaskId = _currentTask != null ? _currentTask.TaskId : null;
            // A PLANNED pallet (every released case-pick order): its list is the task's own plan, in full, in pick order - the pallet is
            // done when exactly those cases are on it, whatever the cube says. PlanPallet cuts its list off at 100% cube, which is why the
            // card read "75 / 75 cases, FULL, all done" while the selector carried on picking the rest of the plan (Tad, 2026-11-19).
            List<KeyValuePair<string, int>> planList = null;
            if (_currentTask != null && _currentTask.HasPlan)
            {
                planList = _currentTask.PlanLines();
                planList.Sort((a, b) => FirstFaceKey(a.Key).CompareTo(FirstFaceKey(b.Key)));
            }
            builder.SetPlannedPicklist(planList != null && planList.Count > 0 ? planList : OrderPickPath.PlanPallet(_currentOrder,
                li => _orderService.SelectableRemaining(_currentOrder, li, planTaskId),
                id => _inventoryService.GetSkuData(id), _pickFloorKey));
            _pallets.Add(builder);
            if (onJack) SeatPalletOnJack(builder, seat);

            if (index > 0)
                Debug.Log($"[OrderSelectionTaskDriver] Order {_currentOrder.OrderId} ({_currentOrder.CustomerName}) pallet #{index + 1} started on fork position {seat} - the pallet before it is done.");
        }

        /// <summary>Where a SKU's first pick face falls in the walking order (aisle, bay, level, position); no face sorts last.</summary>
        private static long FirstFaceKey(string skuId)
        {
            long best = long.MaxValue;
            foreach (var address in SlotAssignmentService.GetSlotsForSku(skuId))
            {
                long k = OrderPickPath.SequenceKey(address);
                if (k < best) best = k;
            }
            return best;
        }

        /// <summary>Unparents every pallet built for the current order (world-position-preserving)
        /// so they're left behind instead of continuing to ride along with the employee.</summary>
        private void UnparentAllPallets()
        {
            foreach (var pallet in _pallets)
            {
                if (pallet == null) continue;
                pallet.transform.SetParent(null, true);
                // These are the pallets dropped wherever the selector happened to be standing when
                // staging was unreachable. They are obstructions in an aisle — they must carve, or
                // every agent walks through the pile.
                pallet.SetNavObstacleActive(true);
            }
        }

        /// <summary>Resolves the single-pallet "ChepEmpty" prefab via the Inventory build menu
        /// registry — same resolution TestPalletSpawner uses. Do NOT Resources.Load a pallet by
        /// name: multiple ambiguous "ChepEmpty" assets live under different Resources/ folders.</summary>
        private static GameObject ResolveChepEmptyPrefab()
        {
            var buildMenu = FindAnyObjectByType<BuildMenuUI>();
            var registry = buildMenu != null ? buildMenu.registry : null;
            if (registry == null)
            {
                var all = Resources.FindObjectsOfTypeAll<ObjDataRegistry>();
                registry = all.Length > 0 ? all[0] : null;
            }
            if (registry == null) return null;

            foreach (var so in registry.buttonSOs)
            {
                if (so == null || so.prefab == null) continue;
                if (so.category != "Inventory") continue;
                if (so.prefab.GetComponent<PalletBuilder>() == null) continue;
                return so.prefab;
            }
            return null;
        }

        private void CompleteCurrentOrder()
        {
            int caseCount = _pallets.Sum(p => p != null ? p.TotalCases : 0);
            Debug.Log($"[OrderSelectionTaskDriver] Order {_currentOrder.OrderId} ({_currentOrder.CustomerName}) fully picked — {caseCount} case(s) across {_pallets.Count} pallet(s). Delivering to staging.");

            _orderService.MarkOrderFulfilled(_currentOrder.OrderId);
            FinishOrder();
        }

        /// <summary>Both pallets (the jack's full physical capacity) are cubed out and the order
        /// still has unpicked units left — per Tad's spec the order is done regardless, "whichever
        /// occurs first". The selector's task is complete; what happens to the unfulfilled remainder
        /// (backorder, partial ship, etc.) is a separate concern for a later milestone — OrderData
        /// already has a PartiallyPicked status and an OnOrderCancelled hook reserved for exactly
        /// this kind of follow-up.</summary>
        private void FinishDueToCubingCap()
        {
            int caseCount = _pallets.Sum(p => p != null ? p.TotalCases : 0);
            Debug.Log($"[OrderSelectionTaskDriver] Order {_currentOrder.OrderId} ({_currentOrder.CustomerName}) stopped at {MaxPalletsPerOrder} cubed-out pallet(s) — {caseCount} case(s), {_currentOrder.TotalUnitsPicked}/{_currentOrder.TotalUnits} units picked. Selector's capacity is full; delivering to staging.");

            MarkPartialUnlessLoading(_currentOrder);
            _cubingCapHit = true;
            FinishOrder();
        }

        /// <summary>Set when this trip stopped because the pallets were full, not because the order was done.</summary>
        private bool _cubingCapHit;

        /// <summary>Shared tail for both a fully-picked order and the cubing-cap cutoff: deliver the
        /// pallet(s) to this order's assigned door's outbound staging lane — walking to the deepest
        /// open slot (the spot a real jack would back all the way into, per Tad's spec), detaching
        /// them there — then complete the WorkTask and resume patrol. Falls back to detaching in
        /// place if no staging slot is available right now (no door was assigned at creation, or
        /// every outbound lane at that door is currently full) rather than getting stuck; Phase D can
        /// revisit orders that landed here once loading exists.</summary>
        private void FinishOrder(OrderData.OrderStatus completionStatus = OrderData.OrderStatus.Staged)
        {
            var task = _currentTask;
            var order = _currentOrder;

            Vector3? stagingPos = null;
            Vector3 depthAxis = Vector3.forward;
            string failReason = null;
            int tripDoor = 0;
            string tripLane = null;

            if (order.EffectiveStagingDoor <= 0 || string.IsNullOrEmpty(order.AssignedLane))
            {
                failReason = "order was never released to a staging lane (AssignedDoorNumber/AssignedLane unset — check the Work Queue panel release)";
            }
            // Search the whole STAGE, not just the one lane this order was released to: start in its
            // own lane and overflow into the next lane of the same door (A → B → C) as each fills.
            // Before this, a full lane meant the pallets were dropped wherever the selector happened
            // to be standing, which is what littered the aisles.
            //
            // The lane is resolved ONCE here, for the whole order, and every pallet goes in it — the
            // overflow decision must not be made per-pallet. AssignedLane can only name one lane, so a
            // pallet that overflowed into a second lane was invisible to ReleaseOrdersToLoading and
            // TrailerLoadController: it sat in the lane after the truck left, still billed, with no
            // task left to move it (a Shipped order files none). See
            // InventoryService.TryFindStagingLaneForPallets.
            else if (!StagingLaneAssignmentService.TryFindTripLane(_orderService, _inventoryService, order,
                                                                   LivePalletCount(), out tripDoor, out tripLane))
            {
                failReason = $"no lane at Stage {order.EffectiveStagingDoor} or any nearby door has room for {LivePalletCount()} pallet(s) (every lane full, held by another customer, or an inbound trailer is docked)";
            }
            else if (!_inventoryService.TryFindStagingSlotInLane(tripDoor, tripLane, out var slot, order.OrderId))
            {
                failReason = $"lane {tripDoor}{tripLane} reported room for {LivePalletCount()} pallet(s) but then handed back no slot";
            }
            else if (!LaneNamingService.TryGetSlotWorldPos(slot.Cell, out var pos))
            {
                failReason = $"slot {tripDoor}{tripLane}-{slot.Slot} resolved but has no computed world position yet (lane geometry not baked?)";
            }
            else
            {
                stagingPos = pos;
                if (LaneNamingService.TryGetLaneGeometry(slot.DoorNumber, slot.Lane, out var geo))
                    depthAxis = geo.DepthAxis;

                // Record where the pallets ACTUALLY land (possibly another lane or another door): loading
                // scans every lane in AllStagingLanes, so an unrecorded lane would strand them.
                if (!(tripDoor == order.EffectiveStagingDoor && tripLane == order.AssignedLane))
                {
                    Debug.Log($"[OrderSelectionTaskDriver] Order {order.OrderId} ({order.CustomerName}) overflowed " +
                              $"from {order.EffectiveStagingDoor}{order.AssignedLane} into {tripDoor}{tripLane}.");
                    order.AddOverflowLane(tripDoor, tripLane);
                }
            }

            if (stagingPos.HasValue)
            {
                Vector3 targetPos = stagingPos.Value;
                Vector3 axis = depthAxis;
                int stageDoor = tripDoor;
                string stageLane = tripLane;
                // Same silent-no-op guard as the pick-location seek above.
                _nav.CancelSeekPosition();
                _nav.SeekPosition(targetPos, () =>
                {
                    PlacePalletsAtStagingSlot(order, stageDoor, stageLane, targetPos, axis);
                    // Pallets are now physically sitting in a real staging lane slot — distinct
                    // from FullyPicked/PartiallyPicked, which only describe picking progress, not
                    // where the goods physically are. TrailerLoadController (D1) finds pallets to
                    // load by scanning position, not by this status, but it's the signal a later
                    // pass (billing, UI) can use to know an order is truck-ready.
                    order.Status = TripEndStatus(order, completionStatus, task);
                    FinishOrderCleanup(task);
                });
            }
            else
            {
                // Do NOT mark the order Staged/complete and do NOT drop the pallets — that used to
                // lie about the order's status and litter the aisles with untracked freight (see
                // TrailerLoadController's own scan, which never finds a dropped-in-place pallet).
                // The selector keeps carrying its pallet(s) and retries on a backoff, same honesty
                // as ReachTruckOperator.DeliverPalletToStagingLane's "no free lane" path — the player
                // can watch it patrol/wait and reassign the order to a different lane from the Work
                // Queue (or wait for the lane to clear) rather than being told it already shipped.
                Debug.LogWarning($"[OrderSelectionTaskDriver] Order {order.OrderId} ({order.CustomerName}) can't reach staging — {failReason}. Waiting with the pallet(s), retrying in {StagingRetryInterval:F0}s.");
                UIToast.Show($"Order Selector can't stage order for {order.CustomerName} — no free staging lane. Waiting to retry.");

                _pendingCompletionStatus = completionStatus;
                _waitingForStagingSpace = true;
                _stagingRetryTimer = StagingRetryInterval;
                _nav.SetTaskBusy(false);
                _nav.Patrol();
            }
        }

        /// <summary>How many pallets this order actually still has to put down. Drives the "does this
        /// lane have room for the whole order" check — a destroyed/null entry must not reserve a slot.</summary>
        private int LivePalletCount()
        {
            int n = 0;
            for (int i = 0; i < _pallets.Count; i++)
                if (_pallets[i] != null) n++;
            return n;
        }

        /// <summary>
        /// Detaches every pallet built for this order into its OWN staging slot.
        ///
        /// This used to drop them all relative to one resolved slot, offset 1.2m apart along the lane
        /// axis. A cell is 1.33m, so the sibling landed INSIDE the same cell's claim radius: both
        /// pallets mapped to one nearest-slot in InventoryService.OutboundOccupiedCells, only that one
        /// cell ever read as occupied, and the next order staged into this lane was handed a slot that
        /// already had a pallet sitting across it — pallets staged inside each other.
        ///
        /// Each pallet now resolves its own free slot, and does so AFTER the previous one has been
        /// unparented, so the occupancy scan (which ignores pallets still riding a selector) can see
        /// it and hand back the next slot along.
        ///
        /// Those per-pallet lookups are confined to order.AssignedLane, which FinishOrder has already
        /// chosen with room for the whole order. They must never overflow into another lane: the order
        /// records one lane, and a pallet outside it never gets loaded or cleared.
        /// </summary>
        private void PlacePalletsAtStagingSlot(OrderData order, int door, string lane, Vector3 fallbackBasePos, Vector3 depthAxis)
        {
            Vector3 axis = depthAxis.sqrMagnitude > 0.0001f ? depthAxis.normalized : Vector3.forward;
            // The lane this trip resolved (TryFindTripLane) - possibly an overflow lane at another door. It used to
            // be order.AssignedLane unconditionally, so an overflowed trip was dropped back into the full primary lane.
            if (door <= 0 || string.IsNullOrEmpty(lane)) { door = order != null ? order.EffectiveStagingDoor : 0; lane = order?.AssignedLane; }

            // The pallet at the fork TIPS goes into the lane first (deepest slot), the one next to the operator after it: the jack reverses
            // in tip-first. The fill order is the other way round, so sort by fork position here (before anything is unparented).
            // Stable: pallets without a fork position (on-foot path) keep their list order.
            var keyed = new List<KeyValuePair<int, OutboundPalletBuilder>>();
            for (int k = 0; k < _pallets.Count; k++)
            {
                int fi = _pallets[k] != null ? ForkIndexOf(_pallets[k]) : -1;
                keyed.Add(new KeyValuePair<int, OutboundPalletBuilder>((fi < 0 ? 1000 : fi * 100) + k, _pallets[k]));
            }
            keyed.Sort((a, b) => a.Key.CompareTo(b.Key));
            var placeOrder = new List<OutboundPalletBuilder>();
            foreach (var kv in keyed) placeOrder.Add(kv.Value);

            for (int i = 0; i < placeOrder.Count; i++)
            {
                var pallet = placeOrder[i];
                if (pallet == null) continue;

                Vector3 pos = fallbackBasePos + axis * (i * 1.4f);
                // Locked to order.AssignedLane — NOT TryFindStagingSlotAtDoor, which would overflow
                // this pallet into a neighbouring lane that the order has no way to record. FinishOrder
                // already picked a lane with room for every pallet, so this lookup is expected to
                // succeed for all of them.
                LaneNamingService.LaneSlot slot = default;
                Vector3 slotPos = default;
                bool found = order != null && _inventoryService != null &&
                             _inventoryService.TryFindStagingSlotInLane(door, lane, out slot, order.OrderId) &&
                             LaneNamingService.TryGetSlotWorldPos(slot.Cell, out slotPos);
                // The lane filled mid-drop (another vehicle claimed a tier): move on to any lane with room
                // instead of leaving the pallet where the loader will not look.
                if (!found && order != null && _inventoryService != null && _orderService != null &&
                    StagingLaneAssignmentService.TryFindTripLane(_orderService, _inventoryService, order, Mathf.Max(1, _pallets.Count - i), out int altDoor, out string altLane) &&
                    _inventoryService.TryFindStagingSlotInLane(altDoor, altLane, out slot, order.OrderId) &&
                    LaneNamingService.TryGetSlotWorldPos(slot.Cell, out slotPos))
                {
                    door = altDoor; lane = altLane; found = true;
                }
                if (found)
                {
                    // Same stacking rule the reach trucks and the inbound offload use: XZ from the
                    // slot, Y from the measured top of whatever is already in that cell. The previous
                    // pallet of this order has already been unparented by the time we get here, so it
                    // is counted and this one lands on top of it rather than through it.
                    float baseY = TrailerOffloadController.StagingDropBaseY(
                        door, lane, slot.Cell, pallet.gameObject);
                    pos = new Vector3(slotPos.x, baseY, slotPos.z);
                }
                else if (order != null)
                {
                    // Not cosmetic: this pallet is about to be left somewhere the loader does not scan,
                    // so it will not ship with the order. Loud on purpose.
                    Debug.LogError($"[OrderSelectionTaskDriver] No free slot in lane {door}" +
                                   $"{lane} for pallet {i + 1}/{_pallets.Count} of order {order.OrderId} " +
                                   $"({order.CustomerName}) — dropping it beside the last one, where the loader will " +
                                   $"NOT find it. The lane was verified to have room before placement began, so " +
                                   $"something claimed a slot mid-drop.");
                }

                pallet.transform.SetParent(null, true);
                pallet.transform.position = pos;
                pallet.transform.rotation = Quaternion.LookRotation(axis, Vector3.up);
                // On the ground now — start carving so MHE and humanoids path around it instead of
                // straight through it. Also what makes the NEXT iteration's slot lookup see this cell
                // as taken, so siblings can't be handed the same slot.
                pallet.SetNavObstacleActive(true);
            }
        }

        /// <summary>Un-releases an order the selector couldn't pick a single case for: its OrderSelect
        /// task goes back to Open (as if never released) and its door/lane stamp is cleared so the
        /// stage it was holding frees up immediately. Deliberately NOT CompleteTask — the work still
        /// needs doing once the stock exists; the player re-releases it from the Work Queue, or
        /// cancels it. This is the replacement for the old Backorder dead end, which left the order
        /// invisible in the panel while it silently owned a whole door.</summary>
        private float _planRetryAfter;
        private const float PlanRetryDelay = 45f;

        /// <summary>Gives a planned pallet whose pick faces are all empty back to the queue (Available, unassigned) and stands the
        /// selector down for a while, so it does not bounce the same task every poll.</summary>
        private void HandPlanTaskBack()
        {
            var task = _currentTask;
            // Ask for a HOT refill (priority 900) of every SKU on this order that has cases to pick and no stocked pick face. Only the order
            // service did that, once, at release: a face that emptied afterwards waited at the normal 200 behind every pallet pick, and OG2892's
            // selectors handed the task back for 2.5 hours while the reach trucks (20 jobs queued) worked through pallet picks (2026-11-07).
            // Safe to repeat: it files nothing new when a refill already exists, it just raises that one.
            if (_currentOrder != null && _orderService != null)
            {
                foreach (var li in _currentOrder.LineItems)
                {
                    int want = _orderService.SelectableRemaining(_currentOrder, li, task != null ? task.TaskId : null);
                    if (want <= 0) continue;
                    if (OrderPickPath.ChooseSlot(li.SkuId, want, out _) != null) continue;   // this one has a stocked face
                    GameCore.Labor.ReplenishmentService.RequestHot(li.SkuId);
                }
            }
            // Said once per order every 10 minutes, not on every bounce: it repeated 25+ times on OG1522 (player block 1090,
            // 2026-11-08) and the playtest bot scored it as a REPEATING bug.
            ThrottledLog.Warn("plan-handback-" + _currentOrder.OrderId,
                $"[OrderSelectionTaskDriver] Order {_currentOrder.OrderNumber} pallet {task.PlanNumber} of {task.PlanTotal}: every pick face is empty - " +
                "handing the task back until replenishment stocks them.", 600f);
            // Nobody claims it again until one of its pick faces has stock (see WaitingForStock). Before this, every free
            // selector claimed it, walked to the empty faces and handed it back, round and round, for as long as the SKUs were
            // out of stock - which, with nothing in reserve to refill from, is until the player buys more.
            // Stocked cases on NO live planned pallet (their pallet's task already ended short): this pallet takes them instead. It drops
            // its plan and becomes an ordinary trip for whatever the order still owes, so the next selector picks the stocked cases
            // straight away (block 1001 OG2044: 113489 x40 sat on a stocked face while the trailer waited loaded for 13 hours).
            string orphans = task != null && _currentOrder != null ? _orderService.StockedCasesOutsideLivePlans(_currentOrder) : "";
            if (!string.IsNullOrEmpty(orphans))
            {
                task.PlanText = null;
                Debug.LogWarning($"[OrderSelectionTaskDriver] Order {_currentOrder.OrderNumber} pallet {task.PlanNumber} of {task.PlanTotal}: its planned faces are empty " +
                                 $"but {orphans} sit on stocked pick faces and are on no live pallet's list - this pallet takes them instead (plan dropped).");
            }
            else if (task != null) s_waitingForStock.Add(task.TaskId);
            _orderService.ReleasePick(task.TaskId);
            task.Status = WorkTaskStatus.Available;
            task.AssignedToEmployeeGuid = null;

            foreach (var p in _pallets) if (p != null) Destroy(p.gameObject);
            _pallets.Clear();
            ClearJoinState();
            _cubingCapHit = false;
            _currentTask = null;
            _currentOrder = null;
            _planRetryAfter = Time.time + PlanRetryDelay;
            _taskInProgress = false;
            _nav.SetTaskBusy(false);
            _nav.Patrol();
        }

        /// <summary>Planned pallets handed back because every pick face was empty (TaskIds). Static: shared by every selector.</summary>
        private static readonly HashSet<string> s_waitingForStock = new HashSet<string>();

        /// <summary>Claim filter: true (skip it) for a handed-back planned pallet while none of its order's still-needed SKUs
        /// has a stocked pick face. The moment one does, the task leaves the set and is claimable as normal.</summary>
        private bool WaitingForStock(WorkTask t)
        {
            if (t == null || s_waitingForStock.Count == 0 || !s_waitingForStock.Contains(t.TaskId)) return false;
            var order = _orderService != null ? _orderService.ActiveOrders.FirstOrDefault(o => o.OrderId == t.OrderId) : null;
            if (order == null) { s_waitingForStock.Remove(t.TaskId); return false; }
            foreach (var li in order.LineItems)
            {
                int want = _orderService.SelectableRemaining(order, li, t.TaskId);
                if (want <= 0) continue;
                if (OrderPickPath.ChooseSlot(li.SkuId, want, out _) != null) { s_waitingForStock.Remove(t.TaskId); return false; }
            }
            return true;
        }

        /// <summary>True when <see cref="ReturnOrderToOpen"/> will actually un-release the order (not stand down a helper or ship staged freight).</summary>
        private bool WillReallyReturnToOpen()
            => _currentOrder != null && _currentOrder.TotalUnitsPicked <= 0
               && !(_orderService.OtherSelectorsOnOrder(_currentOrder, _currentTask) > 0 && _pallets.Sum(p => p != null ? p.TotalCases : 0) == 0);

        private void ReturnOrderToOpen()
        {
            var task = _currentTask;
            var order = _currentOrder;

            // Another selector is still working this order: un-releasing it would pull the lane out from under them.
            if (_orderService.OtherSelectorsOnOrder(order, task) > 0 && _pallets.Sum(p => p != null ? p.TotalCases : 0) == 0)
            {
                EndUnneededHelperTrip();
                return;
            }

            // A continuation trip (see FinishOrderCleanup) on an order whose earlier trips already staged
            // freight: un-releasing it would wipe the lane those pallets sit in. Ship what's there instead.
            if (order.TotalUnitsPicked > 0)
            {
                foreach (var p in _pallets) if (p != null) Destroy(p.gameObject);
                _pallets.Clear();
                // A plain log: FinishOrderCleanup below files a follow-up trip for any owed cases that still have stock.
                Debug.Log($"[OrderSelectionTaskDriver] Order {order.OrderNumber} ({order.CustomerName}) has nothing left to pick " +
                          $"on this trip; earlier trips staged {order.TotalUnitsPicked}/{order.TotalUnits}.");
                order.Status = TripEndStatus(order, OrderData.OrderStatus.Staged, task);
                FinishOrderCleanup(task);
                return;
            }

            // Tell the player WHY it came back (the Debug warning is muted in a build, and a silent bounce looks like a bug).
            SystemsLogWindow.LogWarning($"Order {order.OrderNumber} ({order.CustomerName}) was sent back to Open: nothing on it could be picked - " +
                                        "no stock on hand, or the stock is not reachable. Buy or receive the items, then release it again.");

            order.Status = OrderData.OrderStatus.Pending;
            order.AssignedDoorNumber = 0;
            order.StagingDoorNumber = 0;
            order.ReleasedToFloor = false;
            order.PlannedPallets = 0;   // no longer released: the count goes back to the preview
            order.AssignedLane = null;
            order.OverflowLanes.Clear();

            if (task != null)
            {
                task.Status = WorkTaskStatus.Open;
                task.AssignedToEmployeeGuid = null;
            }

            UnparentAllPallets();

            _currentTask = null;
            _currentOrder = null;
            _pallets.Clear();

            _taskInProgress = false;
            _nav.SetTaskBusy(false);
            _nav.Patrol();
        }

        private const bool JoinSameCustomerPlans = false;

        /// <summary>SAME-CUSTOMER JOIN: called once the jack's current planned pallet is built. If the jack has room, claims
        /// the next Available planned OrderSelect task for the same customer (queue priority order) and starts another
        /// pallet for it on this jack. Returns false when the jack is full, nothing is waiting, or no claim succeeds.</summary>
        private bool TryJoinSameCustomerPlan()
        {
            // ONE GroSel TASK AT A TIME (Tad, 2026-11-03): a selector finishes and stages its task before claiming another.
            if (!JoinSameCustomerPlans) return false;
            if (_pallets.Count >= MaxPalletsPerOrder || _currentOrder == null || _currentTask == null) return false;
            if (!_currentTask.HasPlan || _currentOrder.ReturnsMode) return false;
            if (ResolveChepEmptyPrefab() == null) return false;

            string guid = GetComponent<EmployeeIdentity>()?.Record?.employeeGuid;
            if (string.IsNullOrEmpty(guid)) return false;

            string customer = (_anchorOrder ?? _currentOrder).CustomerName;
            var candidates = _workQueue.Tasks
                .Where(t => t.Type == WorkTaskType.OrderSelect && t.HasPlan && t.Status == WorkTaskStatus.Available
                            && t.RequiredRole == EmployeeRole.OrderSelector)
                .OrderByDescending(t => t.Priority)
                .ToList();

            foreach (var t in candidates)
            {
                if (t == _currentTask || t == _anchorTask || _joinedTrips.Any(j => j.task == t)) continue;
                var o = _orderService.ActiveOrders.FirstOrDefault(x => x.OrderId == t.OrderId);
                if (o == null || o.ReturnsMode || o.IsFullyPicked || o.CustomerName != customer) continue;
                // ONE WAY (Tad, 2026-11-08): the jack never goes back up the aisle for a joined order. Join only if it has a pick
                // still AHEAD of where this trip is; what lies behind is left for a trip that starts at 01-01.
                var oo = o; var tt = t;
                if (!OrderPickPath.ChooseNext(oo, li => _orderService.SelectableRemaining(oo, li, tt.TaskId), out _, out _, out _, _pickFloorKey)) continue;
                if (!_workQueue.TryClaimSpecificTask(t, guid)) continue;

                if (_anchorOrder == null) { _anchorOrder = _currentOrder; _anchorTask = _currentTask; }
                _joinedTrips.Add((o, t));
                _currentOrder = o;
                _currentTask = t;
                // _pickFloorKey is KEPT: resetting it here sent a jack at 01-08 back to 01-02 (block 1090 "aisle entry" stalls).
                StartNextPallet();
                Debug.Log($"[OrderSelectionTaskDriver] '{name}': same-customer continuation - joined order {o.OrderNumber} pallet {t.PlanNumber} of {t.PlanTotal} for {customer} ({_pallets.Count} pallet(s) on the jack, staging with {_anchorOrder.OrderNumber}).");
                return true;
            }
            return false;
        }

        /// <summary>Settles the joined orders picked on this jack. Their pallets stage in the anchor's lane, so that lane is
        /// recorded on each joined order, and each joined order's status and work-queue task finish as the anchor's do.</summary>
        private void FinishJoinedTrips(int door, string lane, OrderData.OrderStatus completion)
        {
            foreach (var (o, t) in _joinedTrips)
            {
                if (door > 0 && !string.IsNullOrEmpty(lane) && !(door == o.EffectiveStagingDoor && lane == o.AssignedLane))
                    o.AddOverflowLane(door, lane);
                o.Status = TripEndStatus(o, completion, t);
                _orderService.ReleasePick(t?.TaskId);
                if (t != null) _workQueue.CompleteTask(t.TaskId);
            }
        }

        /// <summary>Forgets the joined state once the trip has staged and finished.</summary>
        private void ClearJoinState()
        {
            _anchorOrder = null;
            _anchorTask = null;
            _joinedTrips.Clear();
        }

        private void FinishOrderCleanup(WorkTask task)
        {
            ClearJoinState();
            RecordCasePickTrip();
            _orderService.ReleasePick(task?.TaskId);
            _workQueue.CompleteTask(task.TaskId);

            // MULTI-TRIP PICKING (2026-10-17 playtest): a selector carries at most MaxPalletsPerOrder pallets.
            // An order bigger than that used to ship short every time (a 439-case daily order shipped ~20%
            // and cost reputation each day). Now the rest goes back on the queue as another OrderSelect trip;
            // the order stays PartiallyPicked until the last trip stages, and AutoCloseLoadedOrders waits
            // while any OrderSelect task for it is live.
            //
            // SHORT (Tad, 2026-10-30): a trip that ended with loose cases still owed because no pick face had any left stages
            // what it picked as usual; the deficit is cut from the order (not billed). No SCRATCHES status any more.
            // The route was closed while this trip was already heading for the lane: the pallets it just staged are
            // returned to their pick slots by RETURNS tasks (OrderService.CompleteReturnedOrder -> ReclaimOrphanedFreight).
            if (_currentOrder != null && _currentOrder.ReturnsMode)
            {
                _orderService.CompleteReturnedOrder(_currentOrder, task);
                _cubingCapHit = false;
                _currentTask = null;
                _currentOrder = null;
                _pallets.Clear();
                _taskInProgress = false;
                _nav.SetTaskBusy(false);
                _nav.Patrol();
                return;
            }

            // Any loose cases still owed with stock on hand get another trip, not only when this selector's pallets were full.
            // FileContinuationSelect checks for remaining cases and stock itself, so it is safe to call after every trip.
            bool moreToPick = _currentOrder != null &&
                              (_orderService.FileContinuationSelect(_currentOrder) ||
                               _orderService.FileScratchSelect(_currentOrder));
            if (moreToPick)
            {
                // Freight already in the trailer: the order is LOADING, not back to picking. Dropping it to PartiallyPicked
                // made the dock schedule decide "nothing loaded" and close the appointment under a half-loaded trailer.
                string id = _currentOrder.OrderId;
                bool onTrailer = SceneRegistry<OutboundPalletBuilder>.Active().Any(p => p != null && p.OrderId == id && p.Lifecycle == PalletLifecycle.Shipped);
                _currentOrder.Status = onTrailer ? OrderData.OrderStatus.Loading : OrderData.OrderStatus.PartiallyPicked;
            }
            _cubingCapHit = false;

            _currentTask = null;
            _currentOrder = null;
            _pallets.Clear();

            _taskInProgress = false;
            _nav.SetTaskBusy(false);
            _nav.Patrol();
        }

        /// <summary>Claims the oldest pending OrderSelect task (simple FIFO — unlike Receiving's
        /// exit-first lane ordering, there's no equivalent physical constraint here) and resolves it
        /// to the real OrderData via WorkTask.OrderId.</summary>
        private bool TryClaimNextOrderTask(out WorkTask task, out OrderData order)
        {
            task = null;
            order = null;

            var identity = GetComponent<EmployeeIdentity>();
            string guid = identity?.Record?.employeeGuid;
            if (string.IsNullOrEmpty(guid)) return false;

            if (!_workQueue.TryClaimNextTask(EmployeeRole.OrderSelector, guid, out task, WaitingForStock))
                return false;

            // Lambdas can't close over an out/ref parameter of the enclosing method — copy to a
            // local first (task itself is unaffected, still the same claimed WorkTask).
            if (task.Type == WorkTaskType.Return) return true;   // no order: see StartReturnRun

            string claimedOrderId = task.OrderId;
            order = _orderService.ActiveOrders.FirstOrDefault(o => o.OrderId == claimedOrderId);
            if (order == null)
            {
                Debug.LogWarning($"[OrderSelectionTaskDriver] Claimed task {task.TaskId} but no matching OrderData for OrderId {task.OrderId} — completing without selecting.");
                _workQueue.CompleteTask(task.TaskId);
                task = null;
                return false;
            }
            // Big order: offer another trip so an idle selector can join (OrderService.FileHelperSelectIfWorthwhile).
            _orderService.FileHelperSelectIfWorthwhile(order);
            return true;
        }

        /// <summary>Finds the next not-yet-picked line item that has a reachable pick location, and
        /// how many cases to take from it. Prefers the first assigned slot with enough quantity to
        /// fully satisfy the line item ("first available location with sufficient qty" per Tad's
        /// spec); if none has enough alone, falls back to the slot with the most stock so the order
        /// can still make progress — AdvanceToNextPick naturally revisits the remainder afterward,
        /// pulling from a second location if needed.</summary>
        /// <summary>The furthest point of the serpentine sequence this trip has reached; picks only go forward from here.</summary>
        private long _pickFloorKey = long.MinValue;

        private bool TryFindBestPickLocation(OrderData order, out LocationData location, out OrderLineItem lineItem, out int takeQty)
        {
            // Next pick = the earliest remaining slot in the serpentine sequence (aisle 1 bays up, aisle 2 down, ...),
            // across ALL line items - not line-item order, which zigzagged up and down the aisles (Tad, 2026-10-17).
            // On a BULK order most of a line is owed by PalletPick tasks; SelectableRemaining is what's genuinely left
            // for a case picker (for every other order it's just QuantityRemaining).
            // Cases other selectors on this order are already walking to are left out, and this selector reserves
            // its own target so they leave it alone (several selectors per order, 2026-10-17).
            string taskId = _currentTask != null ? _currentTask.TaskId : null;
            bool found = OrderPickPath.ChooseNext(order, li => _orderService.SelectableRemaining(order, li, taskId),
                                                  out location, out lineItem, out takeQty, _pickFloorKey);

            // SPREAD THE START (Tad, 2026-11-10, fix A of JackTraffic_2026-11-10.md): a trip's FIRST stop never lands right on top of
            // another jack working the same aisle - that made a convoy at the aisle door (three selectors on one order, two of them
            // held behind the third for up to half the morning). Start past it instead; whatever is skipped is behind this trip and is
            // left for the next one. Planned pallets are spread when they are dealt out (WorkQueueSystem.TryClaimNextTask), and
            // skipping would strand a plan's own lines, so this is for unplanned trips only. Nothing beyond = keep the original stop.
            // "Start" = nothing on this trip's pallets yet (not _pickFloorKey == MinValue: a trip resumed from a save already has a floor,
            // and those were exactly the selectors that piled into bay 01-01 together).
            if (SpreadTripStarts && found && _pallets.Sum(p => p != null ? p.TotalCases : 0) == 0 && !(_currentTask != null && _currentTask.HasPlan))
            {
                string firstAddress = location.Address;
                for (int i = 0; i < 4; i++)
                {
                    if (!StartTooCloseToOtherJack(OrderPickPath.SequenceKey(location.Address), out long beyond, out string who)) break;
                    if (!OrderPickPath.ChooseNext(order, li => _orderService.SelectableRemaining(order, li, taskId),
                                                  out var l2, out var li2, out int q2, beyond))
                        break;
                    location = l2; lineItem = li2; takeQty = q2;
                    if (i == 0 && _pickFloorKey < beyond) Debug.Log($"[OrderSelectionTaskDriver] '{name}': {who} is working near {firstAddress} - starting this trip further on instead.");
                }
            }
            // ASCENDING ONLY (Tad, 2026-10-18): this trip never goes back up the sequence. Anything behind is left for the
            // next trip (a SCRATCHES list if nothing else picks it).
            if (found) _pickFloorKey = OrderPickPath.SequenceKey(location.Address);
            _orderService.ReservePick(taskId, order != null ? order.OrderId : null,
                                      found ? lineItem.SkuId : null, found ? takeQty : 0);
            return found;
        }

        /// <summary>What is still owed to a case picker on this order and why it cannot be picked: each line's pick faces with their stock and
        /// whether the face is behind this trip (ascending-only). Goes into the "staging short" warning so a short trip explains itself.</summary>
        /// <summary>A trip that ended with cases still owed: logs WHY. Stock in a pick face this trip could not take is a real problem
        /// (warning, the bot counts it); every owed face simply empty is a stock-out the order system already reports and cuts (block 74:
        /// all seven "staging short" sightings were faces at 0, not a navigation or path problem), so that is a plain log line.</summary>
        private void LogShortTrip(OrderData order)
        {
            if (order == null) return;
            string remaining = DescribeRemaining(order);
            if (OwedFaceHasStock(order, out bool aheadOfTrip) && !aheadOfTrip)
                // Every stocked face still owed is BEHIND this trip (trips only go forward, Tad 2026-10-18) or its cases belong to another selector:
                // that is the one-way rule working, not a fault. The follow-up trip (FinishOrderCleanup -> FileContinuationSelect) picks them.
                Debug.Log($"[OrderSelectionTaskDriver] Order {order.OrderNumber} ({order.CustomerName}): the rest of the order is behind this trip or held by other selectors - staging what is aboard at {order.TotalUnitsPicked}/{order.TotalUnits}; a follow-up trip picks the rest. Owed: {remaining}");
            else if (OwedFaceHasStock(order, out _))
                Debug.LogWarning($"[OrderSelectionTaskDriver] Order {order.OrderId} ({order.CustomerName}) has no reachable pick location for its remaining line item(s) — staging short at {order.TotalUnitsPicked}/{order.TotalUnits}. Still owed (pick faces with stock): {remaining}");
            else
                Debug.Log($"[OrderSelectionTaskDriver] Order {order.OrderNumber} ({order.CustomerName}): the pick faces for the rest of the order are empty (stock-out) - staging what is aboard at {order.TotalUnitsPicked}/{order.TotalUnits}. Owed: {remaining}");
        }

        /// <summary>True when some line still owed to a case picker has a pick face holding stock right now.</summary>
        private bool OwedFaceHasStock(OrderData order) => OwedFaceHasStock(order, out _);

        /// <summary><paramref name="aheadOfTrip"/>: at least one of those stocked faces is still AHEAD of this trip (not behind its
        /// furthest stop), so the trip could have reached it - a real fault rather than the one-way rule.</summary>
        private bool OwedFaceHasStock(OrderData order, out bool aheadOfTrip)
        {
            aheadOfTrip = false;
            bool any = false;
            string taskId = _currentTask != null ? _currentTask.TaskId : null;
            foreach (var li in order.LineItems)
            {
                if (li == null || li.IsFullyPicked) continue;
                if (_orderService.SelectableRemaining(order, li, taskId) <= 0) continue;
                foreach (var addr in SlotAssignmentService.GetSlotsForSku(li.SkuId))
                {
                    if (!LocationRegistry.TryGet(addr, out var loc) || loc == null || loc.Quantity <= 0) continue;
                    any = true;
                    if (OrderPickPath.SequenceKey(addr) >= _pickFloorKey) { aheadOfTrip = true; return true; }
                }
            }
            return any;
        }

        private string DescribeRemaining(OrderData order)
        {
            if (order == null) return "";
            var sb = new System.Text.StringBuilder();
            string taskId = _currentTask != null ? _currentTask.TaskId : null;
            foreach (var li in order.LineItems)
            {
                if (li == null || li.IsFullyPicked) continue;
                // The WHOLE order's remainder, not this task's share: the share leaves out cases other selectors are walking to and the
                // part of the line this pallet is not planned to carry, so OG2035's stock-out line said "2 SKUs, 9 cs" while 37 cs over
                // 5 SKUs were cut. Lines held elsewhere are tagged.
                int want = _orderService.SelectableRemaining(order, li);
                if (want <= 0) continue;
                int mine = _orderService.SelectableRemaining(order, li, taskId);
                sb.Append(li.SkuId).Append(" x").Append(want);
                if (mine < want) sb.Append(mine <= 0 ? " (all held by other selectors / planned elsewhere)" : $" ({want - mine} held by other selectors / planned elsewhere)");
                sb.Append(" [");
                bool any = false;
                foreach (var addr in SlotAssignmentService.GetSlotsForSku(li.SkuId))
                {
                    any = true;
                    if (!LocationRegistry.TryGet(addr, out var loc) || loc == null) { sb.Append(addr).Append(":missing "); continue; }
                    sb.Append(addr).Append(':').Append(loc.Quantity);
                    if (OrderPickPath.SequenceKey(addr) < _pickFloorKey) sb.Append("(behind)");
                    sb.Append(' ');
                }
                if (!any) sb.Append("no pick face assigned");
                sb.Append("] ");
                if (sb.Length > 700) { sb.Append("..."); break; }
            }
            return sb.ToString();
        }

        /// <summary>Fix A switch (dev / A-B testing with JackTrafficRecorder). OFF since 2026-11-18: Tad's rule is that a trip ALWAYS starts at
        /// the lowest aisle (and bay) on its pick list and follows the chevrons from there; a jack behind a slow one now drives round it
        /// (MhePlanner passing) instead of the trip starting further up the aisle.</summary>
        public static bool SpreadTripStarts = false;
        private const int SpreadBehindBays = 2;   // a first stop this many bays behind another jack's stop...
        private const int SpreadAheadBays = 3;    // ...up to this many ahead of it (same aisle) is too close: start past it

        /// <summary>Another selector's jack is working the same aisle within SpreadBehindBays..SpreadAheadBays of this sequence key.
        /// <paramref name="beyond"/> = the first key past that zone.</summary>
        private bool StartTooCloseToOtherJack(long key, out long beyond, out string who)
        {
            beyond = key; who = null;
            long aisle = key / 1_000_000, bay = (key / 1000) % 1000;
            s_allDrivers.RemoveWhere(x => x == null);
            foreach (var d in s_allDrivers)
            {
                if (d == this || !d.isActiveAndEnabled || d._currentTask == null || d._pickFloorKey == long.MinValue) continue;
                long k = d._pickFloorKey;
                if (k / 1_000_000 != aisle) continue;
                long kb = (k / 1000) % 1000;
                if (bay < kb - SpreadBehindBays || bay > kb + SpreadAheadBays) continue;
                beyond = (aisle * 1000 + kb + SpreadAheadBays + 1) * 1000;
                who = d.name.Replace("Employee_", "");
                return true;
            }
            return false;
        }

        /// <summary>This trip has nothing on its pallets and another selector is still working the order: it
        /// was a helper with nothing left to help with.</summary>
        private bool HelperNotNeeded()
            => _pallets.Sum(p => p != null ? p.TotalCases : 0) == 0 &&
               _orderService.OtherSelectorsOnOrder(_currentOrder, _currentTask) > 0;

        /// <summary>Ends a helper trip that found nothing to pick: no status change, no continuation.</summary>
        private void EndUnneededHelperTrip()
        {
            Debug.Log($"[OrderSelectionTaskDriver] '{name}': nothing left to help with on order {_currentOrder?.OrderNumber} - other selectors have it.");
            foreach (var p in _pallets) if (p != null) Destroy(p.gameObject);
            _pallets.Clear();
            _cubingCapHit = false;
            FinishOrderCleanup(_currentTask);
        }

        /// <summary>
        /// The order status a finishing trip leaves behind. With several selectors on one order the FIRST to
        /// finish must not call it Staged while others still carry cases, and a trailer that is already loading
        /// stays Loading (more pallets just landed for it). Only the last selector out sets the real result.
        /// </summary>
        private OrderData.OrderStatus TripEndStatus(OrderData order, OrderData.OrderStatus wanted, WorkTask mine)
        {
            if (order == null) return wanted;
            if (order.Status == OrderData.OrderStatus.Loading || order.Status == OrderData.OrderStatus.Loaded)
                return OrderData.OrderStatus.Loading;
            if (_orderService.OtherSelectorsOnOrder(order, mine) > 0) return OrderData.OrderStatus.PartiallyPicked;
            // Planned pallets still waiting for a selector (or full-pallet picks still on the road): the order is not staged yet.
            if (order.UsesPalletPlan && _orderService.OtherLivePlanWork(order, mine)) return OrderData.OrderStatus.PartiallyPicked;
            return wanted;
        }

        /// <summary>True when this trip carries a pallet plan and every planned case is on its pallet.</summary>
        private bool PlanTripDone() => _currentTask != null && _currentTask.HasPlan && _orderService.PlanComplete(_currentTask);   // visual cubing is ignored on purpose: the plan decides

        /// <summary>The planned pallet is finished: deliver it to staging like any other trip. The order only reads Staged
        /// once nothing else (other planned pallets, full-pallet picks) is still owed.</summary>
        private void FinishPlanTrip()
        {
            Debug.Log($"[OrderSelectionTaskDriver] Order {_currentOrder.OrderId} ({_currentOrder.CustomerName}) pallet {_currentTask.PlanNumber} of {_currentTask.PlanTotal} built - {_pallets.Sum(p => p != null ? p.TotalCases : 0)} case(s). Delivering to staging.");
            if (_currentOrder.IsFullyPicked) _orderService.MarkOrderFulfilled(_currentOrder.OrderId);
            FinishOrder();
        }

        /// <summary>Marks picking as partial without knocking a loading order back out of Loading.</summary>
        private static void MarkPartialUnlessLoading(OrderData order)
        {
            if (order == null) return;
            if (order.Status == OrderData.OrderStatus.Loading || order.Status == OrderData.OrderStatus.Loaded) return;
            order.Status = OrderData.OrderStatus.PartiallyPicked;
        }
    }
}
