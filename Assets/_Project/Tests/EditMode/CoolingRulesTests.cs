using System;
using GameCore.Economy;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

public class CoolingRulesTests
{
    // ── temperature ──
    [Test] public void OneUnitFullyCools400Squares()
    {
        Assert.AreEqual(-25f, CoolingRules.LowestTemp(400, 1), 0.01f);
        Assert.AreEqual(25f, CoolingRules.LowestTemp(800, 1), 0.01f);
        Assert.AreEqual(-25f, CoolingRules.LowestTemp(800, 2), 0.01f);
        Assert.AreEqual(75f, CoolingRules.LowestTemp(400, 0), 0.01f);
        Assert.AreEqual(-25f, CoolingRules.ClampSet(-40f));
    }

    [Test] public void TheRoomCoolsTwiceAsFastAsItWarmsUpAndStopsAtTheSetpoint()
    {
        Assert.AreEqual(63f, CoolingRules.Step(75f, 36f, 400, 1, 60f), 0.01f);
        Assert.AreEqual(36f, CoolingRules.Step(38f, 36f, 400, 1, 60f), 0.01f);
        Assert.AreEqual(42f, CoolingRules.Step(36f, 36f, 400, 0, 60f), 0.01f, "no unit running: it warms up");
        Assert.AreEqual(75f, CoolingRules.Step(74f, 36f, 400, 0, 60f), 0.01f);
        Assert.AreEqual(25f, CoolingRules.Step(26f, -25f, 800, 1, 60f), 0.01f, "too few units: it stops part of the way");
    }

    [Test] public void PowerIsVeryExpensiveAndLessWhenWarmer()
    {
        Assert.AreEqual(2218f, CoolingRules.FullKw * 24f * CoolingRules.PricePerKwh, 1f);
        Assert.AreEqual(1f, CoolingRules.Effort(60f, 36f, 400, 1));
        Assert.Less(CoolingRules.Effort(60f, 60f, 400, 1), CoolingRules.Effort(36f, 36f, 400, 1));
        Assert.Less(CoolingRules.Effort(36f, 36f, 400, 1), CoolingRules.Effort(-25f, -25f, 400, 1));
        Assert.AreEqual(2f * CoolingRules.Effort(36f, 36f, 400, 2), CoolingRules.Effort(36f, 36f, 400, 1), 0.01f, "two units share the work");
        Assert.AreEqual(0f, CoolingRules.Effort(36f, 50f, 400, 1), "colder than asked for");
        Assert.AreEqual(0f, CoolingRules.Effort(60f, 36f, 400, 0));
    }

    [Test] public void AWellKeptUnitIsWorthTwoNeglectedOnes()
    {
        var u = new CoolingUnitRecord();
        Assert.AreEqual(1f, CoolingRules.Strength(u));
        u.hoursLeft = -1f; Assert.AreEqual(0.5f, CoolingRules.Strength(u));
        u.off = true; Assert.AreEqual(0f, CoolingRules.Strength(u)); Assert.IsFalse(u.On);
        Assert.AreEqual(2f * CoolingRules.Effort(36f, 36f, 400, 1f), CoolingRules.Effort(36f, 36f, 400, 0.5f), 0.01f, "twice the power for the same cold");
    }

    // ── stock ──
    [Test] public void ColdDoublesTheLifeOfStockAndFreezingDoublesItAgain()
    {
        Assert.AreEqual(2f, CoolingRules.LastsTimes(36f), 0.001f);
        Assert.AreEqual(2f, CoolingRules.LastsTimes(32f), 0.001f);
        Assert.AreEqual(4f, CoolingRules.LastsTimes(0f), 0.001f);
        Assert.AreEqual(4f, CoolingRules.LastsTimes(-25f), 0.001f);
        Assert.AreEqual(1f, CoolingRules.LastsTimes(60f), 0.001f);
        Assert.AreEqual(1f, CoolingRules.LastsTimes(75f), 0.001f);
        Assert.AreEqual(0.5f, CoolingRules.Coldness(48f), 0.001f);
    }

    [Test] public void IceComesAtFreezingAndIsThickAtMinusTen()
    {
        Assert.AreEqual(0f, CoolingRules.Frost(34f));
        Assert.AreEqual(0.25f, CoolingRules.Frost(32f), 0.001f);
        Assert.AreEqual(1f, CoolingRules.Frost(-10f), 0.001f);
        Assert.AreEqual(1f, CoolingRules.Frost(-25f), 0.001f);
    }

    static int DaysAlive(int life, float temp)
    {
        int lastGood = SpoilageRules.LastGoodDay(1, life); float credit = 0f;
        for (int day = 1; ; day++)
        {
            if (day > lastGood) return day - 1;
            for (int h = 0; h < 24; h++) lastGood += CoolingRules.AddCold(ref credit, CoolingRules.Coldness(temp), 1f);
        }
    }

