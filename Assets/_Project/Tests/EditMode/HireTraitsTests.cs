using NUnit.Framework;

public class HireTraitsTests
{
    static readonly string[] Good = { "Tidy", "Safety First", "Reliable", "Organized" };
    static readonly string[] Bad = { "Loud", "Cuts Corners", "Stubborn" };

    [Test] public void Roll_SameGuid_SameTraits()
    {
        var a = new EmployeeRecord { employeeGuid = "abc" }; var b = new EmployeeRecord { employeeGuid = "abc" };
        HireTraits.Ensure(a, Good, Bad); HireTraits.Ensure(b, Good, Bad);
        Assert.IsNotEmpty(a.strengthWord); Assert.IsNotEmpty(a.weaknessWord);
        Assert.AreEqual(a.strengthWord, b.strengthWord); Assert.AreEqual(a.weaknessWord, b.weaknessWord);
    }

    [Test] public void Ensure_KeepsWhatTheyWereHiredWith()
    {
        var r = new EmployeeRecord { employeeGuid = "abc", strengthWord = "Tidy", weaknessWord = "Loud" };
        HireTraits.Ensure(r, Good, Bad);
        Assert.AreEqual("Tidy", r.strengthWord); Assert.AreEqual("Loud", r.weaknessWord);
    }

    [Test] public void Ensure_NullGuid_DoesNotThrow()
    {
        var r = new EmployeeRecord { employeeGuid = null };
        Assert.DoesNotThrow(() => HireTraits.Ensure(r, Good, Bad));
        Assert.DoesNotThrow(() => HireTraits.Ensure(null, Good, Bad));
        Assert.DoesNotThrow(() => HireTraits.Ensure(new EmployeeRecord(), new string[0], null));
    }

    // "Safety First" sets the safety stat when somebody is hired, so a late roll must never hand it out.
    [Test] public void Roll_NeverSafetyFirst_AndSpreadsOut()
    {
        var seen = new System.Collections.Generic.HashSet<string>();
        for (int i = 0; i < 200; i++)
        {
            var r = new EmployeeRecord { employeeGuid = System.Guid.NewGuid().ToString() };
            HireTraits.Ensure(r, Good, Bad);
            seen.Add(r.strengthWord); seen.Add(r.weaknessWord);
        }
        Assert.IsFalse(seen.Contains("Safety First"));
        Assert.AreEqual(6, seen.Count);
    }
}
