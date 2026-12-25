using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class GuardPatrolRulesTests
{
    private static readonly GuardBit[] All = (GuardBit[])Enum.GetValues(typeof(GuardBit));

    [Test] public void APersonalityIsForLifeAndAllThreeTurnUp()
    {
        var seen = new Dictionary<GuardStyle, int>();
        for (int i = 0; i < 3000; i++)
        {
            string g = new Guid(i, 7, 9, new byte[8]).ToString();
            var s = GuardPatrolRules.Roll(g);
            Assert.AreEqual(s, GuardPatrolRules.Roll(g));
            seen[s] = seen.TryGetValue(s, out int n) ? n + 1 : 1;
        }
        Assert.IsFalse(seen.ContainsKey(GuardStyle.None));
        foreach (var s in new[] { GuardStyle.TryHard, GuardStyle.Slacker, GuardStyle.Paranoid }) Assert.Greater(seen[s], 800, s.ToString());
        var r = new EmployeeRecord { employeeGuid = "abc", guardStyle = GuardStyle.Paranoid };
        Assert.AreEqual(GuardStyle.Paranoid, GuardPatrolRules.Style(r), "a saved one is kept");
    }

    [Test] public void AnOldSaveGetsAPersonalityAndNoHassles()
    {
        var r = JsonUtility.FromJson<EmployeeRecord>("{\"employeeGuid\":\"old\"}");
        Assert.AreEqual(GuardStyle.None, r.guardStyle);
        Assert.AreNotEqual(GuardStyle.None, GuardPatrolRules.Style(r));
        Assert.IsTrue(GuardPatrolRules.CanHassle(r.guardHassle, 5000, 4f, 2));
        GuardPatrolRules.NoteHassle(r.guardHassle, 5000);
        var back = JsonUtility.FromJson<EmployeeRecord>(JsonUtility.ToJson(r));
        Assert.AreEqual(r.guardStyle, back.guardStyle);
        Assert.IsFalse(GuardPatrolRules.CanHassle(back.guardHassle, 5001, 4f, 2));
    }

    [Test] public void NobodyIsBotheredAllDay()
    {
        var h = new GuardHassle(); long day = 3 * 1440;
        Assert.IsTrue(GuardPatrolRules.CanHassle(h, day, 4f, 2)); GuardPatrolRules.NoteHassle(h, day);
        Assert.IsFalse(GuardPatrolRules.CanHassle(h, day + 239, 4f, 2));
        Assert.IsTrue(GuardPatrolRules.CanHassle(h, day + 240, 4f, 2)); GuardPatrolRules.NoteHassle(h, day + 240);
        Assert.IsFalse(GuardPatrolRules.CanHassle(h, day + 900, 4f, 2), "twice is enough");
        Assert.IsTrue(GuardPatrolRules.CanHassle(h, day + 1440, 4f, 2), "a new day");
        Assert.IsFalse(GuardPatrolRules.CanHassle(new GuardHassle(), day, 4f, 0), "0 a day switches it off");
        Assert.IsTrue(GuardPatrolRules.CanHassle(h, 100, 4f, 2), "an earlier save was loaded");
    }

    [Test] public void MostlyTheirOwnBitsNeverTwiceInARow()
    {
        var own = GuardBehaviorData.Current.Own(GuardStyle.Slacker);
        Assert.IsTrue(GuardPatrolRules.Pick(own, All, null, 0.8f, 0.1f, 0f, out var b)); CollectionAssert.Contains(own, b);
        Assert.IsTrue(GuardPatrolRules.Pick(own, All, null, 0.8f, 0.9f, 0f, out b)); CollectionAssert.DoesNotContain(own, b);
        for (int i = 0; i <= 10; i++) { GuardPatrolRules.Pick(own, All, GuardBit.SneakySmoke, 0.8f, 0f, i / 10f, out b); Assert.AreNotEqual(GuardBit.SneakySmoke, b); }
    }

    [Test] public void OnlyWhatThisWarehouseAllows()
    {
        var own = GuardBehaviorData.Current.Own(GuardStyle.Paranoid);
        Assert.IsFalse(GuardPatrolRules.Pick(own, new GuardBit[0], null, 0.8f, 0f, 0f, out _));
        Assert.IsTrue(GuardPatrolRules.Pick(own, new[] { GuardBit.ClumsyNightstick }, GuardBit.ClumsyNightstick, 0.8f, 0f, 1f, out var b)); Assert.AreEqual(GuardBit.ClumsyNightstick, b, "the only thing left may repeat");
        GuardPatrolRules.Pick(own, new[] { GuardBit.SpeedTrap, GuardBit.ClumsyNightstick }, null, 0.8f, 0f, 1f, out b); Assert.AreEqual(GuardBit.ClumsyNightstick, b, "none of their own is possible");
    }

    [Test] public void EveryBitBelongsToOnePersonality()
    {
        var seen = new List<GuardBit>();
        foreach (var s in new[] { GuardStyle.TryHard, GuardStyle.Slacker, GuardStyle.Paranoid }) seen.AddRange(GuardBehaviorData.Current.Own(s));
        CollectionAssert.AreEquivalent(All, seen);
    }

    [Test] public void TheRadarGunKnowsTheLimit()
    {
        Assert.AreEqual(3.1f, GuardPatrolRules.Mph(1.4f), 0.05f);
        StringAssert.Contains("3 zone", GuardPatrolRules.SpeedTicket(3.4f, 3f));
        StringAssert.Contains("legal", GuardPatrolRules.SpeedTicket(2.9f, 3f));
    }
}
