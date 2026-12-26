using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>Traits, the wheel, life events, rookie habits and theft (2026-12-26), and what they do to a crew in two weeks.</summary>
public class TraitRulesTests
{
    private static Func<float> Rnd(int seed) { var r = new System.Random(seed); return () => (float)r.NextDouble(); }
    private static TraitSlot T(TraitPair p, bool good) => new() { pair = p, good = good };
    private static readonly TraitPair[] All = (TraitPair[])Enum.GetValues(typeof(TraitPair));

    [Test] public void EveryPairHasItsWords()
    {
        Assert.AreEqual(All.Length, TraitRules.Book.Length); Assert.AreEqual(27, All.Length); Assert.AreEqual(4, All.Count(TraitRules.Rare));
        var names = new HashSet<string>();
        foreach (var p in All)
            foreach (bool good in new[] { true, false })
            {
                Assert.IsTrue(names.Add(TraitRules.Name(p, good)), p.ToString()); Assert.IsNotEmpty(TraitRules.Text(p, good)); Assert.LessOrEqual(TraitRules.Text(p, good).Length, 75);
                Assert.IsNotNull(Resources.Load<Texture2D>("Skills/icon_" + TraitRules.Of(p).icon), TraitRules.Of(p).icon);
                if (!TraitRules.Rare(p)) Assert.IsNotEmpty(ApplicantPitch.Line(p, good), p.ToString());
            }
        // Saved as numbers: the first six are in old games.
        Assert.AreEqual("Overtime Vampire", TraitRules.Name(0, true)); Assert.AreEqual("Needs the Hours", TraitRules.Name((TraitPair)5, false)); Assert.AreEqual(26, (int)TraitPair.Bones);
    }

    [TestCase(20, 0.30f)] [TestCase(-1, 0.50f)] [TestCase(55, 0.50f)] [TestCase(75, 0.70f)]
    public void Applicants(int score, float thirdGood)
    {
        var rnd = Rnd(3); int three = 0, good = 0; const int n = 20000;
        for (int i = 0; i < n; i++)
        {
            var l = TraitRules.Roll(score, rnd);
            Assert.That(l.Count, Is.InRange(2, 3)); Assert.IsTrue(l[0].good); Assert.IsFalse(l[1].good);
            Assert.AreEqual(l.Count, l.Select(t => t.pair).Distinct().Count()); Assert.IsFalse(l.Any(t => TraitRules.Rare(t.pair)));
            if (l.Count == 3) { three++; if (l[2].good) good++; }
        }
        Assert.AreEqual(0.5f, three / (float)n, 0.02f); Assert.AreEqual(thirdGood, good / (float)three, 0.02f);
    }

    [Test] public void TheWheelKeepsItsOdds()
    {
        var rnd = Rnd(5); int good = 0, bad = 0, rare = 0, rareBad = 0; const int n = 40000; bool flipped = false;
        for (int i = 0; i < n; i++)
        {
            var has = new List<TraitSlot> { T(TraitPair.Outlook, true), T(TraitPair.Snacks, false), T(TraitPair.Rats, false), T(TraitPair.Coffee, true), T(TraitPair.Luck, false) };
            var w = TraitRules.Spin(has, 1, rnd);
            Assert.IsFalse(has.Where((_, k) => k != 1).Any(t => t.pair == w.pair)); Assert.IsFalse(w.pair == TraitPair.Snacks && !w.good);
            if (w.pair == TraitPair.Snacks) flipped = true;
            if (TraitRules.Rare(w.pair)) { rare++; if (!w.good) rareBad++; } else if (w.good) good++; else bad++;
        }
        Assert.AreEqual(0.55f, good / (float)n, 0.02f); Assert.AreEqual(0.35f, bad / (float)n, 0.02f); Assert.AreEqual(0.10f, rare / (float)n, 0.01f); Assert.AreEqual(0.5f, rareBad / (float)rare, 0.04f);
        Assert.IsTrue(flipped);
    }

