using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GameCore.Tests
{
    /// <summary>The boss's unwashed hands, and where a bathroom's urinals hang (2026-12-28).</summary>
    public class BossHandsRulesTests
    {
        [Test]
        public void SomebodyLookingTheOtherWay_DoesNotSeeIt_UnlessClose()
        {
            Assert.IsTrue(BossHandsRules.Sees(6f, 30f));
            Assert.IsFalse(BossHandsRules.Sees(6f, 150f));
            Assert.IsTrue(BossHandsRules.Sees(1.5f, 170f));
            Assert.IsFalse(BossHandsRules.Sees(20f, 0f));
        }

        [Test]
        public void Caught_StartsTheTalk_ItDiesDown_AndStartsOver()
        {
            var g = new BossGossip();
            Assert.IsFalse(g.Alive(100));
            BossHandsRules.Caught(g, "a", "Kim", 100);
            Assert.IsTrue(g.Alive(101)); Assert.IsTrue(g.Knows("a")); Assert.IsFalse(g.Knows("b"));
            Assert.IsTrue(BossHandsRules.Tell(g, "b")); Assert.IsFalse(BossHandsRules.Tell(g, "b"));
            BossHandsRules.Caught(g, "b", "Lee", 200);
            Assert.AreEqual(2, g.times); Assert.AreEqual(2, g.knows.Count);
            long later = 200 + BossHandsRules.TalkMinutes;
            Assert.IsFalse(g.Alive(later));
            BossHandsRules.Caught(g, "c", "Sam", later);
            Assert.AreEqual(1, g.times); Assert.IsFalse(g.Knows("a"));
        }

        [Test]
        public void TheTalk_IsSaved_AndOldSavesHaveNone()
        {
            var s = new SanitationState();
            BossHandsRules.Caught(s.boss, "a", "Kim", 5);
            var back = JsonUtility.FromJson<SanitationState>(JsonUtility.ToJson(s));
            Assert.IsTrue(back.boss.Knows("a")); Assert.IsTrue(back.boss.Alive(6));
            Assert.IsFalse(JsonUtility.FromJson<SanitationState>("{\"nextId\":3}").boss?.Alive(0) ?? false);
        }

        [Test]
        public void Urinals_HangOnFreeWallSquares_NeverInTheWay()
        {
            var room = new RectInt(0, 0, 6, 6); var door = new Vector2Int(2, 0);
            var taken = new[] { new Vector2Int(1, 4), new Vector2Int(2, 4) };
            var places = BathroomUrinal.Places(room, door, RoomType.ModernBathroom, c => taken.Contains(c), 2);
            Assert.AreEqual(2, places.Count);
            foreach (var (cell, turns) in places)
            {
                Assert.IsFalse(taken.Contains(cell)); Assert.AreNotEqual(new Vector2Int(2, 1), cell);
                Assert.IsTrue(RoomRules.IsWall(room, cell - RoomRules.Front(turns)));
                Assert.IsFalse(RoomRules.IsWall(room, cell + RoomRules.Front(turns)));
            }
        }

        [Test]
        public void AFullBathroom_HasNone() =>
            Assert.IsEmpty(BathroomUrinal.Places(new RectInt(0, 0, 5, 5), new Vector2Int(2, 0), RoomType.DingyBathroom, _ => true, 1));
    }
}
