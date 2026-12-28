using System.Linq;
using NUnit.Framework;

public class SkillBookTests
{
    [Test] public void TheBookIsComplete()
    {
        Assert.AreEqual(5, SkillBook.All.Count); Assert.AreEqual(33, SkillBook.All.Sum(t => t.skills.Length));
        foreach (var t in SkillBook.All) Assert.AreEqual(t.id == "basics" ? 18 : 14, t.skills.Sum(s => s.max), t.id);
        Assert.AreEqual(33, SkillBook.All.SelectMany(t => t.skills).Select(s => s.id).Distinct().Count());
        Assert.AreEqual(1, SkillBook.All.SelectMany(t => t.skills).Count(s => s.later));
    }

    [Test] public void FillOneToOpenTheNext()
    {
        var eye = SkillBook.Get("sel.eagle_eye"); Assert.AreEqual("sel.pedal_down", SkillBook.Above(eye).id);
        var g = new EmployeeGrowth(); Assert.AreEqual("First fill Pedal Down.", SkillBook.WhyNot(g, 6, eye));
        for (int i = 0; i < 2; i++) Assert.IsTrue(SkillBook.Spend(g, 6, "sel.pedal_down"));
        Assert.IsFalse(SkillBook.Spend(g, 6, "sel.eagle_eye"));
        Assert.IsTrue(SkillBook.Spend(g, 6, "sel.pedal_down")); Assert.IsTrue(SkillBook.Spend(g, 6, "sel.eagle_eye")); Assert.AreEqual(1, SkillBook.Left(g, 6));
        Assert.AreEqual("Full.", SkillBook.WhyNot(g, 6, SkillBook.Get("sel.pedal_down")));
        Assert.AreEqual("No points left.", SkillBook.WhyNot(g, 4, eye));
        SkillBook.Retrain(g); Assert.AreEqual(5, SkillBook.Left(g, 6)); Assert.AreEqual(0, SkillBook.Left(g, 1)); Assert.AreEqual(1, SkillBook.Left(g, 2)); Assert.AreEqual(19, SkillBook.Left(g, 20));
        Assert.IsFalse(SkillBook.Spend(g, 1, "sel.pedal_down"));
    }

    [Test] public void APointComesBackOnlyFromTheEndOfALine()
    {
        var g = new EmployeeGrowth();
        for (int i = 0; i < 3; i++) SkillBook.Spend(g, 6, "sel.pedal_down");
        SkillBook.Spend(g, 6, "sel.eagle_eye");
        Assert.IsFalse(SkillBook.TakeBack(g, "sel.pedal_down")); Assert.IsTrue(SkillBook.TakeBack(g, "sel.eagle_eye")); Assert.IsTrue(SkillBook.TakeBack(g, "sel.pedal_down"));
        Assert.AreEqual(2, SkillBook.Rank(g, "sel.pedal_down")); Assert.IsFalse(SkillBook.TakeBack(g, "sel.wrap_star"));
    }

    [Test] public void BankedPointsAreFreeAgain()
    {
        var g = new EmployeeGrowth();
        SkillBook.Spend(g, 6, "sel.pedal_down");
        var then = SkillBook.Copy(g);
        for (int i = 0; i < 2; i++) SkillBook.Spend(g, 6, "sel.pedal_down");
        SkillBook.Spend(g, 6, "sel.eagle_eye"); Assert.AreEqual(1, SkillBook.Left(g, 6));
        SkillBook.Restore(g, then);
        Assert.AreEqual(1, SkillBook.Rank(g, "sel.pedal_down")); Assert.AreEqual(0, SkillBook.Rank(g, "sel.eagle_eye")); Assert.AreEqual(4, SkillBook.Left(g, 6));
        SkillBook.Spend(g, 6, "sel.pedal_down"); Assert.AreEqual(1, then[0].n);   // the copy is its own
    }

    [Test] public void SelfStarterWaitsForTheSecondJob()
    {
        var g = new EmployeeGrowth();
        for (int i = 0; i < 3; i++) SkillBook.Spend(g, 20, "basics.quick_feet"); for (int i = 0; i < 2; i++) SkillBook.Spend(g, 20, "basics.coffee_powered");
        Assert.AreEqual("Not available yet.", SkillBook.WhyNot(g, 20, SkillBook.Get("basics.self_starter")));
    }

    [Test] public void Words()
    {
        Assert.AreEqual("Walks 10% faster.", SkillBook.Describe(SkillBook.Get("basics.quick_feet"), 2));
        foreach (var s in SkillBook.All.SelectMany(t => t.skills)) { Assert.IsFalse(SkillBook.Describe(s, 1).Contains("{"), s.id); Assert.IsNotEmpty(s.joke, s.id); }
    }

    [Test] public void EverybodyHasBasics()
    {
        Assert.AreEqual(1, SkillBook.For(EmployeeRole.TruckDriver).Count); Assert.AreEqual(2, SkillBook.For(EmployeeRole.Receiver).Count);
        Assert.AreEqual("sel", SkillBook.For(EmployeeRole.OrderSelector)[1].id); Assert.AreEqual("dock", SkillBook.For(EmployeeRole.DockStockerOperator)[1].id);
        Assert.IsNull(SkillBook.Get("nope")); Assert.AreEqual(0, SkillBook.Rank(null, "sel.pedal_down"));
    }
}
