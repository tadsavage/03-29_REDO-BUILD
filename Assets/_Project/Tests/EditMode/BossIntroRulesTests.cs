using NUnit.Framework;

public class BossIntroRulesTests
{
    [Test]
    public void TheSceneRunsSweepVestLineSwingDone()
    {
        Assert.AreEqual(BossIntroRules.Part.Sweep, BossIntroRules.At(0f, out _));
        Assert.AreEqual(BossIntroRules.Part.Vest, BossIntroRules.At(BossIntroRules.SweepSeconds + 0.1f, out float into));
        Assert.AreEqual(0.1f, into, 0.001f);
        Assert.AreEqual(BossIntroRules.Part.Line, BossIntroRules.At(BossIntroRules.SweepSeconds + BossIntroRules.VestSeconds + 0.1f, out _));
        Assert.AreEqual(BossIntroRules.Part.Swing, BossIntroRules.At(BossIntroRules.Total - 0.1f, out _));
        Assert.AreEqual(BossIntroRules.Part.Done, BossIntroRules.At(BossIntroRules.Total, out _));
    }

    [Test]
    public void TheVestIsOnBeforeItsPartEnds()
    {
        Assert.Less(BossIntroRules.RightArmAt, BossIntroRules.LeftArmAt);
        Assert.Less(BossIntroRules.LeftArmAt, BossIntroRules.TugFrom);
        Assert.Less(BossIntroRules.TugFrom, BossIntroRules.VestSeconds);
    }

    [Test]
    public void TheNameIsInTheCallLine()
    {
        StringAssert.Contains("call Dana!", BossIntroRules.Line(2, " Dana "));
        StringAssert.Contains("Tug Dudley", BossIntroRules.Line(2, ""));
        Assert.AreEqual(BossIntroRules.Line(0, "x"), BossIntroRules.Line(BossIntroRules.Lines, "x"));
    }

    [Test]
    public void TheCameraStartsInFrontAndEndsBehind()
    {
        BossIntroRules.Orbit(0f, 30f, out float yaw, out float pitch, out float pivot);
        Assert.AreEqual(210f, yaw, 0.001f);   // looking back at them
        Assert.AreEqual(BossIntroRules.FrontPitch, pitch, 0.001f);
        BossIntroRules.Orbit(1f, 30f, out yaw, out pitch, out pivot);
        Assert.AreEqual(30f, yaw, 0.001f);    // looking where they look
        Assert.AreEqual(BossIntroRules.BackPivot, pivot, 0.001f);
    }
}
