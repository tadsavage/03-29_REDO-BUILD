using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class ManagerCatalogTests
{
    private AvatarPartLibrary _lib;
    private bool _dirtyBefore;

    [SetUp]
    public void SetUp()
    {
        _lib = ModularAvatarAssembler.LoadLibrary();
        Assert.IsNotNull(_lib);
        _dirtyBefore = DirtyDev.Enabled;
        DirtyDev.Enabled = false;
        ManagerCatalog.Reload();
    }

    [TearDown] public void TearDown() => DirtyDev.Enabled = _dirtyBefore;

    [Test]
    public void RandomManagersOnlyWearWhatTheyMay()
    {
        var rng = new System.Random(5);
        for (int i = 0; i < 200; i++)
        {
            var p = new ManagerProfile { name = "Karen", employeeId = "WHSE-963" };
            ManagerCatalog.Randomize(_lib, p, rng);
            Assert.AreEqual("Karen", p.name);
            Assert.That(p.heightCm, Is.InRange(152f, 213f));
            Assert.LessOrEqual(p.worn.Count(w => ManagerCatalog.IsHat(w.key)), 1);
            foreach (var w in p.worn)
            {
                var part = _lib.AllParts.First(x => x.ObjectName == w.part);
                Assert.IsFalse(part.Nsfw, w.part);
                Assert.That(part.Gender, Is.EqualTo(p.gender).Or.EqualTo("neutral"), w.part);
                Assert.IsTrue(ManagerCatalog.IsUnlocked(part), w.part);
            }
            Assert.IsNotEmpty(p.Get("torso").part);
            Assert.IsNotEmpty(p.Get("legs").part);
        }
    }

    [Test]
    public void HiddenOrMissingClothesNeverLeaveTheManagerNaked()
    {
        var p = new ManagerProfile { gender = "female" };
        p.Set("torso", "Female_Torso_NoSuchThing", -1);
        p.Set("legs", _lib.AllParts.First(x => x.Slot == "legs" && x.Gender == "female" && x.Nsfw).ObjectName, -1);
        var parts = ManagerCatalog.Resolve(_lib, p);
        foreach (var key in new[] { "torso", "legs", "head" })
        {
            Assert.IsNotEmpty(parts[key], key);
            Assert.IsFalse(DirtyDev.IsNsfwName(parts[key]));
        }
    }

    [Test]
    public void OnlyOneHatAtATime()
    {
        var p = new ManagerProfile { gender = "male" };
        p.Set("hat.hardhat", "Neutral_Hat_HardhatRed", -1);
        p.Set("hat.cap", "Neutral_Hat_CapRedWhite", -1);
        var parts = ManagerCatalog.Resolve(_lib, p);
        Assert.AreEqual(1, new[] { "hat.hardhat", "hat.cap", "hat.knit" }.Count(k => parts[k].Length > 0));
    }

    [Test]
    public void ClothSquaresLeaveSkinAndTrimAlone()
    {
        int blue = 2 * 8 + 2, darkBlue = 2 * 8 + 1, skin = 7 * 8 + 5, grey = 5 * 8 + 4;
        var squares = ManagerPalette.ClothSquares(new Dictionary<int, int> { { blue, 292 }, { darkBlue, 100 }, { skin, 400 }, { grey, 60 } });
        CollectionAssert.AreEquivalent(new[] { blue, darkBlue }, squares);
    }

    [Test]
    public void SkinToneRepaintsOnlySkinSquares()
    {
        var before = ManagerPalette.Original();
        var after = ManagerPalette.Original();
        ManagerPalette.PaintSkin(after, 7);
        for (int i = 0; i < 64; i++)
            if (!ManagerPalette.IsSkin(i)) Assert.AreEqual(before[i], after[i], "square " + i);
        Assert.AreEqual(ManagerPalette.Skin[7], after[7 * 8 + 5]);
        ManagerPalette.PaintSkin(before, -1);
        CollectionAssert.AreEqual(ManagerPalette.Original(), before);
    }

    /// <summary>A zero normal draws an invalid pixel, and bloom turns the whole picture white (the first wireframe glasses did, 2026-12-26).</summary>
    [TestCase("Neutral_Glasses_Wireframe")]
    [TestCase("Neutral_Glasses_ThickFrame")]
    [TestCase("Neutral_Glasses_Safety")]
    [TestCase("Neutral_Hat_HardhatViking")]
    public void ManagerPartsAreSoundAndNeverOnTheCrew(string part)
    {
        var p = _lib.finalizedParts.First(x => x != null && x.ObjectName == part);
        var mesh = p.FinalizedPrefab.GetComponentsInChildren<UnityEngine.SkinnedMeshRenderer>(true).First(r => r.name == part).sharedMesh;
        Assert.IsTrue(mesh.normals.All(n => n.magnitude > 0.9f && n.magnitude < 1.1f), "every normal has length 1");
        Assert.AreEqual(0f, p.DefaultWeight);
    }

    [Test]
    public void HornedHelmetWaitsForTheFirstDay()
    {
        var item = ManagerCatalog.Extra("Neutral_Hat_HardhatViking");
        Assert.IsNotNull(item);
        Assert.AreEqual(AvatarUnlockManager.VetHelmet, item.itemID);
        Assert.IsFalse(item.isUnlockedByDefault);
    }
}
