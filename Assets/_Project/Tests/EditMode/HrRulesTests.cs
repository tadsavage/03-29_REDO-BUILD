using NUnit.Framework;
using UnityEngine;

public class HrRulesTests
{
    [Test] public void LadderClimbsOneStepAtATime()
    {
        var s = HrStep.None;
        foreach (var want in new[] { HrStep.Verbal, HrStep.Written, HrStep.WrittenTwo, HrStep.Final, HrStep.Termination, HrStep.Termination })
            Assert.AreEqual(want, s = HrRules.Next(s, Infraction.Late));
    }

    [Test] public void BadThingsStartHigher()
    {
        Assert.AreEqual(HrStep.Written, HrRules.Next(HrStep.None, Infraction.Harassment));
        Assert.AreEqual(HrStep.Final, HrRules.Next(HrStep.Verbal, Infraction.Fighting));
        Assert.AreEqual(HrStep.Termination, HrRules.Next(HrStep.Final, Infraction.Fighting));
        Assert.AreEqual(HrStep.Termination, HrRules.Harder(HrStep.Final));
    }

    [Test] public void TwoCleanWeeksTakeOneStepOff()
    {
        var f = new HrFile { step = HrStep.WrittenTwo, stepDay = 3 };
        Assert.IsFalse(HrRules.Forgive(f, 16));
        Assert.IsTrue(HrRules.Forgive(f, 17));
        Assert.AreEqual(HrStep.Written, f.step);
        Assert.IsFalse(HrRules.Forgive(f, 20));
        Assert.IsTrue(HrRules.Forgive(f, 31));
    }

    [Test] public void TheOnlyOneForAJobNeverStaysAway()
    {
        for (int i = 0; i < 1000; i++)
        {
            int late = HrRules.RollShift(5f, 100f, false, true, 0.25f, i / 1000f, i / 1000f);
            Assert.GreaterOrEqual(late, 0);
            Assert.LessOrEqual(late, 30);
        }
    }

    [Test] public void MoodFollowsMorale()
    {
        int angryLow = 0, angryHigh = 0, sorryLow = 0, sorryHigh = 0;
        for (int i = 0; i < 1000; i++)
        {
            var lo = HrRules.Mood(15f, false, false, false, false, i / 1000f); var hi = HrRules.Mood(80f, false, false, false, false, i / 1000f);
            if (lo == HrMood.Angry) angryLow++; if (hi == HrMood.Angry) angryHigh++;
            if (lo == HrMood.Sorry) sorryLow++; if (hi == HrMood.Sorry) sorryHigh++;
        }
        Assert.Greater(angryLow, angryHigh * 3);
        Assert.Greater(sorryHigh, sorryLow * 3);
    }

    [Test] public void LikabilitySpreadsOverAllFourCrowds()
    {
        var rnd = new System.Random(4); var n = new int[4];
        for (int i = 0; i < 4000; i++) n[(int)HrRules.CrowdFor(HrRules.RollLiked(rnd.Next(6) == 0, rnd.Next(6) == 0, rnd.Next(6) == 0, (float)rnd.NextDouble(), (float)rnd.NextDouble()))]++;
        TestContext.WriteLine(string.Join(" ", n));
        Assert.Greater(n[1], n[0]); Assert.Greater(n[1], n[2]);
        Assert.Greater(n[0], 200); Assert.Greater(n[2], 200); Assert.Greater(n[3], 10);
    }

    /// <summary>400 crews of 16 for ten weeks, one supervisor who sees a fifth of what happens. Write-ups per week and people fired per ten weeks.</summary>
    private static (float perWeek, float fired) Simulate(float morale, float fatigue, float risk)
    {
        var rnd = new System.Random(7); float R() => (float)rnd.NextDouble();
        const float seen = 0.2f; int ups = 0, fired = 0; const int crews = 400, days = 70;
        for (int c = 0; c < crews; c++)
            for (int p = 0; p < 16; p++)
            {
                var f = new HrFile(); int level = 1 + rnd.Next(4);
                for (int d = 1; d <= days; d++)
                {
                    HrRules.Forgive(f, d);
                    if ((d + p) % 7 < 2) continue;
                    float m = Mathf.Clamp(morale + (R() - 0.5f) * 30f, 0f, 100f), t = Mathf.Clamp(fatigue + (R() - 0.5f) * 30f, 0f, 100f);
                    bool scared = HrRules.Scared(f, d);
                    Infraction? what = null;
                    int late = HrRules.RollShift(m, t, scared, false, 0f, R(), R());
                    if (late != 0) what = late < 0 ? Infraction.NoShow : Infraction.Late;
                    if (late >= 0)
                        for (int h = 0; h < 8 && what == null; h++)
                        {
                            if (R() < HrRules.MistakeChance(m, t, level, scared) && R() < seen) what = Infraction.Inaccurate;
                            else if (R() < HrRules.SlackChance(m, scared) && R() < seen) what = Infraction.Slacking;
                            else if (R() < HrRules.RecklessChance(risk * R() * 1.3f, scared) && R() < seen) what = Infraction.Reckless;
                        }
                    if (what == null) continue;
                    ups++; f.step = HrRules.Next(f.step, what.Value); f.stepDay = d; f.sheets.Add(new WriteUp { day = d, what = what.Value, open = false });
                    if (f.step == HrStep.Termination) { fired++; f = new HrFile(); }
                }
            }
        return (ups / (float)crews / (days / 7f), fired / (float)crews);
    }

    [Test] public void AboutTwoWriteUpsAWeekInANormalCrew()
    {
        var ok = Simulate(58f, 25f, 30f); var bad = Simulate(25f, 70f, 80f); var great = Simulate(80f, 15f, 15f);
        TestContext.WriteLine($"normal {ok.perWeek:0.00}/week, fired {ok.fired:0.00} in ten weeks; unhappy {bad.perWeek:0.00}, fired {bad.fired:0.00}; happy {great.perWeek:0.00}, fired {great.fired:0.00}");
        Assert.That(ok.perWeek, Is.InRange(1.2f, 2.8f));
        Assert.Greater(bad.perWeek, ok.perWeek * 2f);
        Assert.Less(ok.fired, 0.5f);
        Assert.LessOrEqual(great.perWeek, ok.perWeek);
    }
}
