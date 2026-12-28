using NUnit.Framework;

public class LoadHoldTests
{
    [Test] public void SlowLoadIsWaitedFor()   // block 47: a few frames of many seconds each
    {
        var h = new LoadHold(); h.Begin();
        h.Step(7f); h.Step(16f); h.Step(5f);
        Assert.IsTrue(h.Holding);
    }

    [Test] public void AFailedLoadDoesNotHoldForEver()
    {
        var h = new LoadHold(); h.Begin();
        for (int i = 0; i < 30 * 21; i++) h.Step(1f / 30f);
        Assert.IsFalse(h.Holding);
    }

    [Test] public void EndsWhenTheCrewIsBack()
    {
        var h = new LoadHold(); h.Begin(); h.End();
        Assert.IsFalse(h.Holding);
    }

    [Test] public void BeginStartsAgain()
    {
        var h = new LoadHold(); h.Begin();
        for (int i = 0; i < 39; i++) h.Step(1f);
        h.Begin(); h.Step(1f);
        Assert.IsTrue(h.Holding);
    }

    [Test] public void OnlyPeopleDoorsKeepMachinesOut()
    {
        var people = AgentType.Human | AgentType.Rat;
        Assert.IsTrue(PeopleDoor.KeepsMachinesOut(1, true, people));
        Assert.IsFalse(PeopleDoor.KeepsMachinesOut(1, true, AgentType.MHE | AgentType.Rat), "shipping door");
        Assert.IsFalse(PeopleDoor.KeepsMachinesOut(1, false, people), "a plain wall");
        Assert.IsFalse(PeopleDoor.KeepsMachinesOut(1, true, AgentType.None), "never filled in");
        Assert.IsFalse(PeopleDoor.KeepsMachinesOut(RoomRules.ShopDoorId, true, people), "the shop's door lets machines in");
        Assert.IsFalse(PeopleDoor.KeepsMachinesOut(RoomRules.ShopDoorSideId, true, people));
    }
}
