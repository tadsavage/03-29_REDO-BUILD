using GameCore.Hud;
using NUnit.Framework;

/// <summary>When the build panel gets out of the way and when it comes back.</summary>
public class BuildPanelTuckTests
{
    const float Frame = 0.02f;

    static void Run(BuildPanelTuck t, float seconds, bool holding, bool overPanel, bool overTab = false, bool button = false)
    {
        for (float s = 0f; s < seconds; s += Frame) t.Tick(holding, overPanel, overTab, button, Frame);
    }

    static BuildPanelTuck Tucked()
    {
        var t = new BuildPanelTuck();
        Run(t, 0.5f, true, true);
        Run(t, 0.5f, true, false);
        Assert.IsTrue(t.Tucked);
        return t;
    }

    [Test] public void ToolInHand_StaysWhileTheMouseIsOnIt() { var t = new BuildPanelTuck(); Run(t, 3f, true, true); Assert.IsFalse(t.Tucked); }
    [Test] public void NothingPicked_StaysOpen() { var t = new BuildPanelTuck(); Run(t, 1f, false, true); Run(t, 3f, false, false); Assert.IsFalse(t.Tucked); }
    [Test] public void ToolInHand_MouseLeaves_Tucks() => Tucked();

    [Test]
    public void SlippingOffForAMoment_DoesNotTuck()
    {
        var t = new BuildPanelTuck();
        Run(t, 0.5f, true, true); Run(t, 0.06f, true, false); Run(t, 0.5f, true, true);
        Assert.IsFalse(t.Tucked);
    }

    [Test] public void RestingOnTheTab_BringsItBack() { var t = Tucked(); Run(t, 0.3f, true, false, overTab: true); Assert.IsFalse(t.Tucked); }
    [Test] public void SweepingPastTheTab_DoesNot() { var t = Tucked(); Run(t, 0.05f, true, false, overTab: true); Run(t, 1f, true, false); Assert.IsTrue(t.Tucked); }
    [Test] public void DraggingARoomOverTheTab_DoesNot() { var t = Tucked(); Run(t, 2f, true, false, overTab: true, button: true); Assert.IsTrue(t.Tucked); }
    [Test] public void HandEmptied_StaysAway() { var t = Tucked(); Run(t, 2f, false, false); Assert.IsTrue(t.Tucked); }

    [Test]
    public void RaisedWithTheKey_WaitsForTheMouse()
    {
        var t = Tucked();
        t.Raise();
        Run(t, 2f, true, false);
        Assert.IsFalse(t.Tucked, "the mouse has not been on it yet");
        Run(t, 0.2f, true, true); Run(t, 0.5f, true, false);
        Assert.IsTrue(t.Tucked);
    }

    [Test]
    public void AnotherItemPickedFromTheQuarters_Tucks()
    {
        var t = Tucked();
        t.Raise();
        t.Chosen();
        Run(t, 0.5f, true, false);
        Assert.IsTrue(t.Tucked);
    }

    static BuildPanelTuck ChosenOnThePanel(bool overTab = false)
    {
        var t = new BuildPanelTuck();
        Run(t, 0.5f, false, true);
        t.Chosen();
        t.Tick(true, true, overTab, false, Frame);
        return t;
    }

    [Test] public void ItemChosen_TucksAtOnce_WithTheMouseStillOnIt() => Assert.IsTrue(ChosenOnThePanel().Tucked);

    [Test]
    public void SwappingTheItemInHand_TucksAgain()
    {
        var t = ChosenOnThePanel();
        t.Raise();
        Run(t, 1f, true, true);
        Assert.IsFalse(t.Tucked, "open while looking for another item");
        t.Chosen(); t.Tick(true, true, false, false, Frame);
        Assert.IsTrue(t.Tucked);
    }

    [Test]
    public void ChosenWhereTheTabComesUp_StaysAwayUntilTheMouseReturns()
    {
        var t = ChosenOnThePanel(overTab: true);
        Run(t, 2f, true, true, overTab: true);
        Assert.IsTrue(t.Tucked);
        Run(t, 0.1f, true, false); Run(t, 0.3f, true, false, overTab: true);
        Assert.IsFalse(t.Tucked);
    }

    [Test]
    public void ChosenButNothingInHand_StaysOpen()
    {
        var t = new BuildPanelTuck();
        t.Chosen(); Run(t, 1f, false, true); Run(t, 1f, true, true);
        Assert.IsFalse(t.Tucked);
    }
}
