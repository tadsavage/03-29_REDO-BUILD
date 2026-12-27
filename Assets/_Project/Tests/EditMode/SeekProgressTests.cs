using NUnit.Framework;

public class SeekProgressTests
{
    // One look every half second, like the game.
    private static float Walk(SeekProgress p, int looks, System.Func<int, float> straight, System.Func<int, float> route, bool held = false)
    {
        float worst = 0f;
        for (int i = 0; i < looks; i++) { p.Step(straight(i), route(i), 0.5f, held); worst = System.Math.Max(worst, p.Seconds); }
        return worst;
    }

    [Test] public void LongWayRoundIsProgress() =>   // farther away in a straight line for 40 s, but the route gets shorter
        Assert.Less(Walk(new SeekProgress(), 80, i => 30f + i * 0.5f, i => 90f - i * 0.7f), 1f);

    [Test] public void StandingStillIsNot() =>
        Assert.GreaterOrEqual(Walk(new SeekProgress(), 30, i => 20f, i => 25f), 10f);

    [Test] public void NoRouteAtAllIsNot() =>
        Assert.GreaterOrEqual(Walk(new SeekProgress(), 30, i => 20f, i => -1f), 10f);

    [Test] public void WaitingInLineDoesNotCount() =>
        Assert.Less(Walk(new SeekProgress(), 60, i => 20f, i => 25f, held: true), 1f);

    [Test] public void ALongerNewRouteStartsAgain() =>   // 20 m left, then the way is blocked: 60 m round
        Assert.Less(Walk(new SeekProgress(), 80, i => 20f + i * 0.2f, i => i < 10 ? 25f - i * 0.5f : 60f - (i - 10) * 0.5f), 1f);

    [Test] public void BackAndForthForEverIsNoticed() =>
        Assert.GreaterOrEqual(Walk(new SeekProgress(), 200, i => 20f, i => i / 4 % 2 == 0 ? 20f : 40f), 10f);

    [Test] public void ResetForgets()
    {
        var p = new SeekProgress();
        Walk(p, 30, i => 20f, i => 25f);
        p.Reset();
        Assert.AreEqual(0f, p.Seconds);
    }
}