    [TestCase(1, 4, 0)] [TestCase(4, 5, 1)] [TestCase(4, 10, 2)] [TestCase(5, 6, 0)] [TestCase(19, 20, 1)] [TestCase(20, 20, 0)] [TestCase(1, 20, 4)]
    public void SpinsPerLevel(int from, int to, int want) => Assert.AreEqual(want, TraitRules.Spins(from, to));
    [TestCase(1, 5)] [TestCase(5, 10)] [TestCase(14, 15)] [TestCase(20, 0)] public void NextSpin(int level, int want) => Assert.AreEqual(want, TraitWheel.NextAt(level));

    [Test] public void LifeFlipsAddsAndStopsAtFive()
    {
        var l = new List<TraitSlot> { T(TraitPair.Outlook, true) };
        Assert.AreEqual(TraitChange.Flipped, TraitRules.Give(l, TraitPair.Outlook, false)); Assert.IsFalse(l[0].good);
        Assert.AreEqual(TraitChange.Nothing, TraitRules.Give(l, TraitPair.Outlook, false));
        foreach (var p in new[] { TraitPair.Rats, TraitPair.Luck, TraitPair.Fists, TraitPair.Stomach }) Assert.AreEqual(TraitChange.Added, TraitRules.Give(l, p, true));
        Assert.AreEqual(TraitChange.Nothing, TraitRules.Give(l, TraitPair.Safety, true)); Assert.AreEqual(5, l.Count);
        Assert.AreEqual(TraitChange.Flipped, TraitRules.Give(l, TraitPair.Rats, false));
        Assert.IsTrue(TraitRules.LifeMay(0, 3, 0.4f)); Assert.IsFalse(TraitRules.LifeMay(0, 3, 0.6f)); Assert.IsFalse(TraitRules.LifeMay(3, 9, 0f)); Assert.IsTrue(TraitRules.LifeMay(3, 10, 0f));
    }

    [Test] public void OldSavesKeepTheirThree()
    {
        var l = new List<TraitSlot> { T(TraitPair.Overtime, true), T(TraitPair.Habit, true), T(TraitPair.Skin, false) };
        Assert.IsTrue(TraitRules.Clean(l)); Assert.AreEqual(3, l.Count); Assert.IsTrue(l[0].good && l[1].good && !l[2].good);
        l.Add(T(TraitPair.Skin, true)); l.Add(null); l.Add(T((TraitPair)99, true));
        Assert.IsTrue(TraitRules.Clean(l)); Assert.AreEqual(3, l.Count);
        Assert.IsFalse(TraitRules.Clean(new List<TraitSlot>())); Assert.IsFalse(TraitRules.Clean(null));
    }

    [Test] public void AccidentSizes()
    {
        Assert.AreEqual(AccidentSeverity.Minor, TraitRules.Size(AccidentSeverity.Minor, true, false)); Assert.AreEqual(AccidentSeverity.LostLimb, TraitRules.Size(AccidentSeverity.Fatal, true, false));
        Assert.AreEqual(AccidentSeverity.Moderate, TraitRules.Size(AccidentSeverity.Fatal, false, true)); Assert.AreEqual(AccidentSeverity.Minor, TraitRules.Size(AccidentSeverity.Fatal, true, true));
        Assert.AreEqual(AccidentSeverity.Serious, TraitRules.Size(AccidentSeverity.Serious, false, false));
        Assert.AreEqual("Careful", AccidentRules.CareTag(TraitRules.Safety(20f, true, false))); Assert.AreEqual("Careless", AccidentRules.CareTag(TraitRules.Safety(90f, false, true))); Assert.AreEqual(55f, TraitRules.Safety(55f, false, false));
    }

    [Test] public void RookieHabits()
    {
        Assert.AreEqual(2.5f, TraitRules.Late(1), .001f); Assert.AreEqual(1f, TraitRules.Late(5), .001f); Assert.AreEqual(.6f, TraitRules.Late(10), .001f); Assert.AreEqual(.3f, TraitRules.Late(20), .001f);
        Assert.AreEqual(2f, TraitRules.Slack(1), .001f); Assert.AreEqual(1f, TraitRules.Slack(5), .001f); Assert.AreEqual(.3f, TraitRules.Slack(20), .001f);
        Assert.AreEqual(.35f, 1f - Mathf.Pow(1f - TraitRules.MostPerHour, 8f), .001f);
        // The unhappiest, most tired rookie with every bad trait still comes in on time two shifts out of three; a Human Timeclock always does.
        int away = 0; for (int i = 0; i < 1000; i++) if (HrRules.RollShift(0f, 100f, false, false, 0.25f, i / 1000f, 0.5f, 7.5f) != 0) away++;
        Assert.That(away, Is.InRange(340, 351));
        for (int i = 0; i < 1000; i++) Assert.AreEqual(0, HrRules.RollShift(0f, 100f, false, false, 0.25f, i / 1000f, 0.5f, 0f));
    }

