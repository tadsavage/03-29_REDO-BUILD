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

    [TestCase(0f, 7f, 0f, false)]
    [TestCase(7f, 0f, 90f, false)]
    [TestCase(-5f, 5f, -45f, false)]
    [TestCase(0f, -3.5f, 0f, true)]
    [TestCase(2.5f, -2.5f, -45f, true)]
    public void BodyTurnsIntoTheStep(float x, float z, float turn, bool back)
    {
        Assert.AreEqual(turn, JumpInMotion.BodyTurn(x, z, out bool backwards), 0.01f);
        Assert.AreEqual(back, backwards);
    }

    [Test]
    public void PlantsAndFloorShadowsAreWalkedThrough_WallsAreNot()
    {
        foreach (var n in new[] { "VehicleShadow_Wide", "veg_Vine(Clone)", "veg_GrassStalk", "Shrub" }) Assert.IsTrue(JumpInSolids.IsPassable(n), n);
        foreach (var n in new[] { "Wall", "Stair_Spiral", "Glass", "Full Bay Orange 80\"", "", null }) Assert.IsFalse(JumpInSolids.IsPassable(n), n);
    }

    [TestCase(1.83f, 1.60f, 0f)]        // nine inches of room: walk on
    [TestCase(1.83f, 1.75f, 0.22f)]     // three inches: a real duck, not a nod
    [TestCase(1.83f, 2.00f, 0.25f)]     // would hit it: down to three inches under the beam
    [TestCase(1.00f, 2.00f, 0.6f)]      // never a crawl
    [TestCase(float.MaxValue, 2.2f, 0f)]
    public void DucksWithLessThanSixInchesOverTheHead(float overhead, float top, float drop)
        => Assert.AreEqual(drop, JumpInMotion.DuckDrop(overhead, top), 0.001f);

    [Test]
    public void TheKneesDoLessThanHalfOfADuck()
    {
        Assert.AreEqual(0f, JumpInMotion.DuckKnees(0f));
        for (float d = JumpInMotion.DuckLeast; d <= JumpInMotion.DuckMost; d += 0.04f) Assert.Less(JumpInMotion.DuckKnees(d), d * 0.5f);
    }

    [TestCase(1.60f)]
    [TestCase(1.75f)]
    [TestCase(1.90f)]
    [TestCase(2.25f)]
    public void EveryBossFitsUnderTheFirstBeam(float top)
    {
        const float beam = 1.83f, skin = 0.06f;
        float drop = JumpInMotion.DuckDrop(beam, top);
        Assert.Less(JumpInMotion.WalkerHeight(top, drop) + skin, beam);
        Assert.Less(top - drop, beam);
    }
}
