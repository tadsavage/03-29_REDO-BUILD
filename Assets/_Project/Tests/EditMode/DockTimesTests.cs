using GameCore.Inventory;
using NUnit.Framework;
using UnityEngine;

public class DockTimesTests
{
    private const int Step = DockScheduleService.BlockMinutes;

    [TestCase(1, 2)] [TestCase(4, 2)] [TestCase(7, 3)] [TestCase(12, 4)] [TestCase(22, 7)]
    public void SlotIsTheSwapPlusSevenMinutesAPallet(int pallets, int steps)
    {
        Assert.AreEqual(steps, DockTimes.SlotBlocks(pallets, Step));
        Assert.AreEqual(steps, DockScheduleService.SpanForPallets(pallets), "the Scheduler must use the same rule");
    }

    [Test] public void AnEmptySlotIsOneStep() => Assert.AreEqual(1, DockTimes.SlotBlocks(0, Step));

    [Test] public void NobodyIsLateSoonerThanBefore()
    {
        for (int p = 0; p <= 40; p++)
        {
            int oldSlot = Mathf.Max(1, Mathf.CeilToInt(p * 19f / Step)) * Step;
            int now = DockTimes.AllowedMinutes(DockTimes.SlotBlocks(p, Step) * Step, p, Step);
            Assert.GreaterOrEqual(now, oldSlot, $"{p} pallets");
        }
    }

    [Test] public void ALongBookingFromAnOldSaveKeepsItsFullTime() => Assert.AreEqual(300, DockTimes.AllowedMinutes(300, 7, Step));

    [Test] public void AShiftFitsFiveSevenPalletTrucks() => Assert.GreaterOrEqual(8 * 60 / (DockTimes.SlotBlocks(7, Step) * Step), 5);
}