    [Test] public void Theft()
    {
        Assert.AreEqual(.05f, TraitRules.TheftPerShift(20, true, false)); Assert.AreEqual(.01f, TraitRules.TheftPerShift(4, false, false)); Assert.AreEqual(0f, TraitRules.TheftPerShift(5, false, false)); Assert.AreEqual(0f, TraitRules.TheftPerShift(1, false, true));
        Assert.IsFalse(TraitRules.Named(false, false, 0f, 0f)); Assert.IsTrue(TraitRules.Named(true, false, .4f, .9f)); Assert.IsFalse(TraitRules.Named(true, true, .6f, .6f)); Assert.IsTrue(TraitRules.Named(false, true, .9f, .4f));
        Assert.AreEqual(HrStep.Final, HrRules.Next(HrStep.None, Infraction.Theft)); Assert.AreEqual(HrStep.Termination, HrRules.Next(HrStep.Final, Infraction.Theft));
        Assert.AreEqual(HrStep.WrittenTwo, HrRules.Next(HrStep.None, Infraction.Theft, true)); Assert.AreEqual(HrStep.Verbal, HrRules.Next(HrStep.None, Infraction.Late, true));
        Assert.AreEqual("Stealing", HrRules.Name(Infraction.Theft)); Assert.IsTrue(HrLines.What.ContainsKey(Infraction.Theft));
    }

    [Test] public void RaisesAndLove()
    {
        var t = new JobTalk { lastAskDay = 10, lastAskLevel = 3 };
        Assert.IsFalse(JobTalkRules.WantsRaise(t, 20f, 30, 3, 17, 2f)); Assert.IsTrue(JobTalkRules.WantsRaise(t, 20f, 30, 3, 24, 2f)); Assert.IsTrue(JobTalkRules.WantsRaise(t, 20f, 30, 3, 14, .5f));
        var r = new Romance { stage = RomanceStage.Crush, since = 1 };
        Assert.AreEqual(RomanceTurn.Fizzles, RomanceRules.Day(r, 9, false, .3f)); Assert.AreEqual(RomanceTurn.Begins, RomanceRules.Day(r, 9, false, .3f, 1.5f));
    }

    // ── two weeks ─────────────────────────────────────────────────────────────────────────────────────────

    private struct Result { public float writeUps, late, gone, thefts, stolen, slack, accidents, fired; }

