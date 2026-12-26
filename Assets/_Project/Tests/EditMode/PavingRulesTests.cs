using NUnit.Framework;
using UnityEditor;

public class PavingRulesTests
{
    static ObjDataSO Item(int id)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:ObjDataSO"))
        {
            var so = AssetDatabase.LoadAssetAtPath<ObjDataSO>(AssetDatabase.GUIDToAssetPath(guid));
            if (so != null && so.id == id) return so;
        }
        Assert.Fail("no item " + id);
        return null;
    }

    [Test]
    public void TheFourAsphaltTiles_ArePlainAsphalt_AndNotMarkings()
    {
        foreach (var id in new[] { 956, 957, 958, 959 })
        {
            Assert.IsTrue(PavingRules.IsBlankAsphalt(Item(id)), id.ToString());
            Assert.IsFalse(PavingRules.IsMarking(Item(id)), id.ToString());
        }
    }

    [Test]
    public void ParkingCurbsAndLanes_AreMarkings()
    {
        foreach (var id in new[] { 950, 955, 960, 963, 930, 32, 33, 35 })
        {
            Assert.IsTrue(PavingRules.IsMarking(Item(id)), id.ToString());
            Assert.IsFalse(PavingRules.IsBlankAsphalt(Item(id)), id.ToString());
        }
    }

    [Test]
    public void AFloorTile_IsNeither()
    {
        Assert.IsFalse(PavingRules.IsMarking(Item(34)));
        Assert.IsFalse(PavingRules.IsBlankAsphalt(Item(34)));
    }

    [Test]
    public void AsphaltIsTheBottomLayer_PaintOnIt_EverythingElseOnTop()
    {
        Assert.AreEqual(0, PavingRules.Layer(Item(956)));
        Assert.AreEqual(1, PavingRules.Layer(Item(960)));   // curb
        Assert.AreEqual(1, PavingRules.Layer(Item(950)));   // parking
        Assert.AreEqual(2, PavingRules.Layer(Item(908)));   // park bench
        Assert.AreEqual(2, PavingRules.Layer(Item(34)));    // floor tile
    }

    [Test]
    public void AsphaltAndCurbsReplaceWhatTheyCover_ParkingLotsDoNot()
    {
        foreach (var id in new[] { 956, 959, 960, 961, 962, 963 }) Assert.IsTrue(PavingRules.Replaces(Item(id)), id.ToString());
        foreach (var id in new[] { 950, 908, 34 }) Assert.IsFalse(PavingRules.Replaces(Item(id)), id.ToString());
    }

    [Test]
    public void AStairMayStandOnAnyPaving()
    {
        Assert.IsTrue(SecondFloor.MayCarryStair(Item(956)));
        Assert.IsTrue(SecondFloor.MayCarryStair(Item(950)));
        Assert.IsFalse(SecondFloor.MayCarryStair(Item(35)));
    }
}
