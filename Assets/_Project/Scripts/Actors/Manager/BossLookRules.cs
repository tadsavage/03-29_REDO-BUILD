using System;
using System.Linq;

[Flags]
public enum LookChange { None = 0, Small = 1, Outfit = 2, Hair = 4, Body = 8, Gender = 16, Stranger = 32 }

/// <summary>What a coworker makes of the boss's new look: what is different since they last saw them, and what they say about it (Mr Savage, 2026-12-26).
/// The joke is on whoever is saying it, never on what the boss is now. New line = one line here.</summary>
public static class BossLookRules
{
    public const int KnowsBossAfterDays = 5;

    /// <summary>The look in one short line, as each employee remembers it: gender | build | hair | small things | clothes.</summary>
    public static string Memory(ManagerProfile p)
    {
        string Of(params string[] keys) => string.Join(",", keys.Select(k => p.Get(k) is { } w && !string.IsNullOrEmpty(w.part) ? w.part + ":" + w.color : ""));
        return string.Join("|", p.gender, (int)p.body + ":" + (int)Math.Round(p.heightCm / 4f), Of("hair", "facialhair"),
            p.skin + ":" + p.browColor + ":" + Of("head", "glasses", "face"), Of("hat.hardhat", "hat.cap", "hat.knit", "neck", "torso", "vest", "hands", "waist", "legs", "feet"));
    }

    public static LookChange Compare(string seen, string now)
    {
        if (string.IsNullOrEmpty(seen) || string.IsNullOrEmpty(now) || seen == now) return LookChange.None;
        string[] a = seen.Split('|'), b = now.Split('|');
        if (a.Length != 5 || b.Length != 5) return LookChange.None;     // remembered by another version: nobody makes a fuss
        var c = LookChange.None;
        if (a[0] != b[0]) c |= LookChange.Gender;
        if (a[1] != b[1]) c |= LookChange.Body;
        if (a[2] != b[2]) c |= LookChange.Hair;
        if (a[3] != b[3]) c |= LookChange.Small;
        if (a[4] != b[4]) c |= LookChange.Outfit;
        if ((c & LookChange.Gender) == 0 && a[1] != b[1] && a[2] != b[2] && a[3] != b[3] && a[4] != b[4]) c |= LookChange.Stranger;
        return c;
    }

    /// <summary>The one thing they talk about: the biggest.</summary>
    public static LookChange Biggest(LookChange c)
    {
        foreach (var x in new[] { LookChange.Gender, LookChange.Stranger, LookChange.Body, LookChange.Hair, LookChange.Outfit, LookChange.Small })
            if ((c & x) != 0) return x;
        return LookChange.None;
    }

    /// <summary>{0} = the boss's name.</summary>
    public static string[] Lines(LookChange change, bool knowsBoss) => Biggest(change) switch
    {
        LookChange.Gender => knowsBoss ? GenderOld : GenderNew,
        LookChange.Stranger => knowsBoss ? StrangerOld : StrangerNew,
        LookChange.Body => knowsBoss ? BodyOld : BodyNew,
        LookChange.Hair => knowsBoss ? HairOld : HairNew,
        LookChange.Outfit => knowsBoss ? OutfitOld : OutfitNew,
        LookChange.Small => knowsBoss ? SmallOld : SmallNew,
        _ => Array.Empty<string>(),
    };

