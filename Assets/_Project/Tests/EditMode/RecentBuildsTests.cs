using System.Collections.Generic;
using NUnit.Framework;
using GameCore.Hud;

namespace GameCore.Tests
{
    /// <summary>The dock's recent-builds quad (2026-12-23): newest first, no repeats, four at most.</summary>
    public class RecentBuildsTests
    {
        [Test]
        public void NewestGoesFirstAndTheFifthFallsOff()
        {
            var ids = new List<int>();
            foreach (var id in new[] { 1, 2, 3, 4, 5 }) RecentBuilds.Add(ids, id);
            CollectionAssert.AreEqual(new[] { 5, 4, 3, 2 }, ids);
        }

        [Test]
        public void PlacingAListedItemMovesItToTheFront()
        {
            var ids = new List<int> { 4, 3, 2, 1 };
            RecentBuilds.Add(ids, 2);
            CollectionAssert.AreEqual(new[] { 2, 4, 3, 1 }, ids);
        }

        [Test]
        public void SavedTextIsReadBackWithoutJunkRepeatsOrExtras()
        {
            CollectionAssert.AreEqual(new[] { 9, 0, 7, 6 }, RecentBuilds.Parse("9,x,0,9,,7,6,5"));
            CollectionAssert.IsEmpty(RecentBuilds.Parse(""));
        }
    }
}
