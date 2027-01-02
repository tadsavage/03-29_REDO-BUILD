using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class SignRulesTests
{
    private static bool[,] Walls(int length, bool alongX = true)
    {
        var w = new bool[100, 100];
        for (int i = 0; i < length; i++) if (alongX) w[5 + i, 20] = true; else w[20, 5 + i] = true;
        return w;
    }

    [TestCase(30, 0)] [TestCase(31, 1)] [TestCase(95, 1)]
    public void OnlyAWallLongerThanThirtySquares(int length, int boards)
    {
        foreach (bool x in new[] { true, false })
        {
            var runs = SignRules.LongRuns(Walls(length, x));
            Assert.AreEqual(boards, runs.Count);
            if (boards > 0) { Assert.AreEqual(x, runs[0].AlongX); Assert.AreEqual(20, runs[0].Line); Assert.AreEqual(5, runs[0].From); Assert.AreEqual(length, runs[0].Length); }
        }
    }

    [Test] public void AGapMakesTwoShortWalls()
    {
        var w = Walls(50); w[30, 20] = false;
        Assert.IsEmpty(SignRules.LongRuns(w));
    }

    [Test] public void NeverOverADoorAndOnlyOnTheInside()
    {
        for (int line = 0; line < 60; line++)
        {
            var run = new SignRules.Run(true, line, 5, 46);
            Assert.IsTrue(SignRules.Spot(run, (i, s) => s == 1 && i != 12 && (i < 30 || i > 34), out int first, out int side));
            Assert.AreEqual(1, side); Assert.GreaterOrEqual(first, 5); Assert.LessOrEqual(first + SignRules.BoardCells, 51);
            for (int i = first; i < first + SignRules.BoardCells; i++) { Assert.AreNotEqual(12, i); Assert.IsTrue(i < 30 || i > 34); }
        }
        Assert.IsFalse(SignRules.Spot(new SignRules.Run(true, 3, 5, 46), (i, s) => i % 4 != 0, out _, out _), "three squares are not enough");
    }

    [Test] public void ADoorElsewhereDoesNotMoveIt()
    {
        var run = new SignRules.Run(false, 38, 5, 46);
        SignRules.Spot(run, (i, s) => s == 1, out int first, out _);
        for (int door = 5; door < 51; door++)
        {
            if (door >= first && door < first + SignRules.BoardCells) continue;
            SignRules.Spot(run, (i, s) => s == 1 && i != door, out int now, out _);
            Assert.AreEqual(first, now);
        }
    }

    [Test] public void WallsDoNotAllPickTheSamePlace()
    {
        var at = new HashSet<int>();
        for (int line = 0; line < 30; line++) { SignRules.Spot(new SignRules.Run(true, line, 0, 46), (i, s) => s == 1, out int first, out _); at.Add(first); }
        Assert.Greater(at.Count, 12);
    }

    [Test] public void EveryPictureHangsOnceBeforeOneComesBackAndThemesTakeTurns()
    {
        var hanging = new List<string>();
        for (int i = 0; i < 12; i++)
        {
            hanging.Add(SignRules.Poster(new SignRules.Run(true, i * 7, 0, 40), hanging));
            if (i % 3 == 2) Assert.AreEqual(3, hanging.Skip(i - 2).Select(SignRules.Theme).Distinct().Count(), "safety, theft and morale");
        }
        Assert.AreEqual(12, hanging.Distinct().Count());
    }

    [Test] public void EverySignHasItsPicture()
    {
        foreach (var p in SignRules.Posters) Assert.IsNotNull(Resources.Load<Texture2D>("Signs/" + p), p);
        foreach (RoomType t in System.Enum.GetValues(typeof(RoomType))) Assert.IsNotNull(Resources.Load<Texture2D>("Signs/" + SignRules.RoomPicture(t)), t.ToString());
        Assert.AreEqual("Room_Restroom", SignRules.RoomPicture(RoomType.DingyBathroom));
    }
}
