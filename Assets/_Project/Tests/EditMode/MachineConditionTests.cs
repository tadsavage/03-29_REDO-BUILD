using NUnit.Framework;
using UnityEngine;

/// <summary>What a machine's damage looks like in a save (2026-12-24).</summary>
public class MachineConditionTests
{
    private GameObject _go;
    private MachineCondition Make(string data) { _go = new GameObject("machine"); var c = _go.AddComponent<MachineCondition>(); c.Load(data); return c; }
    [TearDown] public void Gone() { if (_go != null) Object.DestroyImmediate(_go); }

    [Test] public void ANewMachineHasNoDamage() => Assert.AreEqual(0f, Make("").Damage);

    [Test] public void AMachineFromBeforeTheShopStartsWithALittle()
    {
        for (int i = 0; i < 50; i++) { Assert.That(Make("batt=1.0000;cap=9.5").Damage, Is.InRange(0f, 30f)); Gone(); }
    }

    [Test] public void WhatIsSavedComesBack()
    {
        var c = Make("batt=1.0000;cap=9.5;dmg=57.2;st=6;pm=12345;due=13000;paid=1");
        Assert.AreEqual(57.2f, c.Damage, 0.01f); Assert.AreEqual(MachineState.OutsideOrdered, c.State);
        Assert.AreEqual(12345, c.LastPm); Assert.AreEqual(13000, c.OutsideDue); Assert.IsTrue(c.Paid);
        Assert.AreEqual(";dmg=57.2;st=6;pm=12345;due=13000;paid=1", c.Save());
    }

    [Test] public void ARepairUnderWayStartsAgainAndStaysPaid()
    {
        var c = Make("batt=1;dmg=100.0;st=4;pm=1;due=0;paid=1");
        Assert.AreEqual(MachineState.Broken, c.State); Assert.IsTrue(c.Paid); Assert.IsTrue(c.OutOfService);
    }

    /// <summary>A PM under way is no breakdown: the machine simply works again.</summary>
    [Test] public void APmUnderWayIsForgotten()
    {
        var c = Make("batt=1;dmg=40.0;st=3;pm=1;due=0;paid=1");
        Assert.AreEqual(MachineState.Working, c.State); Assert.IsTrue(c.Paid);
    }

    [Test] public void FixedIsAsGoodAsNew()
    {
        var c = Make("batt=1;dmg=100.0;st=2;pm=1;due=5;paid=1");
        c.Fixed();
        Assert.AreEqual(0f, c.Damage); Assert.IsFalse(c.OutOfService); Assert.IsFalse(c.Paid); Assert.AreEqual(0, c.OutsideDue);
    }

    [Test] public void AHundredIsTheEnd()
    {
        var c = Make(""); c.AddDamage(60f); Assert.IsFalse(c.OutOfService); c.AddDamage(90f);
        Assert.AreEqual(100f, c.Damage); Assert.IsTrue(c.OutOfService);
    }

    /// <summary>Paid for a PM, broke before it was done: a repair costs more, so the PM money is not taken for it.</summary>
    [Test] public void PmMoneyDoesNotPayForARepair()
    {
        var c = Make("batt=1;dmg=95.0;st=0;pm=1;due=0;paid=1");
        c.AddDamage(10f);
        Assert.IsFalse(c.Paid);
    }

    /// <summary>One that stands broken for hours has to be walked round; one still crawling to its spot must not cut up the floor.</summary>
    [TestCase(MachineState.Working, false)] [TestCase(MachineState.Finishing, false)] [TestCase(MachineState.Broken, true)]
    [TestCase(MachineState.Limping, false)] [TestCase(MachineState.InBay, false)] [TestCase(MachineState.FixedOnSite, true)] [TestCase(MachineState.OutsideOrdered, true)]
    public void OnlyAMachineLeftStandingIsInTheWay(MachineState s, bool inTheWay)
    {
        var c = Make(""); c.SetState(s);
        Assert.AreEqual(inTheWay, c.InTheWay);
    }

    // ── found by the final review (2026-12-25) ──

    [Test] public void PartsPaidFor_AreWrittenDownAtOnce()
    {
        var c = Make("batt=1;dmg=100.0;st=4;pm=1;due=0;paid=0");
        c.TakeDirty();
        c.Paid = true;
        Assert.IsTrue(c.TakeDirty(), "a save in the middle of the repair would charge the parts again");
    }

    [Test] public void ASoldMachine_TakesNoDriver()
    {
        _go = new GameObject("machine"); var slot = _go.AddComponent<MHEOperatorSlot>();
        Assert.IsTrue(slot.AcceptsOperatorFrom(null));
        _go.SetActive(false);
        Assert.IsFalse(slot.AcceptsOperator); Assert.IsFalse(slot.AcceptsOperatorFrom(null));
    }

    [TestCase("_idle")] [TestCase("_lap")] [TestCase("_yield")] [TestCase("_trip")]
    public void AMachineSwitchedOff_IsOnNoTripAnyMore(string which)
    {
        const System.Reflection.BindingFlags B = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        _go = new GameObject("machine"); var b = _go.AddComponent<EquipmentBattery>();
        var trip = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Coroutine));
        System.GC.SuppressFinalize(trip);   // there is no real coroutine behind it
        typeof(EquipmentBattery).GetField(which, B).SetValue(b, trip);
        Assert.IsTrue(b.OnOwnTrip);
        typeof(EquipmentBattery).GetMethod("OnDisable", B).Invoke(b, null);
        Assert.IsFalse(b.OnOwnTrip);
    }
}
