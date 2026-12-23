using System.Collections.Generic;

/// <summary>
/// About one person in three is a flirt (2026-12-23), and tries it on with whoever works next to them. Whether the other one likes it is fixed per
/// pair, so the same two always go the same way. Only talk for now: nothing in the numbers changes. New line = one line here, 100 letters at most.
/// </summary>
public static class FlirtLines
{
    public const float FlirtChance = 0.4f, NearMeters = 12f;

    public static readonly string[] Tries =
    {
        "Is it hot in here, or did you just walk down aisle two?",
        "Are you a pallet? Because I'd like to pick you up.",
        "I'd wait at a dock door for you. Eight hours. Unpaid.",
        "Nice vest. It'd look even better on my bedroom floor.",
        "You must be top shelf, because I can't stop looking up.",
        "If you were a box, I'd ignore the 'handle with care'.",
        "I've got a bad back, but for you I'd lift with it.",
        "Are you on my pick list? You should be on my pick list.",
        "You drive that forklift like you're mad at it. I like that.",
        "Want to go check the back of trailer three? For, uh, damage?",
        "I'm not staring. I'm doing a quality inspection.",
        "Your backing-in skills are giving me feelings.",
        "They say don't mix work and pleasure. They haven't seen you in steel toes.",
        "I'd share my good pen with you. I don't do that for just anybody.",
        "Do you come here often? I mean, I know you do. It's on the schedule.",
        "You, me, the break room, two forks, one microwave burrito.",
        "My love life is like this order: short, late and nobody signed for it. Fix that?",
        "Somebody shrink wrap me, I'm falling apart over here. Hi.",
        "You smell like diesel and good decisions.",
        "Is that a tape gun, or are you just happy to see me?",
    };

    public static readonly string[] Likes =
    {
        "Stop it. ...No, don't stop it.",
        "Careful. I bite. Ask the last guy.",
        "Smooth. Terrible, but smooth.",
        "Buy me a coffee from the machine and we'll see.",
        "You're trouble. I clock out at the same time as you, by the way.",
        "Say that again, but slower.",
        "I'm blushing. Or it's the heat rash. Either way, thanks.",
        "Keep talking like that and I'll miss my cutoff.",
        "HR would hate this. Go on.",
        "I was wondering when you'd finally say something.",
    };

    public static readonly string[] Dislikes =
    {
        "I'd rather date the trash compactor. It listens.",
        "That line expired in March.",
        "I have a box cutter and a bad morning. Walk away.",
        "Return to sender.",
        "You're a nice person. Somewhere else.",
        "I've seen better pickup lines on an actual pickup.",
        "No. And your fly is open.",
        "My standards are on the floor and you still tripped.",
        "Does that ever work? Be honest. For science.",
        "Put it in the suggestion box. The one we burn.",
    };

    private static uint Hash(string s)
    {
        unchecked { uint h = 2166136261; foreach (char c in s ?? "") h = (h ^ c) * 16777619; h ^= h >> 15; h *= 2246822519; return h ^ (h >> 13); }
    }

    public static bool IsFlirt(string guid) => !string.IsNullOrEmpty(guid) && Hash(guid + "flirt") % 100 < 33;

    /// <summary>Do these two click? The same answer both ways round, for ever.</summary>
    public static bool Click(string a, string b) => Hash(string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a) % 100 < 40;

    public static string Pick(string[] from, ICollection<string> recent, float roll)
    {
        var fresh = new List<string>();
        foreach (var l in from) if (recent == null || !recent.Contains(l)) fresh.Add(l);
        if (fresh.Count == 0) fresh.AddRange(from);
        return fresh[System.Math.Min(fresh.Count - 1, (int)(roll * fresh.Count))];
    }
}
