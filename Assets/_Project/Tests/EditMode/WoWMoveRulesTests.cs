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

    // A beam 0.3 m over the pivot: the arm is cut off where it rises that far.
    private static float UnderBeam(float pitch) => pitch <= 4f ? 3.5f : Mathf.Min(3.5f, 0.1f / Mathf.Sin(pitch * Mathf.Deg2Rad));

    [Test]
    public void TheCameraDucksUnderABeam()
    {
        float pitch = WoWMoveRules.ClearPitch(15f, 3.5f, false, UnderBeam, out float back);
        Assert.Less(pitch, 5f);
        Assert.AreEqual(3.5f, back, 0.01f);
    }

    [Test]
    public void AWallDoesNotTurnTheCamera()
    {
        Assert.AreEqual(15f, WoWMoveRules.ClearPitch(15f, 3.5f, false, _ => 0.8f, out float back));
        Assert.AreEqual(0.8f, back, 0.001f);
    }

    [Test]
    public void ARoofFarAboveDoesNotTurnTheCamera()
        => Assert.AreEqual(80f, WoWMoveRules.ClearPitch(80f, 25f, false, p => p > 30f ? 7f : 25f, out _));

    [Test]
    public void ADuckedCameraWaitsUntilTheWayUpIsClear()
    {
        System.Func<float, float> halfClear = p => p > 5f ? 2.5f : 3.5f;
        Assert.AreEqual(15f, WoWMoveRules.ClearPitch(15f, 3.5f, false, halfClear, out _));
        Assert.Less(WoWMoveRules.ClearPitch(15f, 3.5f, true, halfClear, out _), 6f);
    }
}
