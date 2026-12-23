using NUnit.Framework;

/// <summary>The daily fatigue tick: a night at home after a shift gives some of it back, so a normal week does not end in exhaustion.</summary>
public class FatigueTests
{
    private const int Shift = ShiftPlan.EightHourBlock;

    private static float After(float start, int worked, int overtime, bool scheduled)
    {
        var r = new EmployeeRecord { fatigue = start, morale = 50f, status = EmploymentStatus.Active };
        EmployeeStatSystem.DailyTick(r, worked, overtime, scheduled);
        return r.fatigue;
    }

    private static float Weeks(float start, int workDays, int overtime, int weeks, out float peak)
    {
        float f = start; peak = start;
        for (int d = 0; d < weeks * 7; d++)
        {
            f = d % 7 < workDays ? After(f, Shift + overtime, overtime, true) : After(f, 0, 0, true);
            if (f > peak) peak = f;
        }
        return f;
    }

    [Test] public void NormalShift_ThenANightAtHome() => Assert.AreEqual(55f, After(50f, Shift, 0, true), 0.01f);

    [Test] public void Overtime_StillCostsDouble() => Assert.AreEqual(85f, After(50f, Shift * 2, Shift, true), 0.01f);

    [Test] public void NoSchedule_NeverGoesHome_NoNightRest() => Assert.AreEqual(65f, After(50f, 1440, 0, false), 0.01f);

    [Test] public void DayOff_Unchanged() => Assert.AreEqual(30f, After(50f, 0, 0, true), 0.01f);

    [Test] public void FiveDayWeek_NeverWearsAnyoneOut()
    {
        Weeks(20f, 5, 0, 8, out float peak);
        Assert.Less(peak, 60f);
    }

    [Test] public void FiveDayWeek_BringsAnExhaustedCrewBack() => Assert.Less(Weeks(100f, 5, 0, 8, out _), 40f);

    [Test] public void DailyOvertime_StillWearsPeopleDown()
    {
        Weeks(20f, 5, 240, 8, out float peak);
        Assert.GreaterOrEqual(peak, 85f);
    }
}
