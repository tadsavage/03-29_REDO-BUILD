using NUnit.Framework;

public class ScentRulesTests
{
    [Test]
    public void EveryDay_HasOneGoodAndAnotherBadBottle_AndBothMoveAround()
    {
        var goods = new bool[ScentRules.Names.Length];
        var bads = new bool[ScentRules.Names.Length];
        for (int day = 0; day < 60; day++)
        {
            ScentRules.Today(day, 1234, out int good, out int bad);
            Assert.AreNotEqual(good, bad);
            goods[good] = bads[bad] = true;
        }
        CollectionAssert.DoesNotContain(goods, false);
        CollectionAssert.DoesNotContain(bads, false);
    }

    [Test]
    public void Spray_RemembersTheLuckOfTheDay_AndWearsOff()
    {
        var s = new BossScent { seed = 7 };
        long now = 3 * 1440 + 600;
        ScentRules.Today(3, 7, out int good, out int bad);
        ScentRules.Spray(s, good, now);
        Assert.AreEqual(1, s.luck);
        s.smelled.Add("somebody");
        ScentRules.Spray(s, bad, now);
        Assert.AreEqual(-1, s.luck);
        Assert.IsEmpty(s.smelled, "a new spray is smelled anew");
        Assert.IsTrue(s.Alive(now + ScentRules.WearMinutes - 1));
        Assert.IsFalse(s.Alive(now + ScentRules.WearMinutes));
    }
}
