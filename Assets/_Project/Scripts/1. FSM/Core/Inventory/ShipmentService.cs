using GameCore.Services;
using GameCore.Events;
using GameCore.Economy;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameCore.Inventory
{
    /// <summary>
    /// Manages inbound shipments (Purchase Orders). 
    /// Coordinates with TruckYardManager to bring product into the warehouse.
    /// </summary>
    public class ShipmentService : IService
    {
        private readonly List<ShipmentData> _pendingShipments = new();

        // Cost basis (Tad, 2026-11-06): the average price per case we have really paid for each SKU, weighted by cases over every player
        // purchase order. Stock on hand is valued at this, so selling a case books what it earned minus what it cost us, not minus the
        // SKU's list price. Saved with the game (SaveData.costBasis).
        private readonly Dictionary<string, (long cost, long cases)> _costBasis = new();

        public void RecordPurchaseCost(string skuId, int cases, int unitCost)
        {
            if (string.IsNullOrEmpty(skuId) || cases <= 0 || unitCost <= 0) return;
            _costBasis.TryGetValue(skuId, out var b);
            _costBasis[skuId] = (b.cost + (long)cases * unitCost, b.cases + cases);
        }

        /// <summary>Average price paid per case for this SKU, or 0 when nothing has been bought yet.</summary>
        public float AverageCostPerCase(string skuId) =>
            !string.IsNullOrEmpty(skuId) && _costBasis.TryGetValue(skuId, out var b) && b.cases > 0 ? (float)b.cost / b.cases : 0f;

        [System.Serializable]
        public class CostBasisSnapshot
        {
            public List<string> skus = new();
            public List<long> cost = new();
            public List<long> cases = new();
        }

        public CostBasisSnapshot ExportCostBasis()
        {
            var s = new CostBasisSnapshot();
            foreach (var kv in _costBasis) { s.skus.Add(kv.Key); s.cost.Add(kv.Value.cost); s.cases.Add(kv.Value.cases); }
            return s;
        }

        public void ImportCostBasis(CostBasisSnapshot s)
        {
            _costBasis.Clear();
            if (s == null) return;
            for (int i = 0; i < s.skus.Count && i < s.cost.Count && i < s.cases.Count; i++) _costBasis[s.skus[i]] = (s.cost[i], s.cases[i]);
        }

        /// <summary>Finished POs, newest first. Bounded by COUNT rather than age, same reasoning as
        /// OrderService's order history: a ShipmentData records no closed-on day, and save size tracks
        /// record count anyway.</summary>
        private readonly List<ShipmentData> _archivedShipments = new();
        private const int MaxArchivedShipments = 250;

        private TruckYardManager _yardManager;
        private int _noYardWarnedDay = int.MinValue;
        private SimulationTimeService _timeService;
        private MoneyService _moneyService;

        /// <summary>The clock, re-resolved if this service lost it — same reasoning as
        /// DockScheduleService.Clock. A null one here defaults every "what day is it" question to 1,
        /// which would dispatch trucks for POs dated days ahead.</summary>
        private SimulationTimeService Clock
        {
            get
            {
                if (_timeService != null) return _timeService;
                ServiceLocator.TryGet(out _timeService);
                return _timeService;
            }
        }

        public IReadOnlyList<ShipmentData> PendingShipments => _pendingShipments;

        /// <summary>Finished POs, newest first — what the Purchasing panel's Archived tab lists.</summary>
        public IReadOnlyList<ShipmentData> ArchivedShipments => _archivedShipments;

        private EventManager _eventManager;

        public void Initialize()
        {
            _yardManager = Object.FindAnyObjectByType<TruckYardManager>();
            _timeService = ServiceLocator.Get<SimulationTimeService>();
            ServiceLocator.TryGet(out _moneyService); // optional — a PO still files if money is down

            // Backstop for the per-departure purge: a truck destroyed mid-route (deleted, scene
            // wiped, domain reload) never reaches BeginDeparture, so its PO would otherwise sit in
            // the list forever.
            _eventManager = EventManager.Instance;
            _eventManager?.Subscribe<int>(GameEvents.Time.OnDayChanged, OnDayChanged);
            // HOURLY as well as daily: a PO booked into this afternoon's 14:00–16:00 slot has to leave
            // when that block comes round, which a midnight-only tick can't express.
            _eventManager?.Subscribe<int>(GameEvents.Time.OnHourChanged, OnHourChanged);
        }

        public void Shutdown()
        {
            _eventManager?.Unsubscribe<int>(GameEvents.Time.OnDayChanged, OnDayChanged);
            _eventManager?.Unsubscribe<int>(GameEvents.Time.OnHourChanged, OnHourChanged);
            _pendingShipments.Clear();
        }

        private void OnHourChanged(string eventId, int newHour)
            => DispatchDueShipments(Clock != null ? Clock.Day : 1);

        private void OnDayChanged(string eventId, int newDay)
        {
            PurgeCompleted();
            DispatchDueShipments(newDay);
        }

        /// <summary>
        /// Sends trucks for every PO whose booked dock slot has come round.
        ///
        /// A PLAYER PO WAITS FOR ITS APPOINTMENT. The Purchasing panel drops each new order into the
        /// Schedule tab's unscheduled pool; until the player places it on a door and block, no truck
        /// leaves. That's the point of putting it in the pool — inbound and outbound compete for the
        /// same doors, so freight that turned up before it had a slot would take a door the player was
        /// holding for something else. A parked PO simply sits there, visible, until scheduled.
        ///
        /// Once placed, it goes when that block starts: right day, at or past the booked block.
        ///
        /// A PO with NO appointment at all (a dev-tool order, or one whose booking was lost) falls
        /// back to the old day-only rule rather than never shipping — the fallback is what stops a
        /// missing appointment turning into freight that silently never arrives.
        /// </summary>
        private long _dispatchedAt = -1;

        /// <summary>Asked once a second by the dispatch service, so a delivery leaves on the minute and not on the next full hour. Looks every 5 game minutes.</summary>
        public void DispatchDue()
        {
            if (Clock == null) return;
            long now = Clock.Day * 1440L + Clock.Hour * 60 + Clock.Minute;
            if (now >= _dispatchedAt && now < _dispatchedAt + 5) return;
            _dispatchedAt = now;
            DispatchDueShipments(Clock.Day);
        }

        private void DispatchDueShipments(int today)
        {
            ServiceLocator.TryGet(out DockScheduleService dockSchedule);
            int nowMinute = (dockSchedule?.CurrentHour ?? 0) * 60 + (Clock?.Minute ?? 0);

            foreach (var shipment in _pendingShipments.ToList())
            {
                if (shipment == null || shipment.Status != ShipmentData.ShipmentStatus.InTransit) continue;

                var appt = dockSchedule?.FindForPo(shipment.PONumber);
                if (appt != null)
                {
                    if (appt.Parked) continue;                       // not scheduled yet — it waits
                    // Sent as early as a pickup is (2026-12-27; it was 2 hours, from the days of 4 hour slots, and with the shorter slots
                    // deliveries stood in somebody else's time). The dwell clock does not start before the slot (TruckController.InboundClockStart).
                    int sendAt = appt.Day * 1440 + appt.StartMinute - DockTimes.ArrivalLeadMinutes;
                    if (today * 1440 + nowMinute < sendAt) continue;
                }
                else if (shipment.ArrivalDayNumber > today) continue;

                TrySpawnTruck(shipment);
            }
        }

        /// <summary>Wipes both PO lists without tearing down the service — used by the Dev Console's
        /// "Clear Scene" button so leftover test POs don't keep spawning trucks against a scene
        /// that's just been wiped.</summary>
        public void ClearAll()
        {
            _pendingShipments.Clear();
            _archivedShipments.Clear();
        }

        /// <summary>
        /// Drops finished POs (Departed / Received / Cancelled) out of the pending list.
        ///
        /// The list is called PENDING and a departed truck's PO is by definition not pending — but
        /// nothing ever removed them, so the Dev Console's inbound section accumulated a red
        /// "[Departed]" row per truck for the life of the save, and every one was re-serialised on
        /// every save. Same class of leak as the terminal orders OrderService.Archive now retires.
        ///
        /// Safe: a truck holds a direct reference to its own ShipmentData, so removing it from this
        /// list can't strand a truck mid-route. Called when a truck departs, when a new PO is created,
        /// at each day roll, and once on load to clean out existing saves.
        /// </summary>
        /// <returns>How many were removed.</returns>
        public int PurgeCompleted()
        {
            var finished = _pendingShipments
                .Where(s => s == null ||
                            s.Status == ShipmentData.ShipmentStatus.Departed ||
                            s.Status == ShipmentData.ShipmentStatus.Received ||
                            s.Status == ShipmentData.ShipmentStatus.Cancelled)
                .ToList();
            if (finished.Count == 0) return 0;

            foreach (var s in finished)
            {
                _pendingShipments.Remove(s);
                if (s == null) continue;

                // ARCHIVED, not discarded. These used to be dropped on the floor; the Purchasing
                // panel's Archived tab is a record of what you've bought, which needs them to survive
                // leaving the pending list. Newest first so the tab reads top-down without sorting.
                _archivedShipments.Insert(0, s);
            }

            if (_archivedShipments.Count > MaxArchivedShipments)
                _archivedShipments.RemoveRange(MaxArchivedShipments,
                                               _archivedShipments.Count - MaxArchivedShipments);

            Debug.Log($"[ShipmentService] Retired {finished.Count} finished PO(s) to the archive; " +
                      $"{_pendingShipments.Count} still pending, {_archivedShipments.Count} archived.");
            return finished.Count;
        }

        /// <summary>Creates a new Purchase Order and schedules a truck arrival.</summary>
        public void CreatePurchaseOrder(string supplierId, string supplierName, List<ShipmentLineItem> items)
        {
            int day = Clock != null ? Clock.Day : 1;
            int minute = Clock != null ? Clock.Minute : 480; // 8:00 AM default

            var shipment = new ShipmentData(supplierId, supplierName, day, minute);
            shipment.LineItems.AddRange(items);

            _pendingShipments.Add(shipment);

            Debug.Log($"[ShipmentService] Created PO {shipment.PONumber} for {supplierName} with {items.Count} items.");
            OnPurchaseOrderCreated?.Invoke(shipment);

            // For now, spawn immediately if possible
            TrySpawnTruck(shipment);
        }

        /// <summary>
        /// Raises a PO the PLAYER built in the Purchasing panel: their own pre-reserved number, their
        /// chosen delivery day, and their money.
        ///
        /// Three things it does that the dev-tool CreatePurchaseOrder above deliberately doesn't:
        ///
        ///   NUMBER   the panel displays "PO #: 837194" while the order is still being filled in, so
        ///            the number is reserved up front and passed in. Minting one here would show the
        ///            player a number that isn't the one they get.
        ///   DAY      the truck waits for the requested day (DispatchDueShipments). Today spawns now.
        ///   MONEY    goods are paid for when ORDERED. Nothing else in the inbound path charges for
        ///            stock, so without this the player could fill a warehouse for free.
        ///
        /// Returns the shipment so the caller can show what it created. Refuses an empty basket rather
        /// than filing a PO for nothing.
        /// </summary>
        public ShipmentData CreatePlayerPurchaseOrder(string poNumber, string supplierId, string supplierName,
                                                      List<ShipmentLineItem> items, int arrivalDay,
                                                      int deliveryFee = 0)
        {
            if (items == null || items.Count == 0) return null;

            int today = Clock != null ? Clock.Day : 1;
            int minute = Clock != null ? Clock.Minute : 480;
            int day = Mathf.Max(today, arrivalDay);

            var shipment = new ShipmentData(poNumber, supplierId, supplierName, day, minute)
            {
                PlayerOrdered = true,
                DeliveryFee = Mathf.Max(0, deliveryFee)
            };
            shipment.LineItems.AddRange(items);
            _pendingShipments.Add(shipment);
            foreach (var li in items) RecordPurchaseCost(li.SkuId, li.Quantity, li.UnitCost);

            if (SkillEffects.Best("recv.golden_stamp", false) > 0) shipment.Discount = shipment.TotalCost / 100;
            int cost = shipment.TotalCost - shipment.Discount;
            // Deduct(), not RemoveCapital(): this is a one-time purchase, and Deduct is what routes it
            // into the Spent Today panel's Purchases section instead of being counted as hourly upkeep.
            if (cost > 0) _moneyService?.Deduct(cost, "Inventory");
            // Delivery fee is a separate line from goods cost — freight, not inventory — so it gets its
            // own GL category rather than being folded into the same "Inventory" deduction above.
            if (shipment.DeliveryFee > 0) _moneyService?.Deduct(shipment.DeliveryFee, FinanceCategory.Transportation);

            // Vendor rating reward: +1 Partnership Level per $1000 spent on goods, per Tad's explicit
            // ask — "buy product, gain standing." Delivery fee is excluded since that's freight paid
            // for the trip, not money paid TO the vendor for product.
            int partnershipGain = cost / 1000;
            if (partnershipGain > 0 && ServiceLocator.TryGet(out VendorEconomyService economy) && economy != null)
            {
                economy.AdjustPartnershipLevel(supplierId, partnershipGain,
                    $"PO {shipment.PONumber} — ${cost:N0} spent on goods");
            }

            // Straight into the Schedule tab's unscheduled pool. The delivery day says WHICH day the
            // freight is wanted; the pool is where the player says which door and which two-hour block
            // it turns up in — the same decision they make for every outbound trailer, against the
            // same finite set of doors.
            if (ServiceLocator.TryGet(out DockScheduleService dockSchedule) && dockSchedule != null)
                dockSchedule.ParkInboundForPo(shipment.PONumber, shipment.SupplierId,
                                              shipment.SupplierName, day);

            Debug.Log($"[ShipmentService] Player raised PO {shipment.PONumber} — {items.Count} line(s), " +
                      $"{shipment.TotalUnits} case(s), ${cost:N0}, wanted day {day}" +
                      (day <= today ? " (today)." : ".") + " Waiting in the unscheduled pool for a door.");

            // Deliberately NOT dispatched here, even for a same-day PO. The truck goes when the
            // player has given it a slot — see DispatchDueShipments. Spawning immediately would make
            // the pool box a lie: the freight would already be in the yard before it was scheduled.
            OnPurchaseOrderCreated?.Invoke(shipment);
            return shipment;
        }

        /// <summary>Cancels a pending PO the player raised. Refunds what it cost, since nothing has
        /// been delivered — a truck already dispatched is past the point of a clean cancel, so an
        /// order that's left InTransit is refused rather than half-undone.</summary>
        public bool CancelPurchaseOrder(string poNumber, out string failReason)
        {
            failReason = null;
            var shipment = _pendingShipments.FirstOrDefault(s => s != null && s.PONumber == poNumber);
            if (shipment == null) { failReason = "That PO is no longer pending."; return false; }
            if (shipment.Status != ShipmentData.ShipmentStatus.InTransit)
            {
                failReason = $"PO {poNumber} is already being received — too late to cancel.";
                return false;
            }

            int today = Clock != null ? Clock.Day : 1;
            if (shipment.ArrivalDayNumber <= today)
            {
                failReason = $"PO {poNumber}'s truck is already on its way — too late to cancel.";
                return false;
            }

            // ReverseDeduct, not AddCapital: this un-spends the original purchase rather than earning
            // new revenue, so it must unwind the exact categories CreatePlayerPurchaseOrder deducted
            // under ("Inventory" for goods, Transportation for freight) instead of being booked as
            // Case Pick income — a cancelled PO was never picked or sold.
            if (shipment.PlayerOrdered && shipment.TotalCost > 0)
                _moneyService?.ReverseDeduct(shipment.TotalCost - shipment.Discount, "Inventory");
            if (shipment.PlayerOrdered && shipment.DeliveryFee > 0)
                _moneyService?.ReverseDeduct(shipment.DeliveryFee, FinanceCategory.Transportation);

            // Take its door reservation down with it, whether it was still in the pool or already
            // placed on the grid — a cancelled PO holding a slot would keep a door out of use for
            // freight that is never coming.
            if (ServiceLocator.TryGet(out DockScheduleService dockSchedule) && dockSchedule != null)
                dockSchedule.ReleasePo(poNumber);

            shipment.Status = ShipmentData.ShipmentStatus.Cancelled;
            PurgeCompleted(); // moves it straight to the archive, where a cancelled PO belongs
            return true;
        }

        // ── Shortage resolution: backfill or credit ──────────────────────────

        /// <summary>Accepts the vendor's credit for this PO's outstanding shortage instead of a
        /// replacement delivery — either the original unresolved short-shipped lines, or (if a backfill
        /// was already auto-queued — see RequestBackfill/ShipmentData.IsBackfillPending) the still-owed
        /// backfill lines, cancelling that queued redelivery in the process. No money moves either way —
        /// ApplySupplierVariance already refunded the missing pallets' cost at dispatch — this just marks
        /// the lines permanently settled so ShipmentData.IsFullyReceived can stop waiting on them, and
        /// closes the PO out if that was the only thing left outstanding.</summary>
        public void RequestCredit(ShipmentData shipment)
        {
            if (shipment == null) return;
            if (shipment.Status == ShipmentData.ShipmentStatus.Cancelled) return; // expired PO — too late

            bool cancelingBackfill = shipment.IsBackfillPending;
            var lines = (cancelingBackfill
                    ? shipment.BackfillLineItems
                    : shipment.LineItems.Where(li => li.Dropped && !li.CreditTaken && li.ReceivedQuantity < li.Quantity))
                .ToList();
            if (lines.Count == 0) return;

            int cases = 0;
            foreach (var li in lines)
            {
                cases += li.Quantity - li.ReceivedQuantity;
                li.CreditTaken = true;
                li.Dropped = false; // settled for credit, not a delivery still owed — not a live shortage either way
            }

            if (cancelingBackfill)
            {
                shipment.IsBackfillPending = false;

                // Pull the queued redelivery back out of dispatch and the Scheduler's pool/grid — the
                // vendor isn't sending it anymore, the player is taking the credit instead.
                if (ServiceLocator.TryGet(out DockScheduleService dockSchedule) && dockSchedule != null)
                    dockSchedule.ReleasePo(shipment.PONumber);
                _pendingShipments.Remove(shipment);
                shipment.Status = ShipmentData.ShipmentStatus.Departed; // settled — no further delivery is coming
                PurgeCompleted();

                Debug.Log($"[ShipmentService] Backfill for PO {shipment.PONumber} cancelled — credit " +
                          $"accepted for {cases} outstanding case(s) instead.");
                SystemsLogWindow.Log($"Cancelled the backfill for {LogLinks.Po(shipment.PONumber)} — took credit " +
                                      $"for {cases} case(s) instead.");
            }
            else
            {
                Debug.Log($"[ShipmentService] Credit accepted for {cases} short case(s) on PO {shipment.PONumber}.");
                SystemsLogWindow.Log($"Accepted credit for {cases} short case(s) on {LogLinks.Po(shipment.PONumber)}.");
            }

            if (ServiceLocator.TryGet<ShipmentReceivingCoordinator>(out var coordinator) && coordinator != null)
                coordinator.CompleteIfFullyReceived(shipment);
        }

        /// <summary>Asks the vendor to make good on every unresolved short-shipped line with a free
        /// replacement delivery. Reopens those lines (clears Dropped) and re-enters the SAME
        /// ShipmentData into the normal dispatch pipeline — same PO number, same object — so a real
        /// truck eventually spawns, its pallets link back to THIS shipment (TrailerOffloadController
        /// links pallets to TruckController.AssignedShipment, which LoadShipment sets to whatever was
        /// passed to it), and receiving them satisfies the reopened line items directly. That's what
        /// makes "PO shows received-in-full once the backfill arrives" fall out for free instead of
        /// needing a second PO object reconciled back into this one.
        ///
        /// No charge — ApplySupplierVariance's refund already made the player whole for these cases;
        /// backfill is the vendor delivering what was already paid for.</summary>
        public void RequestBackfill(ShipmentData shipment)
        {
            if (shipment == null || !shipment.HasUnresolvedShortage) return;
            if (shipment.Status == ShipmentData.ShipmentStatus.Cancelled) return; // expired PO — too late

            var shortLines = shipment.LineItems
                .Where(li => li.Dropped && !li.CreditTaken && li.ReceivedQuantity < li.Quantity)
                .ToList();
            if (shortLines.Count == 0) return;

            foreach (var li in shortLines)
                li.Dropped = false; // ordinary expected line again — still short until physically received

            // Flips the moment this method runs, whether it was triggered automatically (a short
            // trailer's departure — see TruckController.BeginDeparture) or by the player's own Request
            // Backfill button. Distinct from HasUnresolvedShortage, which goes false right above this —
            // see ShipmentData.IsBackfillPending for what reads this instead: the Scheduler's BACKFILL
            // stamp and tooltip, for as long as this redelivery is outstanding.
            shipment.IsBackfillPending = true;

            // A truck that already delivered/departed moves its PO to the archive (PurgeCompleted) even
            // though this shortage was never resolved — pull it back into the pending list so the
            // normal InTransit-gated dispatch loop (DispatchDueShipments) will pick it up again once
            // the player schedules the backfill appointment.
            _archivedShipments.Remove(shipment);
            if (!_pendingShipments.Contains(shipment))
                _pendingShipments.Add(shipment);
            shipment.Status = ShipmentData.ShipmentStatus.InTransit;

            int today = Clock != null ? Clock.Day : 1;
            if (ServiceLocator.TryGet(out DockScheduleService dockSchedule) && dockSchedule != null)
            {
                // Clear out whatever's left of the original (already closed-out) booking first so the
                // fresh park below can't collide with it.
                dockSchedule.ReleasePo(shipment.PONumber);
                dockSchedule.ParkInboundForPo(shipment.PONumber, shipment.SupplierId, shipment.SupplierName, today);
            }

            int cases = shortLines.Sum(li => li.Quantity);
            Debug.Log($"[ShipmentService] Backfill requested for PO {shipment.PONumber} — {cases} case(s), " +
                      "free of charge, waiting in the Scheduler's unscheduled pool.");
            SystemsLogWindow.LogGuard($"{shipment.SupplierName} is backfilling {cases} case(s) for " +
                                       $"{LogLinks.Po(shipment.PONumber)} — check the Scheduler.");
        }

        // ── Supplier variance ────────────────────────────────────────────────

        /// <summary>Fallback short-ship rate for freight with no vendor behind it — a spot-market
        /// deal, or a PO raised before the vendor roster existed. Kept well under half on purpose: a
        /// short load has to be an EVENT the player reacts to, and something that happens most times
        /// is just a tax the player learns to pre-order against.</summary>
        private const float DefaultShortShipmentChance = 0.25f;

        /// <summary>Supplier id of the one-trailer "Rush Courier" PO raised by the Item Listing's Dispatch All Rush Orders! button.</summary>
        public const string RushSupplierId = "RUSH_COURIER";

        /// <summary>
        /// How likely this PO is to arrive short — derived from the VENDOR'S current Partnership
        /// Level fill rate where one is known (100% fill rate = 0% short-ship chance).
        ///
        /// This is what turns the roster from a price list into a cast. A house running a strained
        /// Partnership and a poor fill rate is a genuine decision against one running Elite Partner
        /// terms and almost never missing, and the player learns which is which the only way that
        /// matters: by being let down.
        /// </summary>
        /// <summary>Master switch for vendors shipping short (and so the whole backfill process). OFF while we get the basic loop working
        /// (Tad, 2026-10-24): receive, put away, replenish, pick, load.</summary>
        public static bool ShortShipmentsEnabled = false;

        private static float ShortShipChanceFor(ShipmentData shipment)
        {
            if (!ShortShipmentsEnabled) return 0f;
            if (shipment != null && shipment.SupplierId == RushSupplierId) return 0f;   // paid double for it: it arrives complete
            var vendor = VendorRegistry.Load()?.GetById(shipment?.SupplierId);
            if (vendor == null) return DefaultShortShipmentChance;

            if (!ServiceLocator.TryGet<VendorEconomyService>(out var economy) || economy == null)
                return DefaultShortShipmentChance;

            return Mathf.Clamp01(1f - (economy.GetFillRate(vendor.VendorId) / 100f));
        }

        private const int MinPalletsDropped = 1;
        private const int MaxPalletsDropped = 3;

        /// <summary>Tracks which POs have already been rolled, so a shipment that gets dispatched
        /// twice (a re-spawn after a failed first attempt) can't be short-shipped twice.</summary>
        private readonly HashSet<string> _varianceApplied = new();

        /// <summary>Raised when a PO is short-shipped: (shipment, pallets dropped, dollars credited).
        /// The panel and the toast listen; nothing here assumes a UI exists.</summary>
        public static event System.Action<ShipmentData, int, int> OnShipmentShorted;

        /// <summary>Raised when a purchase order is raised (the player's, or the dev tool's). Never on a save
        /// restore. The HUD's OrderFlowWidget listens: it flies a tile down to the dock schedule widget.
        /// Nothing here assumes a UI exists.</summary>
        public static event System.Action<ShipmentData> OnPurchaseOrderCreated;

        /// <summary>
        /// Rolls what the supplier ACTUALLY put on the truck, once, at dispatch.
        ///
        /// Dispatch is the right moment for this and the alternatives are worse. Rolling at PO
        /// creation would show the player a short order before the truck existed; rolling at
        /// receiving would mean the trailer arrives carrying pallets that then have to vanish off it.
        /// Rolling here mutates the manifest before TruckController.LoadShipment reads it, so the
        /// physical trailer, the PO list and the receiving records all agree from the first frame.
        ///
        /// The player is CREDITED for what didn't come. POs are billed at creation, and being charged
        /// for freight that never arrived reads as the game stealing from you rather than the supplier
        /// letting you down — the interesting loss is the missing stock and the fill rate it costs,
        /// not the money.
        /// </summary>
        private void ApplySupplierVariance(ShipmentData shipment)
        {
            if (shipment == null || string.IsNullOrEmpty(shipment.PONumber)) return;
            if (!_varianceApplied.Add(shipment.PONumber)) return;

            // Generated/dev-tool freight is scenery for testing; only the player's own money and fill
            // rate are on the line, so only player POs carry risk.
            if (!shipment.PlayerOrdered) return;

            // A broker load is ALREADY the gamble. Its damaged pallets were rolled and priced in at
            // offer time; short-shipping it on top would be charging the player twice for the same
            // uncertainty, and the missing pallets would be indistinguishable from the junk they knew
            // they were buying.
            if (shipment.IsSalvage) return;

            var deliverable = shipment.LineItems.Where(li => li != null && !li.Dropped).ToList();
            if (deliverable.Count <= 1) return;   // never strand a single-pallet PO with nothing at all

            if (Random.value > ShortShipChanceFor(shipment)) return;

            // Never more than half the load, so a short shipment is a setback rather than a wipeout.
            int maxDrop = Mathf.Min(MaxPalletsDropped, deliverable.Count / 2);
            if (maxDrop < MinPalletsDropped) return;

            int dropCount = Random.Range(MinPalletsDropped, maxDrop + 1);
            int credited = 0;

            for (int i = 0; i < dropCount; i++)
            {
                int idx = Random.Range(0, deliverable.Count);
                var li = deliverable[idx];
                deliverable.RemoveAt(idx);

                li.Dropped = true;
                credited += li.TotalCost;
            }
            credited = shipment.Paid(credited);

            if (credited > 0)
                // A refund for freight that never arrived - un-spend the purchase (like a cancelled PO) rather than booking it as Case Pick INCOME (Tad, 2026-10-11).
                _moneyService?.ReverseDeduct(credited, "Inventory");

            Debug.LogWarning($"[ShipmentService] PO {shipment.PONumber} short-shipped by {dropCount} " +
                             $"pallet(s) — ${credited:N0} credited back.");

            // Told LOUDLY, at dispatch, not discovered later on the PO list. A short load changes what
            // the player can promise today, and finding out by noticing a thin trailer is not finding
            // out. Same direct-UIToast pattern DockScheduleService and OrderArrivalService already use.
            UIToast.Show($"PO {shipment.PONumber} short-shipped — {dropCount} pallet(s) didn't make " +
                         $"the truck. ${credited:N0} credited back.");

            OnShipmentShorted?.Invoke(shipment, dropCount, credited);
        }

        private void TrySpawnTruck(ShipmentData shipment)
        {
            if (shipment == null || shipment.Status == ShipmentData.ShipmentStatus.Received || shipment.Status == ShipmentData.ShipmentStatus.Departed) return;

            // Before the yard-manager lookup, so the manifest is settled no matter which branch below
            // ends up spawning the truck.
            ApplySupplierVariance(shipment);

            if (_yardManager == null) _yardManager = Object.FindAnyObjectByType<TruckYardManager>();

            if (_yardManager != null)
            {
                // Check if a truck for this PO already exists in the scene to prevent duplicates
                var existing = TruckController.ActiveTrucks()
                    .Any(t => t != null && t.AssignedShipment != null && t.AssignedShipment.PONumber == shipment.PONumber);

                if (existing)
                {
                    Debug.Log($"[ShipmentService] Truck for PO {shipment.PONumber} already in yard — skipping duplicate spawn.");
                    return;
                }

                if (!_yardManager.SpawnNextTruck(shipment))
                {
                    HandleNoAvailableDoor(shipment);
                    return;
                }

                Debug.Log($"[ShipmentService] Spawned truck for PO {shipment.PONumber}");

                // Inbound and outbound share the same physical doors, so an arriving PO has to show
                // up on the dock schedule and consume a slot — otherwise the player books every door
                // for outbound at 08:00 and this truck arrives with nowhere to go.
                //
                // A PO the player already SCHEDULED is skipped: its appointment is the slot, and
                // filing a second one here would have the same truck holding two doors at once.
                if (ServiceLocator.TryGet(out DockScheduleService dockSchedule) && dockSchedule != null)
                {
                    if (dockSchedule.FindForPo(shipment.PONumber) == null)
                        dockSchedule.BookInboundNow(shipment.SupplierId, shipment.SupplierName, shipment.LineItems.Count(li => li != null && !li.Dropped));
                }
            }
            else
            {
                // No Guard Shack placed = no yard manager = nowhere for a truck to come from. This is a normal state for a new
                // warehouse, not an error: the PO stays due and is retried every hour, so tell the player once a day instead of
                // spamming the console.
                var today = ServiceLocator.TryGet(out SimulationTimeService clock) && clock != null ? clock.Day : -1;
                if (today != _noYardWarnedDay)
                {
                    _noYardWarnedDay = today;
                    Debug.LogWarning("[ShipmentService] PO " + shipment.PONumber + " is due but there is no Guard Shack (TruckYardManager) in the warehouse; the truck will arrive once one is placed.");
                    UIToast.Show("A delivery is waiting but there is no Guard Shack. Place one so trucks can arrive.");
                }
            }
        }

        /// <summary>
        /// SUPERSEDED for the "every door occupied" case (2026-09) — per Tad's revised spec, a truck
        /// whose appointment comes due no longer turns around sight unseen just because every door is
        /// busy at that exact instant. TruckYardManager.SpawnNextTruck now ALWAYS spawns the truck; if
        /// no door is free it queues at the gate, gets inspected, and parks at the yard's wait spot
        /// (see AssignAndGoWaitForDoor/BeginDoorWait), governed from there by TruckController's
        /// unified 8-hour inbound dwell clock (UpdateInboundDwellClock) — a graduated vendor-standing
        /// ladder at 2/4/6 hours, and only at 8 hours (if nothing has come off the trailer) is the load
        /// actually lost.
        ///
        /// This method now only fires for a GENUINE spawn failure — SpawnNextTruck returning false
        /// because the truck prefab or spawn point is missing, i.e. no truck could be created at all —
        /// which is why the driver-turned-around framing below still fits: there's no truck standing
        /// in the yard yet to wait around in that case.
        /// </summary>
        private void HandleNoAvailableDoor(ShipmentData shipment)
        {
            if (!ServiceLocator.TryGet(out DockScheduleService dockSchedule) || dockSchedule == null)
                return;

            var appt = dockSchedule.FindForPo(shipment.PONumber);
            if (appt == null)
            {
                Debug.LogWarning($"[ShipmentService] No free door for PO {shipment.PONumber} and no " +
                                  "appointment to release — will keep retrying.");
                return;
            }

            dockSchedule.TryPark(appt.Id, out string failReason);
            if (failReason != null)
                Debug.LogWarning($"[ShipmentService] Couldn't park PO {shipment.PONumber}'s appointment " +
                                  $"after a failed door attempt: {failReason}");

            if (ServiceLocator.TryGet(out VendorEconomyService economy) && economy != null &&
                !string.IsNullOrEmpty(shipment.SupplierId))
            {
                economy.AdjustPartnershipLevel(shipment.SupplierId, -20,
                    $"No available door for PO {shipment.PONumber} — driver turned around");
            }

            UIToast.Show($"No available door for PO {shipment.PONumber}, driver has turned around and " +
                         "went back to his facility - please reschedule him");
        }

        /// <summary>Flattens pending AND archived POs into one list for saving — archived rows are
        /// identifiable by their terminal Status, so Import can sort them back apart without a schema
        /// change, and a save written before the archive existed loads unchanged. Same approach
        /// OrderService takes with its own history.</summary>
        public List<ShipmentSnapshot> Export()
        {
            var list = new List<ShipmentSnapshot>();
            foreach (var s in _pendingShipments.Concat(_archivedShipments))
            {
                if (s == null) continue;
                var snap = new ShipmentSnapshot
                {
                    poNumber = s.PONumber,
                    supplierId = s.SupplierId,
                    supplierName = s.SupplierName,
                    arrivalDayNumber = s.ArrivalDayNumber,
                    arrivalTimeMinute = s.ArrivalTimeMinute,
                    status = (int)s.Status,
                    playerOrdered = s.PlayerOrdered,
                    isSalvage = s.IsSalvage,
                    deliveryFee = s.DeliveryFee,
                    discount = s.Discount,
                    isBackfillPending = s.IsBackfillPending
                };
                foreach (var li in s.LineItems)
                {
                    snap.lineItems.Add(new ShipmentLineItemSnapshot
                    {
                        skuId = li.SkuId,
                        quantity = li.Quantity,
                        receivedQuantity = li.ReceivedQuantity,
                        unitCost = li.UnitCost,
                        shelfLifeDays = li.ShelfLifeDays,
                        floorSlotIndex = li.FloorSlotIndex,
                        palletTier = li.PalletTier,
                        dropped = li.Dropped,
                        creditTaken = li.CreditTaken,
                        salvage = (int)li.Salvage
                    });
                }
                list.Add(snap);
            }
            return list;
        }

        /// <summary>Restores pending shipments from a save file. Deliberately does NOT call
        /// TrySpawnTruck — truck/dock state isn't persisted yet (see the Trucks phase in the
        /// save-load-persistence-gap-architecture memory), so a restored shipment just becomes
        /// data again; no new truck is dispatched for it. Wiring an actual truck back up to a
        /// restored shipment is the Trucks phase's job, not this one's.</summary>
        public void Import(List<ShipmentSnapshot> entries)
        {
            _pendingShipments.Clear();
            _archivedShipments.Clear();
            if (entries == null) return;

            foreach (var snap in entries)
            {
                if (snap == null) continue;

                var shipment = new ShipmentData(snap.poNumber, snap.supplierId, snap.supplierName, snap.arrivalDayNumber, snap.arrivalTimeMinute, (ShipmentData.ShipmentStatus)snap.status)
                {
                    PlayerOrdered = snap.playerOrdered,
                    IsSalvage = snap.isSalvage,
                    DeliveryFee = snap.deliveryFee,
                    Discount = snap.discount,
                    IsBackfillPending = snap.isBackfillPending
                };
                foreach (var liSnap in snap.lineItems)
                {
                    var li = new ShipmentLineItem(liSnap.skuId, liSnap.quantity, liSnap.unitCost, liSnap.shelfLifeDays)
                    {
                        ReceivedQuantity = liSnap.receivedQuantity,
                        FloorSlotIndex = liSnap.floorSlotIndex,
                        PalletTier = liSnap.palletTier,
                        Dropped = liSnap.dropped,
                        CreditTaken = liSnap.creditTaken,
                        Salvage = (SalvageCondition)liSnap.salvage
                    };
                    shipment.LineItems.Add(li);
                }
                _pendingShipments.Add(shipment);

                // Claim the restored number so a new random PO can't collide with one from the save —
                // two live POs sharing a number would make TrySpawnTruck's duplicate check reject the
                // second one's truck.
                PONumberGenerator.RegisterExisting(shipment.PONumber);
            }

            // Sorts the terminal rows back out into the archive, and — for saves written before the
            // archive existed — is still what clears their backlog of finished POs out of the pending
            // list on first load.
            PurgeCompleted();

            if (_pendingShipments.Count > 0 || _archivedShipments.Count > 0)
                Debug.Log($"[ShipmentService] Restored {_pendingShipments.Count} pending and " +
                          $"{_archivedShipments.Count} archived shipment(s).");
        }
}
}
