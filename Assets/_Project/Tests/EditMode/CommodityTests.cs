using System.Collections.Generic;
using System.Linq;
using GameCore.Gameplay.Cases;
using GameCore.Inventory;
using NUnit.Framework;
using UnityEngine;

namespace GameCore.Tests
{
    /// <summary>Commodities: grocery, produce, frozen, meat, luxury (2026-12-28).</summary>
    public class CommodityTests
    {
        private static SkuData[] Skus => Resources.LoadAll<SkuData>("Resource_SOs/SKUs");

        [Test]
        public void EveryItemNumber_IsUsedOnce_AndEveryCatalogItemExists()
        {
            var numbers = Skus.Select(s => s.ItemNumber).ToList();
            Assert.AreEqual(numbers.Count, numbers.Distinct().Count());
            foreach (var i in CommodityCatalog.Items) Assert.Contains(i.Number, numbers, i.Name);
        }

        [Test]
        public void OldItems_AreStillGroceries()
        {
            foreach (var s in Skus.Where(s => CommodityCatalog.Get(s.ItemNumber) == null)) Assert.AreEqual(Commodity.Grocery, s.Commodity, s.name);
        }

        [Test]
        public void NewItems_HaveEverything_AndTheirPalletFitsTruckAndRack()
        {
            foreach (var s in Skus.Where(s => s.Commodity != Commodity.Grocery))
            {
                Assert.Greater(s.CaseWeight, 0f, s.name); Assert.Greater(s.SellValue, s.BuyValue, s.name);
                Assert.IsNotNull(s.Prefab, s.name); Assert.IsNotNull(s.Icon, s.name);
                Assert.AreEqual(CommodityRules.Area(s.Commodity), s.StorageArea, s.name);
                Assert.LessOrEqual(s.PltHeight, 1.45f, s.name);
                Assert.LessOrEqual(s.Ti * s.Hi * s.CaseWeight, 2500f, s.name);
                bool gaylord = CommodityCatalog.Get(s.ItemNumber).Pack == CasePack.Gaylord;
                if (gaylord) Assert.AreEqual(1, s.Ti * s.Hi, s.name); else Assert.GreaterOrEqual(s.Ti, 5, s.name);
                Assert.AreEqual(CommodityCatalog.Ti(new Vector3(s.CaseWidth, s.CaseHeight, s.CaseLength)), s.Ti, s.name + " Ti");
            }
        }

        [Test]
        public void EveryCaseModel_IsExactlyAsBigAsItsItemSays_AndCheapToDraw()
        {
            foreach (var s in Skus.Where(s => s.Commodity != Commodity.Grocery))
            {
                var mesh = s.Prefab.GetComponent<MeshFilter>().sharedMesh; var b = mesh.bounds;
                Assert.Less((b.size - new Vector3(s.CaseWidth, s.CaseHeight, s.CaseLength)).magnitude, .002f, s.name);
                Assert.Less(Mathf.Abs(b.min.y), .001f, s.name);
                Assert.LessOrEqual(mesh.triangles.Length / 3, CaseOpenModel.MostTriangles, s.name);
                foreach (var n in mesh.normals) Assert.Greater(n.sqrMagnitude, .9f, s.name + " normal");
            }
        }

        [Test]
        public void ABuriedOpenCase_KeepsItsBox_AndLosesOnlyItsGoods()
        {
            foreach (var i in CommodityCatalog.Items.Where(i => i.Fresh != null))
            {
                var s = Skus.First(k => k.ItemNumber == i.Number);
                var full = s.Prefab.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsTrue(CaseOpenModel.IsOpenCase(full, s.Prefab.GetComponent<MeshRenderer>().sharedMaterial), i.Name);
                var box = CaseOpenModel.BoxOnly(full);
                Assert.AreEqual(28, box.triangles.Length / 3);
                Assert.Less((box.bounds.size - full.bounds.size).magnitude, .001f, i.Name);
            }
        }

        [Test]
        public void EveryVendor_DealsInOneCommodity_AndEveryItemHasAVendor()
        {
            var vendors = Resources.Load<VendorRegistry>(VendorRegistry.ResourcePath).AllVendors;
            foreach (var v in vendors.Where(v => v.Catalogue.Count > 0)) Assert.AreEqual(1, v.Catalogue.Where(e => e?.Sku != null).Select(e => e.Sku.Commodity).Distinct().Count(), v.name);
            foreach (var i in CommodityCatalog.Items) Assert.IsTrue(vendors.Any(v => v.Carries(i.Number.ToString())), i.Name);
            foreach (var c in CommodityRules.All) Assert.GreaterOrEqual(vendors.Count(v => v.Commodity == c), 2, c.ToString());
        }

        [Test]
        public void CustomersOnlyAskForWhatTheWarehouseDealsIn()
        {
            var dry = new HashSet<Commodity> { Commodity.Grocery };
            var some = new HashSet<Commodity> { Commodity.Grocery, Commodity.Produce, Commodity.Luxury };
            var seen = new HashSet<Commodity>();
            for (double r = 0; r < 1; r += .01)
            {
                Assert.AreEqual(Commodity.Grocery, CommodityRules.PickForOrder(dry, r));
                seen.Add(CommodityRules.PickForOrder(some, r));
                Assert.AreNotEqual(Commodity.Luxury, CommodityRules.PickForOrder(some, r, bulk: true));
            }
            CollectionAssert.AreEquivalent(some, seen);
        }

        [Test]
        public void ShippedPallets_AreWhatStandsOnTheTrailer_EvenIfTheLoaderReportsLate()
        {
            Assert.AreEqual(4, OrderService.PalletsThatShipped(0, 4));
            Assert.AreEqual(4, OrderService.PalletsThatShipped(4, 4));
            Assert.AreEqual(30, OrderService.PalletsThatShipped(30, 8));
        }

        [Test]
        public void GroceriesKeepTheirOldLife_FreshGoodsTurnSooner()
        {
            Assert.AreEqual((SpoilageRules.MinDays, SpoilageRules.MaxDays), CommodityRules.Life(Commodity.Grocery));
            foreach (var c in new[] { Commodity.Produce, Commodity.Frozen, Commodity.Meat }) Assert.Less(CommodityRules.Life(c).max, SpoilageRules.MaxDays);
        }
    }
}
