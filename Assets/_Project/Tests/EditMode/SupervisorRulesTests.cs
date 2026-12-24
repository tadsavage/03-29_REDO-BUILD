using NUnit.Framework;
using UnityEngine;

public class SupervisorRulesTests
{
    private static Leadership With(params (LeadPair p, bool good)[] t)
    {
        var l = new Leadership { rolled = true };
        foreach (var (p, good) in t) l.traits.Add(new LeadTrait { pair = p, good = good });
        return l;
    }
    private static BossOpinion Op(float respect, float fear) => new BossOpinion { respect = respect, fear = fear };
    private static float Respect(Leadership l, bool pet = false) => SupervisorRules.RespectTarget(l, 3, false, false, pet, 0f);
    private static float Fear(Leadership l) => SupervisorRules.FearTarget(l, false, false, false, false);

    [Test] public void TwoTraitsFromTwoPairsAndExperienceHelps()
    {
        var rng = new System.Random(5);
        var good = new int[6];
        var seen = new System.Collections.Generic.HashSet<LeadPair>();
        foreach (int level in new[] { 1, 5 })
            for (int i = 0; i < 4000; i++)
            {
                var l = new Leadership();
                SupervisorRules.Roll(l, level, () => (float)rng.NextDouble());
                Assert.AreEqual(2, l.traits.Count);
                Assert.AreNotEqual(l.traits[0].pair, l.traits[1].pair);
                foreach (var t in l.traits) { seen.Add(t.pair); if (t.good) good[level]++; }
            }
        Assert.AreEqual(SupervisorRules.AllPairs.Length, seen.Count);
        Assert.AreEqual(0.38f, good[1] / 8000f, 0.03f);
        Assert.AreEqual(0.70f, good[5] / 8000f, 0.03f);
    }

    [Test] public void RollSurvivesTheEdges()
    {
        foreach (float v in new[] { 0f, 1f })
        {
            var l = new Leadership();
            SupervisorRules.Roll(l, 3, () => v);
            Assert.AreNotEqual(l.traits[0].pair, l.traits[1].pair);
        }
    }

    [Test] public void EveryGoodTraitEarnsMoreRespectThanItsBadSide()
    {
        foreach (var p in SupervisorRules.AllPairs) Assert.Greater(Respect(With((p, true))), Respect(With((p, false))), p.ToString());
    }

    [Test] public void GreatBossesAreRespectedAndHotheadsFeared()
    {
        Assert.GreaterOrEqual(Respect(With((LeadPair.Example, true), (LeadPair.Teaching, true))), SupervisorRules.Respected);
        Assert.Less(Respect(With((LeadPair.Example, false), (LeadPair.Fairness, false))), SupervisorRules.Disliked);
        Assert.GreaterOrEqual(Fear(With((LeadPair.Temper, false), (LeadPair.Attention, true))), SupervisorRules.Feared);
        Assert.Less(Fear(With((LeadPair.Temper, true))), 20f);
    }

    [Test] public void PetsLikeABossWhoPlaysFavorites()
    {
        var l = With((LeadPair.Fairness, false));
        Assert.Greater(Respect(l, true), Respect(l, false) + 20f);
        Assert.Greater(SupervisorRules.LetGoChance(l, true), 0.5f);
        Assert.AreEqual(0f, SupervisorRules.LetGoChance(l, false));
    }

    [Test] public void NoBossChangesNothing()
    {
        Assert.AreEqual(1f, SupervisorRules.NearPace(null, true));
        Assert.AreEqual(1f, SupervisorRules.AfterPace(null, true, 0f));
        Assert.AreEqual(1f, SupervisorRules.SlackFactor(null, true, 0f));
        Assert.AreEqual(1f, SupervisorRules.MistakeFactor(null, true, true));
        Assert.AreEqual(1f, SupervisorRules.RiskFactor(null, true));
        Assert.AreEqual((0f, 0f, 0f), SupervisorRules.HourFeels(null));
    }