    /// <summary>Crews of ten for two weeks with a supervisor who sees a fifth of what happens. Per crew and week.</summary>
    private static Result Crew(Func<int, int> level, bool newWay, float morale = 58f, float fatigue = 25f)
    {
        var R = Rnd(11); const int crews = 400, days = 14, people = 10; const float seen = .2f; var n = new Result();
        for (int c = 0; c < crews; c++)
        {
            var file = new HrFile[people]; var who = new List<TraitSlot>[people]; var risk = new float[people];
            for (int p = 0; p < people; p++) { file[p] = new HrFile(); who[p] = TraitRules.Roll(-1, R); }
            bool Has(int p, TraitPair t, bool good) => newWay && who[p].Any(x => x.pair == t && x.good == good);
            float By(int p, TraitPair t, float good, float bad) => Has(p, t, true) ? good : Has(p, t, false) ? bad : 1f;
            for (int d = 1; d <= days; d++)
            {
                bool stolen = false, small = false; int lv = level(d);
                for (int p = 0; p < people; p++)
                {
                    var f = file[p]; HrRules.Forgive(f, d); risk[p] = Mathf.Max(0f, risk[p] - 60f);
                    if ((d + p) % 7 < 2) { risk[p] = 0f; continue; }
                    float m = Mathf.Clamp(morale + (R() - .5f) * 30f, 0f, 100f), t = Mathf.Clamp(fatigue + (R() - .5f) * 30f, 0f, 100f); bool scared = HrRules.Scared(f, d);
                    Infraction? what = null;
                    int late = HrRules.RollShift(m, t, scared, false, 0f, R(), R(), newWay ? TraitRules.Late(lv) * By(p, TraitPair.Clock, 0f, 3f) : 1f);
                    if (late != 0) { what = late < 0 ? Infraction.NoShow : Infraction.Late; if (late < 0) n.gone++; else n.late++; }
                    for (int h = 0; late >= 0 && h < 8; h++)
                    {
                        risk[p] = Mathf.Min(100f, risk[p] + AccidentRules.HourGain(t, m, 55f, p < 5, false) * GrowthRules.Risk(lv) * By(p, TraitPair.Safety, .75f, 1.25f)); if (h == 3) risk[p] = Mathf.Max(0f, risk[p] - 25f);
                        if (R() < AccidentRules.ChancePerHour(risk[p])) n.accidents++;
                        float slack = HrRules.SlackChance(m, scared); if (newWay) slack = Mathf.Min(TraitRules.MostPerHour, slack * TraitRules.Slack(lv) * By(p, TraitPair.Phone, .5f, 2f));
                        bool idle = R() < slack; if (idle) n.slack++;
                        if (newWay && !stolen && R() < TraitRules.TheftPerShift(lv, Has(p, TraitPair.Honesty, false), Has(p, TraitPair.Honesty, true)) / 8f)
                        {
                            stolen = true; n.stolen++;
                            if (TraitRules.Named(R() < .25f, Enumerable.Range(0, people).Any(o => o != p && Has(o, TraitPair.Honesty, true)), R(), R())) { n.thefts++; what = Infraction.Theft; }
                        }
                        if (what != null) continue;
                        if (R() < HrRules.MistakeChance(m, t, lv, scared) * By(p, TraitPair.Care, .5f, 2f) && R() < seen) what = Infraction.Inaccurate;
                        else if (idle && R() < seen) what = Infraction.Slacking;
                        else if (R() < HrRules.RecklessChance(risk[p], scared) && R() < seen) what = Infraction.Reckless;
                    }
                    if (what == null) continue;
                    if (HrRules.StartsAt(what.Value) == HrStep.Verbal) { if (small) continue; small = true; }   // HR takes one small one a day
                    n.writeUps++; f.step = HrRules.Next(f.step, what.Value, Has(p, TraitPair.Talk, true) && R() < 1f / 3f); f.stepDay = d; f.sheets.Add(new WriteUp { day = d, what = what.Value, open = false });
                    if (f.step == HrStep.Termination) { n.fired++; file[p] = new HrFile(); }
                }
            }
        }
        float k = 1f / crews / (days / 7f);
        return new Result { writeUps = n.writeUps * k, late = n.late * k, gone = n.gone * k, thefts = n.thefts * k, stolen = n.stolen * k, slack = n.slack * k, accidents = n.accidents * k, fired = n.fired * k };
    }

    [Test] public void TwoWeeksOfRookiesAndVeterans()
    {
        int Rookie(int d) => Mathf.Min(7, 1 + d / 2);
        var before = Crew(Rookie, false); var rookies = Crew(Rookie, true); var ten = Crew(_ => 10, true); var sad = Crew(Rookie, true, 25f, 60f);
        void Say(string who, Result r) => TestContext.WriteLine($"{who}: write-ups {r.writeUps:0.00}, late {r.late:0.00}, not there {r.gone:0.00}, standing around {r.slack:0.00}, stolen {r.stolen:0.00} (named {r.thefts:0.00}), accidents {r.accidents:0.00}, fired {r.fired:0.00} per week");
        Say("rookies as before", before); Say("rookies now", rookies); Say("level 10", ten); Say("unhappy tired rookies", sad);
        Assert.Less(rookies.writeUps, 4f); Assert.Less(ten.writeUps, rookies.writeUps); Assert.Less(rookies.late + rookies.gone, 2.5f); Assert.Less(rookies.stolen, 1f); Assert.Less(rookies.fired, .3f); Assert.Greater(sad.writeUps, rookies.writeUps);
    }
}
