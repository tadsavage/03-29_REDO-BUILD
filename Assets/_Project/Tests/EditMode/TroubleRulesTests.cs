using System;
using NUnit.Framework;
using UnityEngine;

public class TroubleRulesTests
{
    private static Leadership With(params (LeadPair p, bool good)[] t)
    {
        var l = new Leadership { rolled = true };
        foreach (var (p, good) in t) l.traits.Add(new LeadTrait { pair = p, good = good });
        return l;
    }

    [Test] public void LosingRespectIsRememberedAndEarningItMakesUp()
    {
        var o = new BossOpinion { respect = 50f };
        SupervisorRules.Change(o, -6f, 12f); Assert.AreEqual(12f, o.grudge, 0.01f);
        SupervisorRules.Change(o, 3f, 0f); Assert.AreEqual(6f, o.grudge, 0.01f);
        SupervisorRules.Change(o, 50f, 0f); Assert.AreEqual(0f, o.grudge);
        SupervisorRules.Change(o, -90f, 0f); Assert.AreEqual(100f, o.grudge);
    }

    [Test] public void OnlyBadBossesCollectGrudges()
    {
        Assert.Less(TroubleRules.GrudgeHour(60f, 20f, false), 0f);
        Assert.Less(TroubleRules.GrudgeHour(40f, 20f, false), 0f);
        Assert.Greater(TroubleRules.GrudgeHour(20f, 20f, false), 0f);
        Assert.Greater(TroubleRules.GrudgeHour(20f, 80f, false), TroubleRules.GrudgeHour(20f, 20f, false));
        Assert.Less(TroubleRules.GrudgeHour(20f, 80f, true), 0f, "a pet never holds one");
    }

    [Test] public void ComplaintsComeOneAtATime()
    {
        var o = new BossOpinion { grudge = 60f };
        Assert.IsTrue(TroubleRules.Complains(o, 10, false, 0, 0f));
        Assert.IsFalse(TroubleRules.Complains(o, 10, true, 0, 0f));
        Assert.IsFalse(TroubleRules.Complains(o, 10, false, TroubleRules.MostOpen, 0f));
        o.complainedDay = 8; Assert.IsFalse(TroubleRules.Complains(o, 10, false, 0, 0f));
        o.complainedDay = 6; Assert.IsTrue(TroubleRules.Complains(o, 10, false, 0, 0f));
        o.grudge = 39f; Assert.IsFalse(TroubleRules.Complains(o, 10, false, 0, 0f));
    }

    [Test] public void ScaredPeopleThinkTwiceAboutAPrank()
    {
        var brave = new BossOpinion { grudge = 60f }; var scared = new BossOpinion { grudge = 60f, fear = 80f };
        Assert.IsTrue(TroubleRules.Pranks(brave, false, 0.1f)); Assert.IsFalse(TroubleRules.Pranks(scared, false, 0.1f));
        Assert.IsFalse(TroubleRules.Pranks(brave, true, 0f));
        Assert.Greater(TroubleRules.CaughtChance(With((LeadPair.Attention, true))), TroubleRules.CaughtChance(With()));
        Assert.Greater(TroubleRules.CaughtChance(With((LeadPair.Attention, false))), 0f);
    }

    [Test] public void TwoHotNightsAndTheyWantOut()
    {
        var o = new BossOpinion { grudge = 80f };
        Assert.IsFalse(TroubleRules.Midnight(o)); Assert.IsTrue(TroubleRules.Midnight(o));
        Assert.IsFalse(TroubleRules.Midnight(o), "only told once"); Assert.IsTrue(TroubleRules.WantsOut(o));
        o.grudge = 50f; TroubleRules.Midnight(o); Assert.IsFalse(TroubleRules.WantsOut(o));
    }

    [Test] public void AWeaknessIsGoneAfterThreeOrFourTalks()
    {
        foreach (int level in new[] { 1, 5 })
        {
            var l = With((LeadPair.Temper, false), (LeadPair.Example, true)); int n = 0;
            while (TroubleRules.Grow(l, LeadPair.Temper, TroubleRules.TalkGain(level), 0.9f) == null) Assert.Less(++n, 5);
            Assert.That(n + 1, Is.InRange(3, 4));
            Assert.AreEqual(1, l.traits.Count); Assert.IsNull(TroubleRules.Weakness(l)); Assert.AreEqual(-1, l.growthPair);
        }
        var lucky = With((LeadPair.Temper, false));
        Assert.IsNotNull(TroubleRules.Grow(lucky, LeadPair.Temper, 100f, 0.1f));
        Assert.IsTrue(SupervisorRules.Has(lucky, LeadPair.Temper, true));
    }

    [Test] public void ChangingTheSubjectStartsOver()
    {
        var l = With((LeadPair.Temper, false), (LeadPair.Example, false));
        TroubleRules.Grow(l, LeadPair.Temper, 60f, 0.9f); TroubleRules.Grow(l, LeadPair.Example, 60f, 0.9f);
        Assert.AreEqual(60f, l.growth); Assert.AreEqual((int)LeadPair.Example, l.growthPair);
        Assert.IsNull(TroubleRules.Grow(l, LeadPair.Backbone, 100f, 0f), "not a weakness of theirs");
        Assert.AreEqual(60f, l.growth);
    }

