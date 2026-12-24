using System;
using NUnit.Framework;

public class SupervisorTalkRulesTests
{
    private static readonly TalkKind[] Kinds = (TalkKind[])Enum.GetValues(typeof(TalkKind));

    private static Leadership With(params (LeadPair p, bool good)[] t)
    {
        var l = new Leadership { rolled = true };
        foreach (var (p, good) in t) l.traits.Add(new LeadTrait { pair = p, good = good });
        return l;
    }
    private static TalkFacts Facts(TalkKind k, int hours = 4, Leadership l = null) => new TalkFacts { kind = k, hours = hours, morale = 50f, fatigue = 20f, respect = 45f, fear = 20f, lead = l ?? With() };

    private static float Share(TalkFacts f, Func<TalkReaction, bool> is_)
    {
        int n = 0;
        for (int i = 0; i < 1000; i++) if (is_(SupervisorTalkRules.React(f, (i + 0.5f) / 1000f))) n++;
        return n / 1000f;
    }
    private static bool Trouble(TalkReaction r) => r >= TalkReaction.Refuse;

    [Test] public void BetterLuckNeverLandsWorse()
    {
        foreach (var k in Kinds)
            foreach (float morale in new[] { 5f, 30f, 60f, 95f })
            {
                var f = Facts(k); f.morale = morale;
                var last = TalkReaction.BlowUp;
                for (int i = 0; i <= 100; i++) { var r = SupervisorTalkRules.React(f, i / 100f); Assert.LessOrEqual((int)r, (int)last); last = r; }
            }
    }

    [Test] public void TheChanceOnTheCardIsTheRealOne()
    {
        foreach (var k in Kinds)
            foreach (float respect in new[] { 5f, 30f, 60f, 95f })
                foreach (float fear in new[] { 10f, 80f })
                    foreach (int attitude in new[] { -1, 0, 1 })
                    {
                        var f = Facts(k); f.respect = respect; f.fear = fear; f.overtime = attitude; f.home = attitude; f.morale = 30f;
                        Assert.AreEqual(SupervisorTalkRules.TroubleChance(f), Share(f, Trouble), 0.003f, $"{k} {respect} {fear} {attitude}");
                    }
    }

    [Test] public void AnAverageCrewMostlySaysYesToTwoHoursAndArguesAboutSix()
    {
        Assert.AreEqual(0f, SupervisorTalkRules.TroubleChance(Facts(TalkKind.Overtime, 2)));
        var six = Facts(TalkKind.Overtime, 6);
        Assert.Greater(SupervisorTalkRules.TroubleChance(six), 0.05f);
        Assert.Less(SupervisorTalkRules.TroubleChance(six), 0.35f);
        Assert.Greater(Share(six, r => r is TalkReaction.Haggle or TalkReaction.Sulk), 0.4f);
    }

    [Test] public void TheRightSupervisorTurnsANoIntoAYes()
    {
        var good = Facts(TalkKind.Overtime, 4, With((LeadPair.Example, true), (LeadPair.Temper, true))); good.respect = 75f; good.overtime = -1;
        var bad = Facts(TalkKind.Overtime, 4, With((LeadPair.Example, false), (LeadPair.Temper, false))); bad.respect = 20f; bad.overtime = -1;
        Assert.Less(SupervisorTalkRules.TroubleChance(good), 0.15f);
        Assert.Greater(SupervisorTalkRules.TroubleChance(bad), 0.9f);
    }

    [Test] public void EveryGoodTraitHelpsMoreThanItsBadSide()
    {
        foreach (var k in Kinds)
            foreach (var p in SupervisorRules.AllPairs)
            {
                if (k == TalkKind.CheerUp && p == LeadPair.Backbone) continue;   // the one place a pushover shines
                Assert.Greater(SupervisorTalkRules.Score(Facts(k, 4, With((p, true)))), SupervisorTalkRules.Score(Facts(k, 4, With((p, false)))), $"{k} {p}");
            }
    }

    [Test] public void ScaredPeopleSwallowItUntilTheyBoilOver()
    {
        var f = Facts(TalkKind.Overtime, 4); f.fear = 80f; f.overtime = -1;
        Assert.AreEqual(0f, Share(f, r => r is TalkReaction.Refuse or TalkReaction.Haggle));
        f.morale = 5f; f.respect = 5f;
        Assert.Greater(Share(f, r => r == TalkReaction.BlowUp), 0.5f);
    }

