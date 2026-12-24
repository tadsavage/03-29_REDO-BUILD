using System.Linq;
using GameCore.Inventory;
using NUnit.Framework;

public class LtlRulesTests
{
    private static ShipmentData Po(params (int slot, int tier)[] pallets)
    {
        var po = new ShipmentData("PO_TEST", "v", "Vendor", 1, 0);
        po.LineItems.Clear();
        foreach (var (slot, tier) in pallets)
            po.LineItems.Add(new ShipmentLineItem("A", 10, 1, 30) { FloorSlotIndex = slot, PalletTier = tier });
        return po;
    }

    [Test] public void TwelveStackedPalletsFitThirteenDoNot()
    {
        var twelve = Enumerable.Range(0, 12).Select(i => (i / 2, i % 2)).ToArray();
        Assert.IsTrue(LtlRules.ForShipment(Po(twelve), _ => 10));
        Assert.IsFalse(LtlRules.ForShipment(Po(twelve.Append((6, 0)).ToArray()), _ => 10));
    }

    [Test] public void ElevenTallPalletsNeedTheFullTrailer() =>
        Assert.IsFalse(LtlRules.ForShipment(Po(Enumerable.Range(0, 11).Select(i => (i, 0)).ToArray()), _ => 10));

    [Test] public void PalletsThatMissedTheTruckDoNotCount()
    {
        var po = Po(Enumerable.Range(0, 11).Select(i => (i, 0)).ToArray());
        po.LineItems[3].Dropped = true;
        Assert.IsTrue(LtlRules.ForShipment(po, _ => 10));
    }

    [Test] public void OldPosCountPalletsByCases()
    {
        var po = Po((-1, 0));
        po.LineItems[0].Quantity = 100;
        Assert.IsTrue(LtlRules.ForShipment(po, _ => 10));
        po.LineItems[0].Quantity = 101;
        Assert.IsFalse(LtlRules.ForShipment(po, _ => 10));
    }

    [Test] public void EveryStackLandsOnAPositionTheShortTrailerHas()
    {
        var map = LtlRules.Remap(Po(Enumerable.Range(0, 12).Select(i => (i < 4 ? i / 2 : i - 2, i < 4 ? i % 2 : 0)).ToArray()));
        Assert.AreEqual(10, map.Values.Distinct().Count());
        Assert.IsTrue(map.Values.All(s => s >= 0 && s < 12 && s % 6 >= LtlRules.FirstColumn));
    }

    [Test] public void NoLoadIsNotAnLtl()
    {
        Assert.IsFalse(LtlRules.ForShipment(null, _ => 10));
        Assert.IsFalse(LtlRules.Fits(0, 0));
    }
}
