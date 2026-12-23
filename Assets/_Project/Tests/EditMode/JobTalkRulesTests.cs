using NUnit.Framework;

public class JobTalkRulesTests
{
    [Test] public void AsksOnlyWhenUnderpaidAndHereLongEnough()
    {
        var t = new JobTalk();
        Assert.IsFalse(JobTalkRules.WantsRaise(t, 20f, 4, 2, 10));
        Assert.IsFalse(JobTalkRules.WantsRaise(t, 45f, 9, 2, 10));
        Assert.IsTrue(JobTalkRules.WantsRaise(t, 20f, 5, 2, 10));
    }

    [Test] public void AsksAgainAfterAWeekOrANewLevel()
    {
        var t = new JobTalk();
        JobTalkRules.Ask(t, 2, 10);
        JobTalkRules.Answer(t, RaiseAnswer.No, true, false, 10);
        Assert.IsFalse(JobTalkRules.WantsRaise(t, 20f, 9, 2, 16));
        Assert.IsTrue(JobTalkRules.WantsRaise(t, 20f, 9, 2, 17));
        Assert.IsTrue(JobTalkRules.WantsRaise(t, 20f, 9, 3, 12));
    }

    [TestCase(14f, 18f, 18.5f)] [TestCase(20f, 18f, 21f)] [TestCase(10f, 10f, 10.5f)]
    public void RaiseIsNeverSmall(float wage, float rate, float expected) => Assert.AreEqual(expected, JobTalkRules.RaiseTo(wage, rate), 0.001f);

    [Test] public void NoByTemper()
    {
        Assert.AreEqual(RaiseReaction.Shrugs, JobTalkRules.Answer(new JobTalk(), RaiseAnswer.No, true, false, 5));
        var t = new JobTalk();
        Assert.AreEqual(RaiseReaction.Sulks, JobTalkRules.Answer(t, RaiseAnswer.No, false, false, 5));
        Assert.AreEqual(7, t.sulkUntilDay);
        Assert.AreEqual(RaiseReaction.LooksAround, JobTalkRules.Answer(t, RaiseAnswer.Ignored, false, false, 12));
        Assert.AreEqual(2, t.stage);
        Assert.AreEqual(RaiseReaction.LooksAround, JobTalkRules.Answer(new JobTalk(), RaiseAnswer.No, false, true, 5));
    }

    [Test] public void APromiseCanBeMadeOnce()
    {
        var t = new JobTalk { asking = true };
        Assert.AreEqual(RaiseReaction.Waits, JobTalkRules.Answer(t, RaiseAnswer.Later, false, false, 5));
        Assert.AreEqual(8, t.promiseDay);
        t.promised = true;
        Assert.AreEqual(RaiseReaction.Sulks, JobTalkRules.Answer(t, RaiseAnswer.Later, false, false, 8));
        Assert.AreEqual(-25f, JobTalkRules.AppreciatedChange(RaiseAnswer.Later, true));
        Assert.AreEqual(-7.5f, JobTalkRules.AppreciatedChange(RaiseAnswer.Ignored, false));
    }

    [Test] public void TheLongWayOut()
    {
        var t = new JobTalk();
        Assert.AreEqual(QuitStep.Grumbles, JobTalkRules.Midnight(t, 25f, 10, true, 0f));
        Assert.AreEqual(QuitStep.LooksAround, JobTalkRules.Midnight(t, 25f, 11, true, 0f));
        Assert.AreEqual(QuitStep.None, JobTalkRules.Midnight(t, 25f, 12, false, 0f), "someone else just gave notice");
        Assert.AreEqual(QuitStep.None, JobTalkRules.Midnight(t, 25f, 13, true, 0.5f));
        Assert.AreEqual(QuitStep.GivesNotice, JobTalkRules.Midnight(t, 25f, 14, true, 0.1f));
        Assert.AreEqual(QuitStep.None, JobTalkRules.Midnight(t, 25f, 15, true, 0f));
        Assert.AreEqual(QuitStep.Leaves, JobTalkRules.Midnight(t, 25f, 16, true, 0f));
    }

    [Test] public void MoraleOver40TurnsThemRound()
    {
        var t = new JobTalk { stage = 3, lastDay = 11 };
        Assert.AreEqual(QuitStep.Stays, JobTalkRules.Midnight(t, 45f, 11, true, 0f));
        Assert.AreEqual(0, t.stage);
        t = new JobTalk { stage = 2, angryUntilDay = 12 };
        Assert.AreEqual(QuitStep.None, JobTalkRules.Midnight(t, 60f, 11, true, 0.9f), "still angry");
        Assert.AreEqual(QuitStep.CalmsDown, JobTalkRules.Midnight(t, 60f, 12, true, 0f));
    }

    [Test] public void ARaiseCancelsANotice()
    {
        var t = new JobTalk { stage = 3, lastDay = 11, refusals = 2 };
        Assert.AreEqual(RaiseReaction.Happy, JobTalkRules.Answer(t, RaiseAnswer.Yes, false, true, 10));
        Assert.AreEqual(0, t.stage + t.refusals + t.lastDay);
    }

    [Test] public void OnlyTheMiserableWalkOut()
    {
        Assert.AreEqual(QuitStep.WalksOut, JobTalkRules.Midnight(new JobTalk(), 5f, 9, true, 0.05f));
        Assert.AreNotEqual(QuitStep.WalksOut, JobTalkRules.Midnight(new JobTalk(), 12f, 9, true, 0.05f));
    }

    [Test] public void SomeoneWhoQuitIsNeverDueAtWork()
    {
        var r = new EmployeeRecord();   // no schedule = around the clock
        Assert.IsTrue(ShiftClock.ShouldBeWorking(r, 5000));
        r.jobTalk.quitAtMinute = 5000;
        r.overtimeFromMinute = 4000; r.overtimeUntilMinute = 6000;
        Assert.IsTrue(ShiftClock.ShouldBeWorking(r, 4999));
        Assert.IsFalse(ShiftClock.ShouldBeWorking(r, 5000));
    }
}
