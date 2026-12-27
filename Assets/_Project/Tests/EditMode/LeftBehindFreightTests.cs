using System.Collections.Generic;
using GameCore.Labor;
using NUnit.Framework;

public class LeftBehindFreightTests
{
    private static string Order(params (bool putOff, int deadline, int door, string lane)[] jobs)
    {
        var list = new List<(bool putOff, int deadline, int door, string lane)>(jobs);
        list.Sort(LoadJobOrder.Compare);
        return string.Join(" ", list.ConvertAll(j => j.door + j.lane));
    }

    // OG2287 (deadline 21:23) in 2D and 2E, OG2288 (22:00) in 1B and 2C.
    [Test] public void TheEarlierTrailerComesFirst() => Assert.AreEqual("2D 2E 1B 2C", Order((false, 1320, 1, "B"), (false, 1283, 2, "E"), (false, 1320, 2, "C"), (false, 1283, 2, "D")));
    [Test] public void OneTrailerIsEmptiedLaneByLane() => Assert.AreEqual("1A 1B 2A", Order((false, 5, 2, "A"), (false, 5, 1, "B"), (false, 5, 1, "A")));
    [Test] public void ALaneThatFailedWaits() => Assert.AreEqual("1B 2D", Order((true, 1283, 2, "D"), (false, 1320, 1, "B")));

    [Test] public void ClockingOutWaitsForTheJobInHand()
    {
        Assert.IsTrue(ShiftDutyService.FinishesJob(44, false));
        Assert.IsFalse(ShiftDutyService.FinishesJob(45, false));
    }

    [Test] public void NobodyWalksAwayFromALoadedMachineAt45Minutes()
    {
        Assert.IsTrue(ShiftDutyService.FinishesJob(45, true));
        Assert.IsTrue(ShiftDutyService.FinishesJob(119, true));
        Assert.IsFalse(ShiftDutyService.FinishesJob(120, true));
    }
}