    [Test] public void EveryCodeDateGetsExactlyTwiceTheDays([Values(3, 4, 5, 6, 7)] int life)
    {
        Assert.AreEqual(life * 2, DaysAlive(life, 36f));
        Assert.That(DaysAlive(life, -10f), Is.InRange(life * 4 - 1, life * 4), "ice cream");
        Assert.AreEqual(life, DaysAlive(life, 75f));
        Assert.That(DaysAlive(life, 48f), Is.InRange(life + 1, life * 2 - 1));
    }

    // ── maintenance ──
    [Test] public void TheTickerCountsRunningHoursOnly()
    {
        var u = new CoolingUnitRecord();
        CoolingRules.StepUnit(u, true, 60f, () => 0f);
        Assert.AreEqual(239f, u.hoursLeft, 0.01f);
        CoolingRules.StepUnit(u, false, 60f, () => 0f);
        Assert.AreEqual(239f, u.hoursLeft, 0.01f);
        Assert.IsTrue(u.Working, "a unit that is not overdue never breaks down");
    }

    [Test] public void OverdueUnitsBreakDownTenPercentOfTheDays()
    {
        var rnd = new Random(5); int broke = 0, finished = 0; const int runs = 4000;
        for (int i = 0; i < runs; i++)
        {
            var u = new CoolingUnitRecord { hoursLeft = 0f };
            for (int m = 0; m < 1440 && u.Working; m += 10) CoolingRules.StepUnit(u, true, 10f, () => (float)rnd.NextDouble());
            if (u.Stage != CoolingStage.Broken) continue;
            broke++; if (u.finished) finished++;
        }
        Assert.AreEqual(0.10f, broke / (float)runs, 0.02f);
        Assert.AreEqual(0.30f, finished / (float)broke, 0.08f);
    }

    [Test] public void EveryJobTakesItsTimeAndSetsTheTickerBack()
    {
        var u = new CoolingUnitRecord { hoursLeft = -14f };
        Assert.AreEqual(3000, CoolingRules.Job(u).price);
        CoolingRules.StartJob(u);
        Assert.AreEqual(CoolingEvent.None, CoolingRules.StepUnit(u, false, 500f, () => 0f, attended: false), "nobody is at it");
        Assert.AreEqual(CoolingEvent.None, CoolingRules.StepUnit(u, false, 59f, () => 0f));
        Assert.AreEqual(CoolingEvent.Serviced, CoolingRules.StepUnit(u, false, 1f, () => 0f));
        Assert.AreEqual(240f, u.hoursLeft);

        u = new CoolingUnitRecord { stage = (int)CoolingStage.Broken };
        Assert.AreEqual((CoolingStage.Repairing, 20000, 180f), CoolingRules.Job(u));
        u.finished = true;
        Assert.AreEqual((CoolingStage.Replacing, 75000, 360f), CoolingRules.Job(u));
        CoolingRules.StartJob(u);
        Assert.AreEqual(0, CoolingRules.Job(u).price, "not twice");
        Assert.AreEqual(CoolingEvent.Replaced, CoolingRules.StepUnit(u, false, 360f, () => 0f));
        Assert.IsFalse(u.finished);
    }

    [Test] public void ABrokenUnitDoesNotSellForTheFullPrice()
    {
        Assert.AreEqual(56250, CoolingRules.SellValue(new CoolingUnitRecord(), 56250));
        Assert.AreEqual(36250, CoolingRules.SellValue(new CoolingUnitRecord { stage = (int)CoolingStage.Broken }, 56250));
        Assert.AreEqual(0, CoolingRules.SellValue(new CoolingUnitRecord { stage = (int)CoolingStage.Broken, finished = true }, 56250));
        Assert.AreEqual(0, CoolingRules.SellValue(new CoolingUnitRecord { stage = (int)CoolingStage.Broken }, 10000));
    }

    // ── the tech ──
    [Test] public void TheVisitIsPaidEvenWithoutALadder()
    {
        var pm = new CoolingUnitRecord { order = (int)CoolingStage.Servicing, outside = true };
        Assert.AreEqual(0, CoolingRules.RefundWithoutLadder(pm, true));
        var broken = new CoolingUnitRecord { stage = (int)CoolingStage.Broken, order = (int)CoolingStage.Repairing, outside = true };
        Assert.AreEqual(17000, CoolingRules.RefundWithoutLadder(broken, true));
        Assert.AreEqual(20000, CoolingRules.RefundWithoutLadder(broken, false), "one visit, one fee");
        CoolingRules.StartJob(broken); Assert.AreEqual(0, CoolingRules.PaidAhead(broken), "he is at it: no money back");
        broken.outside = false; CoolingRules.Undone(broken);
        Assert.AreEqual(CoolingStage.Broken, broken.Stage); Assert.AreEqual(0, broken.order);
    }

