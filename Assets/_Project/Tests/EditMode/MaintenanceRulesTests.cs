using NUnit.Framework;

public class MaintenanceRulesTests
{
    [Test] public void Wear_IsPointEightAnHour_AndStopsAtAHundred()
    {
        Assert.AreEqual(0.8f, MaintenanceRules.Wear(0f, 60f), 0.001f);
        Assert.AreEqual(100f, MaintenanceRules.Wear(99.9f, 600f), 0.001f);
    }

    [TestCase(MachineKind.PalletJack, 150, 50, 450, 60)]
    [TestCase(MachineKind.DockStocker, 600, 100, 1800, 120)]
    [TestCase(MachineKind.ReachTruck, 1200, 150, 3600, 180)]
    public void Prices_AndTimes(MachineKind k, int parts, int pm, int outside, int minutes)
    {
        Assert.AreEqual(parts, MaintenanceRules.Parts(k, FixJob.Repair));
        Assert.AreEqual(pm, MaintenanceRules.Parts(k, FixJob.Pm));
        Assert.AreEqual(outside, MaintenanceRules.OutsidePrice(k));
        Assert.AreEqual(outside, MaintenanceRules.CrownsonPrice(k, 100f));
        Assert.AreEqual(600, MaintenanceRules.CrownsonMinutes(100f));
        Assert.AreEqual(60, MaintenanceRules.CrownsonMinutes(5f));
        Assert.AreEqual(300, MaintenanceRules.CrownsonMinutes(50f));
        Assert.AreEqual(0, MaintenanceRules.Faults(10f, false).Count);
        CollectionAssert.Contains(MaintenanceRules.Faults(92f, true), "forks snapped off");
        Assert.AreEqual(minutes, MaintenanceRules.BayMinutes(k, FixJob.Repair, 5, false));
        Assert.AreEqual(minutes * 2, MaintenanceRules.BayMinutes(k, FixJob.Repair, 5, true));
        Assert.AreEqual(60, MaintenanceRules.BayMinutes(k, FixJob.Pm, 5, false));
    }

    [Test] public void WornMachinesLookDirtyAndSmoke_FixedOnesDoNot()
    {
        Assert.AreEqual(0f, MaintenanceRules.Grime(0f, false)); Assert.AreEqual(0f, MaintenanceRules.SmokeRate(0f)); Assert.AreEqual(0f, MaintenanceRules.SmokeRate(59f));
        Assert.Less(MaintenanceRules.Grime(40f, false), MaintenanceRules.Grime(70f, false)); Assert.AreEqual(1f, MaintenanceRules.Grime(MaintenanceRules.Red, false), 0.001f);
        Assert.AreEqual(0.5f, MaintenanceRules.Grime(0f, true)); Assert.AreEqual(1f, MaintenanceRules.Grime(100f, true));
        Assert.Greater(MaintenanceRules.SmokeRate(60f), 0f); Assert.Greater(MaintenanceRules.SmokeRate(100f), MaintenanceRules.SmokeRate(85f));
    }

    [Test] public void SkilledMechanic_IsFaster() => Assert.Less(
        MaintenanceRules.BayMinutes(MachineKind.ReachTruck, FixJob.Repair, 18, false),
        MaintenanceRules.BayMinutes(MachineKind.ReachTruck, FixJob.Repair, 2, false));

    [Test] public void PmDue_AfterTheChosenDays_NeverWhenOff()
    {
        Assert.IsFalse(MaintenanceRules.PmDue(7, 0, 7 * 1440 - 1));
        Assert.IsTrue(MaintenanceRules.PmDue(7, 0, 7 * 1440));
        Assert.IsFalse(MaintenanceRules.PmDue(0, 0, 999999));
    }

    [TestCase(true, false, 3, false, false)]    // busy
    [TestCase(false, true, 3, false, false)]    // pallet on its forks
    [TestCase(false, false, 0, true, false)]    // last one of its kind, work waiting
    [TestCase(false, false, 0, false, true)]
    [TestCase(false, false, 1, true, true)]
    public void MayTakeForPm(bool busy, bool carrying, int others, bool waiting, bool ok) =>
        Assert.AreEqual(ok, MaintenanceRules.MayTakeForPm(busy, carrying, others, waiting));

    [Test] public void Breaking_FinishesTheJobFirst()
    {
        Assert.AreEqual(MachineState.Finishing, MaintenanceRules.OnBroken(true, false));
        Assert.AreEqual(MachineState.Finishing, MaintenanceRules.OnBroken(false, true));
        Assert.AreEqual(MachineState.Broken, MaintenanceRules.OnBroken(false, false));
    }

