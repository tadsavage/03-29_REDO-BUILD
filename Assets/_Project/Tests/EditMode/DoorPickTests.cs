using System.Collections.Generic;
using NUnit.Framework;
using GameCore.Inventory;

namespace GameCore.Tests
{
    public class DoorPickTests
    {
        private static List<(int, int)> Free(params (int, int)[] d) => new(d);

        [Test] public void TakesTheBookedDoor() => Assert.AreEqual(2, DoorPick.Choose(2, Free((1, DoorPick.Open), (2, 10)), 80, -40));
        [Test] public void TakesAnotherDoorNobodyNeeds() => Assert.AreEqual(3, DoorPick.Choose(1, Free((2, 30), (3, 200)), 80, -20));
        [Test] public void WaitsWhenTheOtherDoorIsNeededSoon() => Assert.AreEqual(0, DoorPick.Choose(1, Free((2, 30)), 80, -20));
        [Test] public void AfterAnHourAnyDoorWillDo() => Assert.AreEqual(2, DoorPick.Choose(1, Free((2, 0)), 80, DoorPick.PatienceMinutes));
        [Test] public void WithoutABookingTheDoorFreeTheLongest() => Assert.AreEqual(2, DoorPick.Choose(0, Free((1, 20), (2, 90)), 200, 0));
        [Test] public void NoDoorFreeMeansWait() => Assert.AreEqual(0, DoorPick.Choose(1, Free(), 80, 500));
    }
}