    [Test] public void OurOwnTechNeedsPartsOnlyAndDoesNotBuildNewUnits()
    {
        Assert.AreEqual(500, CoolingRules.OwnParts(new CoolingUnitRecord()));
        Assert.AreEqual(6000, CoolingRules.OwnParts(new CoolingUnitRecord { stage = (int)CoolingStage.Broken }));
        Assert.AreEqual(0, CoolingRules.OwnParts(new CoolingUnitRecord { stage = (int)CoolingStage.Broken, finished = true }));
        Assert.AreEqual((50f, 55f), EmployeeGenerator.GetWageRange(EmployeeRole.RefrigerationTech));
        Assert.AreEqual("Refrigeration Tech", EmployeeRole.RefrigerationTech.DisplayName());
        Assert.AreEqual(FinanceCategory.Maintenance, FinanceCategory.ForWageGLLine(EmployeeRole.RefrigerationTech).topCategory);
        Assert.IsTrue(ShiftDutyService.HasShifts(EmployeeRole.RefrigerationTech));
        Assert.AreEqual(16, (int)EmployeeRole.RefrigerationTech, "saved as a number");
    }

    [Test] public void TheWayOverTheRoofGoesRoundUnits()
    {
        bool Free(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < 9 && c.y < 9 && !(c.x == 4 && c.y < 8);
        var way = RoofPath.Find(Free, new Vector2Int(1, 1), new Vector2Int(7, 1));
        Assert.AreEqual(new Vector2Int(1, 1), way[0]); Assert.AreEqual(new Vector2Int(7, 1), way[^1]);
        Assert.IsTrue(way.Exists(c => c.y == 8)); Assert.LessOrEqual(way.Count, 5);
        Assert.IsNull(RoofPath.Find(c => Free(c) && c.x != 4, new Vector2Int(1, 1), new Vector2Int(7, 1)));
        Assert.AreEqual(2, RoofPath.Find(Free, new Vector2Int(0, 0), new Vector2Int(3, 8)).Count, "straight across");
    }

    // ── rooms ──
    static (bool[,] walls, bool[,] floor) Map(params string[] rows)
    {
        var walls = new bool[rows[0].Length, rows.Length]; var floor = new bool[rows[0].Length, rows.Length];
        for (int y = 0; y < rows.Length; y++) for (int x = 0; x < rows[y].Length; x++) { walls[x, y] = rows[y][x] == '#'; floor[x, y] = rows[y][x] != ' '; }
        return (walls, floor);
    }

    [Test] public void AnOfficeIsItsOwnRoomAndAnOpenBuildingIsNone()
    {
        var (w, f) = Map("          ", " ######## ", " #....#.# ", " #....#.# ", " #....### ", " ######## ", "          ");
        var (map, sizes) = CoolingRooms.Find(w, f);
        CollectionAssert.AreEquivalent(new[] { 12, 2 }, sizes);
        Assert.AreNotEqual(map[2, 2], map[7, 2]);
        Assert.AreEqual(-1, map[1, 1]); Assert.AreEqual(-1, map[0, 0]);

        (w, f) = Map("       ", " ##### ", " #...# ", " #...# ", " #...  ", "       ");
        Assert.AreEqual(0, CoolingRooms.Find(w, f).sizes.Count);
    }

    [Test] public void ANewWallKeepsTheTemperatureOnBothSides()
    {
        var (w, f) = Map("       ", " ##### ", " #.#.# ", " #.#.# ", " ##### ", "       ");
        var (map, sizes) = CoolingRooms.Find(w, f);
        foreach (var (temp, set) in CoolingRooms.Carry(map, sizes.Count, (x, y) => (40f, 38f))) { Assert.AreEqual(40f, temp); Assert.AreEqual(38f, set); }
    }

    [Test] public void JoinedRoomsMixAndTheBiggerOneKeepsItsSetpoint()
    {
        var (w, f) = Map("      ", " #### ", " #..# ", " #..# ", " #### ", "      ");
        var (map, sizes) = CoolingRooms.Find(w, f);
        var all = CoolingRooms.Carry(map, sizes.Count, (x, y) => x == 2 && y == 2 ? (75f, 60f) : (35f, 36f));
        Assert.AreEqual(45f, all[0].temp, 0.01f); Assert.AreEqual(36f, all[0].setpoint);
        all = CoolingRooms.Carry(map, sizes.Count, (x, y) => null);
        Assert.AreEqual((75f, 36f), all[0]);
    }
}
