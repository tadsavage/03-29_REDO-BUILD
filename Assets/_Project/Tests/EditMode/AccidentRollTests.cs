using NUnit.Framework;

public class AccidentRollTests
{
    [Test]
    public void OneRollPerHourWorked()
    {
        int since = 0, rolls = 0;
        for (int m = 0; m < 480; m++) if (AccidentRules.HourWorked(ref since, 1, 1)) rolls++;
        Assert.AreEqual(8, rolls);
    }

    [Test]
    public void ASkippedNight_NeverRolls()
    {
        int since = 59;
        Assert.IsFalse(AccidentRules.HourWorked(ref since, 480, 600));
        Assert.AreEqual(0, since);
    }

    [Test]
    public void ACoarseStep_RollsOnce()
    {
        int since = 30;
        Assert.IsTrue(AccidentRules.HourWorked(ref since, 100, 100));
        Assert.AreEqual(10, since);
    }

    [Test]
    public void MedicalBills_HaveTheirOwnLine()
    {
        Assert.AreEqual(FinanceCategory.Medical, FinanceCategory.ForGLLine(FinanceCategory.Medical));
        CollectionAssert.Contains(FinanceCategory.ExpenseOrder, FinanceCategory.Medical);
    }
}
