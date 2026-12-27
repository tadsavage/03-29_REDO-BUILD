using NUnit.Framework;
using UnityEngine;

public class DaylightRulesTests
{
    [Test]
    public void NightIsFullyDarkFromNineToFive()
    {
        foreach (float h in new[] { 21f, 22f, 23.99f, 0f, 3f, 4.99f, 5f }) Assert.AreEqual(0f, DaylightRules.DayStrength(h), "hour " + h);
        foreach (float h in new[] { 5.2f, 6f, 12f, 20f, 20.8f }) Assert.Greater(DaylightRules.DayStrength(h), 0f, "hour " + h);
    }

    [Test]
    public void FullDaylightBetweenDawnAndDusk()
    {
        foreach (float h in new[] { 6.5f, 8f, 13f, 19.5f }) Assert.AreEqual(1f, DaylightRules.DayStrength(h), 1e-4f, "hour " + h);
    }

    [Test]
    public void SunIsOverheadAtMiddayAndNeverUpAtNight()
    {
        Assert.AreEqual(90f, DaylightRules.SunPitch(13f), 0.01f);
        for (float h = 21f; h <= 29f; h += 0.25f)
        {
            float p = DaylightRules.SunPitch(h);
            Assert.IsTrue(p > 180f && p < 360f, "hour " + h + " pitch " + p);
        }
    }

    [Test]
    public void NothingJumps()
    {
        for (float h = 0f; h < 24f; h += 0.01f)
        {
            Assert.Less(Mathf.Abs(DaylightRules.DayStrength(h + 0.01f) - DaylightRules.DayStrength(h)), 0.02f, "light at " + h);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(DaylightRules.SunPitch(h), DaylightRules.SunPitch(h + 0.01f))), 0.5f, "sun at " + h);
        }
    }
}