    private static readonly string[] GenderOld =
    {
        "Wait. Did you just get a sex change, or did I finally need glasses? Either way, looking good, {0}.",
        "New you! Love it. Quick question: do you still remember that I asked for Friday off?",
        "I practiced a supportive speech in the mirror. I forgot all of it. So... nice shoes.",
        "Is there a card for this? I looked. They had 'Get Well' and 'Sorry About Your Cat'.",
        "{0}? Oh thank God. I thought they replaced you with somebody competent.",
        "Good for you, boss. I've been the same person for forty years and look how that went.",
        "I had a whole question ready and now I only have different questions.",
        "So you can change everything about yourself, but not the break room coffee?",
    };
    private static readonly string[] GenderNew =
    {
        "Hi, are you the new manager? What happened to the old one? Actually, don't tell me.",
        "The badge says {0}. I met a {0}. I'm going to go and lie down behind some pallets.",
        "Did you just... are you... I'm new. I'm just going to scan this box.",
        "I'm sorry, who are you? And do you know who I am? Because I'm losing track of both.",
        "Nobody told me there were two of you. Is the other one buried under the slab?",
        "I only just learned your face. That was most of my brain.",
    };
    private static readonly string[] StrangerOld =
    {
        "Can I help you? Visitors have to... {0}?! What did they DO to you?",
        "Witness protection? Blink twice, {0}. We'll say we never met you.",
        "I almost called security. Then I remembered what security is like here.",
        "New hair, new clothes, new everything. Who did you kill, and do you need a pallet jack?",
        "I know that walk. That's the walk of somebody who denied my raise. Hi, {0}.",
        "Wow. I leave you alone for one shift.",
    };
    private static readonly string[] StrangerNew =
    {
        "Who are you?",
        "Hey! Hard hat area! ...What do you mean, you own the hard hats?",
        "Are you here about the smell? It's in aisle... oh. You're the boss.",
        "Sir, ma'am, whoever you are, the last person who wandered in here is a line cook now.",
        "You have the same badge as my boss. Did you find it on the body?",
        "I don't know you, you don't know me. Let's keep it that way and both go home at five.",
    };
    private static readonly string[] BodyOld =
    {
        "Have you changed size, or has the building? Be honest, I signed off on that roof.",
        "Something's different. No, don't tell me. ...No, please tell me, it's upsetting.",
        "I could swear you were another height yesterday. I'm going to stop eating the expired yogurt.",
        "New body, {0}? Where do you get those? Mine's out of warranty.",
        "Whatever you're doing, does the dental plan cover it?",
        "You look different. I look the same. Only one of us is winning and I don't know who.",
    };
    private static readonly string[] BodyNew =
    {
        "I pictured you a different size. Mostly from the yelling.",
        "Were you always this... no. HR said I get one more of those.",
        "Are you standing on something? Or in something?",
        "They told me the boss was a different shape. They told me a lot of things.",
        "Is it me, or did the boss used to fit that doorway differently?",
    };
    private static readonly string[] HairOld =
    {
        "Hey, I like your haircut! Did you like it too, or was it an accident?",
        "New hair! Was it a bet? You can tell me. We have a pool going.",
        "Wow, that's a new look. The last person who did that quit the next day.",
        "Love the hair, {0}. It really distracts from the overtime.",
        "Did you do that yourself? I only ask because the box cutter is missing.",
        "Bold. My ex had that hair. I'm fine. I'm going to go and count something.",
        "Somebody had a mirror, some scissors and a feeling.",
    };
    private static readonly string[] HairNew =
    {
        "Nice hair. Is that required? Nobody said it was required.",
        "I recognized you by the hair. So now we're starting over.",
        "Good haircut, boss. Please remember I said that around payday.",
        "Is that your hair? I mean, obviously. I'm going to go now.",
        "New hair? I'd say it suits you, but we've barely met.",
    };
    private static readonly string[] OutfitOld =
    {
        "New outfit! Whose funeral? Is it one of ours?",
        "Look at you, {0}. And here I am, dressed like the evidence.",
        "Nice clothes. So THAT'S where my raise went.",
        "Dressed up today. Court date?",
        "I like it. It says 'I'm in charge', but quietly, and from a distance.",
        "You changed your clothes. I've been thinking about doing that since March.",
        "If I ever get buried, I want to look like that. No rush.",
    };
    private static readonly string[] OutfitNew =
    {
        "Is that the uniform? I've been wearing the wrong one for days and nobody said anything.",
        "Sharp. Did you mean to look like the boss, or did it just happen?",
        "Nice outfit. I thought you were a customer. I almost smiled.",
        "I was told to look for a boss in different clothes. I've been saluting a forklift.",
        "Do we get those too, or is that only for people with a parking space?",
    };
    private static readonly string[] SmallOld =
    {
        "Something's different about your face. Good different. Legally, that's all I'll say.",
        "Did you get more sleep? You look like somebody who has a bed.",
        "Something changed. Eyebrows? Soul? I'll get it.",
        "You look different, {0}. Is it the lighting? We barely pay for lighting.",
        "New face day? I should get one. This one's got mileage.",
    };
    private static readonly string[] SmallNew =
    {
        "Have we met? You look like my boss, but sharper around the edges.",
        "You look a bit different from your badge. Then again, mine shows a man with hope.",
        "I'm bad with faces. Yours isn't helping.",
        "Something's off. It might be me. It's usually me.",
        "Did you always have that face? Don't answer. It sounded better in my head.",
    };
}
