using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GameCore.Economy;
using GameCore.Services;

namespace GameCore.Inventory
{
    /// <summary>One line the Buyer will order.</summary>
    public class BuyLine
    {
        public ItemAvailabilityRow Row;
        public int Pallets;
        public int Cases => Row.CasesPerPallet * Pallets;
        /// <summary>Price change the Buyer found: -0.5 = 50% off (good deal), +0.25 = 25% over (bad deal), 0 = none.</summary>
        public float Deal;
        public int UnitCost => Mathf.Max(1, Mathf.RoundToInt(Row.PurchasePrice * (1f + Deal)));
        public int Cost => UnitCost * Cases;
        public bool GoodDeal => Deal < -0.001f;
        public bool BadDeal => Deal > 0.001f;
        /// <summary>True when a Buyer I slipped on this line (ordered a pallet too few).</summary>
        public bool Slipped;
    }

    /// <summary>One purchase order the Buyer will raise.</summary>
    public class BuyPo
    {
        public string VendorId, VendorName;
        public List<BuyLine> Lines = new();
        public bool PaddedToMinimum;
        public int MinimumCases;
        public int MinimumDollars;
        public int Cost => Lines.Sum(l => l.Cost);
        public int TotalCases => Lines.Sum(l => l.Cases);
        /// <summary>True when even after topping up and trimming to one trailer this PO is under the vendor's minimum (cases or dollars), so
        /// the vendor would not release it. The Buyer asks the player: rush it anyway, or order it by hand on the Purchasing screen.</summary>
        public bool BelowMinimum => (MinimumCases > 0 && TotalCases < MinimumCases) || (MinimumDollars > 0 && Cost < MinimumDollars);
        /// <summary>Set when the player chose RUSH ORDER for a PO that was below the vendor's minimum.</summary>
        public bool Rush;
        /// <summary>Set when the player chose to order this one by hand.</summary>
        public bool LeftForManual;
        public string PoNumber;      // set once placed
        public string Failure;       // set when it could not be placed
        public List<string> OrderIds = new();   // the customer orders this PO is bought for
        public string Booking;       // plain words: where the PO was slotted ("Door 1, day 3 at 10:00"), set by BookAtOrderDoor
        public string BookingFailure; // why it stayed in the unscheduled pool
    }

    /// <summary>What "Order for me" will do for a set of customer orders.</summary>
    public class BuyPlan
    {
        public List<BuyPo> Pos = new();
        public List<string> Notes = new();      // plain-words remarks (nothing needed, no vendor sells X, ...)
        public int TotalCost => Pos.Sum(p => p.Cost);
        public bool IsEmpty => Pos.Count == 0;
    }

    /// <summary>
    /// The Buyer's brain: works out what a set of outbound orders still needs bought, and raises the purchase orders.
    ///
    /// Per SKU the shortfall is exactly what the Item Listing's Potential Scratches column shows (owed to every open order, less
    /// what is on the shelf and on open POs), limited to the SKUs the chosen orders contain, rounded UP to whole pallets (vendors
    /// only sell pallets). One PO per vendor, topped up to the vendor's minimum, trimmed to one trailer. Buyer I now and then
    /// slips and orders a pallet too few on a line; Buyer II never does.
    /// </summary>
    public static class OrderBuyPlanner
    {
        /// <summary>Cases still to buy per SKU, for the SKUs the chosen orders contain. The need is pooled across ALL open orders:
        /// what every order owes of that SKU, less the shelf and the open POs.</summary>
        static Dictionary<string, int> ShortBy(HashSet<string> ids, OrderService orders, List<ItemAvailabilityRow> rows)
        {
            var result = new Dictionary<string, int>();
            var owed = new Dictionary<string, List<(string order, int qty)>>();
            foreach (var o in orders.ActiveOrders)
            {
                if (o == null || o.Status == OrderData.OrderStatus.Shipped || o.Status == OrderData.OrderStatus.Cancelled) continue;
                foreach (var li in o.LineItems)
                {
                    if (li == null || string.IsNullOrEmpty(li.SkuId) || li.QuantityRemaining <= 0) continue;
                    if (!owed.TryGetValue(li.SkuId, out var list)) owed[li.SkuId] = list = new List<(string, int)>();
                    list.Add((o.OrderId, li.QuantityRemaining));
                }
            }
            foreach (var row in rows)
            {
                if (!owed.TryGetValue(row.SkuId, out var entries) || !entries.Any(e => ids.Contains(e.order))) continue;
                // One pool per SKU (Tad, 2026-12-14): when she buys an item she buys EVERY case owed to ALL open orders for it, less the
                // shelf and the open POs, so the item turns orange on the Scheduler and comes on one truck instead of one per order.
                int totalOwed = entries.Sum(e => e.qty);
                int shortBy = totalOwed - (row.OnHand + row.Inbound);
                if (shortBy > 0) result[row.SkuId] = shortBy;
            }
            return result;
        }

