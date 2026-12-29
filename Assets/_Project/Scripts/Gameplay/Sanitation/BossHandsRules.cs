using System;
using System.Collections.Generic;

/// <summary>What the crew knows about the boss's hands. Saved with the bathrooms.</summary>
[Serializable]
public class BossGossip
{
    public long until;                       // game minute the talk dies down, 0 = nobody talks
    public int times;                        // how often they were caught since the last time everybody forgot
    public string by;                        // who saw it
    public List<string> knows = new();       // employee guids

    public bool Alive(long now) => now < until;
    public bool Knows(string guid) => !string.IsNullOrEmpty(guid) && knows.Contains(guid);
}

/// <summary>The boss leaves the bathroom without washing their hands and somebody sees it (Mr Savage, 2026-12-28): numbers and lines, no scene access.
/// Talk only, no effect on morale. A new line = one line here; {0} = the boss's name.</summary>
public static class BossHandsRules
{
    public const float DirtyAfter = 1.5f;            // real seconds on the toilet or at the urinal before the hands count as used
    public const float WashSeconds = 4f, CleanAfter = 2f;
    public const float WitnessMetres = 8f, WitnessAngle = 80f, WitnessClose = 2.5f;
    public const float WitnessSeconds = 12f;         // how long after the door somebody can still catch them
    public const float SpreadMetres = 4.5f, SpreadChance = 0.12f, SpreadEvery = 3f;
    public const int TalkMinutes = 2 * 24 * 60;

    /// <summary>Does somebody this far away, with the boss this many degrees off where they look, see it?</summary>
    public static bool Sees(float metres, float degrees) => metres <= WitnessClose || (metres <= WitnessMetres && degrees <= WitnessAngle);

    public static void Caught(BossGossip g, string guid, string name, long now)
    {
        if (!g.Alive(now)) Forget(g);
        g.until = now + TalkMinutes; g.by = name; g.times++;
        Tell(g, guid);
    }
    public static bool Tell(BossGossip g, string guid)
    {
        if (string.IsNullOrEmpty(guid) || g.knows.Contains(guid)) return false;
        g.knows.Add(guid);
        return true;
    }
    public static void Forget(BossGossip g) { g.until = 0; g.times = 0; g.by = null; g.knows.Clear(); }

    /// <summary>Somebody who knows meets somebody who does not.</summary>
    public static bool Spreads(float metres, float roll) => metres <= SpreadMetres && roll < SpreadChance;

    public static readonly string[] Seen =
    {
        "Boss... the sink is right there.", "No. No no no. {0} did NOT wash those hands.", "I saw that. I wish I hadn't, but I saw that.", "In and out. Not one drop of water. Wow.",
        "And that hand signs my paycheck.", "The sink works, boss. I checked. For you.", "Oh, everybody is hearing about this.",
    };
    public static readonly string[] ToBoss =
    {
        "Hey, boss! I'd shake your hand, but... no.", "Let's do a wave today, {0}. From over there.", "Fist bump? No. Elbow? No. Nod. Let's nod.", "You can just email me that. Don't hand it to me.",
        "I'm not saying anything. I'm just wearing two pairs of gloves.", "Did you touch this pallet, boss? No reason.", "Please don't pat me on the back. It's a clean shirt.",
        "We got you a gift, {0}. It's soap.", "Employees must wash hands. I guess it doesn't say bosses.", "Hands in your pockets, boss. Thank you.",
    };
    public static readonly string[] AboutBoss =
    {
        "You might not want to shake the boss's hand.", "Did you hear? {0} doesn't wash.", "Don't take a donut after the boss did. Trust me.", "I open the office door with my foot now.",
        "Whatever the boss hands you, take it with a napkin.", "I heard it was number two.", "{0} high-fived me yesterday. YESTERDAY.", "Somebody wipe down the coffee pot.",
        "I shook that hand at my interview.",
    };
    public static readonly string[] Again =
    {
        "AGAIN, boss? We talked about this. All of us. A lot.", "That's not forgetting anymore. That's a lifestyle.", "Twice! I'm starting a whiteboard.", "The soap still has the wrapper on, {0}.",
    };
    public static readonly string[] Redeemed =
    {
        "The boss washed! With SOAP! Tell everybody!", "Would you look at that. Clean hands. I take it all back.", "Okay, {0}. We can shake again.", "It's a miracle. There were bubbles.",
    };
}