    [TestCase(MachineState.Limping, MachineState.Broken)]
    [TestCase(MachineState.InBay, MachineState.Broken)]
    [TestCase(MachineState.FixedOnSite, MachineState.Broken)]
    [TestCase(MachineState.OutsideOrdered, MachineState.OutsideOrdered)]
    [TestCase(MachineState.Working, MachineState.Working)]
    public void AfterLoad_WorkUnderWayStartsAgain(MachineState saved, MachineState now) =>
        Assert.AreEqual(now, MaintenanceRules.AfterLoad(saved));

    [Test] public void OldSaves_StartBetweenZeroAndThirty()
    {
        Assert.AreEqual(0f, MaintenanceRules.StartDamage(0f));
        Assert.AreEqual(30f, MaintenanceRules.StartDamage(1f));
    }

    // ── whose turn it is ──

    [Test] public void TheLine_PlayersChoice_ThenInTheWay_ThenBroken_ThenPm()
    {
        int first = MaintenanceRules.Turn(true, MachineState.Broken, false, false), way = MaintenanceRules.Turn(false, MachineState.Broken, true, false),
            broken = MaintenanceRules.Turn(false, MachineState.Broken, false, false), pm = MaintenanceRules.Turn(false, MachineState.Working, false, true);
        Assert.Less(first, way); Assert.Less(way, broken); Assert.Less(broken, pm);
    }

    [TestCase(MachineState.Finishing)] [TestCase(MachineState.Limping)] [TestCase(MachineState.InBay)] [TestCase(MachineState.FixedOnSite)] [TestCase(MachineState.OutsideOrdered)]
    public void NotInTheLine_WhenSomebodyElseHasIt(MachineState s) => Assert.AreEqual(-1, MaintenanceRules.Turn(true, s, true, true));
    [Test] public void NotInTheLine_WhenItWorksAndNoPmIsDue() => Assert.AreEqual(-1, MaintenanceRules.Turn(false, MachineState.Working, true, false));

    [TestCase(100f, MachineState.Broken)]
    [TestCase(99f, MachineState.Working)]
    [TestCase(0f, MachineState.Working)]
    public void WorkBrokenOff_BrokenStaysBroken_APmJustGoesBackToWork(float damage, MachineState after) => Assert.AreEqual(after, MaintenanceRules.Unfinished(damage));

    // ── alerts ──

    [TestCase(MachineState.Broken, 100f, 0, MachineAlert.Broken)]
    [TestCase(MachineState.OutsideOrdered, 100f, 0, MachineAlert.None)]
    [TestCase(MachineState.InBay, 100f, 9, MachineAlert.None)]
    [TestCase(MachineState.Working, 85f, 9, MachineAlert.Worn)]
    [TestCase(MachineState.Working, 84.9f, 0, MachineAlert.None)]
    [TestCase(MachineState.Working, 10f, 7, MachineAlert.None)]
    [TestCase(MachineState.Working, 10f, 8, MachineAlert.PmLate)]
    public void Alerts_OnlyTheWorst_AndNoneWhileSomebodyIsOnIt(MachineState s, float damage, int daysSincePm, MachineAlert alert) =>
        Assert.AreEqual(alert, MaintenanceRules.AlertFor(s, damage, 7, 0, daysSincePm * 1440L));
    [Test] public void Alerts_NoPmPlanned_NeverLate() => Assert.AreEqual(MachineAlert.None, MaintenanceRules.AlertFor(MachineState.Working, 10f, 0, 0, 99999));

    // ── the job ──

    [Test] public void AMechanic_Earns22To34_OnTheMaintenanceLine_AndWorksShifts()
    {
        Assert.AreEqual((22f, 34f), EmployeeGenerator.GetWageRange(EmployeeRole.Mechanic));
        Assert.AreEqual("Mechanic", EmployeeRole.Mechanic.DisplayName());
        Assert.AreEqual(FinanceCategory.Maintenance, FinanceCategory.ForWageGLLine(EmployeeRole.Mechanic).topCategory);
        Assert.IsTrue(ShiftDutyService.HasShifts(EmployeeRole.Mechanic));
        Assert.AreEqual(15, (int)EmployeeRole.Mechanic, "saved as a number");
    }

    [TestCase(false, false, false, false)] [TestCase(true, false, false, true)] [TestCase(false, true, false, true)] [TestCase(false, false, true, true)]
    public void InTheWay_WhenSomebodyWaits_OrInAnAisle_OrOnALane(bool held, bool aisle, bool lane, bool way) =>
        Assert.AreEqual(way, MaintenanceRules.InTheWay(held, aisle, lane));
}