        /// <summary>True when the chosen orders still have a SKU that is short AND a vendor sells it.
        /// The same test <see cref="Plan"/> uses, without the dice, so the Scheduler's BUY IT FOR ME button can show "all covered"
        /// once the Buyer's purchase orders exist.</summary>
        public static bool NeedsBuying(IEnumerable<string> orderIds)
        {
            if (!ServiceLocator.TryGet(out OrderService orders) || orders == null) return false;
            var ids = new HashSet<string>(orderIds ?? Enumerable.Empty<string>());
            var rows = ItemAvailability.Build();
            var need = ShortBy(ids, orders, rows);
            foreach (var row in rows)
                if (need.ContainsKey(row.SkuId) && row.VendorId != null && row.CasesPerPallet > 0) return true;
            return false;
        }

        /// <summary>Most trailers ONE vendor may need for one click (a safety stop; a normal order is 1). There is no cap on the number of
        /// vendors: one click buys EVERY case the order is short (Tad, 2026-12-14), one purchase order per vendor because a PO is one vendor.</summary>
        public const int MaxPosPerClick = 8;

        public static BuyPlan Plan(IEnumerable<string> orderIds, int buyerLevel, System.Random rng = null)
        {
            var plan = new BuyPlan();
            rng ??= new System.Random();
            if (!ServiceLocator.TryGet(out OrderService orders) || orders == null) return plan;

            var ids = new HashSet<string>(orderIds ?? Enumerable.Empty<string>());
            bool anyOwed = orders.ActiveOrders.Any(o => o != null && ids.Contains(o.OrderId) && o.LineItems.Any(li => li != null && li.QuantityRemaining > 0));
            if (!anyOwed) { plan.Notes.Add("Nothing on this order is left to pick, so there is nothing to buy."); return plan; }

            var rows = ItemAvailability.Build();
            var need = ShortBy(ids, orders, rows);

            var lines = new List<BuyLine>();
            foreach (var row in rows)
            {
                if (!need.TryGetValue(row.SkuId, out int shortBy)) continue;
                if (row.VendorId == null || row.CasesPerPallet <= 0)
                {
                    plan.Notes.Add($"No vendor sells {row.Description} right now, so I could not cover it.");
                    continue;
                }
                int pallets = Mathf.Max(1, Mathf.CeilToInt(shortBy / (float)row.CasesPerPallet));
                var line = new BuyLine { Row = row, Pallets = pallets };
                // No quantity slips any more (Tad, 2026-12-14): a Buyer I used to order a pallet short on about 1 line in 5, so one click
                // never covered the whole order and BUY IT FOR ME had to be pressed twice. One click buys everything; Buyer I vs II is
                // now only about the prices she finds (RollDeal).
                RollDeal(line, buyerLevel, rng);
                lines.Add(line);
            }
            if (lines.Count == 0 && plan.Notes.Count == 0) plan.Notes.Add("Everything this order needs is already on the shelf or on the way.");

            var registry = VendorRegistry.Load();
            foreach (var g in lines.GroupBy(l => l.Row.VendorId))
            {
                var vendor = registry != null ? registry.GetById(g.Key) : null;
                string vName = vendor != null ? vendor.DisplayName : g.Key;
                int minCases = vendor != null ? vendor.MinimumOrderCases : 0;
                int minDollars = vendor != null ? vendor.MinimumOrderDollars : 0;

                // Fill the first trailer, whatever did not fit goes on the next (a vendor's goods rarely need more than one).
                var todo = g.ToList();
                for (int trailer = 0; trailer < MaxPosPerClick && todo.Count > 0; trailer++)
                {
                    var fit = TrailerCapacity.TrimToFit(todo.Select(l => (l.Row.Sku, l.Cases)).ToList());
                    var po = new BuyPo { VendorId = g.Key, VendorName = vName, MinimumCases = minCases, MinimumDollars = minDollars };
                    po.OrderIds.AddRange(ids);
                    var rest = new List<BuyLine>();
                    foreach (var l in todo)
                    {
                        int fitCases = 0;
                        foreach (var f in fit) if (f.sku.SkuId == l.Row.SkuId) fitCases += f.cases;
                        int fitPallets = Mathf.Min(l.Pallets, fitCases / Mathf.Max(1, l.Row.CasesPerPallet));
                        if (fitPallets > 0)
                            po.Lines.Add(new BuyLine { Row = l.Row, Pallets = fitPallets, Deal = l.Deal, Slipped = l.Slipped });
                        if (l.Pallets - fitPallets > 0)
                            rest.Add(new BuyLine { Row = l.Row, Pallets = l.Pallets - fitPallets, Deal = l.Deal, Slipped = l.Slipped });
                    }
                    if (po.Lines.Count == 0) break;
                    // Top up to the vendor's minimum with extra pallets of SKUs already on the PO (the surplus stays in stock).
                    int have = po.Lines.Sum(l => l.Cases);
                    var before = po.Lines.Select(l => l.Pallets).ToList();
                    // (cases AND dollars: the Purchasing screen holds a dispatch back until both minimums are met)
                    for (int guard = 0; (have < po.MinimumCases || po.Cost < po.MinimumDollars) && guard < 400; guard++)
                    {
                        var l = po.Lines[guard % po.Lines.Count];
                        l.Pallets++; have += l.Row.CasesPerPallet; po.PaddedToMinimum = true;
                        if (TrailerCapacity.Plan(po.Lines.Select(x => (x.Row.Sku, x.Cases)).ToList()).OverCapacity)
                        {
                            // The minimum cannot be reached inside one trailer: undo the padding. The PO stays BelowMinimum and the
                            // player is asked (rush it as it is, or order by hand).
                            for (int k = 0; k < po.Lines.Count; k++) po.Lines[k].Pallets = before[k];
                            po.PaddedToMinimum = false;
                            break;
                        }
                    }
                    var fit2 = TrailerCapacity.TrimToFit(po.Lines.Select(l => (l.Row.Sku, l.Cases)).ToList());
                    po.Lines = po.Lines.Where(l => fit2.Any(f => f.sku.SkuId == l.Row.SkuId)).ToList();
                    if (po.Lines.Count > 0) plan.Pos.Add(po);
                    todo = rest;
                }
                if (todo.Count > 0)
                    plan.Notes.Add($"{vName}: more than {MaxPosPerClick} trailers' worth is needed, so I left the rest for another click.");
            }
            if (plan.Pos.Count > 0 && ServiceLocator.TryGet(out MoneyService cashSvc) && cashSvc != null && plan.TotalCost > cashSvc.CurrentCapital)
                plan.Notes.Add($"Heads up: the whole order costs ${plan.TotalCost:N0} and you have ${cashSvc.CurrentCapital:N0}, so the later purchase orders will not go through.");
            if (plan.Pos.Count > 1)
                plan.Notes.Add($"This order needs goods from {plan.Pos.Select(p => p.VendorId).Distinct().Count()} vendors, so it comes on {plan.Pos.Count} trailers (a purchase order covers one vendor).");
            return plan;
        }

