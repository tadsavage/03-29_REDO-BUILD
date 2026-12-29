using NUnit.Framework;
using UnityEngine;

public class JumpInHelpTests
{
    private static readonly Vector2 Card = new(640f, 300f), Screen = new(1920f, 1080f);

    [Test]
    public void SitsOverTheHead()
    {
        var at = JumpInHelp.Spot(new Vector2(960f, 500f), Card, Screen, false, out bool above);
        Assert.IsTrue(above);
        Assert.AreEqual(640f, at.x, 0.01f);
        Assert.Less(at.y + Card.y, 500f);
    }

    [TestCase(960f)]
    [TestCase(1700f)]
    public void GoesBesideTheHeadWhenThereIsNoRoomAbove(float x)
    {
        var at = JumpInHelp.Spot(new Vector2(x, 200f), Card, Screen, false, out bool above);
        Assert.IsFalse(above);
        Assert.IsTrue(at.x > x || at.x + Card.x < x, "the card covers the boss");
    }

    [Test]
    public void StaysOnTheScreen()
    {
        foreach (float x in new[] { -400f, 0f, 1000f, 1920f, 2500f })
            foreach (float y in new[] { -300f, 100f, 600f, 1500f })
            {
                var at = JumpInHelp.Spot(new Vector2(x, y), Card, Screen, false, out _);
                Assert.GreaterOrEqual(at.x, 0f);
                Assert.LessOrEqual(at.x + Card.x, Screen.x);
                Assert.GreaterOrEqual(at.y, 0f);
                Assert.LessOrEqual(at.y + Card.y, Screen.y);
            }
    }

    [Test]
    public void HOpensIt() => Assert.AreEqual("H", KeyBindings.DefaultKeyName(GameAction.WalkHelp));
}
