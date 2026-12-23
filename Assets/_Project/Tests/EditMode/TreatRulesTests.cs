using System.Collections.Generic;
using NUnit.Framework;

public class TreatRulesTests
{
    [Test] public void RepeatsWearOffAndRecover()
    {
        var log = new TreatLog();
        Assert.AreEqual(0, TreatRules.RepeatNow(log, Treat.Donuts, 5));
        TreatRules.Bought(log, Treat.Donuts, 5);
        Assert.AreEqual(1, TreatRules.RepeatNow(log, Treat.Donuts, 5));
        Assert.AreEqual(0, TreatRules.RepeatNow(log, Treat.Pizza, 5), "each treat has its own memory");
        TreatRules.Bought(log, Treat.Donuts, 6);
        TreatRules.Bought(log, Treat.Donuts, 7);
        Assert.AreEqual(2, log.repeats[0]);
        Assert.AreEqual(3, TreatRules.RepeatNow(log, Treat.Donuts, 9));
        Assert.AreEqual(0, TreatRules.RepeatNow(log, Treat.Donuts, 10));
        Assert.AreEqual(0.5f, TreatRules.Share(1)); Assert.AreEqual(0.1f, TreatRules.Share(2)); Assert.Less(TreatRules.Share(4), 0.05f);
    }

    [Test] public void OnlyPizzaIsHalvedForTheUnderpaid()
    {
        Assert.AreEqual(0.5f, TreatRules.Share(Treat.Pizza, 0, 29f));
        Assert.AreEqual(1f, TreatRules.Share(Treat.Pizza, 0, 31f));
        Assert.AreEqual(1f, TreatRules.Share(Treat.Donuts, 0, 0f));
    }

    [Test] public void TheLogSurvivesJson()
    {
        var log = new TreatLog(); TreatRules.Bought(log, Treat.FamilyDay, 4);
        Assert.AreEqual(4, UnityEngine.JsonUtility.FromJson<TreatLog>(UnityEngine.JsonUtility.ToJson(log)).lastDay[2]);
    }

    [Test] public void LinesAreUniqueAndShortEnough()
    {
        var seen = new HashSet<string>();
        foreach (var l in RemarkLines.All)
        {
            Assert.IsTrue(seen.Add(l.Text), "twice: " + l.Text);
            Assert.LessOrEqual(l.Text.Length, 100, l.Text);
        }
        Assert.GreaterOrEqual(seen.Count, 100);
    }

    [Test] public void EveryoneAlwaysHasSomethingToSay()
    {
        foreach (RemarkTone tone in System.Enum.GetValues(typeof(RemarkTone)))
            foreach (Feeling f in System.Enum.GetValues(typeof(Feeling)))
                foreach (EmployeeRole job in System.Enum.GetValues(typeof(EmployeeRole)))
                    foreach (float roll in new[] { 0f, 0.5f, 1f }) Assert.IsNotNull(RemarkLines.Pick(tone, f, job, null, roll));
    }

    [Test] public void NoRepeatsWhileThereIsAChoice()
    {
        var recent = new List<string>();
        for (int i = 0; i < 12; i++)
        {
            string s = RemarkLines.Pick(RemarkTone.Down, Feeling.Paid, EmployeeRole.Receiver, recent, 0.3f);
            CollectionAssert.DoesNotContain(recent, s);
            recent.Add(s);
        }
        foreach (var l in RemarkLines.All) recent.Add(l.Text);
        Assert.IsNotNull(RemarkLines.Pick(RemarkTone.Down, Feeling.Paid, EmployeeRole.Receiver, recent, 0.3f));
    }

    [Test] public void GripesStayWithTheirFeelingAndJob()
    {
        foreach (var l in RemarkLines.All)
        {
            if (l.Tone != RemarkTone.Down) continue;
            for (float roll = 0f; roll < 1f; roll += 0.02f)
            {
                string s = RemarkLines.Pick(RemarkTone.Down, Feeling.Safe, EmployeeRole.Receiver, null, roll);
                var got = RemarkLines.All.Find(x => x.Text == s);
                Assert.IsTrue(!got.About.HasValue || got.About == Feeling.Safe, s);
                Assert.IsTrue(!got.Job.HasValue || got.Job == EmployeeRole.Receiver, s);
            }
            break;
        }
    }

    [Test] public void ToneFollowsTheirState()
    {
        Assert.AreEqual(RemarkTone.Down, RemarkLines.ToneFor(30f, 0, false));
        Assert.AreEqual(RemarkTone.Fine, RemarkLines.ToneFor(55f, 0, false));
        Assert.AreEqual(RemarkTone.Up, RemarkLines.ToneFor(80f, 0, false));
        Assert.AreEqual(RemarkTone.Sulking, RemarkLines.ToneFor(80f, 0, true));
        Assert.AreEqual(RemarkTone.Leaving, RemarkLines.ToneFor(80f, 2, true));
    }
}