    [Test] public void BestBehaviourHidesTheBadSidesOnly()
    {
        var l = With((LeadPair.Temper, false), (LeadPair.Example, true)); l.onBest = true;
        Assert.IsFalse(SupervisorRules.Has(l, LeadPair.Temper, false)); Assert.IsTrue(SupervisorRules.Has(l, LeadPair.Example, true));
        Assert.IsNotNull(TroubleRules.Weakness(l), "still there to work on");
    }

    [Test] public void AGreatBossTurnsSomebodyAroundInAWorkingWeek()
    {
        var great = With((LeadPair.Teaching, true), (LeadPair.Example, true));
        Assert.AreEqual(0f, TroubleRules.TurnDay(With((LeadPair.Temper, false)), LeadFocus.Morale));
        foreach (var l in new[] { great, With((LeadPair.Teaching, true)) })
        {
            var o = new BossOpinion { respect = 75f }; int days = 1;
            while (!TroubleRules.Turn(o, true, true, TroubleRules.TurnDay(l, LeadFocus.Everything))) Assert.Less(++days, 8);
            Assert.That(days, Is.InRange(2, 5));
        }
        var x = new BossOpinion { respect = 75f };
        Assert.IsFalse(TroubleRules.Turn(x, false, true, 9f), "nothing to turn around");
        x.turn = 3f; x.respect = 40f; TroubleRules.Turn(x, true, true, 1f); Assert.AreEqual(0f, x.turn);
    }

    [Test] public void APushoverIsNoReferee()
    {
        Assert.Greater(TroubleRules.StopFightChance(With((LeadPair.Temper, true))), 0.85f);
        Assert.Less(TroubleRules.StopFightChance(With((LeadPair.Backbone, false))), 0.35f);
        Assert.That(TroubleRules.StopFightChance(null), Is.InRange(0.5f, 0.8f));
    }

    [Test] public void EverythingHasWords()
    {
        foreach (LeadPair p in Enum.GetValues(typeof(LeadPair))) Assert.IsNotEmpty(TroubleLines.Complaint[p]);
        foreach (BossAnswer a in Enum.GetValues(typeof(BossAnswer))) Assert.IsNotEmpty(TroubleLines.Answered[a]);
    }

    [Test] public void OldSavesHoldNoGrudges()
    {
        var o = JsonUtility.FromJson<BossOpinion>("{\"boss\":\"x\",\"respect\":50}");
        Assert.AreEqual(0f, o.grudge); Assert.AreEqual(0, o.hotDays);
        var l = JsonUtility.FromJson<Leadership>("{\"rolled\":true}");
        Assert.AreEqual(-1, l.growthPair); Assert.IsNotNull(l.complaints); Assert.IsFalse(l.onBest);
        l.complaints.Add(new BossComplaint { name = "A", day = 3 });
        Assert.AreEqual(3, JsonUtility.FromJson<Leadership>(JsonUtility.ToJson(l)).complaints[0].day);
    }

    /// <summary>A two-week look at the rules: a terrible boss is a problem, a decent one is not.</summary>
    [Test] public void OnlyTerribleBossesGetIntoTrouble()
    {
        (int complaints, int out14) Run(Leadership l, int seed)
        {
            var rng = new System.Random(seed); int c = 0, gone = 0; var crew = new BossOpinion[10];
            for (int i = 0; i < 10; i++) crew[i] = new BossOpinion { respect = 45f, fear = 20f };
            for (int day = 1; day <= 14; day++)
            {
                bool had = false;
                for (int h = 0; h < 8; h++)
                    for (int i = 0; i < 10; i++)
                    {
                        var o = crew[i]; float click = i / 4.5f - 1f;
                        SupervisorRules.Toward(o, SupervisorRules.RespectTarget(l, 3, false, false, false, click), SupervisorRules.FearTarget(l, false, false, false, false));
                        TroubleRules.AddGrudge(o, TroubleRules.GrudgeHour(o.respect, o.fear, false, o.grudge));
                        if (TroubleRules.Complains(o, day, had, 0, (float)rng.NextDouble())) { had = true; c++; o.complainedDay = day; TroubleRules.AddGrudge(o, -TroubleRules.ComplaintRelief); }
                    }
                foreach (var o in crew) TroubleRules.Midnight(o);
            }
            foreach (var o in crew) if (TroubleRules.WantsOut(o)) gone++;
            return (c, gone);
        }
        var bad = Run(With((LeadPair.Temper, false), (LeadPair.Fairness, false)), 1);
        var mixed = Run(With((LeadPair.Temper, false), (LeadPair.Example, true)), 1);
        var good = Run(With((LeadPair.Teaching, true), (LeadPair.Example, true)), 1);
        TestContext.WriteLine($"bad {bad} mixed {mixed} good {good}");
        Assert.That(bad.complaints, Is.InRange(4, 14)); Assert.Greater(bad.out14, 0);
        Assert.AreEqual((0, 0), good); Assert.LessOrEqual(mixed.complaints, bad.complaints);
    }
}
