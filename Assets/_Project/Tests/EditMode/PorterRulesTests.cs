using NUnit.Framework;

public class PorterRulesTests
{
    static TrashLoad L(int p = 0, int w = 0, int g = 0) => new TrashLoad { plastic = p, wood = w, garbage = g };

    [Test] public void Next_NoJack_IsNone() => Assert.AreEqual(PorterJob.None, PorterRules.Next(false, L(), true, null, L(9)).job);
    [Test] public void Next_FullBin_IsEmptied() => Assert.AreEqual((PorterJob.EmptyBin, TrashKind.Plastic), PorterRules.Next(true, L(p: 20), true, null, L(9)));
    [Test] public void Next_FullBin_NoRoomOutside_IsPatrol() => Assert.AreEqual(PorterJob.Patrol, PorterRules.Next(true, L(p: 20), false, null, L(9)).job);
    [Test] public void Next_FullCan_BeforeLitter() => Assert.AreEqual((PorterJob.EmptyCan, TrashKind.Garbage), PorterRules.Next(true, L(), true, TrashKind.Garbage, L(p: 9)));
    [Test] public void Next_FullCanOfAnotherKind_EmptiesBinFirst() => Assert.AreEqual((PorterJob.EmptyBin, TrashKind.Wood), PorterRules.Next(true, L(w: 3), true, TrashKind.Garbage, L()));
    [Test] public void Next_EmptyBin_TakesTheMostCommonKind() => Assert.AreEqual((PorterJob.Sweep, TrashKind.Plastic), PorterRules.Next(true, L(), true, null, L(5, 2, 4)));
    [Test] public void Next_PartFullBin_KeepsItsKind() => Assert.AreEqual((PorterJob.Sweep, TrashKind.Wood), PorterRules.Next(true, L(w: 3), true, null, L(9, 1, 0)));
    [Test] public void Next_PartFullBin_NothingOfItsKind_IsEmptied() => Assert.AreEqual((PorterJob.EmptyBin, TrashKind.Wood), PorterRules.Next(true, L(w: 3), true, null, L(9)));
    [Test] public void Next_PartFullBin_CleanFloor_IsPatrol() => Assert.AreEqual(PorterJob.Patrol, PorterRules.Next(true, L(w: 3), true, null, L()).job);
    [Test] public void Next_NothingToDo_IsPatrol() => Assert.AreEqual(PorterJob.Patrol, PorterRules.Next(true, L(), true, null, L()).job);
    // Nowhere to empty the bin: they go on with its own kind instead of standing still (review 2026-12-24).
    [Test] public void Next_OtherCan_NoRoomOutside_KeepsSweeping() => Assert.AreEqual((PorterJob.Sweep, TrashKind.Plastic), PorterRules.Next(true, L(p: 3), false, TrashKind.Garbage, L(p: 2, g: 4)));
    [Test] public void Next_OtherCan_NoRoomOutside_NothingOfItsKind_IsPatrol() => Assert.AreEqual(PorterJob.Patrol, PorterRules.Next(true, L(p: 3), false, TrashKind.Garbage, L(g: 4)).job);
}
