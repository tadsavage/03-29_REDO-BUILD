using System;
using System.Collections.Generic;

/// <summary>The air freshener the boss was sprayed with. Saved with the bathrooms.</summary>
[Serializable]
public class BossScent
{
    public int scent;                        // which bottle
    public int luck;                         // +1 the good one that day, -1 the bad one, 0 nothing special
    public long until;                       // game minute it has worn off, 0 = never sprayed
    public int seed;                         // this company's own draw of lucky and unlucky days
    public List<string> smelled = new();     // who has already made up their mind about it
    public bool askedZach;                   // the boss has asked him whether he really works here

    public bool Alive(long now) => now < until;
}

/// <summary>The attendant's fresheners (Mr Savage, 2026-12-29): numbers and lines, no scene access. Every day one bottle is the good one and another is the
/// bad one. Nothing says which: you only find out from what people say. A new line = one line here; {0} = the boss's name.</summary>
public static class ScentRules
{
    public const string Name = "Zach";               // the attendant
    public const string Question = "Do you actually work here?";
    public const string Answer = "Both my parents died this morning in a plane crash.";
    public const string Reply = "Uh, OK. Never mind.";   // the only thing there is to say to that
    public const string HangOut = "Hey, we should hang out sometime, you know?";   // said while the boss is going
    public const string CarriesOn = "Would you like a fragrance, sir? I recommend the Stinky Strawberry.";

    public static readonly string[] Names = { "Minty Julep", "Stinky Strawberry", "New Forklift Smell", "Not As Stinky" };

    public const int WearMinutes = 8 * 60;
    public const float Appreciated = 2f;             // given or taken once by everybody who gets a whiff
    public const float SniffMetres = 4f;

    /// <summary>Which bottle is good and which is bad on this day. Never the same one.</summary>
    public static void Today(long day, int seed, out int good, out int bad)
    {
        uint h = unchecked((uint)(day * 2654435761L) ^ (uint)(seed * 40503));
        h ^= h >> 15; h = unchecked(h * 2246822519u); h ^= h >> 13;
        int n = Names.Length;
        good = (int)(h % (uint)n);
        bad = (good + 1 + (int)(h / (uint)n % (uint)(n - 1))) % n;
    }

    public static void Spray(BossScent s, int scent, long now)
    {
        Today(now / 1440, s.seed, out int good, out int bad);
        s.scent = scent; s.luck = scent == good ? 1 : scent == bad ? -1 : 0;
        s.until = now + WearMinutes; s.smelled.Clear();
    }

    public static string[] Lines(int luck) => luck > 0 ? Good : luck < 0 ? Bad : Plain;

    public static readonly string[] Good =
    {
        "Ooh, you smell nice.", "{0}, is that you? Wow.", "Okay, who let a bakery in here?", "You smell like a raise. Just saying.", "Stand there a second. No reason.",
        "Is that cologne? I'm telling my spouse about you.", "Somebody smells expensive today.", "Boss, you smell like a day off.", "I'd follow that smell into a meeting. A MEETING.",
    };
    public static readonly string[] Bad =
    {
        "Is that egg salad in your pocket, or are you just stinky to see me?", "Phew! Did something crawl into your vest?", "{0}, you smell like a wet forklift seat.",
        "My eyes. My actual eyes.", "Who microwaved fish? Oh. It's you.", "I love you, boss. From upwind.", "That's not a fragrance. That's a cry for help.",
        "Did the dumpster hug you?", "Please stand near the open door. All day.",
    };
    public static readonly string[] Plain =
    {
        "Huh. Smells like... something.", "New soap?", "I smell a hint of hallway.", "You smell fine. Fine is good. Fine.", "Is that you or the break room?",
    };

    public static readonly string[] Offer =
    {
        "You'd like a freshener? Pick your poison.", "A little spritz, boss? I've got four. Three are legal.", "Freshener? It's free. Your dignity was extra.",
    };
    public static readonly string[] Sprayed =
    {
        "Psst, psst. You're welcome.", "Hold your breath. Or don't, it's your lungs.", "There. Now you're somebody's problem.", "What a choice. I said nothing.",
        "I used to be a smell-a-vision repairman. Didn't see much of a future. Smelled it.",
    };
    public static readonly string[] Hello = { "Welcome, welcome!", "Good day to you!", "Come on in, the water's fine. In the sink.", "Ah, a customer!" };
    public static readonly string[] Bye = { "Come back soon!", "You were never here.", "Did you wash? I saw. Bye now.", "Tips are a suggestion. A strong one." };
}
