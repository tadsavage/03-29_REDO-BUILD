using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class SurveyRulesTests
{
    private static readonly EmployeeRole[] Floor = { EmployeeRole.OrderSelector, EmployeeRole.ReachTruckOperator, EmployeeRole.DockStockerOperator, EmployeeRole.Receiver, EmployeeRole.Security };

    [Test] public void AnswersFollowTheFeeling()
    {
        Assert.AreEqual(0, SurveyRules.Answer(20f, 1f)); Assert.AreEqual(1, SurveyRules.Answer(47f, 0f)); Assert.AreEqual(2, SurveyRules.Answer(80f, -1f));
    }

    [Test] public void ScoreIsTheAverageOfTheAnswers()
    {
        var f = new List<SurveyForm> { new SurveyForm { answers = new[] { 2, 2, 2, 2, 2 } }, new SurveyForm { answers = new[] { 0, 0, 0, 0, 0 } } };
        Assert.AreEqual(50, SurveyRules.Score(f));
        Assert.AreEqual(0, SurveyRules.Score(new List<SurveyForm>()));
        Assert.AreEqual(1, SurveyRules.Reputation(60)); Assert.AreEqual(0, SurveyRules.Reputation(59)); Assert.AreEqual(0, SurveyRules.Reputation(40)); Assert.AreEqual(-1, SurveyRules.Reputation(39));
    }

    [Test] public void TheRightPersonCountsDoubleWhenYouAreKind()
    {
        Assert.AreEqual(2f * SurveyRules.AppreciatedChange(SurveyStyle.Listen, false, 30f), SurveyRules.AppreciatedChange(SurveyStyle.Listen, true, 30f));
        Assert.AreEqual(0f, SurveyRules.AppreciatedChange(SurveyStyle.Praise, true, 10f), "praise does nothing for somebody who is really angry");
        Assert.Less(SurveyRules.AppreciatedChange(SurveyStyle.CrackDown, true, 30f), 0f);
        Assert.IsTrue(SurveyRules.PromiseKept(20f, 25f)); Assert.IsFalse(SurveyRules.PromiseKept(20f, 24f)); Assert.IsTrue(SurveyRules.PromiseKept(43f, 45f));
    }

    [Test] public void EveryJobHasACluePerComplaint()
    {
        foreach (var role in Floor) foreach (Feeling f in Enum.GetValues(typeof(Feeling)))
            Assert.IsTrue(SurveyLines.All.Exists(l => l.Mood < 0 && l.About == f && l.Clue != null && l.Clue(new SurveyAuthor { role = role, scheduled = true, daysHere = 8 })), $"{role} / {f}");
    }

    [Test] public void LinesAreUniqueAndFitThePaper()
    {
        var seen = new HashSet<string>();
        foreach (var l in SurveyLines.All) { Assert.IsTrue(seen.Add(l.Text), l.Text); Assert.LessOrEqual(l.Text.Length, 140, l.Text); }
    }

    [Test] public void ACrewOfSixteenRarelyRepeatsALine()
    {
        var rnd = new System.Random(4);
        int repeats = 0;
        for (int run = 0; run < 200; run++)
        {
            var used = new HashSet<string>(); var got = new HashSet<string>();
            for (int i = 0; i < 16; i++)
            {
                var a = new SurveyAuthor { role = Floor[i % 5], scheduled = true, daysHere = 8 };
                float worst = 10f + (float)rnd.NextDouble() * 50f, best = worst + (float)rnd.NextDouble() * 40f;
                string s = SurveyLines.Pick(a, (Feeling)rnd.Next(5), worst, (Feeling)rnd.Next(5), best, run % 2 == 1, used, () => (float)rnd.NextDouble());
                Assert.IsFalse(string.IsNullOrEmpty(s));
                if (!got.Add(s)) repeats++;
            }
        }
        Assert.Less(repeats / 200f, 0.5f);
    }

    [Test] public void DoodlesCanBeDrawnAndFitTheMood()
    {
        var names = new HashSet<string>();
        foreach (var d in SurveyDoodles.All)
        {
            Assert.IsTrue(names.Add(d.Name), d.Name);
            foreach (var (radius, pts) in SurveyDoodles.Strokes(d.Art))
            {
                Assert.AreEqual(0, pts.Length % 2, d.Name); Assert.GreaterOrEqual(pts.Length, radius > 0f ? 2 : 4, d.Name);
                foreach (float v in pts) Assert.LessOrEqual(Mathf.Abs(v) + radius, 10.5f, d.Name);
            }
        }
        var rnd = new System.Random(1);
        for (int i = 0; i < 300; i++) Assert.LessOrEqual(SurveyDoodles.Pick(-1, rnd).Mood, 0);
        for (int i = 0; i < 300; i++) Assert.GreaterOrEqual(SurveyDoodles.Pick(1, rnd).Mood, 0);
    }

    [Test] public void FlirtsAreAMinorityAndPairsAgree()
    {
        int flirts = 0, clicks = 0;
        for (int i = 0; i < 2000; i++)
        {
            string a = new Guid(i, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10).ToString("N"), b = new Guid(i, 9, 2, 3, 4, 5, 6, 7, 8, 9, 10).ToString("N");
            if (FlirtLines.IsFlirt(a)) flirts++;
            if (FlirtLines.Click(a, b)) clicks++;
            Assert.AreEqual(FlirtLines.Click(a, b), FlirtLines.Click(b, a));
        }
        Assert.That(flirts / 2000f, Is.InRange(0.27f, 0.39f)); Assert.That(clicks / 2000f, Is.InRange(0.34f, 0.46f));
        var seen = new HashSet<string>();
        foreach (var set in new[] { FlirtLines.Tries, FlirtLines.Likes, FlirtLines.Dislikes })
            foreach (var l in set) { Assert.IsTrue(seen.Add(l), l); Assert.LessOrEqual(l.Length, 100, l); }
    }

    [Test] public void StateSurvivesJson()
    {
        var s = new SurveyState { number = 2, resultsAt = 5000, score = 44 };
        s.forms.Add(new SurveyForm { author = "x", answers = new[] { 0, 1, 2, 1, 0 }, comment = "hm" });
        var b = JsonUtility.FromJson<SurveyState>(JsonUtility.ToJson(s));
        Assert.AreEqual(5000, b.resultsAt); Assert.AreEqual(2, b.forms[0].answers[2]); Assert.AreEqual("hm", b.forms[0].comment);
    }
}
