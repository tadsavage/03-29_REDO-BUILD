using NUnit.Framework;

public class MoraleRulesTests
{
    // An 8 h, 5-day week with the weekend off, on the shift they like, with a break room.
    private static FeelingDay Good(int day) => new FeelingDay
    {
        worked = day % 7 > 0 && day % 7 < 6, scheduled = true, breakRoom = true, twoDaysOffTogether = true,
        shiftsPerWeek = 5, weeklyHours = 40f, habitFactor = 1f,
    };

    private static float Settle(float start, float paid, int days, System.Func<int, FeelingDay> day, System.Action<int, FeelingState> events = null)
    {
        var f = new FeelingState();
        MoraleRules.Fill(f, start, paid);
        float morale = start;
        for (int d = 0; d < days; d++)
        {
            for (int h = 0; h < 24; h++) morale = UnityEngine.Mathf.MoveTowards(morale, MoraleRules.Target(f, paid, 0, 0f), EmployeeMorale.DriftPerHour);
            events?.Invoke(d, f);
            MoraleRules.EndOfDay(f, day(d));
        }
        return morale;
    }

    [TestCase(14f, 22f, 1, 14f)] [TestCase(14f, 22f, 5, 17f)] [TestCase(14f, 22f, 0, 14f)] [TestCase(14f, 22f, 10, 20f)] [TestCase(14f, 22f, 20, 24f)] [TestCase(14f, 22f, 99, 24f)]
    public void GoingRate(float min, float max, int level, float expected) => Assert.AreEqual(expected, MoraleRules.GoingRate(min, max, level), 0.01f);

    [TestCase(20f, 20f, 45f)] [TestCase(22f, 20f, 70f)] [TestCase(18f, 20f, 20f)] [TestCase(10f, 20f, 0f)] [TestCase(40f, 20f, 100f)] [TestCase(0f, 20f, 45f)]
    public void Paid(float wage, float rate, float expected) => Assert.AreEqual(expected, MoraleRules.Paid(wage, rate), 0.01f);

    [Test] public void FirstReadKeepsTheMoraleTheyHave()
    {
        var f = new FeelingState();
        MoraleRules.Fill(f, 62f, 45f);
        Assert.IsTrue(f.ready);
        Assert.AreEqual(62f, MoraleRules.Average(f, 45f), 0.01f);
    }

    [Test] public void LiftsShrinkNearTheTop()
    {
        var low = new FeelingState { fun = 30f }; var high = new FeelingState { fun = 90f };
        MoraleRules.Add(low, Feeling.Fun, 6f); MoraleRules.Add(high, Feeling.Fun, 6f);
        Assert.AreEqual(36f, low.fun, 0.01f);
        Assert.AreEqual(91f, high.fun, 0.01f);
    }

    [Test] public void WhereYouStartDoesNotDecideWhereYouSettle() =>
        Assert.AreEqual(Settle(90f, 45f, 60, Good), Settle(30f, 45f, 60, Good), 2f);

    [Test] public void AnUntendedCrewEndsUpALittleUnhappy() => Assert.That(Settle(65f, 45f, 60, Good), Is.InRange(38f, 48f));

    [Test] public void GoodPayAndAttentionMakeAHappyCrew() =>
        Assert.That(Settle(65f, 70f, 60, Good, (d, f) => { MoraleRules.Add(f, Feeling.Fun, 3f); if (d % 2 == 0) MoraleRules.Add(f, Feeling.Appreciated, 10f); }), Is.GreaterThan(52f));

    [Test] public void DailyOvertimeSticks()
    {
        FeelingDay Ot(int d) { var x = Good(d); if (x.worked) x.overtimeHours = 4f; return x; }
        Assert.Less(Settle(65f, 45f, 30, Ot), Settle(65f, 45f, 30, Good) - 7f);
    }

    [Test] public void UnderpaidAroundTheClockIsMiserable()
    {
        FeelingDay Bad(int d) => new FeelingDay { worked = true, scheduled = false, habitFactor = 1f, risk = 90f };
        Assert.Less(Settle(65f, 20f, 30, Bad, (d, f) => MoraleRules.Add(f, Feeling.Safe, -3f * MoraleRules.MissedBreakHit)), 28f);
    }

    [Test] public void SevenDaysAWeekFeelsWorseThanFive()
    {
        var seven = Good(1); seven.shiftsPerWeek = 7; seven.weeklyHours = 56f; seven.twoDaysOffTogether = false;
        Assert.AreEqual(55f, MoraleRules.ScheduleTarget(Good(1)), 0.01f);
        Assert.AreEqual(20f, MoraleRules.ScheduleTarget(seven), 0.01f);
    }
}
