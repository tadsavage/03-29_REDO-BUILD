using GameCore.Inventory;
using GameCore.Labor;
using NUnit.Framework;

public class PalletCardTextTests
{
    [Test] public void AddressesReadAsPlaces()
    {
        Assert.AreEqual(("01-14-B1", "Rack, aisle 01"), PalletCardText.Address("01-14-B1"));
        Assert.AreEqual(("01-14-00", "Pick face, aisle 01"), PalletCardText.Address("01-14-00"));
        Assert.AreEqual(("Lane 2A", "Door 2 staging"), PalletCardText.Address("2A"));
        Assert.AreEqual(("Lane 12B-3", "Door 12 staging"), PalletCardText.Address("STG12B-3"));
        Assert.AreEqual(("Lane OverflowA-1", "Staging"), PalletCardText.Address("OverflowA-1"));
    }

    [Test] public void NoJobMeansStayingPut()
    {
        var f = new PalletFacts { State = PalletLifecycle.Available, Spot = PalletSpot.Rack, SpotCode = "02-06-A0" };
        Assert.IsNull(PalletCardText.Going(f).job);
        Assert.AreEqual("Staying put", PalletCardText.Going(f).title);
        Assert.AreEqual("In stock. Any order can take it.", PalletCardText.Sentence(f));
    }

    [Test] public void PalletPickNamesTheLaneAndTheDriver()
    {
        var f = new PalletFacts { State = PalletLifecycle.Reserved, Spot = PalletSpot.Rack, SpotCode = "01-14-B1",
            Task = WorkTaskType.PalletPick, TaskStatus = WorkTaskStatus.Assigned, Worker = "Mary Lopez", To = "2A" };
        Assert.AreEqual(("Lane 2A", "Door 2 staging", "Pallet pick"), PalletCardText.Going(f));
        Assert.AreEqual("Mary Lopez is on the way to fetch it.", PalletCardText.Sentence(f));
        f.TaskStatus = WorkTaskStatus.Available;
        StringAssert.Contains("Waiting for a reach truck driver", PalletCardText.Sentence(f));
        f.To = null;
        Assert.AreEqual("No lane yet", PalletCardText.Going(f).sub);
    }

    [Test] public void PutawayHasNoSlotUntilPickup()
    {
        var f = new PalletFacts { State = PalletLifecycle.Available, Spot = PalletSpot.Lane, SpotCode = "1A-3", Task = WorkTaskType.Putaway, TaskStatus = WorkTaskStatus.Available };
        Assert.AreEqual(("The racks", "No slot yet", "Put away"), PalletCardText.Going(f));
        f.Spot = PalletSpot.Forks; f.Machine = "Reach truck"; f.Driver = "Mary Lopez"; f.To = "01-14-B1"; f.State = PalletLifecycle.InTransit;
        Assert.AreEqual(("Reach truck", "Mary Lopez"), PalletCardText.Here(f));
        Assert.AreEqual("01-14-B1", PalletCardText.Going(f).title);
        Assert.AreEqual("Mary Lopez is putting it away.", PalletCardText.Sentence(f));
    }

    [Test] public void UnreceivedPalletSaysSo()
    {
        var f = new PalletFacts { State = PalletLifecycle.Unknown, Spot = PalletSpot.Lane, SpotCode = "1A-3" };
        Assert.AreEqual("NOT RECEIVED", PalletCardText.Stamp(f.State));
        StringAssert.StartsWith("Off the truck", PalletCardText.Sentence(f));
    }

    [Test] public void RackedPalletIsNotOnTheMove()
    {
        var folder = new UnityEngine.GameObject("Inventory"); var forks = new UnityEngine.GameObject("Forks"); var pallet = new UnityEngine.GameObject("p");
        pallet.transform.SetParent(folder.transform);
        Assert.IsTrue(PalletLifecycleResolver.IsAtRest(pallet.transform));
        pallet.transform.SetParent(forks.transform);
        Assert.IsFalse(PalletLifecycleResolver.IsAtRest(pallet.transform));
        UnityEngine.Object.DestroyImmediate(folder); UnityEngine.Object.DestroyImmediate(forks);
    }

    [Test] public void VendorSurvivesTheSaveFormat()
    {
        var back = UnityEngine.JsonUtility.FromJson<PalletSnapshot>(UnityEngine.JsonUtility.ToJson(new PalletSnapshot { palletId = "p", vendorId = "V1" }));
        Assert.AreEqual("V1", back.vendorId);
        Assert.IsTrue(string.IsNullOrEmpty(UnityEngine.JsonUtility.FromJson<PalletSnapshot>("{\"palletId\":\"old\"}").vendorId));
    }
}
