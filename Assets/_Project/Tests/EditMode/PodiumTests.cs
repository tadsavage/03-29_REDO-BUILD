using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

public class PodiumTests
{
    private static PodiumPerson P(string name, EmployeeRole role = EmployeeRole.ReachTruckOperator, int minutes = 480, float work = 9f, int pallets = 0, int cases = 0, params string[] notes) => new()
    {
        rec = new EmployeeRecord { employeeGuid = "g-" + name, employeeName = name, role = role, gender = EmployeeGender.Female },
        minutes = minutes, work = work, jobs = pallets, pallets = pallets, cases = cases,
        notes = notes.Select(n => new EmployeeCareer.CareerEvent { day = 1, text = n }).ToList(),
    };

    private static List<PodiumPlace> Show(params PodiumPerson[] crew) => PodiumRules.Build(crew, new System.Random(1), new HashSet<int>());

    [Test] public void FifthComesFirst_BestLast()
    {
        var show = Show(P("a", work: 2f), P("b", work: 12f), P("c", work: 4f), P("d", work: 6f), P("e", work: 8f), P("f", work: 1f));
        Assert.AreEqual(new[] { 5, 4, 3, 2, 1 }, show.Select(s => s.place).ToArray());
        Assert.AreEqual(new[] { "a", "c", "d", "e", "b" }, show.Select(s => s.who.rec.employeeName).ToArray());
    }

    [Test] public void SmallCrew_StillEndsWithFirstPlace()
    {
        Assert.AreEqual(new[] { 2, 1 }, Show(P("a"), P("b", work: 3f)).Select(s => s.place).ToArray());
        Assert.AreEqual(0, Show().Count);
    }

    [Test] public void AJobWithFewBigTasks_CanBeatAJobWithManySmallOnes()
    {
        // 6 trailers' worth of unloading in 8 hours is a better day than an ordinary reach truck shift
        var show = Show(P("stocker", EmployeeRole.DockStockerOperator, work: 8f), P("reach", work: 9f, pallets: 9));
        Assert.AreEqual("stocker", show[^1].who.rec.employeeName);
    }

    [Test] public void TenBrilliantMinutes_DoNotWin()
    {
        Assert.AreEqual("steady", Show(P("steady"), P("flash", minutes: 10, work: 5f))[^1].who.rec.employeeName);
    }

