/// <summary>What people say when love is in the air, or over (2026-12-23). {a} and {b} are first names. A new line is one line here, 110 letters at most.</summary>
public static class RomanceLines
{
    public static readonly string[] Tryst =
    {
        "Hee hee. Stop it.", "Shh! Somebody's coming!", "Your hairnet drives me wild.", "We have eleven minutes.", "You smell like cardboard. I love it.", "Meet me at bay twelve again tomorrow.", "Is that a scanner in your pocket?",
        "Nobody ever checks back here.", "Say 'expiry date' again. Slowly.", "My back! Watch my back, I lifted today.", "Did you lock the brake?", "You had me at 'forklift certified'.", "Take off the vest. No, leave the vest.",
        "I told them I was counting pallets.", "One more minute.", "If the boss asks, we were rotating stock.",
    };

    public static readonly string[] Gossip =
    {
        "{a} and {b} take a LOT of breaks together.", "You did not hear it from me, but {a} and {b}...", "Why does {b} always need help in aisle two?", "{a} came out from behind the racks with {b}'s vest on.", "{a} is humming. {a} never hums.",
        "I went to get a pallet. I saw {a} and {b}. I need new eyes.", "Somebody tell {a} the walls are glass.", "{a} and {b} are 'counting inventory' again.", "Fifty bucks says {a} and {b} get caught by Friday.", "{b} has lipstick on their hard hat.",
        "The security camera guy says hi to {a} and {b}.", "Are {a} and {b} sharing a sandwich? A SANDWICH?",
    };

    /// <summary>The one who was cheated on, to the one who did it.</summary>
    public static readonly string[] Jealous =
    {
        "With THEM? They can't even stack a pallet!", "You told me you were doing overtime!", "I packed your lunch, you animal!", "Behind the TRAILER? Really? Classy!", "I want my hoodie back!", "How long? HOW LONG?", "You're dead to me. And you owe me gas money!",
        "I let you use my good pallet jack!", "My mother was RIGHT about you!", "Everybody knew? EVERYBODY?", "You lying sack of expired mayonnaise!", "I hope your forks fall off!",
    };

    public static readonly string[] Caught =
    {
        "It's not what it looks like!", "We were rotating the stock!", "It meant nothing! It was a slow Tuesday!", "Can we do this after the shift?", "You never talk to me at lunch!", "Okay, it's exactly what it looks like.", "Keep your voice down!",
        "I can explain. Give me a minute to think of it.", "We were on a break! A scheduled one!", "I'm sorry! I'm weak! It was the coveralls!",
    };

    /// <summary>Two lovers falling out, nobody else involved.</summary>
    public static readonly string[] Quarrel =
    {
        "You liked THEIR picture!", "You said you'd call!", "So now I'm 'just a coworker'?", "You ate my yogurt. After everything.", "Tell your better half I said hi!", "I found the text!", "Don't you 'babe' me at work!", "You're seeing somebody at the other warehouse, aren't you?",
        "Then go sit with THEM at lunch!", "You never even learned my real name!",
    };

    public static readonly string[] FightWatch =
    {
        "FIGHT! FIGHT!", "Oh, this is better than cable.", "Twenty on the little one!", "Left hook! LEFT HOOK!", "Not next to the glass jars!", "Should we stop them? ...Nah.", "Somebody hold my coffee.", "Ooooh. Right in the inventory.", "My money's on love.",
        "World star!", "Mind the wet floor!", "I'm getting popcorn.",
    };

    public static readonly string[] Watching =
    {
        "Oh my god. It's happening.", "Awkward.", "Nobody say anything. Keep listening.", "I KNEW it.", "Pay up. I said Friday.", "This is why I eat alone.", "Turn the radio down, I can't hear!", "Did they say 'behind the trailer'?", "I ship them. Literally, I'm shipping.",
    };

    public static readonly string[] Gun =
    {
        "You broke my heart. Now hold still.", "If I can't have you, nobody signs for you.", "I trusted you with my locker code!",
    };

    public static readonly string[] Officiant =
    {
        "Do you take this person, for better, for worse, and for inventory?", "By the power vested in me by this safety vest...", "If anyone objects, put it in the suggestion box.", "You may now kiss. Hard hats on, please.", "In sickness, in health, and in overtime.",
        "I now pronounce you one stackable unit.",
    };

    public static readonly string[] Couple =
    {
        "I do. Obviously I do.", "You're my favorite coworker.", "Best shift of my life.", "I'd restock the world for you.", "We're keeping the pallet jack.", "Don't cry. Okay, cry.",
    };

    public static readonly string[] Guests =
    {
        "Kiss! Kiss! Kiss!", "I'm not crying, it's the dust.", "Who's cutting the cake?", "They met in receiving. RECEIVING!", "Throw the rice! That's SKU 4411!", "I give it a year. Kidding! I'm kidding.", "The jacks are DANCING!", "Is there an open bar?",
        "Most beautiful thing I ever saw in a warehouse.", "I caught the bouquet! It's a mop!", "Do we clock out for this?", "Love wins. So does free cake.",
    };

    public static string Fill(string line, string a, string b) => line.Replace("{a}", First(a)).Replace("{b}", First(b));
    private static string First(string name) { if (string.IsNullOrEmpty(name)) return "somebody"; int i = name.IndexOf(' '); return i > 0 ? name.Substring(0, i) : name; }
}
