using System.IO;
using System.Linq;
using NUnit.Framework;
using GameCore.Hud;

namespace GameCore.Tests
{
    /// <summary>The HUD's department list (HUD phase 1, 2026-12-20): loop order, unique keys and ids, icons that exist.</summary>
    public class HudCatalogTests
    {
        [Test]
        public void Departments_AreInLoopOrder()
        {
            var ids = HudCatalog.Departments.Select(d => d.Id).ToArray();
            CollectionAssert.AreEqual(new[] { "sales", "purchasing", "dock", "inventory", "work", "staff", "reports", "build", "dev" }, ids);
        }

        [Test]
        public void Hotkeys_AreUnique()
        {
            var keys = HudCatalog.Departments.Select(d => d.HotkeyName).ToArray();
            CollectionAssert.AreEqual(new[] { "Digit1", "Digit2", "Digit3", "Digit4", "Digit5", "Digit6", "Digit7", "B", "Digit9" }, keys);
            Assert.AreEqual(keys.Length, keys.Distinct().Count());
        }

        [Test]
        public void ActionIds_AreUnique()
        {
            var ids = HudCatalog.Departments.SelectMany(d => d.Actions).Select(a => a.Id).ToArray();
            Assert.AreEqual(ids.Length, ids.Distinct().Count(), string.Join(",", ids));
        }

        [Test]
        public void EveryNonBuildDepartment_HasAnAction()
        {
            foreach (var d in HudCatalog.Departments)
                if (d.Id != "build") Assert.IsTrue(d.Actions.Count > 0, d.Id);
            Assert.AreEqual(0, HudCatalog.Find("build").Actions.Count);
        }

        [Test]
        public void OnlyDev_IsDevOnly()
        {
            var dev = HudCatalog.Departments.Where(d => d.DevOnly).Select(d => d.Id).ToArray();
            CollectionAssert.AreEqual(new[] { "dev" }, dev);
        }

        [Test]
        public void IconFiles_ExistUnderResources()
        {
            foreach (var d in HudCatalog.Departments)
            {
                Assert.IsTrue(File.Exists($"Assets/_Project/Resources/UI/Icons/{d.IconFolder}/{d.IconFile}.png"), d.Id);
                foreach (var a in d.Actions)
                    Assert.IsTrue(File.Exists($"Assets/_Project/Resources/UI/Icons/{a.IconFolder}/{a.IconFile}.png"), a.Id);
            }
        }

        [Test]
        public void KeyDefaults_MatchCatalog()
        {
            var map = new (GameAction a, string dept)[]
            {
                (GameAction.DeptSales, "sales"), (GameAction.DeptPurchasing, "purchasing"), (GameAction.DeptDock, "dock"),
                (GameAction.DeptInventory, "inventory"), (GameAction.DeptWork, "work"), (GameAction.DeptStaff, "staff"),
                (GameAction.DeptReports, "reports"), (GameAction.BuildMode, "build"), (GameAction.DevOverlay, "dev"),
            };
            foreach (var (a, dept) in map)
                Assert.AreEqual(HudCatalog.Find(dept).HotkeyName, KeyBindings.DefaultKeyName(a), a.ToString());
        }

        [Test]
        public void Q_BelongsToTheCameraOnly()
        {
            foreach (GameAction a in System.Enum.GetValues(typeof(GameAction))) Assert.AreNotEqual("Q", KeyBindings.DefaultKeyName(a), a.ToString());
        }

        [Test]
        public void KeyDefaults_HaveNoDuplicates()
        {
            var names = System.Enum.GetValues(typeof(GameAction)).Cast<GameAction>()
                .Select(KeyBindings.DefaultKeyName).Where(n => n != "None").ToArray();
            Assert.AreEqual(names.Length, names.Distinct().Count(), string.Join(",", names));
        }
    }
}
