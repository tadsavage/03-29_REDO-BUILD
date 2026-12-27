using System.IO;
using NUnit.Framework;
using UnityEngine;

public class ManagerProfileTests
{
    private string _folder;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "ManagerProfileTests_" + System.Guid.NewGuid().ToString("N"));
        ManagerProfileStore.FolderOverride = _folder;
        AvatarUnlockManager.Reload();
    }

    [TearDown]
    public void TearDown()
    {
        ManagerProfileStore.FolderOverride = null;
        AvatarUnlockManager.Reload();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [Test]
    public void HeightStaysBetweenFiveAndSevenFeet()
    {
        Assert.AreEqual(152f, new ManagerProfile { heightCm = 90f }.Clean().heightCm);
        Assert.AreEqual(213f, new ManagerProfile { heightCm = 400f }.Clean().heightCm);
        Assert.AreEqual(180f, new ManagerProfile { heightCm = 180f }.Clean().heightCm);
    }

    [Test]
    public void HeightReadsInFeetAndCentimetres()
    {
        Assert.AreEqual("5' 0\" / 152 cm", ManagerProfile.HeightText(152f));
        Assert.AreEqual("5' 6\" / 168 cm", ManagerProfile.HeightText(168f));
        Assert.AreEqual("7' 0\" / 213 cm", ManagerProfile.HeightText(213f));
    }

    [Test]
    public void NameIsTrimmedCutAndNeverBlank()
    {
        Assert.AreEqual("Karen McMurray", ManagerProfile.CleanName("  Karen McMurray "));
        Assert.AreEqual(28, ManagerProfile.CleanName(new string('x', 60)).Length);
        Assert.IsFalse(ManagerProfile.IsNameValid("   "));
        Assert.IsFalse(ManagerProfile.IsNameValid(null));
        Assert.IsTrue(ManagerProfile.IsNameValid("K"));
    }

    [Test]
    public void EmployeeIdHasThreeDigits() =>
        StringAssert.IsMatch("^WHSE-[0-9]{3}$", ManagerProfile.NewId(new System.Random(1)));

    [Test]
    public void SavedManagerComesBackTheSame()
    {
        Assert.IsFalse(ManagerProfileStore.Exists);
        var p = new ManagerProfile { name = "Karen", employeeId = "WHSE-963", gender = "female", body = ManagerBody.BigBoned, heightCm = 168f, skin = 4 };
        p.Set("hair", "Female_Hair_BobRed", 2);
        ManagerProfileStore.Save(p);

        Assert.IsTrue(ManagerProfileStore.Exists);
        var back = ManagerProfileStore.Load();
        Assert.AreEqual("Karen", back.name);
        Assert.AreEqual("WHSE-963", back.employeeId);
        Assert.AreEqual(ManagerBody.BigBoned, back.body);
        Assert.AreEqual(4, back.skin);
        Assert.AreEqual("Female_Hair_BobRed", back.Get("hair").part);
        Assert.AreEqual(2, back.Get("hair").color);
    }

    [Test]
    public void SettingASlotTwiceKeepsOneEntry()
    {
        var p = new ManagerProfile();
        p.Set("hat.cap", "Neutral_Hat_CapRedWhite", -1);
        p.Set("hat.cap", "", -1);
        Assert.AreEqual(1, p.worn.Count);
        Assert.AreEqual("", p.Get("hat.cap").part);
    }

    [Test]
    public void DamagedFileCountsAsNoManagerAndIsKept()
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, ManagerProfileStore.FileName);
        File.WriteAllText(path, "{ \"name\": \"Kar");
        Assert.IsFalse(ManagerProfileStore.Exists);
        Assert.IsNull(ManagerProfileStore.Load());
        Assert.IsTrue(File.Exists(path + ".broken"));
    }

    [Test]
    public void UnlockIsRememberedAndOnlyNewOnce()
    {
        int raised = 0;
        void Count(string id) => raised++;
        AvatarUnlockManager.Unlocked += Count;
        try
        {
            Assert.IsFalse(AvatarUnlockManager.IsUnlocked(AvatarUnlockManager.VetHelmet));
            Assert.IsTrue(AvatarUnlockManager.UnlockAchievementItem("24_hour_vet_helmet"));
            Assert.IsFalse(AvatarUnlockManager.UnlockAchievementItem("24_hour_vet_helmet"));
            AvatarUnlockManager.Reload();
            Assert.IsTrue(AvatarUnlockManager.IsUnlocked(AvatarUnlockManager.VetHelmet));
            Assert.AreEqual(1, raised);
        }
        finally { AvatarUnlockManager.Unlocked -= Count; }
    }
}