    [Test] public void TopThree_NeverMadeUp()
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var show = PodiumRules.Build(Enumerable.Range(0, 6).Select(i => P("p" + i, minutes: 0, work: 0f)), new System.Random(seed), new HashSet<int>());
            foreach (var s in show) { Assert.AreEqual(s.place >= 4, s.madeUp, "place " + s.place); Assert.IsNotEmpty(s.line); StringAssert.DoesNotContain("{", s.line); }
        }
    }

    [Test] public void FourthAndFifth_TellTheTruthWhenThereIsOne()
    {
        var show = Show(P("a"), P("b"), P("c"), P("d", work: 1f, notes: "Reached level 4"), P("e", work: 0f, minutes: 30));
        Assert.AreEqual("d reached level 4.", show[1].line); Assert.IsFalse(show[1].madeUp);
        Assert.IsTrue(show[0].madeUp);
    }

    [Test] public void FireHero_BeatsAnOrdinaryDay_AndGetsTheStory()
    {
        var show = Show(P("busy", work: 14f), P("hero", work: 5f, notes: "Put out the fire in the break room (3 squares, 4 min)"));
        Assert.AreEqual("hero", show[^1].who.rec.employeeName);
        Assert.AreEqual("hero put out the fire in the break room. The fire department charges $1,200 a visit.", show[^1].line);
    }

    [Test] public void Stories_FromTheNotesTheGameWrites()
    {
        Assert.AreEqual("x got a raise, from $18.50 to $20.00 an hour.", PodiumLines.Story(P("x", notes: "Raise: $18.50 to $20.00 an hour")));
        Assert.AreEqual("x broke up a fight between Al Bo and Cy Do.", PodiumLines.Story(P("x", notes: new[] { "Reached level 2", "Broke up a fight between Al Bo and Cy Do" })));
        Assert.IsNull(PodiumLines.Story(P("x", notes: new[] { "Stole a case of Tea", "Something nobody listed" })));
        Assert.IsNull(PodiumLines.Story(P("x", notes: "Turned around by Boss Lady")));
        Assert.Less(PodiumLines.Points("Stole a case of Tea"), 0f);
    }

    [Test] public void Facts_ReadWell()
    {
        Assert.AreEqual("x moved 1 pallet in 8 hours.", PodiumLines.Facts(P("x", pallets: 1, work: 1f)));
        Assert.AreEqual("x picked 138 cases in 30 minutes.", PodiumLines.Facts(P("x", EmployeeRole.OrderSelector, 30, 0f, 0, 138)));
        Assert.AreEqual("x put in 1 hour as Security.", PodiumLines.Facts(P("x", EmployeeRole.Security, 60, 0f)));
        StringAssert.EndsWith("above normal for the job.", PodiumLines.Facts(P("x", pallets: 20, work: 20f)));
        Assert.AreEqual("x hasn't clocked in yet and is already on the podium.", PodiumLines.Facts(P("x", minutes: 0, work: 0f)));
    }

    [Test] public void Jokes_AllFifty_NoneTwiceUntilAllWereTold()
    {
        Assert.AreEqual(50, PodiumLines.Jokes.Length); Assert.AreEqual(50, PodiumLines.Jokes.Distinct().Count());
        StringAssert.StartsWith("{name} showed up.", PodiumLines.Jokes[PodiumLines.FifthOnly]);
        var used = new HashSet<int>(); var rng = new System.Random(3); var heard = new HashSet<int>();
        for (int i = 0; i < 50; i++) Assert.IsTrue(heard.Add(PodiumRules.PickJoke(5, rng, used, new HashSet<int>())));
        Assert.AreEqual(50, heard.Count);
        PodiumRules.PickJoke(5, rng, used, new HashSet<int>());
        Assert.AreEqual(1, used.Count);
        for (int i = 0; i < 300; i++) Assert.AreNotEqual(PodiumLines.FifthOnly, PodiumRules.PickJoke(4, rng, used, new HashSet<int>()));
    }

    [Test] public void Jokes_NeverTheSameTwiceInOneShow()
    {
        var used = new HashSet<int>(Enumerable.Range(0, 49));    // one left, and it is the fifth-place one
        var told = new HashSet<int>();
        int a = PodiumRules.PickJoke(5, new System.Random(1), used, told), b = PodiumRules.PickJoke(4, new System.Random(1), used, told);
        Assert.AreNotEqual(a, b);
    }

    [Test] public void Pronouns()
    {
        var r = new EmployeeRecord { employeeName = "Al", gender = EmployeeGender.Male };
        Assert.AreEqual("Al lifted with his legs. His back sent flowers.", PodiumLines.Fill(PodiumLines.Jokes[11], r));
        r.gender = EmployeeGender.Female;
        Assert.AreEqual("Al hugged the vending machine for nine minutes. We let her have that.", PodiumLines.Fill(PodiumLines.Jokes[27], r));
    }

    [Test] public void Boo_FollowsHowMuchTheyAreLiked()
    {
        EmployeeRecord Star(float liked) => new() { employeeGuid = "star", hr = new HrFile { likeRolled = true, liked = liked } };
        int Boos(EmployeeRecord s) => Enumerable.Range(0, 200).Count(i => PodiumRules.Boos("w" + i, s));
        Assert.AreEqual(200, Boos(Star(10f))); Assert.AreEqual(0, Boos(Star(60f)));
        Assert.That(Boos(Star(35f)), Is.InRange(60, 130));
        Assert.AreEqual(0, Boos(new EmployeeRecord { employeeGuid = "new" }));
    }

    // ── awards ──

    [Test] public void Awards_OfADay()
    {
        var crew = new[] { P("a", work: 14f, pallets: 14), P("b", work: 6f, pallets: 20), P("c", EmployeeRole.OrderSelector, work: 5f, cases: 80), P("d", work: 1f, notes: "Broke up a fight between Al and Bo") };
        var won = AwardRules.Of(3, crew);
        Assert.AreEqual("a", won.Single(w => w.kind == AwardKind.Worker).name);
        Assert.AreEqual("b", won.Single(w => w.kind == AwardKind.Pallets).name);
        Assert.AreEqual("c", won.Single(w => w.kind == AwardKind.Cases).name);
        Assert.AreEqual("d", won.Single(w => w.kind == AwardKind.Hero).name);
    }

    [Test] public void NoAwards_ForADayNobodyWorked() => Assert.AreEqual(0, AwardRules.Of(1, new[] { P("a", minutes: 0, work: 0f), P("b", minutes: 60, work: 0f) }).Count);

    [Test] public void Records_FallOnlyWhenBeaten()
    {
        var book = new AwardBook();
        var one = new[] { P("a", pallets: 10) };
        Assert.IsNotEmpty(AwardRules.Enter(book, 1, AwardRules.Of(1, one), one));
        Assert.AreEqual(0, AwardRules.Enter(book, 2, AwardRules.Of(2, one), one).Count);
        var two = new[] { P("b", pallets: 11) };
        Assert.IsTrue(AwardRules.Enter(book, 3, AwardRules.Of(3, two), two).Any(r => r.kind == CompanyRecord.Pallets));
        Assert.AreEqual("b", book.records.Single(r => r.kind == CompanyRecord.Pallets).name);
        Assert.AreEqual(1, book.records.Count(r => r.kind == CompanyRecord.Pallets));
    }

    [Test] public void Book_KeepsSixtyDays_AndADayOnlyOnce()
    {
        var book = new AwardBook(); var crew = new[] { P("a", pallets: 10) };
        for (int d = 1; d <= 100; d++) AwardRules.Enter(book, d, AwardRules.Of(d, crew), crew);
        int n = book.days.Count;
        AwardRules.Enter(book, 100, AwardRules.Of(100, crew), crew);
        Assert.AreEqual(n, book.days.Count);
        Assert.AreEqual(60, book.days.Select(a => a.day).Distinct().Count());
    }

    [Test]
    public void SignIsDarkThenBlindingThenCalm()
    {
        Assert.AreEqual(0f, PodiumDisco.Glare(-1f));
        Assert.AreEqual(0f, PodiumDisco.Glare(PodiumDisco.Blackout - 0.01f));
        Assert.AreEqual(1f, PodiumDisco.Glare(PodiumDisco.Blackout + 0.1f), 0.01f);
        float before = 1.01f;
        for (float s = 0.1f; s < PodiumDisco.Blind; s += 0.2f) { float g = PodiumDisco.Glare(PodiumDisco.Blackout + s); Assert.Less(g, before); before = g; }
        Assert.AreEqual(0f, PodiumDisco.Glare(PodiumDisco.Blackout + PodiumDisco.Blind + 0.2f), 0.001f);
    }

    [Test]
    public void HornsCountThePlaces_AndTheVoiceFollowsThem()
    {
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 0 }, new[] { 5, 4, 3, 2, 1 }.Select(PodiumSound.Toots).ToArray());      // 0 = the long one
        Assert.AreEqual(0f, PodiumSound.ShowTime(0, 3.6f, 6.2f));
        Assert.AreEqual(3.6f, PodiumSound.ShowTime(5, 3.6f, 6.2f), 0.001f);
        Assert.AreEqual(28.4f, PodiumSound.ShowTime(1, 3.6f, 6.2f), 0.001f);
    }

    [Test]
    public void PeekingRat_ComesUp_BlinksTwiceOverHisShades_AndGoes()
    {
        Assert.AreEqual(0f, PodiumDisco.PeekUp(0f)); Assert.AreEqual(1f, PodiumDisco.PeekUp(3f)); Assert.AreEqual(0f, PodiumDisco.PeekUp(6.5f));
        int blinks = 0; bool shut = false;
        for (float s = 0f; s < 6.5f; s += 0.02f)
        {
            bool now = PodiumDisco.PeekBlink(s) > 0.6f;
            if (now && !shut) { blinks++; Assert.Greater(PodiumDisco.PeekLook(s), 0.95f); Assert.Greater(PodiumDisco.PeekUp(s), 0.95f); }
            shut = now;
        }
        Assert.AreEqual(2, blinks);
        Assert.AreEqual(-1f, PodiumDisco.PeekTurn(2.1f), 0.001f); Assert.AreEqual(1f, PodiumDisco.PeekTurn(3.1f), 0.001f); Assert.AreEqual(0f, PodiumDisco.PeekTurn(4.35f), 0.001f);     // left, right, at you
    }
}