        /// <summary>Buyer I: finds a deal on 25% of lines, 35% of those are bad (10-35% over), the rest 10-30% off.
        /// Buyer II: deals on 40% of lines, only 10% bad, good ones 15-50% off.</summary>
        static void RollDeal(BuyLine line, int level, System.Random rng)
        {
            float dealChance = level >= 2 ? 0.40f : 0.25f;
            float badShare = level >= 2 ? 0.10f : 0.35f;
            if (rng.NextDouble() >= dealChance) return;
            if (rng.NextDouble() < badShare) line.Deal = Mathf.Lerp(0.10f, 0.35f, (float)rng.NextDouble());
            else line.Deal = -(level >= 2 ? Mathf.Lerp(0.15f, 0.50f, (float)rng.NextDouble()) : Mathf.Lerp(0.10f, 0.30f, (float)rng.NextDouble()));
            line.Deal = Mathf.Round(line.Deal * 20f) / 20f;   // whole 5% steps read cleanly in the log
            if (Mathf.Abs(line.Deal) < 0.05f) line.Deal = line.Deal < 0 ? -0.05f : 0.05f;
        }

        /// <summary>Pink Systems Log line for a deal the Buyer found (nothing for a line without one).</summary>
        public static void AnnounceDeal(BuyLine l, string buyerName, int level)
        {
            if (l == null || (!l.GoodDeal && !l.BadDeal)) return;
            int pct = Mathf.RoundToInt(Mathf.Abs(l.Deal) * 100f);
            string who = $"{buyerName} {BuyerService.Title(level)}";
            string msg = l.GoodDeal
                ? $"{who} found a great deal on {l.Row.Description}, {pct}% off."
                : $"{who} got a bad deal on {l.Row.Description}, {pct}% over the usual price.";
            SystemsLogWindow.Log(msg, new Color(1f, 0.45f, 0.78f));
        }

