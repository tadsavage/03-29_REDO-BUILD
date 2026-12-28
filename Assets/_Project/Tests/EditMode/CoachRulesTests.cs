using NUnit.Framework;

public class CoachRulesTests
{
    private static Leadership With(params (LeadPair p, bool good)[] t)
    {
        var l = new Leadership { rolled = true };
        foreach (var (p, good) in t) l.traits.Add(new LeadTrait { pair = p, good = good });
        return l;
    }
    private static float Share(Leadership l, LeadFocus f, OwnIdea what)
    {
        int n = 0;
        for (int i = 0; i < 1000; i++) if (CoachRules.Idea(l, f, (i + 0.5f) / 1000f) == what) n++;
        return n / 1000f;
    }

    [Test] public void AMentorTeachesTwiceAsMuchAndAWeekOfThemIsNoCareer()
    {
        var mentor = With((LeadPair.Teaching, true)); var knowItAll = With((LeadPair.Teaching, false));
        Assert.Greater(CoachRules.LessonGain(3, 0f, mentor, 5, TalkReaction.Fine), 2f * CoachRules.LessonGain(3, 0f, knowItAll, 5, TalkReaction.Fine));
        var g = new EmployeeGrowth(); int level = 1;
        for (int d = 0; d < 5; d++) GrowthRules.Add(g, ref level, (int)CoachRules.LessonGain(level, 0f, mentor, 20, TalkReaction.Glad));
        Assert.That(level, Is.InRange(2, 3));   // the dearer levels of 2026-12-27
    }

    [Test] public void ALessonIsWorthLessToAnExpertASulkerAndSomebodyWornOut()
    {
        var l = With();
        float normal = CoachRules.LessonGain(3, 0f, l, 5, TalkReaction.Fine);
        Assert.Less(CoachRules.LessonGain(16, 0f, l, 5, TalkReaction.Fine), normal);
        Assert.Less(CoachRules.LessonGain(3, 0f, l, 5, TalkReaction.Sulk), normal);
        Assert.Less(CoachRules.LessonGain(3, 90f, l, 5, TalkReaction.Fine), normal);
        Assert.That(normal, Is.InRange(5f, 25f));   // worth it, but a shift of work (about 25) is worth more
    }

    [Test] public void TheFocusDecidesWhatTheyStart()
    {
        var l = With();
        Assert.Greater(Share(l, LeadFocus.Teach, OwnIdea.Lesson), 0.5f);
        Assert.Greater(Share(l, LeadFocus.Morale, OwnIdea.Praise), 0.5f);
        Assert.AreEqual(0f, Share(l, LeadFocus.Push, OwnIdea.Lesson));
        foreach (var idea in new[] { OwnIdea.Praise, OwnIdea.Lesson, OwnIdea.Nothing }) Assert.Greater(Share(l, LeadFocus.Everything, idea), 0.1f);
    }

    [Test] public void WeightsAndChancesStaySane()
    {
        foreach (var f in CoachRules.AllFocus)
            foreach (var a in SupervisorRules.AllPairs) foreach (var b in SupervisorRules.AllPairs)
                foreach (bool x in new[] { true, false }) foreach (bool y in new[] { true, false })
                {
                    if (a == b) continue;
                    var l = With((a, x), (b, y));
                    var (p, t, n) = CoachRules.Weights(l, f);
                    Assert.GreaterOrEqual(p, 0f); Assert.GreaterOrEqual(t, 0f); Assert.Greater(n, 0f);
                    Assert.That(CoachRules.CoachChance(l, f), Is.InRange(0f, 0.95f));
                    Assert.Greater(CoachRules.Gap(l, f), 30f);
                }
    }

    [Test] public void AMentorCoachesAHotheadYells()
    {
        Assert.Greater(CoachRules.CoachChance(With((LeadPair.Teaching, true)), LeadFocus.Everything), 0.65f);
        Assert.Less(CoachRules.CoachChance(With((LeadPair.Temper, false)), LeadFocus.Everything), 0.05f);
    }

    [Test] public void SafetyLooksEarlierAndThePhoneNeverLooks()
    {
        Assert.Less(CoachRules.CoffeeAt(With(), LeadFocus.Safety), CoachRules.CoffeeAt(With(), LeadFocus.Everything));
        Assert.Greater(CoachRules.CoffeeAt(With((LeadPair.Attention, false)), LeadFocus.Everything), 100f);
        Assert.Less(CoachRules.CoffeeAt(With((LeadPair.Attention, false)), LeadFocus.Safety), 100f);
    }

    [Test] public void PraiseHasToBeEarned()
    {
        Assert.IsFalse(CoachRules.DeservesPraise(3, 0f));
        Assert.IsTrue(CoachRules.DeservesPraise(4, 4f));
        Assert.IsFalse(CoachRules.DeservesPraise(6, 8f));
        var f = new TalkFacts { kind = TalkKind.Praise, morale = 50f, respect = 45f, lead = With() };
        float earned = SupervisorTalkRules.Score(f); f.undeserved = true;
        Assert.Less(SupervisorTalkRules.Score(f), earned);
    }

    [Test] public void TeachingNeverEndsInAFight()
    {
        foreach (var k in new[] { TalkKind.Praise, TalkKind.Coach, TalkKind.Train })
            for (int i = 0; i <= 100; i++)
            {
                var f = new TalkFacts { kind = k, morale = 2f, respect = 2f, fatigue = 95f, repeats = 3, sensitive = true, grumpy = true, lead = With((LeadPair.Temper, false)) };
                Assert.AreEqual(TalkReaction.Sulk, SupervisorTalkRules.React(f, i / 100f));
                Assert.AreEqual(0f, SupervisorTalkRules.TroubleChance(f));
            }
    }

    /// <summary>These are the only three that have lines.</summary>
    [Test] public void TeachingOnlyEverGetsGladFineOrSulk()
    {
        foreach (var k in new[] { TalkKind.Praise, TalkKind.Coach, TalkKind.Train })
            for (int m = 0; m <= 100; m += 10) for (int respect = 0; respect <= 100; respect += 10) for (int i = 0; i <= 20; i++)
                Assert.That(SupervisorTalkRules.React(new TalkFacts { kind = k, morale = m, respect = respect, lead = With() }, i / 20f),
                    Is.EqualTo(TalkReaction.Glad).Or.EqualTo(TalkReaction.Fine).Or.EqualTo(TalkReaction.Sulk));
    }

    [Test] public void LessonLinesFit()
    {
        foreach (var set in new[] { SupervisorTalkLines.LessonBoss, SupervisorTalkLines.LessonWorker, SupervisorTalkLines.LessonBored, SupervisorTalkLines.LessonEnd, SupervisorTalkLines.LessonEndBad, SupervisorTalkLines.GoRest })
            foreach (var l in set) Assert.DoesNotThrow(() => string.Format(l, "Gary", "Dana"));
    }
}
