using NUnit.Framework;
using GameCore.Building.Roof;

namespace GameCore.Tests
{
    public class RoofCeilingTests
    {
        private float _savedAllowance;

        [SetUp] public void SetUp() { _savedAllowance = RoofCeiling.TopPalletAllowance; RoofCeiling.TopPalletAllowance = 1.5f; }
        [TearDown] public void TearDown() { RoofCeiling.TopPalletAllowance = _savedAllowance; }

        [Test] public void DeckHeight_IsWallTopMinusParapet() => Assert.AreEqual(9.16f, RoofCeiling.DeckHeight(1.06f), 0.001f);
        [Test] public void TwoLevelRack_Fits() => Assert.IsTrue(RoofCeiling.RackFits(1.06f, 5.06f));
        [Test] public void ThreeLevelRack_TooTall() => Assert.IsFalse(RoofCeiling.RackFits(1.06f, 7.06f));
        [Test] public void ExactlyOneMetreClear_Fits() => Assert.IsTrue(RoofCeiling.RackFits(1.06f, 6.66f));
    }
}
