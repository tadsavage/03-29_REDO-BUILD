using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>Which shared building-wall squares of an office become window walls.</summary>
public class OfficeWindowTests
{
    static readonly RectInt Room = new(10, 10, 5, 4);   // x 10..14, y 10..13

    static Vector2Int[] Squares(System.Func<Vector2Int, bool> outdoors, params RectInt[] rooms) =>
        RoomRules.WindowSquares(rooms, outdoors).OrderBy(c => c.x).ThenBy(c => c.y).ToArray();

    [Test]
    public void SideOnAnOutsideWall_GetsWindows_ButNotTheCorners() =>
        CollectionAssert.AreEqual(new[] { new Vector2Int(11, 13), new Vector2Int(12, 13), new Vector2Int(13, 13) }, Squares(c => c.y > 13, Room));

    [Test]
    public void OutsideToTheWest_WindowsGoInTheWestSide() =>
        CollectionAssert.AreEqual(new[] { new Vector2Int(10, 11), new Vector2Int(10, 12) }, Squares(c => c.x < 10, Room));

    [Test] public void NothingOutdoors_NoWindows() => Assert.IsEmpty(Squares(c => false, Room));

    [Test]
    public void AnotherOfficesCorner_StaysSolid() =>
        // The second office starts on square 12,13 of the first one's outside side: its walls butt in there.
        CollectionAssert.DoesNotContain(Squares(c => c.y > 13, Room, new RectInt(12, 13, 4, 1)), new Vector2Int(12, 13));
}
