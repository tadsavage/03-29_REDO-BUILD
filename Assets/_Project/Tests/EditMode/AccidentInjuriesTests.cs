using System;
using System.Linq;
using NUnit.Framework;

public class AccidentInjuriesTests
{
    private static readonly AccidentSeverity[] Sizes = (AccidentSeverity[])Enum.GetValues(typeof(AccidentSeverity));

    [Test] public void EverySize_HasSomethingThatFitsAnywhere()
    {
        foreach (var s in Sizes) Assert.IsTrue(AccidentInjuries.All.Any(i => i.sev == s && i.need == InjuryNeed.Any), s.ToString());
    }

    [Test] public void Pick_OnlyGivesWhatFitsTheSpot()
    {
        foreach (var s in Sizes)
            for (int around = 0; around < 8; around++)
                for (float r = 0f; r <= 1f; r += 0.02f)
                {
                    var i = AccidentInjuries.Pick(s, (InjuryNeed)around, r);
                    Assert.AreEqual(s, i.sev);
                    Assert.IsTrue(i.need == InjuryNeed.Any || ((int)i.need & around) != 0, $"{i.what} at {(InjuryNeed)around}");
                }
    }

    [Test] public void Food_OnlyFromFood()
    {
        for (float r = 0f; r <= 1f; r += 0.05f)
        {
            Assert.AreEqual(InjuryNeed.Food, AccidentInjuries.Pick(AccidentSeverity.Minor, InjuryNeed.Food, r).need);
            Assert.AreEqual(InjuryNeed.Food, AccidentInjuries.Pick(AccidentSeverity.Moderate, InjuryNeed.Food, r).need);
        }
    }

    [Test] public void NotStretching_NeverCutsAnyone()
    {
        foreach (var i in AccidentInjuries.All.Where(i => i.how.Contains("stretch")))
            Assert.IsTrue(new[] { "back", "ankle", "knee" }.Any(p => i.what.ToLowerInvariant().Contains(p)), i.what);
    }

    [Test] public void Text_HasNoHolesLeft()
    {
        foreach (var i in AccidentInjuries.All)
        {
            if (i.how.Contains("{driver}") || i.how.Contains("{machine}")) Assert.AreEqual(InjuryNeed.NearDriver, i.need, i.what);
            if (i.how.Contains("{own}")) Assert.AreEqual(InjuryNeed.OnMachine, i.need, i.what);
            StringAssert.DoesNotContain("{", AccidentInjuries.Fill(i.how, "reach truck", "Bob", "pallet jack"));
        }
    }
}