        /// <summary>Raises one planned PO. Returns true when it was placed (po.PoNumber set); otherwise po.Failure says why.</summary>
        public static bool Place(BuyPo po)
        {
            if (po == null || po.Lines.Count == 0) return false;
            if (!ServiceLocator.TryGet(out ShipmentService ship) || ship == null ||
                !ServiceLocator.TryGet(out SimulationTimeService time) || time == null ||
                !ServiceLocator.TryGet(out MoneyService money) || money == null) { po.Failure = "Services are not ready."; return false; }

            if (po.Cost > money.CurrentCapital) { po.Failure = $"Not enough cash for {po.VendorName} (${po.Cost:N0})."; return false; }

            var plan = TrailerCapacity.Plan(po.Lines.Select(l => (l.Row.Sku, l.Cases)).ToList());
            if (plan.OverCapacity) { po.Failure = "It would not fit one trailer."; return false; }
            var items = new List<ShipmentLineItem>();
            foreach (var p in plan.Pallets)
            {
                var line = po.Lines.First(l => l.Row.SkuId == p.SkuId);
                items.Add(new ShipmentLineItem(p.SkuId, p.Cases, line.UnitCost, line.Row.Sku.ShelfLifeDays) { FloorSlotIndex = p.FloorSlot, PalletTier = p.Tier });
            }
            if (items.Count == 0) { po.Failure = "Nothing to order."; return false; }

            var made = ship.CreatePlayerPurchaseOrder(OrderNumberGenerator.GetNext('I', 'G', time.Day), po.VendorId, po.VendorName, items, time.Day, 0);
            if (made == null) { po.Failure = "The purchase order could not be created."; return false; }
            po.PoNumber = made.PONumber;
            return true;
        }

