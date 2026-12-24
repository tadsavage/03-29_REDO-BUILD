using NUnit.Framework;
using UnityEngine;

public class DropMotionTests
{
    static readonly DropWeight[] All = { DropWeight.Light, DropWeight.Metal, DropWeight.Heavy };

    [Test] public void StartsEightFeetUpAndEndsExactlyInPlace([ValueSource(nameof(All))] DropWeight w)
    {
        Assert.AreEqual(2.44f, DropMotion.Lift(w, 0f), 0.001f);
        float end = DropMotion.Duration(w) + 0.001f;
        Assert.AreEqual(0f, DropMotion.Lift(w, end));
        Assert.AreEqual(0f, DropMotion.Tilt(w, end));
        Assert.AreEqual(1f, DropMotion.Squash(w, end));
    }

    [Test] public void NeverGoesThroughTheFloorAndIsFlatAtEveryTouch([ValueSource(nameof(All))] DropWeight w)
    {
        for (float t = 0f; t < 1.5f; t += 0.002f) Assert.GreaterOrEqual(DropMotion.Lift(w, t), 0f);
        for (int i = 0; i < 4; i++)
        {
            float t = DropMotion.TouchTime(w, i);
            Assert.AreEqual(0f, DropMotion.Lift(w, t), 0.01f);
            Assert.AreEqual(0f, DropMotion.Tilt(w, t), 0.01f);
        }
    }

    [Test] public void EachBounceIsSmallerAndItIsOverWithinASecond([ValueSource(nameof(All))] DropWeight w)
    {
        for (int i = 0; i < 3; i++)
        {
            float mid = (DropMotion.TouchTime(w, i) + DropMotion.TouchTime(w, i + 1)) / 2f;
            Assert.AreEqual(DropMotion.BounceHeight(w, i), DropMotion.Lift(w, mid), 0.005f);
            Assert.Less(DropMotion.BounceHeight(w, i + 1), DropMotion.BounceHeight(w, i));
        }
        Assert.Less(DropMotion.Duration(w), 1f);
    }

    [Test] public void HeavyThingsBounceLess()
        => Assert.Less(DropMotion.BounceHeight(DropWeight.Heavy, 0), DropMotion.BounceHeight(DropWeight.Light, 0));

    [Test] public void AWaveNeverKeepsYouWaiting()
    {
        Assert.AreEqual(0f, DropMotion.WaveDelay(0f, 0f));
        Assert.AreEqual(0.05f, DropMotion.WaveDelay(1f, 5f), 0.0001f);
        Assert.AreEqual(0.7f, DropMotion.WaveDelay(60f, 60f), 0.0001f);
    }
}