    [Test] public void VisitsAreNeverRefusedAndWearOut()
    {
        foreach (var k in new[] { TalkKind.CheerUp, TalkKind.GetMoving })
        {
            var f = Facts(k); f.morale = 20f; f.respect = 20f;
            Assert.AreEqual(0f, Share(f, r => r == TalkReaction.Refuse));
            var again = f; again.repeats = 2;
            Assert.Less(SupervisorTalkRules.Score(again), SupervisorTalkRules.Score(f) - 0.5f);
        }
    }

    [Test] public void HomeIsAGiftForTheTiredAndAPunishmentForTheBroke()
    {
        var tired = Facts(TalkKind.SendHome); tired.fatigue = 85f;
        var broke = Facts(TalkKind.SendHome); broke.home = -1;
        Assert.AreEqual(0f, Share(tired, r => r > TalkReaction.Fine));
        Assert.Greater(SupervisorTalkRules.TroubleChance(broke), 0.3f);
    }

    [Test] public void BargainingAndMorale()
    {
        Assert.AreEqual(4, SupervisorTalkRules.HoursAfterHaggle(6, TalkWay.TalkDown));
        Assert.AreEqual(6, SupervisorTalkRules.HoursAfterHaggle(6, TalkWay.Insist));
        Assert.AreEqual(2, SupervisorTalkRules.HoursAfterHaggle(2, TalkWay.Drop));
        float last = 1f;
        foreach (TalkReaction r in Enum.GetValues(typeof(TalkReaction))) { float m = SupervisorTalkRules.OvertimeMorale(-6f, r, false); Assert.LessOrEqual(m, last); last = m; }
        Assert.AreEqual(3f, SupervisorTalkRules.OvertimeMorale(3f, TalkReaction.Fine, false));
        Assert.Greater(SupervisorTalkRules.BonusMorale(-6f), SupervisorTalkRules.OvertimeMorale(-6f, TalkReaction.Glad, false));
    }

    [Test] public void EachSupervisorHasTheirOwnWay()
    {
        Assert.AreEqual(TalkWay.Insist, SupervisorTalkRules.OwnWay(With((LeadPair.Temper, false), (LeadPair.Teaching, true))));
        Assert.AreEqual(TalkWay.Drop, SupervisorTalkRules.OwnWay(With((LeadPair.Backbone, false), (LeadPair.Example, true))));
        Assert.AreEqual(TalkWay.TalkDown, SupervisorTalkRules.OwnWay(With((LeadPair.Teaching, true))));
        Assert.AreEqual(TalkWay.Insist, SupervisorTalkRules.OwnWay(With((LeadPair.Attention, false))));
        Assert.Greater(SupervisorTalkRules.CaveChance(40f, 80f, false), SupervisorTalkRules.CaveChance(40f, 10f, false));
        Assert.Greater(SupervisorTalkRules.CaveChance(40f, 80f, false), SupervisorTalkRules.CaveChance(40f, 80f, true));
    }

    [Test] public void SweeteningCostsRealMoneyExceptCoffee()
    {
        Assert.AreEqual(80, SupervisorTalkRules.SweetenCost(TalkKind.Overtime, 20f, 4, 0f));
        Assert.AreEqual(50, SupervisorTalkRules.SweetenCost(TalkKind.Overtime, 15f, 2, 0f));
        Assert.AreEqual(100, SupervisorTalkRules.SweetenCost(TalkKind.SendHome, 20f, 0, 5f));
        Assert.AreEqual(0, SupervisorTalkRules.SweetenCost(TalkKind.CheerUp, 20f, 4, 5f));
    }

    [Test] public void EveryTalkHasSomethingToSay()
    {
        foreach (var k in Kinds)
        {
            Assert.Greater(SupervisorTalkLines.Openers[k].Length, 1);
            foreach (var p in SupervisorRules.AllPairs) foreach (bool good in new[] { true, false }) Assert.IsNotEmpty(SupervisorTalkLines.Style[(k, p, good)]);
            foreach (TalkReaction r in Enum.GetValues(typeof(TalkReaction)))
                if (SupervisorTalkRules.Teaches(k) ? r is TalkReaction.Glad or TalkReaction.Fine or TalkReaction.Sulk : r != TalkReaction.Refuse || !SupervisorTalkRules.IsVisit(k)) Assert.Greater(SupervisorTalkLines.Reaction[(k, r)].Length, 1, $"{k} {r}");
        }
        foreach (var lines in SupervisorTalkLines.Reaction.Values) foreach (var l in lines) Assert.DoesNotThrow(() => string.Format(l, "Gary", "Dana", 4));
        foreach (var l in SupervisorTalkLines.Style.Values) Assert.DoesNotThrow(() => string.Format(l, "Gary", "Dana", 4));
    }
}
