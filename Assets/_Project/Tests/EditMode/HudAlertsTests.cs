using NUnit.Framework;
using UnityEngine;
using GameCore.Hud;

public class HudAlertsTests
{
    [SetUp] public void Setup() => HudAlerts.ResetForTests();

    [Test] public void OrderAtRisk_WithinAnHourOfDeadline()
    {
        Assert.IsFalse(HudAlerts.OrderAtRisk(nowAbs: 1000, deadlineAbs: 1100, done: false));
        Assert.IsTrue(HudAlerts.OrderAtRisk(nowAbs: 1040, deadlineAbs: 1100, done: false));
        Assert.IsTrue(HudAlerts.OrderAtRisk(nowAbs: 1200, deadlineAbs: 1100, done: false));
        Assert.IsFalse(HudAlerts.OrderAtRisk(nowAbs: 1200, deadlineAbs: 1100, done: true));
    }

    [Test] public void TrailerHeld_LoadedDockedHalfHourPastDeadline()
    {
        Assert.IsFalse(HudAlerts.TrailerHeld(nowAbs: 1120, deadlineAbs: 1100, loaded: true, docked: true));
        Assert.IsTrue(HudAlerts.TrailerHeld(nowAbs: 1130, deadlineAbs: 1100, loaded: true, docked: true));
        Assert.IsFalse(HudAlerts.TrailerHeld(nowAbs: 1300, deadlineAbs: 1100, loaded: false, docked: true));
        Assert.IsFalse(HudAlerts.TrailerHeld(nowAbs: 1300, deadlineAbs: 1100, loaded: true, docked: false));
    }

    [Test] public void CashLow_BelowFloor() { Assert.IsTrue(HudAlerts.CashLow(14999)); Assert.IsFalse(HudAlerts.CashLow(15000)); }

    [Test] public void StateAlert_VanishesWhenConditionClears()
    {
        HudAlerts.BeginSweep(); HudAlerts.Keep("cash", HudAlertLevel.Danger, "Cash low", "", null); HudAlerts.EndSweep();
        Assert.AreEqual(1, HudAlerts.Active.Count);
        HudAlerts.BeginSweep(); HudAlerts.EndSweep();
        Assert.AreEqual(0, HudAlerts.Active.Count);
    }

    [Test] public void DismissedStateAlert_StaysHiddenWhileConditionHolds_ThenReturnsLater()
    {
        HudAlerts.BeginSweep(); HudAlerts.Keep("cash", HudAlertLevel.Danger, "Cash low", "", null); HudAlerts.EndSweep();
        HudAlerts.Dismiss("cash");
        HudAlerts.BeginSweep(); HudAlerts.Keep("cash", HudAlertLevel.Danger, "Cash low", "", null); HudAlerts.EndSweep();
        Assert.AreEqual(0, HudAlerts.Active.Count);
        HudAlerts.BeginSweep(); HudAlerts.EndSweep();   // cleared
        HudAlerts.BeginSweep(); HudAlerts.Keep("cash", HudAlertLevel.Danger, "Cash low", "", null); HudAlerts.EndSweep();
        Assert.AreEqual(1, HudAlerts.Active.Count);
    }

    [Test] public void OneShot_SurvivesSweeps_UntilDismissed()
    {
        HudAlerts.Raise("fine:OG1", HudAlertLevel.Danger, "Fined $500", "OG1 was late", null, 0f, now: 0f);
        HudAlerts.BeginSweep(); HudAlerts.EndSweep();
        Assert.AreEqual(1, HudAlerts.Active.Count);
        HudAlerts.Dismiss("fine:OG1");
        Assert.AreEqual(0, HudAlerts.Active.Count);
    }

    [Test] public void OneShot_WithLife_Expires()
    {
        HudAlerts.Raise("stuck:A", HudAlertLevel.Warning, "Machine stuck", "", null, 10f, now: 0f);
        HudAlerts.Expire(now: 5f); Assert.AreEqual(1, HudAlerts.Active.Count);
        HudAlerts.Expire(now: 11f); Assert.AreEqual(0, HudAlerts.Active.Count);
    }

    [Test] public void Active_NewestFirst_AndCountsChange()
    {
        int changes = 0; HudAlerts.Changed += () => changes++;
        HudAlerts.Raise("a", HudAlertLevel.Warning, "A", "", null, 0f, now: 1f);
        HudAlerts.Raise("b", HudAlertLevel.Warning, "B", "", new Vector3(1, 0, 2), 0f, now: 2f);
        Assert.AreEqual("b", HudAlerts.Active[0].Key);
        Assert.IsTrue(HudAlerts.Active[0].Where.HasValue);
        Assert.GreaterOrEqual(changes, 2);
    }
}
