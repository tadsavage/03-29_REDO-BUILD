using NUnit.Framework;
using UnityEngine;

public class DoorApproachTests
{
    private static readonly Vector3 DoorPos = Vector3.zero;
    private static readonly Vector3 Right = Vector3.right;
    private static readonly Vector3 Forward = Vector3.forward;

    [Test]
    public void SlowWalkerOpensRightBeforeArrival()
    {
        // 0.6s swing + 0.18s lead = 0.78s window; at 1.4 m/s that's ~1.09m out
        Assert.IsFalse(DoorApproach.IsHeadingThrough(new Vector3(0f, 0f, 2.0f), new Vector3(0f, 0f, -1.4f), DoorPos, Right, Forward, 0.78f, 0.85f, 0.95f, 3.4f, 0.35f));
        Assert.IsTrue(DoorApproach.IsHeadingThrough(new Vector3(0f, 0f, 1.0f), new Vector3(0f, 0f, -1.4f), DoorPos, Right, Forward, 0.78f, 0.85f, 0.95f, 3.4f, 0.35f));
    }

    [Test]
    public void FastRunnerOpensEarlierBasedOnSpeed()
    {
        // At 4.0 m/s, 2.8m away arrives in 0.70s <= 0.78s
        Assert.IsTrue(DoorApproach.IsHeadingThrough(new Vector3(0f, 0f, 2.8f), new Vector3(0f, 0f, -4.0f), DoorPos, Right, Forward, 0.78f, 0.85f, 0.95f, 3.4f, 0.35f));
    }

    [Test]
    public void WalkingAwayOrPastDoesNotOpen()
    {
        Assert.IsFalse(DoorApproach.IsHeadingThrough(new Vector3(0f, 0f, 1.8f), new Vector3(0f, 0f, 1.5f), DoorPos, Right, Forward, 0.78f, 0.85f, 0.95f, 3.4f, 0.35f));
        Assert.IsFalse(DoorApproach.IsHeadingThrough(new Vector3(-1.5f, 0f, 1.5f), new Vector3(2.5f, 0f, 0f), DoorPos, Right, Forward, 0.78f, 0.85f, 0.95f, 3.4f, 0.35f));
    }

    [Test]
    public void StandingInDoorwayStaysOpen()
    {
        Assert.IsTrue(DoorApproach.IsHeadingThrough(new Vector3(0.2f, 0f, 0.5f), Vector3.zero, DoorPos, Right, Forward, 0.78f, 0.85f, 0.95f, 3.4f, 0.35f));
    }

    [Test]
    public void ForkliftOpensRollupDoorEarlyEnough()
    {
        // 1.9s rollup + 0.25s lead = 2.15s window; at 4.0 m/s, 8.0m arrives in 2.0s <= 2.15s
        Assert.IsTrue(DoorApproach.IsHeadingThrough(new Vector3(0f, 0f, 8.0f), new Vector3(0f, 0f, -4.0f), DoorPos, Right, Forward, 2.15f, 1.9f, 1.8f, 9.5f, 0.6f));
        Assert.IsFalse(DoorApproach.IsHeadingThrough(new Vector3(0f, 0f, 8.0f), new Vector3(0f, 0f, -1.0f), DoorPos, Right, Forward, 2.15f, 1.9f, 1.8f, 9.5f, 0.6f));
    }

    [Test]
    public void DifferentFloorDoesNotTrigger()
    {
        Assert.IsFalse(DoorApproach.IsHeadingThrough(new Vector3(0f, 4.0f, 0.5f), new Vector3(0f, 0f, -2.0f), DoorPos, Right, Forward, 0.78f, 0.85f, 0.95f, 3.4f, 0.35f));
    }
}
