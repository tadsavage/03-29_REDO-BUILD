using NUnit.Framework;

namespace GameCore.Tests
{
    /// <summary>The boss on the toilet (2026-12-28).</summary>
    public class SeatNoisesTests
    {
        private static readonly float[] Lengths = { 0.4f, 0.6f, 2.5f, 4.8f };

        [Test]
        public void AShortOneFirst_ThenALongOne()
        {
            for (float r = 0f; r <= 1f; r += 0.1f)
            {
                Assert.Less(Lengths[SeatNoises.Pick(Lengths, 0, -1, r)], SeatNoises.Long);
                Assert.GreaterOrEqual(Lengths[SeatNoises.Pick(Lengths, 1, 0, r)], SeatNoises.Long);
            }
        }

        [Test]
        public void NeverTheSameTwiceRunning_UnlessThereIsOnlyOne()
        {
            for (int last = 0; last < 4; last++)
                for (float r = 0f; r <= 1f; r += 0.1f) Assert.AreNotEqual(last, SeatNoises.Pick(Lengths, 5, last, r));
            Assert.AreEqual(0, SeatNoises.Pick(new[] { 1f }, 5, 0, 0.5f));
            Assert.AreEqual(-1, SeatNoises.Pick(new float[0], 0, -1, 0.5f));
        }

        [Test]
        public void TheBossesVoice_IsNotForTheCrew()
        {
            Assert.IsFalse(SeatNoises.ForCrew("BossWooo", 2f));
            Assert.IsTrue(SeatNoises.ForCrew("Long3", 2.4f));
            Assert.IsFalse(SeatNoises.ForCrew("Long6", 5.2f));
        }

        [Test]
        public void OnlyShortOnes_StillWork() => Assert.GreaterOrEqual(SeatNoises.Pick(new[] { 0.3f, 0.5f }, 1, 0, 0.9f), 0);

        [Test]
        public void VolumeVaries_WithinLimits()
        {
            Assert.AreEqual(SeatNoises.Quietest, SeatNoises.Volume(4, 0f), 0.001f);
            Assert.AreEqual(SeatNoises.Loudest, SeatNoises.Volume(4, 1f), 0.001f);
            Assert.GreaterOrEqual(SeatNoises.Volume(0, 0f), 0.7f);
        }
    }
}
