using NUnit.Framework;
using GameCore.Hud;

public class CardRowFitTests
{
    [Test]
    public void ShortRowSitsOverTheMiddleOfTheDock()
    {
        CardRowFit.Fit(5, 400f, 1100f, 62f, 1912f, out float card, out float left);
        Assert.AreEqual(150f, card);
        Assert.AreEqual(950f, left + CardRowFit.RowWidth(5, card) * 0.5f, 0.01f);
    }

    [Test]
    public void ElevenCardsStayRightOfTheStripWhenTheDockIsPushedLeft()
    {
        CardRowFit.Fit(11, 16f, 1329f, 62f, 1912f, out float card, out float left);   // Mr Savage's screen, 2026-12-26
        Assert.AreEqual(126f, card);
        Assert.AreEqual(62f, left);
    }

    [Test]
    public void CardsGetNarrowerOnANarrowScreen()
    {
        CardRowFit.Fit(11, 100f, 1100f, 62f, 1432f, out float card, out float left);
        Assert.Less(card, 126f);
        Assert.GreaterOrEqual(left, 62f);
        Assert.LessOrEqual(left + CardRowFit.RowWidth(11, card), 1432f);
    }
}
