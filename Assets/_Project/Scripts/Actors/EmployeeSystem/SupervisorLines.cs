using System.Collections.Generic;

/// <summary>What supervisors say on their rounds, and what the crew says once they are out of earshot (2026-12-24). Plain lists: a new line = one string.</summary>
public static class SupervisorLines
{
    public static readonly Dictionary<(LeadPair, bool), string[]> Rounds = new()
    {
        [(LeadPair.Teaching, true)] = new[] { "Heavy on the bottom. You'll thank me at the dock.", "Want to see a trick? Watch my hands.", "Nobody's born knowing this. Ask me anything.", "Good. Now do it again, but smug." },
        [(LeadPair.Teaching, false)] = new[] { "Fun fact about pallets. No, stay, it's a good one.", "Actually, it's pronounced 'pal-LAY'.", "I'd do it differently. I'd do it right.", "I read half a book about this once." },
        [(LeadPair.Fairness, true)] = new[] { "Same rules for everybody. Me too. Mostly me.", "If I said it to Bob, I'm saying it to you.", "Everybody gets one bad day. I keep a list.", "Whose turn is it on the bad jack? We rotate. That's the law." },
        [(LeadPair.Fairness, false)] = new[] { "There's my superstar! And... the rest of you.", "Rules are rules. Not for you, buddy.", "I don't have favorites. I have a top three.", "Somebody get my favorite selector a donut." },
        [(LeadPair.Temper, true)] = new[] { "Nothing's on fire. And if it is, we walk.", "Breathe. It's boxes.", "Take your time. Quickly.", "We'll fix it. We always fix it." },
        [(LeadPair.Temper, false)] = new[] { "WHY IS THIS HERE? WHO PUT THIS HERE?", "I'M NOT YELLING! THIS IS MY INSIDE VOICE!", "ARE WE MOVING BOXES OR RAISING THEM?", "MY BLOOD PRESSURE HAS YOUR NAME ON IT!" },
        [(LeadPair.Backbone, true)] = new[] { "That pallet's ugly. Fix it. Love you, bye.", "I'll say it once, and I'll say it to your face.", "You're behind. You know it, I know it. Go.", "Good work. That's it. That's the speech." },
        [(LeadPair.Backbone, false)] = new[] { "Could you maybe... no? Okay. That's fine.", "I didn't see that. I'm choosing peace.", "Whenever you get a second. Or don't.", "Sorry. Sorry. Just walking here. Sorry." },
        [(LeadPair.Attention, true)] = new[] { "Third case, left side. Crooked. I'm forty feet away.", "I heard that sigh.", "I see everything. It's exhausting.", "Your bootlace. No, the other one." },
        [(LeadPair.Attention, false)] = new[] { "Uh-huh. Yeah. No, I'm supervising right now.", "Hold on, babe, a forklift.", "Four percent. Who's got a charger?", "What? Oh. Yeah. Great job. Whoever you are." },
        [(LeadPair.Example, true)] = new[] { "Scoot over, I'll grab the heavy one.", "I don't ask for anything I won't lift.", "Two of us, half the time. Let's go.", "My back hates me. Hand me that." },
        [(LeadPair.Example, false)] = new[] { "I'd help, but I'm holding this clipboard.", "Lift with YOUR legs.", "I've written 'boxes' down. Under 'boxes'.", "I'm management. My hands are decorative." },
    };

    public static readonly string[] Yelling =
    {
        "ARE YOU KIDDING ME RIGHT NOW?", "MY GRANDMOTHER PICKS FASTER THAN YOU! SHE'S DEAD!", "WHAT IS THIS? WHAT AM I LOOKING AT?", "HEY! EINSTEIN! YEAH, YOU!", "I'VE SEEN PALLETS WITH MORE AMBITION!", "DO I LOOK LIKE I'M ENJOYING THIS? A LITTLE!",
    };
    public static readonly string[] Calm =
    {
        "Hey. That's not how we do it. You know that.", "Come here a second. No, you're not dead.", "One time, I'll let you explain. Go.", "Not like that. You're better than that.", "We both know what I saw.",
    };
    public static readonly string[] LetGo =
    {
        "I'm going to pretend I'm looking at that rack.", "I didn't see anything. My eyes are tired.", "Just... maybe don't? Or do. It's fine.", "You're lucky I hate paperwork.",
    };
    public static readonly string[] LetPetGo =
    {
        "Oh, it's you! Never mind, champ.", "If anybody else did that... but it's you.", "Ha! Classic you. Carry on.",
    };

    // ── the crew, after the supervisor has walked off ─────────────────────────────────────────────────────
    public static readonly string[] AfterRespected =
    {
        "{0}'s all right. Don't tell {0} I said that.", "I'd load a truck in the rain for {0}.", "Finally, a boss who knows which end of a box is up.", "{0} said 'good work'. I'm calling my mom.", "I had bosses. {0}'s a boss.",
    };
    public static readonly string[] AfterFeared =
    {
        "Is {0} gone? Is it safe? Blink twice.", "I aged four years just now.", "{0} looked at me and I confessed to something.", "Okay. Okay. Breathe. {0}'s gone.", "I wasn't sweating before {0} walked by.", "Finally. Nobody touch anything for ten minutes.",
    };
    public static readonly string[] AfterDisliked =
    {
        "Did {0} just supervise a wall?", "{0} couldn't lead a parade of one.", "I've got a mop with more authority than {0}.", "What does {0} actually do? Serious question.", "Nice clipboard. Shame about the rest of {0}.",
    };
}
