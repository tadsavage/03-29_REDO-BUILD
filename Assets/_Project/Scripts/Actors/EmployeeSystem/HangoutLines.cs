using UnityEngine;

/// <summary>What people say when they have nothing to do. A new joke = one line.</summary>
public static class HangoutLines
{
    private static readonly string[] BreakRoom =
    {
        "If anybody asks, I'm counting the chairs.",
        "I'm not hiding. I'm on standby.",
        "Wake me up when there's a truck.",
        "Best job I ever had.",
        "Somebody should really do something out there.",
    };
    private static readonly string[] Smoke =
    {
        "One more, then I'm quitting.",
        "Got a light?",
        "This is my cardio.",
        "Fresh air. Love it.",
        "I only smoke when there's no work. So, all day.",
    };
    private static readonly string[] Outside =
    {
        "Nice car. Wish it was mine.",
        "I'm just here for the fresh air.",
        "Think the boss can see us from up there?",
    };
    private static readonly string[] Chat =
    {
        "So we just stand here?",
        "You see anything to do? Me neither.",
        "Look busy, he's watching.",
        "Don't touch the broom. They'll expect it every day.",
    };
    private static readonly string[] Bathroom =
    {
        "Nobody ever looks in here.",
        "It smells terrible. It's perfect.",
        "Occupied! All of it!",
    };
    private static readonly string[] Wall =
    {
        "This wall isn't going to hold itself up.",
        "Do we even own a truck?",
    };

    public static string For(HangoutSpot spot, bool smoker)
    {
        var of = spot switch
        {
            HangoutSpot.BreakRoom => BreakRoom,
            HangoutSpot.Outside => smoker ? Smoke : Outside,
            HangoutSpot.Chat => Chat,
            HangoutSpot.Bathroom => Bathroom,
            _ => Wall,
        };
        return of[Random.Range(0, of.Length)];
    }
}
