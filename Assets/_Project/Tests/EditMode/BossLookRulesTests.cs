using System.Linq;
using NUnit.Framework;

public class BossLookRulesTests
{
    private static ManagerProfile Boss()
    {
        var p = new ManagerProfile { name = "Sam", gender = "male", heightCm = 178f, skin = 3 };
        p.Set("hair", "Male_Hair_Reg_Black", -1); p.Set("torso", "Male_Torso_Tshirt-Red", 2);
        return p;
    }

    private static LookChange After(System.Action<ManagerProfile> change)
    {
        var p = Boss(); string before = BossLookRules.Memory(p);
        change(p);
        return BossLookRules.Compare(before, BossLookRules.Memory(p));
    }

    [Test] public void NothingNewNothingSaid() => Assert.AreEqual(LookChange.None, After(p => p.name = "Alex"));
    [Test] public void BackToTheOldLookIsNoChange() => Assert.AreEqual(LookChange.None, After(p => { p.Set("hair", "x", 1); p.Set("hair", "Male_Hair_Reg_Black", -1); }));
    [Test] public void TakenOffAndNeverWornAreTheSame() => Assert.AreEqual(LookChange.None, After(p => p.Set("vest", "", -1)));
    [Test] public void HairColour() => Assert.AreEqual(LookChange.Hair, After(p => p.Set("hair", "Male_Hair_Reg_Black", 4)));
    [Test] public void Outfit() => Assert.AreEqual(LookChange.Outfit, After(p => p.Set("torso", "Male_Torso_Tshirt-Red", 5)));
    [Test] public void Build() => Assert.AreEqual(LookChange.Body, After(p => p.body = ManagerBody.BigBoned));
    [Test] public void Glasses() => Assert.AreEqual(LookChange.Small, After(p => p.Set("glasses", "g", -1)));

    [Test] public void GenderIsTalkedAboutFirst() =>
        Assert.AreEqual(LookChange.Gender, BossLookRules.Biggest(After(p => { p.gender = "female"; p.Set("hair", "h", 1); p.heightCm = 160f; })));

    [Test] public void EverythingDifferentIsAStranger() =>
        Assert.AreEqual(LookChange.Stranger, BossLookRules.Biggest(After(p => { p.heightCm = 200f; p.Set("hair", "h", 1); p.skin = 5; p.Set("torso", "t", 1); })));

    [Test] public void AnUnknownMemoryIsSilent()
    {
        string now = BossLookRules.Memory(Boss());
        Assert.AreEqual(LookChange.None, BossLookRules.Compare("", now));
        Assert.AreEqual(LookChange.None, BossLookRules.Compare("something|older", now));
    }

    [Test] public void EveryChangeHasSeveralLinesThatFitABubble()
    {
        foreach (var c in new[] { LookChange.Small, LookChange.Outfit, LookChange.Hair, LookChange.Body, LookChange.Gender, LookChange.Stranger })
            foreach (bool knows in new[] { false, true })
            {
                var lines = BossLookRules.Lines(c, knows);
                Assert.GreaterOrEqual(lines.Length, 5);
                Assert.AreEqual(lines.Length, lines.Distinct().Count());
                foreach (var l in lines) Assert.LessOrEqual(string.Format(l, "Maximilian").Length, 115, l);
            }
    }
}
