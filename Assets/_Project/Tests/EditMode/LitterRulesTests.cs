using NUnit.Framework;

public class LitterRulesTests
{
    [Test] public void Move_StopsAtCapacity()
    {
        var jack = new TrashLoad { plastic = 20 }; var box = new TrashLoad { plastic = 35 };
        Assert.AreEqual(5, LitterRules.Move(jack, box, TrashKind.Plastic, 40, 10));
        Assert.AreEqual(15, jack.plastic); Assert.AreEqual(40, box.plastic);
    }

    [Test] public void Move_NeverLosesOrDoubles()
    {
        var a = new TrashLoad { wood = 7, garbage = 3 }; var b = new TrashLoad();
        LitterRules.Move(a, b, TrashKind.Wood, 40, 10);
        Assert.AreEqual(10, a.Total + b.Total); Assert.AreEqual(3, a.garbage); Assert.AreEqual(7, b.wood);
    }

    [Test] public void Habit_TidyAndSloppy()
    {
        Assert.AreEqual(0.3f, LitterRules.Habit("Tidy", "Stubborn"), 0.001f);
        Assert.AreEqual(2.5f, LitterRules.Habit("Reliable", "Cuts Corners"), 0.001f);
        Assert.AreEqual(1f, LitterRules.Habit(null, null), 0.001f);
    }

    [Test] public void Pickup_OnlyHalfFullOrMore()
    {
        Assert.AreEqual((0, 0), LitterRules.Pickup(TrashKind.Plastic, new TrashLoad { plastic = 19 }));
        Assert.AreEqual((0, 40), LitterRules.Pickup(TrashKind.Plastic, new TrashLoad { plastic = 20 }));
        Assert.AreEqual((0, 120), LitterRules.Pickup(TrashKind.Wood, new TrashLoad { wood = 40 }));
        Assert.AreEqual((60, 0), LitterRules.Pickup(TrashKind.Garbage, new TrashLoad { garbage = 25, plastic = 5 }));
    }

    [Test] public void HourHit_CappedAtFourADay()
    {
        Assert.AreEqual(0f, LitterRules.HourHit(2, 0f)); Assert.AreEqual(1f, LitterRules.HourHit(3, 0f));
        Assert.AreEqual(0.5f, LitterRules.HourHit(9, 3.5f), 0.001f); Assert.AreEqual(0f, LitterRules.HourHit(9, 4f));
    }

    [Test] public void Floor_PerShift_MatchesTheDesign()
    {
        // 12 people x 8 hours, a can in reach half of the time
        float Day(float morale, float habit) => 96f * 0.5f * LitterRules.DropsPerHour(morale) * LitterRules.FloorChance(morale, habit);
        Assert.That(Day(85, 1f), Is.InRange(5f, 12f));
        Assert.That(Day(50, 1f), Is.InRange(20f, 32f));
        Assert.That(Day(20, 1.35f), Is.InRange(65f, 85f));
    }
}
