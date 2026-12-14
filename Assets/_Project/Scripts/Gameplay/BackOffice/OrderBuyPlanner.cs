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
        public int Cost => Lines.Sum(l => l.Cost);
        public string PoNumber;      // set once placed
        public string Failure;       // set when it could not be placed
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
        /// <summary>True when the chosen orders still have a SKU that is short (owed, less shelf, less open POs) AND a vendor sells it.
        /// The same test <see cref="Plan"/> uses, without the dice, so the Scheduler's BUY IT FOR ME button can show "all covered"
        /// the moment the Buyer's purchase orders exist (they count as inbound at once).</summary>
        public static bool NeedsBuying(IEnumerable<string> orderIds)
        {
            if (!ServiceLocator.TryGet(out OrderService orders) || orders == null) return false;
            var ids = new HashSet<string>(orderIds ?? Enumerable.Empty<string>());
            var skus = new HashSet<string>();
            foreach (var o in orders.ActiveOrders)
                if (o != null && ids.Contains(o.OrderId))
                    foreach (var li in o.LineItems)
                        if (li != null && !string.IsNullOrEmpty(li.SkuId) && li.QuantityRemaining > 0) skus.Add(li.SkuId);
            if (skus.Count == 0) return false;
            foreach (var row in ItemAvailability.Build())
                if (skus.Contains(row.SkuId) && row.VendorId != null && row.CasesPerPallet > 0 && row.Pending - row.OnHand - row.Inbound > 0) return true;
            return false;
        }

        public static BuyPlan Plan(IEnumerable<string> orderIds, int buyerLevel, System.Random rng = null)
        {
            var plan = new BuyPlan();
            rng ??= new System.Random();
            if (!ServiceLocator.TryGet(out OrderService orders) || orders == null) return plan;

            var ids = new HashSet<string>(orderIds ?? Enumerable.Empty<string>());
            var skus = new HashSet<string>();
            foreach (var o in orders.ActiveOrders)
                if (o != null && ids.Contains(o.OrderId))
                    foreach (var li in o.LineItems)
                        if (li != null && !string.IsNullOrEmpty(li.SkuId) && li.QuantityRemaining > 0) skus.Add(li.SkuId);
            if (skus.Count == 0) { plan.Notes.Add("Nothing on this order is left to pick, so there is nothing to buy."); return plan; }

            var lines = new List<BuyLine>();
            foreach (var row in ItemAvailability.Build())
            {
                if (!skus.Contains(row.SkuId)) continue;
                int shortBy = row.Pending - row.OnHand - row.Inbound;
                if (shortBy <= 0) continue;
                if (row.VendorId == null || row.CasesPerPallet <= 0)
                {
                    plan.Notes.Add($"No vendor sells {row.Description} right now, so I could not cover it.");
                    continue;
                }
                int pallets = Mathf.Max(1, Mathf.CeilToInt(shortBy / (float)row.CasesPerPallet));
                var line = new BuyLine { Row = row, Pallets = pallets };
                if (buyerLevel == 1 && rng.NextDouble() < BuyerService.LevelOneMistakeChance)
                {
                    line.Pallets = Mathf.Max(0, pallets - 1);
                    line.Slipped = true;
                    if (line.Pallets == 0) continue;
                }
                RollDeal(line, buyerLevel, rng);
                lines.Add(line);
            }
            if (lines.Count == 0 && plan.Notes.Count == 0) plan.Notes.Add("Everything this order needs is already on the shelf or on the way.");

            var registry = VendorRegistry.Load();
            foreach (var g in lines.GroupBy(l => l.Row.VendorId))
            {
                var vendor = registry != null ? registry.GetById(g.Key) : null;
                var po = new BuyPo { VendorId = g.Key, VendorName = vendor != null ? vendor.DisplayName : g.Key, MinimumCases = vendor != null ? vendor.MinimumOrderCases : 0 };
                po.Lines.AddRange(g);
                // Top up to the vendor's minimum with extra pallets of SKUs already on the PO (the surplus stays in stock).
                int have = po.Lines.Sum(l => l.Cases);
                for (int guard = 0; have < po.MinimumCases && guard < 60; guard++)
                {
                    var l = po.Lines[guard % po.Lines.Count];
                    l.Pallets++; have += l.Row.CasesPerPallet; po.PaddedToMinimum = true;
                }
                // One trailer per PO: trim what does not fit.
                var fit = TrailerCapacity.TrimToFit(po.Lines.Select(l => (l.Row.Sku, l.Cases)).ToList());
                po.Lines = po.Lines.Where(l => fit.Any(f => f.sku.SkuId == l.Row.SkuId)).ToList();
                if (po.Lines.Count > 0) plan.Pos.Add(po);
            }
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
    }
}
