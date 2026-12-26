using NUnit.Framework;

public class AccidentRulesTests
{
    [TestCase(0f, 60f, 50f, false, false, 4f)]
    [TestCase(50f, 60f, 50f, false, false, 4f)]
    [TestCase(100f, 60f, 50f, false, false, 12f)]
    [TestCase(100f, 60f, 50f, false, true, 18f)]
    [TestCase(100f, 30f, 50f, true, true, 23.25f)]
    [TestCase(0f, 60f, 100f, false, false, 2.8f)]
    [TestCase(0f, 60f, 0f, false, false, 5.2f)]
    public void HourGain(float fatigue, float morale, float safety, bool machine, bool overtime, float expected) =>
        Assert.AreEqual(expected, AccidentRules.HourGain(fatigue, morale, safety, machine, overtime), 0.01f);

    [TestCase(69.9f, 0f)] [TestCase(70f, .03f)] [TestCase(89.9f, .03f)] [TestCase(90f, .10f)] [TestCase(99.9f, .10f)] [TestCase(100f, .25f)]
    public void Chance(float risk, float expected) => Assert.AreEqual(expected, AccidentRules.ChancePerHour(risk), 0.0001f);

    [TestCase(0f, AccidentSeverity.Minor)] [TestCase(.599f, AccidentSeverity.Minor)] [TestCase(.6f, AccidentSeverity.Moderate)]
    [TestCase(.889f, AccidentSeverity.Moderate)] [TestCase(.9f, AccidentSeverity.Serious)] [TestCase(.979f, AccidentSeverity.Serious)]
    [TestCase(.981f, AccidentSeverity.LostLimb)] [TestCase(.994f, AccidentSeverity.LostLimb)] [TestCase(.996f, AccidentSeverity.Fatal)] [TestCase(1f, AccidentSeverity.Fatal)]
    public void Severity(float roll, AccidentSeverity expected) => Assert.AreEqual(expected, AccidentRules.Pick(roll));

    [Test] public void Outcomes()
    {
        Assert.AreEqual((0, 500, -2f), AccidentRules.Outcome(AccidentSeverity.Minor));
        Assert.AreEqual((2, 2500, -4f), AccidentRules.Outcome(AccidentSeverity.Moderate));
        Assert.AreEqual((4, 10000, -8f), AccidentRules.Outcome(AccidentSeverity.Serious));
        Assert.AreEqual((10, 25000, -12f), AccidentRules.Outcome(AccidentSeverity.LostLimb));
        Assert.AreEqual((1, 150000, -15f), AccidentRules.Outcome(AccidentSeverity.Fatal));
    }

    [TestCase(0, 15f)] [TestCase(1, 8f)] [TestCase(2, 0f)] [TestCase(9, 0f)]
    public void Coffee(int cups, float expected) => Assert.AreEqual(expected, AccidentRules.CoffeeRelief(cups));

    [Test] public void ACoffeePoweredPersonGetsMoreCups()
    {
        Assert.AreEqual(8f, AccidentRules.CoffeeRelief(3, 2)); Assert.AreEqual(0f, AccidentRules.CoffeeRelief(4, 2)); Assert.AreEqual(0f, AccidentRules.CoffeeRelief(2, 0));
    }

    [TestCase(0f, "Careless")] [TestCase(39.9f, "Careless")] [TestCase(40f, null)] [TestCase(74.9f, null)] [TestCase(75f, "Careful")] [TestCase(100f, "Careful")]
    public void CareTag(float safety, string expected) => Assert.AreEqual(expected, AccidentRules.CareTag(safety));

    [TestCase(20f)] [TestCase(57f)] [TestCase(95f)]
    public void SafetyFirst_IsAlwaysCareful(float rolled)
    {
        Assert.AreEqual("Careful", AccidentRules.CareTag(AccidentRules.SafetyFor("Safety First", rolled)));
        Assert.AreEqual(rolled, AccidentRules.SafetyFor("Punctual", rolled));
    }
}