    [Test] public void FearWorksOnlyInSightAndRespectLasts()
    {
        var scared = Op(45f, 90f); var fan = Op(90f, 10f);
        Assert.AreEqual(1.10f, SupervisorRules.NearPace(scared, false), 0.001f);
        Assert.AreEqual(1f, SupervisorRules.AfterPace(scared, false, 1f), 0.001f);
        Assert.AreEqual(1.05f, SupervisorRules.NearPace(fan, false), 0.001f);
        Assert.Greater(SupervisorRules.AfterPace(fan, false, 30f), 1.02f);
        Assert.AreEqual(1f, SupervisorRules.AfterPace(fan, false, 60f));
        Assert.Greater(SupervisorRules.NearPace(fan, true), SupervisorRules.NearPace(fan, false));
        Assert.Less(SupervisorRules.NearPace(Op(5f, 10f), false), 1f);
    }

    [Test] public void TheScaredSlackOffOnceTheBossIsGone()
    {
        Assert.Less(SupervisorRules.SlackFactor(Op(40f, 80f), true, 0f), 1f);
        Assert.Greater(SupervisorRules.SlackFactor(Op(40f, 80f), false, 5f), 1f);
        Assert.Less(SupervisorRules.SlackFactor(Op(80f, 10f), false, 5f), 1f);
        Assert.AreEqual(1f, SupervisorRules.SlackFactor(Op(40f, 80f), false, 100f));
        Assert.Greater(SupervisorRules.RiskFactor(Op(40f, 90f), true), 1f);
    }

    [Test] public void OpinionsStayBetweenZeroAndAHundred()
    {
        var o = Op(50f, 50f);
        for (int i = 0; i < 50; i++) SupervisorRules.Change(o, -9f, 9f);
        Assert.AreEqual(0f, o.respect); Assert.AreEqual(100f, o.fear);
        for (int i = 0; i < 500; i++) SupervisorRules.Toward(o, 70f, 10f);
        Assert.AreEqual(70f, o.respect, 0.01f); Assert.AreEqual(10f, o.fear, 0.01f);
    }

    [Test] public void SightFollowsTheTrait()
    {
        Assert.AreEqual(HrRules.SeeMeters, SupervisorRules.SightMeters(With((LeadPair.Temper, true))));
        Assert.AreEqual(HrRules.SeeMeters, SupervisorRules.SightMeters(null));
        Assert.Greater(SupervisorRules.SightMeters(With((LeadPair.Attention, true))), HrRules.SeeMeters);
        Assert.Less(SupervisorRules.SightMeters(With((LeadPair.Attention, false))), HrRules.SeeMeters);
    }

    [Test] public void EveryTraitHasWordsAndLines()
    {
        foreach (var p in SupervisorRules.AllPairs)
            foreach (bool g in new[] { true, false })
            {
                Assert.IsNotEmpty(SupervisorRules.Name(p, g)); Assert.IsNotEmpty(SupervisorRules.Description(p, g));
                Assert.GreaterOrEqual(SupervisorLines.Rounds[(p, g)].Length, 4);
                foreach (var line in SupervisorLines.Rounds[(p, g)]) Assert.LessOrEqual(line.Length, 100);
                Assert.IsNotEmpty(ApplicantPitch.LeadLine(p, g));
            }
    }

    [Test] public void OldRecordsComeBackAndNewOnesSave()
    {
        var old = JsonUtility.FromJson<EmployeeRecord>("{\"employeeGuid\":\"x\",\"role\":5,\"skillLevel\":3}");
        var l = SupervisorService.TraitsOf(old);
        Assert.AreEqual(2, l.traits.Count);
        var again = JsonUtility.FromJson<EmployeeRecord>(JsonUtility.ToJson(old));
        Assert.AreEqual(SupervisorRules.Describe(l), SupervisorRules.Describe(SupervisorService.TraitsOf(again)));
        Assert.IsNull(SupervisorService.TraitsOf(new EmployeeRecord { role = EmployeeRole.OrderSelector }));
        var o = SupervisorService.Opinion(new EmployeeRecord(), old);
        Assert.AreEqual(SupervisorRules.StartRespect, o.respect);
    }
}
