using System.Linq;
using GameCore.Inventory;
using GameCore.Labor;
using NUnit.Framework;

public class WasteRulesTests
{
    private static WasteState At(DumpsterStage s, int fill) => new WasteState { stage = (int)s, door = 2, fill = fill };

    [Test] public void PalletsOnTheWayTakeUpRoom()
    {
        Assert.IsTrue(WasteRules.RoomFor(At(DumpsterStage.Here, 8), 1));
        Assert.IsFalse(WasteRules.RoomFor(At(DumpsterStage.Here, 8), 2));
        Assert.IsFalse(WasteRules.RoomFor(At(DumpsterStage.Coming, 0), 0));
        Assert.IsFalse(WasteRules.RoomFor(At(DumpsterStage.Going, 3), 0));
    }

    [Test] public void APalletAtTheDoorStillGoesInWhenItIsAboutToLeave()
    {
        Assert.IsTrue(WasteRules.TakesPallet(At(DumpsterStage.Going, 3)));
        Assert.IsFalse(WasteRules.TakesPallet(At(DumpsterStage.Here, WasteRules.Capacity)));
        Assert.IsFalse(WasteRules.TakesPallet(At(DumpsterStage.None, 0)));
    }

    [Test] public void EveryPalletHasItsOwnSpot() =>
        Assert.AreEqual(WasteRules.Capacity, Enumerable.Range(0, WasteRules.Capacity).Select(WasteRules.Spot).Distinct().Count());

    [Test] public void SavesAreCleaned()
    {
        Assert.AreEqual(0, WasteRules.Clean(null).stage);
        Assert.AreEqual(0, WasteRules.Clean(new WasteState { stage = 2, door = 0, fill = 4 }).stage);
        Assert.AreEqual(WasteRules.Capacity, WasteRules.Clean(At(DumpsterStage.Here, 99)).fill);
        Assert.AreEqual(6, WasteRules.Clean(At(DumpsterStage.Here, 6)).fill);
        Assert.AreEqual(0, WasteRules.Clean(At(DumpsterStage.Coming, 6)).fill);
    }

    [Test] public void TheCardSaysRottenAndWhereItGoes()
    {
        var f = new PalletFacts { State = PalletLifecycle.Reserved, Rotten = true, Spot = PalletSpot.Rack, Task = WorkTaskType.Dump, TaskStatus = WorkTaskStatus.Available };
        Assert.AreEqual("ROTTEN", PalletCardText.Stamp(f));
        StringAssert.Contains("no dumpster", PalletCardText.Sentence(f));
        f.DumpDoor = 3; f.DumpReady = true;
        Assert.AreEqual(("Dumpster", "Door 3", "Dump"), PalletCardText.Going(f));
        StringAssert.Contains("Waiting for a reach truck", PalletCardText.Sentence(f));
    }
}
