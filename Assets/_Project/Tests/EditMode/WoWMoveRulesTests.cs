using NUnit.Framework;
using UnityEngine;
using WoWControls;

public class WoWMoveRulesTests
{
    private static float Speed(CharacterCommand c, bool walking = false, bool autoRun = false)
        => WoWMoveRules.LocalVelocity(WoWMoveRules.Direction(c, autoRun), 7f, walking, 0.357f, 0.5f).magnitude;

    [Test]
    public void SpeedsForwardStrafeDiagonalBackAndWalk()
    {
        Assert.AreEqual(7f, Speed(new CharacterCommand { Forward = 1f }), 0.001f);
        Assert.AreEqual(7f, Speed(new CharacterCommand { Strafe = -1f }), 0.001f);
        Assert.AreEqual(7f, Speed(new CharacterCommand { Forward = 1f, Strafe = 1f }), 0.001f);
        Assert.AreEqual(3.5f, Speed(new CharacterCommand { Forward = -1f }), 0.001f);
        Assert.AreEqual(2.499f, Speed(new CharacterCommand { Forward = 1f }, walking: true), 0.001f);
    }

    [Test]
    public void TurnKeysTurnOrStrafe()
    {
        var c = new CharacterCommand { Turn = 1f };
        Assert.AreEqual(90f, WoWMoveRules.TurnStep(c, 180f, 0.5f), 0.001f);
        Assert.AreEqual(Vector2.zero, WoWMoveRules.Direction(c, false));
        c.Steering = true;
        Assert.AreEqual(0f, WoWMoveRules.TurnStep(c, 180f, 0.5f));
        Assert.AreEqual(Vector2.right, WoWMoveRules.Direction(c, false));
        c.Strafe = 1f;      // D and E together are not twice as fast
        Assert.AreEqual(7f, Speed(c), 0.001f);
    }

    [Test]
    public void BothMouseButtonsRunForwardAndCombineWithStrafe()
    {
        var c = new CharacterCommand { MouseForward = true, Steering = true };
        Assert.AreEqual(Vector2.up, WoWMoveRules.Direction(c, false));
        c.Forward = 1f; c.Strafe = -1f;
        Assert.AreEqual(new Vector2(-1f, 1f), WoWMoveRules.Direction(c, true));
        Assert.AreEqual(7f, Speed(c), 0.001f);
    }

    [Test]
    public void AutoRunTogglesAndForwardOrBackCancelsIt()
    {
        Assert.IsTrue(WoWMoveRules.AutoRun(new CharacterCommand { ToggleAutoRun = true }, false));
        Assert.IsFalse(WoWMoveRules.AutoRun(new CharacterCommand { ToggleAutoRun = true }, true));
        Assert.IsTrue(WoWMoveRules.AutoRun(new CharacterCommand { Forward = 1f }, true));     // W was already down when it was switched on
        Assert.IsFalse(WoWMoveRules.AutoRun(new CharacterCommand { CancelAutoRun = true }, true));
        Assert.AreEqual(Vector2.up, WoWMoveRules.Direction(default, true));
    }

    [Test]
    public void JumpReachesItsHeight()
    {
        float v = WoWMoveRules.JumpVelocity(1.6f, 20f);
        Assert.AreEqual(1.6f, v * v / 40f, 0.001f);
    }
}
