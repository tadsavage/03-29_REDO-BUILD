using GameCore.Services;
using GameCore.Events;
using GameCore.Economy;
using GameCore.Labor;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameCore.Inventory
{
    /// <summary>
    /// Manages the lifecycle of customer orders: arrival, assignment to employees, and fulfillment.
    /// Works with InventoryService to identify stock locations and allocate units.
    /// </summary>
    public class OrderService : IService
    {
        private readonly List<OrderData> _activeOrders = new();
        private readonly Dictionary<string, List<PickingTask>> _assignedTasks = new();
        
        private InventoryService _inventoryService;
        private SimulationTimeService _timeService;
        private EventManager _eventManager;
        private WorkQueueSystem _workQueue;
        private MoneyService _moneyService;

        // Events
        public static event System.Action<OrderData> OnOrderArrived;
        public static event System.Action<OrderData> OnOrderFulfilled;
        public static event System.Action<OrderData> OnOrderShipped;

        /// <summary>Raised by <see cref="CancelOrders"/> when the player calls an order off.</summary>
        public static event System.Action<OrderData> OnOrderCancelled;

        /// <summary>Raised once per order the day it first goes overdue, with the dollar amount
        /// charged. Exists so the contract that produced the order can count it against that
        /// account's on-time record without OrderService having to know contracts exist.</summary>
        public static event System.Action<OrderData, int> OnOrderFined;

        /// <summary>Orders that still need something from the player or the workforce. A finished
        /// order leaves this list the moment it goes terminal — see Archive.</summary>
        public IReadOnlyList<OrderData> ActiveOrders => _activeOrders;

        /// <summary>Finished orders (Shipped or Cancelled), most recent last. Kept for reporting;
        /// nothing operational should read this.</summary>
        public IReadOnlyList<OrderData> OrderHistory => _orderHistory;

        private readonly List<OrderData> _orderHistory = new();

        /// <summary>
        /// Hard cap on retained finished orders — oldest dropped first once exceeded.
        ///
        /// Bounded by COUNT rather than by age because OrderData records no closed-on day, and adding
        /// one would mean changing OrderSnapshot's schema. Count is the honest thing to bound by here:
        /// the reason this cap exists is save size and scan cost, both of which track the number of
        /// records, not their age.
        /// </summary>
        private const int MaxArchivedOrders = 250;

        /// <summary>Priority a PalletPick task is filed at — well above WorkTask.DefaultPriority (100)
        /// so a Reach Truck Operator clears every outbound pallet pick before touching a Putaway or
        /// Replenish task once the pick is Available. Below ReplenishmentService.ReplenishPriority
        /// (250)? No — deliberately ABOVE it: an empty pick face blocks a customer's trailer, which
        /// outranks keeping a pick face topped up for a picker who isn't there yet.</summary>
        private const int PalletPickPriority = 300;   // 2026-10-20: Putaway 100 / Replenish 200 / PalletPick 300 (player adjusts in the Work Queue)


        public void Initialize()
        {
            _inventoryService = ServiceLocator.Get<InventoryService>();
            _timeService = ServiceLocator.Get<SimulationTimeService>();
            _eventManager = EventManager.Instance;
            _workQueue = ServiceLocator.Get<WorkQueueSystem>();
            if (_workQueue != null) _workQueue.IsOrderOpen = id => _activeOrders.Any(o => o.OrderId == id);
            _moneyService = ServiceLocator.Get<MoneyService>();

            if (_eventManager != null)
            {
                _eventManager.Subscribe<int>(GameEvents.Time.OnDayChanged, OnDayChanged);
                _eventManager.Subscribe<GameCore.Events.Payloads.SimulationTimeData>(GameEvents.Time.OnMinutePassed, OnMinuteForLanes);
            }
        }

        public void Shutdown()
        {
            if (_eventManager != null)
            {
                _eventManager.Unsubscribe<int>(GameEvents.Time.OnDayChanged, OnDayChanged);
                _eventManager.Unsubscribe<GameCore.Events.Payloads.SimulationTimeData>(GameEvents.Time.OnMinutePassed, OnMinuteForLanes);
            }
            _activeOrders.Clear();
            _assignedTasks.Clear();
        }

        /// <summary>Add a new order to the system, mint its player-facing OrderNumber, and file its
        /// single placeholder WorkTask in the Open status. Per Tad: an accepted order gets its number
        /// immediately, not only once the player commits it to a staging lane — nothing broken out or
        /// reserved yet, but the order is "real" with a number of its own the moment it's accepted.
        /// The order sits in the Work Queue as one line (rendered as e.g. "GroSel" by WorkQueuePanel)
        /// until the player actually releases it. See ReleaseOrdersToLane for what happens then.</summary>
        public void ReceiveOrder(OrderData order)
        {
            if (string.IsNullOrEmpty(order.OrderNumber)) order.OrderNumber = GenerateOrderNumber(order);
            _activeOrders.Add(order);
            OnOrderArrived?.Invoke(order);
            Debug.Log($"[OrderService] New order received: {order.OrderNumber} ({order.OrderId}) from {order.CustomerName} ({order.TotalUnits} units) — awaiting release to a staging lane.");
            FilePlaceholderTask(order);
        }

        /// <summary>
        /// Files the single task that represents a just-arrived, not-yet-released order in the Work
        /// Queue. It carries no SKU, no pallet, and reserves nothing — it exists only so the order has
        /// a row and a phase (Open) before the player decides where it's going. ReleaseOrdersToLane
        /// cancels this the moment the order is actually released, replacing it with the real,
        /// individually-trackable tasks (see FileReleasedOrderTasks).
        /// </summary>
        private void FilePlaceholderTask(OrderData order)
        {
            var task = _workQueue?.CreateTask(
                WorkTaskType.OrderSelect,
                EmployeeRole.OrderSelector,
                palletId: null,
                description: $"Awaiting release to a staging lane — {order.CustomerName}",
                area: DominantArea(order),
                orderId: order.OrderId);
            if (task != null) task.Status = WorkTaskStatus.Open;
        }

        /// <summary>Pending, not released, no lane: the order is still "awaiting release". Public so a test can pin the save rule.</summary>
        public static bool NeverReleased(OrderData o)
            => o != null && !o.ReleasedToFloor && o.Status == OrderData.OrderStatus.Pending && string.IsNullOrEmpty(o.AssignedLane);

        /// <summary>A never-released order must have exactly one live task: the Open placeholder <see cref="FilePlaceholderTask"/> files. Without it
        /// <see cref="IsAwaitingRelease"/> is false, so neither HAL nor the Scheduler's RELEASE ORDERS can ever release the order (2026-11-12: slot 8's
        /// 14 orders were un-released by cancelling all their tasks and not one was released in a 3-day block). Anything that puts an order back to
        /// "not released" must call this. Does nothing when the order already has a live task.</summary>
        public void EnsureAwaitingReleaseTask(OrderData order)
        {
            if (order == null || order.ReleasedToFloor) return;
            if (order.Status == OrderData.OrderStatus.Cancelled || order.Status == OrderData.OrderStatus.Shipped) return;
            if (LiveTasksForOrder(order.OrderId).Any()) return;
            FilePlaceholderTask(order);
        }

        /// <summary>Letter prefix for OrderData.OrderNumber, keyed by AreaCategory. Only Grocery is
        /// reachable today — Perishable/Frozen inventory doesn't exist in the game yet — but the order
        /// number format is written to support all three from day one so turning those areas on later
        /// needs no numbering-scheme change.</summary>
        private static readonly Dictionary<PalletData.AreaCategory, char> OrderNumberPrefixByArea = new()
        {
            { PalletData.AreaCategory.Grocery, 'G' },
            { PalletData.AreaCategory.Perishable, 'P' },
            { PalletData.AreaCategory.Frozen, 'F' }
        };

        /// <summary>Mints this order's player-facing OrderNumber — house format "O{Area}{DueDay}{Seq}",
        /// e.g. "OG5001" for a Grocery order due to ship day 5, the 1st outbound order ever. Called
        /// from ReceiveOrder, at acceptance — an order is "real" with its own number the moment it's
        /// accepted, not only once the player commits it to a staging lane. The day digit is DueDay
        /// (when it's due to ship), not CreatedDayNumber (when it arrived) — those can differ, e.g. an
        /// order accepted today with a lead time lands its number on the later ship day. The sequence
        /// is OrderNumberGenerator's own persisted lifetime counter, not recomputed from existing
        /// orders — see its doc comment for why it deliberately never resets per-day.</summary>
        private string GenerateOrderNumber(OrderData order)
            => OrderNumberGenerator.GetNext('O', DominantOrderNumberPrefix(order), order.DueDay);

        /// <summary>The area most of this order's line items belong to, by case count — not just a
        /// distinct count of areas — so one Perishable line riding along on an otherwise all-Grocery
        /// order doesn't flip the whole order's prefix/area. Falls back to Grocery for a line whose
        /// SKU no longer resolves (deleted since the order was raised) or an order with no line items
        /// yet (the placeholder task filed at arrival, before line-item area even matters).</summary>
        private PalletData.AreaCategory DominantArea(OrderData order)
        {
            if (_inventoryService == null || order.LineItems.Count == 0) return PalletData.AreaCategory.Grocery;

            return order.LineItems
                .GroupBy(li => _inventoryService.GetSkuData(li.SkuId)?.StorageArea ?? PalletData.AreaCategory.Grocery)
                .OrderByDescending(g => g.Sum(li => li.QuantityNeeded))
                .First().Key;
        }

        /// <summary>Letter prefix matching DominantArea, for OrderNumber.</summary>
        private char DominantOrderNumberPrefix(OrderData order)
            => OrderNumberPrefixByArea.TryGetValue(DominantArea(order), out char c) ? c : 'G';


        /// <summary>
        /// Breaks a just-released order into the tasks a Reach Truck / Order Selector can actually
        /// claim: one PalletPick per whole pallet, plus a single OrderSelect covering every loose case
        /// left over across the whole order. Called once, from ReleaseOrdersToLane, at the moment the
        /// player commits the order to a door/lane — everything here is filed straight as Available,
        /// there's no Open step the way there was for the order's placeholder task.
        /// </summary>
        /// <remarks>
        /// 620 cases of a 60-per-pallet SKU is ten Reach Truck trips and one selector walking off
        /// twenty cases — not eleven pallets, and not 620 cases picked by hand.
        ///
        /// ONE OrderSelect for the whole order rather than one per line, matching the non-bulk rule:
        /// a selector works an order continuously, and two selectors on one order would build pallets
        /// against each other.
        ///
        /// A SKU with no committed Ti/Hi can't express a full pallet, so its whole line falls through
        /// to the case picker. That's the honest failure — it keeps the order fillable instead of
        /// filing pallet picks that could never resolve a source pallet.
        ///
        /// Each PalletPick's source reserve pallet is found and locked (Reserve()) RIGHT NOW, at
        /// release — not deferred to whichever Reach Truck eventually claims the task. This is the
        /// order's product actually going on hold: from this point the same pallet can't be handed to
        /// a second order or picked up by replenishment. If a line has run out of stock entirely, the
        /// PalletPick is still filed (unassigned) so the order isn't silently short a task — a Reach
        /// Truck resolves it the old way, at claim time, once stock exists again.
        /// </remarks>
        private void FileReleasedOrderTasks(OrderData order, int doorNumber, string lane)
        {
            bool hasLane = !string.IsNullOrEmpty(lane);
            string toLocation = hasLane ? $"{doorNumber}{lane}" : null; // null = released with no lane yet (stays Open)
            int palletTasks = 0;
            int unreservedPallets = 0;
            int looseCases = 0;
            var looseBySku = new List<KeyValuePair<string, int>>();   // the case-picked share of each line, for the pallet plan

            void AddLoose(string skuId, int qty)
            {
                if (qty <= 0) return;
                int at = looseBySku.FindIndex(k => k.Key == skuId);
                if (at >= 0) looseBySku[at] = new KeyValuePair<string, int>(skuId, looseBySku[at].Value + qty);
                else looseBySku.Add(new KeyValuePair<string, int>(skuId, qty));
            }

            foreach (var li in order.LineItems)
            {
                int fullPallet = FullPalletCases(li.SkuId);
                if (fullPallet <= 0)
                {
                    Debug.LogWarning($"[OrderService] SKU {li.SkuId} on order {order.OrderNumber} has no " +
                                     $"committed Ti/Hi — its {li.QuantityNeeded} case(s) fall back to a case pick.");
                    looseCases += li.QuantityNeeded;
                    AddLoose(li.SkuId, li.QuantityNeeded);
                    continue;
                }

                int pallets = li.QuantityNeeded / fullPallet;
                looseCases += li.QuantityNeeded % fullPallet;
                AddLoose(li.SkuId, li.QuantityNeeded % fullPallet);

                var area = _inventoryService?.GetSkuData(li.SkuId)?.StorageArea ?? PalletData.AreaCategory.Grocery;
                for (int i = 0; i < pallets; i++)
                {
                    string sourcePalletId = null;
                    string sourceAddress = null;
                    if (ReplenishmentService.TryFindStagedPalletAwaitingPutaway(_workQueue, _inventoryService, li.SkuId,
                        out string stagedPalletId, out string stagedFromLocation))
                    {
                        // Claim it straight out of the lane instead of letting it go through putaway
                        // and then a replenish trip back out — cancelling its Putaway task IS the
                        // reservation here: nothing else can grab it for putaway once it's gone, and
                        // this PalletPick's own PalletId (set below) makes ReachTruckOperator's
                        // claim-time gate skip re-checking a source for it entirely.
                        _workQueue?.CancelTasksForPallet(stagedPalletId);
                        sourcePalletId = stagedPalletId;
                        sourceAddress = stagedFromLocation;
                    }
                    else if (ReplenishmentService.TryFindOldestPalletAnywhere(_inventoryService, li.SkuId, out var reserve))
                    {
                        reserve.Reserve(); // locks it on hold for this order — see remarks above.
                        sourcePalletId = reserve.PalletId;
                        sourceAddress = reserve.Address;
                    }
                    else
                    {
                        unreservedPallets++;
                        Debug.Log($"[OrderService] Order {order.OrderNumber}: no reserve or pick-face " +
                                         $"pallet of {li.SkuId} left to fill a pallet pick — filed unassigned; a " +
                                         $"Reach Truck resolves a source once one claims it.");
                    }

                    // No pallet anywhere yet (stock still inbound, or not put away): the pick is filed Open - nobody can claim it -
                    // and becomes Available once stock of that SKU exists (PromoteWaitingPicks). No separate status for it.
                    bool waitingForStock = sourcePalletId == null;
                    var pt = _workQueue?.CreateTask(
                        WorkTaskType.PalletPick,
                        EmployeeRole.ReachTruckOperator,
                        palletId: sourcePalletId,
                        description: $"Pallet pick — {fullPallet} cs of {li.SkuId} for {order.CustomerName}",
                        fromLocation: sourceAddress,
                        toLocation: toLocation,
                        area: area,
                        priority: PalletPickPriority,
                        orderId: order.OrderId,
                        skuId: li.SkuId);
                    if (pt != null) pt.Status = hasLane && !waitingForStock ? WorkTaskStatus.Available : WorkTaskStatus.Open;   // no lane yet = HELD (Open): unclaimable, and AssignWaitingLanes / the Work Queue can release it
                    palletTasks++;
                }
            }

            if (looseCases > 0)
            {
                // PALLET PLAN (Tad, 2026-10-26): the loose cases are divided into exact pallets NOW, by the same cube rule the
                // selector's pallet uses, and each pallet is its own task. The number of pallets - and what is on each - is
                // known from release, the Work Queue and the truck card show it 1:1, and a pallet is done when its planned
                // cases are on it (whatever the visual stacking looks like).
                var plan = PlanLoosePallets(looseBySku);
                order.UsesPalletPlan = true;
                order.PlannedPallets = palletTasks + plan.Count;   // the definitive count every surface quotes
                for (int i = 0; i < plan.Count; i++)
                {
                    int cases = plan[i].Sum(k => k.Value);
                    var st = _workQueue?.CreateTask(
                        WorkTaskType.OrderSelect,
                        EmployeeRole.OrderSelector,
                        palletId: null,
                        description: $"Select pallet {i + 1} of {plan.Count} for {order.CustomerName} ({cases} cs)",
                        orderId: order.OrderId);
                    if (st == null) continue;
                    st.PlanText = string.Join(",", plan[i].Select(k => $"{k.Key}:{k.Value}"));
                    st.PlanNumber = i + 1;
                    st.PlanTotal = plan.Count;
                    st.Status = hasLane ? WorkTaskStatus.Available : WorkTaskStatus.Open;
                }
            }

            if (looseCases <= 0) order.PlannedPallets = palletTasks;

            Debug.Log($"[OrderService] Order {order.OrderNumber} released to {toLocation ?? "(no lane yet)"}: filed {palletTasks} " +
                      $"pallet pick(s)" + (looseCases > 0 ? $" and 1 case pick for {looseCases} loose case(s)." : ".") +
                      (unreservedPallets > 0 ? $" {unreservedPallets} filed without a source yet." : ""));
        }

        /// <summary>The exact number of pallets an order WILL ship on, worked out from its lines before release. Mirrors
        /// FileReleasedOrderTasks' split exactly: every full pallet's worth of a line is a pallet pick, and the remainder
        /// (plus any SKU with no Ti/Hi) is planned into loose pallets. Depends only on the order's lines, never on stock,
        /// so it is the same number release will store in PlannedPallets.</summary>
        public int PreviewPalletCount(OrderData order)
        {
            if (order == null) return 0;
            int total = 0;
            var loose = new List<KeyValuePair<string, int>>();
            void AddLoose(string skuId, int qty)
            {
                if (qty <= 0) return;
                int at = loose.FindIndex(k => k.Key == skuId);
                if (at >= 0) loose[at] = new KeyValuePair<string, int>(skuId, loose[at].Value + qty);
                else loose.Add(new KeyValuePair<string, int>(skuId, qty));
            }
            foreach (var li in order.LineItems)
            {
                int fullPallet = FullPalletCases(li.SkuId);
                if (fullPallet <= 0) { AddLoose(li.SkuId, li.QuantityNeeded); continue; }
                total += li.QuantityNeeded / fullPallet;
                AddLoose(li.SkuId, li.QuantityNeeded % fullPallet);
            }
            return loose.Count == 0 ? total : total + PlanLoosePallets(loose).Count;
        }

        /// <summary>Cases in one full pallet of this SKU (Ti x Hi), or 0 if it has no committed pallet
        /// maths. The single definition of "a full pallet" on the outbound side.</summary>
        public int FullPalletCases(string skuId)
        {
            var sku = _inventoryService?.GetSkuData(skuId);
            if (sku == null || sku.Ti <= 0 || sku.Hi <= 0) return 0;
            return sku.Ti * sku.Hi;
        }

        /// <summary>True while an order is still just its placeholder task(s) — every live task Open —
        /// i.e. it has not been released to the floor yet. Same test ReleaseOrdersToLane gates on.</summary>
        public bool IsAwaitingRelease(OrderData order)
        {
            if (order == null || order.Status == OrderData.OrderStatus.Cancelled
                              || order.Status == OrderData.OrderStatus.Shipped) return false;
            var live = LiveTasksForOrder(order.OrderId).ToList();
            return !order.ReleasedToFloor && live.Count > 0 && live.All(t => IsReleasablePlaceholder(t));
        }

        /// <summary>A pallet has just been RECEIVED into a staging lane and its Putaway filed. If a released pallet pick for that SKU
        /// is still waiting (not claimed by anyone) - either with no source at all or aimed at a pallet sitting in the racks - point it
        /// at THIS pallet instead and cancel the Putaway: the freight goes straight out the door instead of up into a rack and back
        /// down again (Tad, 2026-10-23: a load of tuna was racked while a dozen tuna pallet picks were pending). The old source, if
        /// any, is un-reserved and stays where it is. Returns true when the pallet was handed to a pick.</summary>
        public bool TryAssignInboundPalletToPendingPick(string palletId)
        {
            if (_workQueue == null || _inventoryService == null || string.IsNullOrEmpty(palletId)) return false;
            var rec = _inventoryService.GetPallet(palletId);
            if (rec == null) return false;
            int full = FullPalletCases(rec.SkuId);
            if (full <= 0 || rec.Quantity != full) return false;   // only whole pallets can satisfy a pallet pick

            var putaway = _workQueue.Tasks.FirstOrDefault(t => t.Type == WorkTaskType.Putaway && t.PalletId == palletId
                                                           && t.Status == WorkTaskStatus.Available);
            if (putaway == null || string.IsNullOrEmpty(putaway.FromLocation)) return false;
            if (PalletLifecycleResolver.IsReservedByTask(palletId, out _)) return false;

            // Unassigned picks first (they have nothing to throw away), then ones aimed at a rack pallet nobody has gone for yet.
            var pick = _workQueue.Tasks
                .Where(t => t.Type == WorkTaskType.PalletPick && t.SkuId == rec.SkuId
                         && (t.Status == WorkTaskStatus.Available || t.Status == WorkTaskStatus.Open)
                         && string.IsNullOrEmpty(t.AssignedToEmployeeGuid)
                         && !string.IsNullOrEmpty(t.ToLocation)              // has a staging lane to go to
                         && _activeOrders.Any(o => o.OrderId == t.OrderId))
                .OrderBy(t => string.IsNullOrEmpty(t.PalletId) ? 0 : 1)
                .ThenBy(t => t.TaskId)
                .FirstOrDefault();
            if (pick == null) return false;

            string fromLane = putaway.FromLocation;
            // Hand back the rack pallet this pick had put on hold; it simply stays racked.
            if (!string.IsNullOrEmpty(pick.PalletId) && !string.IsNullOrEmpty(pick.FromLocation)
                && LocationRegistry.TryGet(pick.FromLocation, out var oldSource) && oldSource.Status == LocationStatus.Reserved)
                oldSource.Unreserve();

            _workQueue.CancelTasksForPallet(palletId);              // cancels the Putaway (do this BEFORE the pick names the pallet)
            pick.PalletId = palletId;
            pick.AssignFromLocation(fromLane);
            if (pick.Status == WorkTaskStatus.Open) pick.Status = WorkTaskStatus.Available;
            Debug.Log($"[OrderService] Received pallet {palletId} ({rec.SkuId}) goes straight to a waiting pallet pick - no putaway.");
            return true;
        }

        /// <summary>A live task of a never-released order that release may replace. Open is the normal placeholder; Available is
        /// what a PalletPick can be left as when an order was sent back to Open (ReturnOrderToOpen only resets the task the
        /// selector held), and release replaces those too. Anything a worker has already picked up (Assigned) is real work.</summary>
        private static bool IsReleasablePlaceholder(WorkTask t)
            => t.Status == WorkTaskStatus.Open || t.Status == WorkTaskStatus.Available;

        /// <summary>Cancels placeholder tasks being replaced by a release, handing back any rack slot a PalletPick had reserved.</summary>
        private void RetirePlaceholders(IEnumerable<WorkTask> placeholders)
        {
            var list = placeholders.ToList();
            // A claimed lane pallet's Putaway was cancelled when the old pick claimed it; refile it so the new release can claim it again.
            RefilePutawayForClaimedLanePallets(list);
            foreach (var task in list)
            {
                if (task.Type == WorkTaskType.PalletPick && !string.IsNullOrEmpty(task.FromLocation)
                    && LocationRegistry.TryGet(task.FromLocation, out var reserved)
                    && reserved.Status == LocationStatus.Reserved)
                    reserved.Unreserve();
                task.Status = WorkTaskStatus.Cancelled;
            }
        }

        /// <summary>What releasing an order puts on the floor: full-pallet picks for the Reach Trucks, and
        /// the loose cases left over for a selector. Same Ti x Hi split FileReleasedOrderTasks uses.</summary>
        public (int palletPicks, int looseCases) ReleaseBreakdown(OrderData order)
        {
            int pallets = 0, loose = 0;
            if (order == null) return (0, 0);
            foreach (var li in order.LineItems)
            {
                int full = FullPalletCases(li.SkuId);
                if (full <= 0) { loose += li.QuantityNeeded; continue; }
                pallets += li.QuantityNeeded / full;
                loose += li.QuantityNeeded % full;
            }
            return (pallets, loose);
        }

        private void SplitPalletNeed(OrderData order, out int whole, out int loose)
        {
            whole = 0;
            loose = 0;
            if (order == null) return;
            float looseFraction = 0f;
            foreach (var li in order.LineItems)
            {
                int full = FullPalletCases(li.SkuId);
                if (full <= 0) { looseFraction += li.QuantityNeeded / 48f; continue; }
                whole += li.QuantityNeeded / full;
                looseFraction += (li.QuantityNeeded % full) / (float)full;
            }
            loose = looseFraction > 0.0001f ? Mathf.Max(1, Mathf.CeilToInt(looseFraction - 0.0001f)) : 0;
        }

        /// <summary>
        /// How many staging positions (pallet tiers) this order will occupy once picked: one per whole
        /// pallet pick, plus the pallets the loose cases build into (summed as fractions of a full
        /// pallet of their own SKU, rounded up, minimum one if there are any loose cases). An estimate
        /// - a selector's cubing decides the real count - but it is the room the order needs in its lanes.
        /// </summary>
        public int PalletsNeeded(OrderData order)
        {
            SplitPalletNeed(order, out int whole, out int loose);
            return Mathf.Max(1, whole + loose);
        }

        /// <summary>Just the loose-case share of <see cref="PalletsNeeded"/>: the pallets a selector builds.
        /// They always stage in the order's PRIMARY lane, so that much room is held back for them.</summary>
        public int LoosePalletsNeeded(OrderData order)
        {
            SplitPalletNeed(order, out _, out int loose);
            // A selector stages at most SelectorPalletsPerTrip per trip (later trips overflow across the door's
            // lanes). Requiring room for the WHOLE loose share in one lane made any order over one lane's
            // capacity (11 loose pallets vs a 10-tier lane) unreleasable forever - 2026-10-17 playtest.
            return Mathf.Min(loose, SelectorPalletsPerTrip);
        }

        /// <summary>Must match OrderSelectionTaskDriver.MaxPalletsPerOrder (the pallets one selector carries).</summary>
        public const int SelectorPalletsPerTrip = 2;

        /// <summary>Files another OrderSelect trip for an order whose selector filled its pallets before the
        /// order was done. Only when loose cases remain and at least one of them is in a pick slot right now
        /// or can be replenished (stock exists somewhere); otherwise the order ships with what was staged.</summary>
        public bool FileContinuationSelect(OrderData order)
        {
            if (order == null || _workQueue == null) return false;
            if (order.Status == OrderData.OrderStatus.Shipped || order.Status == OrderData.OrderStatus.Cancelled) return false;
            // A PLANNED order used to return here ("a short pick becomes SCRATCHES instead"), but SCRATCHES is gone: cases a planned pallet
            // could not take (its face was empty when the trip passed, or behind it - trips only go forward) were never picked although the
            // face held stock, and the order shipped short (block 1100: 6 of 13 bug kinds, "Still owed ... (behind)"). Once every planned
            // pallet is done (no live OrderSelect task, checked next), the stocked remainder gets one ordinary continuation trip like any order.
            if (LiveTasksForOrder(order.OrderId).Any(t => t.Type == WorkTaskType.OrderSelect)) return false;

            // Split what is owed into cases a selector can take from a pick face RIGHT NOW and cases whose pick face ran dry but
            // whose SKU still has reserve stock. The second kind used to get a continuation trip that could find nothing to pick
            // (and sent the order back to Open); now the order waits for the hot replenishment (Tad, 2026-11-03).
            int remaining = 0;
            var awaiting = new List<string>();
            foreach (var li in order.LineItems)
            {
                int want = SelectableRemaining(order, li);
                if (want <= 0) continue;
                if (OrderPickPath.ChooseSlot(li.SkuId, want, out _) != null) remaining += want;
                else if (_inventoryService != null && GameCore.Labor.ReplenishmentService.HasStockAnywhere(_workQueue, _inventoryService, li.SkuId))
                    awaiting.Add(li.SkuId);
            }
            if (awaiting.Count > 0) AwaitRestock(order, awaiting);
            if (remaining <= 0) return awaiting.Count > 0;   // nothing to pick yet, but the order is held for the hot list

            var st = _workQueue.CreateTask(
                WorkTaskType.OrderSelect,
                EmployeeRole.OrderSelector,
                palletId: null,
                description: $"Continue selecting {remaining} loose case(s) for {order.CustomerName}",
                area: DominantArea(order),
                orderId: order.OrderId);
            if (st == null) return false;
            st.Status = WorkTaskStatus.Available;
            Debug.Log($"[OrderService] Order {order.OrderNumber}: selector's pallets were full - filed another trip for {remaining} case(s).");
            return true;
        }

        // ── HOT LIST: one scratch run for everything an order was shorted on (Tad, 2026-11-03) ───────
        // A pick face that runs dry mid-order: the selector takes what is there and stages it, the SKU's pick face gets a HOT
        // replenishment (priority 900), and the order WAITS here. Once the pick faces are stocked again one HOT LIST pick list is
        // filed for every short line at once - priority 900 and ahead of anything else a selector can take - staged to the order's
        // lane. The booked slot still wins: when it is over (or the order has been fined) the shortfall is cut and the truck leaves.

        private readonly Dictionary<string, HashSet<string>> _awaitingRestock = new Dictionary<string, HashSet<string>>();

        /// <summary>True while the order is waiting for hot replenishments to refill the pick faces it was shorted on.</summary>
        public bool IsAwaitingRestock(OrderData order) => order != null && _awaitingRestock.ContainsKey(order.OrderId);

        private void AwaitRestock(OrderData order, List<string> skus)
        {
            if (!_awaitingRestock.TryGetValue(order.OrderId, out var set))
            {
                set = new HashSet<string>();
                _awaitingRestock[order.OrderId] = set;
            }
            foreach (var sku in skus)
            {
                if (!set.Add(sku)) continue;
                int hot = GameCore.Labor.ReplenishmentService.RequestHot(sku, out string whyNot);
                // "Already on its way" only when a replenishment task really exists (block 10, 2026-11-29: every zero result said it, including
                // "no reserve pallet recorded anywhere", and the order waited for a restock nobody could file).
                string msg = hot > 0
                    ? $"Order {order.OrderNumber}: pick face for {sku} ran out - hot replenishment requested; the shorted cases go out on one hot list when it lands."
                    : whyNot.StartsWith("a replenishment")
                        ? $"Order {order.OrderNumber}: pick face for {sku} ran out - hot replenishment already on its way; the shorted cases go out on one hot list when it lands."
                        : $"Order {order.OrderNumber}: pick face for {sku} ran out and NO replenishment can be filed: {whyNot}.";
                Debug.LogWarning($"[OrderService] {msg}");
                SystemsLogWindow.LogWarning(msg);
            }
        }

        /// <summary>Minutes until the order's booked slot ends (int.MaxValue with no appointment).</summary>
        private int MinutesToSlotEnd(OrderData order)
        {
            if (_timeService == null || order == null) return int.MaxValue;
            var appt = ServiceLocator.TryGet<DockScheduleService>(out var sched) && sched != null ? sched.FindForOrder(order.OrderId) : null;
            if (appt == null) return int.MaxValue;
            return (appt.Day - _timeService.Day) * 1440 + appt.EndMinute - (_timeService.Hour * 60 + _timeService.Minute);
        }

        /// <summary>True when an order that is NOT Loaded has got as far as it ever will: freight is aboard its trailer, nothing of it stands in a lane
        /// or in anyone's hands, and no pick task is live. Only then can it be released short (see <see cref="ReleaseOrderShort"/>).</summary>
        private bool CanReleaseShort(OrderData order)
        {
            if (order == null) return false;
            var s = order.Status;
            if (s != OrderData.OrderStatus.Staged && s != OrderData.OrderStatus.Loading && s != OrderData.OrderStatus.PartiallyPicked) return false;
            if (AnyPalletInHand(order) || StagedPalletsRemainingInLane(order) > 0) return false;
            if (LiveTasksForOrder(order.OrderId).Any(t => t.Type == WorkTaskType.OrderSelect || t.Type == WorkTaskType.PalletPick)) return false;
            int aboard = order.TotalUnits - order.CancelledCases - CasesNotAboard(order);
            return aboard > 0;
        }

        /// <summary>Lets a Staged / Loading / PartiallyPicked order that can get no further ship what is aboard: it is marked Loaded, so the ordinary
        /// close-out (AutoCloseLoadedOrders) bills what is on the trailer and the unpicked cases are cut, not billed - exactly what a Loaded order gets.
        /// Block 10 (2026-11-29, OG5058): 12 cases (Booty Cheese, BBQ Sauce) could not be picked or restocked, every pallet was already aboard, and the
        /// order sat "Staged" past its slot with its truck at the door until the driver gave up (the cut above only looked at Loaded orders).</summary>
        private void ReleaseOrderShort(OrderData order)
        {
            if (!CanReleaseShort(order)) return;
            string msg = $"Order {order.OrderNumber}: nothing more can be picked or loaded - released short so the trailer can leave with what is aboard.";
            Debug.LogWarning($"[OrderService] {msg}");
            SystemsLogWindow.LogWarning(msg);
            MarkOrderLoaded(order.OrderId);
        }

        // ── HAL EARLY CUT (Tad, 2026-11-29) ───────────────────────────────────────────────────────────
        // "If there's a load in the door and we've stopped loading it, and we don't have any product on hand of what we still need, just release
        // the order - a fine and a hit beats a locked door. But if a load is coming soon enough to fill the order in full, hold the outbound up to
        // two hours." Penalties are NOT touched (the cut cases are not billed and the late fee follows the existing rules); this only decides WHEN
        // HAL lets the trailer go. It runs ONLY while a HAL block is deciding (a human player keeps the Release button).
        public static bool HalEarlyCut = true;
        public const int HalInboundHoldMinutes = 120;

        private readonly Dictionary<string, int> _halHoldSince = new Dictionary<string, int>();

        private static bool HalIsDeciding
        {
            get { var b = GameCore.Diagnostics.PlaytestBot.Instance; return b != null && b.Running && !b.ObserveOnly; }
        }

        /// <summary>Owed stock of <paramref name="skuId"/> that is on a live inbound shipment and will be here within <see cref="HalInboundHoldMinutes"/>:
        /// receiving now, or due (or already overdue at the gate / in the yard) by then. A delayed shipment has no ETA and does not count.</summary>
        private int InboundWithinWindow(string skuId, int nowAbs)
        {
            if (!ServiceLocator.TryGet<ShipmentService>(out var shipments) || shipments == null) return 0;
            int total = 0;
            foreach (var sh in shipments.PendingShipments)
            {
                if (sh == null) continue;
                bool soon;
                if (sh.Status == ShipmentData.ShipmentStatus.Receiving) soon = true;
                else if (sh.Status == ShipmentData.ShipmentStatus.InTransit)
                    soon = sh.ArrivalDayNumber * 1440 + sh.ArrivalTimeMinute <= nowAbs + HalInboundHoldMinutes;
                else soon = false;
                if (!soon) continue;
                foreach (var li in sh.LineItems)
                    if (li != null && li.SkuId == skuId) total += Mathf.Max(0, li.Quantity - li.ReceivedQuantity);
            }
            return total;
        }

        private void HalEarlyCutPass()
        {
            if (!HalEarlyCut || _timeService == null || !HalIsDeciding) return;
            int nowAbs = _timeService.Day * 1440 + _timeService.Hour * 60 + _timeService.Minute;
            foreach (var order in _activeOrders.ToList())
            {
                if (order == null || order.ReturnsMode || order.CancelledCases > 0) continue;
                var st = order.Status;
                if (st != OrderData.OrderStatus.Loaded && st != OrderData.OrderStatus.Staged && st != OrderData.OrderStatus.Loading &&
                    st != OrderData.OrderStatus.PartiallyPicked) { _halHoldSince.Remove(order.OrderId); continue; }

                // Loading has stopped: nothing in anyone's hands, nothing waiting in a lane, nobody working a task for it.
                if (AnyPalletInHand(order) || StagedPalletsRemainingInLane(order) > 0) continue;
                var live = LiveTasksForOrder(order.OrderId).ToList();
                if (live.Any(t => t.Status == WorkTaskStatus.Assigned)) continue;
                int aboard = order.TotalUnits - order.CancelledCases - CasesNotAboard(order);
                if (aboard <= 0) continue;   // a trailer with none of it aboard is not "stopped loading", it has not started

                // What it still owes, and whether any of that is on hand (a pick face with stock, or a reserve / dock pallet that can be restocked).
                var owed = new List<(string sku, int want)>();
                bool anyOnHand = false;
                foreach (var li in order.LineItems)
                {
                    if (li == null || li.IsFullyPicked) continue;
                    int want = li.QuantityRemaining;
                    if (want <= 0) continue;
                    owed.Add((li.SkuId, want));
                    if (OrderPickPath.ChooseSlot(li.SkuId, want, out _) != null || GameCore.Labor.ReplenishmentService.CanRestockSoon(li.SkuId)) anyOnHand = true;
                }
                if (owed.Count == 0) { _halHoldSince.Remove(order.OrderId); continue; }
                if (anyOnHand) { _halHoldSince.Remove(order.OrderId); continue; }   // there is still work to do: not this rule's business

                // Nothing owed is on hand. Hold only when everything owed arrives in full within the window, and never longer than the window.
                bool allCovered = true;
                foreach (var (sku, want) in owed)
                    if (InboundWithinWindow(sku, nowAbs) < want) { allCovered = false; break; }

                if (allCovered)
                {
                    if (!_halHoldSince.TryGetValue(order.OrderId, out int since))
                    {
                        _halHoldSince[order.OrderId] = nowAbs;
                        string holdMsg = $"HAL: order {order.OrderNumber} is out of what it still owes, but all of it arrives within {HalInboundHoldMinutes / 60} h - holding the truck.";
                        Debug.LogWarning($"[OrderService] {holdMsg}");
                        SystemsLogWindow.LogWarning(holdMsg);
                        continue;
                    }
                    if (nowAbs - since < HalInboundHoldMinutes) continue;
                }

                string why = allCovered ? $"the {HalInboundHoldMinutes / 60} h hold for the inbound stock is up" : "none of what it still owes is on hand or arriving in time";
                string cutMsg = $"HAL: order {order.OrderNumber} - loading has stopped and {why}; releasing the trailer with what is aboard (the unpicked cases are cut, not billed).";
                Debug.LogWarning($"[OrderService] {cutMsg}");
                SystemsLogWindow.LogWarning(cutMsg);
                _halHoldSince.Remove(order.OrderId);
                _awaitingRestock.Remove(order.OrderId);
                CancelLeftoverTasks(order.OrderId);
                if (order.Status != OrderData.OrderStatus.Loaded) ReleaseOrderShort(order);   // Loaded ones ship through the ordinary close-out
            }
        }

        private readonly Dictionary<string, int> _noFaceSince = new Dictionary<string, int>();
        private const int NoFaceGiveUpMinutes = 60;

        /// <summary>Every few game minutes: keeps the hot replenishments hot, and files the hot list when the pick faces are stocked.</summary>
        private void ServiceAwaitingRestock()
        {
            if (_awaitingRestock.Count == 0 || _workQueue == null) return;
            foreach (var orderId in _awaitingRestock.Keys.ToList())
            {
                var order = _activeOrders.FirstOrDefault(o => o.OrderId == orderId);
                if (order == null || order.Status == OrderData.OrderStatus.Shipped || order.Status == OrderData.OrderStatus.Cancelled ||
                    order.CancelledCases > 0 || order.ReturnsMode)
                { _awaitingRestock.Remove(orderId); continue; }

                if (DriverGaveUp(order))
                {
                    string cutMsg = $"Order {order.OrderNumber}: the driver gave up waiting and the pick faces were not restocked in time - the shorted cases are cut, not billed.";
                    Debug.LogWarning($"[OrderService] {cutMsg}");
                    SystemsLogWindow.LogWarning(cutMsg);
                    _awaitingRestock.Remove(orderId);
                    ReleaseOrderShort(order);   // a Staged order (not Loaded) needs the same push, or nothing ever ships it
                    continue;
                }
                // THE BOOKED SLOT WINS (as the HOT LIST note above says). Only the driver giving up (8 h past the slot) ended this hold:
                // HAL block 1 (2026-11-28) had four LOADED trailers held 9-11 h each "for the hot restock" (OG4050, OG4055, OG5057, OG5058,
                // all fined). Once the slot is over and nothing owed is on an inbound shipment (same test as the ship-short valve), the
                // shorted cases are cut and the trailer leaves with what is aboard.
                // 2026-11-29 (block 10, OG5058): this only covered LOADED orders. An order still Staged with every pallet already aboard and 12 cases
                // unpicked (nothing left to do) waited past its slot until the driver gave up. ReleaseOrderShort promotes it so the normal close-out ships it.
                if ((order.Status == OrderData.OrderStatus.Loaded || CanReleaseShort(order)) && AppointmentElapsed(order) && !OwedStockInbound(order))
                {
                    string cutMsg = $"Order {order.OrderNumber}: its slot is over and the pick faces were not restocked in time - the shorted cases are cut, not billed, and the trailer leaves with what is aboard.";
                    Debug.LogWarning($"[OrderService] {cutMsg}");
                    SystemsLogWindow.LogWarning(cutMsg);
                    _awaitingRestock.Remove(orderId);
                    ReleaseOrderShort(order);
                    continue;
                }
                if (LiveTasksForOrder(orderId).Any(t => t.Type == WorkTaskType.OrderSelect)) continue;   // a selector is working the order

                int pickable = 0, stillShort = 0;
                bool anyRestockable = false;
                string hopelessSkus = "";
                foreach (var li in order.LineItems)
                {
                    int want = SelectableRemaining(order, li);
                    if (want <= 0) continue;
                    if (OrderPickPath.ChooseSlot(li.SkuId, want, out _) != null) pickable += want;
                    else
                    {
                        stillShort += want;
                        GameCore.Labor.ReplenishmentService.RequestHot(li.SkuId, out _);
                        bool restockable = GameCore.Labor.ReplenishmentService.CanRestockSoon(li.SkuId);
                        // 2026-12-03 (block 28, OG3343): a SKU with NO pick face counts as "restockable" (the bot or player may still slot it), but when
                        // it stays faceless for 60 game minutes while the order waits, nobody is going to: give up on it like any hopeless SKU.
                        if (restockable && GameCore.Labor.ReplenishmentService.HasNoPickFace(li.SkuId))
                        {
                            int nowAbs = LoadedHoldNowAbs();
                            string key = orderId + "|" + li.SkuId;
                            if (!_noFaceSince.TryGetValue(key, out int since)) { _noFaceSince[key] = nowAbs; since = nowAbs; }
                            if (nowAbs - since >= NoFaceGiveUpMinutes && !OwedStockInbound(order)) restockable = false;
                        }
                        if (restockable) anyRestockable = true;
                        else hopelessSkus += (hopelessSkus.Length > 0 ? ", " : "") + li.SkuId;
                    }
                }
                if (pickable <= 0 && stillShort <= 0) { _awaitingRestock.Remove(orderId); continue; }   // nothing owed any more
                // 2026-11-29 (block 10, OG5058): the order waited for a restock that could never be filed (the stock existed, but in no reserve slot
                // replenishment can read) while its truck sat at the door. When nothing can refill ANY short pick face and nothing owed is inbound,
                // waiting buys nothing: cut the shortfall now. The order is released only once it has nothing else left to do (ReleaseOrderShort).
                if (pickable <= 0 && !anyRestockable && !OwedStockInbound(order))
                {
                    string cutMsg = $"Order {order.OrderNumber}: {stillShort} case(s) of {hopelessSkus} cannot be restocked (the stock is not in a rack slot replenishment can use) and none is inbound - the shorted cases are cut, not billed.";
                    Debug.LogWarning($"[OrderService] {cutMsg}");
                    SystemsLogWindow.LogWarning(cutMsg);
                    _awaitingRestock.Remove(orderId);
                    ReleaseOrderShort(order);
                    continue;
                }
                if (pickable <= 0) continue;
                // One run for everything: wait until every short line is stocked, unless the slot is nearly over - then take what can be had.
                if (stillShort > 0 && MinutesToDriverGiveUp(order) > 60) continue;

                var hot = _workQueue.CreateTask(
                    WorkTaskType.OrderSelect,
                    EmployeeRole.OrderSelector,
                    palletId: null,
                    description: $"{WorkTask.HotPrefix} - {pickable} shorted case(s) for {order.CustomerName}",
                    area: DominantArea(order),
                    priority: WorkTask.HotPriority,
                    orderId: order.OrderId);
                if (hot == null) continue;
                hot.Status = WorkTaskStatus.Available;
                if (order.Status == OrderData.OrderStatus.Loaded) order.Status = OrderData.OrderStatus.PartiallyPicked;
                _awaitingRestock.Remove(orderId);
                string msg = $"Order {order.OrderNumber}: pick faces restocked - hot list filed for {pickable} shorted case(s).";
                Debug.LogWarning($"[OrderService] {msg}");
                SystemsLogWindow.LogWarning(msg);
            }
        }

        // ── SCRATCHES: the deficit pick list ───────────────────────────────────────────────────────

        /// <summary>The order's live SCRATCHES task, if any.</summary>
        public WorkTask LiveScratchTask(string orderId) => LiveTasksForOrder(orderId).FirstOrDefault(t => t.IsScratch);

        /// <summary>Every live SCRATCHES task of the order: the case-pick deficit list and/or pallet picks nobody had stock for.</summary>
        public List<WorkTask> LiveScratchTasks(string orderId) => LiveTasksForOrder(orderId).Where(t => t.IsScratch).ToList();

        /// <summary>
        /// A selector finished its trip with loose cases still owed (a pick face ran out and nothing else was reachable): the
        /// deficit becomes a SCRATCHES pick list (Tad, 2026-10-18). It is treated like a brand new pick list: the same
        /// OrderSelect work, claimed and picked by a selector, and the order cannot close out / ship while it is live. It is
        /// filed Available when some of the deficit can be picked right now, otherwise Open (waiting for replenishment to
        /// put stock in a pick face - PromoteScratches checks). The player can still cancel the rest of the order.
        /// Returns true when a scratch task exists afterwards.
        /// </summary>
        public bool FileScratchSelect(OrderData order)
        {
            if (order == null || _workQueue == null) return false;
            if (order.Status == OrderData.OrderStatus.Shipped || order.Status == OrderData.OrderStatus.Cancelled) return false;
            if (LiveTasksForOrder(order.OrderId).Any(t => t.Type == WorkTaskType.OrderSelect)) return false;

            // No SCRATCHES status any more (Tad): cases the pick faces no longer hold are not queued for a second pass. They
            // are cut from the order - not billed - and the order finishes with what was staged, like a release that
            // leaves the trailer unfilled.
            // Only cases with NO stock anywhere are a real shortfall. Loose cases that still have stock are a continuation
            // trip (FileContinuationSelect), not a cut. The old count treated every owed case as "not in stock", so it logged
            // a cut that never happened and an order with 444 cases on hand was left with nothing filed (OG4587, 2026-10-31).
            int deficit = 0;
            var shortNames = new List<string>();
            foreach (var li in order.LineItems)
            {
                int want = SelectableRemaining(order, li);
                if (want <= 0) continue;
                bool stock = OrderPickPath.ChooseSlot(li.SkuId, want, out _) != null ||
                             (_inventoryService != null && GameCore.Labor.ReplenishmentService.HasStockAnywhere(_workQueue, _inventoryService, li.SkuId));
                if (stock) continue;
                deficit += want;
                var sd = _inventoryService?.GetSkuData(li.SkuId);
                shortNames.Add($"{(sd != null ? sd.ItemDescription : li.SkuId)} x{want}");
            }
            if (deficit <= 0) return false;

            string msg = $"Order {order.OrderNumber}: {deficit} case(s) not in stock - cut from the order, not billed.";
            Debug.LogWarning($"[OrderService] {msg}");
            SystemsLogWindow.LogWarning(msg);

            // Tell the PLAYER once per order, naming the items, while there is still time to buy or cancel (Tad, 2026-11-05:
            // OG6866 shipped 25 cases short and the only sign was a debug line he never saw).
            if (s_shortWarned.Add(order.OrderId))
            {
                string items = string.Join(", ", shortNames.Take(6)) + (shortNames.Count > 6 ? $" +{shortNames.Count - 6} more" : "");
                string player = $"{order.CustomerName} ({order.OrderNumber}) will ship SHORT {deficit} case(s) - out of stock: {items}. Buy them (Purchasing, key 9) before the truck closes out.";
                SystemsLogWindow.Log(player, new Color(0.95f, 0.35f, 0.3f, 1f));
                UIToast.Show(player);
            }
            return false;
        }

        // Orders already warned "will ship short" (one warning per order, not per selector trip).
        private static readonly HashSet<string> s_shortWarned = new HashSet<string>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetShortWarned() => s_shortWarned.Clear();

        /// <summary>A pallet pick filed before any stock of its SKU existed (stock still inbound, or not put away yet). It is
        /// Open with no source and waits for a pallet to appear.</summary>
        public static bool IsWaitingForStock(WorkTask t)
            => t != null && t.Type == WorkTaskType.PalletPick && t.Status == WorkTaskStatus.Open && string.IsNullOrEmpty(t.PalletId);

        /// <summary>True when some line of the order still owed to a case picker has stock in an assigned pick face right now.</summary>
        private bool ScratchCanBePicked(OrderData order)
        {
            foreach (var li in order.LineItems)
            {
                int want = SelectableRemaining(order, li);
                if (want > 0 && OrderPickPath.ChooseSlot(li.SkuId, want, out _) != null) return true;
            }
            return false;
        }

        /// <summary>
        /// A scratch pallet pick with no staging lane yet gets one automatically (Tad, 2026-10-20): the order's own lanes
        /// first (at its door), then the nearest lane with room - the same search a normal release uses. The scratch stays
        /// Open (it waits for stock, not for a lane); this only gives it its destination so it can go out the moment a
        /// pallet exists. With no lane anywhere it is left as is and retried on the next tick.
        /// </summary>
        private void AssignLanesToScratchPicks()
        {
            if (_workQueue == null) return;
            var pending = _workQueue.Tasks.Where(t => IsWaitingForStock(t) && string.IsNullOrEmpty(t.ToLocation)).ToList();
            if (pending.Count == 0) return;
            ServiceLocator.TryGet<InventoryService>(out var inv);

            foreach (var t in pending)
            {
                var order = _activeOrders.FirstOrDefault(o => o.OrderId == t.OrderId);
                if (order == null || !order.ReleasedToFloor) continue;

                (int door, string lane) chosen = default;
                bool found = false;
                foreach (var l in order.AllStagingLanes())
                    if (FreeRoom(l.door, l.lane) > 0) { chosen = l; found = true; break; }
                if (!found && StagingLaneAssignmentService.TryFindLanesForOrder(this, inv, order.AssignedDoorNumber,
                        order.CustomerId, 1, null, null, out var fresh) && fresh != null && fresh.Count > 0)
                {
                    chosen = fresh[0];
                    found = true;
                }
                if (!found) continue;

                t.AssignToLocation($"{chosen.door}{chosen.lane}");
                if (string.IsNullOrEmpty(order.AssignedLane))
                {
                    order.StagingDoorNumber = chosen.door;
                    order.AssignedLane = chosen.lane;
                    // The dock door comes ONLY from the order's appointment, never from where it stages.
                }
                else if (!(order.EffectiveStagingDoor == chosen.door && order.AssignedLane == chosen.lane))
                    order.AddOverflowLane(chosen.door, chosen.lane);
            }
        }

        /// <summary>Open SCRATCHES lists become Available once replenishment has put stock where a selector can reach it.</summary>
        private void PromoteScratches()
        {
            if (_workQueue == null) return;
            foreach (var t in _workQueue.Tasks.Where(t => IsWaitingForStock(t) || (t.IsScratch && t.Status == WorkTaskStatus.Open)).ToList())
            {
                var order = _activeOrders.FirstOrDefault(o => o.OrderId == t.OrderId);
                if (order == null) { t.Status = WorkTaskStatus.Cancelled; continue; }
                if (t.Type == WorkTaskType.PalletPick)
                {
                    // A pallet-pick scratch waits for ANY pallet of its SKU (reserve, pick face or a staged inbound pallet)
                    // and for a lane to put it in. The reach truck binds the actual source when it claims it.
                    if (string.IsNullOrEmpty(t.ToLocation) || _inventoryService == null) continue;
                    if (ReplenishmentService.TryFindStagedPalletAwaitingPutaway(_workQueue, _inventoryService, t.SkuId, out _, out _)
                        || ReplenishmentService.TryFindOldestPalletAnywhere(_inventoryService, t.SkuId, out _))
                        t.Status = WorkTaskStatus.Available;
                    continue;
                }
                if (ScratchCanBePicked(order)) t.Status = WorkTaskStatus.Available;
            }
        }

        // ── Held work: released tasks that are waiting for lane room ──────────────────────────────

        /// <summary>The PalletPick / OrderSelect tasks of a released order that are still Open: filed, but
        /// not claimable because no staging lane had room for them yet. (A SCRATCHES list is Open for a different
        /// reason - no stock - so it is never "held work" and lane room does not release it.)</summary>
        private IEnumerable<WorkTask> HeldTasks(OrderData order)
        {
            if (order == null || !order.ReleasedToFloor) return Enumerable.Empty<WorkTask>();
            return LiveTasksForOrder(order.OrderId).Where(t => t.Status == WorkTaskStatus.Open && !t.IsScratch && !IsWaitingForStock(t) &&
                (t.Type == WorkTaskType.PalletPick || t.Type == WorkTaskType.OrderSelect));
        }

        /// <summary>How many of this order's tasks are being held back for lack of lane room.</summary>
        public int HeldWorkCount(OrderData order) => HeldTasks(order).Count();

        /// <summary>Outbound work is actually heading for this lane right now: a pallet pick being driven there, or a selector picking
        /// an order whose lanes include it. A lane an order merely CLAIMED at release (nothing picked yet) has none.</summary>
        public bool LaneHasOutboundWorkUnderway(int door, string lane)
        {
            if (_workQueue == null) return false;
            string address = $"{door}{lane}";
            foreach (var t in _workQueue.Tasks)
                if (t.Type == WorkTaskType.PalletPick && t.ToLocation == address && t.Status == WorkTaskStatus.Assigned) return true;
            foreach (var o in _activeOrders)
            {
                if (o == null || !o.UsesLane(door, lane)) continue;
                if (o.Status != OrderData.OrderStatus.Pending && o.Status != OrderData.OrderStatus.PartiallyPicked) return true;   // picked / staged / loading
                if (LiveTasksForOrder(o.OrderId).Any(t => t.Status == WorkTaskStatus.Assigned)) return true;
            }
            return false;
        }

        /// <summary>Tiers in a lane already spoken for by released work that hasn't landed yet: pallet
        /// picks headed there, and the pallets a selector will build into the order's primary lane.</summary>
        private int CommittedTiers(int door, string lane)
        {
            if (_workQueue == null) return 0;
            string address = $"{door}{lane}";
            int committed = 0;
            foreach (var t in _workQueue.Tasks)
            {
                if (t.Type == WorkTaskType.PalletPick && t.ToLocation == address &&
                    (t.Status == WorkTaskStatus.Available || t.Status == WorkTaskStatus.Assigned))
                    committed++;
            }
            foreach (var o in _activeOrders)
            {
                if (o == null || o.AssignedLane != lane || o.EffectiveStagingDoor != door) continue;
                if (o.Status == OrderData.OrderStatus.Shipped || o.Status == OrderData.OrderStatus.Cancelled) continue;
                bool selectorPending = LiveTasksForOrder(o.OrderId).Any(t => t.Type == WorkTaskType.OrderSelect &&
                    (t.Status == WorkTaskStatus.Available || t.Status == WorkTaskStatus.Assigned));
                if (selectorPending) committed += o.UsesPalletPlan
                    ? Mathf.Min(SelectorPalletsPerTrip, LiveTasksForOrder(o.OrderId).Count(t => t.Type == WorkTaskType.OrderSelect && t.HasPlan &&
                        (t.Status == WorkTaskStatus.Available || t.Status == WorkTaskStatus.Assigned)))
                    : LoosePalletsNeeded(o);
            }
            return committed;
        }

        /// <summary>Pallets a lane can still be given: free tiers minus tiers already promised to work
        /// that hasn't arrived yet.</summary>
        public int FreeRoom(int door, string lane)
        {
            ServiceLocator.TryGet<InventoryService>(out var inv);
            if (inv == null) return 0;
            return Mathf.Max(0, inv.CountFreeStagingSlotsInLane(door, lane) - CommittedTiers(door, lane));
        }

        /// <summary>Every not-yet-finished task belonging to an order, of any type. Bulk orders carry
        /// several (N pallet picks and maybe a case pick), so anything that used to find "the order's
        /// task" with FirstOrDefault has to come through here or it will see only one of them.</summary>
        public IEnumerable<WorkTask> LiveTasksForOrder(string orderId)
            => _workQueue == null || string.IsNullOrEmpty(orderId)
             ? Enumerable.Empty<WorkTask>()
             : _workQueue.Tasks.Where(t => t.OrderId == orderId
                                        && t.Status != WorkTaskStatus.Complete
                                        && t.Status != WorkTaskStatus.Cancelled);

        /// <summary>
        /// Cases on this order that outstanding PalletPick tasks are going to deliver for a SKU.
        ///
        /// This is what stops the case picker from walking off the pallet quantities. An
        /// OrderSelectionTaskDriver looks at OrderLineItem.QuantityRemaining and would happily pick
        /// all 620 cases by hand; subtracting this leaves it only the 20 it's actually there for.
        /// Derived from the live task list rather than stored on the line item, so it can't drift out
        /// of step with the work that actually exists.
        /// </summary>
        public int OutstandingPalletPickCases(string orderId, string skuId)
        {
            int fullPallet = FullPalletCases(skuId);
            if (fullPallet <= 0) return 0;

            int tasks = LiveTasksForOrder(orderId).Count(t => t.Type == WorkTaskType.PalletPick && t.SkuId == skuId);
            return tasks * fullPallet;
        }

        /// <summary>
        /// Divides an order's loose (case-picked) cases into pallets by REAL volume: each case adds its cubic feet and a pallet
        /// holds at most OutboundPalletBuilder.CubeCapCuFt (50); a case that would go over starts the next pallet. Lines are taken in walking order (the serpentine pick sequence) so a pallet is built along the
        /// route. Returns the pallets, each a list of (sku, cases).
        /// </summary>
        public List<List<KeyValuePair<string, int>>> PlanLoosePallets(List<KeyValuePair<string, int>> loose)
        {
            var pallets = new List<List<KeyValuePair<string, int>>>();
            if (loose == null || loose.Count == 0) return pallets;

            var ordered = loose.Select((kv, idx) =>
            {
                var slot = OrderPickPath.ChooseSlot(kv.Key, kv.Value, out _);
                long key = slot != null ? OrderPickPath.SequenceKey(slot.Address) : long.MaxValue;
                return (kv, idx, key);
            }).OrderBy(x => x.key).ThenBy(x => x.idx).ToList();

            float fill = 0f;
            var current = new List<KeyValuePair<string, int>>();
            foreach (var (kv, _, _) in ordered)
            {
                var sku = _inventoryService?.GetSkuData(kv.Key);
                // REAL volume (Tad, 2026-11-19): cubic feet of the case / the pallet cap (OutboundPalletBuilder.CubeCapCuFt = 50).
                float cost = sku != null
                    ? OutboundPalletBuilder.CaseCuFt(new Vector3(sku.CaseWidth, sku.CaseHeight, sku.CaseLength)) / OutboundPalletBuilder.CubeCapCuFt
                    : 1f / 48f;
                int left = kv.Value, onThisPallet = 0;
                while (left > 0)
                {
                    // Stop just BELOW the cap: a case that would take the pallet over starts the next one.
                    if (fill > 0f && fill + cost > 1f + 0.0001f)
                    {
                        if (onThisPallet > 0) current.Add(new KeyValuePair<string, int>(kv.Key, onThisPallet));
                        pallets.Add(current);
                        current = new List<KeyValuePair<string, int>>();
                        fill = 0f; onThisPallet = 0;
                    }
                    fill += cost; left--; onThisPallet++;
                }
                if (onThisPallet > 0) current.Add(new KeyValuePair<string, int>(kv.Key, onThisPallet));
            }
            if (current.Count > 0) pallets.Add(current);
            return pallets;
        }

        // Cases of each SKU a plan task has already put on its pallet (this session; an interrupted trip re-releases).
        private readonly Dictionary<string, Dictionary<string, int>> _planPicked = new Dictionary<string, Dictionary<string, int>>();

        /// <summary>Cases of this SKU the task's planned pallet still needs. Int.MaxValue when the task has no plan.</summary>
        public int PlanRemaining(WorkTask task, string skuId)
        {
            if (task == null || !task.HasPlan) return int.MaxValue;
            int planned = 0;
            foreach (var kv in task.PlanLines()) if (kv.Key == skuId) planned += kv.Value;
            _planPicked.TryGetValue(task.TaskId, out var picked);
            int got = picked != null && picked.TryGetValue(skuId, out int g) ? g : 0;
            return Mathf.Max(0, planned - got);
        }

        /// <summary>Cases this order still owes that sit on a STOCKED pick face right now but are on no live planned pallet's list
        /// ("sku xN, ..."; empty = none). Block 1001 OG2044 (2026-11-28): pallet 1's task had been finished short, so 113489 x40 at
        /// 02-02-00 belonged to no live task; the one task left (pallet 2) was planned for other SKUs whose faces were empty, so every
        /// selector handed it back and FileContinuationSelect never ran (it waits for no live OrderSelect). The trailer sat loaded 13 h.</summary>
        public string StockedCasesOutsideLivePlans(OrderData order)
        {
            if (order == null || _workQueue == null) return "";
            var plans = LiveTasksForOrder(order.OrderId).Where(t => t.Type == WorkTaskType.OrderSelect && t.HasPlan).ToList();
            var sb = new System.Text.StringBuilder();
            foreach (var li in order.LineItems)
            {
                if (li == null || li.IsFullyPicked) continue;
                int want = SelectableRemaining(order, li);
                if (want <= 0) continue;
                long planned = 0;
                foreach (var t in plans) planned += PlanRemaining(t, li.SkuId);
                int orphan = (int)System.Math.Max(0L, want - planned);
                if (orphan <= 0 || OrderPickPath.ChooseSlot(li.SkuId, orphan, out _) == null) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(li.SkuId).Append(" x").Append(orphan);
            }
            return sb.ToString();
        }

        /// <summary>True once every case of the task's planned pallet is on it.</summary>
        public bool PlanComplete(WorkTask task)
        {
            if (task == null || !task.HasPlan) return false;
            foreach (var kv in task.PlanLines())
                if (PlanRemaining(task, kv.Key) > 0) return false;
            return true;
        }

        /// <summary>Tasks other than <paramref name="mine"/> that still owe this order a pallet (unclaimed, held or in someone's hands).</summary>
        public bool OtherLivePlanWork(OrderData order, WorkTask mine)
            => order != null && LiveTasksForOrder(order.OrderId).Any(t => t != mine && !t.IsScratch &&
                (t.Type == WorkTaskType.OrderSelect || t.Type == WorkTaskType.PalletPick));

        /// <summary>How many cases of this line a case picker may still take — what's left after both
        /// what's already picked and what the Reach Trucks still owe.</summary>
        public int SelectableRemaining(OrderData order, OrderLineItem line)
        {
            if (order == null || line == null) return 0;
            // No IsBulk gate any more: every order can carry PalletPick tasks (see FileOrderTasks),
            // so every order has to subtract what the Reach Trucks still owe. Leaving the gate in
            // would let a selector hand-pick cases a pallet pick is already on its way with, and the
            // order would be over-picked by exactly the pallet quantities.
            return Mathf.Max(0, line.QuantityRemaining - OutstandingPalletPickCases(order.OrderId, line.SkuId));
        }

        // ── Several selectors on one order (2026-10-17) ──────────────────────────────────────────────
        // A big order used to be worked by ONE selector at a time (~2.5 game-min per case), so it ran late
        // while other selectors stood idle. Now an order big enough for more than one trip gets helper
        // OrderSelect tasks, and each selector RESERVES the cases it is walking to, so two selectors never
        // head for the same cases. One reservation per task (the current target), counted down per case.

        /// <summary>Most selectors that may work one order at the same time.</summary>
        public const int MaxSelectorsPerOrder = 3;

        private readonly Dictionary<string, (string OrderId, string SkuId, int Qty)> _pickReservations
            = new Dictionary<string, (string OrderId, string SkuId, int Qty)>();

        /// <summary>This task is heading for <paramref name="qty"/> cases of a line (replaces its previous target).</summary>
        public void ReservePick(string taskId, string orderId, string skuId, int qty)
        {
            if (string.IsNullOrEmpty(taskId)) return;
            if (qty <= 0) { _pickReservations.Remove(taskId); return; }
            _pickReservations[taskId] = (orderId, skuId, qty);
        }

        /// <summary>One reserved case landed on the selector's pallet (it now counts in QuantityPicked instead).</summary>
        public void NotePickedCase(string taskId, string skuId = null)
        {
            if (!string.IsNullOrEmpty(taskId) && !string.IsNullOrEmpty(skuId))
            {
                if (!_planPicked.TryGetValue(taskId, out var picked)) _planPicked[taskId] = picked = new Dictionary<string, int>();
                picked[skuId] = (picked.TryGetValue(skuId, out int n) ? n : 0) + 1;
            }
            if (string.IsNullOrEmpty(taskId) || !_pickReservations.TryGetValue(taskId, out var r)) return;
            if (r.Qty <= 1) _pickReservations.Remove(taskId);
            else _pickReservations[taskId] = (r.OrderId, r.SkuId, r.Qty - 1);
        }

        public void ReleasePick(string taskId)
        {
            if (string.IsNullOrEmpty(taskId)) return;
            _pickReservations.Remove(taskId);
            _planPicked.Remove(taskId);
        }

        /// <summary>Cases of a line other selectors are walking to right now. A reservation whose task is no
        /// longer claimed (finished, cancelled, selector gone) is ignored, so a leak can't hide cases forever.</summary>
        private int ReservedByOthers(string orderId, string skuId, string exceptTaskId)
        {
            if (_pickReservations.Count == 0) return 0;
            int sum = 0;
            foreach (var kv in _pickReservations)
            {
                if (kv.Key == exceptTaskId || kv.Value.OrderId != orderId || kv.Value.SkuId != skuId) continue;
                var t = _workQueue?.Tasks.FirstOrDefault(x => x.TaskId == kv.Key);
                if (t == null || t.Status != WorkTaskStatus.Assigned) continue;
                sum += kv.Value.Qty;
            }
            return sum;
        }

        /// <summary><see cref="SelectableRemaining(OrderData, OrderLineItem)"/> minus what OTHER selectors on this
        /// order are already walking to. What one selector may still go and get.</summary>
        public int SelectableRemaining(OrderData order, OrderLineItem line, string forTaskId)
        {
            if (order == null || line == null) return 0;
            int general = Mathf.Max(0, SelectableRemaining(order, line) - ReservedByOthers(order.OrderId, line.SkuId, forTaskId));
            if (!string.IsNullOrEmpty(forTaskId) && _workQueue != null)
            {
                var task = _workQueue.Tasks.FirstOrDefault(t => t.TaskId == forTaskId);
                if (task != null && task.HasPlan) return Mathf.Min(general, PlanRemaining(task, line.SkuId));   // only what THIS pallet is planned to carry
            }
            return general;
        }

        /// <summary>Selectors currently working this order, other than <paramref name="except"/>.</summary>
        public int OtherSelectorsOnOrder(OrderData order, WorkTask except)
            => order == null ? 0 : LiveTasksForOrder(order.OrderId).Count(t => t.Type == WorkTaskType.OrderSelect &&
                                                                               t != except && t.Status == WorkTaskStatus.Assigned);

        /// <summary>
        /// Called when a selector claims an order's trip. If the loose cases still to pick need more trips than
        /// the selectors already on it can carry, files ONE more OrderSelect task so an idle selector can join.
        /// That helper files the next one when it claims, so help grows one selector at a time up to
        /// <see cref="MaxSelectorsPerOrder"/>. Never stacks unclaimed helpers.
        /// </summary>
        public bool FileHelperSelectIfWorthwhile(OrderData order)
        {
            if (order == null || _workQueue == null || !order.ReleasedToFloor || string.IsNullOrEmpty(order.AssignedLane)) return false;
            if (order.UsesPalletPlan) return false;   // every pallet already has its own task
            if (order.Status == OrderData.OrderStatus.Shipped || order.Status == OrderData.OrderStatus.Cancelled) return false;

            var selects = LiveTasksForOrder(order.OrderId).Where(t => t.Type == WorkTaskType.OrderSelect).ToList();
            if (selects.Any(t => t.Status != WorkTaskStatus.Assigned)) return false;   // a trip is already waiting for someone
            int working = selects.Count;
            if (working >= MaxSelectorsPerOrder) return false;

            // Pallets the remaining loose cases build into, as fractions of each SKU's full pallet.
            float pallets = 0f;
            int cases = 0;
            bool pickable = false;
            foreach (var li in order.LineItems)
            {
                int want = SelectableRemaining(order, li);
                if (want <= 0) continue;
                cases += want;
                int full = FullPalletCases(li.SkuId);
                pallets += full > 0 ? want / (float)full : want / 48f;
                if (!pickable && OrderPickPath.ChooseSlot(li.SkuId, want, out _) != null) pickable = true;
            }
            // Only with something a case picker can actually take from a pick face. Without stock a helper claimed the trip,
            // found nothing, ended it, and the next claim filed another helper: 784 empty trips in the 2026-10-22 soak.
            if (cases <= 0 || !pickable || pallets <= working * SelectorPalletsPerTrip) return false;

            var st = _workQueue.CreateTask(
                WorkTaskType.OrderSelect,
                EmployeeRole.OrderSelector,
                palletId: null,
                description: $"Help select {order.CustomerName} ({cases} loose case(s) left)",
                area: DominantArea(order),
                orderId: order.OrderId);
            if (st == null) return false;
            st.Status = WorkTaskStatus.Available;
            Debug.Log($"[OrderService] Order {order.OrderNumber}: ~{pallets:F1} pallet(s) of loose cases left for {working} selector(s) - filed a helper trip.");
            return true;
        }

        /// <summary>True when nothing is left for a case picker because every remaining case is owed
        /// by a PalletPick. Lets the selector finish its remainder and deliver normally instead of
        /// reporting a short pick, which is what it would otherwise conclude from finding no
        /// pickable location for the pallet quantities.</summary>
        public bool HasLivePalletPicks(OrderData order)
            => order != null && LiveTasksForOrder(order.OrderId).Any(t => t.Type == WorkTaskType.PalletPick);

        public bool RemainingIsAllPalletPick(OrderData order)
        {
            if (order == null) return false;
            if (order.IsFullyPicked) return false;
            return order.LineItems.All(li => SelectableRemaining(order, li) <= 0);
        }

        /// <summary>
        /// Credits one delivered full pallet against a bulk order and advances the order's status.
        ///
        /// Called by the Reach Truck the moment the pallet is physically set down in the staging lane,
        /// which is why it can set Staged: the goods really are where a loader will find them. Whoever
        /// finishes last — the final pallet pick or the case picker's remainder — is what flips the
        /// order to Staged, so neither has to know about the other.
        /// </summary>
        public void NotePalletPicked(string orderId, string skuId, int cases)
        {
            var order = _activeOrders.FirstOrDefault(o => o.OrderId == orderId);
            if (order == null) return;

            var line = order.LineItems.FirstOrDefault(li => li.SkuId == skuId && !li.IsFullyPicked);
            if (line == null)
            {
                Debug.LogWarning($"[OrderService] Pallet pick delivered {cases} cs of {skuId} for order " +
                                 $"{orderId}, but no unfilled line wants that SKU — not credited.");
                return;
            }

            // Clamped: a pallet carrying more than the line still needs must not push QuantityPicked
            // past QuantityNeeded, which would make TotalUnitsRemaining negative and bill the customer
            // for cases they never ordered.
            line.QuantityPicked = Mathf.Min(line.QuantityNeeded, line.QuantityPicked + cases);

            if (order.IsFullyPicked)
            {
                MarkOrderFulfilled(orderId);
                order.Status = OrderData.OrderStatus.Staged;
                Debug.Log($"[OrderService] Bulk order {orderId} ({order.CustomerName}) complete — staged.");
            }
            else if (order.Status == OrderData.OrderStatus.Pending)
            {
                order.Status = OrderData.OrderStatus.PartiallyPicked;
            }
        }

        /// <summary>Releases a batch of still-Open orders — must all belong to the same customer —
        /// to a specific staging lane: stamps AssignedDoorNumber/AssignedLane on each and flips each
        /// order's WorkTask from Open to Available so Order Selectors can start claiming them. Fails
        /// atomically (no partial changes) if any order isn't actually Open, the batch spans more
        /// than one customer, or the lane is already owned by a different customer.</summary>
        /// <summary>Releases a batch to a whole STAGE (a door's set of staging lanes) rather than to
        /// one named lane — what the Work Queue panel now offers as "Stage 1", "Stage 2"… Picks the
        /// first lane of that Stage with room as the starting point; if it later fills, the selector
        /// overflows into the next lane of the same Stage on its own
        /// (InventoryService.TryFindStagingLaneForPallets), so this choice is a starting point, not a
        /// commitment. That overflow is decided per ORDER, never per pallet — one order's pallets all
        /// land in the lane recorded on OrderData.AssignedLane.</summary>
        public bool ReleaseOrdersToStage(List<string> orderIds, int doorNumber)
        {
            ServiceLocator.TryGet<InventoryService>(out var inv);

            // Re-check here, not just in the dropdown that offered this stage: the panel rebuilds on a
            // refresh tick, so a trailer can dock or a putaway can land in the gap between the player
            // seeing the list and clicking Submit. Refusing here is what actually prevents the double
            // assignment; hiding it in the UI is only the first line.
            // An inbound trailer at the door no longer closes it: TryResolveStartLane picks from LanesInStage, which already excludes
            // any lane holding received pallets AND the lanes a docked inbound trailer will fill. It fails only if nothing is left.
            string releasingCustomer = orderIds != null && orderIds.Count > 0 ? _activeOrders.FirstOrDefault(o => o.OrderId == orderIds[0])?.CustomerId : null;
            if (!StagingLaneAssignmentService.TryResolveStartLane(this, inv, doorNumber, out string startLane, releasingCustomer))
            {
                Debug.LogWarning($"[OrderService] Stage {doorNumber} has no pickable staging lane — release refused.");
                return false;
            }
            return ReleaseOrdersToLane(orderIds, doorNumber, startLane);
        }

        /// <summary>One customer's share of a release, and where it goes. <see cref="DoorNumber"/> /
        /// <see cref="Lane"/> are the staging lane (possibly at a door other than the dock door);
        /// <see cref="Waiting"/> means no lane was free, so the work is released but held Open.</summary>
        public class StageRelease
        {
            public string CustomerId;
            public string CustomerName;
            public List<string> OrderIds;
            public int DockDoor;      // door whose trailer carries these orders (appointment door), 0 if unscheduled
            public int DoorNumber;    // staging door
            public string Lane;       // staging lane at DoorNumber; null when Waiting
            public bool Waiting;      // no lane free right now
            public List<(int door, string lane)> Lanes = new List<(int door, string lane)>(); // every lane chosen (DoorNumber/Lane = the first)
        }

        /// <summary>
        /// Works out where each customer in a selection would stage, WITHOUT changing anything — so the
        /// panel can show the plan before the player commits and then commit that same plan (see
        /// ReleaseOrdersToStages). One algorithm for both, so a preview can't drift from the commit.
        ///
        /// Each customer's orders share ONE lane: the first completely empty lane found searching outward
        /// from the dock door the orders' trailer is booked at (see
        /// StagingLaneAssignmentService.TryFindLaneForOrder). Customers in the same batch are planned in
        /// selection order and never given the same lane, nor a door another customer in the batch holds.
        /// If no lane is free the customer is planned as <see cref="StageRelease.Waiting"/> rather than
        /// failing — the release still happens and the lane is assigned when one opens.
        /// </summary>
        public bool TryPlanStageSpread(List<string> orderIds, out List<StageRelease> plan, out string failReason)
        {
            plan = new List<StageRelease>();
            failReason = null;
            if (orderIds == null || orderIds.Count == 0) { failReason = "nothing selected"; return false; }

            ServiceLocator.TryGet<InventoryService>(out var inv);
            ServiceLocator.TryGet<DockScheduleService>(out var schedule);

            // Group by customer (and dock door), preserving the order they were selected in.
            var groups = new List<StageRelease>();
            foreach (var id in orderIds)
            {
                var order = _activeOrders.FirstOrDefault(o => o.OrderId == id);
                if (order == null) { failReason = $"order {id} no longer exists"; plan = null; return false; }

                int dock = schedule?.FindForOrder(id)?.DoorNumber ?? 0;
                // No appointment, no dock door: an order is never released onto a door it merely stages at.
                if (dock <= 0) { failReason = $"order {order.OrderNumber ?? order.OrderId} has no dock appointment - schedule it first"; plan = null; return false; }
                // One stage plan per ORDER (= per appointment): two appointments of one customer never share a plan or lanes.
                StageRelease group = null;
                if (group == null)
                {
                    group = new StageRelease
                    {
                        CustomerId = order.CustomerId,
                        CustomerName = order.CustomerName,
                        OrderIds = new List<string>(),
                        DockDoor = dock
                    };
                    groups.Add(group);
                }
                group.OrderIds.Add(id);
            }

            var plannedLanes = new HashSet<(int door, string lane)>();
            var plannedDoorOwners = new Dictionary<int, string>();

            foreach (var group in groups)
            {
                int groupPallets = group.OrderIds.Sum(id => PalletsNeeded(_activeOrders.FirstOrDefault(o => o.OrderId == id)));
                if (StagingLaneAssignmentService.TryFindLanesForOrder(this, inv, group.DockDoor, group.CustomerId,
                        groupPallets, plannedLanes, plannedDoorOwners, out var found))
                {
                    group.Lanes = found;
                    group.DoorNumber = found[0].door;
                    group.Lane = found[0].lane;
                    foreach (var (d, l) in found)
                    {
                        plannedLanes.Add((d, l));
                        plannedDoorOwners[d] = group.CustomerId;
                    }
                }
                else
                {
                    group.Waiting = true;
                }
                plan.Add(group);
            }
            return true;
        }

        /// <summary>
        /// Releases a selection spanning any number of customers in one action, each to the lane the plan
        /// chose (see TryPlanStageSpread). All planning happens before anything is touched. A customer
        /// with no free lane is released WAITING (tasks Open, warning raised once) rather than refused.
        /// <paramref name="waitingForLane"/> is true if ANY customer in the batch had to wait.
        /// </summary>
        public bool ReleaseOrdersToStages(List<string> orderIds, out string failReason)
            => ReleaseOrdersToStages(orderIds, out failReason, out _, out _);

        public bool ReleaseOrdersToStages(List<string> orderIds, out string failReason, out bool waitingForLane)
            => ReleaseOrdersToStages(orderIds, out failReason, out waitingForLane, out _);

        /// <summary>
        /// Same as above, and also reports <paramref name="capacityNote"/>: non-null when the lanes that
        /// were free could not hold everything, so only part of the work was released and the rest is
        /// held Open until room opens up ("Releasing 20 of 25 pallet picks ... Free up some space!").
        /// </summary>
        public bool ReleaseOrdersToStages(List<string> orderIds, out string failReason, out bool waitingForLane, out string capacityNote)
        {
            waitingForLane = false;
            capacityNote = null;
            if (!TryPlanStageSpread(orderIds, out var plan, out failReason)) return false;

            var notes = new List<string>();
            foreach (var group in plan)
            {
                string note = null;
                bool ok = group.Waiting
                    ? ReleaseOrdersWaitingForLane(group.OrderIds, group.DockDoor)
                    : ReleaseOrdersToLanes(group.OrderIds, group.Lanes, group.DockDoor, out note);
                if (ok)
                {
                    if (group.Waiting)
                    {
                        waitingForLane = true;
                        UIToast.Show("No open lanes - released orders can't be assigned until one opens.");
                        SystemsLogWindow.LogWarning($"{group.CustomerName}: no open lanes; tasks can't be assigned until one opens.");
                    }
                    else if (note != null)
                    {
                        notes.Add(note);
                        UIToast.Show(note);
                        SystemsLogWindow.LogWarning(note);
                    }
                    continue;
                }

                failReason = $"{group.CustomerName} could not be released";
                Debug.LogWarning($"[OrderService] Release aborted partway: {failReason}. " +
                                 $"{plan.IndexOf(group)} of {plan.Count} customer(s) were already released.");
                return false;
            }

            if (notes.Count > 0) capacityNote = string.Join("  ", notes);
            Debug.Log($"[OrderService] Released {orderIds.Count} order(s) across {plan.Count} customer(s): " +
                      string.Join(", ", plan.Select(g => g.Waiting ? $"{g.CustomerName} -> (waiting for lane)"
                                                                    : $"{g.CustomerName} -> {string.Join("+", g.Lanes.Select(l => $"{l.door}{l.lane}"))}")));
            return true;
        }

        /// <summary>
        /// The moment an order stops being a placeholder and becomes real: mints its player-facing
        /// OrderNumber (unless it already has one — see remarks), cancels its placeholder task, and
        /// breaks it into the individually-trackable PalletPick/OrderSelect tasks a Reach Truck or
        /// Order Selector can claim, reserving each pallet's source right now (see
        /// FileReleasedOrderTasks).
        /// </summary>
        /// <remarks>
        /// An order can arrive here already carrying an OrderNumber: ReconcileStagedOrdersAgainstScene
        /// resets a Staged/Loading order whose staged pallets didn't survive a save back to Pending
        /// and unreleased, re-filing a fresh placeholder task — but a number once minted is the
        /// order's identity from then on, so that path deliberately leaves OrderNumber alone. This is
        /// what "release it again" actually re-releases, so the number must not change.
        /// </remarks>
        public bool ReleaseOrdersToLane(List<string> orderIds, int doorNumber, string lane, int dockDoor = 0)
        {
            if (string.IsNullOrEmpty(lane)) return false;
            return ReleaseOrdersToLanes(orderIds, new List<(int door, string lane)> { (doorNumber, lane) }, dockDoor, out _);
        }

        /// <summary>
        /// Releases a batch (one customer) to the floor and spreads its work over the given lanes, as far
        /// as their room goes. Everything the batch owes is filed, but only what FITS is made claimable:
        /// the rest stays Open ("held") until a lane has room (see <see cref="AssignWaitingLanes"/> and
        /// the Work Queue's "Release Orders to Floor"). <paramref name="capacityNote"/> says so when
        /// something had to be held back.
        /// </summary>
        public bool ReleaseOrdersToLanes(List<string> orderIds, IList<(int door, string lane)> lanes, int dockDoor, out string capacityNote)
        {
            capacityNote = null;
            if (_workQueue == null || orderIds == null || orderIds.Count == 0 || lanes == null || lanes.Count == 0) return false;

            // Every order must still have only its placeholder task(s) live and Open - release
            // replaces exactly those with the real, individually-trackable ones (see
            // FileReleasedOrderTasks). An order with anything Available/Assigned/etc. has already
            // been released once; releasing it again would double its work.
            var pairs = new List<(OrderData order, List<WorkTask> placeholders)>();
            foreach (var id in orderIds)
            {
                var order = _activeOrders.FirstOrDefault(o => o.OrderId == id);
                if (order == null) return false;

                var placeholders = LiveTasksForOrder(id).ToList();
                // All-or-nothing per order: ReleasedToFloor also rules out an order released with no
                // lane, whose (Open) tasks are real work, not placeholders.
                if (order.ReleasedToFloor) return false;
                if (placeholders.Count == 0 || !placeholders.All(IsReleasablePlaceholder)) return false;
                pairs.Add((order, placeholders));
            }

            string customerId = pairs[0].order.CustomerId;
            if (pairs.Any(p => p.order.CustomerId != customerId)) return false;
            // Exclusivity is per LANE (Tad, 2026-10-25), and the lanes passed in were chosen by the lane planner with that rule (empty lanes
            // first, a lane shared with another customer only as a last resort). A door-wide "no other customer at this door" check here
            // would refuse exactly the lanes the planner is allowed to pick.

            // No appointment door, no release: the lane's door is never used as the dock door.
            if (dockDoor <= 0 && pairs.Any(p => p.order.AssignedDoorNumber <= 0)) return false;

            foreach (var (order, placeholders) in pairs)
            {
                RetirePlaceholders(placeholders);

                // AssignedDoorNumber is the DOCK door (whose trailer carries the order); the lanes may be at
                // other doors. AssignedLane/StagingDoorNumber are stamped by AllocateHeldWork when the first
                // task actually lands in a lane.
                if (dockDoor > 0) order.AssignedDoorNumber = dockDoor;
                order.StagingDoorNumber = 0;
                order.AssignedLane = null;
                order.OverflowLanes.Clear();
                order.ReleasedToFloor = true;
                if (string.IsNullOrEmpty(order.OrderNumber)) order.OrderNumber = GenerateOrderNumber(order);
                FileReleasedOrderTasks(order, 0, null);
            }

            var orders = pairs.Select(p => p.order).ToList();
            AllocateHeldWork(orders, lanes, out int pickReleased, out int pickHeld, out bool caseHeld);
            capacityNote = BuildCapacityNote(orders, pickReleased, pickHeld, caseHeld);

            Debug.Log($"[OrderService] Released {pairs.Count} order(s) for {customerId} to {string.Join("+", lanes.Select(l => $"{l.door}{l.lane}"))}" +
                      (dockDoor > 0 ? $" (dock door {dockDoor})" : "") + ": " +
                      string.Join(", ", pairs.Select(p => p.order.OrderNumber)) +
                      (capacityNote != null ? $" - {capacityNote}" : ""));
            return true;
        }

        private static string BuildCapacityNote(IList<OrderData> orders, int pickReleased, int pickHeld, bool caseHeld)
        {
            if (pickHeld <= 0 && !caseHeld) return null;
            string who = orders.Count > 0 ? orders[0].CustomerName : "the order";
            if (pickHeld > 0)
                return $"Releasing {pickReleased} of {pickReleased + pickHeld} pallet picks for {who} due to space limitation in lanes." +
                       (caseHeld ? " The case pick is held too." : "") + " Free up some space!";
            return $"{who}'s case pick is held - no lane has room for its pallets. Free up some space!";
        }

        /// <summary>
        /// The core of a release: walks the given lanes and makes as much of each order's HELD work
        /// claimable as the lanes have room for. A pallet pick takes one position (tier) in its lane; the
        /// case pick takes the pallets its loose cases will build into, in the order's PRIMARY lane (the
        /// first lane that receives anything), which is why that much room is set aside there before the
        /// pallet picks fill the rest. Lanes that receive work after the first become overflow lanes.
        /// Returns how many tasks were released; the rest is reported through the out parameters.
        /// </summary>
        public int AllocateHeldWork(IList<OrderData> orders, IList<(int door, string lane)> lanes,
                                    out int pickReleased, out int pickHeld, out bool caseHeld)
        {
            pickReleased = 0;
            pickHeld = 0;
            caseHeld = false;
            int tasksReleased = 0;

            var room = new Dictionary<(int door, string lane), int>();
            foreach (var l in lanes)
                if (!room.ContainsKey(l)) room[l] = FreeRoom(l.door, l.lane);

            foreach (var order in orders)
            {
                if (order == null) continue;
                var held = HeldTasks(order).ToList();
                var picks = held.Where(t => t.Type == WorkTaskType.PalletPick).ToList();
                // PLANNED orders have one case-pick task per pallet, and each needs one lane tier like a pallet pick does.
                var plannedSelects = order.UsesPalletPlan
                    ? held.Where(t => t.Type == WorkTaskType.OrderSelect && t.HasPlan).OrderBy(t => t.PlanNumber).ToList()
                    : new List<WorkTask>();
                var select = order.UsesPalletPlan ? null : held.FirstOrDefault(t => t.Type == WorkTaskType.OrderSelect);
                int loose = LoosePalletsNeeded(order);

                foreach (var l in lanes)
                {
                    if (picks.Count == 0 && select == null && plannedSelects.Count == 0) break;
                    if (!room.TryGetValue(l, out int r) || r <= 0) continue;

                    bool hasPrimary = !string.IsNullOrEmpty(order.AssignedLane);
                    bool isPrimary = hasPrimary && order.EffectiveStagingDoor == l.door && order.AssignedLane == l.lane;
                    bool becomesPrimary = !hasPrimary;

                    // The first lane an order uses is where its case pick stages. If that pick is still
                    // waiting and this lane can't take it, let a roomier lane become the primary instead.
                    if (select != null && becomesPrimary && r < loose) continue;

                    int used = 0;
                    if (select != null && (isPrimary || becomesPrimary) && r >= loose)
                    {
                        select.Status = WorkTaskStatus.Available;
                        select = null;
                        r -= loose;
                        used += loose;
                        tasksReleased++;
                    }

                    // Planned case-pick pallets first (they take longest), one tier each.
                    int takeSel = Mathf.Min(r, plannedSelects.Count);
                    for (int i = 0; i < takeSel; i++) plannedSelects[i].Status = WorkTaskStatus.Available;
                    if (takeSel > 0) plannedSelects.RemoveRange(0, takeSel);
                    r -= takeSel;
                    used += takeSel;
                    tasksReleased += takeSel;

                    int n = Mathf.Min(r, picks.Count);
                    string address = $"{l.door}{l.lane}";
                    for (int i = 0; i < n; i++)
                    {
                        picks[i].AssignToLocation(address);
                        picks[i].Status = WorkTaskStatus.Available;
                    }
                    if (n > 0) picks.RemoveRange(0, n);
                    r -= n;
                    used += n;
                    pickReleased += n;
                    tasksReleased += n;

                    if (used > 0)
                    {
                        if (becomesPrimary)
                        {
                            order.StagingDoorNumber = l.door;
                            order.AssignedLane = l.lane;
                            // The dock door comes ONLY from the order's appointment, never from where it stages.
                        }
                        else if (!isPrimary)
                        {
                            order.AddOverflowLane(l.door, l.lane);
                        }
                    }
                    room[l] = r;
                }

                pickHeld += picks.Count;
                if (select != null || plannedSelects.Count > 0) caseHeld = true;
            }
            return tasksReleased;
        }

        /// <summary>The player picked a lane for held work in the Work Queue: release as much of it as that
        /// lane has room for. <paramref name="note"/> is set when some work still had to be held back.</summary>
        public int ReleaseHeldWorkToLane(IList<OrderData> orders, int door, string lane, out string note)
        {
            int released = AllocateHeldWork(orders, new List<(int door, string lane)> { (door, lane) },
                                            out int pr, out int ph, out bool ch);
            note = BuildCapacityNote(orders, pr, ph, ch);
            return released;
        }

        /// <summary>
        /// Releases a batch to the floor with NO lane yet: no staging lane was free. The placeholder is
        /// replaced by the real PalletPick/OrderSelect tasks (so the work exists and is visible) but
        /// they stay Open — unclaimable — and the order is marked ReleasedToFloor with AssignedLane
        /// null. <see cref="AssignWaitingLanes"/> finishes the job when a lane opens up.
        /// </summary>
        public bool ReleaseOrdersWaitingForLane(List<string> orderIds, int dockDoor)
        {
            if (_workQueue == null || orderIds == null || orderIds.Count == 0) return false;

            var pairs = new List<(OrderData order, List<WorkTask> placeholders)>();
            foreach (var id in orderIds)
            {
                var order = _activeOrders.FirstOrDefault(o => o.OrderId == id);
                if (order == null || order.ReleasedToFloor) return false;
                var placeholders = LiveTasksForOrder(id).ToList();
                if (placeholders.Count == 0 || !placeholders.All(IsReleasablePlaceholder)) return false;
                pairs.Add((order, placeholders));
            }

            if (dockDoor <= 0 && pairs.Any(p => p.order.AssignedDoorNumber <= 0)) return false;   // no appointment door, no release

            foreach (var (order, placeholders) in pairs)
            {
                RetirePlaceholders(placeholders);
                if (dockDoor > 0) order.AssignedDoorNumber = dockDoor;
                order.StagingDoorNumber = 0;
                order.AssignedLane = null;
                order.ReleasedToFloor = true;
                if (string.IsNullOrEmpty(order.OrderNumber)) order.OrderNumber = GenerateOrderNumber(order);
                FileReleasedOrderTasks(order, 0, null);
            }

            Debug.LogWarning($"[OrderService] Released {pairs.Count} order(s) with NO lane available — tasks stay Open " +
                             $"until a staging lane frees up: {string.Join(", ", pairs.Select(p => p.order.OrderNumber))}");
            return true;
        }

        /// <summary>Gives a released-but-laneless batch its lane and makes its work claimable: sets the
        /// staging door + lane, points every live PalletPick at the lane, and flips Open tasks to
        /// Available. Used by the periodic retry and by the player's manual lane choice.</summary>
        public void AssignLaneToOrders(IEnumerable<OrderData> orders, int stagingDoor, string lane)
        {
            foreach (var order in orders)
            {
                if (order == null) continue;
                // The dock door comes ONLY from the order's appointment, never from where it stages.
                order.StagingDoorNumber = stagingDoor;
                order.AssignedLane = lane;
                foreach (var t in LiveTasksForOrder(order.OrderId))
                {
                    // Only still-unclaimed work is redirected: a task someone has already Assigned is
                    // mid-flight toward the old lane and keeps its destination.
                    if (t.Status != WorkTaskStatus.Open && t.Status != WorkTaskStatus.Available) continue;
                    if (t.Type == WorkTaskType.PalletPick) t.AssignToLocation($"{stagingDoor}{lane}");
                    if (t.Status == WorkTaskStatus.Open && !t.IsScratch) t.Status = WorkTaskStatus.Available;   // a scratch waits for stock, not a lane
                }
            }
        }

        private int _waitingLaneTick;
        private readonly Dictionary<string, int> _phantomStagedTicks = new();

        /// <summary>A STAGED order with no pallet of its own anywhere (floor, forks, trailer) and no live task can never
        /// load or finish: the Work Queue kept showing "Staged" for a lane with nothing in it (2026-10-18, OG2120). The
        /// load-time reconcile only ran on a save load; run it for such orders at runtime too, after a short grace
        /// (a few ticks) so a pallet in the middle of being swapped between carriers isn't mistaken for missing.</summary>
        private void HealPhantomStagedOrders()
        {
            var havePallets = new HashSet<string>();
            foreach (var p in Object.FindObjectsByType<OutboundPalletBuilder>(FindObjectsInactive.Include))
                if (p != null && !string.IsNullOrEmpty(p.OrderId)) havePallets.Add(p.OrderId);

            var phantom = new List<string>();
            var seen = new HashSet<string>();
            foreach (var o in _activeOrders)
            {
                if (o == null || o.Status != OrderData.OrderStatus.Staged) continue;
                seen.Add(o.OrderId);
                if (havePallets.Contains(o.OrderId) || LiveTasksForOrder(o.OrderId).Any()) { _phantomStagedTicks.Remove(o.OrderId); continue; }
                _phantomStagedTicks.TryGetValue(o.OrderId, out int n);
                _phantomStagedTicks[o.OrderId] = ++n;
                if (n >= 3) phantom.Add(o.OrderId);
            }
            foreach (var k in _phantomStagedTicks.Keys.Where(k => !seen.Contains(k)).ToList()) _phantomStagedTicks.Remove(k);

            if (phantom.Count == 0) return;
            foreach (var id in phantom) _phantomStagedTicks.Remove(id);
            ReconcileStagedOrdersAgainstScene(phantom);
        }

        /// <summary>A docked outbound trailer whose cargo is ALL shipped (and which holds something) is cleared to leave, whatever door number its
        /// orders carry. An order's dock door can disagree with the door its trailer is really at (the appointment moved), so the release by
        /// "orders at this door" never reached the truck and the driver sat there with nothing left to do (block 14).</summary>
        private void ReleaseFullyShippedTrucks()
        {
            foreach (var truck in TruckController.ActiveTrucks())
            {
                if (truck == null || !truck.IsOutbound || truck.DockedAt == null || truck.LoadContainer == null) continue;
                var pallets = truck.LoadContainer.GetComponentsInChildren<OutboundPalletBuilder>(true);
                if (pallets.Length == 0) continue;
                bool allShipped = true;
                foreach (var p in pallets) if (p != null && p.Stage != OutboundPalletBuilder.PalletStage.Shipped) { allShipped = false; break; }
                if (!allShipped) continue;
                int door = truck.DockedAt.DoorNumber;
                // Judged on THIS trailer's appointment only (Tad, 2026-10-31), so another order at the same door cannot hold it.
                var appt = !string.IsNullOrEmpty(truck.OutboundAppointmentId) && ServiceLocator.TryGet(out DockScheduleService sched) && sched != null
                    ? sched.FindById(truck.OutboundAppointmentId) : null;
                bool openOrderHere = appt != null && _activeOrders.Any(o => o != null && appt.OrderIds.Contains(o.OrderId) &&
                    (o.Status == OrderData.OrderStatus.Loading || o.Status == OrderData.OrderStatus.Loaded ||
                     pallets.Any(p => p != null && p.OrderId == o.OrderId)));
                if (openOrderHere) continue;
                truck.CompleteLoad();
                Debug.Log($"[OrderService] Door {door}'s trailer cleared to depart - everything aboard is shipped.");
            }
        }

        /// <summary>Safety net for outbound pallets left hanging in mid-air in a lane (a stack whose lower pallet was removed, or a
        /// drop measured against a pallet that has since gone): a floor-standing outbound pallet with nothing under it is lowered
        /// onto the lane surface or onto whatever is actually beneath it.</summary>
        private void SettleFloatingOutboundPallets()
        {
            const float LaneSurface = 1.15f, Tolerance = 0.12f;
            // Every pallet standing in a lane, outbound freight AND received stock (block 1023, 2026-10-31: 700+ FLOATING incidents were
            // received "Pallet_x_Slot_Tier" pallets hanging 0.7-1.5 m up once whatever they stood on was picked away).
            var grid = SceneLookup.Grid;
            var all = new List<GameObject>();
            var seen = new HashSet<GameObject>();
            foreach (var o in SceneRegistry<OutboundPalletBuilder>.Active()) if (o != null && seen.Add(o.gameObject)) all.Add(o.gameObject);
            foreach (var l in SceneRegistry<PalletMasterLink>.Active()) if (l != null && seen.Add(l.gameObject)) all.Add(l.gameObject);
            // Unrecorded pallets (a bare CHEP, a pallet whose record is gone) still hold up whatever stands on them. Without them as
            // supports the pallet above was "settled" down into them (block 1024 overlaps).
            foreach (var d in SceneRegistry<PalletData>.Active()) if (d != null && seen.Add(d.gameObject)) all.Add(d.gameObject);
            if (all.Count == 0) return;

            // Each pallet's bounds and "on a machine" flag are gathered ONCE. This used to re-collect every renderer of
            // both pallets for every pair (~220 renderers a pallet, every pallet against every pallet): 80-100 ms every
            // third game minute with 65 pallets (busy-shift profile, 2026-12-17). Same test, same order, same result.
            int n = all.Count;
            var bounds = new Bounds[n];
            var hasBounds = new bool[n];
            var onMachine = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var g = all[i];
                if (g == null) continue;
                onMachine[i] = g.GetComponentInParent<MHEOperatorSlot>() != null;
                var rs = g.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                bounds[i] = bb; hasBounds[i] = true;
            }

            for (int i = 0; i < n; i++)
            {
                var p = all[i];
                if (p == null || !hasBounds[i] || !OutboundPalletBuilder.IsOnFloorTransform(p.transform)) continue;
                if (onMachine[i] || p.GetComponentInParent<TruckController>() != null) continue;
                if (grid == null || !LaneNamingService.TryGetSlot(grid.WorldToCell(p.transform.position), out _)) continue;   // lane cells only: racks hold pallets high on purpose
                var b = bounds[i];
                if (b.min.y < LaneSurface + 0.3f || b.min.y > LaneSurface + 6f) continue;   // on the floor, or not a lane pallet at all

                // Highest top of any other pallet overlapping this one in plan and sitting below it.
                float support = LaneSurface;
                for (int j = 0; j < n; j++)
                {
                    if (j == i || !hasBounds[j] || onMachine[j]) continue;
                    var q = all[j];
                    if (q == null) continue;
                    var qb = bounds[j];
                    if (qb.max.x < b.min.x + 0.2f || qb.min.x > b.max.x - 0.2f || qb.max.z < b.min.z + 0.2f || qb.min.z > b.max.z - 0.2f) continue;
                    if (qb.min.y >= b.min.y - 0.05f) continue;   // not beneath this pallet
                    // Its real top (a pallet whose cases haven't drawn yet still stands its product's height), never lower.
                    float qTop = Mathf.Max(qb.max.y, GameCore.Labor.TrailerOffloadController.MeasureTopY(q));
                    if (qTop > support) support = qTop;
                }
                float drop = b.min.y - (support + 0.02f);
                if (drop > Tolerance)
                {
                    p.transform.position += Vector3.down * drop;
                    bounds[i].center += Vector3.down * drop;   // later pallets in this pass see where it landed, as before
                    Debug.LogWarning($"[OrderService] Settled a floating lane pallet down {drop:0.00} m (it had nothing under it).");
                }
            }
        }

        private readonly Dictionary<string, int> _recoverySelectTick = new Dictionary<string, int>();

        /// <summary>A released order whose selectors all finished while stock was missing (FileScratchSelect only logs "cut from the
        /// order") would otherwise sit with no live task even after the stock arrives, and ship without those cases (Tad,
        /// 2026-10-31: Sneaky Pete's OG4604 - 376 cases "cut", stock on hand again, no work queue entries). Once stock exists for
        /// the owed cases again, file one more selector trip (plan orders included; the new task carries no plan, so it picks the
        /// remaining cases generally). At most once per 5 ticks (15 game minutes) per order, so a pick face that never gets
        /// stocked cannot churn tasks.</summary>
        private void RefileSelectForRestockedCases()
        {
            if (_workQueue == null || _inventoryService == null) return;
            foreach (var order in _activeOrders.ToList())
            {
                if (order == null || !order.ReleasedToFloor || order.CancelledCases > 0 || string.IsNullOrEmpty(order.AssignedLane)) continue;
                if (order.Status == OrderData.OrderStatus.Shipped || order.Status == OrderData.OrderStatus.Cancelled) continue;
                if (order.ReturnsMode) continue;
                if (LiveTasksForOrder(order.OrderId).Any(t => t.Type == WorkTaskType.OrderSelect)) continue;
                if (_recoverySelectTick.TryGetValue(order.OrderId, out int last) && _waitingLaneTick - last < 5) continue;

                int remaining = 0;
                bool stockExists = false;
                foreach (var li in order.LineItems)
                {
                    int want = SelectableRemaining(order, li);
                    if (want <= 0) continue;
                    if (OrderPickPath.ChooseSlot(li.SkuId, want, out _) != null) { remaining += want; stockExists = true; }
                }
                if (remaining <= 0 || !stockExists) continue;

                var st = _workQueue.CreateTask(WorkTaskType.OrderSelect, EmployeeRole.OrderSelector, palletId: null,
                    description: $"Continue selecting {remaining} loose case(s) for {order.CustomerName}",
                    area: DominantArea(order), orderId: order.OrderId);
                if (st == null) continue;
                st.Status = WorkTaskStatus.Available;
                // Marked Loaded by a loader pass that ran while these cases had no stock: picking again, so it cannot close out meanwhile.
                if (order.Status == OrderData.OrderStatus.Loaded) order.Status = OrderData.OrderStatus.PartiallyPicked;
                _recoverySelectTick[order.OrderId] = _waitingLaneTick;
                Debug.LogWarning($"[OrderService] Order {order.OrderNumber}: stock is back for {remaining} case(s) that were cut - filed another selector trip.");
            }
        }

        // Orders whose whole-pallet need exceeded their live pallet picks on the previous tick (orderId:skuId -> missing pallets).
        private readonly Dictionary<string, int> _pickShortfallSeen = new Dictionary<string, int>();

        /// <summary>A released order that needs N whole pallets of a SKU must always have N pallet picks (done or live).
        /// A pick can be cancelled out from under it (two picks bound to the same source pallet, a stale-lane sweep, ...), and
        /// when that happens the missing pallet silently turns into "case picks" that no task exists to do, so the order ships a
        /// whole pallet short (Tad, 2026-10-31: OG5608 canned peaches, 48 cs to a pallet, always one pallet light). Seen on two
        /// consecutive ticks (so a pick that is mid-completion is never double-filed), a replacement pick is filed.</summary>
        private void RefilePalletPickShortfalls()
        {
            if (_workQueue == null || _inventoryService == null) return;
            var seenNow = new HashSet<string>();
            foreach (var order in _activeOrders.ToList())
            {
                if (order == null || !order.ReleasedToFloor || order.CancelledCases > 0 || string.IsNullOrEmpty(order.AssignedLane)) continue;
                if (order.Status == OrderData.OrderStatus.Shipped || order.Status == OrderData.OrderStatus.Cancelled) continue;
                var live = LiveTasksForOrder(order.OrderId).ToList();
                if (live.Any(t => t.Type == WorkTaskType.OrderSelect)) continue;   // a selector still owns the loose cases

                foreach (var li in order.LineItems)
                {
                    int full = FullPalletCases(li.SkuId);
                    if (full <= 0) continue;
                    int unfilled = li.QuantityRemaining - OutstandingPalletPickCases(order.OrderId, li.SkuId);
                    int missing = unfilled / full;
                    if (missing <= 0) continue;

                    string key = order.OrderId + ":" + li.SkuId;
                    seenNow.Add(key);
                    if (!_pickShortfallSeen.TryGetValue(key, out int before) || before != missing) continue;   // wait one more tick

                    var area = _inventoryService.GetSkuData(li.SkuId)?.StorageArea ?? PalletData.AreaCategory.Grocery;
                    string toLocation = $"{order.EffectiveStagingDoor}{order.AssignedLane}";
                    for (int i = 0; i < missing; i++)
                    {
                        string sourcePalletId = null, sourceAddress = null;
                        if (ReplenishmentService.TryFindStagedPalletAwaitingPutaway(_workQueue, _inventoryService, li.SkuId, out string stagedId, out string stagedFrom))
                        {
                            _workQueue.CancelTasksForPallet(stagedId);
                            sourcePalletId = stagedId; sourceAddress = stagedFrom;
                        }
                        else if (ReplenishmentService.TryFindOldestPalletAnywhere(_inventoryService, li.SkuId, out var reserve))
                        {
                            reserve.Reserve();
                            sourcePalletId = reserve.PalletId; sourceAddress = reserve.Address;
                        }
                        var pt = _workQueue.CreateTask(WorkTaskType.PalletPick, EmployeeRole.ReachTruckOperator, palletId: sourcePalletId,
                            description: $"Pallet pick — {full} cs of {li.SkuId} for {order.CustomerName}", fromLocation: sourceAddress, toLocation: toLocation,
                            area: area, priority: PalletPickPriority, orderId: order.OrderId, skuId: li.SkuId);
                        if (pt != null) pt.Status = sourcePalletId != null ? WorkTaskStatus.Available : WorkTaskStatus.Open;
                    }
                    Debug.LogWarning($"[OrderService] Order {order.OrderNumber}: {missing} pallet pick(s) of {li.SkuId} had been lost (cancelled) while the order still needed them - filed replacement(s).");
                    seenNow.Remove(key);
                }
            }
            // Remember this tick's shortfalls for the next one; forget anything that has resolved.
            var remembered = new Dictionary<string, int>();
            foreach (var order in _activeOrders)
                foreach (var li in order.LineItems)
                {
                    string key = order.OrderId + ":" + li.SkuId;
                    if (!seenNow.Contains(key)) continue;
                    int full = FullPalletCases(li.SkuId);
                    if (full > 0) remembered[key] = (li.QuantityRemaining - OutstandingPalletPickCases(order.OrderId, li.SkuId)) / full;
                }
            _pickShortfallSeen.Clear();
            foreach (var kv in remembered) _pickShortfallSeen[kv.Key] = kv.Value;
        }

        /// <summary>An order whose every case is already picked owes no more pallet picks. A leftover unclaimed one (a duplicate filed for a pallet
        /// that was already moved) kept "Still to pick: 1" on a fully loaded truck and blocked close-out (OG8851, 2026-11-04), so drop it.
        /// Claimed (Assigned) picks are left to finish.</summary>
        private void CancelStalePalletPicks()
        {
            if (_workQueue == null) return;
            foreach (var order in _activeOrders)
            {
                if (order == null || !order.IsFullyPicked) continue;
                foreach (var t in LiveTasksForOrder(order.OrderId).ToList())
                {
                    if (t.Type != WorkTaskType.PalletPick) continue;
                    if (t.Status != WorkTaskStatus.Open && t.Status != WorkTaskStatus.Available) continue;
                    if (!string.IsNullOrEmpty(t.FromLocation) && LocationRegistry.TryGet(t.FromLocation, out var src) && src.Status == LocationStatus.Reserved)
                        src.Unreserve();
                    t.Status = WorkTaskStatus.Cancelled;
                    Debug.LogWarning($"[OrderService] Order {order.OrderNumber} is fully picked - cancelled a leftover pallet pick for {t.SkuId} (from {t.FromLocation}).");
                }
            }
        }

        // Every few in-game minutes; AssignWaitingLanes is a no-op (one LINQ pass) when nothing waits.
        private void OnMinuteForLanes(string eventId, GameCore.Events.Payloads.SimulationTimeData _)
        {
            if (++_waitingLaneTick % 3 != 0) return;
            AssignWaitingLanes();
            RefilePalletPickShortfalls();
            CancelStalePalletPicks();
            RefileSelectForRestockedCases();
            ReleaseFullyShippedTrucks();
            SettleFloatingOutboundPallets();
            AssignLanesToScratchPicks();
            PromoteScratches();
            HalEarlyCutPass();
            ServiceAwaitingRestock();
            ReclaimOrphanedFreight();
            HealPhantomStagedOrders();
            AdoptStrayStagedPallets();
            // Loaders call this when a pass ends, but an order can become closable later (its last pallet pick
            // lands, or turns out to be unfillable) with no loader pass left to notice. Re-check on the tick.
            AutoCloseLoadedOrders();
        }

        /// <summary>
        /// Outbound pallets standing in a staging lane whose ORDER no longer exists (shipped, cancelled or
        /// archived while they were still there) can never be loaded - and used to pull an order-less truck to
        /// the dock. Whole pallets (they still carry their SKU) are registered back into inventory and get a
        /// Putaway, exactly like a pallet cut by Cancel Remaining. Pallets mid-carry, loading or on a trailer are
        /// left alone.
        /// </summary>
        /// <summary>Cancels an order's still-unclaimed PalletPick / OrderSelect tasks, handing back any rack slot a
        /// PalletPick had reserved. Claimed (Assigned) work is left to finish; what it delivers for a gone order
        /// is returned to stock by <see cref="ReclaimOrphanedFreight"/>.</summary>
        private int CancelLeftoverTasks(string orderId)
        {
            int n = 0;
            foreach (var t in LiveTasksForOrder(orderId).ToList())
            {
                if (t.Status == WorkTaskStatus.Assigned) continue;
                if (t.Type != WorkTaskType.PalletPick && t.Type != WorkTaskType.OrderSelect) continue;
                if (t.Type == WorkTaskType.PalletPick && !string.IsNullOrEmpty(t.FromLocation)
                    && LocationRegistry.TryGet(t.FromLocation, out var reserved) && reserved.Status == LocationStatus.Reserved)
                    reserved.Unreserve();
                t.Status = WorkTaskStatus.Cancelled;
                t.AssignedToEmployeeGuid = null;
                n++;
            }
            return n;
        }

        /// <summary>Load tasks are keyed by LANE (FromLocation "1E", no OrderId), so cancelling an order's own tasks
        /// never touches them. Once no active order uses a lane any more, its still-unclaimed Load tasks are
        /// orphans: a dock stocker would claim them and drive off to load nothing (two such tasks were left
        /// behind by a shipped Cracker Barrel order in the 2026-10-17 soak test).</summary>
        private void CancelIdleLoadTasksForUnusedLanes()
        {
            if (_workQueue == null) return;
            ServiceLocator.TryGet<DockScheduleService>(out var sched);
            foreach (var t in _workQueue.Tasks.Where(t => t.Type == WorkTaskType.Load &&
                                                          (t.Status == WorkTaskStatus.Available || t.Status == WorkTaskStatus.Open)).ToList())
            {
                // A task tied to an appointment that no longer exists has no trailer to load onto, even when its lane is still
                // in use by another order (2026-11-01: such a task blocked OG6297's reopen at 1B).
                if (!string.IsNullOrEmpty(t.AppointmentId) && sched != null && sched.FindById(t.AppointmentId) == null)
                {
                    t.Status = WorkTaskStatus.Cancelled;
                    t.AssignedToEmployeeGuid = null;
                    Debug.LogWarning($"[OrderService] Cancelled Load task for lane {t.FromLocation}: its appointment no longer exists.");
                    continue;
                }
                string from = t.FromLocation ?? "";
                int i = 0;
                while (i < from.Length && char.IsDigit(from[i])) i++;
                if (i == 0 || i >= from.Length || !int.TryParse(from.Substring(0, i), out int door)) continue;
                string lane = from.Substring(i);
                int dash = lane.IndexOf('-');
                if (dash >= 0) lane = lane.Substring(0, dash);
                if (_activeOrders.Any(o => o.UsesLane(door, lane))) continue;
                t.Status = WorkTaskStatus.Cancelled;
                t.AssignedToEmployeeGuid = null;
                Debug.LogWarning($"[OrderService] Cancelled Load task for lane {door}{lane}: no active order uses that lane any more.");
            }
        }

        /// <summary>
        /// A staged pallet that stands in a lane its order does not use (block 21: one pallet of OG2705 sat in 1B, the neighbouring lane,
        /// while the order was staged in 1A). The loader only works the lanes an order owns, so the order stayed Staged for ever with
        /// its trailer waiting at the door. The lane the pallet really stands in becomes one of the order's overflow lanes, so a Load
        /// task is filed for it like any other.
        /// </summary>
        private void AdoptStrayStagedPallets()
        {
            if (_activeOrders.Count == 0) return;
            var live = new Dictionary<string, OrderData>();
            foreach (var o in _activeOrders)
                if (o != null && o.ReleasedToFloor &&
                    (o.Status == OrderData.OrderStatus.Staged || o.Status == OrderData.OrderStatus.PartiallyPicked ||
                     o.Status == OrderData.OrderStatus.Loading || o.Status == OrderData.OrderStatus.Loaded))
                    live[o.OrderId] = o;
            if (live.Count == 0) return;
            var grid = SceneLookup.Grid;
            if (grid == null) return;

            foreach (var p in SceneRegistry<OutboundPalletBuilder>.Active())
            {
                if (p == null || !p.IsOnFloor || p.Stage != OutboundPalletBuilder.PalletStage.Staged || string.IsNullOrEmpty(p.OrderId)) continue;
                if (!live.TryGetValue(p.OrderId, out var order)) continue;
                if (!LaneNamingService.TryGetSlot(grid.WorldToCell(p.transform.position), out var slot)) continue;
                if (order.UsesLane(slot.DoorNumber, slot.Lane)) continue;
                order.AddOverflowLane(slot.DoorNumber, slot.Lane);
                Debug.LogWarning($"[OrderService] Order {order.OrderNumber} has a staged pallet in lane {slot.DoorNumber}{slot.Lane}, which was not one of its lanes - added it so the loader collects it.");
            }
        }

        private void ReclaimOrphanedFreight()
        {
            if (_inventoryService == null) return;
            CancelIdleLoadTasksForUnusedLanes();
            var activeIds = new HashSet<string>(_activeOrders.Select(o => o.OrderId));

            // Tasks still pointing at an order that's gone (saves made before Archive cancelled them).
            if (_workQueue != null)
                foreach (var orphanId in _workQueue.Tasks.Where(t => !string.IsNullOrEmpty(t.OrderId) && !activeIds.Contains(t.OrderId)
                                                                   && t.Status != WorkTaskStatus.Complete && t.Status != WorkTaskStatus.Cancelled)
                                                         .Select(t => t.OrderId).Distinct().ToList())
                {
                    int n = CancelLeftoverTasks(orphanId);
                    if (n > 0) Debug.LogWarning($"[OrderService] Cancelled {n} leftover task(s) of order {orphanId}, which is no longer active.");
                }
            foreach (var pallet in SceneRegistry<OutboundPalletBuilder>.Active())
            {
                if (pallet == null || string.IsNullOrEmpty(pallet.OrderId) || activeIds.Contains(pallet.OrderId)) continue;
                if (!pallet.IsOnFloor) continue;   // on forks / in a trailer
                if (pallet.Stage != OutboundPalletBuilder.PalletStage.Staged) continue;
                if (OutboundPalletBuilder.LoadClaimed.Contains(pallet)) continue;   // a trailer load is mid-pickup on it

                // A CASE-PICKED pallet left behind (didn't fit / never loaded): its order didn't pay for it (ShipOrder bills
                // shipped pallets only), and the cases go back where they came from - a selector reverse-picks them into
                // their pick slots on a pallet jack (Tad, 2026-10-17).
                if (pallet.CaseCountsBySku.Count > 0)
                {
                    if (string.IsNullOrEmpty(pallet.ReturnId)) FileReturnTask(pallet);
                    continue;
                }

                var data = pallet.GetComponent<PalletData>();
                if (data == null || string.IsNullOrEmpty(data.ItemNumber) || data.CaseQuantity <= 0) continue;
                if (ReturnLanePalletToStock(pallet, data.ItemNumber, data.CaseQuantity))
                    Debug.LogWarning($"[OrderService] Freight for order {pallet.OrderId} outlived the order - {data.CaseQuantity} cs of {data.ItemNumber} returned to stock for putaway.");
            }
            RefileStrandedLanePallets();
        }

        /// <summary>Received pallets standing in a staging lane that no live task references: they were claimed by an order
        /// (its Putaway cancelled) and the order is gone, so nothing will ever move them. Each gets a fresh Putaway.</summary>
        private void RefileStrandedLanePallets()
        {
            if (_workQueue == null || _inventoryService == null) return;
            var live = new HashSet<string>();
            foreach (var t in _workQueue.Tasks)
                if (!string.IsNullOrEmpty(t.PalletId) && t.Status != WorkTaskStatus.Complete && t.Status != WorkTaskStatus.Cancelled)
                    live.Add(t.PalletId);

            foreach (var rec in _inventoryService.GetAllPallets().ToList())
            {
                if (rec == null || rec.Quantity <= 0 || live.Contains(rec.PalletId)) continue;
                if (!LaneNamingService.TryGetSlot(rec.CurrentLocation, out var slot)) continue;
                string address = $"STG{slot.DoorNumber}{slot.Lane}-{slot.Slot}";
                var sku = _inventoryService.GetSkuData(rec.SkuId);
                var created = _workQueue.CreateTask(
                    WorkTaskType.Putaway,
                    EmployeeRole.ReachTruckOperator,
                    rec.PalletId,
                    $"Putaway pallet [{rec.LoadId}] left over from a finished order at {address}",
                    fromLocation: address,
                    toLocation: null,
                    area: sku != null ? sku.StorageArea : PalletData.AreaCategory.Grocery);
                if (created != null)
                    Debug.LogWarning($"[OrderService] Pallet {rec.PalletId} was stranded in {address} with no task - filed a Putaway.");
            }
        }

        /// <summary>
        /// The heartbeat retry for released orders that still have HELD work (nothing claimable yet, or
        /// only part of it): groups them by customer + dock door, offers the lanes they already use and
        /// then any newly empty lanes, and releases whatever now fits. Quiet when nothing is held or no
        /// room has opened. State is derived from persisted fields (the Open tasks themselves), so a
        /// save taken while holding simply resumes after load.
        /// </summary>
        public void AssignWaitingLanes()
        {
            var holding = _activeOrders.Where(o => o != null && o.ReleasedToFloor &&
                o.Status != OrderData.OrderStatus.Shipped && o.Status != OrderData.OrderStatus.Cancelled &&
                o.Status != OrderData.OrderStatus.Loaded && HeldWorkCount(o) > 0).ToList();
            if (holding.Count == 0) return;

            ServiceLocator.TryGet<InventoryService>(out var inv);
            foreach (var group in holding.GroupBy(o => (o.OrderId, o.AssignedDoorNumber)))
            {
                var batch = group.ToList();

                int needed = 0;
                foreach (var o in batch)
                {
                    var held = HeldTasks(o).ToList();
                    needed += held.Count(t => t.Type == WorkTaskType.PalletPick);
                    if (o.UsesPalletPlan) needed += held.Count(t => t.Type == WorkTaskType.OrderSelect && t.HasPlan);
                    else if (held.Any(t => t.Type == WorkTaskType.OrderSelect)) needed += LoosePalletsNeeded(o);
                }

                // Lanes the batch already uses first (primary before overflow), then any empty lane.
                var lanes = new List<(int door, string lane)>();
                foreach (var o in batch)
                    foreach (var l in o.AllStagingLanes())
                        if (!lanes.Contains(l)) lanes.Add(l);

                int ownRoom = lanes.Sum(l => FreeRoom(l.door, l.lane));
                if (ownRoom < needed &&
                    StagingLaneAssignmentService.TryFindLanesForOrder(this, inv, group.Key.AssignedDoorNumber,
                        batch[0].CustomerId, needed - ownRoom, null, null, out var fresh))
                {
                    foreach (var l in fresh)
                        if (!lanes.Contains(l)) lanes.Add(l);
                }
                if (lanes.Count == 0) continue;

                int released = AllocateHeldWork(batch, lanes, out int pr, out int ph, out bool ch);
                if (released == 0) continue;

                string numbers = string.Join(", ", batch.Select(o => o.OrderNumber ?? o.OrderId));
                string where = string.Join("+", batch.SelectMany(o => o.AllStagingLanes()).Distinct().Select(l => $"{l.door}{l.lane}"));
                string tail = (ph > 0 || ch) ? $" {ph} pallet pick(s) still waiting for room." : " Everything is released.";
                string msg = $"Room opened in lane {where} - released {released} task(s) for {batch[0].CustomerName}'s order {numbers}.{tail}";
                Debug.Log($"[OrderService] {msg}");
                UIToast.Show(msg);
                SystemsLogWindow.LogSystem(msg);
            }
        }

        /// <summary>
        /// True if this order can still be called off. A distribution centre like this has no such
        /// thing as a backorder: an order the pickers can't fill is either cancelled outright or held
        /// while the stock is hunted down / received in, so "cancellable" means nothing of it is
        /// physically committed yet. That is: still awaiting release (its task is Open), or released
        /// but not yet claimed by a selector (Available) — plus any legacy Backorder record left in a
        /// save from before that status was retired. An order a selector is actively picking, or whose
        /// goods are already staged, loading or loaded, is NOT cancellable — those have pallets in the
        /// world that would be orphaned.
        /// </summary>
        public bool CanCancelOrder(OrderData order)
        {
            if (order == null) return false;
            if (order.Status == OrderData.OrderStatus.Backorder) return true;   // legacy saves only
            if (order.Status != OrderData.OrderStatus.Pending) return false;

            // Every live task has to be uncommitted, not just the first one found: a bulk order with
            // one Reach Truck already carrying a pallet has goods in motion even if its case pick
            // hasn't started.
            return LiveTasksForOrder(order.OrderId)
                .All(t => t.Status == WorkTaskStatus.Open || t.Status == WorkTaskStatus.Available);
        }

        /// <summary>
        /// Cancels every cancellable order in the batch and returns how many were actually cancelled;
        /// any id that isn't cancellable is skipped rather than failing the whole call, so a mixed
        /// selection does the part it can. Each cancellation cancels the order's OrderSelect task (so
        /// no selector can claim work that no longer exists) and clears its door/lane stamp, which
        /// releases the stage the order was holding.
        /// </summary>
        public int CancelOrders(List<string> orderIds)
        {
            if (orderIds == null || orderIds.Count == 0) return 0;

            ServiceLocator.TryGet<DockScheduleService>(out var schedule);

            int cancelled = 0;
            foreach (var id in orderIds)
            {
                var order = _activeOrders.FirstOrDefault(o => o.OrderId == id);
                if (!CanCancelOrder(order)) continue;

                // ToList first — cancelling mutates nothing in the queue, but LiveTasksForOrder is a
                // lazy query over it and the status writes below would change what it yields mid-walk.
                var cancelledNow = LiveTasksForOrder(id).ToList();
                var unlifted = cancelledNow.Where(t => t.Status != WorkTaskStatus.Assigned).ToList();   // captured BEFORE the statuses change
                foreach (var task in cancelledNow)
                {
                    // A released-but-unclaimed PalletPick already has its source reserve locked (see
                    // FileReleasedOrderTasks) — cancelling has to hand that back, or the slot stays
                    // Reserved forever with nothing left to ever claim it. A still-Open order (never
                    // released) has no FromLocation yet, so this is a no-op for it.
                    if (task.Type == WorkTaskType.PalletPick && !string.IsNullOrEmpty(task.FromLocation)
                        && LocationRegistry.TryGet(task.FromLocation, out var reservedLocation)
                        && reservedLocation.Status == LocationStatus.Reserved)
                    {
                        reservedLocation.Unreserve();
                    }

                    task.Status = WorkTaskStatus.Cancelled;
                    task.AssignedToEmployeeGuid = null; // release the claim so nothing tries to "resume mine"
                }
                RefilePutawayForClaimedLanePallets(unlifted);

                Debug.Log($"[OrderService] Order {order.OrderNumber ?? order.OrderId} ({order.CustomerName}) cancelled by the player — " +
                          $"{order.TotalUnitsPicked}/{order.TotalUnits} case(s) had been picked; released Stage {order.EffectiveStagingDoor}.");

                order.AssignedDoorNumber = 0;
                order.StagingDoorNumber = 0;
                order.AssignedLane = null;
                order.OverflowLanes.Clear();
                order.Status = OrderData.OrderStatus.Cancelled;
                StampClosedNow(order);
                // Any reserve this order had locked was just handed back above. What's still real is
                // the Schedule tab's appointment for this order: left alone it would squat on a door
                // forever. Detach it, and park the trailer if this was the last order riding on it,
                // freeing the door for a new booking.
                schedule?.DetachCancelledOrder(order.OrderId);
                OnOrderCancelled?.Invoke(order);
                // Safe to mutate _activeOrders here: this loop walks orderIds, not the order list.
                Archive(order);
                cancelled++;
            }

            return cancelled;
        }

        // ── Player cancellation: preview the cost, then do it ───────────────────────────────────────

        /// <summary>What cancelling would cost, computed BEFORE anything changes so the UI can show it and
        /// the player can decide. <see cref="Allowed"/> false means it cannot be done (see WhyNot).</summary>
        public class CancelImpact
        {
            public bool Allowed;
            public string WhyNot;
            public string OrderId;
            public string OrderLabel;
            public string Customer;
            public int ReputationLoss;       // points of reputation lost
            public float PartnershipLoss;    // points of customer satisfaction lost
            public int CasesCancelled;       // partial cancel only: cases that will not ship
            public int TasksCancelled;       // partial cancel only: held tasks removed
            public int PalletsReturned;      // partial cancel only: pallets left on the dock that go back to stock
            public int DaysToDue;
        }

        /// <summary>The scale of a cancellation: the closer to the due date, the worse it is for the
        /// customer, and a bulk (full-pallet) deal hurts more. <paramref name="fraction"/> scales it down
        /// for a partial cancel (the share of the order that will not ship).</summary>
        private void CancelScale(OrderData order, float fraction, out int reputation, out float partnership, out int daysToDue)
        {
            daysToDue = order.DueDay - (_timeService != null ? _timeService.Day : order.DueDay);
            int rep; float sat;
            if (daysToDue >= 2)      { rep = 5;  sat = 3f;  }
            else if (daysToDue == 1) { rep = 10; sat = 6f;  }
            else if (daysToDue == 0) { rep = 20; sat = 10f; }
            else                     { rep = 25; sat = 15f; }   // already overdue
            if (order.IsBulk) { rep = Mathf.RoundToInt(rep * 1.5f); sat *= 2f; }

            reputation = Mathf.Max(1, Mathf.RoundToInt(rep * Mathf.Clamp01(fraction)));
            partnership = sat * Mathf.Clamp01(fraction);
        }

        /// <summary>Cost of cancelling this WHOLE order. Allowed only while nothing of it is committed
        /// (see <see cref="CanCancelOrder"/>).</summary>
        public CancelImpact PreviewCancel(OrderData order)
        {
            var impact = new CancelImpact
            {
                OrderId = order?.OrderId,
                OrderLabel = order != null ? (order.OrderNumber ?? order.OrderId) : "?",
                Customer = order?.CustomerName
            };
            if (order == null) { impact.WhyNot = "the order no longer exists"; return impact; }
            if (!CanCancelOrder(order))
            {
                impact.WhyNot = "work on it has already started - use Cancel Remaining to drop what hasn't been picked, or ship what is done";
                return impact;
            }
            impact.Allowed = true;
            CancelScale(order, 1f, out impact.ReputationLoss, out impact.PartnershipLoss, out impact.DaysToDue);
            return impact;
        }

        /// <summary>Cases still owed by work that is being HELD for lack of lane room: held pallet picks
        /// (one full pallet each) plus, if the case pick is held, the loose cases left after every pallet
        /// pick (held or not) is accounted for.</summary>
        private int CasesOwedByHeldWork(OrderData order, out int heldTasks)
        {
            var held = HeldTasks(order).ToList();
            heldTasks = held.Count;
            int cases = 0;
            foreach (var t in held.Where(t => t.Type == WorkTaskType.PalletPick))
                cases += FullPalletCases(t.SkuId);

            if (held.Any(t => t.Type == WorkTaskType.OrderSelect))
            {
                foreach (var li in order.LineItems)
                    cases += Mathf.Max(0, li.QuantityRemaining - OutstandingPalletPickCases(order.OrderId, li.SkuId));
            }
            return cases;
        }

        /// <summary>Whole pallets of this order standing in its staging lane(s) that can be cut: a real
        /// received pallet a reach truck carried out of the racks (PalletData still on it), so it can be
        /// registered back into inventory and put away. caseBuilt counts the ones a selector built from
        /// case picks (mixed cases, no single SKU) - those can't be returned as a pallet yet.</summary>
        private List<(OutboundPalletBuilder pallet, string sku, int cases)> CuttableLanePallets(OrderData order, out int caseBuilt)
        {
            caseBuilt = 0;
            var result = new List<(OutboundPalletBuilder, string, int)>();
            if (order == null || !order.AllStagingLanes().Any()) return result;
            var grid = SceneLookup.Grid;
            if (grid == null) return result;

            foreach (var pallet in SceneRegistry<OutboundPalletBuilder>.Active())
            {
                if (pallet == null || pallet.OrderId != order.OrderId || !pallet.IsOnFloor) continue;
                if (!LaneNamingService.TryGetSlot(grid.WorldToCell(pallet.transform.position), out var slot)) continue;
                if (!order.UsesLane(slot.DoorNumber, slot.Lane)) continue;

                var data = pallet.GetComponent<PalletData>();
                if (data != null && !string.IsNullOrEmpty(data.ItemNumber) && data.CaseQuantity > 0)
                    result.Add((pallet, data.ItemNumber, data.CaseQuantity));
                else
                    caseBuilt++;
            }
            return result;
        }

        /// <summary>True while a dock stocker has actually claimed a Load task for one of this order's lanes.</summary>
        private bool LoaderIsWorkingOrder(OrderData order)
        {
            if (_workQueue == null || order == null) return false;
            var lanes = new HashSet<string>(order.AllStagingLanes().Select(l => $"{l.door}{l.lane}"));
            return _workQueue.Tasks.Any(t => t.Type == WorkTaskType.Load && t.Status == WorkTaskStatus.Assigned &&
                                             lanes.Contains(t.FromLocation));
        }

        /// <summary>Puts a pallet that never made it onto the trailer back into stock: registers it in
        /// inventory at the lane slot it stands in, strips its outbound tag, and files a Putaway.</summary>
        /// <summary>Files a Return task for a left-behind case-picked pallet: an Order Selector takes it on a pallet jack
        /// and puts every case back into the pick slot it came from, in the reverse of the order it was picked.</summary>
        /// <summary>Short pallet label shown in RETURNS rows and log lines (first 4 characters of the return id).</summary>
        public static string ReturnLabel(string returnId)
            => string.IsNullOrEmpty(returnId) ? "??" : returnId.Substring(0, Mathf.Min(4, returnId.Length)).ToUpperInvariant();

        private void FileReturnTask(OutboundPalletBuilder pallet)
        {
            if (_workQueue == null || pallet == null) return;
            pallet.ReturnId = System.Guid.NewGuid().ToString();
            string where = "";
            var grid = SceneLookup.Grid;
            if (grid != null && LaneNamingService.TryGetSlot(grid.WorldToCell(pallet.transform.position), out var slot))
                where = $"{slot.DoorNumber}{slot.Lane}";
            var order = _orderHistory.FirstOrDefault(o => o.OrderId == pallet.OrderId) ?? _activeOrders.FirstOrDefault(o => o.OrderId == pallet.OrderId);
            string num = order?.OrderNumber ?? pallet.OrderId;
            var task = _workQueue.CreateTask(
                WorkTaskType.Return,
                EmployeeRole.OrderSelector,
                palletId: pallet.ReturnId,
                description: $"Pallet {ReturnLabel(pallet.ReturnId)}: return {pallet.TotalCases} case(s) from order {num} to their pick slots",
                fromLocation: string.IsNullOrEmpty(where) ? null : where,
                orderId: null);
            if (task != null) task.Status = WorkTaskStatus.Available;
            string msg = $"Order {num}: pallet {ReturnLabel(pallet.ReturnId)} ({pallet.TotalCases} case(s)) was not loaded - it was cancelled off the order and a RETURNS task was filed so a selector puts the cases back in their pick slots.";
            Debug.LogWarning($"[OrderService] {msg}");
            SystemsLogWindow.LogSystem(msg);
        }

        private bool ReturnLanePalletToStock(OutboundPalletBuilder outbound, string skuId, int cases)
        {
            var grid = SceneLookup.Grid;
            if (outbound == null || grid == null || _inventoryService == null) return false;

            var go = outbound.gameObject;
            var cell = grid.WorldToCell(go.transform.position);
            string address = LaneNamingService.TryGetSlot(cell, out var slot)
                ? $"STG{slot.DoorNumber}{slot.Lane}-{slot.Slot}" : null;

            var record = _inventoryService.RegisterPhysicalPallet(cell, skuId, cases);
            if (record == null) return false;
            PalletMasterLink.Attach(go, record.PalletId);
            var pdata = go.GetComponent<PalletData>();
            if (pdata != null) pdata.Initialize(pdata.LoadId, skuId, cases, pdata.ExpirationDay, pdata.Area, pdata.IconSprite, cell);

            outbound.SetNavObstacleActive(true);
            Object.Destroy(outbound);   // no longer outbound freight: the loader and the lane-occupancy scan stop seeing it

            if (_workQueue != null)
            {
                var sku = _inventoryService.GetSkuData(skuId);
                _workQueue.CreateTask(
                    WorkTaskType.Putaway,
                    EmployeeRole.ReachTruckOperator,
                    record.PalletId,
                    $"Putaway pallet [{record.LoadId}] cut from an order, left at {address ?? "the dock"}",
                    fromLocation: address,
                    toLocation: null,
                    area: sku != null ? sku.StorageArea : PalletData.AreaCategory.Grocery);
            }
            return true;
        }

        /// <summary>Cost of dropping the part of an order that is being held for lack of lane room ("Cancel
        /// Remaining"). The order carries on and ships SHORT with what has been released. Not allowed when
        /// nothing is held, or when nothing has been released yet (cancel the whole order instead).</summary>
        public CancelImpact PreviewCancelRemaining(OrderData order)
        {
            var impact = new CancelImpact
            {
                OrderId = order?.OrderId,
                OrderLabel = order != null ? (order.OrderNumber ?? order.OrderId) : "?",
                Customer = order?.CustomerName
            };
            if (order == null) { impact.WhyNot = "the order no longer exists"; return impact; }
            // Two kinds of "remaining": work HELD back for lack of lane room, and finished pallets that
            // never made it onto the trailer (it filled up, or the loader can't take them). Both are cut
            // the same way a real dock cuts an order: ship what's aboard, put the rest back in the racks.
            int heldCases = 0;
            if (order.ReleasedToFloor && HeldWorkCount(order) > 0)
            {
                bool somethingReleased = LiveTasksForOrder(order.OrderId).Any(t => t.Status != WorkTaskStatus.Open)
                                         || order.TotalUnitsPicked > 0;
                if (somethingReleased) heldCases = CasesOwedByHeldWork(order, out impact.TasksCancelled);
            }
            // A SCRATCHES list nobody has started is cut the same way: its short cases are what the customer won't get.
            // Open or Available scratches can be cancelled (an Assigned one is already on its way and will count itself down).
            var scratchTasks = LiveScratchTasks(order.OrderId).Where(t => t.Status != WorkTaskStatus.Assigned).ToList();
            if (scratchTasks.Any(t => t.Type == WorkTaskType.OrderSelect))
                foreach (var li in order.LineItems) heldCases += SelectableRemaining(order, li);
            foreach (var t in scratchTasks.Where(t => t.Type == WorkTaskType.PalletPick))
                heldCases += FullPalletCases(t.SkuId);
            impact.TasksCancelled += scratchTasks.Count;

            var leftOnDock = CuttableLanePallets(order, out int caseBuiltLeft);
            bool loadingOrLoaded = order.Status == OrderData.OrderStatus.Loading || order.Status == OrderData.OrderStatus.Loaded;
            int cutCases = loadingOrLoaded ? leftOnDock.Sum(c => c.cases) : 0;
            impact.PalletsReturned = loadingOrLoaded ? leftOnDock.Count : 0;

            if (heldCases <= 0 && cutCases <= 0)
            {
                impact.WhyNot = caseBuiltLeft > 0 && loadingOrLoaded
                    ? "what is left on the dock was built from case picks - those can't be cut yet, load them"
                    : !order.ReleasedToFloor || HeldWorkCount(order) == 0
                        ? "no part of it is being held back or left on the dock"
                        : "none of it has been released yet - cancel the whole order instead";
                return impact;
            }
            if (cutCases > 0 && LoaderIsWorkingOrder(order))
            {
                impact.WhyNot = "the loader is on it right now - wait for it to finish this pass";
                return impact;
            }

            impact.CasesCancelled = heldCases + cutCases;
            if (impact.CasesCancelled <= 0) { impact.WhyNot = "there is nothing left to cancel"; return impact; }

            float fraction = order.TotalUnits > 0 ? impact.CasesCancelled / (float)order.TotalUnits : 1f;
            CancelScale(order, fraction, out impact.ReputationLoss, out impact.PartnershipLoss, out impact.DaysToDue);
            impact.Allowed = true;
            return impact;
        }

        /// <summary>The wording of a confirmation: what will be cancelled and exactly what it costs.</summary>
        public static string DescribeCancel(IList<CancelImpact> impacts, bool partial)
        {
            var ok = impacts.Where(i => i.Allowed).ToList();
            if (ok.Count == 0) return "Nothing here can be cancelled.";

            int rep = ok.Sum(i => i.ReputationLoss);
            int sat = Mathf.RoundToInt(ok.Sum(i => i.PartnershipLoss));
            var sb = new System.Text.StringBuilder();

            if (partial)
            {
                int cases = ok.Sum(i => i.CasesCancelled);
                int tasks = ok.Sum(i => i.TasksCancelled);
                string who = ok.Count == 1 ? $"{ok[0].Customer}'s order {ok[0].OrderLabel}" : $"{ok.Count} orders";
                sb.Append($"Cancel the remaining {cases} case(s) ({tasks} held task(s)) of {who}?\n");
                int pallets = ok.Sum(i => i.PalletsReturned);
                sb.Append("The order ships SHORT with what is already released or loaded. Held pallets go back to stock");
                sb.Append(pallets > 0 ? $", and {pallets} pallet(s) left on the dock are put away again. The customer is not charged for what is cut.\n"
                                       : ".\n");
            }
            else
            {
                string who = ok.Count == 1 ? $"{ok[0].Customer}'s order {ok[0].OrderLabel}" : $"{ok.Count} orders";
                sb.Append($"Cancel {who}?\nNothing ships and its reserved pallets go back to stock.\n");
            }
            sb.Append($"\nConsequences: -{rep} Reputation / -{sat} Partnership");
            int soonest = ok.Min(i => i.DaysToDue);
            sb.Append(soonest > 1 ? $"\n(Due in {soonest} days - the earlier you cancel, the less it costs.)"
                    : soonest == 1 ? "\n(Due tomorrow.)"
                    : soonest == 0 ? "\n(Due TODAY - this hurts.)"
                    : "\n(Already overdue.)");
            var skipped = impacts.Where(i => !i.Allowed).ToList();
            if (skipped.Count > 0) sb.Append($"\n{skipped.Count} selected order(s) can't be cancelled and are left alone.");
            return sb.ToString();
        }

        /// <summary>Cancels whole orders on the PLAYER's say-so and charges the scaled penalty previewed by
        /// <see cref="PreviewCancel"/>. Orders that cannot be cancelled are skipped. Returns how many were.</summary>
        public int CancelOrdersByPlayer(List<string> orderIds)
        {
            if (orderIds == null) return 0;
            ServiceLocator.TryGet(out OrderArrivalService arrivals);

            var done = new List<string>();
            foreach (var id in orderIds)
            {
                var order = _activeOrders.FirstOrDefault(o => o.OrderId == id);
                var impact = PreviewCancel(order);
                if (!impact.Allowed) continue;

                // Stamp BEFORE CancelOrders fires OnOrderCancelled, which is where reputation is charged.
                order.CancelReputationCost = impact.ReputationLoss;
                if (CancelOrders(new List<string> { id }) == 0) { order.CancelReputationCost = 0; continue; }
                if (!string.IsNullOrEmpty(order.ContractId))
                    arrivals?.PenalizeSatisfaction(order.ContractId, impact.PartnershipLoss);
                done.Add(id);
            }
            return done.Count;
        }

        /// <summary>When an order claims a pallet that is still sitting in a staging lane, that pallet's Putaway task is
        /// cancelled (see FileOrderTasks). If the order is then cancelled before a truck has lifted the pallet, nothing
        /// would ever put it away, so file a fresh Putaway for it. Tasks a truck already holds (Assigned) are left alone:
        /// the truck is mid-move and finishing it is safer than yanking the pallet out from under it.</summary>
        private void RefilePutawayForClaimedLanePallets(IEnumerable<WorkTask> unliftedPalletPicks)
        {
            if (_workQueue == null || _inventoryService == null) return;
            foreach (var task in unliftedPalletPicks)
            {
                if (task.Type != WorkTaskType.PalletPick || string.IsNullOrEmpty(task.PalletId)) continue;
                if (string.IsNullOrEmpty(task.FromLocation) ||
                    !task.FromLocation.StartsWith("STG", System.StringComparison.OrdinalIgnoreCase)) continue;

                var pallet = _inventoryService.GetPallet(task.PalletId);
                if (pallet == null || pallet.Quantity <= 0) continue;
                if (_workQueue.Tasks.Any(t => t.Type == WorkTaskType.Putaway && t.PalletId == task.PalletId &&
                                              t.Status != WorkTaskStatus.Complete && t.Status != WorkTaskStatus.Cancelled)) continue;

                var sku = _inventoryService.GetSkuData(pallet.SkuId);
                var created = _workQueue.CreateTask(
                    WorkTaskType.Putaway,
                    EmployeeRole.ReachTruckOperator,
                    pallet.PalletId,
                    $"Putaway pallet [{pallet.LoadId}] returned from a cancelled order at {task.FromLocation}",
                    fromLocation: task.FromLocation,
                    toLocation: null,
                    area: sku != null ? sku.StorageArea : PalletData.AreaCategory.Grocery);
                if (created != null)
                    Debug.Log($"[OrderService] Order cancelled - pallet {pallet.PalletId} left in {task.FromLocation} goes back to putaway.");
            }
        }

        /// <summary>Drops the held part of an order ("Cancel Remaining"): releases the pallets those tasks had
        /// reserved, cancels the tasks, records the cases so they aren't penalised a second time at ship
        /// time, and charges the scaled penalty. The order carries on and ships short.</summary>
        public bool CancelRemaining(string orderId, out CancelImpact impact)
        {
            var order = _activeOrders.FirstOrDefault(o => o.OrderId == orderId);
            impact = PreviewCancelRemaining(order);
            if (!impact.Allowed) return false;

            var heldNow = HeldTasks(order).ToList();
            foreach (var sc in LiveScratchTasks(order.OrderId))
                if (sc.Status != WorkTaskStatus.Assigned && !heldNow.Contains(sc)) heldNow.Add(sc);
            var unliftedHeld = heldNow.Where(t => t.Status != WorkTaskStatus.Assigned).ToList();   // captured BEFORE the statuses change
            foreach (var task in heldNow)
            {
                if (task.Type == WorkTaskType.PalletPick && !string.IsNullOrEmpty(task.FromLocation)
                    && LocationRegistry.TryGet(task.FromLocation, out var reserved)
                    && reserved.Status == LocationStatus.Reserved)
                    reserved.Unreserve();
                task.Status = WorkTaskStatus.Cancelled;
                task.AssignedToEmployeeGuid = null;
            }
            RefilePutawayForClaimedLanePallets(unliftedHeld);

            // Finished pallets left on the dock (the trailer was full): back into stock via putaway, and
            // taken off what the customer is billed - the order ships with what actually went aboard.
            int returned = 0;
            if (impact.PalletsReturned > 0)
            {
                foreach (var (pallet, sku, cases) in CuttableLanePallets(order, out _))
                {
                    if (!ReturnLanePalletToStock(pallet, sku, cases)) continue;
                    returned++;
                    var line = order.LineItems.FirstOrDefault(li => li.SkuId == sku && li.QuantityPicked > 0);
                    if (line != null) line.QuantityPicked = Mathf.Max(0, line.QuantityPicked - cases);
                }

                // Nothing left to load in those lanes: close out the loader's still-open Load tasks.
                if (_workQueue != null)
                {
                    var lanes = new HashSet<string>(order.AllStagingLanes().Select(l => $"{l.door}{l.lane}"));
                    var grid = SceneLookup.Grid;
                    foreach (var task in _workQueue.Tasks.Where(t => t.Type == WorkTaskType.Load &&
                                 (t.Status == WorkTaskStatus.Available || t.Status == WorkTaskStatus.Open) &&
                                 lanes.Contains(t.FromLocation)).ToList())
                    {
                        bool laneStillHasFreight = grid != null && SceneRegistry<OutboundPalletBuilder>.Active()
                            .Any(p => p != null && p.IsOnFloor &&
                                      LaneNamingService.TryGetSlot(grid.WorldToCell(p.transform.position), out var sl) &&
                                      $"{sl.DoorNumber}{sl.Lane}" == task.FromLocation);
                        if (!laneStillHasFreight) task.Status = WorkTaskStatus.Cancelled;
                    }
                }
            }

            order.CancelledCases += impact.CasesCancelled;

            if (ServiceLocator.TryGet(out ReputationService reputation) && reputation != null)
                reputation.Add(-impact.ReputationLoss, $"cancelled the remaining {impact.CasesCancelled} case(s) of order {impact.OrderLabel}");
            if (!string.IsNullOrEmpty(order.ContractId) && ServiceLocator.TryGet(out OrderArrivalService arrivals))
                arrivals?.PenalizeSatisfaction(order.ContractId, impact.PartnershipLoss);

            Debug.Log($"[OrderService] Order {impact.OrderLabel} ({order.CustomerName}): player cancelled the remaining " +
                      $"{impact.CasesCancelled} case(s) ({impact.TasksCancelled} held task(s)); it now ships short. " +
                      $"-{impact.ReputationLoss} reputation, -{impact.PartnershipLoss:F0} partnership." +
                      (returned > 0 ? $" {returned} pallet(s) left on the dock go back to stock." : ""));

            // A loaded order whose leftovers are gone is ready to ship - do it now rather than waiting for
            // a loader pass that will never come.
            if (order.Status == OrderData.OrderStatus.Loaded) AutoCloseLoadedOrders();
            return true;
        }

        /// <summary>Releases a batch of fully-Staged orders — same customer, same staging lane — to
        /// a door for loading: sets each order's status to Loading and files ONE Load WorkTask
        /// covering that whole lane, which TrailerLoadController claims and physically loads onto
        /// the door's trailer. Summons an outbound trailer to the door first if one isn't already
        /// sitting there — the player is assigning to a door, not to a specific truck, so there's no
        /// separate "call a trailer" step. Fails (no changes) if any order isn't Staged, or the batch
        /// spans more than one customer or lane.</summary>
        public bool ReleaseOrdersToLoading(List<string> orderIds, int doorNumber)
        {
            if (_workQueue == null || orderIds == null || orderIds.Count == 0) return false;

            var orders = orderIds.Select(id => _activeOrders.FirstOrDefault(o => o.OrderId == id)).ToList();
            // Same rule as the batch path — a partially picked order loads what it has. See
            // CanStartLoading for why "Staged only" was wrong.
            if (orders.Any(o => !CanStartLoading(o, out _))) return false;

            string customerId = orders[0].CustomerId;
            // Still one customer and one door per release, but NO LONGER one lane: staging overflows
            // across a Stage (1A → 1B → 1C), so a customer's orders can legitimately be spread over
            // several lanes of the same door. Group by lane and file one Load task per lane that
            // actually holds something — a single task pointed at one lane would strand every pallet
            // that overflowed into the others.
            if (orders.Any(o => o.CustomerId != customerId || o.AssignedDoorNumber != doorNumber)) return false;
            if (orders.Any(o => string.IsNullOrEmpty(o.AssignedLane))) return false;

            // doorNumber is the DOCK door (the trailer). The lanes may be at other (staging) doors — keep
            // each lane as (staging door, letter) so the Load task can name where to fetch from.
            var lanes = orders.SelectMany(o => o.AllStagingLanes()).Distinct().ToList();
            // Plus any lane at these doors where these orders' staged pallets PHYSICALLY are. A pallet
            // that landed outside the order's assigned lane (seen live 2026-09-23: an OG4104 pallet in
            // 1D with the order assigned to 1E) was never loaded — and the empty 1E pass reverted the
            // order to Staged, which re-released it, every half second.
            var grid = SceneLookup.Grid;
            if (grid != null)
            {
                var ids = new HashSet<string>(orders.Select(o => o.OrderId));
                foreach (var p in SceneRegistry<OutboundPalletBuilder>.Active())
                {
                    if (p == null || !p.IsOnFloor || !ids.Contains(p.OrderId)) continue;
                    // Any lane at ANY door: a loader drives over and fetches the pallet itself (TrailerLoadController's cross-door
                    // leg), nobody has to wait for a reach truck to carry it to the dock door's lanes first (Tad, 2026-10-28).
                    if (LaneNamingService.TryGetSlot(grid.WorldToCell(p.transform.position), out var s) &&
                        !lanes.Contains((s.DoorNumber, s.Lane)))
                    {
                        lanes.Add((s.DoorNumber, s.Lane));
                        // Record it on the order too. Without this the order still lists only its primary
                        // lane, so every later check that keys off the order's lanes (the loader's revert,
                        // the empty-lane test, close-out) treats the pallets in this lane as foreign:
                        // found live 2026-10-13, the pass over the empty primary lane reverted the order
                        // to Staged while its pallets sat in 1B/1C, and AutoFileLoadTasks then re-filed
                        // Load tasks every half second.
                        orders.FirstOrDefault(o => o.OrderId == p.OrderId)?.AddOverflowLane(s.DoorNumber, s.Lane);
                    }
                }
            }
            lanes = lanes.OrderBy(l => l.door).ThenBy(l => l.lane).ToList();

            // No trailer is summoned from here. Every trailer comes from its appointment through the dispatcher (at block start minus the
            // arrival lead), so it always carries its appointment id; a truck spawned by door number alone had none, and everything that
            // later matched it by door could cross appointments.

            foreach (var order in orders)
                order.Status = OrderData.OrderStatus.Loading;

            // The appointment (trailer) these orders ride: the key that ties the Load task to its truck.
            string loadApptId = ServiceLocator.TryGet<DockScheduleService>(out var loadSched) && loadSched != null
                ? loadSched.FindForOrder(orders[0].OrderId)?.Id : null;

            foreach (var (stageDoor, lane) in lanes)
            {
                // One live Load task per lane per dock door. AutoFileLoadTasks runs every half second, so
                // without this an order that bounced back to Staged filed a fresh set each poll (hundreds
                // of identical tasks were found in the queue).
                string fromAddress = $"{stageDoor}{lane}";
                if (_workQueue.Tasks.Any(t => t.Type == WorkTaskType.Load &&
                        (t.Status == WorkTaskStatus.Available || t.Status == WorkTaskStatus.Assigned) &&
                        t.FromLocation == fromAddress && t.ToLocation == doorNumber.ToString() && t.AppointmentId == loadApptId))
                    continue;

                var loadTask = _workQueue.CreateTask(
                    WorkTaskType.Load,
                    EmployeeRole.DockStockerOperator,
                    palletId: null,
                    description: $"Load {customerId} from {stageDoor}{lane} -> Door {doorNumber}",
                    fromLocation: $"{stageDoor}{lane}",
                    toLocation: doorNumber.ToString());
                if (loadTask != null) loadTask.AppointmentId = loadApptId;
            }

            Debug.Log($"[OrderService] Released {orders.Count} order(s) for {customerId} to loading at dock door {doorNumber} " +
                      $"(lane(s) {string.Join(", ", lanes.Select(l => $"{l.door}{l.lane}"))}) — {lanes.Count} load task(s) filed.");
            return true;
        }

        /// <summary>
        /// Releases Staged orders spanning several customers to loading in one action. Each customer's
        /// orders go to the door their goods are already staged at — nothing is chosen here, the door
        /// was fixed when they were released to a staging lane.
        ///
        /// A trailer holds ONE customer's freight, so this never puts two customers on one truck: the
        /// batch is split by door, and a door is single-customer by construction (a stage is owned by
        /// one customer while occupied). That invariant is re-checked rather than assumed — if a door
        /// somehow holds two customers, this refuses instead of loading a mixed trailer.
        ///
        /// Validates the whole batch before releasing any of it, so one bad order can't leave half the
        /// selection Loading and half Staged.
        /// </summary>
        /// <summary>
        /// May this order start loading?
        ///
        /// PARTIALLY PICKED COUNTS. This used to demand Staged — "every case accounted for" — which
        /// meant an order the warehouse could only half fill could never begin loading at all: the
        /// pallets sat in the lane, the trailer sat at the door, and the player's only move was to
        /// wait for stock that might never come. Real docks load what they have and short the rest.
        ///
        /// What IS required is that something is actually there to load. An order with nothing picked
        /// has nothing in the lane, and sending a loader to fetch it would just be a wasted trip that
        /// then reports the trailer "Loaded" with an empty deck.
        ///
        /// Once loading begins the shortfall is the player's to resolve — top it up from a later
        /// delivery and load again, or close out short and take the satisfaction hit (see
        /// CloseOutOrders).
        /// </summary>
        public bool CanStartLoading(OrderData order, out string whyNot)
        {
            whyNot = null;
            if (order == null) { whyNot = "no longer exists"; return false; }

            if (order.Status != OrderData.OrderStatus.Staged &&
                order.Status != OrderData.OrderStatus.PartiallyPicked)
            {
                whyNot = $"is {order.Status}, not staged or partially picked";
                return false;
            }

            if (order.TotalUnitsPicked <= 0)
            {
                whyNot = "has nothing staged yet — there is nothing to load";
                return false;
            }

            if (order.AssignedDoorNumber <= 0 || string.IsNullOrEmpty(order.AssignedLane))
            {
                whyNot = "has no staging lane recorded";
                return false;
            }

            return true;
        }

        public bool ReleaseOrdersToLoadingBatch(List<string> orderIds, out string failReason)
        {
            failReason = null;
            if (orderIds == null || orderIds.Count == 0) { failReason = "nothing selected"; return false; }

            // Grouped by APPOINTMENT (one trailer), never by door number: one order per appointment.
            var byDoor = new Dictionary<string, List<OrderData>>();
            var doorOrder = new List<string>();

            foreach (var id in orderIds)
            {
                var order = _activeOrders.FirstOrDefault(o => o.OrderId == id);
                if (order == null) { failReason = $"order {id} no longer exists"; return false; }
                if (!CanStartLoading(order, out string whyNot))
                {
                    failReason = $"{order.CustomerName}'s order {whyNot}";
                    return false;
                }
                if (order.AssignedDoorNumber <= 0 || string.IsNullOrEmpty(order.AssignedLane))
                {
                    failReason = $"{order.CustomerName}'s order has no staging lane recorded";
                    return false;
                }

                string apptKey = ServiceLocator.TryGet<DockScheduleService>(out var batchSched) && batchSched != null
                    ? batchSched.FindForOrder(order.OrderId)?.Id : null;
                if (string.IsNullOrEmpty(apptKey)) { failReason = $"{order.CustomerName}'s order has no dock appointment - schedule it first"; return false; }
                if (!byDoor.TryGetValue(apptKey, out var list))
                {
                    list = new List<OrderData>();
                    byDoor[apptKey] = list;
                    doorOrder.Add(apptKey);
                }
                list.Add(order);
            }

            foreach (var key in doorOrder)
            {
                var ids = byDoor[key].Select(o => o.OrderId).ToList();
                int door = byDoor[key][0].AssignedDoorNumber;
                if (ReleaseOrdersToLoading(ids, door)) continue;

                failReason = $"Door {door} could not be released to loading";
                Debug.LogWarning($"[OrderService] Multi-trailer loading release aborted partway: {failReason}. " +
                                 $"{doorOrder.IndexOf(key)} of {doorOrder.Count} trailer(s) were already released.");
                return false;
            }

            Debug.Log($"[OrderService] Released {orderIds.Count} order(s) to loading across {doorOrder.Count} trailer(s): " +
                      string.Join(", ", doorOrder.Select(k => $"{byDoor[k][0].CustomerName} -> Door {byDoor[k][0].AssignedDoorNumber}")));
            return true;
        }

        /// <summary>
        /// Puts back to Staged any order at this door/lane that a load pass finished WITHOUT loading —
        /// i.e. it's still Loading and wasn't in the set the loader actually put aboard.
        ///
        /// This happens when an order's staged pallets aren't findable in its lane: they were dropped
        /// in an aisle because staging was full, or were otherwise moved. TrailerLoadController scans
        /// the lane for OutboundPalletBuilder objects, finds nothing for that order, and completes —
        /// leaving the order in Loading forever. Loading rows carry no enabled checkbox in the Work
        /// Queue panel, so the player has no way to close them out or re-release them; the order is
        /// simply stranded. Reverting to Staged makes it actionable again and surfaces the real
        /// problem (missing pallets) rather than silently wedging the queue.
        /// </summary>
        public int RevertUnloadedOrdersToStaged(int doorNumber, string lane, ICollection<string> loadedOrderIds)
        {
            int reverted = 0;
            foreach (var order in _activeOrders)
            {
                if (order.Status != OrderData.OrderStatus.Loading) continue;
                if (!order.UsesLane(doorNumber, lane)) continue;
                if (loadedOrderIds != null && loadedOrderIds.Contains(order.OrderId)) continue;

                // This pass only covered ONE of the order's lanes. If another of its lanes still has a
                // Load task waiting, that pass will find the pallets -- reverting now would drop the order
                // to Staged and its remaining passes would treat its own pallets as foreign freight.
                var thisLane = $"{doorNumber}{lane}";
                var otherAddresses = new HashSet<string>(order.AllStagingLanes().Select(l => $"{l.door}{l.lane}"));
                otherAddresses.Remove(thisLane);
                if (_workQueue != null && otherAddresses.Count > 0 && _workQueue.Tasks.Any(t => t.Type == WorkTaskType.Load &&
                        (t.Status == WorkTaskStatus.Available || t.Status == WorkTaskStatus.Assigned) &&
                        otherAddresses.Contains(t.FromLocation)))
                    continue;

                order.Status = OrderData.OrderStatus.Staged;
                reverted++;
                ThrottledLog.Warn("os-revert-" + order.OrderId, $"[OrderService] Order {order.OrderId} ({order.CustomerName}) was released to loading " +
                                 $"from {doorNumber}{lane} but no staged pallet for it could be found there — " +
                                 $"reverted to Staged so it can be re-released. Its pallets are most likely sitting " +
                                 $"somewhere other than the lane.");
            }
            return reverted;
        }

        /// <summary>Marks an order Loaded once every pallet it staged has been physically carried onto
        /// its assigned door's trailer — called by TrailerLoadController once its lane-wide load pass
        /// finishes. Distinct from Shipped: billing and trailer departure now wait for the player's
        /// explicit close-out (see CloseOutOrders) instead of firing the instant the AI finishes
        /// stacking pallets.
        ///
        /// <paramref name="palletsLoaded"/> is ADDED to the order's running PalletsShipped rather
        /// than assigned: an order too big for one trailer is loaded across two passes, and each
        /// pass only knows about the pallets it personally carried aboard.</summary>
        public void MarkOrderLoaded(string orderId, int palletsLoaded = 0)
        {
            var order = _activeOrders.FirstOrDefault(o => o.OrderId == orderId);
            if (order == null) return;
            order.Status = OrderData.OrderStatus.Loaded;
            if (_timeService != null) order.LoadedAbs = _timeService.Day * 1440 + _timeService.Hour * 60 + _timeService.Minute;   // timeline for [ShipDecision]
            if (palletsLoaded > 0) order.PalletsShipped += palletsLoaded;
            Debug.Log($"[OrderService] Order {orderId} ({order.CustomerName}) loaded onto its trailer — awaiting close-out.");
        }

        /// <summary>Player-triggered close-out for a batch of fully-Loaded orders: bills and ships
        /// each one (see ShipOrder), then — per door touched — releases that door's outbound trailer
        /// to depart once nothing assigned there is still Loading/Loaded (not just the orders in this
        /// batch; a door only clears once its whole load has been closed out). Fails (no changes) if
        /// any order isn't actually Loaded.
        ///
        /// <paramref name="totalBilled"/> reports what the batch actually earned, summed from what
        /// ShipOrder really credited rather than recomputed by the caller — a partially-picked order
        /// bills only the cases that shipped, so any second calculation of "what this sale was worth"
        /// would eventually disagree with the money that changed hands. The UI uses it to show the
        /// figure it just banked (see WorkQueuePanel / MoneyFlightFx). 0 whenever this returns
        /// false.</summary>
        /// <summary>
        /// May this order be closed out and billed?
        ///
        /// THE ONE HARD RULE IS AN EMPTY LANE. The player is free to close out short — that's the
        /// whole point of being allowed to ship what they have — but not while their own freight is
        /// still standing in the staging lane waiting for a loader. Billing a customer for cases that
        /// are demonstrably still on the warehouse floor isn't a trade-off, it's a bug the player
        /// would be able to farm.
        ///
        /// So: Loaded is always fine (the loader finished its pass and the lane is empty by
        /// construction). Loading is fine too, PROVIDED nothing of this order is left in the lane —
        /// that's the case where the trailer took everything there was and the order never reached
        /// Loaded because there was nothing more to fetch.
        /// </summary>
        /// <summary>Satisfaction lost for a completely unfilled order. Scaled by the shortfall, so a
        /// 95%-filled order is a shrug and a 33%-filled one hurts. Placeholder magnitude, like the
        /// rest of the balance numbers.</summary>
        public const float ShortShipSatisfactionPenalty = 30f;

        /// <summary>
        /// Docks customer satisfaction in proportion to how much of their order didn't turn up.
        ///
        /// Charged at SHIP time rather than at close-out, so it lands the same whether the player
        /// closed out short deliberately or the deadline swept a half-filled order out from under
        /// them — the customer's experience is identical either way, and gating it on the close-out
        /// button would let the second route escape unpunished.
        ///
        /// Silent no-op for a full ship, and for anything with no contract behind it.
        /// </summary>
        private static void PenalizeShortShipment(OrderData order)
        {
            if (order == null || order.TotalUnits <= 0) return;

            // Cases the player cancelled off the order were charged at the time ("Cancel Remaining"), so only
            // the shortfall BEYOND those counts here - otherwise one decision would be penalised twice.
            float owed = order.TotalUnits - order.CancelledCases;
            if (owed <= 0f) return;
            float filled = Mathf.Min(1f, order.TotalUnitsPicked / owed);
            if (filled >= 0.999f) return;                       // shipped complete — nothing owed

            if (!ServiceLocator.TryGet(out OrderArrivalService arrivals) || arrivals == null) return;

            float penalty = ShortShipSatisfactionPenalty * (1f - filled);
            arrivals.PenalizeSatisfaction(order.ContractId, penalty);

            Debug.Log($"[OrderService] {order.CustomerName} shipped {filled:P0} filled " +
                      $"({order.TotalUnitsPicked}/{order.TotalUnits}) — satisfaction −{penalty:F1}.");
        }

        // ── CLOSE ROUTE / RETURNS (Tad, 2026-10-22) ─────────────────────────────────────────────────
        // Closing the route mid-way never silently deletes an order. What is on the trailer ships and is billed; every
        // quantity that is not aboard is cancelled off the order and sent back: case-picked pallets standing in a staging
        // lane become RETURNS tasks (a selector reverse-picks them into their pick slots, ReclaimOrphanedFreight), whole
        // pallets go back through putaway. An order whose selector is still mid-pick goes to RETURNS status: the selector
        // puts everything back in reverse pick order (OrderSelectionTaskDriver.Returns.cs), then the order is purged.

        /// <summary>A selector is out on the floor picking this order right now (the PICKING status).</summary>
        public bool IsPicking(OrderData order)
            => order != null && !order.ReturnsMode &&
               LiveTasksForOrder(order.OrderId).Any(t => t.Type == WorkTaskType.OrderSelect && t.Status == WorkTaskStatus.Assigned);

        public bool CanCloseRoute(OrderData order, out string whyNot)
        {
            whyNot = null;
            if (order == null) { whyNot = "no longer exists"; return false; }
            if (order.ReturnsMode) { whyNot = "is already being put back"; return false; }
            switch (order.Status)
            {
                case OrderData.OrderStatus.Staged:
                case OrderData.OrderStatus.Loading:
                case OrderData.OrderStatus.Loaded:
                    return true;
                case OrderData.OrderStatus.PartiallyPicked:
                case OrderData.OrderStatus.Pending:
                case OrderData.OrderStatus.FullyPicked:
                    if (IsPicking(order) || order.TotalUnitsPicked > 0) return true;
                    whyNot = "has nothing picked yet - cancel it instead";
                    return false;
                default:
                    whyNot = $"is {order.Status}";
                    return false;
            }
        }

        /// <summary>What closing these routes would do, in words, for the confirmation modal.</summary>
        public string DescribeCloseRoute(List<string> orderIds)
        {
            int picking = 0, aboard = 0, inLane = 0;
            foreach (var id in orderIds ?? new List<string>())
            {
                var o = _activeOrders.FirstOrDefault(x => x.OrderId == id);
                if (o == null) continue;
                if (IsPicking(o)) { picking++; continue; }
                foreach (var p in SceneRegistry<OutboundPalletBuilder>.Active())
                {
                    if (p == null || p.OrderId != id) continue;
                    if (p.Lifecycle == PalletLifecycle.Shipped) aboard++; else inLane++;
                }
            }
            var sb = new System.Text.StringBuilder("Close the route?\n");
            if (aboard > 0) sb.Append($"{aboard} pallet(s) already on the trailer ship and are billed.\n");
            if (inLane > 0) sb.Append($"{inLane} pallet(s) not loaded yet are cancelled off the order and sent back (RETURNS).\n");
            if (picking > 0) sb.Append($"{picking} order(s) are being picked right now - the selector puts everything back (RETURNS).\n");
            if (aboard + inLane + picking == 0) sb.Append("Nothing is physically out yet - the order closes.\n");
            return sb.ToString().TrimEnd();
        }

        /// <summary>Closes the route for these orders. See the block comment above.</summary>
        public int CloseRoute(List<string> orderIds)
        {
            if (orderIds == null || orderIds.Count == 0) return 0;
            ServiceLocator.TryGet<DockScheduleService>(out var schedule);
            var billedByDoor = new Dictionary<int, int>();
            int handled = 0;

            foreach (var id in orderIds.ToList())
            {
                var order = _activeOrders.FirstOrDefault(o => o.OrderId == id);
                if (!CanCloseRoute(order, out _)) continue;
                string number = order.OrderNumber ?? order.OrderId;
                int door = order.AssignedDoorNumber;

                // Mid-pick: the selector reverses what they have done. Unclaimed work is called off now.
                if (IsPicking(order))
                {
                    order.ReturnsMode = true;
                    CancelLeftoverTasks(id);
                    SystemsLogWindow.LogWarning($"Order {number}: route closed while it was being picked - the selector is putting everything back (RETURNS).");
                    handled++;
                    continue;
                }

                // Being loaded right now: the pallet on the forks goes aboard first, then the route closes.
                var loading = schedule?.FindForOrder(id) is { } appt
                    ? TruckController.ActiveTrucks().FirstOrDefault(t => t != null && t.IsOutbound && t.OutboundAppointmentId == appt.Id && t.MustWaitForLoader) : null;
                if (loading != null)
                {
                    loading.WhenLoaderClear(() => CloseRoute(new List<string> { id }));
                    SystemsLogWindow.Log($"Order {number}: the route closes as soon as the dock stocker has set down the pallet in hand.");
                    handled++;
                    continue;
                }

                int aboard = 0;
                foreach (var p in SceneRegistry<OutboundPalletBuilder>.Active())
                    if (p != null && p.OrderId == id && p.Lifecycle == PalletLifecycle.Shipped)
                        foreach (var (_, cases) in CasesOn(p)) aboard += cases;

                CancelLeftoverTasks(id);
                if (aboard > 0)
                {
                    // Everything not on the trailer is cancelled off the order - the customer is neither billed for it nor
                    // charged a short-ship penalty for it (the player chose this).
                    order.CancelledCases = Mathf.Max(order.CancelledCases, order.TotalUnits - aboard);
                    int billed = ShipOrder(id);
                    billedByDoor.TryGetValue(door, out int prev);
                    billedByDoor[door] = prev + billed;
                    string msg = $"Route closed for order {number}: {aboard} case(s) on the trailer shipped (${billed:N0}); the rest was cancelled off the order and is going back.";
                    SystemsLogWindow.LogRevenue(msg);
                    ShippedFanfare.Show(number, billed);
                }
                else
                {
                    ArchiveWithoutPenalty(order, schedule);
                    if (!billedByDoor.ContainsKey(door)) billedByDoor[door] = 0;
                    SystemsLogWindow.LogWarning($"Route closed for order {number}: nothing was on the trailer, so the order was closed. Staged pallets are being returned.");
                }
                handled++;
            }

            ReclaimOrphanedFreight();   // files the RETURNS tasks / putaways for whatever is still standing in a lane
            foreach (var kv in billedByDoor) if (kv.Key > 0) TryReleaseDoorIfClear(kv.Key, kv.Value);
            return handled;
        }

        /// <summary>The selector has put the last case back. Purges the order (no reputation hit - the player chose this) and returns any
        /// pallets earlier trips already staged. Waits for any other selector still returning the same order.</summary>
        public void CompleteReturnedOrder(OrderData order, WorkTask finishedTask)
        {
            if (order == null || !_activeOrders.Contains(order)) return;
            if (OtherSelectorsOnOrder(order, finishedTask) > 0) return;
            // Part of the order is already on (or on its way into) the trailer: that part ships and is paid, as in CloseRoute. Archiving it
            // as cancelled sent the trailer away with eight pallets nobody paid for (2026-12-27).
            if (SceneRegistry<OutboundPalletBuilder>.Active().Any(p => p != null && p.OrderId == order.OrderId &&
                                                                       p.Lifecycle is PalletLifecycle.Shipped or PalletLifecycle.Loading))
            {
                if (finishedTask != null && finishedTask.Status == WorkTaskStatus.Assigned) _workQueue?.CompleteTask(finishedTask.TaskId);
                MatchPickedToPallets(order);
                order.ReturnsMode = false;
                CloseRoute(new List<string> { order.OrderId });
                return;
            }
            ServiceLocator.TryGet<DockScheduleService>(out var schedule);
            string number = order.OrderNumber ?? order.OrderId;
            int door = order.AssignedDoorNumber;
            ArchiveWithoutPenalty(order, schedule);
            ReclaimOrphanedFreight();
            SystemsLogWindow.Log($"Order {number} returned to picks Complete.");
            if (door > 0) TryReleaseDoorIfClear(door, 0);
        }

        /// <summary>Cases a selector put back on the shelf still count as picked: bring the order down to what is really on its pallets,
        /// or the customer would be billed for them.</summary>
        private void MatchPickedToPallets(OrderData order)
        {
            var onPallets = new Dictionary<string, int>();
            foreach (var p in SceneRegistry<OutboundPalletBuilder>.Active())
                if (p != null && p.OrderId == order.OrderId)
                    foreach (var (sku, cases) in CasesOn(p)) onPallets[sku] = onPallets.GetValueOrDefault(sku) + cases;
            foreach (var li in order.LineItems)
            {
                int have = onPallets.GetValueOrDefault(li.SkuId);
                li.QuantityPicked = Mathf.Min(li.QuantityPicked, have);
                onPallets[li.SkuId] = have - li.QuantityPicked;
            }
        }

        private void ArchiveWithoutPenalty(OrderData order, DockScheduleService schedule)
        {
            CancelLeftoverTasks(order.OrderId);
            order.ReturnsMode = false;
            order.NoCancelPenalty = true;
            order.AssignedDoorNumber = 0;
            order.StagingDoorNumber = 0;
            order.AssignedLane = null;
            order.OverflowLanes.Clear();
            order.Status = OrderData.OrderStatus.Cancelled;
            StampClosedNow(order);
            schedule?.DetachCancelledOrder(order.OrderId);
            Archive(order);
        }

        public bool CanCloseOut(OrderData order, out string whyNot)
        {
            whyNot = null;
            if (order == null) { whyNot = "no longer exists"; return false; }

            // A SCRATCHES list (the deficit from a short pick) must be picked first - or the rest of the order cancelled.
            if (LiveScratchTask(order.OrderId) != null)
            {
                whyNot = "SCRATCHES still need picking - pick them, or cancel the rest of the order";
                return false;
            }

            if (AnyPalletInHand(order))
            {
                whyNot = "still has a pallet being moved - it will be closable once that pallet is down";
                return false;
            }

            if (order.Status == OrderData.OrderStatus.Loaded)
            {
                // An order staged across several lanes is marked Loaded after the FIRST lane's pass; the
                // other lanes' Load tasks may still be on their way. Wait for them.
                if (StagedPalletsRemainingInLane(order) > 0 && _workQueue != null)
                {
                    var addresses = new HashSet<string>(order.AllStagingLanes().Select(l => $"{l.door}{l.lane}"));
                    bool loaderComing = _workQueue.Tasks.Any(t => t.Type == WorkTaskType.Load &&
                        t.Status != WorkTaskStatus.Complete && t.Status != WorkTaskStatus.Cancelled &&
                        addresses.Contains(t.FromLocation));
                    if (loaderComing)
                    {
                        whyNot = "still has pallets in another staging lane - the loader hasn't finished it yet";
                        return false;
                    }
                }
                return true;
            }

            if (order.Status != OrderData.OrderStatus.Loading)
            {
                whyNot = $"is {order.Status} — it has to be loading or loaded before it can be closed out";
                return false;
            }

            if (StagedPalletsRemainingInLane(order) > 0)
            {
                whyNot = "still has pallets standing in its staging lane — load them first";
                return false;
            }

            return true;
        }

        /// <summary>
        /// How many staged pallets are still sitting in this order's lane.
        ///
        /// Counted from the world rather than from the order's own numbers, because the order records
        /// cases and the lane holds pallets, and only the physical objects know which is actually
        /// still there. Mirrors TrailerLoadController.FindStagedPalletsInLane, including its rule that
        /// a parented pallet is mid-carry and therefore not standing in the lane.
        /// </summary>
        /// <summary>On forks or inside a trailer. A pallet parented to PlacedObjectsContainer (save-restored)
        /// is standing on the floor, not carried.</summary>
        /// <summary>(SKU, cases) on an outbound pallet: per-SKU counts for a case-picked pallet, or the whole pallet's
        /// SKU and quantity (PalletData) for an adopted full pallet.</summary>
        private static IEnumerable<(string sku, int cases)> CasesOn(OutboundPalletBuilder p)
        {
            if (p.CaseCountsBySku.Count > 0)
            {
                foreach (var kv in p.CaseCountsBySku)
                    if (!string.IsNullOrEmpty(kv.Key) && kv.Value > 0) yield return (kv.Key, kv.Value);
                yield break;
            }
            var pd = p.GetComponent<PalletData>();
            if (pd != null && !string.IsNullOrEmpty(pd.ItemNumber) && pd.CaseQuantity > 0)
                yield return (pd.ItemNumber, pd.CaseQuantity);
        }

        private static bool IsCarriedOrInTrailer(OutboundPalletBuilder pallet)
        {
            var parent = pallet.transform.parent;
            return parent != null && parent.name != "PlacedObjectsContainer";
        }

        public int StagedPalletsRemainingInLane(OrderData order)
        {
            if (order == null || !order.AllStagingLanes().Any())
                return 0;

            var grid = SceneLookup.Grid;
            if (grid == null) return 0;

            int count = 0;
            foreach (var pallet in SceneRegistry<OutboundPalletBuilder>.Active())
            {
                // Mid-carry / in a trailer. A save-restored pallet sits under PlacedObjectsContainer and IS in
                // the lane: skipping every parented pallet let an order auto-ship (and bill) with 40 cases still
                // standing in its lane (2026-10-17 playtest).
                if (pallet == null || IsCarriedOrInTrailer(pallet)) continue;
                if (!string.IsNullOrEmpty(pallet.OrderId) && pallet.OrderId != order.OrderId) continue;
                var cell = grid.WorldToCell(pallet.transform.position);
                if (!LaneNamingService.TryGetSlot(cell, out var slot)) continue;
                if (!order.UsesLane(slot.DoorNumber, slot.Lane)) continue;
                count++;
            }
            return count;
        }

        /// <summary>
        /// Ships every Loaded order with nothing left standing in its lane(s) -- no player click.
        /// Called by the loaders the moment a load pass is finished and the dock stocker has been
        /// released, so the driver can't pull away while the loader is still on the trailer.
        ///
        /// Both guards matter: <see cref="CanCloseOut"/> holds an order that is Loaded after only its
        /// first lane's pass while another lane's loader is still coming, and the empty-lane check
        /// stops a trailer that filled up from paying out on a half-load (the rest of the order is
        /// still on the floor). Such an order stays Loaded, and the Work Queue's Close Out button
        /// remains as the manual fallback.
        ///
        /// Each shipped order is announced in the Systems Log and with the big on-screen payout
        /// (ShippedFanfare). Returns how many orders were shipped.
        /// </summary>
        /// <summary>
        /// A trailer that can't take another pallet ships with what's aboard (2026-10-17 playtest - a full trailer used
        /// to wait forever for lanes that could never empty). Every order with freight in it stops picking, is closed
        /// out, and is billed for the pallets in the trailer only (ShipOrder bills SHIPPED pallets). Pallets that didn't
        /// fit are archived with the order: ReclaimOrphanedFreight returns whole pallets to putaway and files a Return
        /// for case-picked ones, so a selector puts the cases back in their pick slots.
        /// </summary>
        private bool _shippingFullTrailer;

        public int ShipCargoFullTrailer(TruckController truck)
        {
            if (truck == null) return 0;
            var ids = truck.GetComponentsInChildren<OutboundPalletBuilder>(true)
                .Where(p => p != null && !string.IsNullOrEmpty(p.OrderId)).Select(p => p.OrderId).Distinct().ToList();
            int door = truck.DockedAt != null ? truck.DockedAt.DoorNumber : 0;
            int billedTotal = 0;
            foreach (var id in ids)
            {
                var order = _activeOrders.FirstOrDefault(o => o.OrderId == id);
                if (order == null) continue;
                CancelLeftoverTasks(id);
                _shippingFullTrailer = true;   // the pallets that did not fit are an expected cut, not a warning (see ShipOrder)
                int billed;
                try { billed = ShipOrder(id); }
                finally { _shippingFullTrailer = false; }
                billedTotal += billed;
                string number = order.OrderNumber ?? id;
                string msg = $"The trailer at door {door} was full - order {number} shipped with what fit (${billed:N0}); the pallets left behind were not billed and go back to stock.";
                Debug.LogWarning($"[OrderService] {msg}");
                SystemsLogWindow.Log(msg);
                ShippedFanfare.Show(number, billed);
            }
            if (door > 0) TryReleaseDoorIfClear(door, billedTotal);
            ReclaimOrphanedFreight();
            return ids.Count;
        }

        private readonly HashSet<string> _readyForCloseNotified = new HashSet<string>();

        /// <summary>True while any pallet of the order is still being carried: on a selector, a pallet jack, a reach truck's or a dock
        /// stocker's forks. It is neither in a lane nor on the trailer yet, so no lane scan sees it - closing out then ships (and
        /// pays for) the order while freight is still moving, and the late pallet is left behind.</summary>
        public bool AnyPalletInHand(OrderData order)
        {
            if (order == null) return false;
            foreach (var p in SceneRegistry<OutboundPalletBuilder>.Active())
                if (p != null && p.OrderId == order.OrderId && !p.IsOnFloor && p.Lifecycle != PalletLifecycle.Shipped) return true;
            return false;
        }

        // ── Ready to close with scratches (Tad, 2026-10-26) ─────────────────────────────────────────
        // Everything the building could load is on the trailer and what is left is SCRATCHED (waiting on stock that is not here).
        // That is technically ready to close out, so the player is asked (pause + zoom + Hold / Release) instead of the driver
        // waiting forever. Release cancels the scratched cases (the customer is not billed for them; the usual remaining-cases
        // penalty applies) and ships; Hold changes nothing.

        public class ReadyToCloseInfo
        {
            public int Door;
            public TruckController Truck;
            public List<OrderData> Orders = new List<OrderData>();
            public int CasesShort;
            public int ReputationLoss;
            public float PartnershipLoss;
            public string Signature;
            public string Customers => string.Join(", ", Orders.Select(o => o.CustomerName).Distinct());
        }

        /// <summary>Raised once per door per state of its scratches. The UI subscribes; nothing happens if nothing does.</summary>
        public static event System.Action<ReadyToCloseInfo> OnReadyToCloseWithScratches;

        private readonly HashSet<string> _scratchPrompted = new HashSet<string>();

        /// <summary>Doors whose docked outbound trailer holds everything that can be loaded while the rest is scratched.</summary>
        public List<ReadyToCloseInfo> FindScratchReadyDoors()
        {
            var result = new List<ReadyToCloseInfo>();
            var trucks = TruckController.ActiveTrucks();
            var apptSvc = ServiceLocator.TryGet(out DockScheduleService ds) ? ds : null;
            // One trailer = one appointment = one order. Walk the docked trucks by their appointment id; never group orders by door number.
            foreach (var truck in trucks.Where(t => t != null && t.IsOutbound && t.DockedAt != null && !string.IsNullOrEmpty(t.OutboundAppointmentId)))
            {
                var truckAppt = apptSvc != null ? apptSvc.FindById(truck.OutboundAppointmentId) : null;
                if (truckAppt == null) continue;
                int door = truck.DockedAt.DoorNumber;
                var grpOrders = _activeOrders.Where(o => o != null && truckAppt.OrderIds.Contains(o.OrderId) &&
                    (o.Status == OrderData.OrderStatus.Loading || o.Status == OrderData.OrderStatus.Loaded)).ToList();
                if (grpOrders.Count == 0) continue;

                var info = new ReadyToCloseInfo { Door = door, Truck = truck };
                bool blocked = false;
                foreach (var o in grpOrders)
                {
                    var live = LiveTasksForOrder(o.OrderId).ToList();
                    if (live.Any(t => !t.IsScratch)) { blocked = true; break; }                              // real work still going on
                    // A scratch someone is working blocks; an Available one blocks only while stock for it is really reachable.
                    // Otherwise it sits Available forever (nobody can pick it) and the prompt never comes.
                    if (live.Any(t => t.IsScratch && (t.Status == WorkTaskStatus.Assigned ||
                                                      (t.Status == WorkTaskStatus.Available && (t.Type != WorkTaskType.OrderSelect || ScratchCanBePicked(o)))))) { blocked = true; break; }
                    if (AnyPalletInHand(o) || StagedPalletsRemainingInLane(o) > 0) { blocked = true; break; }
                    if (!live.Any(t => t.IsScratch)) continue;                                                // nothing scratched: the normal auto-close handles it

                    var impact = PreviewCancelRemaining(o);
                    if (!impact.Allowed) { blocked = true; break; }
                    info.Orders.Add(o);
                    info.CasesShort += impact.CasesCancelled;
                    info.ReputationLoss += impact.ReputationLoss;
                    info.PartnershipLoss += impact.PartnershipLoss;
                }
                if (blocked || info.Orders.Count == 0) continue;
                info.Signature = door + ":" + string.Join(",", info.Orders.Select(o => o.OrderId)) + ":" + info.CasesShort;
                result.Add(info);
            }
            return result;
        }

        private void CheckScratchPrompts()
        {
            foreach (var info in FindScratchReadyDoors())
            {
                if (!_scratchPrompted.Add(info.Signature)) continue;
                // An unattended HAL block cannot answer a prompt (and must not freeze the game): it releases.
                var bot = GameCore.Diagnostics.PlaytestBot.Instance;
                if (bot != null && bot.Running && !bot.ObserveOnly) { ReleaseScratchedTrailer(info.Door); continue; }
                OnReadyToCloseWithScratches?.Invoke(info);
            }
        }

        /// <summary>The player chose Release: cancel what is scratched on every order riding this door's trailer, then close them out
        /// so the driver leaves. The customer is billed only for what is aboard.</summary>
        public bool ReleaseScratchedTrailer(int door)
        {
            var info = FindScratchReadyDoors().FirstOrDefault(i => i.Door == door);
            if (info == null) return false;

            var ids = new List<string>();
            var numbers = new List<string>();
            foreach (var o in info.Orders)
                if (CancelRemaining(o.OrderId, out _)) { ids.Add(o.OrderId); numbers.Add(o.OrderNumber ?? o.OrderId); }
            if (ids.Count == 0) return false;

            if (!CloseOutOrders(ids, out int billed)) return false;
            string label = string.Join(", ", numbers);
            SystemsLogWindow.LogRevenue($"Door {door}'s trailer was released - order {label} shipped short, ${billed:N0} received. The scratched cases were cancelled and not billed.");
            ShippedFanfare.Show(label, billed);
            return true;
        }

        // ── Player-initiated "Release trailer" (the button on a docked outbound truck's card) ──────────
        public class TruckReleaseImpact
        {
            public bool Allowed;
            public string WhyNot;
            public int Fine;
            public int ReputationLoss;
            public float PartnershipLoss;
            public int CasesShort;
            public List<OrderData> Orders = new List<OrderData>();
        }

        private List<OrderData> OrdersRidingTruck(TruckController truck)
        {
            var list = new List<OrderData>();
            if (truck == null) return list;
            var appt = !string.IsNullOrEmpty(truck.OutboundAppointmentId) && ServiceLocator.TryGet(out DockScheduleService ds) && ds != null
                ? ds.FindById(truck.OutboundAppointmentId) : null;
            int door = truck.DockedAt != null ? truck.DockedAt.DoorNumber : 0;
            foreach (var o in _activeOrders)
            {
                // Any released order booked on this trailer can be let go short, not just ones already Loading/Loaded:
                // an order still waiting on a SCRATCHES list or a part-picked pallet (PartiallyPicked / Staged) used to read
                // "no released order on this trailer", which left the player with no way to send the truck away.
                if (o.Status == OrderData.OrderStatus.Shipped || o.Status == OrderData.OrderStatus.Cancelled) continue;
                bool onFloor = o.ReleasedToFloor || o.Status == OrderData.OrderStatus.Loading || o.Status == OrderData.OrderStatus.Loaded;
                if (!onFloor) continue;
                if (appt == null || !appt.OrderIds.Contains(o.OrderId)) continue;   // by appointment only, never by door number
                list.Add(o);
            }
            return list;
        }

        /// <summary>What releasing this trailer now would cost: the late-fee rate on every order that ships short, plus the
        /// reputation and partnership hit of cancelling what is left.</summary>
        public TruckReleaseImpact PreviewReleaseTrailer(TruckController truck)
        {
            var r = new TruckReleaseImpact();
            r.Orders = OrdersRidingTruck(truck);
            if (r.Orders.Count == 0) { r.WhyNot = "there is no released order on this trailer"; return r; }

            foreach (var o in r.Orders)
            {
                int short_ = CasesNotAboard(o);
                if (short_ <= 0) continue;
                r.CasesShort += short_;
                CancelScale(o, short_ / (float)Mathf.Max(1, o.TotalUnits), out int rep, out float sat, out _);
                r.ReputationLoss += rep;
                r.PartnershipLoss += sat;
                if (!o.HasBeenFined)
                    r.Fine += Mathf.RoundToInt((o.LateFeePercent > 0f ? o.LateFeePercent : LateFeePercentClerk) * o.TotalRevenue);
            }
            r.Allowed = true;
            return r;
        }

        /// <summary>Cases of the order that are not riding its trailer: still unpicked, staged, or in someone's hands.</summary>
        private int CasesNotAboard(OrderData o)
        {
            int aboard = 0;
            foreach (var p in SceneRegistry<OutboundPalletBuilder>.Active())
                if (p != null && p.OrderId == o.OrderId && p.Lifecycle == PalletLifecycle.Shipped)
                    foreach (var (_, cases) in CasesOn(p)) aboard += cases;
            return Mathf.Max(0, o.TotalUnits - o.CancelledCases - aboard);
        }

        /// <summary>Cancels what is not aboard, charges the fine, and ships the trailer with what is on it.</summary>
        public bool ReleaseTrailer(TruckController truck, out int fineCharged)
        {
            fineCharged = 0;
            var preview = PreviewReleaseTrailer(truck);
            if (!preview.Allowed) return false;
            if (truck.MustWaitForLoader)
            {
                truck.WhenLoaderClear(() => ReleaseTrailer(truck, out _));
                SystemsLogWindow.Log($"The trailer at door {(truck.DockedAt != null ? truck.DockedAt.DoorNumber : 0)} leaves as soon as the dock stocker has set down the pallet in hand.");
                return true;
            }

            // Ships exactly what is aboard. Everything else is dropped: unclaimed picks are cancelled, pallets in a lane go back
            // to stock (whole pallets via putaway, mixed case-picked ones via a selector's reverse pick), and a pallet already
            // in someone's hands is set down in a lane and reclaimed the same way once the order is gone.
            int door = truck.DockedAt != null ? truck.DockedAt.DoorNumber : 0;
            int billedTotal = 0;
            foreach (var o in preview.Orders)
            {
                int short_ = CasesNotAboard(o);
                CancelLeftoverTasks(o.OrderId);
                if (short_ > 0)
                {
                    CancelScale(o, short_ / (float)Mathf.Max(1, o.TotalUnits), out int rep, out float sat, out _);
                    o.CancelledCases += short_;
                    string label = o.OrderNumber ?? o.OrderId;
                    if (ServiceLocator.TryGet(out ReputationService reputation) && reputation != null)
                        reputation.Add(-rep, $"released the trailer short on order {label}");
                    if (!string.IsNullOrEmpty(o.ContractId) && ServiceLocator.TryGet(out OrderArrivalService arrivals))
                        arrivals?.PenalizeSatisfaction(o.ContractId, sat);
                    if (ChargeLateFee(o, "was released short by the player")) fineCharged += o.LastFineAmount;
                }
                billedTotal += ShipOrder(o.OrderId);
            }
            if (door > 0) TryReleaseDoorIfClear(door, billedTotal);
            ReclaimOrphanedFreight();
            SystemsLogWindow.LogWarning($"Trailer at door {(truck.DockedAt != null ? truck.DockedAt.DoorNumber : 0)} was released by the player" +
                                        (fineCharged > 0 ? $" - fined ${fineCharged:N0}." : "."));
            return true;
        }

        /// <summary>True once the order's outbound driver has waited out the patience window past the booked slot (8 hours) and gives up.</summary>
        private bool DriverGaveUp(OrderData order) => MinutesToDriverGiveUp(order) <= 0;

        /// <summary>True when any SKU this order still owes is on a live inbound shipment (in transit, delayed or being received):
        /// then holding the loaded trailer for it can pay off. False also when the vendor economy is unavailable.</summary>
        private bool OwedStockInbound(OrderData order)
        {
            if (order == null) return false;
            if (!ServiceLocator.TryGet<VendorEconomyService>(out var economy) || economy == null) return false;
            foreach (var li in order.LineItems)
            {
                if (li == null || li.IsFullyPicked) continue;
                if (economy.GetTotalOnOrder(li.SkuId) > 0) return true;
            }
            return false;
        }

        /// <summary>Minutes until the order's driver gives up (int.MaxValue with no appointment).</summary>
        private int MinutesToDriverGiveUp(OrderData order)
        {
            if (_timeService == null || order == null) return int.MaxValue;
            if (!ServiceLocator.TryGet<DockScheduleService>(out var sched) || sched == null) return int.MaxValue;
            var appt = sched.FindForOrder(order.OrderId);
            if (appt == null) return int.MaxValue;
            return sched.DriverGiveUpMinute(appt) - (_timeService.Day * 1440 + _timeService.Hour * 60 + _timeService.Minute);
        }

        /// <summary>True once the booked slot of the order's trailer is over (or the order's day has passed).</summary>
        private bool AppointmentElapsed(OrderData order)
        {
            if (_timeService == null || order == null) return false;
            var appt = ServiceLocator.TryGet<DockScheduleService>(out var sched) && sched != null ? sched.FindForOrder(order.OrderId) : null;
            if (appt == null) return false;
            // Not appt.EndMinute: slots on the calendar got shorter on 2026-12-27, the time an order may wait for a restock did not.
            return _timeService.Day * 1440 + _timeService.Hour * 60 + _timeService.Minute >= sched.PromisedEndMinute(appt);
        }

        // ── Why is a Loaded order not shipping? (Tad, 2026-11-03) ────────────────────────────────────
        // Block 1031: orders sat Loaded for 25 min to 5 hours before they shipped (OG4413: loaded 13:06, shipped 18:06, fined at its 15:27
        // deadline) and nothing said why. Every tick this names the blocker for each Loaded order that is not closing out, logs it when it
        // starts or changes (and hourly while it lasts), and [ShipDecision] prints the whole trail when the order finally ships.
        // grep "[LoadedHold]" in Logs/Editor.log. Not a bug pattern, so it stays out of the bug log.
        private sealed class LoadedHoldState
        {
            public string reason; public int since; public int lastLog;
            public readonly List<string> trail = new List<string>();
        }
        private readonly Dictionary<string, LoadedHoldState> _loadedHold = new Dictionary<string, LoadedHoldState>();

        private static string HmAbs(int abs) => abs <= 0 ? "-" : $"d{abs / 1440} {abs % 1440 / 60:00}:{abs % 60:00}";
        private int LoadedHoldNowAbs() => _timeService != null ? _timeService.Day * 1440 + _timeService.Hour * 60 + _timeService.Minute : 0;

        /// <summary>The same tests AutoCloseLoadedOrders' ready-list applies, in the same order, as words. Null never: "no blocker" means the order closes next tick.</summary>
        private string LoadedHoldReason(OrderData o)
        {
            if (!CanCloseOut(o, out string whyNot)) return whyNot;
            if (AnyPalletInHand(o)) return "a pallet of this order is still being moved";
            int staged = StagedPalletsRemainingInLane(o);
            if (staged > 0) return $"{staged} staged pallet(s) still standing in the lane";
            if (_awaitingRestock.TryGetValue(o.OrderId, out var skus))
                return "held for the hot restock of " + string.Join(", ", skus) + " (shorted cases are coming)";
            var picks = LiveTasksForOrder(o.OrderId).Where(t => t.Type == WorkTaskType.PalletPick || t.Type == WorkTaskType.OrderSelect).ToList();
            if (picks.Count > 0)
                return "pick work still open: " + string.Join(", ", picks.GroupBy(t => $"{t.Type}{(t.IsScratch ? "(scratch)" : "")}{(t.IsHot ? "(hot)" : "")}:{t.Status}")
                                                                          .Select(g => $"{g.Key}x{g.Count()}"));
            return "no blocker found (closes on the next tick)";
        }

        private void LogLoadedHold(OrderData o, LoadedHoldState st, int now, bool stillHeld)
        {
            string deadline = "";
            if (ServiceLocator.TryGet<DockScheduleService>(out var sch) && sch != null)
            {
                var a = sch.FindForOrder(o.OrderId);
                if (a != null) deadline = $", deadline {HmAbs(sch.DeadlineMinute(a))}";
            }
            Debug.LogWarning($"[LoadedHold] Order {o.OrderNumber} ({o.CustomerName}) loaded {HmAbs(o.LoadedAbs)}, not shipping " +
                             $"{(stillHeld ? $"(still, {now - st.since} min so far)" : "(now)")}: {st.reason}{deadline}.");
        }

        private void TrackLoadedHolds(List<OrderData> ready)
        {
            if (_timeService == null) return;
            int now = LoadedHoldNowAbs();
            var readyIds = new HashSet<string>(ready.Select(r => r.OrderId));
            foreach (var o in _activeOrders)
            {
                if (o == null || o.Status != OrderData.OrderStatus.Loaded) continue;
                string why = !readyIds.Contains(o.OrderId) ? LoadedHoldReason(o)
                           : o.CancelledCases > 0 ? "waiting for the player to press Close Out (cases were cancelled)" : null;
                if (!_loadedHold.TryGetValue(o.OrderId, out var st))
                {
                    if (why == null) continue;
                    st = new LoadedHoldState();
                    _loadedHold[o.OrderId] = st;
                }
                if (st.reason == why)
                {
                    if (why != null && now - st.lastLog >= 60) { st.lastLog = now; LogLoadedHold(o, st, now, true); }
                    continue;
                }
                if (st.reason != null) st.trail.Add($"{st.reason} ({HmAbs(st.since)}-{HmAbs(now)})");
                st.reason = why; st.since = now; st.lastLog = now;
                if (why != null) LogLoadedHold(o, st, now, false);
            }
        }

        /// <summary>Everything that held this order Loaded, oldest first, for the [ShipDecision] line. Forgets the order.</summary>
        private string ConsumeLoadedHolds(string orderId, int now)
        {
            if (!_loadedHold.TryGetValue(orderId, out var st)) return "none";
            _loadedHold.Remove(orderId);
            var parts = new List<string>(st.trail);
            if (st.reason != null) parts.Add($"{st.reason} ({HmAbs(st.since)}-{HmAbs(now)})");
            return parts.Count == 0 ? "none" : string.Join(" ; ", parts);
        }

        /// <summary>STRANDED LOADING (HAL block 4, OG6056, 2026-11-28): a straggling selector trip that ends AFTER the loader finished
        /// sets a Loaded order back to Loading (<c>TripEndStatus</c>: "more pallets just landed"). If nothing more lands, no loader pass
        /// ever runs again, so nothing marks it Loaded and the trailer sat at its door for ever with every pallet aboard. An order that
        /// is Loading, fully picked, with no live task, no pallet in hand or in a lane and at least one pallet aboard has nothing left to
        /// wait for: mark it Loaded so the normal ship / close-out checks below see it.</summary>
        private void RepairStrandedLoading()
        {
            List<OrderData> stranded = null;
            foreach (var o in _activeOrders)
            {
                if (o == null || o.Status != OrderData.OrderStatus.Loading || o.AssignedDoorNumber <= 0 || !o.IsFullyPicked) continue;
                if (LiveTasksForOrder(o.OrderId).Any()) continue;
                if (AnyPalletInHand(o) || StagedPalletsRemainingInLane(o) > 0 || !AnyPalletAboard(o)) continue;
                (stranded ??= new List<OrderData>()).Add(o);
            }
            if (stranded == null) return;
            foreach (var o in stranded)
            {
                Debug.Log($"[OrderService] Order {o.OrderNumber ?? o.OrderId} was left on Loading with everything picked and aboard its trailer and nothing left to do - marking it Loaded.");
                MarkOrderLoaded(o.OrderId, 0);
            }
        }

        private bool AnyPalletAboard(OrderData order)
        {
            foreach (var p in SceneRegistry<OutboundPalletBuilder>.Active())
                if (p != null && p.OrderId == order.OrderId && p.Lifecycle == PalletLifecycle.Shipped) return true;
            return false;
        }

        public int AutoCloseLoadedOrders()
        {
            CheckScratchPrompts();
            RepairStrandedLoading();

            // SHIP-SHORT VALVE (block 20, 2026-10-31): a Loaded order that is already late and whose only remaining work is pallet picks
            // for stock that does not exist anywhere (Open, no source pallet) would hold its trailer at the door for days. Cut those
            // cases (not billed) and let it ship what is aboard. Until it is late the stock may still arrive, so it waits.
            // It is no longer enough to wait for the fine: block 27 (2026-11-01) fined four loaded seafood orders for a truck that sat at the
            // door until midnight waiting for stock that never came. Once the booked slot is over, the trailer leaves with what is aboard.
            // 2026-11-03: the trailer no longer leaves when the BLOCK ends - it waits until loading is finished, the player releases it,
            // or the driver gives up (8 hours past the slot, DockScheduleService.OutboundDriverPatienceMinutes).
            // 2026-11-26 (block 74, OG2025): waiting for the driver to give up is only worth it when stock is actually COMING. OG2025 sat
            // loaded from d2 16:19 to d3 05:23 (8 h past its slot, fined) for five pallet picks of SKUs that were on no inbound shipment at
            // all. Once the slot is over and nothing owed is inbound, cut straight away: the trailer can still beat its deadline.
            foreach (var stuck in _activeOrders.Where(o => o != null && o.Status == OrderData.OrderStatus.Loaded && o.CancelledCases == 0 &&
                                                          (DriverGaveUp(o) || (AppointmentElapsed(o) && !OwedStockInbound(o)))).ToList())
            {
                var liveTasks = LiveTasksForOrder(stuck.OrderId).ToList();
                // Nothing left that can actually be done: pallet picks with no source pallet, and loose-case trips with no stock to pick.
                if (liveTasks.Count == 0 || !liveTasks.All(t => t.Status != WorkTaskStatus.Assigned &&
                        (IsWaitingForStock(t) || (t.Type == WorkTaskType.OrderSelect && !ScratchCanBePicked(stuck))))) continue;
                int cut = CancelLeftoverTasks(stuck.OrderId);
                if (cut > 0)
                {
                    string cutMsg = $"Order {stuck.OrderNumber}: {cut} pallet pick(s) had no stock anywhere - cut from the order, not billed. The trailer can leave with what is aboard.";
                    Debug.LogWarning($"[OrderService] {cutMsg}");
                    SystemsLogWindow.LogWarning(cutMsg);
                }
            }
            var ready = _activeOrders
                .Where(o => o.Status == OrderData.OrderStatus.Loaded
                            && CanCloseOut(o, out _)
                            && !AnyPalletInHand(o)
                            && StagedPalletsRemainingInLane(o) == 0
                            && !IsAwaitingRestock(o)   // shorted cases are coming on a hot list: hold the truck (until the slot ends)
                            // Nothing still being picked or delivered: a pass can finish while reach
                            // trucks are still carrying this order's pallets to the lane.
                            && !LiveTasksForOrder(o.OrderId).Any(t => t.Type == WorkTaskType.PalletPick || t.Type == WorkTaskType.OrderSelect))
                .ToList();

            try { TrackLoadedHolds(ready); }
            catch (System.Exception e) { ThrottledLog.Warn("loadedhold-ex", "[LoadedHold] tracker failed: " + e.Message); }

            int shipped = 0;
            foreach (var order in ready)
            {
                string number = order.OrderNumber ?? order.OrderId;
                int door = order.AssignedDoorNumber;

                // An order the player cut short (Cancel Remaining / scratches) waits for the player's green light:
                // everything loadable is on the truck, the driver stands by until Close Out is pressed. Buzz once.
                if (order.CancelledCases > 0)
                {
                    if (_readyForCloseNotified.Add(order.OrderId))
                    {
                        string msg = $"All of the quantities for order {number} have been filled. You can close the order out in Door {door}.";
                        SystemsLogWindow.LogWarning(msg);
                        UIToast.Show(msg, 4f);
                        AudioManager.Play("NegotiationFail");
                        AudioManager.Play("NegotiationFail");
                    }
                    continue;
                }

                if (!CloseOutOrders(new List<string> { order.OrderId }, out int billed)) continue;
                shipped++;

                // Shipped orders are archived, so what's left at this door is whatever still rides
                // the same trailer. Nothing => the driver was released to leave.
                // Only orders on THIS order's appointment ride this trailer (Tad, 2026-10-31). Another customer's order at the same
                // door number is on its own trailer and must not hold this one at the dock.
                var ownAppt = ServiceLocator.TryGet<DockScheduleService>(out var apptSched) && apptSched != null
                    ? apptSched.FindForOrder(order.OrderId) : null;
                bool driverDeparting = ownAppt == null || !_activeOrders.Any(o => o != null && ownAppt.OrderIds.Contains(o.OrderId) &&
                    (o.Status == OrderData.OrderStatus.Loading || o.Status == OrderData.OrderStatus.Loaded));

                SystemsLogWindow.LogRevenue(driverDeparting
                    ? $"Order {number} has finished loading and the driver has departed — shipped, ${billed:N0} received."
                    : $"Order {number} has finished loading — shipped, ${billed:N0} received. Driver is waiting on the rest of the load.");
                ShippedFanfare.Show(number, billed);
            }
            return shipped;
        }

        public bool CloseOutOrders(List<string> orderIds, out int totalBilled)
        {
            totalBilled = 0;
            if (orderIds == null || orderIds.Count == 0) return false;

            var orders = orderIds.Select(id => _activeOrders.FirstOrDefault(o => o.OrderId == id)).ToList();
            if (orders.Any(o => !CanCloseOut(o, out _))) return false;

            var revenueByDoor = new Dictionary<int, int>();
            foreach (var order in orders)
            {
                int doorNumber = order.AssignedDoorNumber;
                int revenue = ShipOrder(order.OrderId);
                revenueByDoor.TryGetValue(doorNumber, out int existing);
                revenueByDoor[doorNumber] = existing + revenue;
                totalBilled += revenue;
            }

            foreach (var kvp in revenueByDoor)
                TryReleaseDoorIfClear(kvp.Key, kvp.Value);

            Debug.Log($"[OrderService] Closed out {orders.Count} order(s) — billed ${totalBilled:N0}.");
            return true;
        }

        /// <summary>Shows the closed-out batch's total sale value hovering over its door (same
        /// "Mario-coin" FloatingMoneyText effect used elsewhere), then — if nothing assigned to this
        /// door is still Loading/Loaded — releases the outbound trailer docked there so it can
        /// depart. The other half of the manual close-out flow (see CloseOutOrders).</summary>
        private void TryReleaseDoorIfClear(int doorNumber, int revenueJustBilled)
        {
            var truck = TruckController.ActiveTrucks()
                .FirstOrDefault(t => t.IsOutbound && t.DockedAt != null && t.DockedAt.DoorNumber == doorNumber);

            if (revenueJustBilled > 0 && truck != null)
                FloatingMoneyText.Show(truck.DockedAt.transform.position + Vector3.up * 2.5f, revenueJustBilled);

            ReleaseFullyShippedTrucks();
            // Only the orders on THIS trailer's appointment can hold it (Tad, 2026-10-31). Another order at the same door number
            // belongs to its own trailer; checking the door kept a finished trailer docked behind someone else's load.
            var appt = truck != null && !string.IsNullOrEmpty(truck.OutboundAppointmentId) && ServiceLocator.TryGet(out DockScheduleService sched) && sched != null
                ? sched.FindById(truck.OutboundAppointmentId) : null;
            bool stillPending = appt != null && _activeOrders.Any(o => o != null && appt.OrderIds.Contains(o.OrderId) &&
                (o.Status == OrderData.OrderStatus.Loading || o.Status == OrderData.OrderStatus.Loaded));
            if (stillPending || truck == null) return;

            truck.CompleteLoad();
            Debug.Log($"[OrderService] Door {doorNumber}'s trailer cleared to depart — every order closed out.");
        }

        /// <summary>Finds the next pending order that needs picking.</summary>
        public OrderData GetNextPendingOrder()
        {
            return _activeOrders.FirstOrDefault(o => o.Status == OrderData.OrderStatus.Pending || o.Status == OrderData.OrderStatus.PartiallyPicked);
        }

        /// <summary>
        /// Generates a list of picking tasks for an order based on current inventory.
        /// </summary>
        public List<PickingTask> GeneratePickingTasks(OrderData order)
        {
            var tasks = new List<PickingTask>();
            
            foreach (var lineItem in order.LineItems.Where(li => !li.IsFullyPicked))
            {
                int remaining = lineItem.QuantityRemaining;
                var pallets = _inventoryService.GetPalletsBySku(lineItem.SkuId);

                foreach (var pallet in pallets)
                {
                    if (remaining <= 0) break;

                    int toPick = Mathf.Min(remaining, pallet.Quantity);
                    tasks.Add(new PickingTask(order.OrderId, pallet.PalletId, pallet.CurrentLocation, toPick));
                    remaining -= toPick;
                }
            }

            return tasks;
        }

        public void MarkOrderFulfilled(string orderId)
        {
            var order = _activeOrders.FirstOrDefault(o => o.OrderId == orderId);
            if (order != null)
            {
                order.Status = OrderData.OrderStatus.FullyPicked;
                OnOrderFulfilled?.Invoke(order);
                Debug.Log($"[OrderService] Order {orderId} fully picked.");
            }
        }

        /// <summary>Bills the customer for whatever actually shipped (SellingPrice x QuantityPicked
        /// per line item — an order that hit B3's cubing cap partway through only bills for the
        /// units that made it onto a pallet, never the full originally-requested amount) and marks
        /// the order Shipped. Called from CloseOutOrders once the player manually closes out a
        /// Loaded order. Safe to call more than once for the same order (a no-op, returning 0, after
        /// the first) so a bug upstream can't double-charge the customer. Returns the amount billed.</summary>
        /// <summary>One line per shipped order: what it shipped with, what work was still live, and where the booked slot stood. Settles
        /// "did the truck leave while selectors were still working?" (block 35) - grep "[ShipDecision]" in Logs/Editor.log (it is not a bug pattern, so it stays out of the bug log).</summary>
        private void LogShipDecision(OrderData order)
        {
            var live = LiveTasksForOrder(order.OrderId).ToList();
            string tasks = live.Count == 0 ? "none" : string.Join(", ", live.GroupBy(t => $"{t.Type}{(t.IsScratch ? "(scratch)" : "")}:{t.Status}")
                                                                      .Select(g => $"{g.Key}x{g.Count()}"));
            var appt = ServiceLocator.TryGet<DockScheduleService>(out var sched) && sched != null ? sched.FindForOrder(order.OrderId) : null;
            string slot = appt == null ? "no appointment"
                : $"slot day {appt.Day} {appt.TimeLabel}, {(AppointmentElapsed(order) ? "OVER" : "still open")}";
            string now = _timeService != null ? $"day {_timeService.Day} {_timeService.Hour:00}:{_timeService.Minute:00}" : "?";
            // Where the minutes went: gate -> dock -> loaded -> shipped, against the deadline the sweep judged it by ("-" = never happened).
            string Hm(int abs) => abs <= 0 ? "-" : $"d{abs / 1440} {abs % 1440 / 60:00}:{abs % 60:00}";
            int nowAbs = _timeService != null ? _timeService.Day * 1440 + _timeService.Hour * 60 + _timeService.Minute : 0;
            string timeline = appt == null || sched == null ? "no timeline"
                : $"timeline: gate {Hm(appt.GatePassAbs)}, docked {Hm(appt.DockedAbs)}, loaded {Hm(order.LoadedAbs)}, shipped {Hm(nowAbs)}, deadline {Hm(sched.DeadlineMinute(appt))}";
            string holds = ConsumeLoadedHolds(order.OrderId, nowAbs);
            Debug.LogWarning($"[ShipDecision] Order {order.OrderNumber} ({order.CustomerName}) ships at {now}: picked {order.TotalUnitsPicked}/{order.TotalUnits} cs, " +
                             $"status {order.Status}, fined={order.HasBeenFined}, {slot}, {timeline}, held Loaded by: {holds}, live tasks: {tasks}.");
        }

        /// <summary>Pallets to bill: what the loaders reported, never less than what stands on the trailer now. (More can have been reported:
        /// an order too big for one trailer goes out in two.)</summary>
        public static int PalletsThatShipped(int reported, int aboard) => Mathf.Max(reported, aboard);

        public int ShipOrder(string orderId)
        {
            var order = _activeOrders.FirstOrDefault(o => o.OrderId == orderId);
            if (order == null)
            {
                // Shipping archives the order, so a repeat call finds it in history, not here. That's
                // the documented no-op path now — only warn if the id is genuinely unknown.
                if (_orderHistory.Any(o => o.OrderId == orderId)) return 0;

                Debug.LogWarning($"[OrderService] ShipOrder: no active order found for {orderId}.");
                return 0;
            }
            if (order.Status == OrderData.OrderStatus.Shipped) return 0;

            LogShipDecision(order);

            // Per-pallet stage: everything of this order that rode the trailer out is now Shipped. The
            // order is archived below, so these pallets leave the Work Queue with it. A pallet still standing
            // in the lane did NOT ship: it is not billed (its cases come off QuantityPicked) and stays Staged so
            // ReclaimOrphanedFreight returns it to stock once the order is archived.
            // BILLING = SHIPPED PALLETS ONLY (Tad, 2026-10-17). A pallet of this order that is not in the trailer (still
            // staged, on the loader's forks, riding a selector) did not ship: its cases come off QuantityPicked so they are
            // not billed, and it stays tagged so ReclaimOrphanedFreight returns it to stock once the order is archived.
            int aboard = 0;
            foreach (var p in SceneRegistry<OutboundPalletBuilder>.Active())
            {
                if (p == null || p.OrderId != orderId) continue;
                if (p.Lifecycle == PalletLifecycle.Shipped)
                {
                    aboard++;
                    p.Stage = OutboundPalletBuilder.PalletStage.Shipped;
                    continue;
                }
                int unbilledTotal = 0;
                foreach (var (sku, cases) in CasesOn(p))
                {
                    var line = order.LineItems.FirstOrDefault(li => li.SkuId == sku && li.QuantityPicked > 0);
                    if (line == null) continue;
                    int unbilled = Mathf.Min(line.QuantityPicked, cases);
                    line.QuantityPicked -= unbilled;
                    unbilledTotal += unbilled;
                }
                if (unbilledTotal > 0)
                {
                    string cut = $"[OrderService] Order {order.OrderNumber} closed with a {PalletLifecycleResolver.Label(p.Lifecycle)} pallet " +
                                 $"({unbilledTotal} cs) that never made the trailer - not billed, returning it to stock.";
                    // A full trailer cutting the rest of a big order is the capacity rule working (ShipCargoFullTrailer logs its own line and
                    // files the RETURNS / putaway tasks); only a pallet missed by an ordinary close-out is a warning (block 8: OG8126).
                    if (_shippingFullTrailer) Debug.Log(cut); else Debug.LogWarning(cut);
                }
            }

            // An order can ship in the moment between its last pallet landing on the trailer and the loader reporting how many it
            // carried (RepairStrandedLoading, OP2451: 4 pallets went, 0 were counted, no pallet fee). What is aboard is the least that shipped.
            order.PalletsShipped = PalletsThatShipped(order.PalletsShipped, aboard);

            int revenue = Mathf.RoundToInt(order.LineItems.Sum(li => li.QuantityPicked * li.SellingPrice) * order.GoodsRevenueMultiplier);

            // SAME-DAY RUSH BONUS. An order the customer wanted out the door on its own arrival day
            // pays double when it actually makes it — that premium is what makes a rush worth taking,
            // since the deadline leaves no slack at all. Deliberately keyed on the CURRENT day rather
            // than on HasBeenFined: the fine sweep runs at the day roll, so a rush closed out at
            // 23:59 has earned the bonus and a rush closed out one minute later has not, regardless
            // of whether the fine has been charged yet. A rush that slips bills at the ordinary rate
            // and still takes the ordinary late fee — the downside is not doubled, only the upside.
            bool sameDayBonus = _timeService != null && order.QualifiesForSameDayBonus(_timeService.Day);
            if (sameDayBonus)
                revenue = Mathf.RoundToInt(revenue * OrderData.SameDayRushRevenueMultiplier);

            _moneyService?.AddCapital(revenue, FinanceCategory.CasePick);

            // Negotiated handling income (ContractTerms): a fee per case picked, a fee per pallet that went out
            // (staging + loading), and the short-notice fee when the customer broke the notice rule. Booked as
            // Handling, separate from the goods themselves. All zero on a legacy order, so nothing changes there.
            int handling = Mathf.RoundToInt(order.TotalUnitsPicked * order.PickFeePerCase)
                         + Mathf.Max(0, order.PalletsShipped) * order.PalletFee
                         + order.ShortNoticeFee;
            if (handling > 0)
            {
                _moneyService?.AddCapital(handling, FinanceCategory.Handling);
                revenue += handling;
            }

            order.Status = OrderData.OrderStatus.Shipped;
            StampClosedNow(order);
            PenalizeShortShipment(order);
            OnOrderShipped?.Invoke(order);
            // Terminal now — out of the working list before CloseOutOrders asks the door whether
            // anything there is still Loading/Loaded, so a just-shipped order can't hold its own
            // trailer at the dock.
            Archive(order);
            Debug.Log($"[OrderService] Order {orderId} ({order.CustomerName}) shipped — billed ${revenue} for " +
                      $"{order.TotalUnitsPicked} unit(s){(sameDayBonus ? " (SAME-DAY RUSH — revenue doubled)" : "")}.");
            return revenue;
        }

        /// <summary>Fallback late fee for an order that carries no rate of its own — a Dev Console
        /// order, or one restored from a save written before OrderData.LateFeePercent existed.
        ///
        /// Contract-generated orders now carry their OWN rate, stamped at creation from
        /// ContractData.LateFeePercent. Until that landed, every contract advertised a bespoke rate
        /// on its card and then got charged this flat 25% regardless — the terms were decoration.</summary>
        private const float LateFeePercentClerk = 0.25f;

        private void OnDayChanged(string eventId, int newDay)
        {
            // Fine every order that just went overdue and hasn't already been charged — a one-time
            // hit the day it first crosses its due date, not a recurring daily charge. Fires
            // regardless of Status: an order still sitting unreleased in the Work Queue panel is
            // just as late as one that's Staged or Loading. Shipped and Cancelled orders are excluded
            // structurally now, not incidentally — they've been archived out of _activeOrders, so a
            // delivered order can never be fined for going overdue after the fact.
            // ToList() because OnOrderFined listeners are free to touch order state; the enumeration
            // itself is over _activeOrders and nothing here archives, but snapshotting keeps a future
            // listener from invalidating the iterator.
            //
            // THIS IS THE BULK DEADLINE, and the backstop for everything else. A bulk order's deadline
            // is a whole DAY, so midnight is exactly the right moment to judge it. A RECURRING order's
            // deadline is the end of its booked two-hour block and has almost always been judged hours
            // earlier by DockScheduleService.SweepElapsedAppointments — which sets the same
            // HasBeenFined flag, so it's already excluded here and one miss can't be billed twice.
            // A recurring order with no appointment at all still falls through to this sweep, which is
            // the correct floor: it can't be measured against a block it never had.
            foreach (var order in _activeOrders.Where(o => o.IsOverdue(newDay) && !o.HasBeenFined).ToList())
            {
                if (!ChargeLateFee(order, $"is OVERDUE (due day {order.DueDay})")) continue;
                // Satisfaction is docked with the money, same as a missed recurring dock slot.
                if (ServiceLocator.TryGet(out OrderArrivalService arrivals) && arrivals != null)
                    arrivals.PenalizeSatisfaction(order.ContractId);
            }
        }

        /// <summary>
        /// Charges an order's one-time late fee at its OWN contracted rate and announces it.
        ///
        /// One method for both deadline types on purpose. A bulk order misses a day, a recurring order
        /// misses a two-hour block — different triggers, but the same consequence and the same
        /// bookkeeping, and HasBeenFined being the single guard across both is what makes double-
        /// billing structurally impossible rather than something two call sites have to agree about.
        ///
        /// Fires OnOrderFined, which OrderArrivalService.HandleOrderFined rolls into the owning
        /// contract's OrdersLate / LateFeesPaid — so a missed block counts against an account's
        /// on-time rate exactly like a missed day does.
        ///
        /// Returns true only if this call is what charged it, so a caller can pair the money penalty
        /// with a satisfaction penalty without needing to re-derive whether the fine actually landed.
        /// </summary>
        private bool ChargeLateFee(OrderData order, string why)
        {
            if (order == null || order.HasBeenFined) return false;

            float rate = order.LateFeePercent > 0f ? order.LateFeePercent : LateFeePercentClerk;
            int fine = Mathf.RoundToInt(rate * order.TotalRevenue);
            _moneyService?.RemoveCapital(fine, FinanceCategory.Fines);
            order.HasBeenFined = true;
            order.LastFineAmount = fine;
            order.LastFineWhy = why;
            OnOrderFined?.Invoke(order, fine);

            Debug.LogWarning($"[OrderService] Order {order.OrderId} ({order.CustomerName}) {why} — " +
                             $"fined ${fine} ({rate:P0} of ${order.TotalRevenue} order value).");
            return true;
        }

        /// <summary>
        /// The freight was still here when its booked dock block ran out. Charges the same one-time
        /// late fee a day-overdue order takes — see ChargeLateFee — and reports whether this call is
        /// what charged it, so DockScheduleService.SweepElapsedAppointments can dock customer
        /// satisfaction in step with the money and never twice for one miss.
        ///
        /// This is what makes "your deadline is the end of your slot" a real rule rather than a label
        /// on a card. It replaced FineLateLoad, which charged a separate flat 25% under its own
        /// HasBeenLateLoadFined flag and only ever fired for trailers that had already STARTED
        /// loading: a trailer nobody touched all window went entirely unpunished, and the one that was
        /// half-loaded got billed at a rate its contract never advertised. (OrderData.
        /// HasBeenLateLoadFined is kept and still round-trips through saves — dropping the field would
        /// break older save files for a flag nothing reads any more.)
        /// </summary>
        public bool FineMissedDeadline(OrderData order, int blockEndHour)
            => ChargeLateFee(order, $"missed its {blockEndHour:00}:00 dock slot");

        /// <summary>
        /// The player moved this order's trailer off the hour its customer asked for. Charges the same
        /// one-time fee as any other broken promise about when the freight moves, and reports whether
        /// this call is what charged it so the caller can pair it with a satisfaction hit.
        ///
        /// Shares HasBeenFined with the two deadline sweeps ON PURPOSE, rather than getting a flag of
        /// its own. An order rebooked into a worse slot and then also late for it has broken one
        /// promise, not two, and the player has already been shown the price once and accepted it —
        /// billing again when the slot they chose runs out would be charging twice for a single
        /// decision. First fine wins; the rest is already-paid-for consequence.
        /// </summary>
        public bool FineMovedOffRequestedSlot(OrderData order, int blockStartHour)
            => ChargeLateFee(order, $"was moved off its requested slot to {blockStartHour:00}:00");

        /// <summary>
        /// Moves a finished order out of the working list and into history.
        ///
        /// Called the instant an order goes terminal (Shipped or Cancelled) rather than swept up
        /// later, so a closed-out order leaves the Work Queue immediately. Without this, terminal
        /// orders accumulated in _activeOrders forever — 67 in one observed session, nearly all
        /// finished — and every one of them was re-scanned by WorkQueuePanel.BuildLiveSignature four
        /// times a second and re-serialised into every save. Harmless at a few hand-made orders per
        /// session; compounding without limit once orders arrive on a schedule.
        ///
        /// Safe to call from a loop over any collection EXCEPT _activeOrders itself.
        /// </summary>
        /// <summary>Records the in-game moment an order went terminal, for the Work Queue's Completed
        /// tab. Written once, at the transition itself, rather than derived later — nothing else in
        /// the save records when a shipment left, and a figure recomputed from anything downstream
        /// would just be a guess.
        ///
        /// Leaves the stamp at -1 if the clock isn't available, which the tab renders as "—". A
        /// missing timestamp is honest; day 0 would be a lie that also sorts to the bottom.</summary>
        private void StampClosedNow(OrderData order)
        {
            if (order == null || _timeService == null) return;
            order.ClosedDayNumber = _timeService.Day;
            order.ClosedMinuteOfDay = _timeService.Hour * 60 + _timeService.Minute;
        }

        private void Archive(OrderData order)
        {
            if (order == null) return;

            // A short-shipped order can leave pallet picks nobody will ever need; left Available, a reach truck
            // pulls those pallets out of the racks into a lane for an order that no longer exists.
            CancelLeftoverTasks(order.OrderId);
            _activeOrders.Remove(order);
            _workQueue?.RemoveFinishedForOrder(order.OrderId);   // the order's completed tasks were kept as its record until now
            CancelIdleLoadTasksForUnusedLanes();
            _orderHistory.Add(order);

            // Oldest-first trim: history is append-ordered, so index 0 is the longest-finished.
            int excess = _orderHistory.Count - MaxArchivedOrders;
            if (excess > 0) _orderHistory.RemoveRange(0, excess);
        }

        /// <summary>Flatten orders for saving — active first, then history, in one list. Both go into
        /// the same OrderSnapshot list ON PURPOSE: Status already distinguishes them, so Import can
        /// sort them back out, and the save schema needs no new field. That also means an existing
        /// save full of un-retired terminal orders migrates itself on the next load.
        ///
        /// _assignedTasks is intentionally not persisted — nothing in the codebase writes to it yet
        /// (reserved for future picking-task assignment tracking), so there's nothing real to
        /// snapshot.</summary>
        public List<OrderSnapshot> Export()
        {
            var list = new List<OrderSnapshot>();
            foreach (var o in _activeOrders.Concat(_orderHistory))
            {
                var snap = new OrderSnapshot
                {
                    orderId = o.OrderId,
                    orderNumber = o.OrderNumber,
                    customerId = o.CustomerId,
                    customerName = o.CustomerName,
                    deliveryAddress = o.DeliveryAddress,
                    createdDayNumber = o.CreatedDayNumber,
                    dueDay = o.DueDay,
                    createdTimeMinute = o.CreatedTimeMinute,
                    status = (int)o.Status,
                    paymentMethod = (int)o.PaymentMethod,
                    // A never-released order has its door stamped from its dock APPOINTMENT (DockScheduleService.HealAppointments, on every load).
                    // Written as it stands, the next load read "door != 0" as "released" (the old-save rule in Import) and the order could no
                    // longer be released at all: a save taken after a load turned every booked, unreleased order into a released one
                    // (slot 8, block 39, 2026-11-12). Heal puts the door back on the next load, so nothing is lost by writing 0.
                    assignedDoorNumber = NeverReleased(o) ? 0 : o.AssignedDoorNumber,
                    stagingDoorNumber = NeverReleased(o) ? 0 : o.StagingDoorNumber,
                    releasedToFloor = o.ReleasedToFloor,
                    returnsMode = o.ReturnsMode,
                    cancelledCases = o.CancelledCases,
                    assignedLane = o.AssignedLane,
                    overflowLanes = o.OverflowLanes.Select(l => new StagingLaneRef { door = l.door, lane = l.lane }).ToList(),
                    hasBeenFined = o.HasBeenFined,
                    hasBeenLateLoadFined = o.HasBeenLateLoadFined,
                    contractId = o.ContractId,
                    lateFeePercent = o.LateFeePercent,
                    // isWholesale deliberately left false/unwritten — that field is retired, folded
                    // into isBulk. Only Import still reads it, for saves written before the merge.
                    isBulk = o.IsBulk,
                    closedDayNumber = o.ClosedDayNumber,
                    closedMinuteOfDay = o.ClosedMinuteOfDay,
                    palletsShipped = o.PalletsShipped,
                    pickFeePerCase = o.PickFeePerCase,
                    palletFee = o.PalletFee,
                    shortNoticeFee = o.ShortNoticeFee,
                    usesPalletPlan = o.UsesPalletPlan,
                    plannedPallets = o.PlannedPallets
                };
                foreach (var li in o.LineItems)
                {
                    snap.lineItems.Add(new OrderLineItemSnapshot
                    {
                        skuId = li.SkuId,
                        quantityNeeded = li.QuantityNeeded,
                        quantityPicked = li.QuantityPicked,
                        unitCost = li.UnitCost,
                        sellingPrice = li.SellingPrice
                    });
                }
                list.Add(snap);
            }
            return list;
        }

        /// <summary>Restores orders from a save file, sorting each into the working list or history
        /// by its saved Status. Deliberately does NOT fire OnOrderArrived — that event exists to
        /// notify UI/employees of a genuinely NEW order, and a restored order isn't new.
        ///
        /// This split is also the migration path for saves written before archiving existed: their
        /// terminal orders were all stored as "active", and land in history on the next load without
        /// anything having to rewrite the file.</summary>
        public void Import(List<OrderSnapshot> entries)
        {
            _activeOrders.Clear();
            _orderHistory.Clear();
            _assignedTasks.Clear();
            if (entries == null) return;

            foreach (var snap in entries)
            {
                if (snap == null) continue;

                var order = new OrderData(snap.orderId, snap.customerId, snap.customerName, snap.deliveryAddress, snap.createdDayNumber, snap.dueDay, snap.createdTimeMinute, (OrderData.OrderStatus)snap.status, (OrderData.OrderPaymentMethod)snap.paymentMethod)
                {
                    AssignedDoorNumber = snap.assignedDoorNumber,
                    StagingDoorNumber = snap.stagingDoorNumber,
                    ReturnsMode = snap.returnsMode,
                    ReleasedToFloor = snap.releasedToFloor || snap.assignedDoorNumber != 0, // old saves: released iff a door was stamped
                    AssignedLane = snap.assignedLane,
                    HasBeenFined = snap.hasBeenFined,
                    HasBeenLateLoadFined = snap.hasBeenLateLoadFined,
                    ContractId = snap.contractId,
                    // 0 means the field wasn't in the file — keep the old flat rate rather than
                    // silently making a legacy order free to be late.
                    LateFeePercent = snap.lateFeePercent > 0f ? snap.lateFeePercent : LateFeePercentClerk,
                    // A save written before Wholesale merged into Bulk carries isWholesale=true and
                    // isBulk=false — fold it forward so that order keeps getting full-pallet
                    // fulfilment instead of silently becoming an ordinary case-pick order on load.
                    IsBulk = snap.isBulk || snap.isWholesale,
                    // Day numbers start at 1, so 0 can only mean "this save predates the field".
                    ClosedDayNumber = snap.closedDayNumber > 0 ? snap.closedDayNumber : -1,
                    // The DAY decides whether the pair was recorded, never the minute's own value —
                    // 0 is a legitimate minute (midnight), so it can't stand in for "unset" here.
                    ClosedMinuteOfDay = snap.closedDayNumber > 0 ? snap.closedMinuteOfDay : -1,
                    PalletsShipped = snap.palletsShipped,
                    PickFeePerCase = snap.pickFeePerCase,
                    PalletFee = snap.palletFee,
                    ShortNoticeFee = snap.shortNoticeFee,
                    UsesPalletPlan = snap.usesPalletPlan,
                    PlannedPallets = snap.plannedPallets
                };
                order.CancelledCases = snap.cancelledCases;
                if (snap.overflowLanes != null)
                    foreach (var l in snap.overflowLanes)
                        if (l != null) order.AddOverflowLane(l.door, l.lane);
                foreach (var liSnap in snap.lineItems)
                {
                    var li = new OrderLineItem(liSnap.skuId, liSnap.quantityNeeded, liSnap.unitCost, liSnap.sellingPrice)
                    {
                        QuantityPicked = liSnap.quantityPicked
                    };
                    order.LineItems.Add(li);
                }
                // Backfill for a save written before OrderNumber existed — but only for an order that
                // had already been released (AssignedDoorNumber != 0). An order still awaiting release
                // legitimately has no OrderNumber under the current model (see ReleaseOrdersToLane);
                // minting one here would let it collide with, or get skipped by, the real one release
                // mints later. A released legacy order is backfilled the same way a new one is minted,
                // off however many active+history orders already carry a number for this day/area,
                // which by construction can never collide because Import processes the file in the
                // same order Export wrote it.
                order.OrderNumber = !string.IsNullOrEmpty(snap.orderNumber)
                    ? snap.orderNumber
                    : (order.AssignedDoorNumber != 0 ? GenerateOrderNumber(order) : null);
                bool terminal = order.Status == OrderData.OrderStatus.Shipped
                             || order.Status == OrderData.OrderStatus.Cancelled;
                if (terminal) _orderHistory.Add(order);
                else _activeOrders.Add(order);
            }

            // Trim once, after the whole file is in, rather than per-add: a legacy save can carry far
            // more than the cap and the oldest are the ones to drop.
            int excess = _orderHistory.Count - MaxArchivedOrders;
            if (excess > 0) _orderHistory.RemoveRange(0, excess);

            if (_activeOrders.Count > 0 || _orderHistory.Count > 0)
                Debug.Log($"[OrderService] Restored {_activeOrders.Count} active order(s) " +
                          $"and {_orderHistory.Count} finished order(s) in history.");
        }

        /// <summary>
        /// Reconciles restored orders against the outbound pallets that actually exist in the scene,
        /// and hands any phantom back to picking. Call once at the END of a load, after pallets and
        /// work tasks are restored.
        ///
        /// An order's Status/AssignedDoorNumber/AssignedLane persist, but the physical staged pallets
        /// do NOT — there is no OutboundPalletSnapshot, and OutboundPalletBuilder instances are plain
        /// world objects the save never captures. A save taken while orders sat staged therefore
        /// reloads into a world where the Work Queue reports a lane holding freight that isn't there:
        /// the lane reads Staged, the dock is empty, and releasing it to loading files a Load task the
        /// loader can never satisfy — leaving a truck parked at the door indefinitely, since
        /// TruckController.KeepDockAlive() suppresses the empty-trailer timeout while a task is
        /// outstanding.
        ///
        /// Any order claiming its goods are in a lane (Staged or Loading) with no matching pallet is
        /// reset to Pending and unreleased, its QuantityPicked cleared, and a fresh OrderSelect task
        /// filed in Open so the player can release it again. The cases picked before the save are
        /// genuinely gone — that rack decrement DID persist — so re-picking from current stock is the
        /// honest recovery, not a duplicate.
        ///
        /// Loaded orders are reported but NOT reset: their pallets were inside a trailer that also
        /// didn't persist, but they represent finished work awaiting billing, and voiding that revenue
        /// isn't a decision to make silently on a load.
        /// </summary>
        public int ReconcileStagedOrdersAgainstScene(ICollection<string> onlyOrderIds = null)
        {
            // First put the schedule right (one order per appointment, doors from appointments, Load tasks tied to appointments),
            // so the reconcile below works from correct links.
            if (ServiceLocator.TryGet<DockScheduleService>(out var healSched) && healSched != null) healSched.HealAppointments();

            var livePalletOrderIds = new HashSet<string>();
            foreach (var p in SceneRegistry<OutboundPalletBuilder>.Active())
                if (p != null && !string.IsNullOrEmpty(p.OrderId))
                    livePalletOrderIds.Add(p.OrderId);

            int reset = 0;
            var strandedLoaded = new List<string>();
            var vacatedLanes = new HashSet<string>();

            foreach (var order in _activeOrders)
            {
                if (order == null) continue;
                if (onlyOrderIds != null && !onlyOrderIds.Contains(order.OrderId)) continue;
                if (livePalletOrderIds.Contains(order.OrderId)) continue;

                if (order.Status == OrderData.OrderStatus.Loaded)
                {
                    strandedLoaded.Add($"{order.OrderId} ({order.CustomerName})");
                    continue;
                }
                if (order.Status != OrderData.OrderStatus.Staged &&
                    order.Status != OrderData.OrderStatus.Loading)
                    continue;

                Debug.LogWarning($"[OrderService] Order {order.OrderId} ({order.CustomerName}) restored as " +
                                 $"{order.Status} at {order.EffectiveStagingDoor}{order.AssignedLane}, but none of its " +
                                 $"staged pallets exist in the scene (staged pallets aren't persisted). Returning it to " +
                                 $"picking — {order.TotalUnitsPicked} previously picked case(s) are gone and must be " +
                                 $"re-picked from current stock.");

                if (order.Status == OrderData.OrderStatus.Loading)
                    foreach (var vl in order.AllStagingLanes()) vacatedLanes.Add($"{vl.door}{vl.lane}");

                order.Status = OrderData.OrderStatus.Pending;
                order.AssignedDoorNumber = 0;
                order.StagingDoorNumber = 0;
                order.ReleasedToFloor = false;
                order.PlannedPallets = 0;   // no longer released: the count goes back to the preview
                order.AssignedLane = null;
                order.OverflowLanes.Clear();
                foreach (var li in order.LineItems)
                    li.QuantityPicked = 0;

                // Reuse surviving tasks if the work-queue snapshot restored any, rather than filing a
                // second set for the same order. If the order had already been staged its tasks were
                // Complete and won't have been exported at all — file fresh ones, Open, exactly as
                // ReceiveOrder does (minus OnOrderArrived: this order isn't new).
                var surviving = LiveTasksForOrder(order.OrderId).ToList();
                if (surviving.Count > 0)
                {
                    foreach (var t in surviving)
                    {
                        t.Status = WorkTaskStatus.Open;
                        t.AssignedToEmployeeGuid = null;
                        // A PalletPick's source is re-resolved on the next claim; a stale PalletId from
                        // before the reload would point at a pallet this order no longer holds.
                        if (t.Type == WorkTaskType.PalletPick) t.PalletId = null;
                    }
                }
                else
                {
                    // QuantityPicked was just zeroed above, so this hands the order the same
                    // placeholder task ReceiveOrder would file for a brand-new order — see
                    // FilePlaceholderTask. The player has to release it again from scratch, which is
                    // also exactly what re-derives the pallet/remainder split against current stock.
                    FilePlaceholderTask(order);
                }

                reset++;
            }

            // A Load task is keyed by LANE, not by order, and one task can cover several orders' pallets
            // — so it may only be cancelled once no order is still Loading out of that lane. Left
            // behind, it would send a loader and a commandeered dock stocker to an empty lane.
            foreach (var laneAddress in vacatedLanes)
            {
                bool stillLoading = _activeOrders.Any(
                    o => o != null && o.Status == OrderData.OrderStatus.Loading &&
                         o.AllStagingLanes().Any(l => $"{l.door}{l.lane}" == laneAddress));
                if (stillLoading) continue;

                var deadLoads = _workQueue?.Tasks.Where(
                    t => t.Type == WorkTaskType.Load && t.FromLocation == laneAddress
                      && t.Status != WorkTaskStatus.Complete && t.Status != WorkTaskStatus.Cancelled).ToList();
                if (deadLoads == null) continue;

                foreach (var dead in deadLoads)
                {
                    dead.Status = WorkTaskStatus.Cancelled;
                    Debug.LogWarning($"[OrderService] Cancelled Load task for {laneAddress} — every order it " +
                                     $"covered was a phantom, so there is nothing in that lane to load.");
                }
            }

            if (reset > 0)
                Debug.LogWarning($"[OrderService] Returned {reset} phantom staged order(s) to picking after load.");
            if (strandedLoaded.Count > 0)
                Debug.LogWarning($"[OrderService] {strandedLoaded.Count} order(s) restored as Loaded with no pallets in " +
                                 $"the scene — their trailer didn't persist either, so they can't be closed out as-is: " +
                                 $"{string.Join(", ", strandedLoaded)}");
            return reset;
        }
    }

    /// <summary>
    /// Represents a single physical step in fulfilling an order: go here, take this, from that pallet.
    /// </summary>
    public class PickingTask
    {
        public string OrderId { get; private set; }
        public string PalletId { get; private set; }
        public Vector2Int Location { get; private set; }
        public int Quantity { get; private set; }
        public bool IsCompleted { get; set; }

        public PickingTask(string orderId, string palletId, Vector2Int location, int quantity)
        {
            OrderId = orderId;
            PalletId = palletId;
            Location = location;
            Quantity = quantity;
        }
    }
}
