using System.Collections.Generic;
using NUnit.Framework;

public class DoorClearingTests
{
    private static readonly int[] Doors = { 1, 2, 3 };

    private static DoorClearing.Booking At(string id, int day, int block, int door) =>
        new DoorClearing.Booking { Id = id, Day = day, Block = block, Span = 8, Door = door };

    private static List<DoorClearing.Booking> Plan(out DoorClearing.Booking stuck, params DoorClearing.Booking[] all) =>
        DoorClearing.Plan(all, Doors, 1, 5, 14, 48, out stuck);   // day 5, 07:00: trucks before 19:00 count

    [Test] public void ATruckDueSoonMovesToAFreeDoorAtTheSameTime()
    {
        var moves = Plan(out _, At("a", 5, 34, 1), At("b", 5, 34, 2));
        Assert.AreEqual(1, moves.Count);
        Assert.AreEqual(3, moves[0].Door);
        Assert.AreEqual(34, moves[0].Block);
    }

    [Test] public void WithEveryDoorTakenItShiftsWithinTheDay()
    {
        var moves = Plan(out _, At("a", 5, 20, 1), At("b", 5, 20, 2), At("c", 5, 20, 3));
        Assert.AreEqual(5, moves[0].Day);
        Assert.AreEqual(28, moves[0].Block);
    }

    [Test] public void TwoMovedBookingsDoNotLandOnEachOther()
    {
        var moves = Plan(out _, At("a", 5, 34, 1), At("b", 5, 36, 1), At("c", 5, 34, 2));
        Assert.AreEqual(2, moves.Count);
        Assert.AreEqual(3, moves[0].Door);
        Assert.AreEqual(2, moves[1].Door);
    }

    [Test] public void PastDaysAreLeftAlone() => Assert.AreEqual(0, Plan(out _, At("a", 3, 34, 1)).Count);

    [Test] public void TrucksMoreThanTwelveHoursOutStay() =>
        Assert.AreEqual(0, Plan(out _, At("a", 5, 38, 1), At("b", 6, 10, 1), At("c", 9, 34, 1)).Count);

    [Test] public void TheTwelveHoursReachPastMidnight() =>
        Assert.AreEqual(1, DoorClearing.Plan(new[] { At("a", 6, 4, 1) }, Doors, 1, 5, 40, 48, out _).Count);

    [Test] public void OneDoorOnlyHasNowhereToSendIt()
    {
        Assert.IsNull(DoorClearing.Plan(new[] { At("a", 5, 34, 1) }, new[] { 1 }, 1, 5, 14, 48, out var stuck));
        Assert.AreEqual("a", stuck.Id);
    }
}
