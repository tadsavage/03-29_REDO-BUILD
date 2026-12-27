using NUnit.Framework;

public class ShiftCallRulesTests
{
    // Day crew 08:00 to 16:30, back the next morning.
    private static bool Day(long m) { long t = m % 1440; return t >= 480 && t < 990; }

    [Test] public void FindsWhenTheLastOneGoesHome()
    {
        Assert.AreEqual(990, ShiftCallRules.EndOfCover(Day, 932, 60));
        Assert.AreEqual(-1, ShiftCallRules.EndOfCover(Day, 900, 60), "more than an hour away");
        Assert.AreEqual(-1, ShiftCallRules.EndOfCover(Day, 1100, 60), "nobody there to begin with");
        Assert.AreEqual(1440 + 480, ShiftCallRules.BackAt(Day, 990));
    }

    [Test] public void SpeaksUpOnlyWhenItWillNotBeDone()
    {
        Assert.IsTrue(ShiftCallRules.ShouldAsk(930, 990, 1050));
        Assert.IsFalse(ShiftCallRules.ShouldAsk(930, 990, 960), "will be done in time");
        Assert.IsTrue(ShiftCallRules.ShouldAsk(976, 990, 985), "a quarter of an hour left and still not done");
        Assert.IsFalse(ShiftCallRules.ShouldAsk(900, 990, 1200), "too early");
        Assert.IsFalse(ShiftCallRules.ShouldAsk(990, 990, 1200), "too late");
    }

    [Test] public void SuggestsTheShortestOvertimeThatDoesIt()
    {
        var hours = new[] { 2, 4, 6 };
        Assert.AreEqual(2, ShiftCallRules.HoursFor(990, 1100, hours));
        Assert.AreEqual(4, ShiftCallRules.HoursFor(990, 1111, hours));
        Assert.AreEqual(6, ShiftCallRules.HoursFor(990, 3000, hours));
    }

    [Test] public void ClosesAnHourAfterTheLastOneLeft()
    {
        Assert.IsFalse(ShiftCallRules.Closed(Day, 1000));
        Assert.IsTrue(ShiftCallRules.Closed(Day, 1050));
        Assert.IsTrue(ShiftCallRules.Closed(Day, 1440 + 355));
        Assert.IsFalse(ShiftCallRules.Closed(Day, 1440 + 360), "the morning crew is two hours away");
    }

    [Test] public void AShortHoleBetweenShiftsIsNotTheNight() => Assert.IsFalse(ShiftCallRules.Closed(m => m < 990 || m >= 1080, 1050));
}
