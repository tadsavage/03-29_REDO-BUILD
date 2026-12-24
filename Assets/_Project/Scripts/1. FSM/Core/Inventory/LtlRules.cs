using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GameCore.Services;

namespace GameCore.Inventory
{
    /// <summary>
    /// LTL trucks (Mr Savage, 2026-12-24): a load of 12 pallets or less comes on a truck with a short trailer. It has 10 floor
    /// positions, stacked two high where the pallets are low enough, so nearly every such load fits: only 11 or 12 pallets that are
    /// (almost) all too tall to stack still need the full trailer. The truck itself = Resources/Prefabs/Truck_LTL (built by LtlTruckBuilder).
    /// </summary>
    public static class LtlRules
    {
        public const int MaxPallets = 12;
        /// <summary>Floor positions of the short trailer: 5 down each side.</summary>
        public const int FloorSlots = 10;
        /// <summary>First column (0 = doors .. 5 = nose) that exists on the short trailer.</summary>
        public const int FirstColumn = 1;
        private const int Columns = 6;

        public static bool Fits(int pallets, int floorSpots) => pallets > 0 && pallets <= MaxPallets && floorSpots <= FloorSlots;

        /// <summary>The Nth floor position to fill, nose first in left / right pairs. Sequences 0-9 are the ones an LTL trailer has.</summary>
        public static int DeckSlot(int sequence) => (sequence % 2) * Columns + (Columns - 1) - sequence / 2;

        /// <summary>The pallets of a PO that are really on the truck (short-shipped and already received ones are not).</summary>
        private static List<ShipmentLineItem> Aboard(ShipmentData po) =>
            po?.LineItems == null ? new List<ShipmentLineItem>()
                                  : po.LineItems.Where(li => li != null && !li.Dropped && li.ReceivedQuantity < li.Quantity).ToList();

        /// <summary>True when the PO's pallets carry their planned floor position (one line = one pallet).</summary>
        private static bool Planned(ShipmentData po) => po.LineItems.Count > 0 && po.LineItems[0].FloorSlotIndex >= 0;

        /// <summary>Does this delivery come on an LTL truck? <paramref name="casesPerPallet"/> is only asked for old-style POs without planned positions.</summary>
        public static bool ForShipment(ShipmentData po, System.Func<string, int> casesPerPallet)
        {
            var aboard = Aboard(po);
            if (aboard.Count == 0) return false;
            if (Planned(po)) return Fits(aboard.Count, aboard.Select(li => li.FloorSlotIndex).Distinct().Count());
            int pallets = aboard.Sum(li => Mathf.CeilToInt((li.Quantity - li.ReceivedQuantity) / (float)Mathf.Max(1, casesPerPallet(li.SkuId))));
            return Fits(pallets, pallets);   // heights unknown to the plan: nothing is stacked
        }

        /// <summary>Planned floor position (0-11, laid out for a full trailer) -> the position it takes on the short one. Stacks stay together.</summary>
        public static Dictionary<int, int> Remap(ShipmentData po)
        {
            var map = new Dictionary<int, int>();
            if (po == null || !Planned(po)) return map;
            foreach (int slot in Aboard(po).Select(li => li.FloorSlotIndex).Distinct().OrderBy(s => s)) map[slot] = DeckSlot(map.Count);
            return map;
        }

        /// <summary>Does this pickup come on an LTL truck? No booking or no orders known = the full truck, so nothing can be left behind.</summary>
        public static bool ForAppointment(string appointmentId)
        {
            if (string.IsNullOrEmpty(appointmentId)) return false;
            if (!ServiceLocator.TryGet(out DockScheduleService schedule) || schedule == null) return false;
            if (!ServiceLocator.TryGet(out OrderService orders) || orders == null) return false;
            if (!ServiceLocator.TryGet(out InventoryService inv) || inv == null) return false;
            var ids = schedule.FindById(appointmentId)?.OrderIds;
            if (ids == null || ids.Count == 0) return false;

            int pallets = 0, spots = 0;
            foreach (string id in ids)
            {
                var order = orders.ActiveOrders.FirstOrDefault(o => o.OrderId == id);
                if (order == null) return false;
                var whole = new List<(SkuData sku, int cases)>();
                int wholeCount = 0;
                foreach (var li in order.LineItems)
                {
                    var sku = inv.GetSkuData(li.SkuId);
                    if (sku == null || sku.Ti <= 0 || sku.Hi <= 0) continue;
                    int per = sku.Ti * sku.Hi, n = li.QuantityNeeded / per;
                    if (n > 0) { whole.Add((sku, n * per)); wholeCount += n; }
                }
                int total = orders.PreviewPalletCount(order);
                pallets += total;
                // A case-picked pallet is built close to 1.3 m high, so it is given a floor position of its own.
                spots += TrailerCapacity.Plan(whole).FloorSlotsUsed + Mathf.Max(0, total - wholeCount);
            }
            return Fits(pallets, spots);
        }
    }
}
