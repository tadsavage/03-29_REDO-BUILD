using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameCore.Inventory
{
    /// <summary>What kind of goods an item is. Saved by number in the item files: add new ones at the END.
    /// Not the same as <see cref="PalletData.AreaCategory"/>, which says how cold the goods want it.</summary>
    public enum Commodity { Grocery, Produce, Frozen, Meat, Luxury }

    /// <summary>Everything the game knows about the commodities (Mr Savage, 2026-12-28). Pure, tested.
    /// A vendor deals in ONE commodity, a customer's order asks for ONE commodity.</summary>
    public static class CommodityRules
    {
        public static readonly Commodity[] All = { Commodity.Grocery, Commodity.Produce, Commodity.Frozen, Commodity.Meat, Commodity.Luxury };

        public static string Name(Commodity c) => c.ToString();

        /// <summary>For narrow columns and badges.</summary>
        public static string Code(Commodity c) => c switch
        {
            Commodity.Produce => "PRO", Commodity.Frozen => "FRO", Commodity.Meat => "MEAT", Commodity.Luxury => "LUX", _ => "GRO",
        };

        public static Color Tint(Commodity c) => c switch
        {
            Commodity.Produce => new Color(.36f, .66f, .27f), Commodity.Frozen => new Color(.28f, .62f, .86f),
            Commodity.Meat => new Color(.80f, .30f, .28f), Commodity.Luxury => new Color(.80f, .62f, .22f),
            _ => new Color(.72f, .50f, .30f),
        };

        public static PalletData.AreaCategory Area(Commodity c) => c switch
        {
            Commodity.Produce or Commodity.Meat => PalletData.AreaCategory.Perishable,
            Commodity.Frozen => PalletData.AreaCategory.Frozen,
            _ => PalletData.AreaCategory.Grocery,
        };

        /// <summary>Days a pallet keeps in a warm building, rolled on arrival (both ends included). Cold makes it longer
        /// (CoolingRules: twice at 36 F, up to four times when deep frozen).</summary>
        public static (int min, int max) Life(Commodity c) => c switch
        {
            Commodity.Produce => (3, 5), Commodity.Frozen => (2, 3), Commodity.Meat => (2, 4), Commodity.Luxury => (6, 10),
            _ => (SpoilageRules.MinDays, SpoilageRules.MaxDays),
        };

        /// <summary>Luxury is bought by the case, never by the truck: a full trailer of caviar would break the bank.</summary>
        public static bool SmallOrdersOnly(Commodity c) => c == Commodity.Luxury;

        /// <summary>How often customers ask for it, among the commodities the warehouse deals in.</summary>
        public static int Weight(Commodity c) => c switch { Commodity.Grocery => 5, Commodity.Luxury => 1, _ => 2 };

        /// <param name="roll">0 to 1 (1 excluded).</param>
        public static Commodity PickForOrder(IReadOnlyCollection<Commodity> open, double roll, bool bulk = false)
        {
            var list = All.Where(c => open.Contains(c) && !(bulk && SmallOrdersOnly(c))).ToList();
            if (list.Count == 0) return Commodity.Grocery;
            double at = roll * list.Sum(Weight);
            foreach (var c in list) { at -= Weight(c); if (at < 0) return c; }
            return list[list.Count - 1];
        }
    }

    /// <summary>Which commodities customers may ask for right now. Grocery always. Any other only while the warehouse has it
    /// or has it on order: nobody asks a grocery warehouse for pumpkins. Nothing is saved. HAL blocks: grocery only.</summary>
    public static class CommodityDemand
    {
        public static HashSet<Commodity> Open(InventoryService inv)
        {
            var open = new HashSet<Commodity> { Commodity.Grocery };
            if (inv == null || !AccidentService.Active) return open;
            foreach (var p in inv.GetAllPallets())
                if (p != null && p.Quantity > 0 && !p.IsContaminated && !string.IsNullOrEmpty(p.SkuId)) Add(p.SkuId);
            if (GameCore.Services.ServiceLocator.TryGet<ShipmentService>(out var ships) && ships != null)
                foreach (var s in ships.PendingShipments)
                {
                    if (s == null || (s.Status != ShipmentData.ShipmentStatus.InTransit && s.Status != ShipmentData.ShipmentStatus.Receiving &&
                                      s.Status != ShipmentData.ShipmentStatus.Delayed)) continue;
                    foreach (var li in s.LineItems) if (li != null && !li.Dropped && !string.IsNullOrEmpty(li.SkuId)) Add(li.SkuId);
                }
            return open;

            void Add(string id) { var sku = inv.GetSkuData(id); if (sku != null) open.Add(sku.Commodity); }
        }

        /// <summary>The items one new order (or bulk offer) may be made of: all of one commodity.</summary>
        public static List<SkuData> ForOrder(InventoryService inv, IEnumerable<SkuData> from, System.Random rand, bool bulk, out Commodity picked)
        {
            var c = picked = CommodityRules.PickForOrder(Open(inv), rand.NextDouble(), bulk);
            return from.Where(s => s != null && s.Commodity == c).ToList();
        }

        /// <summary>Dry goods only: the broker, test loads and averages.</summary>
        public static IEnumerable<SkuData> Grocery(this IEnumerable<SkuData> skus) => skus.Where(s => s != null && s.Commodity == Commodity.Grocery);
    }
}
