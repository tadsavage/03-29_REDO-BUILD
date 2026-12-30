using NUnit.Framework;

public class BossFileRulesTests
{
    private static BossFacts Facts(BossRecord r, int day = 1) => new BossFacts { record = r, day = day, crewMorale = 50f };

    [Test]
    public void NewestTitleComesFirstAndAtMostFiveShow()
    {
        var r = new BossRecord();
        BossFileRules.Update(Facts(r));
        r.incidents = 1; r.propertyDamage = 3600; r.forkliftsKilled = 1; r.firesStarted = 1; r.caughtUnwashed = 1;
        BossFileRules.Update(Facts(r));
        var shown = BossFileRules.Shown(r);
        Assert.AreEqual(5, shown.Count);
        Assert.AreEqual("germ", shown[0].id);
        Assert.Contains("lawsuit", r.titles);
    }

    [Test]
    public void SafetyOfficerIsLostAfterACrash()
    {
        var r = new BossRecord();
        BossFileRules.Update(Facts(r, 10));
        Assert.Contains("safety", r.titles);
        r.lastIncidentDay = 10;
        BossFileRules.Update(Facts(r, 10));
        Assert.IsFalse(r.titles.Contains("safety"));
        Assert.AreEqual(3, BossFileRules.DaysSinceIncident(Facts(r, 13)));
    }

    [Test]
    public void OneEntryADayAndOnlySoMany()
    {
        var r = new BossRecord();
        for (int d = 1; d <= 70; d++) { BossFileRules.Note(Facts(r, d), d); BossFileRules.Note(Facts(r, d), d); }
        Assert.AreEqual(BossFileRules.DaysKept, r.days.Count);
        Assert.AreEqual(70, r.days[r.days.Count - 1].day);
        Assert.AreEqual(69, r.bestStreak);
    }

    [Test]
    public void ReputationIsWorkedOutBackwards()
    {
        var l = BossTrends.Backwards(20, 4, 2, new System.Collections.Generic.Dictionary<int, int> { { 2, 5 }, { 4, 10 } });
        Assert.AreEqual(3, l.Count);
        Assert.AreEqual(10f, l[0].value);   // the end of day 2
        Assert.AreEqual(10f, l[1].value);
        Assert.AreEqual(20f, l[2].value);
    }

    [Test]
    public void ThreatAndBlameStayInRange()
    {
        var r = new BossRecord();
        Assert.AreEqual(0, BossFileRules.Threat(Facts(r)));
        foreach (int crashes in new[] { 0, 1, 12, 500 })
        {
            r.incidents = crashes; r.propertyDamage = crashes * 1000;
            Assert.LessOrEqual(BossFileRules.Threat(Facts(r)), 100);
            int sum = 0; foreach (var s in BossLines.Blame(Facts(r))) sum += s.share;
            Assert.AreEqual(100, sum);
        }
    }

    [Test]
    public void YesterdayWrittenLateStaysInOrder()
    {
        var r = new BossRecord();
        foreach (int d in new[] { 1, 2, 4, 3, 2, 4 }) BossFileRules.Note(Facts(r, d), d);
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, r.days.ConvertAll(d => d.day));
    }
}