        /// <summary>Slots a placed PO into the dock schedule at the SAME DOOR as the order it was bought for, in the next free time
        /// (a couple of hours ahead so the truck has time to drive in). Stopgap until a dock planner does this. Sets po.Booking on
        /// success, otherwise po.BookingFailure (the PO then simply waits in the unscheduled pool).</summary>
        public static bool BookAtOrderDoor(BuyPo po)
        {
            if (po == null || string.IsNullOrEmpty(po.PoNumber)) return false;
            if (!ServiceLocator.TryGet(out DockScheduleService dock) || dock == null) { po.BookingFailure = "There is no dock schedule."; return false; }
            var appt = dock.FindForPo(po.PoNumber);
            if (appt == null) { po.BookingFailure = "The PO has no dock appointment to place."; return false; }

            int door = 0;
            ServiceLocator.TryGet(out OrderService orders);
            foreach (var id in po.OrderIds)
            {
                var o = orders?.ActiveOrders.FirstOrDefault(x => x != null && x.OrderId == id);
                if (o != null && o.AssignedDoorNumber > 0) { door = o.AssignedDoorNumber; break; }
                var oa = dock.FindForOrder(id);
                if (oa != null && oa.DoorNumber > 0) { door = oa.DoorNumber; break; }
            }
            var doors = dock.OutboundDoors();
            if (door <= 0 || !doors.Contains(door)) door = doors.Count > 0 ? doors[0] : 0;
            if (door <= 0) { po.BookingFailure = "No dock door can take a delivery."; return false; }

            int leadBlocks = 2 * 60 / DockScheduleService.BlockMinutes;   // two hours: the truck is sent two hours ahead of its slot
            int startDay = dock.CurrentDay, startBlock = dock.CurrentBlock + leadBlocks;
            // Never book a delivery when nobody is on shift to unload it (Tad, 2026-12-19), and look first for a slot whose crew is
            // not already busy with other trailers (DockStaffing weighs the trailers booked in each half hour against the crew on
            // shift: the same answer the Scheduler's crew strip shows). Pass 0 = room to spare; pass 1 = a stretched crew is
            // accepted when the next few days have nothing better. An unstaffed slot is never taken.
            int skippedNobody = 0, skippedBusy = 0;
            string firstSkip = null;
            var buyerColor = new Color(1f, 0.45f, 0.78f);
            for (int pass = 0; pass < 2; pass++)
            for (int d = startDay; d <= startDay + 4; d++)
            {
                int first = d == startDay ? startBlock : 0;
                for (int b = Mathf.Max(0, first); b < DockScheduleService.BlocksPerDay; b++)
                {
                    if (!DockScheduleService.FitsDay(b, appt.SpanBlocks)) break;
                    if (dock.DoorBusy(d, b, appt.SpanBlocks, door, appt.Id)) continue;
                    if (!DockStaffing.AutoBookAllowed(appt.Kind, d, b, appt.SpanBlocks, appt.Id, pass == 1, out string staffWhy, out bool busy))
                    {
                        if (pass == 0) { if (busy) skippedBusy++; else skippedNobody++; firstSkip ??= staffWhy; }
                        continue;
                    }
                    if (dock.TryMoveToDoor(appt.Id, d, b, door, out _))
                    {
                        po.Booking = $"Door {door}, day {d} at {DockScheduleService.BlockLabel(b)}";
                        if (busy)
                            SystemsLogWindow.Log($"Buyer found no slot with crew to spare for PO {po.PoNumber} in the next few days and booked {po.Booking}, where the crew is stretched ({staffWhy}). Add dock crew in the Shift Manager.", buyerColor);
                        else if (skippedNobody + skippedBusy > 0)
                            SystemsLogWindow.Log($"Buyer skipped {skippedNobody + skippedBusy} slot(s) for PO {po.PoNumber} ({skippedNobody} with nobody on shift to unload it, {skippedBusy} with the crew already busy; first: {firstSkip}) and booked {po.Booking} instead.", buyerColor);
                        else if (!string.IsNullOrEmpty(staffWhy))
                            SystemsLogWindow.Log($"Buyer booked PO {po.PoNumber} at {po.Booking}, but {staffWhy}. Hire a Receiver and a Dock Stocker (Hiring Board).", buyerColor);
                        return true;
                    }
                }
            }
            if (skippedNobody + skippedBusy > 0)
            {
                po.BookingFailure = $"Nobody is on shift to unload it at door {door} in the next few days ({firstSkip}). Check the Shift Manager.";
                SystemsLogWindow.Log($"Buyer skipped {skippedNobody + skippedBusy} slot(s) for PO {po.PoNumber}: nobody on shift to unload it. Left in the unscheduled pool.", buyerColor);
            }
            else po.BookingFailure = $"Door {door} has no free slot in the next few days.";
            return false;
        }
    }
}
