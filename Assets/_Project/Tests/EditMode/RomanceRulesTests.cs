using System.Collections.Generic;
using NUnit.Framework;

public class RomanceRulesTests
{
    /// <summary>16 people, whoever clicks may start something. Counts over many crews and 200 days each.</summary>
    [Test] public void AboutOneAffairInEightLasts()
    {
        var rnd = new System.Random(11); float R() => (float)rnd.NextDouble();
        int affairs = 0, official = 0, weddings = 0, found = 0, fists = 0, guns = 0; const int crews = 300, days = 200;
        for (int c = 0; c < crews; c++)
        {
            var all = new List<Romance>(); int lastGun = -1000;
            var taken = new bool[16]; for (int i = 0; i < 16; i++) taken[i] = R() < RomanceRules.TakenChance;
            for (int day = 1; day <= days; day++)
            {
                for (int i = all.Count - 1; i >= 0; i--)
                {
                    var r = all[i]; int a = int.Parse(r.a), b = int.Parse(r.b);
                    int Count(string g) { int n = 0; foreach (var x in all) if (x.stage != RomanceStage.Crush && RomanceRules.Has(x, g)) n++; return n; }
                    bool t = taken[a] || taken[b] || Count(r.a) > 1 || Count(r.b) > 1;
                    switch (RomanceRules.Day(r, day, t, R()))
                    {
                        case RomanceTurn.Begins: r.stage = RomanceStage.Affair; r.since = day; affairs++; break;
                        case RomanceTurn.Fizzles: case RomanceTurn.BreaksUp: all.RemoveAt(i); break;
                        case RomanceTurn.Official: r.stage = RomanceStage.Couple; r.since = day; official++; break;
                        case RomanceTurn.Engaged: r.stage = RomanceStage.Married; r.since = day; weddings++; break;
                        case RomanceTurn.FoundOut:
                            found++; all.RemoveAt(i);
                            var how = RomanceRules.HowBad(R(), day, lastGun);
                            if (how == Showdown.FistFight) fists++; else if (how == Showdown.Shooting) { guns++; lastGun = day; }
                            break;
                    }
                }
                int going = 0; foreach (var x in all) if (x.stage != RomanceStage.Married) going++;
                if (going < RomanceRules.MostRomances && R() < RomanceRules.NewCrush) all.Add(new Romance { a = rnd.Next(8).ToString(), b = (8 + rnd.Next(8)).ToString(), since = day });
            }
        }
        float per100 = 100f / (crews * (float)days);
        TestContext.WriteLine($"per 100 days: affairs {affairs * per100:0.0}, found out {found * per100:0.00}, fights {fists * per100:0.00}, shootings {guns * per100:0.000}, weddings {weddings * per100:0.00}; official {(float)official / affairs:0.000} of affairs");
        Assert.That((float)official / affairs, Is.InRange(0.10f, 0.16f));
        Assert.That(affairs * per100, Is.InRange(4f, 14f));
        Assert.Less(guns * per100, 0.5f);
        Assert.Greater(guns, 0);
        Assert.That(weddings * per100, Is.InRange(0.3f, 1.5f));
    }

    [Test] public void NoSecondShootingWithinAHundredDays()
    {
        Assert.AreEqual(Showdown.Shooting, RomanceRules.HowBad(0f, 150, -1000));
        Assert.AreNotEqual(Showdown.Shooting, RomanceRules.HowBad(0f, 150, 60));
        Assert.AreNotEqual(Showdown.Shooting, RomanceRules.HowBad(0f, 10, -1000));
    }

    [Test] public void TakenPeopleNeverGoOfficial()
    {
        var r = new Romance { stage = RomanceStage.Affair, since = 0 };
        for (int i = 0; i < 1000; i++) Assert.AreNotEqual(RomanceTurn.Official, RomanceRules.Day(r, 50, true, i / 1000f));
    }

    [Test] public void ExesAreOnIceForAWeek()
    {
        var l = new List<BreakUp> { new BreakUp { a = "x", b = "y", day = 10 } };
        Assert.IsTrue(RomanceRules.OnIce(l, "y", "x", 16));
        Assert.IsFalse(RomanceRules.OnIce(l, "y", "x", 17));
        Assert.IsFalse(RomanceRules.OnIce(l, "y", "z", 11));
    }
}
