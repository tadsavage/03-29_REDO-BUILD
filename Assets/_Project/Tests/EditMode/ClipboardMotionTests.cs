using NUnit.Framework;
using UnityEngine;

public class ClipboardMotionTests
{
    const float Catch = ClipboardMotion.DropTime, Still = ClipboardMotion.DropTime + ClipboardMotion.SwingTime;

    [Test] public void FallsFromTheTopAndIsCaught()
    {
        Assert.AreEqual(-500f, ClipboardMotion.Drop(0f, 500f), 0.01f);
        Assert.Less(ClipboardMotion.Drop(Catch * 0.5f, 500f), -300f);
        Assert.AreEqual(0f, ClipboardMotion.Drop(Catch, 500f), 0.01f);
        Assert.Greater(ClipboardMotion.Drop(Catch + 0.04f, 500f), 8f, "jerks below the nail");
    }

    [Test] public void ShortNotesRunUphill()
    {
        Assert.Less(ClipboardMotion.WritingAngle("Quick-save successful".Length), -8f);
        Assert.Less(ClipboardMotion.WritingAngle(200), 0f);
        Assert.Greater(ClipboardMotion.WritingAngle(200), -4f);
    }

    [Test] public void NoJumpAnywhere()
    {
        for (float t = 0f; t < Still + 0.2f; t += 0.002f)
        {
            Assert.Less(Mathf.Abs(ClipboardMotion.Tilt(t + 0.002f) - ClipboardMotion.Tilt(t)), 0.3f, $"tilt at {t}");
            Assert.Less(Mathf.Abs(ClipboardMotion.Drop(t + 0.002f, 500f) - ClipboardMotion.Drop(t, 500f)), 7f, $"drop at {t}");
            Assert.Less(Mathf.Abs(ClipboardMotion.Turn(t + 0.002f) - ClipboardMotion.Turn(t)), 0.3f, $"turn at {t}");
            Assert.Less(Mathf.Abs(ClipboardMotion.Turn(t)), 17f, "only faintly");
        }
    }

    [Test] public void PluckedItHopsAndDropsOffTheScreen()
    {
        Assert.AreEqual(0f, ClipboardMotion.Pluck(0f));
        Assert.Less(ClipboardMotion.Pluck(0.05f), 0f, "a little hop first");
        Assert.Greater(ClipboardMotion.Pluck(1.1f), 1100f);
    }

    [Test] public void LoosePaperFloatsUpThenDownAndOutWithoutAJump()
    {
        foreach (float seed in new[] { 0.1f, 0.5f, 0.9f })
        {
            ClipboardMotion.Flutter(0.2f, 1f, seed, out var early, out _, out _, out _);
            ClipboardMotion.Flutter(6f, 1f, seed, out var late, out _, out _, out _);
            Assert.Less(early.y, 0f); Assert.Greater(late.y, 1000f); Assert.Greater(late.x, 300f);
            var last = Vector2.zero;
            for (float t = 0.002f; t < 6f; t += 0.002f)
            {
                ClipboardMotion.Flutter(t, 1f, seed, out var at, out _, out _, out _);
                Assert.Less((at - last).magnitude, 4f, $"at {t}");
                last = at;
            }
        }
    }

    [Test] public void ANewOneWedgesInAndTheOthersStayInOrder()
    {
        var row = new System.Collections.Generic.List<char>();
        foreach (char c in "ABCDE") row.Insert(ClipboardMotion.Wedge(row.Count), c);
        Assert.AreEqual("BDECA", new string(row.ToArray()));
    }

    [Test] public void FiveHangSideBySideAndStayOnTheScreen()
    {
        Assert.AreEqual(0f, ClipboardMotion.Place(0, 1, 350f, 1920f));
        Assert.AreEqual(-ClipboardMotion.Place(1, 2, 350f, 1920f), ClipboardMotion.Place(0, 2, 350f, 1920f), 0.01f);
        foreach (float screen in new[] { 1920f, 1440f })
            for (int i = 0; i < ClipboardMotion.Most; i++)
                Assert.LessOrEqual(Mathf.Abs(ClipboardMotion.Place(i, ClipboardMotion.Most, 350f, screen)) + 175f, screen * 0.5f + 0.01f);
    }

    [Test] public void RedInkOnWhatMattersAndAlwaysSomeOfBoth()
    {
        Assert.AreEqual("Quick-save [successful]", Show("Quick-save successful"));
        Assert.AreEqual("[PO IG2544] is [$1,200] short.", Show("<b>PO IG2544</b> is <color=#ff0000>$1,200</color> short."));
        Assert.AreEqual("[No] door free for [PO IG2007]", Show("No door free for PO IG2007"));
    }

    static string Show(string message) =>
        ClipboardInk.Write(message, out _).Replace("<color=" + ClipboardInk.Red + ">", "[").Replace("</color>", "]");

    [Test] public void SwingsBothWaysLessEveryTimeThenStops()
    {
        float left = 0f, right = 0f, late = 0f;
        for (float s = 0f; s < ClipboardMotion.SwingTime; s += 0.01f)
        {
            float a = ClipboardMotion.Swing(s);
            left = Mathf.Min(left, a); right = Mathf.Max(right, a);
            if (s > 1.9f) late = Mathf.Max(late, Mathf.Abs(a));
        }
        Assert.Less(left, -5f); Assert.Greater(right, 3f); Assert.Less(late, 1.5f);
        Assert.AreEqual(0f, ClipboardMotion.Tilt(Still)); Assert.AreEqual(0f, ClipboardMotion.Drop(Still, 500f)); Assert.AreEqual(0f, ClipboardMotion.Turn(Still));
    }
}
