using NUnit.Framework;

public class JumpInMotionTests
{
    [Test] public void JumpClearsADockEdgeAndAPallet() => Assert.That(JumpInMotion.JumpHeight, Is.InRange(1.4f, 1.8f));

    [Test]
    public void PoseRunsFromTakeOffToLanding()
    {
        Assert.AreEqual(0f, JumpInMotion.Phase(JumpInMotion.JumpSpeed), 0.001f);
        Assert.AreEqual(0.5f, JumpInMotion.Phase(0f), 0.001f);
        Assert.AreEqual(1f, JumpInMotion.Phase(-JumpInMotion.JumpSpeed), 0.001f);
        Assert.AreEqual(1f, JumpInMotion.Phase(-40f), 0.001f, "a long fall holds the last pose");
    }

    [Test]
    public void StaysOnAStairGoingDownAtAnySpeed()
    {
        foreach (var speed in new[] { 0f, 2.88f, 5.4f }) Assert.That(-JumpInMotion.Stick(speed), Is.GreaterThanOrEqualTo(speed));
        Assert.That(JumpInMotion.Stick(0f), Is.LessThan(0f));
    }

    [Test]
    public void PlantsAndFloorShadowsAreWalkedThrough_WallsAreNot()
    {
        foreach (var n in new[] { "VehicleShadow_Wide", "veg_Vine(Clone)", "veg_GrassStalk", "Shrub" }) Assert.IsTrue(JumpInSolids.IsPassable(n), n);
        foreach (var n in new[] { "Wall", "Stair_Spiral", "Glass", "Full Bay Orange 80\"", "", null }) Assert.IsFalse(JumpInSolids.IsPassable(n), n);
    }
}
